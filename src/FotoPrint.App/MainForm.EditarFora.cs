using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using FotoPrint.Core;

namespace FotoPrint.App;

/// <summary>
/// "Editar no Fotos do Windows" (23/12/2026, pedido da loja): abre uma CÓPIA da foto no editor do Windows e, a cada
/// Salvar de lá (por cima ou como cópia, na mesma pasta), troca a foto na folha. O arquivo do cliente não é tocado.
/// </summary>
sealed partial class MainForm
{
    /// <summary>Uma foto aberta no editor: a pasta dela e as entradas da lista que mudam quando ela é salva.</summary>
    private sealed class EdicaoFora(string pasta, IEnumerable<ItemImagem> fotos)
    {
        public string Pasta { get; } = pasta;
        /// <summary>As fotos de antes e todas as versões que já voltaram (o Ctrl+Z pode ter trazido qualquer uma).</summary>
        public HashSet<ItemImagem> Familia { get; } = [.. fotos];
        /// <summary>Só as que voltaram do editor (o recorte e o espelho de antes já estão dentro delas).</summary>
        public HashSet<ItemImagem> Versoes { get; } = [];
        public Dictionary<string, (DateTime Data, long Tamanho)> Vistos { get; set; } = [];
        public (DateTime Data, long Tamanho) Chegando { get; set; }
        public int Volta { get; set; }
    }

    private readonly List<EdicaoFora> _edicoesFora = [];
    private System.Windows.Forms.Timer? _relogioEdicao;
    private bool _trazendoEdicao;

    private void EditarNoWindows()
    {
        var fotos = AlvoDoPainel().Where(f => !f.Vazia).ToList();
        if (fotos.Count == 0) { Avisar("Clique antes na foto que quer editar."); return; }
        var foto = fotos[0];
        if (fotos.Any(f => f.Caminho != foto.Caminho || f.Recorte != foto.Recorte || f.EspelharH != foto.EspelharH || f.EspelharV != foto.EspelharV))
        {
            Avisar("Escolha uma foto de cada vez para editar.");
            return;
        }
        _preview.CancelarRecorte();
        try
        {
            var pasta = Path.Combine(Path.GetTempPath(), "FotoPrint", "editar", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(pasta);
            var arquivo = CopiaParaEditar(foto, pasta);
            var resultado = EditorDoWindows.Abrir(arquivo);
            if (resultado == EditorDoWindows.Resultado.Falhou)
            {
                Avisar("Não consegui abrir o app Fotos nem o Paint neste PC.", ms: 7000);
                return;
            }
            _edicoesFora.Add(new EdicaoFora(pasta, fotos) { Vistos = LerPasta(pasta) });
            if (_relogioEdicao == null)
            {
                _relogioEdicao = new System.Windows.Forms.Timer { Interval = 500 };
                _relogioEdicao.Tick += async (_, _) => await ConferirEdicoes();
                FormClosed += (_, _) => _relogioEdicao.Dispose();
            }
            _relogioEdicao.Start();
            Avisar(resultado == EditorDoWindows.Resultado.SoAberto
                ? "No Fotos, clique em Editar. Ao salvar, a foto muda aqui."
                : "Edite e clique em Salvar: a foto muda aqui. O arquivo original não é alterado.", ms: 8000);
        }
        catch (Exception ex)
        {
            Registro.Erro("Editar foto", ex);
            Avisar("Não consegui abrir esta foto para editar.");
        }
    }

    /// <summary>A foto como aparece na folha (recorte e espelho incluídos). JPG e PNG sem mudança vão idênticos ao original.</summary>
    private static string CopiaParaEditar(ItemImagem foto, string pasta)
    {
        var nome = Path.GetFileNameWithoutExtension(foto.Nome);
        foreach (var c in Path.GetInvalidFileNameChars()) nome = nome.Replace(c, '_');
        nome = nome.Trim().TrimEnd('.');
        if (nome.Length == 0) nome = "foto";
        if (nome.Length > 60) nome = nome[..60].TrimEnd();
        var ext = Path.GetExtension(foto.Caminho).ToLowerInvariant();
        bool jpg = ext is ".jpg" or ".jpeg";
        var destino = Path.Combine(pasta, nome + (jpg ? ".jpg" : ".png"));
        if ((jpg || ext == ".png") && foto.Recorte == null && !foto.Espelhada)
        {
            File.Copy(foto.Caminho, destino);
            File.SetAttributes(destino, FileAttributes.Normal); // foto de pendrive/CD pode vir "somente leitura"
            return destino;
        }
        using var bmp = foto.CarregarParaImprimir(transparente: !jpg);
        if (jpg)
        {
            using var opcoes = new EncoderParameters(1);
            opcoes.Param[0] = new EncoderParameter(Encoder.Quality, 95L);
            bmp.Save(destino, ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid), opcoes);
        }
        else bmp.Save(destino, ImageFormat.Png);
        return destino;
    }

