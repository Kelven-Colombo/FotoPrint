using System.Drawing.Printing;
using FotoPrint.Core;

namespace FotoPrint.App;

static class Impressao
{
    // Regra: o programa NUNCA é o gargalo de qualidade na impressão. As fotos vão na resolução original
    // e quem decide a qualidade final é o driver (Preferências da impressora). Para não estourar a memória,
    // fica no máximo ~2 fotos em tamanho real abertas por vez (FotosDaFolha).

    public static List<string> ListarImpressoras()
    {
        var lista = new List<string>();
        try { foreach (string nome in PrinterSettings.InstalledPrinters) lista.Add(nome); }
        catch (Exception ex) { Registro.Erro("Lista de impressoras", ex); } // serviço de impressão do Windows parado
        return lista;
    }

    /// <summary>Impressora padrão do Windows (pergunta direto ao spooler: o "new PrinterSettings()" demorava até 1 s).</summary>
    public static string? ImpressoraPadrao()
    {
        try
        {
            int tamanho = 0;
            GetDefaultPrinter(null, ref tamanho);
            if (tamanho <= 0) return null;
            var nome = new System.Text.StringBuilder(tamanho);
            return GetDefaultPrinter(nome, ref tamanho) ? nome.ToString() : null;
        }
        catch { return null; }
    }

    [System.Runtime.InteropServices.DllImport("winspool.drv", CharSet = System.Runtime.InteropServices.CharSet.Unicode, EntryPoint = "GetDefaultPrinterW")]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static extern bool GetDefaultPrinter(System.Text.StringBuilder? nome, ref int tamanho);

    /// <summary>Tamanho de papel do driver com as mesmas medidas (±1 mm), ou um tamanho personalizado.</summary>
    public static PaperSize AcharPapel(PrinterSettings ps, Papel papel)
    {
        foreach (PaperSize p in ps.PaperSizes)
        {
            double l = Medidas.CentesimosDePolegadaParaMm(p.Width);
            double a = Medidas.CentesimosDePolegadaParaMm(p.Height);
            if (Math.Abs(l - papel.LarguraMm) < 1 && Math.Abs(a - papel.AlturaMm) < 1) return p;
        }
        return new PaperSize(papel.Nome,
            (int)Math.Round(papel.LarguraMm / Medidas.MmPorPolegada * 100),
            (int)Math.Round(papel.AlturaMm / Medidas.MmPorPolegada * 100));
    }

    /// <summary>
    /// Usa o papel escolhido no driver se ele tiver as medidas do papel do preset
    /// (ex.: "A4 (sem margens)"); senão, usa o papel do preset. Sempre em retrato.
    /// </summary>
    private static void PrepararPagina(PrinterSettings ps, PageSettings pg, Papel papel)
    {
        var atual = pg.PaperSize;
        bool mesmoTamanho = atual != null
            && Math.Abs(Medidas.CentesimosDePolegadaParaMm(atual.Width) - papel.LarguraMm) < 1
            && Math.Abs(Medidas.CentesimosDePolegadaParaMm(atual.Height) - papel.AlturaMm) < 1;
        if (!mesmoTamanho) pg.PaperSize = AcharPapel(ps, papel);
        pg.Landscape = false;
    }

