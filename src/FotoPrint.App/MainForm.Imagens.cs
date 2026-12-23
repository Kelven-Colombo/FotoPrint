using FotoPrint.Core;

namespace FotoPrint.App;

sealed partial class MainForm
{
    // ---------------- Imagens ----------------

    private async Task EscolherArquivos()
    {
        using var dlg = new OpenFileDialog
        {
            Title = "Adicionar imagens ou PDF",
            Multiselect = true,
            Filter = "Imagens e PDF|*.jpg;*.jpeg;*.png;*.webp;*.bmp;*.gif;*.tif;*.tiff;*.pdf|Imagens|*.jpg;*.jpeg;*.png;*.webp;*.bmp;*.gif;*.tif;*.tiff|PDF|*.pdf|Todos os arquivos|*.*",
        };
        if (dlg.ShowDialog(this) == DialogResult.OK)
            await AdicionarArquivos(dlg.FileNames);
    }

    /// <summary>Pastas viram as imagens e PDFs que estão dentro delas (sem subpastas), em ordem de nome.</summary>
    private static IEnumerable<string> ExpandirPastas(IEnumerable<string> caminhos)
    {
        foreach (var caminho in caminhos)
        {
            if (Directory.Exists(caminho))
            {
                IEnumerable<string> arquivos;
                try { arquivos = Directory.EnumerateFiles(caminho).Where(c => ItemImagem.Suportado(c) || PaginasPdf.EhPdf(c)).Order(StringComparer.CurrentCultureIgnoreCase).ToList(); }
                catch (Exception) { arquivos = []; }
                foreach (var a in arquivos) yield return a;
            }
            else yield return caminho;
        }
    }

