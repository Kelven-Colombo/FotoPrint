using System.Drawing.Drawing2D;
using FotoPrint.Core;

namespace FotoPrint.App;

// Molduras, como no Canva: prontas (Polaroid, bordas, coração, estrela...), personalizáveis (forma, borda, paspatur,
// base) e "Minhas molduras" salvas. Vale para todas as cópias da foto; muda ao vivo e vira um passo do Ctrl+Z.
partial class MainForm
{
    private static readonly Color[] CoresMoldura =
    [
        Color.White, Color.Black, Color.FromArgb(201, 162, 39), Color.FromArgb(139, 90, 43),
        Color.FromArgb(225, 29, 72), Color.FromArgb(236, 72, 153), Color.FromArgb(37, 99, 235), Color.FromArgb(0, 168, 120),
    ];
    private static readonly string[] NomesCoresMoldura = ["Branco", "Preto", "Dourado", "Madeira", "Vermelho", "Rosa", "Azul", "Verde"];

    /// <summary>Molduras vazias que dá para pôr na folha (nome, estilo, largura e altura em mm).</summary>
    private static readonly (string Nome, EstiloMoldura? Estilo, double L, double A)[] ModelosVazios =
    [
        ("Quadrada", null, 60, 60),
        ("Retangular em pé", null, 60, 80),
        ("Retangular deitada", null, 80, 60),
        ("Polaroid", Molduras.Prontas.First(m => m.Nome == "Polaroid"), 70, 85),
        ("Círculo", new EstiloMoldura { Nome = "Círculo", Forma = FormaMoldura.Oval }, 60, 60),
        ("Coração", new EstiloMoldura { Nome = "Coração", Forma = FormaMoldura.Coracao }, 60, 55),
        ("Estrela", new EstiloMoldura { Nome = "Estrela", Forma = FormaMoldura.Estrela }, 60, 60),
        ("Hexágono", new EstiloMoldura { Nome = "Hexágono", Forma = FormaMoldura.Hexagono }, 65, 60),
        ("Arco", new EstiloMoldura { Nome = "Arco", Forma = FormaMoldura.Arco }, 55, 75),
        ("Losango", new EstiloMoldura { Nome = "Losango", Forma = FormaMoldura.Losango }, 60, 60),
    ];

    private static string? _arquivoVazia;