    /// <summary>Margens físicas (área que a impressora não alcança) no papel, em retrato, em mm.</summary>
    public static Margens LerMargensFisicas(string? impressora, Papel papel, byte[]? devmode = null)
    {
        if (string.IsNullOrEmpty(impressora)) return Margens.Nenhuma;
        try
        {
            var ps = new PrinterSettings { PrinterName = impressora };
            if (!ps.IsValid) return Margens.Nenhuma;
            var pg = (PageSettings)ps.DefaultPageSettings.Clone();
            if (devmode != null) Driver.Aplicar(ps, pg, devmode);
            PrepararPagina(ps, pg, papel);

            var area = pg.PrintableArea; // centésimos de polegada
            double larguraPapel = pg.PaperSize.Width, alturaPapel = pg.PaperSize.Height;
            double esq = pg.HardMarginX, topo = pg.HardMarginY;
            double dir = Math.Max(0, larguraPapel - esq - area.Width);
            double inf = Math.Max(0, alturaPapel - topo - area.Height);
            return new Margens(
                Medidas.CentesimosDePolegadaParaMm(esq),
                Medidas.CentesimosDePolegadaParaMm(topo),
                Medidas.CentesimosDePolegadaParaMm(dir),
                Medidas.CentesimosDePolegadaParaMm(inf));
        }
        catch
        {
            return Margens.Nenhuma;
        }
    }

    /// <summary>Envia as páginas para a impressora, em tamanho real (100%).</summary>
    /// <param name="devmode">Configurações escolhidas na tela do driver (qualidade, tipo de papel...), ou null.</param>
    /// <param name="celulasDaPagina">Posição das peças em cada folha (com os ajustes feitos à mão).</param>
    /// <param name="linhasAteBorda">Linhas de corte prolongadas até a borda do papel.</param>
    public static void Imprimir(string impressora, Papel papel, Preset preset, List<List<ItemImagem>> paginas,
        Func<int, IReadOnlyList<Retangulo>> celulasDaPagina, bool linhasAteBorda, byte[]? devmode,
        Func<int, IReadOnlyList<double>?>? giroDasPecas = null, Func<int, (double X, double Y)>? deslocamento = null)
    {
        using var doc = new PrintDocument();
        doc.DocumentName = $"FotoPrint - {preset.Nome}";
        doc.PrinterSettings.PrinterName = impressora;
        if (!doc.PrinterSettings.IsValid)
            throw new InvalidOperationException($"A impressora \"{impressora}\" não está disponível.");

        if (devmode != null) Driver.Aplicar(doc.PrinterSettings, doc.DefaultPageSettings, devmode);
        PrepararPagina(doc.PrinterSettings, doc.DefaultPageSettings, papel);
        doc.OriginAtMargins = false;

        int indice = 0;
        doc.PrintPage += (_, e) =>
        {
            var g = e.Graphics!;
            g.PageUnit = GraphicsUnit.Millimeter;
            // Com OriginAtMargins = false a origem do Graphics é o canto da área imprimível.
            // As posições do Core são a partir da borda do papel, então descontamos a margem física.
            g.TranslateTransform(
                (float)-Medidas.CentesimosDePolegadaParaMm(e.PageSettings.HardMarginX),
                (float)-Medidas.CentesimosDePolegadaParaMm(e.PageSettings.HardMarginY));

            // Frente e verso: a folha do verso é desenhada deslocada pela calibração da impressora (em mm).
            if (deslocamento?.Invoke(indice) is var (dx, dy) && (dx != 0 || dy != 0))
                g.TranslateTransform((float)dx, (float)dy);
            // Melhor reamostragem do GDI+ (a foto vai inteira; o driver recebe o máximo de detalhe).
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            var celulas = celulasDaPagina(indice);
            using (var fotos = new FotosDaFolha(paginas[indice].Take(celulas.Count), transparente: false, dpiMaximo: double.PositiveInfinity))
                Renderizador.DesenharPagina(g, papel, celulas, preset, paginas[indice], fotos.Obter,
                    larguraLinhaCorteMm: 0.1f, linhasAteBorda: linhasAteBorda, mostrarCelulasVazias: false,
                    giros: giroDasPecas?.Invoke(indice));

            indice++;
            e.HasMorePages = indice < paginas.Count;
        };

        doc.Print();
    }