    private async Task AdicionarArquivos(IEnumerable<string> caminhos)
    {
        // Um projeto .fotoprint (duplo clique, arrastar, botão direito) abre o projeto em vez de virar foto.
        var lista = caminhos.ToList();
        var projeto = lista.FirstOrDefault(Projeto.EhProjeto);
        if (projeto != null)
        {
            // Esta aba já tem trabalho? O projeto abre numa aba nova (trabalhos independentes).
            if (!Vazia && Janelas.Atual != null) Janelas.Atual.NovaJanela([projeto], this);
            else await AbrirProjeto(projeto);
            lista = lista.Where(c => !Projeto.EhProjeto(c)).ToList();
            if (lista.Count == 0) return;
        }
        caminhos = lista;

        var falhas = new List<string>();
        var arquivos = ExpandirPastas(caminhos).ToList();

        // PDF: cada página vira uma imagem e entra na lista como uma foto, na ordem.
        var paginasPdf = new Dictionary<string, PaginasPdf.Pagina>(StringComparer.OrdinalIgnoreCase);
        if (arquivos.Any(PaginasPdf.EhPdf))
        {
            var expandidos = new List<string>();
            foreach (var c in arquivos)
            {
                if (!PaginasPdf.EhPdf(c)) { expandidos.Add(c); continue; }
                string nome = Path.GetFileName(c);
                try
                {
                    var paginas = await Task.Run(() => PaginasPdf.Converter(c,
                        (p, t) => NaTela(() => _resumoLista.Text = t > 1 ? $"Lendo {nome}: página {p} de {t}..." : $"Lendo {nome}...")));
                    foreach (var p in paginas) { paginasPdf[p.Arquivo] = p; expandidos.Add(p.Arquivo); }
                    if (paginas.Count == 0) falhas.Add(nome);
                }
                catch (Exception ex)
                {
                    Registro.Erro("Abrir PDF " + c, ex);
                    falhas.Add(nome + " (PDF protegido por senha ou com problema)");
                }
                if (IsDisposed) return;
            }
            arquivos = expandidos;
        }
        // Abre várias fotos ao mesmo tempo (até 4), mas entram na lista na ordem certa.
        using var limite = new SemaphoreSlim(Math.Clamp(Environment.ProcessorCount - 1, 1, 4));
        var carregando = arquivos.Select(c => File.Exists(c) && ItemImagem.Suportado(c)
            ? Task.Run(async () =>
            {
                await limite.WaitAsync();
                try { return ItemImagem.Carregar(c); }
                finally { limite.Release(); }
            })
            : null).ToList();
        bool posterVazio = _montandoPoster && !_itens.Any(i => i.Fixa);
        int fotosAntes = _itens.Count;
        _historicoSuspenso++; // várias fotos de uma vez = um passo só no Ctrl+Z
        try
        {
            // Antes das fotos entrarem, para o lote inteiro (PDF e imagens) já nascer em folha inteira.
            if (paginasPdf.Count > 0 && PdfComecaEmFolhaInteira()) ComecarEmFolhaInteira();
            for (int i = 0; i < arquivos.Count; i++)
            {
                var caminho = arquivos[i];
                if (carregando[i] is not Task<ItemImagem> tarefa)
                {
                    falhas.Add(Path.GetFileName(caminho));
                    continue;
                }
                try
                {
                    _resumoLista.Text = arquivos.Count > 1 ? $"Abrindo {i + 1} de {arquivos.Count}..." : $"Abrindo {Path.GetFileName(caminho)}...";
                    var item = await tarefa;
                    if (IsDisposed) { item.Dispose(); return; }
                    if (paginasPdf.TryGetValue(caminho, out var pagina))
                    {
                        // Página de PDF: nome do PDF na lista e medida natural = tamanho real da página.
                        item.NomeOriginal = pagina.Nome;
                        item.DpiDaMedida = pagina.Dpi;
                        item.PaginaPdf = true;
                    }
                    _itens.Add(item);
                    AdicionarLinha(item);
                    Recalcular();
                }
                catch
                {
                    falhas.Add(Path.GetFileName(caminho));
                }
            }
            PerguntarSeChegaramVarias(_itens.Count - fotosAntes, posterVazio);
        }
        finally
        {
            _historicoSuspenso--;
        }
        if (IsDisposed) return;
        RegistrarEstado();
        AtualizarResumo();
        if (falhas.Count > 0)
        {
            MessageBox.Show(this,
                "Estes arquivos não foram abertos (não são imagens nem PDF, ou estão com problema):\n\n" +
                string.Join("\n", falhas.Take(15)) + (falhas.Count > 15 ? $"\n... e mais {falhas.Count - 15}" : ""),
                "FotoPrint", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    /// <summary>
    /// PDF abre em folha inteira (pedido de 22/12/2026): a página vira uma folha, sem ser arrumada no Livre. Só quando
    /// chega o primeiro PDF e a aba Fotos ainda está no Livre intocado (é o modo em que o programa abre). Tamanho já
    /// escolhido, folha já arrumada à mão ou volta ao Livre com o PDF na lista: vale a escolha da pessoa.
    /// </summary>
    private bool PdfComecaEmFolhaInteira() =>
        ModoAtual == 0 && _modoTamanho == ModoElementos && !_itens.Any(i => i.PaginaPdf) && !LivreArrumadoAMao();

    /// <summary>Alguma coisa do Livre foi mexida pela pessoa: posição, giro, folha em branco ou medida de uma foto.</summary>
    private bool LivreArrumadoAMao()
    {
        if (_folhasEmBranco.Count > 0 || _ajustes.Count > 0 || _girosPeca.Count > 0) return true;
        return _itens.Any(i =>
        {
            if (i.Fixa) return true;
            var (l, a) = i.MedidaNatural(_layout.AreaUtil);
            return i.LarguraMm > 0 && (Math.Abs(i.LarguraMm - l) > 0.01 || Math.Abs(i.AlturaMm - a) > 0.01);
        });
    }

    private void ComecarEmFolhaInteira()
    {
        if (_presets.FirstOrDefault(p => p.Protegido && p.Nome == PresetsFabrica.Inicial) is not { } folhaInteira) return;
        SelecionarPreset(folhaInteira);
        Avisar("PDF em folha inteira. Para juntar na mesma folha: Layout da folha → Livre.", ms: 7000);
    }
}