    /// <summary>A "foto" cinza da moldura vazia (um desenho de foto no meio), gerada uma vez em %TEMP%.</summary>
    private static string ArquivoMolduraVazia()
    {
        if (_arquivoVazia != null && File.Exists(_arquivoVazia)) return _arquivoVazia;
        var pasta = Path.Combine(Path.GetTempPath(), "FotoPrint");
        Directory.CreateDirectory(pasta);
        var arquivo = Path.Combine(pasta, "moldura-vazia.png");
        using (var bmp = new Bitmap(1000, 1000))
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.FromArgb(226, 230, 237));
            using var traco = new Pen(Color.FromArgb(150, 160, 176), 22) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
            using (var moldura = Tema.Arredondado(new RectangleF(330, 360, 340, 280), 34)) g.DrawPath(traco, moldura);
            g.DrawEllipse(traco, 560, 410, 60, 60);
            g.DrawLines(traco, [new PointF(350, 610), new PointF(450, 500), new PointF(530, 580), new PointF(580, 535), new PointF(650, 610)]);
            bmp.Save(arquivo, System.Drawing.Imaging.ImageFormat.Png);
        }
        return _arquivoVazia = arquivo;
    }

    /// <summary>
    /// Põe uma moldura vazia na folha ativa (no ponto clicado, ou no meio), como os "Molduras" do Canva: depois é só
    /// arrastar uma foto da lista para cima dela.
    /// </summary>
    private void AdicionarMolduraVazia(EstiloMoldura? estilo, double larguraMm, double alturaMm, Point? ponto)
    {
        if (_modoPoster || !PodeMexerEntreFolhas(avisar: true)) return;
        ItemImagem vazia;
        try { vazia = ItemImagem.Carregar(ArquivoMolduraVazia()); }
        catch (Exception ex) { Registro.Erro("Moldura vazia", ex); return; }
        vazia.Vazia = true;
        vazia.NomeOriginal = "Moldura vazia" + (estilo != null ? $" ({estilo.Nome})" : "");
        vazia.MolduraEstilo = estilo;
        vazia.LarguraMm = larguraMm;
        vazia.AlturaMm = alturaMm;
        vazia.ProporcaoTravada = false;
        vazia.EncaixeProprio = Encaixe.Preencher;
        var (copiadas, posicoes) = (_copiadas, _posicoesCopiadas);
        try
        {
            _copiadas = [(vazia, 1)];
            _posicoesCopiadas = [];
            if (ponto is Point p && _preview.PontoNaFolha(p) is var (folha, mm)) { _paginaAtual = folha; _pontoColar = mm; }
            if (!EditandoPagina) _swEditar.Checked = true;
            if (!ColarNaFolhaAtiva()) { _itens.Add(vazia); RecriarLinhas(); Recalcular(); }
        }
        finally
        {
            (_copiadas, _posicoesCopiadas) = (copiadas, posicoes);
            _pontoColar = null;
        }
        Avisar("Moldura vazia na folha: arraste uma foto da lista para dentro dela.");
    }

    /// <summary>A moldura vazia (de cima) no ponto da folha, ou null.</summary>
    private ItemImagem? MolduraVaziaEm(int folha, PointF mm) => VaziaEm(folha, mm)?.Item;

    /// <summary>A moldura vazia (de cima) no ponto da folha, com o índice da peça.</summary>
    private (ItemImagem Item, int Indice)? VaziaEm(int folha, PointF mm)
    {
        if (_modoPoster || folha < 0 || folha >= _paginas.Count) return null;
        var pecas = _paginas[folha];
        var celulas = CelulasDaPagina(folha);
        var giros = GiroDasPecas(folha);
        for (int i = Math.Min(pecas.Count, celulas.Count) - 1; i >= 0; i--)
        {
            double giro = giros != null && i < giros.Count ? giros[i] : 0;
            if (EdicaoPagina.PontoDentroGirado(celulas[i], giro, mm.X, mm.Y)) return pecas[i].Vazia ? (pecas[i], i) : null;
        }
        return null;
    }

    /// <summary>Destaca (ou apaga) a moldura vazia no ponto, enquanto algo é arrastado por cima. True = há uma.</summary>
    private bool DestacarVaziaEm(int folha, PointF mm)
    {
        if (VaziaEm(folha, mm) is not var (item, i))
        {
            _preview.MostrarMolduraAlvo(-1, null);
            return false;
        }
        var giros = GiroDasPecas(folha);
        var forma = Molduras.FormaDaPeca(Renderizador.MolduraDe(item), _presetEfetivo?.Formato ?? Formato.Retangulo);
        _preview.MostrarMolduraAlvo(folha, CelulasDaPagina(folha)[i], giros != null && i < giros.Count ? giros[i] : 0, forma);
        return true;
    }

    /// <summary>Arquivo do Windows solto em cima de uma moldura vazia: entra na lista e vai para dentro dela.</summary>
    private async Task<bool> SoltarArquivoNaMoldura(string[] arquivos, int folha, PointF mm)
    {
        if (MolduraVaziaEm(folha, mm) is not { } vazia) return false;
        var arquivo = arquivos.FirstOrDefault(a => !Projeto.EhProjeto(a) && !Directory.Exists(a));
        if (arquivo == null) return false;
        var antes = _itens.ToHashSet();
        await AdicionarArquivos([arquivo]);
        var novo = _itens.FirstOrDefault(i => !antes.Contains(i));
        if (novo == null) return true;
        _itens.Remove(novo); // ela mesma vai para a moldura (não fica uma peça a mais)
        PreencherMoldura(vazia, novo);
        return true;
    }

    /// <summary>
    /// A foto entra na moldura vazia: fica no lugar, no tamanho, na forma e na moldura dela, cortada para preencher
    /// (depois dá para ajustar com duplo clique). Um passo do Ctrl+Z.
    /// </summary>
    /// <param name="tirarOrigem">A foto veio de uma peça da folha: ela sai de lá (vai para dentro da moldura, como no Canva).</param>
    private void PreencherMoldura(ItemImagem vazia, ItemImagem foto, bool tirarOrigem = false)
    {
        int indice = _itens.IndexOf(vazia);
        if (indice < 0) return;
        if (tirarOrigem && _itens.Contains(foto))
        {
            if (foto.Copias > 1) foto.Copias--;
            else _itens.Remove(foto);
            indice = _itens.IndexOf(vazia);
        }
        var nova = FotoNaMoldura(vazia, foto);
        _itens[indice] = nova; // a vazia não é descartada: o Ctrl+Z traz de volta
        RecriarLinhas();
        Recalcular();
        SelecionarItensNaFolha([nova]);
        Avisar("Foto na moldura. Duplo clique para ajustar o enquadramento.", desfazer: true);
    }

    /// <summary>Há moldura vazia na folha ativa?</summary>
    private bool TemMolduraVaziaNaFolha() => _preview.Pecas.Any(p => p.Vazia);

    /// <summary>As fotos (sem repetir a mesma foto) entre as peças escolhidas, na ordem de leitura da folha.</summary>
    private List<int> FotosParaDistribuir(IReadOnlyList<int> indices)
    {
        var vistas = new HashSet<ItemImagem>();
        return indices.Where(i => i >= 0 && i < _preview.Pecas.Count && !_preview.Pecas[i].Vazia)
            .OrderBy(i => i, Comparer<int>.Create((a, b) => CompararLeitura(_preview.CelulasNaTela, a, b)))
            .Where(i => vistas.Add(_preview.Pecas[i])).ToList();
    }

    /// <summary>Ordem de leitura: de cima para baixo (mesma fileira = centros a menos de meia altura) e da esquerda para a direita.</summary>
    private static int CompararLeitura(IReadOnlyList<Retangulo>? celulas, int a, int b)
    {
        if (celulas == null || a >= celulas.Count || b >= celulas.Count) return a.CompareTo(b);
        var (ra, rb) = (celulas[a], celulas[b]);
        double ya = ra.Y + ra.Altura / 2, yb = rb.Y + rb.Altura / 2;
        if (Math.Abs(ya - yb) > Math.Min(ra.Altura, rb.Altura) / 2) return ya.CompareTo(yb);
        return (ra.X + ra.Largura / 2).CompareTo(rb.X + rb.Largura / 2);
    }

    /// <summary>
    /// "Distribuir nas molduras" (menu da peça): uma foto escolhida vai para TODAS as molduras vazias da folha ativa;
    /// várias fotos vão uma em cada moldura, na ordem de leitura. Avisa se sobram molduras ou fotos. As fotos soltas
    /// que entraram numa moldura saem do lugar de antes (as que já estavam numa moldura ficam). Um passo do Ctrl+Z.
    /// </summary>
    private void DistribuirNasMolduras(IReadOnlyList<int> indices)
    {
        if (_modoPoster || !PodeMexerEntreFolhas(avisar: true)) return;
        var fotosIdx = FotosParaDistribuir(indices);
        var vaziasIdx = Enumerable.Range(0, _preview.Pecas.Count).Where(i => _preview.Pecas[i].Vazia)
            .OrderBy(i => i, Comparer<int>.Create((a, b) => CompararLeitura(_preview.CelulasNaTela, a, b))).ToList();
        if (fotosIdx.Count == 0 || vaziasIdx.Count == 0) { Avisar("Não há moldura vazia nesta folha."); return; }
        _preview.CancelarRecorte();
        int p = FolhaAtivaValida;
        var mapa = FixarTodasAsFolhas(); // cada peça vira uma entrada fixa (cópia 1), no lugar onde está
        var fotos = fotosIdx.Select(i => mapa.GetValueOrDefault((p, i))).OfType<ItemImagem>().ToList();
        var vazias = vaziasIdx.Select(i => mapa.GetValueOrDefault((p, i))).OfType<ItemImagem>().ToList();
        if (fotos.Count == 0 || vazias.Count == 0) return;

        bool umaSo = fotos.Count == 1;
        int pares = umaSo ? vazias.Count : Math.Min(fotos.Count, vazias.Count);
        var novas = new List<ItemImagem>();
        var usadas = new HashSet<ItemImagem>();
        for (int k = 0; k < pares; k++)
        {
            var foto = umaSo ? fotos[0] : fotos[k];
            int j = _itens.IndexOf(vazias[k]);
            if (j < 0) continue;
            var nova = FotoNaMoldura(vazias[k], foto);
            _itens[j] = nova; // a vazia não é descartada: o Ctrl+Z traz de volta
            novas.Add(nova);
            usadas.Add(foto);
        }
        // A foto solta que foi para a(s) moldura(s) sai de onde estava (senão sairia impressa duas vezes).
        foreach (var foto in usadas)
            if (!foto.NaMoldura) _itens.Remove(foto);
        RecriarLinhas();
        Recalcular();
        SelecionarItensNaFolha(novas);

        string texto = umaSo ? $"Foto copiada para {pares} moldura{(pares == 1 ? "" : "s")}."
            : fotos.Count > vazias.Count
                ? $"{pares} fotos nas molduras. Faltam molduras: {fotos.Count - vazias.Count} foto{(fotos.Count - vazias.Count == 1 ? " ficou" : "s ficaram")} de fora."
            : vazias.Count > fotos.Count
                ? $"{pares} fotos nas molduras. Sobraram {vazias.Count - fotos.Count} moldura{(vazias.Count - fotos.Count == 1 ? "" : "s")} vazia{(vazias.Count - fotos.Count == 1 ? "" : "s")}."
            : $"{pares} fotos nas molduras.";
        Avisar(texto, desfazer: true);
    }

    /// <summary>Uma cópia da foto no lugar, tamanho, forma e moldura da vazia, cortada para preencher.</summary>
    private ItemImagem FotoNaMoldura(ItemImagem vazia, ItemImagem foto)
    {
        var nova = foto.CriarCopia();
        nova.Vazia = false;
        nova.NaMoldura = true;
        nova.Copias = vazia.Copias;
        nova.MolduraEstilo = vazia.MolduraEstilo;
        nova.Arredondar = vazia.Arredondar;
        nova.LarguraMm = vazia.LarguraMm;
        nova.AlturaMm = vazia.AlturaMm;
        nova.ProporcaoTravada = false;
        nova.ProntaLarguraMm = vazia.ProntaLarguraMm;
        nova.ProntaAlturaMm = vazia.ProntaAlturaMm;
        nova.FolhaFixa = vazia.FolhaFixa;
        nova.MolduraFixa = vazia.MolduraFixa;
        nova.GiroFixo = vazia.GiroFixo;
        nova.Grupo = vazia.Grupo;
        nova.Bloqueada = vazia.Bloqueada;
        nova.DeslocX = nova.DeslocY = 0;
        var geral = _swCortar.Checked ? Encaixe.Preencher : Encaixe.Ajustar;
        nova.EncaixeProprio = geral == Encaixe.Preencher ? null : Encaixe.Preencher;
        return nova;
    }

    /// <summary>A moldura vazia que fica no lugar de uma foto emoldurada (mesmo lugar, tamanho, forma e moldura).</summary>
    private static ItemImagem? VaziaNoLugarDe(ItemImagem foto)
    {
        ItemImagem vazia;
        try { vazia = ItemImagem.Carregar(ArquivoMolduraVazia()); }
        catch (Exception ex) { Registro.Erro("Moldura vazia", ex); return null; }
        vazia.Vazia = true;
        vazia.NomeOriginal = "Moldura vazia" + (foto.MolduraEstilo != null ? $" ({foto.MolduraEstilo.Nome})" : "");
        vazia.Copias = 1;
        vazia.MolduraEstilo = foto.MolduraEstilo;
        vazia.Arredondar = foto.Arredondar;
        vazia.LarguraMm = foto.LarguraMm;
        vazia.AlturaMm = foto.AlturaMm;
        vazia.ProporcaoTravada = false;
        vazia.ProntaLarguraMm = foto.ProntaLarguraMm;
        vazia.ProntaAlturaMm = foto.ProntaAlturaMm;
        vazia.FolhaFixa = foto.FolhaFixa;
        vazia.MolduraFixa = foto.MolduraFixa;
        vazia.GiroFixo = foto.GiroFixo;
        vazia.Grupo = foto.Grupo;
        vazia.Bloqueada = foto.Bloqueada;
        vazia.ContornoProprio = foto.ContornoProprio;
        vazia.EncaixeProprio = Encaixe.Preencher;
        return vazia;
    }

    /// <summary>
    /// Delete numa foto que está dentro de uma moldura (como no Canva): sai só a foto, a moldura fica vazia no mesmo
    /// lugar. As outras peças selecionadas (sem moldura) são excluídas como sempre. Um passo do Ctrl+Z.
    /// </summary>
    /// <returns>False = nenhuma peça da seleção estava numa moldura (o excluir normal segue).</returns>
    private bool EsvaziarMolduras(IReadOnlyList<int> indices)
    {
        var emolduradas = indices.Where(i => i >= 0 && i < _preview.Pecas.Count && _preview.Pecas[i].NaMoldura).ToList();
        if (emolduradas.Count == 0 || _modoPoster) return false;
        _preview.CancelarRecorte();
        var resto = indices.Except(emolduradas).ToList();
        int trocadas = 0;
        foreach (var foto in emolduradas.Select(i => _preview.Pecas[i]).Distinct().ToList())
        {
            int k = _itens.IndexOf(foto);
            if (k < 0 || VaziaNoLugarDe(foto) is not { } vazia) continue;
            if (foto.Copias > 1)
            {
                // Várias cópias na grade: só uma vira moldura vazia (entra logo depois, no lugar seguinte).
                foto.Copias--;
                _itens.Insert(k + 1, vazia);
            }
            else _itens[k] = vazia; // a foto não é descartada: o Ctrl+Z traz de volta
            trocadas++;
        }
        if (trocadas == 0) return false;
        RecriarLinhas();
        Recalcular();
        // As peças sem moldura da mesma seleção: as posições continuam as mesmas (a vazia tem o tamanho da foto).
        if (resto.Count > 0) { RemoverSelecao(resto); return true; }
        _preview.LimparSelecao();
        Avisar(trocadas == 1 ? "Foto tirada da moldura. Delete de novo exclui a moldura." : $"{trocadas} fotos tiradas das molduras.", desfazer: true);
        return true;
    }

    /// <summary>
    /// "Desanexar a foto da moldura" (como no Canva): a moldura fica vazia no lugar e a foto vira uma peça solta por
    /// cima, no tamanho em que aparecia (sem a forma e sem a moldura), um pouco deslocada para dar para ver as duas.
    /// </summary>
    private void DesanexarDaMoldura(int indice)
    {
        if (_modoPoster || indice < 0 || indice >= _preview.Pecas.Count || !_preview.Pecas[indice].NaMoldura) return;
        if (!PodeMexerEntreFolhas(avisar: true)) return;
        _preview.CancelarRecorte();
        int p = FolhaAtivaValida;
        var mapa = FixarTodasAsFolhas(); // cada peça vira uma entrada fixa (cópia 1), no lugar onde está
        if (!mapa.TryGetValue((p, indice), out var foto) || VaziaNoLugarDe(foto) is not { } vazia) return;
        int k = _itens.IndexOf(foto);
        if (k < 0) return;
        _itens[k] = vazia;

        // A foto solta: o tamanho em que ela aparecia dentro da moldura (cobrindo o quadro), na proporção dela.
        var quadro = foto.MolduraFixa;
        double pl = Math.Max(1, foto.Rotacao % 180 == 0 ? foto.LarguraPx : foto.AlturaPx);
        double pa = Math.Max(1, foto.Rotacao % 180 == 0 ? foto.AlturaPx : foto.LarguraPx);
        double escala = Math.Max(quadro.Largura / pl, quadro.Altura / pa);
        double l = pl * escala, a = pa * escala;
        double cx = quadro.X + quadro.Largura / 2 + 5, cy = quadro.Y + quadro.Altura / 2 + 5;
        foto.NaMoldura = false;
        foto.MolduraEstilo = null;
        foto.Arredondar = 0;
        foto.EncaixeProprio = null;
        foto.DeslocX = foto.DeslocY = 0;
        foto.Grupo = 0;
        foto.Bloqueada = false;
        foto.ProporcaoTravada = true;
        foto.ProntaLarguraMm = foto.ProntaAlturaMm = 0;
        GravarMolduraFixa(foto, new Retangulo(cx - l / 2, cy - a / 2, l, a)); // nos prontos vira a medida própria
        _itens.Insert(k + 1, foto); // por cima da moldura
        RecriarLinhas();
        Recalcular();
        SelecionarItensNaFolha([foto]);
        Avisar("Foto desanexada: a moldura ficou vazia embaixo dela.", desfazer: true);
    }

    /// <summary>Estilo copiado com Ctrl+Alt+C (como o "Copiar estilo" do Canva): moldura, cantos e foto no quadro.</summary>
    private sealed record EstiloPeca(EstiloMoldura? Moldura, double Arredondar, Encaixe? Encaixe);
    private EstiloPeca? _estiloCopiado;

    private void CopiarEstilo(IReadOnlyList<int> indices)
    {
        var item = indices.Where(i => i < _preview.Pecas.Count).Select(i => _preview.Pecas[i]).FirstOrDefault();
        if (item == null) return;
        // Esticada não entra (deformaria a outra foto); o resto vai como está.
        _estiloCopiado = new EstiloPeca(item.MolduraEstilo, item.Arredondar, item.EncaixeProprio == Encaixe.Esticar ? null : item.EncaixeProprio);
        Avisar("Estilo copiado. Selecione outras fotos e cole com Ctrl+Alt+V.");
    }

    private void ColarEstilo(IReadOnlyList<int> indices)
    {
        if (_estiloCopiado is not { } e) { Avisar("Copie o estilo de uma foto antes (Ctrl+Alt+C)."); return; }
        var fotos = PecasPorFoto(indices).Select(a => a.Item).ToList();
        if (fotos.Count == 0) return;
        var sel = _preview.Selecionadas;
        foreach (var f in fotos)
        {
            f.MolduraEstilo = e.Moldura;
            f.Arredondar = e.Arredondar;
            if (f.EncaixeProprio != Encaixe.Esticar || e.Encaixe != null) f.EncaixeProprio = e.Encaixe;
        }
        Recalcular();
        _preview.Selecionar(sel);
        Avisar(fotos.Count == 1 ? "Estilo colado." : $"Estilo colado em {fotos.Count} fotos.", desfazer: true);
    }

    /// <summary>Abre a janelinha das molduras para as fotos das peças selecionadas.</summary>
    private void MostrarPopupMolduras(IReadOnlyList<ItemImagem> fotos, Control? ancora = null)
    {
        if (fotos.Count == 0) return;
        var antes = fotos.Select(f => f.MolduraEstilo).ToList();
        var sel = _preview.Selecionadas;
        var atual = fotos[0].MolduraEstilo ?? new EstiloMoldura();
        var dicas = new ToolTip();
        int largura = Tema.E(352);

        var popup = new ToolStripDropDown { Padding = new Padding(1), Renderer = new RenderizadorMenu(), BackColor = Tema.Atual.Superficie };
        var col = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(Tema.E(16), Tema.E(12), Tema.E(16), Tema.E(12)), Tag = "superficie",
        };
        var abas = new Segmentado { Opcoes = ["Prontas", "Personalizar"], Width = largura, Height = Tema.E(36), Margin = new Padding(0, 0, 0, Tema.E(10)) };
        col.Controls.Add(abas);

        // ---- Prontas ----
        var grade = new GradeMolduras { Width = largura, Margin = Padding.Empty };
        col.Controls.Add(grade);

        // ---- Personalizar ----
        var pers = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Margin = Padding.Empty, Visible = false,
        };
        col.Controls.Add(pers);
        Label Rotulo(string t, int topo = 6) => new()
        {
            Text = t, AutoSize = true, Tag = "secundario", Font = Tema.Fonte(9), Margin = new Padding(0, Tema.E(topo), 0, Tema.E(4)),
        };
        var formas = new EscolhaForma { Width = largura, Margin = Padding.Empty };
        pers.Controls.Add(Rotulo("Forma", 0));
        pers.Controls.Add(formas);
        var borda = new DeslizadorComNumero(0, 20, 0.1, 1, "mm") { Width = largura };
        var corBorda = new EscolhaCor(CoresMoldura, NomesCoresMoldura) { Margin = new Padding(0, Tema.E(4), 0, 0) };
        pers.Controls.Add(Rotulo("Borda colorida"));
        pers.Controls.Add(borda);
        pers.Controls.Add(corBorda);
        var espaco = new DeslizadorComNumero(0, 30, 0.1, 1, "mm") { Width = largura };
        var corEspaco = new EscolhaCor(CoresMoldura, NomesCoresMoldura) { Margin = new Padding(0, Tema.E(4), 0, 0) };
        pers.Controls.Add(Rotulo("Margem em volta da foto (paspatur)"));
        pers.Controls.Add(espaco);
        pers.Controls.Add(corEspaco);
        var baseMm = new DeslizadorComNumero(0, 40, 0.5, 1, "mm") { Width = largura };
        pers.Controls.Add(Rotulo("Margem a mais embaixo (como na Polaroid)"));
        pers.Controls.Add(baseMm);
        dicas.SetToolTip(borda.CampoNumero, "Espessura da borda colorida em mm (0 = sem borda)");
        dicas.SetToolTip(espaco.CampoNumero, "Espaço entre a borda e a foto, em mm (0 = a foto encosta na borda)");
        dicas.SetToolTip(baseMm.CampoNumero, "Espaço a mais embaixo, em mm (a Polaroid tem uns 12 mm)");

        var linhaSalvar = new TableLayoutPanel
        {
            ColumnCount = 2, RowCount = 1, Width = largura, Height = Tema.E(40), Margin = new Padding(0, Tema.E(12), 0, 0),
        };
        linhaSalvar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        linhaSalvar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var nome = new TextBox { Dock = DockStyle.Fill, PlaceholderText = "Nome da moldura", Margin = new Padding(0, Tema.E(4), Tema.E(8), 0) };
        var salvar = new Botao { Text = "💾  Salvar nas minhas", Estilo = EstiloBotao.Secundario, Height = Tema.E(34), AutoSize = true, Margin = Padding.Empty };
        dicas.SetToolTip(salvar, "Guarda esta moldura em \"Minhas molduras\", para usar de novo");
        linhaSalvar.Controls.Add(nome, 0, 0);
        linhaSalvar.Controls.Add(salvar, 1, 0);
        pers.Controls.Add(linhaSalvar);

        var tirar = new Botao { Text = "✕  Tirar a moldura", Estilo = EstiloBotao.Fantasma, Width = largura, Height = Tema.E(34), Margin = new Padding(0, Tema.E(10), 0, 0) };
        col.Controls.Add(tirar);

        var host = new ToolStripControlHost(col) { AutoSize = false, Margin = Padding.Empty, Padding = Padding.Empty };
        bool mostrando = false;
        void MostrarValores()
        {
            mostrando = true;
            formas.Forma = atual.Forma;
            borda.Valor = atual.BordaMm;
            corBorda.Cor = Color.FromArgb(atual.BordaCor);
            espaco.Valor = atual.EspacoMm;
            corEspaco.Cor = Color.FromArgb(atual.EspacoCor);
            baseMm.Valor = atual.BaseMm;
            grade.Atual = atual;
            mostrando = false;
        }
        void Aplicar(EstiloMoldura m, bool mostrar = true)
        {
            atual = m;
            var valendo = m.Vazia ? null : m;
            foreach (var f in fotos) f.MolduraEstilo = valendo;
            if (mostrar) MostrarValores();
            else grade.Atual = atual;
            _preview.Invalidate();
            PedirMiniaturas();
        }
        void Mexeu(Func<EstiloMoldura, EstiloMoldura> mudar)
        {
            if (mostrando) return;
            Aplicar(mudar(atual) with { Nome = "" }, mostrar: false);
        }
        formas.Escolheu += f => Mexeu(m => m with { Forma = f });
        borda.Mudou += v => Mexeu(m => m with { BordaMm = v });
        espaco.Mudou += v => Mexeu(m => m with { EspacoMm = v });
        baseMm.Mudou += v => Mexeu(m => m with { BaseMm = v });
        corBorda.Escolheu += c => Mexeu(m => m with { BordaCor = c.ToArgb(), BordaMm = m.BordaMm > 0 ? m.BordaMm : 3 });
        corEspaco.Escolheu += c => Mexeu(m => m with { EspacoCor = c.ToArgb(), EspacoMm = m.TemMargem ? m.EspacoMm : 3 });
        foreach (var e in new[] { corBorda, corEspaco })
            e.DialogoAberto += aberto => { popup.AutoClose = !aberto; if (_popupFiltro != null) _popupFiltro.Pausado = aberto; };
        foreach (var d in new[] { borda, espaco, baseMm })
            d.CampoNumero.KeyDown += (_, e) => { if (e.KeyCode is Keys.Enter or Keys.Escape) popup.Close(); };

        void Itens() => grade.Definir(Molduras.Prontas, _config.MinhasMolduras);
        grade.Escolheu += m => Aplicar(m ?? new EstiloMoldura());
        grade.ExcluirPedido += m =>
        {
            _config.MinhasMolduras.Remove(m);
            SalvarConfig();
            Itens();
            Redimensionar();
        };
        salvar.Click += (_, _) =>
        {
            string n = nome.Text.Trim();
            if (n.Length == 0) n = $"Minha moldura {_config.MinhasMolduras.Count + 1}";
            var nova = atual with { Nome = n };
            _config.MinhasMolduras.RemoveAll(m => string.Equals(m.Nome, n, StringComparison.CurrentCultureIgnoreCase));
            _config.MinhasMolduras.Add(nova);
            SalvarConfig();
            nome.Text = "";
            Itens();
            abas.Selecionado = 0;
            TrocarAba();
            Avisar($"Moldura \"{n}\" salva em Minhas molduras.");
        };
        tirar.Click += (_, _) => { Aplicar(new EstiloMoldura()); popup.Close(); };

        void Redimensionar()
        {
            col.PerformLayout();
            host.Size = col.PreferredSize;
            popup.Size = new Size(host.Width + popup.Padding.Horizontal, host.Height + popup.Padding.Vertical);
        }
        void TrocarAba()
        {
            col.SuspendLayout();
            grade.Visible = abas.Selecionado == 0;
            pers.Visible = abas.Selecionado == 1;
            col.ResumeLayout();
            Redimensionar();
        }
        abas.Escolheu += (_, _) => TrocarAba();

        Itens();
        MostrarValores();
        Tema.Aplicar(col);
        col.BackColor = Tema.Atual.Superficie;
        popup.Items.Add(host);
        Redimensionar();
        popup.Closed += (_, _) =>
        {
            bool mudou = !fotos.Select(f => f.MolduraEstilo).SequenceEqual(antes);
            BeginInvoke(() =>
            {
                popup.Dispose();
                dicas.Dispose();
                if (!mudou) return;
                Recalcular();
                _preview.Selecionar(sel);
            });
        };
        FecharMenuAberto();
        if (ancora != null) MostrarPopupProtegido(popup, ancora, new Point(0, ancora.Height + 2));
        else MostrarPopupNoMouse(popup);
    }
}

