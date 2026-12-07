using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using FotoPrint.Core;

namespace FotoPrint.App;

/// <summary>
/// Exporta cada folha como PNG com fundo transparente, a 600 DPI (sem perda: PNG não comprime com perda) e no tamanho exato do papel
/// (a resolução vai gravada no arquivo, então abre/imprime na medida certa em outros programas).
/// Só as fotos (e as linhas de corte, se ligadas) aparecem; o papel fica transparente.
/// Fotos PNG sem fundo continuam sem fundo.
/// JPEG (07/12/2026): mesma folha a 600 DPI, papel branco, qualidade 100 (a maior do codificador).
/// </summary>
static class ExportarPng
{
    /// <summary>Qualidade máxima: 600 DPI (A4 = 4961 × 7016 px). As fotos entram com até essa resolução, sem perda.</summary>
    public const int Dpi = 600;

    /// <summary>Folhas de fotos. Devolve os arquivos criados (um por folha).</summary>
    /// <param name="numeros">Número de cada folha na tela (a partir de 0), para o nome do arquivo; null = 0, 1, 2...</param>
    public static List<string> Fotos(string arquivo, Papel papel, Preset preset, IReadOnlyList<List<ItemImagem>> paginas,
        IReadOnlyList<IReadOnlyList<Retangulo>> celulas, IReadOnlyList<IReadOnlyList<double>?> giros, bool linhasAteBorda,
        bool jpeg = false, IReadOnlyList<int>? numeros = null, int totalNumeros = 0)
    {
        var nomes = Nomes(arquivo, paginas.Count, numeros, totalNumeros);
        for (int p = 0; p < paginas.Count; p++)
        {
            using var bmp = NovaFolha(papel.LarguraMm, papel.AlturaMm, jpeg, out var g);
            // A folha tem resolução fixa (600 DPI): fotos maiores que isso são reduzidas a 600 já em alta qualidade.
            using (var fotos = new Impressao.FotosDaFolha(paginas[p].Take(celulas[p].Count), transparente: !jpeg, dpiMaximo: Dpi))
            using (g)
                Renderizador.DesenharPagina(g, papel, celulas[p], preset, paginas[p], fotos.Obter,
                    larguraLinhaCorteMm: 0.1f, linhasAteBorda: linhasAteBorda, mostrarCelulasVazias: false, giros: giros[p]);
            Salvar(bmp, nomes[p], jpeg);
        }
        return nomes;
    }

    /// <summary>PNG sem perda, ou JPEG na qualidade 100 (o máximo do codificador do Windows).</summary>
    private static void Salvar(Bitmap bmp, string arquivo, bool jpeg)
    {
        if (!jpeg) { bmp.Save(arquivo, ImageFormat.Png); return; }
        var codificador = ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid);
        using var parametros = new EncoderParameters(1);
        parametros.Param[0] = new EncoderParameter(Encoder.Quality, 100L);
        bmp.Save(arquivo, codificador, parametros);
    }

    /// <summary>Folhas de pôster (folha deitada vira imagem deitada). Devolve os arquivos criados.</summary>
    public static List<string> Poster(string arquivo, IReadOnlyList<(ItemImagem Item, PlanoPoster Plano, FolhaPoster Folha)> folhas,
        bool emendas, bool jpeg = false, IReadOnlyList<int>? numeros = null, int totalNumeros = 0)
    {
        var nomes = Nomes(arquivo, folhas.Count, numeros, totalNumeros);
        ItemImagem? atual = null;
        Bitmap? imagem = null;
        try
        {
            for (int i = 0; i < folhas.Count; i++)
            {
                var (item, plano, folha) = folhas[i];
                if (!ReferenceEquals(item, atual))
                {
                    // Uma foto por vez na memória; só reduz se passar da resolução do arquivo (nunca perde qualidade).
                    imagem?.Dispose();
                    using var completa = item.CarregarParaImprimir(transparente: !jpeg);
                    double dpi = EncaixeImagem.DpiEfetivo(plano.Imagem);
                    imagem = dpi > Dpi ? ItemImagem.Redimensionar(completa, Dpi / dpi) : (Bitmap)completa.Clone();
                    if (item.Rotacao != 0) imagem.RotateFlip(ItemImagem.TipoRotacao(item.Rotacao));
                    atual = item;
                }
                using var bmp = NovaFolha(plano.PapelFolha.LarguraMm, plano.PapelFolha.AlturaMm, jpeg, out var g);
                using (g)
                    RenderizadorPoster.DesenharFolha(g, plano, folha, imagem!, item.LarguraGirada, 0.1f, emendas);
                Salvar(bmp, nomes[i], jpeg);
            }
        }
        finally { imagem?.Dispose(); }
        return nomes;
    }

    /// <summary>Folha do tamanho do papel a 600 DPI (transparente; branca no JPEG), com o Graphics já em mm.</summary>
    private static Bitmap NovaFolha(double larguraMm, double alturaMm, bool branca, out Graphics g)
    {
        int w = (int)Math.Round(Medidas.MmParaPolegadas(larguraMm) * Dpi);
        int h = (int)Math.Round(Medidas.MmParaPolegadas(alturaMm) * Dpi);
        var bmp = new Bitmap(w, h, branca ? PixelFormat.Format24bppRgb : PixelFormat.Format32bppArgb);
        bmp.SetResolution(Dpi, Dpi);
        g = Graphics.FromImage(bmp);
        g.Clear(branca ? Color.White : Color.Transparent);
        g.PageUnit = GraphicsUnit.Millimeter;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        return bmp;
    }

    /// <summary>
    /// Uma folha: o nome escolhido. Várias: "nome - folha 01.png", "nome - folha 03.png"... com o número da folha na
    /// tela (só as escolhidas). A extensão é a do arquivo escolhido (.png ou .jpg).
    /// </summary>
    private static List<string> Nomes(string arquivo, int quantidade, IReadOnlyList<int>? numeros = null, int totalNumeros = 0)
    {
        if (quantidade <= 1) return [arquivo];
        var pasta = Path.GetDirectoryName(arquivo) ?? "";
        var nome = Path.GetFileNameWithoutExtension(arquivo);
        var ext = Path.GetExtension(arquivo);
        if (ext == "") ext = ".png";
        string formato = Math.Max(quantidade, totalNumeros) >= 100 ? "000" : "00";
        return Enumerable.Range(0, quantidade)
            .Select(i => Path.Combine(pasta, $"{nome} - folha {((numeros != null && i < numeros.Count ? numeros[i] : i) + 1).ToString(formato)}{ext}"))
            .ToList();
    }
}