    /// <summary>
    /// Imprime as folhas de pôster (uma foto por vez na memória). Folhas deitadas são giradas no desenho,
    /// e o papel continua em retrato: assim a margem física lida do driver vale igual para todas.
    /// </summary>
    public static void ImprimirPoster(string impressora, Papel papel,
        IReadOnlyList<(ItemImagem Item, PlanoPoster Plano, FolhaPoster Folha)> folhas,
        bool emendas, byte[]? devmode)
    {
        ItemImagem? itemAtual = null;
        Bitmap? imagem = null;
        try
        {
            ImprimirFolhasDePoster(impressora, papel, folhas.Count, i => folhas[i].Plano.FolhaDeitada, devmode, (g, i) =>
            {
                var (item, plano, folha) = folhas[i];
                if (!ReferenceEquals(item, itemAtual))
                {
                    // Foto na resolução original (uma por vez na memória).
                    imagem?.Dispose();
                    imagem = item.CarregarParaImprimir();
                    if (item.Rotacao != 0) imagem.RotateFlip(ItemImagem.TipoRotacao(item.Rotacao));
                    itemAtual = item;
                }
                RenderizadorPoster.DesenharFolha(g, plano, folha, imagem!, item.LarguraGirada, 0.1f, emendas);
            });
        }
        finally { imagem?.Dispose(); }
    }

    /// <summary>Imprime as folhas de um pôster montado à mão (várias fotos por folha).</summary>
    public static void ImprimirMontagem(string impressora, Papel papel, IReadOnlyList<FolhaMontada> folhas, bool emendas, byte[]? devmode)
    {
        using var fotos = new FotosDaMontagem(folhas, transparente: false, dpiMaximo: double.PositiveInfinity);
        ImprimirFolhasDePoster(impressora, papel, folhas.Count, i => folhas[i].Grade.FolhaDeitada, devmode,
            (g, i) => RenderizadorPoster.DesenharFolhaMontada(g, folhas[i], fotos.Da(i), 0.1f, emendas));
    }

    /// <summary>O documento de pôster (automático ou montado): papel sempre em retrato, folha deitada girada no desenho.</summary>
    private static void ImprimirFolhasDePoster(string impressora, Papel papel, int total, Func<int, bool> deitada, byte[]? devmode,
        Action<Graphics, int> desenhar)
    {
        using var doc = new PrintDocument();
        doc.DocumentName = "FotoPrint - Pôster";
        doc.PrinterSettings.PrinterName = impressora;
        if (!doc.PrinterSettings.IsValid)
            throw new InvalidOperationException($"A impressora \"{impressora}\" não está disponível.");
        if (devmode != null) Driver.Aplicar(doc.PrinterSettings, doc.DefaultPageSettings, devmode);
        PrepararPagina(doc.PrinterSettings, doc.DefaultPageSettings, papel);
        doc.OriginAtMargins = false;

        int indice = 0;
        doc.PrintPage += (_, e) =>
        {
            var g = e.Graphics!;
            g.PageUnit = GraphicsUnit.Millimeter;
            g.TranslateTransform(
                (float)-Medidas.CentesimosDePolegadaParaMm(e.PageSettings.HardMarginX),
                (float)-Medidas.CentesimosDePolegadaParaMm(e.PageSettings.HardMarginY));
            if (deitada(indice))
            {
                // Folha deitada desenhada girada 90° (horário) sobre o papel em retrato.
                g.TranslateTransform((float)papel.LarguraMm, 0);
                g.RotateTransform(90);
            }
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            desenhar(g, indice);

            indice++;
            e.HasMorePages = indice < total;
        };

        doc.Print();
    }

    /// <summary>
    /// Fotos de um pôster montado. Com uma ou duas fotos, elas ficam abertas o tempo todo (aparecem em várias folhas);
    /// com mais, cada folha abre e fecha as dela, para não encher a memória.
    /// </summary>
    internal sealed class FotosDaMontagem : IDisposable
    {
        private const int MaximoAbertas = 2;
        private readonly IReadOnlyList<FolhaMontada> _folhas;
        private readonly Func<IEnumerable<ItemImagem>, FotosDaFolha> _abrir;
        private readonly bool _todasAbertas;
        private FotosDaFolha? _fotos;

