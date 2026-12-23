using System.Drawing.Imaging;
using FotoPrint.Core;
using PdfSharp.Drawing;
using PdfSharp.Pdf;

namespace FotoPrint.App;

/// <summary>
/// Exporta para PDF na qualidade máxima: fotos na resolução original (JPG entra sem recompressão;
/// outros formatos e fotos com giro EXIF entram sem perda, em PNG), linhas de corte em vetor e tudo
/// no tamanho exato em mm. Desenha a mesma coisa que a impressão (mesmas posições, giros e recortes).
/// </summary>
static class ExportarPdf
{
    private static readonly XColor CorLinha = XColor.FromArgb(190, 190, 190);
    private const double LinhaMm = 0.1;

    /// <summary>Folhas de fotos (aba Fotos).</summary>
    public static void Fotos(string arquivo, Papel papel, Preset preset, IReadOnlyList<List<ItemImagem>> paginas,
        Func<int, IReadOnlyList<Retangulo>> celulasDaPagina, Func<int, IReadOnlyList<double>?> giroDasPecas,
        bool linhasAteBorda)
    {
        using var imagens = new Imagens();
        using var doc = NovoDocumento($"FotoPrint - {preset.Nome}");
        for (int p = 0; p < paginas.Count; p++)
        {
            var pagina = NovaPagina(doc, papel.LarguraMm, papel.AlturaMm);
            using var gfx = XGraphics.FromPdfPage(pagina, XGraphicsUnit.Millimeter);
            DesenharFolhaDeFotos(gfx, papel, celulasDaPagina(p), preset, paginas[p], giroDasPecas(p), linhasAteBorda, imagens);
        }
        doc.Save(arquivo);
    }

    /// <summary>Folhas de pôster (aba Pôster). Folha deitada vira página deitada no PDF.</summary>
    public static void Poster(string arquivo, IReadOnlyList<(ItemImagem Item, PlanoPoster Plano, FolhaPoster Folha)> folhas,
        bool emendas)
    {
        using var imagens = new Imagens();
        using var doc = NovoDocumento("FotoPrint - Pôster");
        foreach (var (item, plano, folha) in folhas)
        {
            var pagina = NovaPagina(doc, plano.PapelFolha.LarguraMm, plano.PapelFolha.AlturaMm);
            using var gfx = XGraphics.FromPdfPage(pagina, XGraphicsUnit.Millimeter);
            if (MotorPoster.RecorteDaFolha(plano, folha) is not var (origem, destino)) continue; // folha só com branco

            var estado = gfx.Save();
            gfx.IntersectClip(Rect(destino));
            var (img, l, a) = imagens.Obter(item);
            DesenharFoto(gfx, img, l, a, item.Rotacao, new PosicaoImagem(false, origem, destino));
            gfx.Restore(estado);

            if (!emendas) continue;
            var area = plano.AreaImpressao;
            var caneta = new XPen(CorLinha, LinhaMm);
            const double tol = 0.05;
            if (folha.Coluna > 0 && Math.Abs(destino.X - area.X) < tol) gfx.DrawLine(caneta, destino.X, destino.Y, destino.X, destino.Inferior);
            if (folha.Coluna < plano.Colunas - 1 && Math.Abs(destino.Direita - area.Direita) < tol) gfx.DrawLine(caneta, destino.Direita, destino.Y, destino.Direita, destino.Inferior);
            if (folha.Linha > 0 && Math.Abs(destino.Y - area.Y) < tol) gfx.DrawLine(caneta, destino.X, destino.Y, destino.Direita, destino.Y);
            if (folha.Linha < plano.Linhas - 1 && Math.Abs(destino.Inferior - area.Inferior) < tol) gfx.DrawLine(caneta, destino.X, destino.Inferior, destino.Direita, destino.Inferior);
        }
        doc.Save(arquivo);
    }

