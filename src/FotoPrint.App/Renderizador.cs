using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using FotoPrint.Core;

namespace FotoPrint.App;

/// <summary>
/// Desenha uma folha. As coordenadas do Graphics devem estar em mm, com a origem no canto do papel
/// (quem chama prepara a transformação: tela ou impressora).
/// </summary>
static class Renderizador
{
    public static readonly Color CorLinhaCorte = Color.FromArgb(190, 190, 190);

    /// <param name="celulas">
    /// Moldura de cada peça nesta folha, "reta" (sem o giro na folha), já com ajustes manuais.
    /// </param>
    /// <param name="obterImagem">Devolve o bitmap da peça já girado pelo ângulo pedido (graus, horário).</param>
    /// <param name="larguraLinhaCorteMm">0,1 mm na impressão; na tela, o equivalente a 1 pixel.</param>
    /// <param name="linhasAteBorda">Prolonga as linhas de corte até a borda do papel (para a refiladora).</param>
    /// <param name="mostrarCelulasVazias">Só na tela: contorno tracejado nas células sem imagem.</param>
    /// <param name="giros">
    /// Giro de cada peça NA FOLHA, em graus (horário, qualquer ângulo): a peça inteira (moldura + foto)
    /// gira em volta do próprio centro. Null = nenhuma girada.
    /// </param>
    public static void DesenharPagina(
        Graphics g,
        Papel papel,
        IReadOnlyList<Retangulo> celulas,
        Preset preset,
        IReadOnlyList<ItemImagem> pecas,
        Func<ItemImagem, int, PosicaoImagem, Bitmap> obterImagem,
        float larguraLinhaCorteMm,
        bool linhasAteBorda,
        bool mostrarCelulasVazias,
        IReadOnlyList<double>? giros = null,
        IReadOnlyDictionary<int, int>? esticando = null)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.CompositingQuality = CompositingQuality.HighQuality;

        using var attrs = new ImageAttributes();
        attrs.SetWrapMode(WrapMode.TileFlipXY);

        int n = Math.Min(pecas.Count, celulas.Count);
        var contornosRetos = new List<(Retangulo Contorno, double Raio)>(n); // peças retas (0/90/180/270): linhas normais
        var contornosTortos = new List<(Retangulo Contorno, double Giro, double Cx, double Cy, double Raio)>(); // outros ângulos
        var ocupado = new List<Retangulo>(n);                        // espaço que cada peça ocupa na folha
        for (int i = 0; i < n; i++)
        {
            var item = pecas[i];
            var moldura = celulas[i];
            double giro = GiroDaPeca(giros, i);
            // Cada foto pode ter o seu "Cortar para preencher" (senão vale o geral).
            var encaixe = item.EncaixeCom(preset.Encaixe);
            int rotUsuario = item.Rotacao;
            // Na tela, enquanto se puxa a alça do lado: a foto já aparece esticada, com o giro que tinha ao começar.
            if (esticando != null && esticando.TryGetValue(i, out int rotEsticando)) (encaixe, rotUsuario) = (Encaixe.Esticar, rotEsticando);
            bool contornarFoto = encaixe == Encaixe.Ajustar && preset.Formato == Formato.Retangulo;
            var (pos, rotacao) = EncaixeImagem.CalcularComRotacao(item.LarguraPx, item.AlturaPx, moldura, encaixe,
                preset.GirarImagemAuto, rotUsuario, item.DeslocX, item.DeslocY);
            var img = obterImagem(item, rotacao, pos);

            // O bitmap pode ser uma versão reduzida: converte a origem (px da original girada) para px do bitmap.
            double larguraOriginal = EncaixeImagem.Girado(item.LarguraPx, item.AlturaPx, rotacao).Largura;
            double escala = img.Width / larguraOriginal;
            var origem = new RectangleF(
                (float)(pos.Origem.X * escala), (float)(pos.Origem.Y * escala),
                (float)(pos.Origem.Largura * escala), (float)(pos.Origem.Altura * escala));
            var d = pos.Destino;
            var pontos = new[]
            {
                new PointF((float)d.X, (float)d.Y),
                new PointF((float)d.Direita, (float)d.Y),
                new PointF((float)d.X, (float)d.Inferior),
            };

            double cx = moldura.X + moldura.Largura / 2, cy = moldura.Y + moldura.Altura / 2;
            // Imagem inteira (sem cortar) em peça retangular: a linha contorna a foto, não a sobra branca.
            var contornoPeca = contornarFoto ? d : moldura;
            // Cantos arredondados: com a foto inteira, quem arredonda é a própria foto (não a sobra branca).
            double raio = RaioDosCantos(item, contornoPeca, preset.Formato);
            var estado = g.Save();
            if (giro != 0) Girar(g, cx, cy, giro);
            using (var contorno = raio > 0 ? Contorno(contornoPeca, preset.Formato, raio) : Contorno(moldura, preset.Formato))
                g.SetClip(contorno, CombineMode.Intersect);
            g.DrawImage(img, pontos, origem, GraphicsUnit.Pixel, attrs);
            g.Restore(estado);

            ocupado.Add(EdicaoPagina.EnvolventeGirado(moldura, giro));
            if (EhReto(giro))
                contornosRetos.Add((EdicaoPagina.GirarRetangulo(contornoPeca, cx, cy, (int)Math.Round(giro)), raio));
            else
                contornosTortos.Add((contornoPeca, giro, cx, cy, raio));
        }