        public FotosDaMontagem(IReadOnlyList<FolhaMontada> folhas, bool transparente, double dpiMaximo)
        {
            _folhas = folhas;
            _abrir = pecas => new FotosDaFolha(pecas, transparente, dpiMaximo);
            _todasAbertas = folhas.SelectMany(f => f.Pecas).Distinct().Count() <= MaximoAbertas;
            if (_todasAbertas) _fotos = _abrir(folhas.SelectMany(f => f.Pecas));
        }

        /// <summary>De onde a folha <paramref name="indice"/> tira as fotos (as folhas são pedidas em ordem).</summary>
        public Func<ItemImagem, int, PosicaoImagem, Bitmap> Da(int indice)
        {
            if (!_todasAbertas)
            {
                _fotos?.Dispose();
                _fotos = _abrir(_folhas[indice].Pecas);
            }
            return _fotos!.Obter;
        }

        public void Dispose() => _fotos?.Dispose();
    }

    /// <summary>
    /// Fotos de uma folha em tamanho real, carregadas na hora em que cada peça vai ser desenhada.
    /// A mesma foto (e giro) é lida uma vez só; quando a última peça dela já foi desenhada, a memória é liberada.
    /// </summary>
    internal sealed class FotosDaFolha : IDisposable
    {
        private readonly Dictionary<(ItemImagem, int, int), Bitmap> _cache = [];
        private readonly Dictionary<ItemImagem, int> _restantes = [];
        private readonly bool _transparente;
        private readonly double _dpiMaximo;

        /// <param name="pecas">As peças da folha, na ordem em que serão desenhadas.</param>
        /// <param name="transparente">Mantém a transparência da foto (PNG sem fundo).</param>
        /// <param name="dpiMaximo">Só para o PNG (a folha tem resolução fixa); na impressão é infinito: nunca reduz.</param>
        public FotosDaFolha(IEnumerable<ItemImagem> pecas, bool transparente, double dpiMaximo)
        {
            foreach (var p in pecas) _restantes[p] = _restantes.GetValueOrDefault(p) + 1;
            _transparente = transparente;
            _dpiMaximo = dpiMaximo;
        }

        public Bitmap Obter(ItemImagem item, int rotacao, PosicaoImagem pos)
        {
            // Libera fotos que já não aparecem mais nesta folha (as peças são desenhadas uma de cada vez, em ordem).
            foreach (var chave in _cache.Keys.Where(k => k.Item1 != item && _restantes.GetValueOrDefault(k.Item1) <= 0).ToList())
            {
                _cache[chave].Dispose();
                _cache.Remove(chave);
            }
            if (_restantes.TryGetValue(item, out int faltam)) _restantes[item] = faltam - 1;

            double dpi = EncaixeImagem.DpiEfetivo(pos);
            bool reduzir = dpi > _dpiMaximo;
            // Reduzida, depende do tamanho da peça; na resolução original, serve para qualquer tamanho.
            var chaveFoto = (item, rotacao, reduzir ? (int)Math.Round(pos.Destino.Largura * 10) : -1);
            if (_cache.TryGetValue(chaveFoto, out var pronto)) return pronto;

            var bmp = item.CarregarParaImprimir(_transparente);
            if (reduzir)
            {
                var menor = ItemImagem.Redimensionar(bmp, _dpiMaximo / dpi);
                bmp.Dispose();
                bmp = menor;
            }
            if (rotacao != 0) bmp.RotateFlip(ItemImagem.TipoRotacao(rotacao));
            _cache[chaveFoto] = bmp;
            return bmp;
        }

        public void Dispose()
        {
            foreach (var b in _cache.Values) b.Dispose();
            _cache.Clear();
        }
    }
}