    /// <summary>Folhas de um pôster montado à mão: cada página mostra a sua região do quadro.</summary>
    public static void Montagem(string arquivo, IReadOnlyList<FolhaMontada> folhas, bool emendas)
    {
        using var imagens = new Imagens();
        using var doc = NovoDocumento("FotoPrint - Pôster");
        foreach (var f in folhas)
        {
            var pagina = NovaPagina(doc, f.Grade.PapelFolha.LarguraMm, f.Grade.PapelFolha.AlturaMm);
            using var gfx = XGraphics.FromPdfPage(pagina, XGraphicsUnit.Millimeter);
            var (area, regiao) = (f.Grade.AreaImpressao, f.Folha.Regiao);
            var estado = gfx.Save();
            gfx.IntersectClip(Rect(area));
            gfx.TranslateTransform(area.X - regiao.X, area.Y - regiao.Y);
            DesenharFolhaDeFotos(gfx, f.Quadro, f.Celulas, f.Preset, f.Pecas, f.Giros, linhasAteBorda: false, imagens);
            gfx.Restore(estado);
            if (!emendas) continue;
            var caneta = new XPen(CorLinha, LinhaMm);
            foreach (var (x1, y1, x2, y2) in f.Emendas()) gfx.DrawLine(caneta, x1, y1, x2, y2);
        }
        doc.Save(arquivo);
    }

    /// <summary>Contornos do "Traçar" (mm relativos à peça) como caminho do PDF, na posição da peça reta.</summary>
    private static XGraphicsPath CaminhoTracado(List<PointF[]> contornos, Retangulo moldura)
    {
        var path = new XGraphicsPath { FillMode = XFillMode.Winding };
        foreach (var c in contornos)
            if (c.Length >= 3) path.AddPolygon(c.Select(p => new XPoint(p.X + moldura.X, p.Y + moldura.Y)).ToArray());
        return path;
    }

    // ---------------- Folha de fotos (mesma lógica do Renderizador) ----------------

