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

    /// <summary>O Silhouette Studio lê todo PNG como 300 DPI (ignora o DPI gravado no arquivo).</summary>
    public const int DpiSilhouette = 300;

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

    /// <summary>
    /// SVG para o Silhouette Studio (12/12/2026): o tamanho da folha vai no arquivo em mm (o PNG não leva o tamanho da
    /// página, e o Studio usava o dele). Dentro: a folha inteira como PNG transparente a 600 DPI (a mesma do "Exportar
    /// PNG", sem as linhas) e, por cima, as linhas de corte de cada peça em VETOR (camada "Linhas de corte"), na forma da
    /// peça (cantos arredondados, coração...), para o Studio cortar sem precisar traçar. Importar no Studio pede a
    /// Designer Edition.
    /// </summary>
    public static List<string> Svg(string arquivo, Papel papel, Preset preset, IReadOnlyList<List<ItemImagem>> paginas,
        IReadOnlyList<IReadOnlyList<Retangulo>> celulas, IReadOnlyList<IReadOnlyList<double>?> giros,
        IReadOnlyList<int>? numeros = null, int totalNumeros = 0)
    {
        var nomes = Nomes(arquivo, paginas.Count, numeros, totalNumeros);
        var ci = System.Globalization.CultureInfo.InvariantCulture;
        string N(double v) => v.ToString("0.###", ci);
        for (int p = 0; p < paginas.Count; p++)
        {
            string base64;
            using (var bmp = NovaFolha(papel.LarguraMm, papel.AlturaMm, false, out var g))
            {
                using (var fotos = new Impressao.FotosDaFolha(paginas[p].Take(celulas[p].Count), transparente: true, dpiMaximo: Dpi))
                using (g)
                    Renderizador.DesenharPagina(g, papel, celulas[p], preset, paginas[p], fotos.Obter,
                        larguraLinhaCorteMm: 0, linhasAteBorda: false, mostrarCelulasVazias: false, giros: giros[p]);
                using var ms = new MemoryStream();
                bmp.Save(ms, ImageFormat.Png);
                base64 = Convert.ToBase64String(ms.GetBuffer(), 0, (int)ms.Length);
            }
            using var w = new StreamWriter(nomes[p], false, new System.Text.UTF8Encoding(false));
            w.Write($"<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<svg xmlns=\"http://www.w3.org/2000/svg\" xmlns:xlink=\"http://www.w3.org/1999/xlink\" " +
                $"width=\"{N(papel.LarguraMm)}mm\" height=\"{N(papel.AlturaMm)}mm\" viewBox=\"0 0 {N(papel.LarguraMm)} {N(papel.AlturaMm)}\">\n");
            w.Write($"<g id=\"Fotos\"><image x=\"0\" y=\"0\" width=\"{N(papel.LarguraMm)}\" height=\"{N(papel.AlturaMm)}\" preserveAspectRatio=\"none\" " +
                "xlink:href=\"data:image/png;base64,");
            w.Write(base64);
            w.Write("\"/></g>\n<g id=\"Linhas de corte\" fill=\"none\" stroke=\"#E4002B\" stroke-width=\"0.1\">\n");
            foreach (var c in PoligonosDeCorte(preset, paginas[p], celulas[p], giros[p]))
                w.Write("<path d=\"M" + string.Join(" L", c.Select(pt => N(pt.X) + " " + N(pt.Y))) + " Z\"/>\n");
            w.Write("</g>\n</svg>\n");
        }
        return nomes;
    }

    /// <summary>Contorno de corte de cada peça (forma, cantos, giro, ou o traçado da figura), em mm da folha. Moldura vazia não tem corte.</summary>
    internal static List<PointF[]> PoligonosDeCorte(Preset preset, IReadOnlyList<ItemImagem> pecas, IReadOnlyList<Retangulo> celulas,
        IReadOnlyList<double>? giros)
    {
        var lista = new List<PointF[]>();
        for (int i = 0; i < Math.Min(pecas.Count, celulas.Count); i++)
        {
            var item = pecas[i];
            if (item.Vazia) continue;
            var moldura = celulas[i];
            double giro = Renderizador.GiroDaPeca(giros, i);
            // "Traçar": o corte segue a forma da figura (PNG sem fundo), não a peça.
            if (TracadoPecas.Contornos(item, preset, moldura.Largura, moldura.Altura, esperar: true) is { } tracado)
            {
                using var caminho = TracadoPecas.Caminho(tracado, moldura, giro);
                lista.AddRange(Poligonos(caminho));
                continue;
            }
            var estilo = Renderizador.MolduraDe(item);
            var forma = Molduras.FormaDaPeca(estilo, preset.Formato);
            var encaixe = item.EncaixeCom(preset.Encaixe);
            // Mesma regra da linha de corte da tela: foto inteira em peça retangular = contorno da foto.
            var contorno = moldura;
            if (encaixe == Encaixe.Ajustar && forma == FormaMoldura.Retangulo && estilo == null)
                contorno = EncaixeImagem.CalcularComRotacao(item.LarguraPx, item.AlturaPx, moldura, encaixe,
                    preset.GirarImagemAuto, item.Rotacao, item.DeslocX, item.DeslocY).Pos.Destino;
            double raio = forma == FormaMoldura.Retangulo ? Renderizador.RaioDosCantos(item, contorno, Formato.Retangulo) : 0;
            using var path = Renderizador.CaminhoForma(forma, contorno, raio);
            if (giro != 0)
            {
                using var m = new Matrix();
                m.RotateAt((float)giro, new PointF((float)(moldura.X + moldura.Largura / 2), (float)(moldura.Y + moldura.Altura / 2)));
                path.Transform(m);
            }
            lista.AddRange(Poligonos(path));
        }
        return lista;
    }

    /// <summary>As figuras fechadas de um caminho, já em linhas retas (curvas viram trechos de 0,02 mm de erro).</summary>
    private static List<PointF[]> Poligonos(GraphicsPath path)
    {
        var r = new List<PointF[]>();
        if (path.PointCount == 0) return r;
        path.Flatten(null, 0.02f);
        var pts = path.PathPoints;
        var tipos = path.PathTypes;
        var atual = new List<PointF>();
        for (int k = 0; k < pts.Length; k++)
        {
            if ((tipos[k] & 0x07) == 0 && atual.Count > 0) { if (atual.Count >= 3) r.Add([.. atual]); atual.Clear(); }
            atual.Add(pts[k]);
        }
        if (atual.Count >= 3) r.Add([.. atual]);
        return r;
    }

    /// <summary>
    /// Para o Silhouette Studio (que não abre SVG na edição comum): DXF com as linhas de corte em mm, uma por peça, e o
    /// retângulo da folha na camada "FOLHA" (para alinhar o PNG da folha, que vai junto, e depois desligar o corte dele).
    /// Devolve os arquivos criados (um .dxf e um .png por folha).
    /// </summary>
    public static List<string> Silhouette(string arquivo, Papel papel, Preset preset, IReadOnlyList<List<ItemImagem>> paginas,
        IReadOnlyList<IReadOnlyList<Retangulo>> celulas, IReadOnlyList<IReadOnlyList<double>?> giros,
        IReadOnlyList<int>? numeros = null, int totalNumeros = 0, bool comDxf = true)
    {
        var dxfs = Nomes(Path.ChangeExtension(arquivo, ".dxf"), paginas.Count, numeros, totalNumeros);
        var pngs = dxfs.Select(d => Path.ChangeExtension(d, ".png")).ToList();
        var ci = System.Globalization.CultureInfo.InvariantCulture;
        for (int p = 0; p < paginas.Count; p++)
        {
            // A folha em PNG transparente, sem as linhas (o corte vem do DXF). Testado no Studio (14/12/2026): ele lê
            // todo PNG como 300 DPI (o de 600 entrava com o dobro do tamanho) e corta as bordas transparentes (o PNG
            // perdia o tamanho da folha). Por isso 300 DPI e um filete branco na borda: entra com 21 × 29,7 cm em
            // X 0 / Y 0, no mesmo lugar do DXF. Branco no papel branco não aparece na impressão.
            using (var bmp = NovaFolha(papel.LarguraMm, papel.AlturaMm, false, out var g, DpiSilhouette))
            {
                using (var fotos = new Impressao.FotosDaFolha(paginas[p].Take(celulas[p].Count), transparente: true, dpiMaximo: DpiSilhouette))
                using (g)
                    Renderizador.DesenharPagina(g, papel, celulas[p], preset, paginas[p], fotos.Obter,
                        larguraLinhaCorteMm: 0, linhasAteBorda: false, mostrarCelulasVazias: false, giros: giros[p]);
                // 2º teste no Studio (14/12/2026): só com os pontos dos cantos ele ainda cortou a borda de cima e da
                // esquerda (a arte entrava encostada no canto). Agora é um filete branco de 2 px em volta da folha toda:
                // não há borda transparente para cortar e a arte entra no mesmo lugar do FotoPrint.
                using (var gf = Graphics.FromImage(bmp))
                using (var branco = new SolidBrush(Color.White))
                {
                    gf.CompositingMode = CompositingMode.SourceOver;
                    gf.FillRectangle(branco, 0, 0, bmp.Width, 2);
                    gf.FillRectangle(branco, 0, bmp.Height - 2, bmp.Width, 2);
                    gf.FillRectangle(branco, 0, 0, 2, bmp.Height);
                    gf.FillRectangle(branco, bmp.Width - 2, 0, 2, bmp.Height);
                }
                bmp.Save(pngs[p], ImageFormat.Png);
            }
            if (!comDxf) continue;
            double alt = papel.AlturaMm;
            var sb = new System.Text.StringBuilder();
            void G(int codigo, string valor) => sb.Append(codigo).Append("\r\n").Append(valor).Append("\r\n");
            void N(int codigo, double v) => G(codigo, v.ToString("0.####", ci));
            void Poligono(IReadOnlyList<PointF> pts, string camada, int cor)
            {
                G(0, "POLYLINE"); G(8, camada); G(62, cor.ToString(ci)); G(66, "1"); G(70, "1");
                N(10, 0); N(20, 0); N(30, 0);
                foreach (var pt in pts)
                {
                    // DXF tem o Y para cima: vira em relação à folha.
                    G(0, "VERTEX"); G(8, camada); N(10, pt.X); N(20, alt - pt.Y); N(30, 0);
                }
                G(0, "SEQEND"); G(8, camada);
            }
            G(0, "SECTION"); G(2, "HEADER");
            G(9, "$ACADVER"); G(1, "AC1009");
            G(9, "$INSUNITS"); G(70, "4"); // milímetros
            G(9, "$MEASUREMENT"); G(70, "1");
            G(9, "$EXTMIN"); N(10, 0); N(20, 0); N(30, 0);
            G(9, "$EXTMAX"); N(10, papel.LarguraMm); N(20, alt); N(30, 0);
            G(0, "ENDSEC");
            G(0, "SECTION"); G(2, "ENTITIES");
            Poligono([new PointF(0, 0), new PointF((float)papel.LarguraMm, 0), new PointF((float)papel.LarguraMm, (float)alt), new PointF(0, (float)alt)], "FOLHA", 8);
            foreach (var c in PoligonosDeCorte(preset, paginas[p], celulas[p], giros[p])) Poligono(c, "CORTE", 1);
            G(0, "ENDSEC");
            G(0, "EOF");
            File.WriteAllText(dxfs[p], sb.ToString(), System.Text.Encoding.ASCII);
        }
        return comDxf ? [.. dxfs, .. pngs] : pngs;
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

    /// <summary>Folhas de um pôster montado à mão. Devolve os arquivos criados.</summary>
    public static List<string> Montagem(string arquivo, IReadOnlyList<FolhaMontada> folhas, bool emendas, bool jpeg = false,
        IReadOnlyList<int>? numeros = null, int totalNumeros = 0)
    {
        var nomes = Nomes(arquivo, folhas.Count, numeros, totalNumeros);
        using var fotos = new Impressao.FotosDaMontagem(folhas, transparente: !jpeg, dpiMaximo: Dpi);
        for (int i = 0; i < folhas.Count; i++)
        {
            var papel = folhas[i].Grade.PapelFolha;
            using var bmp = NovaFolha(papel.LarguraMm, papel.AlturaMm, jpeg, out var g);
            using (g) RenderizadorPoster.DesenharFolhaMontada(g, folhas[i], fotos.Da(i), 0.1f, emendas);
            Salvar(bmp, nomes[i], jpeg);
        }
        return nomes;
    }

    /// <summary>Folha do tamanho do papel a 600 DPI (transparente; branca no JPEG), com o Graphics já em mm.</summary>
    private static Bitmap NovaFolha(double larguraMm, double alturaMm, bool branca, out Graphics g, int dpi = Dpi)
    {
        int w = (int)Math.Round(Medidas.MmParaPolegadas(larguraMm) * dpi);
        int h = (int)Math.Round(Medidas.MmParaPolegadas(alturaMm) * dpi);
        var bmp = new Bitmap(w, h, branca ? PixelFormat.Format24bppRgb : PixelFormat.Format32bppArgb);
        bmp.SetResolution(dpi, dpi);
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