    private static Dictionary<string, (DateTime, long)> LerPasta(string pasta) =>
        new DirectoryInfo(pasta).EnumerateFiles().Where(f => ItemImagem.Suportado(f.Name) && f.Length > 0)
            .ToDictionary(f => f.FullName, f => (f.LastWriteTimeUtc, f.Length));

    /// <summary>Janela aberta por cima, arraste ou recorte em andamento: a troca espera (não muda a folha no meio).</summary>
    private bool OcupadoParaTrocar =>
        !IsWindowEnabled(Handle) || _preview.Recortando || MouseButtons != MouseButtons.None || _historicoSuspenso > 0 || _restaurando || _carregando;

    [DllImport("user32.dll")]
    private static extern bool IsWindowEnabled(IntPtr janela);

    private async Task ConferirEdicoes()
    {
        if (_trazendoEdicao || OcupadoParaTrocar) return;
        _trazendoEdicao = true;
        try
        {
            foreach (var edicao in _edicoesFora.ToList())
            {
                Dictionary<string, (DateTime Data, long Tamanho)> agora;
                try { agora = LerPasta(edicao.Pasta); }
                catch (DirectoryNotFoundException) { _edicoesFora.Remove(edicao); continue; }
                catch (IOException) { continue; } // o editor está trocando o arquivo: vê na próxima
                var mudou = agora.Where(a => !edicao.Vistos.TryGetValue(a.Key, out var v) || v != a.Value)
                    .OrderByDescending(a => a.Value.Data).FirstOrDefault();
                if (mudou.Key == null) continue;
                // Só depois de duas olhadas iguais (o editor terminou de gravar).
                if (edicao.Chegando != mudou.Value) { edicao.Chegando = mudou.Value; continue; }

                ItemImagem nova;
                try
                {
                    var versao = Path.Combine(edicao.Pasta, "versoes", $"{++edicao.Volta}{Path.GetExtension(mudou.Key)}");
                    nova = await Task.Run(() =>
                    {
                        // Cada Salvar vira um arquivo próprio: o Ctrl+Z volta à versão de antes.
                        Directory.CreateDirectory(Path.GetDirectoryName(versao)!);
                        File.Copy(mudou.Key, versao, overwrite: true);
                        return ItemImagem.Carregar(versao);
                    });
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { continue; } // ainda em uso: tenta de novo
                catch (Exception ex)
                {
                    Registro.Erro("Foto editada", ex);
                    edicao.Vistos = agora;
                    Avisar("Não consegui ler a foto salva no editor.");
                    continue;
                }
                while (!IsDisposed && OcupadoParaTrocar) await Task.Delay(300);
                if (IsDisposed) { nova.Dispose(); return; }
                edicao.Vistos = agora;
                TrocarPelaEditada(edicao, nova);
            }
        }
        catch (Exception ex) { Registro.Erro("Conferir edição", ex); }
        finally { _trazendoEdicao = false; }
    }

    /// <summary>Põe a versão editada no lugar da foto: mesmo lugar, medida, moldura e cópias. Um passo do Ctrl+Z.</summary>
    private void TrocarPelaEditada(EdicaoFora edicao, ItemImagem nova)
    {
        var trocas = new Dictionary<ItemImagem, ItemImagem>();
        foreach (var antiga in _itens.Concat(_foraDasFolhas).Where(edicao.Familia.Contains).Distinct().ToList())
        {
            var item = trocas.Count == 0 ? nova : nova.CriarCopia();
            PassarParaEditada(antiga, item, edicao.Versoes.Contains(antiga));
            trocas[antiga] = item;
        }
        if (trocas.Count == 0) { nova.Dispose(); return; } // a foto saiu do trabalho
        var selecionadas = FotosSelecionadas().Where(trocas.ContainsKey).ToList();
        var outras = FotosSelecionadas().Where(f => !trocas.ContainsKey(f)).ToList();

        void Trocar(List<ItemImagem> lista)
        {
            for (int i = 0; i < lista.Count; i++) if (trocas.TryGetValue(lista[i], out var n)) lista[i] = n;
        }
        Trocar(_itens); // as antigas não são descartadas: o Ctrl+Z traz de volta
        Trocar(_foraDasFolhas);
        foreach (var (antiga, item) in trocas)
        {
            edicao.Familia.Add(item);
            edicao.Versoes.Add(item);
            _todasAsFotos.Add(item);
            if (_itemDoPainel == antiga) _itemDoPainel = item;
            if (_escolhidas.Remove(antiga)) _escolhidas.Add(item);
            // Como a foto estava no outro lado (Fotos ↔ pôster montado) e nos outros tamanhos.
            foreach (var lado in new[] { _fotosNaMontagem, _fotosForaDaMontagem })
                if (lado != null && lado.TryGetValue(antiga, out var f))
                    lado[item] = f with { Item = item, Recorte = item.Recorte, EspelharH = item.EspelharH, EspelharV = item.EspelharV };
            foreach (var guardada in _fixasPorModo.Values)
                if (guardada.Pecas.TryGetValue(antiga, out var peca)) guardada.Pecas[item] = peca;
        }
        RecriarLinhas();
        Recalcular();
        if (_escolhidas.Count == 0 && selecionadas.Count > 0) SelecionarItensNaFolha([.. selecionadas.Select(s => trocas[s]), .. outras]);
        MarcarLinhasSelecionadas();
        Avisar("Foto atualizada com o que foi salvo no editor.", desfazer: true);
    }

    private void PassarParaEditada(ItemImagem antiga, ItemImagem item, bool jaEditada)
    {
        item.NomeOriginal = antiga.Nome;
        item.DpiDaMedida = antiga.DpiDaMedida;
        item.PaginaPdf = antiga.PaginaPdf;
        // O recorte e o espelho de antes já foram "dentro" da cópia editada; os feitos depois de ela voltar continuam,
        // se a foto não mudou de proporção no editor.
        bool mantem = jaEditada && FotoEditada.MesmaProporcao(
            (double)antiga.LarguraTotalPx / antiga.AlturaTotalPx, (double)item.LarguraTotalPx / item.AlturaTotalPx);
        (FotoNaLista.De(antiga) with
        {
            Item = item,
            Recorte = mantem ? antiga.Recorte : null,
            EspelharH = mantem && antiga.EspelharH,
            EspelharV = mantem && antiga.EspelharV,
        }).AplicarNoItem();

        // Girada ou cortada no editor: o quadro acompanha, no mesmo centro.
        double antes = (double)antiga.LarguraGirada / antiga.AlturaGirada, depois = (double)item.LarguraGirada / item.AlturaGirada;
        (double, double) Nova(double l, double a)
        {
            var (nl, na) = FotoEditada.Medida(l, a, antes, depois);
            return (nl, na) == (l, a) ? (l, a) : MotorLivre.CaberNaArea(nl, na, _layout.AreaUtil);
        }
        if (antiga.NaMoldura) return; // dentro de uma moldura quem manda é ela
        (item.LarguraMm, item.AlturaMm) = Nova(antiga.LarguraMm, antiga.AlturaMm);
        if (!antiga.Fixa) return;
        var m = antiga.MolduraFixa;
        var (largura, altura) = _montandoPoster ? FotoEditada.Medida(m.Largura, m.Altura, antes, depois) : Nova(m.Largura, m.Altura);
        item.MolduraFixa = new Retangulo(m.X + (m.Largura - largura) / 2, m.Y + (m.Altura - altura) / 2, largura, altura);
    }
}