/// <summary>Cartões das molduras (prontas + "Minhas molduras"), com uma foto de exemplo dentro de cada uma.</summary>
sealed class GradeMolduras : Control
{
    private readonly List<(EstiloMoldura? M, bool Minha)> _itens = [];
    private int _sobre = -1;
    private readonly ToolTip _dica = new();
    private int _topoMinhas = -1;
    private EstiloMoldura? _atual;
    public EstiloMoldura? Atual { get => _atual; set { _atual = value; Invalidate(); } }
    public event Action<EstiloMoldura?>? Escolheu;
    public event Action<EstiloMoldura>? ExcluirPedido;
    protected override void ScaleControl(SizeF factor, BoundsSpecified specified) { }

    private const int Colunas = 5;
    private int Celula => Width / Colunas;
    private int AlturaCelula => Tema.E(96);
    private int Titulo => Tema.E(22);

    public GradeMolduras()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Cursor = Cursors.Hand;
    }

    public void Definir(IEnumerable<EstiloMoldura> prontas, IEnumerable<EstiloMoldura> minhas)
    {
        _itens.Clear();
        _itens.Add((null, false));
        _itens.AddRange(prontas.Select(m => ((EstiloMoldura?)m, false)));
        _itens.AddRange(minhas.Select(m => ((EstiloMoldura?)m, true)));
        int prontasLinhas = (int)Math.Ceiling((1 + prontas.Count()) / (double)Colunas);
        int minhasN = minhas.Count();
        _topoMinhas = minhasN > 0 ? Titulo + prontasLinhas * AlturaCelula + Tema.E(6) : -1;
        int minhasLinhas = (int)Math.Ceiling(minhasN / (double)Colunas);
        Height = Titulo + prontasLinhas * AlturaCelula + (minhasN > 0 ? Tema.E(6) + Titulo + minhasLinhas * AlturaCelula : 0);
        Invalidate();
    }

    private Rectangle Caixa(int i)
    {
        int prontas = _itens.Count(t => !t.Minha);
        bool minha = i >= prontas;
        int k = minha ? i - prontas : i;
        int topo = minha ? _topoMinhas + Titulo : Titulo;
        return new Rectangle(k % Colunas * Celula, topo + k / Colunas * AlturaCelula, Celula, AlturaCelula);
    }

    private int Indice(Point p)
    {
        for (int i = 0; i < _itens.Count; i++) if (Caixa(i).Contains(p)) return i;
        return -1;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int i = Indice(e.Location);
        if (i == _sobre) return;
        _sobre = i;
        Invalidate();
        string dica = i < 0 ? "" : _itens[i].M is { } m ? m.Nome + (_itens[i].Minha ? " (botão direito: excluir)" : "") : "Sem moldura";
        _dica.SetToolTip(this, dica);
    }

    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _sobre = -1; Invalidate(); }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        int i = Indice(e.Location);
        if (i < 0) return;
        if (e.Button == MouseButtons.Right && _itens[i].Minha && _itens[i].M is { } minha) ExcluirPedido?.Invoke(minha);
        else if (e.Button == MouseButtons.Left) Escolheu?.Invoke(_itens[i].M);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var p = Tema.Atual;
        g.Clear(Parent?.BackColor ?? p.Superficie);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var fonteTitulo = Tema.Fonte(9, FontStyle.Bold);
        TextRenderer.DrawText(g, "Prontas", fonteTitulo, new Point(0, 0), p.TextoSecundario);
        if (_topoMinhas >= 0)
            TextRenderer.DrawText(g, "Minhas molduras", fonteTitulo, new Point(0, _topoMinhas), p.TextoSecundario);
        var atual = Atual is { Vazia: false } a ? a.SemNome : null;
        var fonte = Tema.Fonte(8);
        for (int i = 0; i < _itens.Count; i++)
        {
            var caixa = Caixa(i);
            var (m, _) = _itens[i];
            bool escolhida = (m is { Vazia: false } ? m.SemNome : null) == atual;
            int lado = Tema.E(52);
            var amostra = new Rectangle(caixa.X + (caixa.Width - lado) / 2, caixa.Y + Tema.E(4), lado, lado);
            var fundo = Rectangle.Inflate(amostra, Tema.E(4), Tema.E(4));
            using (var forma = Tema.Arredondado(fundo, Tema.E(8)))
            {
                using (var b = new SolidBrush(i == _sobre ? p.SuperficieHover : p.CartaoInterno)) g.FillPath(b, forma);
                if (escolhida || i == _sobre)
                    using (var pen = new Pen(escolhida ? p.Foco : p.ContornoHover, Tema.E(2))) g.DrawPath(pen, forma);
            }
            DesenharAmostra(g, m, amostra);
            TextRenderer.DrawText(g, m?.Nome ?? "Sem moldura", fonte,
                new Rectangle(caixa.X + 2, amostra.Bottom + Tema.E(5), caixa.Width - 4, Tema.E(30)), p.Texto,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }
    }

    /// <summary>Uma peça de 6 × 6 cm com a moldura e uma "foto" de exemplo (céu e morro), na escala da caixa.</summary>
    public static void DesenharAmostra(Graphics g, EstiloMoldura? m, RectangleF caixa)
    {
        var estado = g.Save();
        g.TranslateTransform(caixa.X, caixa.Y);
        float escala = caixa.Width / 60f;
        g.ScaleTransform(escala, escala);
        var peca = new Retangulo(0, 0, 60, 60);
        var estilo = m is { Vazia: false } ? m : null;
        var forma = Molduras.FormaDaPeca(estilo, Formato.Retangulo);
        if (estilo != null) Renderizador.PintarMoldura(g, estilo, forma, peca, 0);
        var area = Molduras.AreaDaFoto(estilo, peca);
        using (var clip = Renderizador.CaminhoForma(forma, area))
        {
            g.SetClip(clip, CombineMode.Intersect);
            var r = new RectangleF((float)area.X, (float)area.Y, (float)area.Largura, (float)area.Altura);
            using (var ceu = new LinearGradientBrush(r, Color.FromArgb(125, 180, 235), Color.FromArgb(200, 225, 248), 90f)) g.FillRectangle(ceu, r);
            using (var sol = new SolidBrush(Color.FromArgb(255, 205, 80)))
                g.FillEllipse(sol, r.X + r.Width * 0.62f, r.Y + r.Height * 0.16f, r.Width * 0.2f, r.Width * 0.2f);
            using (var morro = new SolidBrush(Color.FromArgb(70, 150, 95)))
                g.FillPolygon(morro, [new PointF(r.X, r.Bottom), new PointF(r.X, r.Y + r.Height * 0.7f),
                    new PointF(r.X + r.Width * 0.35f, r.Y + r.Height * 0.48f), new PointF(r.X + r.Width * 0.7f, r.Y + r.Height * 0.72f),
                    new PointF(r.Right, r.Y + r.Height * 0.6f), new PointF(r.Right, r.Bottom)]);
        }
        g.Restore(estado);
        // Peça sem moldura (ou de fundo branco): contorno fino para o branco não sumir no cartão.
        using var borda = new Pen(Color.FromArgb(60, 0, 0, 0));
        if (m is not { Forma: not FormaMoldura.Retangulo }) g.DrawRectangle(borda, caixa.X, caixa.Y, caixa.Width, caixa.Height);
    }
}