    private static void DesenharFolhaDeFotos(XGraphics gfx, Papel papel, IReadOnlyList<Retangulo> celulas, Preset preset,
        IReadOnlyList<ItemImagem> pecas, IReadOnlyList<double>? giros, bool linhasAteBorda, Imagens imagens)
    {
        int n = Math.Min(pecas.Count, celulas.Count);
        var contornosRetos = new List<(Retangulo Contorno, double Raio, FormaMoldura Forma, bool Linha)>(n);
        var contornosTortos = new List<(Retangulo Contorno, double Giro, double Cx, double Cy, double Raio, FormaMoldura Forma, bool Linha)>();
        var adesivos = new List<(List<PointF[]> Contornos, Retangulo Moldura, double Giro)>();
        for (int i = 0; i < n; i++)
        {
            var item = pecas[i];
            var moldura = celulas[i];
            double giro = Renderizador.GiroDaPeca(giros, i);
            var encaixe = item.EncaixeCom(preset.Encaixe);
            var estilo = Renderizador.MolduraDe(item);
            var forma = Molduras.FormaDaPeca(estilo, preset.Formato);
            var areaFoto = Molduras.AreaDaFoto(estilo, moldura);
            bool contornarFoto = encaixe == Encaixe.Ajustar && forma == FormaMoldura.Retangulo && estilo == null;
            var (pos, rotacao) = EncaixeImagem.CalcularComRotacao(item.LarguraPx, item.AlturaPx, areaFoto, encaixe,
                preset.GirarImagemAuto, item.Rotacao, item.DeslocX, item.DeslocY);
            double cx = moldura.X + moldura.Largura / 2, cy = moldura.Y + moldura.Altura / 2;

            var contornoPeca = contornarFoto ? pos.Destino : moldura;
            double raio = forma == FormaMoldura.Retangulo ? Renderizador.RaioDosCantos(item, contornoPeca, Formato.Retangulo) : 0;
            var tracado = TracadoPecas.Contornos(item, preset, moldura.Largura, moldura.Altura, esperar: true);
            var estado = gfx.Save();
            if (giro != 0) gfx.RotateAtTransform(giro, new XPoint(cx, cy));
            if (tracado != null && item.TracadoBranco) gfx.DrawPath(XBrushes.White, CaminhoTracado(tracado, moldura));
            if (estilo != null)
            {
                if (estilo.BordaMm > 0) gfx.DrawPath(new XSolidBrush(CorX(estilo.BordaCor)), Caminho(forma, moldura, raio));
                if (estilo.TemMargem)
                    gfx.DrawPath(new XSolidBrush(CorX(estilo.EspacoCor)),
                        Caminho(forma, Molduras.DentroDaBorda(estilo, moldura), Renderizador.RaioDentro(estilo, raio, estilo.BordaMm)));
            }
            var clip = estilo != null ? areaFoto : raio > 0 ? contornoPeca : moldura;
            gfx.IntersectClip(Caminho(forma, clip, Renderizador.RaioDentro(estilo, raio, estilo?.BordaMm + estilo?.EspacoMm ?? 0)));
            if (!item.Vazia) // moldura vazia: só a moldura sai
            {
                var (img, l, a) = imagens.Obter(item);
                DesenharFoto(gfx, img, l, a, rotacao, pos);
            }
            gfx.Restore(estado);

            if (Renderizador.EhReto(giro))
                contornosRetos.Add((EdicaoPagina.GirarRetangulo(contornoPeca, cx, cy, (int)Math.Round(giro)), raio, forma, item.ContornoCom(preset.LinhaCorte)));
            else
                contornosTortos.Add((contornoPeca, giro, cx, cy, raio, forma, item.ContornoCom(preset.LinhaCorte)));
            // O traçado da figura (Silhouette) é outra ferramenta: não mexe no contorno da peça. Só a linha da borda branca sai.
            if (tracado != null && item.TracadoBranco && EstiloCorte.AdesivoLinha) adesivos.Add((tracado, moldura, giro));
        }

        if (adesivos.Count > 0)
        {
            var c = EstiloCorte.AdesivoCor;
            var linhaAdesivo = new XPen(XColor.FromArgb(c.A, c.R, c.G, c.B), EstiloCorte.AdesivoMm) { LineJoin = XLineJoin.Round };
            foreach (var t in adesivos)
            {
                var estado = gfx.Save();
                if (t.Giro != 0)
                    gfx.RotateAtTransform(t.Giro, new XPoint(t.Moldura.X + t.Moldura.Largura / 2, t.Moldura.Y + t.Moldura.Altura / 2));
                gfx.DrawPath(linhaAdesivo, CaminhoTracado(t.Contornos, t.Moldura));
                gfx.Restore(estado);
            }
        }

        bool algumContorno = contornosRetos.Any(t => t.Linha) || contornosTortos.Any(t => t.Linha);
        if (!algumContorno && !linhasAteBorda) return;
        static XColor Cor(Color c) => XColor.FromArgb(c.A, c.R, c.G, c.B);
        var caneta = new XPen(Cor(EstiloCorte.ContornoCor), EstiloCorte.ContornoMm);
        var canetaBorda = new XPen(Cor(EstiloCorte.BordaCor), EstiloCorte.BordaMm);
        if (algumContorno)
        {
            foreach (var (c, raio, forma, _) in contornosRetos.Where(t => t.Linha)) gfx.DrawPath(caneta, Caminho(forma, c, raio));
            foreach (var (c, giro, cx, cy, raio, forma, _) in contornosTortos.Where(t => t.Linha))
            {
                var estado = gfx.Save();
                gfx.RotateAtTransform(giro, new XPoint(cx, cy));
                gfx.DrawPath(caneta, Caminho(forma, c, raio));
                gfx.Restore(estado);
            }
        }
        if (linhasAteBorda)
        {
            var obstaculos = contornosTortos.Select(t => EdicaoPagina.EnvolventeGirado(t.Contorno, t.Giro)).ToList();
            foreach (var s in LinhasCorte.AteABorda(papel, contornosRetos.Select(t => t.Contorno).ToList(), obstaculos))
                gfx.DrawLine(canetaBorda, s.X1, s.Y1, s.X2, s.Y2);
        }
    }

    /// <summary>
    /// Desenha a foto ORIGINAL (sem recortar nem reamostrar) de forma que o trecho <c>pos.Origem</c>
    /// (px da foto girada por <paramref name="rotacao"/>) caia em <c>pos.Destino</c> (mm). O recorte fica a cargo do clip.
    /// </summary>
    private static void DesenharFoto(XGraphics gfx, XImage img, int larguraPx, int alturaPx, int rotacao, PosicaoImagem pos)
    {
        var (w, h) = EncaixeImagem.Girado(larguraPx, alturaPx, rotacao);
        // mm por pixel em cada eixo (diferentes quando a foto está esticada/deformada)
        double sx = pos.Destino.Largura / pos.Origem.Largura, sy = pos.Destino.Altura / pos.Origem.Altura;
        double fx = pos.Destino.X - pos.Origem.X * sx, fy = pos.Destino.Y - pos.Origem.Y * sy;
        var centro = new XPoint(fx + w * sx / 2, fy + h * sy / 2);
        var estado = gfx.Save();
        if (rotacao != 0) gfx.RotateAtTransform(rotacao, centro);
        // Girada 90/270: a largura do bitmap fica na vertical da folha.
        bool deitada = rotacao % 180 != 0;
        double dl = larguraPx * (deitada ? sy : sx), da = alturaPx * (deitada ? sx : sy);
        gfx.DrawImage(img, centro.X - dl / 2, centro.Y - da / 2, dl, da);
        gfx.Restore(estado);
    }