        if (larguraLinhaCorteMm > 0 && (preset.LinhaCorte || linhasAteBorda))
        {
            // Cor e espessura escolhidas (EstiloCorte); na tela, nunca mais fina que 1 pixel.
            using var caneta = new Pen(EstiloCorte.ContornoCor, (float)Math.Max(larguraLinhaCorteMm, EstiloCorte.ContornoMm));
            using var canetaBorda = new Pen(EstiloCorte.BordaCor, (float)Math.Max(larguraLinhaCorteMm, EstiloCorte.BordaMm));
            // Contorno de cada foto (opcional: chave "Linha de corte em volta das fotos").
            if (preset.LinhaCorte)
            {
                foreach (var (c, raio) in contornosRetos)
                    DesenharContorno(g, caneta, c, preset.Formato, raio);
                foreach (var (c, giro, cx, cy, raio) in contornosTortos)
                {
                    var estado = g.Save();
                    Girar(g, cx, cy, giro);
                    DesenharContorno(g, caneta, c, preset.Formato, raio);
                    g.Restore(estado);
                }
            }

            // Linhas até a borda da folha (refiladora): só para peças retas; as tortas só bloqueiam.
            if (linhasAteBorda)
            {
                var obstaculos = contornosTortos.Select(t => EdicaoPagina.EnvolventeGirado(t.Contorno, t.Giro)).ToList();
                foreach (var s in LinhasCorte.AteABorda(papel, contornosRetos.Select(t => t.Contorno).ToList(), obstaculos))
                    g.DrawLine(canetaBorda, (float)s.X1, (float)s.Y1, (float)s.X2, (float)s.Y2);
            }
        }

        if (mostrarCelulasVazias && larguraLinhaCorteMm > 0)
        {
            using var tracejado = new Pen(Color.FromArgb(160, 175, 195), larguraLinhaCorteMm) { DashStyle = DashStyle.Dash };
            for (int i = n; i < celulas.Count; i++)
            {
                // Casa vazia embaixo de uma foto movida/girada à mão: não desenha (só polui).
                if (ocupado.Any(c => EdicaoPagina.Sobrepoe(c, celulas[i]))) continue;
                DesenharContorno(g, tracejado, celulas[i], preset.Formato);
            }
        }
    }

    public static double GiroDaPeca(IReadOnlyList<double>? giros, int i) =>
        giros != null && i < giros.Count ? ((giros[i] % 360) + 360) % 360 : 0;

    /// <summary>Ângulo "reto" (0, 90, 180, 270): a peça continua com bordas na horizontal/vertical.</summary>
    public static bool EhReto(double giro)
    {
        double r = ((giro % 90) + 90) % 90;
        return r < 0.01 || r > 89.99;
    }

    /// <summary>Gira o desenho em volta de (cx, cy).</summary>
    public static void Girar(Graphics g, double cx, double cy, double graus)
    {
        g.TranslateTransform((float)cx, (float)cy);
        g.RotateTransform((float)graus);
        g.TranslateTransform((float)-cx, (float)-cy);
    }

    /// <summary>Raio (mm) dos cantos arredondados da peça; 0 = retos (ou peça redonda, que já é redonda).</summary>
    public static double RaioDosCantos(ItemImagem item, Retangulo contorno, Formato formato) =>
        formato == Formato.Circulo || item.Arredondar <= 0 ? 0
        : Math.Clamp(item.Arredondar, 0, 1) * Math.Min(contorno.Largura, contorno.Altura) / 2;

    private static GraphicsPath Contorno(Retangulo c, Formato formato, double raio = 0)
    {
        var path = new GraphicsPath();
        var r = new RectangleF((float)c.X, (float)c.Y, (float)c.Largura, (float)c.Altura);
        if (formato == Formato.Circulo) path.AddEllipse(r);
        else if (raio > 0.01) AdicionarArredondado(path, r, (float)raio);
        else path.AddRectangle(r);
        return path;
    }

    /// <summary>Retângulo de cantos redondos (raio até a metade do lado menor = "pílula").</summary>
    public static void AdicionarArredondado(GraphicsPath path, RectangleF r, float raio)
    {
        raio = Math.Min(raio, Math.Min(r.Width, r.Height) / 2);
        float d = raio * 2;
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
    }

    private static void DesenharContorno(Graphics g, Pen caneta, Retangulo c, Formato formato, double raio = 0)
    {
        // A linha fica centrada no contorno: não aumenta o tamanho da peça.
        if (raio > 0.01 && formato != Formato.Circulo)
        {
            using var path = Contorno(c, formato, raio);
            g.DrawPath(caneta, path);
        }
        else if (formato == Formato.Circulo)
            g.DrawEllipse(caneta, (float)c.X, (float)c.Y, (float)c.Largura, (float)c.Altura);
        else
            g.DrawRectangle(caneta, (float)c.X, (float)c.Y, (float)c.Largura, (float)c.Altura);
    }
}