/// <summary>Escolha da forma da moldura: um botão com o desenho de cada forma.</summary>
sealed class EscolhaForma : Control
{
    private static readonly FormaMoldura[] Formas = Enum.GetValues<FormaMoldura>();
    private int _sobre = -1;
    private readonly ToolTip _dica = new();
    private FormaMoldura _forma;
    public FormaMoldura Forma { get => _forma; set { _forma = value; Invalidate(); } }
    public event Action<FormaMoldura>? Escolheu;
    protected override void ScaleControl(SizeF factor, BoundsSpecified specified) { }

    public EscolhaForma()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Height = Tema.E(44);
        Cursor = Cursors.Hand;
    }

    private int Passo => Width / Formas.Length;
    private int Indice(Point p) => p.X / Math.Max(1, Passo) is int i && i < Formas.Length && p.Y >= 0 && p.Y < Height ? i : -1;

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int i = Indice(e.Location);
        if (i == _sobre) return;
        _sobre = i;
        Invalidate();
        _dica.SetToolTip(this, i < 0 ? "" : Molduras.NomeDaForma(Formas[i]));
    }

    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _sobre = -1; Invalidate(); }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        int i = Indice(e.Location);
        if (i < 0 || e.Button != MouseButtons.Left) return;
        Forma = Formas[i];
        Escolheu?.Invoke(Forma);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var p = Tema.Atual;
        g.Clear(Parent?.BackColor ?? p.Superficie);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        for (int i = 0; i < Formas.Length; i++)
        {
            var caixa = new Rectangle(i * Passo + Tema.E(3), Tema.E(2), Passo - Tema.E(6), Height - Tema.E(4));
            bool escolhida = Formas[i] == Forma;
            using (var fundo = Tema.Arredondado(caixa, Tema.E(8)))
            {
                using (var b = new SolidBrush(escolhida ? p.LigadoFundo : i == _sobre ? p.SuperficieHover : p.CartaoInterno)) g.FillPath(b, fundo);
                using var pen = new Pen(escolhida ? p.LigadoBorda : i == _sobre ? p.ContornoHover : p.BordaCartao, escolhida || i == _sobre ? Tema.E(2) : 1);
                g.DrawPath(pen, fundo);
            }
            int lado = Tema.E(22);
            var r = new Retangulo(caixa.X + (caixa.Width - lado) / 2.0, caixa.Y + (caixa.Height - lado) / 2.0, lado, lado);
            using var path = Renderizador.CaminhoForma(Formas[i], r, Formas[i] == FormaMoldura.Retangulo ? Tema.E(3) : 0);
            using var traco = new Pen(escolhida ? p.LigadoTexto : p.Texto, Tema.E(2)) { LineJoin = LineJoin.Round };
            g.DrawPath(traco, path);
        }
    }
}