    private static XRect Rect(Retangulo r) => new(r.X, r.Y, r.Largura, r.Altura);

    private static XColor CorX(int argb) { var c = Color.FromArgb(argb); return XColor.FromArgb(c.A, c.R, c.G, c.B); }

    /// <summary>Contorno da forma da moldura (mesmo desenho do Renderizador), em vetor.</summary>
    private static XGraphicsPath Caminho(FormaMoldura forma, Retangulo c, double raio)
    {
        var p = new XGraphicsPath();
        switch (forma)
        {
            case FormaMoldura.Retangulo when raio > 0.01: p.AddRoundedRectangle(c.X, c.Y, c.Largura, c.Altura, raio * 2, raio * 2); break;
            case FormaMoldura.Retangulo: p.AddRectangle(Rect(c)); break;
            case FormaMoldura.Oval: p.AddEllipse(Rect(c)); break;
            default: p.AddPolygon(Molduras.Contorno(forma, c).Select(q => new XPoint(q.X, q.Y)).ToArray()); break;
        }
        return p;
    }

    private static PdfDocument NovoDocumento(string titulo)
    {
        var doc = new PdfDocument();
        doc.Info.Title = titulo;
        doc.Info.Creator = "FotoPrint - MC Serviços";
        // JPG entra como está (sem reconverter); o resto comprime sem perda.
        doc.Options.UseFlateDecoderForJpegImages = PdfUseFlateDecoderForJpegImages.Never;
        doc.Options.FlateEncodeMode = PdfFlateEncodeMode.BestCompression;
        return doc;
    }

    private static PdfPage NovaPagina(PdfDocument doc, double larguraMm, double alturaMm)
    {
        var pagina = doc.AddPage();
        pagina.Width = XUnit.FromMillimeter(larguraMm);
        pagina.Height = XUnit.FromMillimeter(alturaMm);
        return pagina;
    }

    /// <summary>Cada arquivo de foto entra uma vez só no PDF, mesmo com várias cópias.</summary>
    private sealed class Imagens : IDisposable
    {
        private readonly Dictionary<string, (XImage Img, int L, int A)> _cache = new(StringComparer.OrdinalIgnoreCase);
        private readonly List<Stream> _fluxos = [];

        public (XImage Img, int L, int A) Obter(ItemImagem item)
        {
            // A mesma foto pode estar na lista com recortes diferentes.
            string chave = item.Caminho + "|" + item.Recorte + "|" + item.EspelharH + item.EspelharV;
            if (_cache.TryGetValue(chave, out var pronto)) return pronto;
            MemoryStream fluxo;
            string ext = Path.GetExtension(item.Caminho).ToLowerInvariant();
            if (ext is ".jpg" or ".jpeg" && item.Recorte == null && !item.Espelhada && ItemImagem.OrientacaoExif(item.Caminho) == 1)
            {
                // O JPG original, byte a byte (o PDFsharp exige o buffer "visível" para ler a imagem).
                var bytes = File.ReadAllBytes(item.Caminho);
                fluxo = new MemoryStream(bytes, 0, bytes.Length, writable: false, publiclyVisible: true);
            }
            else
            {
                // Outros formatos (ou foto recortada, ou "deitada" pelo EXIF): resolução total, PNG sem perda.
                using var bmp = item.CarregarParaImprimir();
                fluxo = new MemoryStream();
                bmp.Save(fluxo, ImageFormat.Png);
                fluxo.Position = 0;
            }
            _fluxos.Add(fluxo);
            var img = XImage.FromStream(fluxo);
            var r = (img, item.LarguraPx, item.AlturaPx);
            _cache[chave] = r;
            return r;
        }

        public void Dispose()
        {
            foreach (var (img, _, _) in _cache.Values) (img as IDisposable)?.Dispose();
            foreach (var f in _fluxos) f.Dispose();
        }
    }
}
