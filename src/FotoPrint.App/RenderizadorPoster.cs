using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using FotoPrint.Core;

namespace FotoPrint.App;

/// <summary>
/// Uma folha A4 de um pôster montado à mão: a região do quadro que ela imprime e só as peças que aparecem ali
/// (posições em mm do quadro).
/// </summary>
sealed record FolhaMontada(PlanoPoster Grade, FolhaPoster Folha, Preset Preset,
    List<ItemImagem> Pecas, List<Retangulo> Celulas, List<double> Giros, int Poster)
{
    /// <summary>A borda branca do traçado (adesivo) passa da peça até 2 cm: a folha vizinha também mostra.</summary>
    private const double FolgaDoTracadoMm = 20;

    public static FolhaMontada De(PlanoPoster grade, FolhaPoster folha, Preset preset, IReadOnlyList<ItemImagem> pecas,
        IReadOnlyList<Retangulo> celulas, IReadOnlyList<double>? giros, int poster)
    {
        var aparecem = Enumerable.Range(0, Math.Min(pecas.Count, celulas.Count))
            .Where(i => MontagemPoster.Aparece(celulas[i], Renderizador.GiroDaPeca(giros, i), folha.Regiao,
                pecas[i].TracadoMm != null ? FolgaDoTracadoMm : 0)).ToList();
        return new FolhaMontada(grade, folha, preset, aparecem.Select(i => pecas[i]).ToList(), aparecem.Select(i => celulas[i]).ToList(),
            aparecem.Select(i => Renderizador.GiroDaPeca(giros, i)).ToList(), poster);
    }

    public Papel Quadro => new("Pôster", Grade.LarguraMm, Grade.AlturaMm);

    /// <summary>Lados desta folha que encostam em outra (linhas de emenda), em mm da folha.</summary>
    public IEnumerable<(double X1, double Y1, double X2, double Y2)> Emendas()
    {
        var a = Grade.AreaImpressao;
        if (Folha.Coluna > 0) yield return (a.X, a.Y, a.X, a.Inferior);
        if (Folha.Coluna < Grade.Colunas - 1) yield return (a.Direita, a.Y, a.Direita, a.Inferior);
        if (Folha.Linha > 0) yield return (a.X, a.Y, a.Direita, a.Y);
        if (Folha.Linha < Grade.Linhas - 1) yield return (a.X, a.Inferior, a.Direita, a.Inferior);
    }
}

/// <summary>Desenho do pôster: cada folha (tela e impressora) e a visão geral (só na tela). Coordenadas em mm.</summary>
static class RenderizadorPoster
{
    private static readonly Color CorMarca = Color.FromArgb(120, 120, 120);
    /// <summary>Divisa entre as folhas, só na tela.</summary>
    private static readonly Color CorDivisa = Color.FromArgb(225, 20, 30);

    /// <summary>
    /// Uma folha, com a origem no canto do papel (já na orientação da folha). Padrão Epson: cada folha com a sua
    /// margem, sem sobreposição; a foto vai até a borda da área de impressão.
    /// <paramref name="img"/> pode ser reduzida; <paramref name="imgLarguraPx"/> é a largura da foto original.
    /// </summary>
    /// <param name="emendas">
    /// Linha fina na borda da foto em cada lado onde esta folha encontra outra: guia para cortar a margem branca
    /// rente à foto e emendar as folhas lado a lado.
    /// </param>
    public static void DesenharFolha(Graphics g, PlanoPoster plano, FolhaPoster folha, Bitmap img, int imgLarguraPx,
        float linhaMm, bool emendas)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.CompositingQuality = CompositingQuality.HighQuality;

        if (MotorPoster.RecorteDaFolha(plano, folha) is not var (origem, destino)) return; // folha só com branco
        DesenharTrecho(g, img, imgLarguraPx, origem, destino);
        if (!emendas) return;

        var a = plano.AreaImpressao;
        float x0 = (float)destino.X, y0 = (float)destino.Y, x1 = (float)destino.Direita, y1 = (float)destino.Inferior;
        const float tol = 0.05f;
        using var caneta = new Pen(CorMarca, linhaMm);
        // Só nos lados que encostam em outra folha (e onde a foto chega até a borda da área de impressão).
        if (folha.Coluna > 0 && Math.Abs(x0 - a.X) < tol) g.DrawLine(caneta, x0, y0, x0, y1);
        if (folha.Coluna < plano.Colunas - 1 && Math.Abs(x1 - a.Direita) < tol) g.DrawLine(caneta, x1, y0, x1, y1);
        if (folha.Linha > 0 && Math.Abs(y0 - a.Y) < tol) g.DrawLine(caneta, x0, y0, x1, y0);
        if (folha.Linha < plano.Linhas - 1 && Math.Abs(y1 - a.Inferior) < tol) g.DrawLine(caneta, x0, y1, x1, y1);
    }

    /// <summary>Pôster inteiro (só na tela): a foto, as folhas por cima e a folha atual destacada. Origem no canto do pôster.</summary>
    public static void DesenharVisaoGeral(Graphics g, PlanoPoster plano, FolhaPoster atual, Bitmap img, int imgLarguraPx,
        float pixelMm, Color destaque)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        DesenharTrecho(g, img, imgLarguraPx, plano.Imagem.Origem, plano.Imagem.Destino);
        DesenharGrade(g, plano, pixelMm);

        var a = atual.Regiao;
        using var caneta = new Pen(destaque, pixelMm * 3);
        g.DrawRectangle(caneta, (float)a.X, (float)a.Y, (float)a.Largura, (float)a.Altura);
    }

    /// <summary>Uma folha A4 de um pôster montado à mão: a região dela, dentro da área que a impressora alcança.</summary>
    public static void DesenharFolhaMontada(Graphics g, FolhaMontada f, Func<ItemImagem, int, PosicaoImagem, Bitmap> obterImagem,
        float linhaMm, bool emendas)
    {
        var a = f.Grade.AreaImpressao;
        var r = f.Folha.Regiao;
        var estado = g.Save();
        g.IntersectClip(new RectangleF((float)a.X, (float)a.Y, (float)a.Largura, (float)a.Altura));
        g.TranslateTransform((float)(a.X - r.X), (float)(a.Y - r.Y));
        Renderizador.DesenharPagina(g, f.Quadro, f.Celulas, f.Preset, f.Pecas, obterImagem, larguraLinhaCorteMm: linhaMm,
            linhasAteBorda: false, mostrarCelulasVazias: false, giros: f.Giros, janela: r);
        g.Restore(estado);
        if (!emendas) return;
        using var caneta = new Pen(CorMarca, linhaMm);
        foreach (var (x1, y1, x2, y2) in f.Emendas()) g.DrawLine(caneta, (float)x1, (float)y1, (float)x2, (float)y2);
    }

    /// <summary>Só na tela: onde cada folha A4 começa e termina, com o nome dela. Origem no canto do pôster.</summary>
    public static void DesenharGrade(Graphics g, PlanoPoster plano, float pixelMm)
    {
        DesenharDivisas(g, plano, pixelMm);
        float menorLado = (float)Math.Min(plano.AreaImpressao.Largura, plano.AreaImpressao.Altura);
        using var fonte = new Font("Segoe UI", menorLado / 7, FontStyle.Bold, GraphicsUnit.World);
        using var formato = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        using var sombra = new SolidBrush(Color.FromArgb(110, 0, 0, 0));
        using var texto = new SolidBrush(Color.FromArgb(220, 255, 255, 255));
        foreach (var f in plano.Folhas)
        {
            var r = f.Regiao;
            var rf = new RectangleF((float)r.X, (float)r.Y, (float)r.Largura, (float)r.Altura);
            var sombraRet = rf;
            sombraRet.Offset(pixelMm * 1.5f, pixelMm * 1.5f);
            g.DrawString(f.Nome, fonte, sombra, sombraRet, formato);
            g.DrawString(f.Nome, fonte, texto, rf, formato);
        }
    }

    /// <summary>
    /// Grade por cima de um pôster que está sendo montado: as divisas e o nome de cada folha no canto, para não cobrir a foto.
    /// </summary>
    public static void DesenharGradeDaMontagem(Graphics g, PlanoPoster plano, float pixelMm)
    {
        DesenharDivisas(g, plano, pixelMm);
        using var fonte = new Font("Segoe UI", pixelMm * 13, FontStyle.Bold, GraphicsUnit.World);
        using var fundo = new SolidBrush(CorDivisa);
        foreach (var f in plano.Folhas)
        {
            var t = g.MeasureString(f.Nome, fonte);
            var caixa = new RectangleF((float)f.Regiao.X + pixelMm * 5, (float)f.Regiao.Y + pixelMm * 5, t.Width, t.Height);
            g.FillRectangle(fundo, caixa);
            g.DrawString(f.Nome, fonte, Brushes.White, caixa.Location);
        }
    }

    // ---- Margem de cada folha (só na tela) ----

    /// <summary>Espaço entre as folhas em "Folhas separadas".</summary>
    private const double VaoFolhasMm = 12;

    /// <summary>Tamanho, em mm, das folhas do pôster lado a lado, sem emendar.</summary>
    public static (double L, double A) TamanhoSeparadas(PlanoPoster plano) =>
        (plano.Colunas * plano.PapelFolha.LarguraMm + (plano.Colunas - 1) * VaoFolhasMm,
         plano.Linhas * plano.PapelFolha.AlturaMm + (plano.Linhas - 1) * VaoFolhasMm);

    /// <summary>
    /// "Folhas separadas": cada folha A4 como sai da impressora, com a margem dela em volta.
    /// <paramref name="desenharFolha"/> desenha uma folha com a origem no canto do papel.
    /// </summary>
    public static void DesenharSeparadas(Graphics g, PlanoPoster plano, float pixelMm, bool escuro, Action<FolhaPoster> desenharFolha)
    {
        var papel = new RectangleF(0, 0, (float)plano.PapelFolha.LarguraMm, (float)plano.PapelFolha.AlturaMm);
        using var sombra = new SolidBrush(Color.FromArgb(escuro ? 120 : 45, 0, 0, 0));
        using var fonte = new Font("Segoe UI", pixelMm * 13, FontStyle.Bold, GraphicsUnit.World);
        using var fundo = new SolidBrush(CorDivisa);
        foreach (var f in plano.Folhas)
        {
            var estado = g.Save();
            g.TranslateTransform((float)(f.Coluna * (papel.Width + VaoFolhasMm)), (float)(f.Linha * (papel.Height + VaoFolhasMm)));
            g.FillRectangle(sombra, pixelMm * 3, pixelMm * 4, papel.Width, papel.Height);
            g.FillRectangle(Brushes.White, papel);
            DesenharFaixaDaMargem(g, papel, plano.AreaImpressao);
            var dentro = g.Save();
            desenharFolha(f);
            g.Restore(dentro);
            var a = plano.AreaImpressao;
            var t = g.MeasureString(f.Nome, fonte);
            var caixa = new RectangleF((float)a.X + pixelMm * 5, (float)a.Y + pixelMm * 5, t.Width, t.Height);
            g.FillRectangle(fundo, caixa);
            g.DrawString(f.Nome, fonte, Brushes.White, caixa.Location);
            g.Restore(estado);
        }
    }

    /// <summary>Em volta do pôster inteiro (origem no canto dele): a margem das folhas da ponta, que sobra em branco no papel.</summary>
    public static void DesenharMargemExterna(Graphics g, PlanoPoster plano)
    {
        var a = plano.AreaImpressao;
        var fora = new RectangleF((float)-a.X, (float)-a.Y,
            (float)(plano.LarguraMm + plano.PapelFolha.LarguraMm - a.Largura), (float)(plano.AlturaMm + plano.PapelFolha.AlturaMm - a.Altura));
        DesenharFaixaDaMargem(g, fora, new Retangulo(0, 0, plano.LarguraMm, plano.AlturaMm));
    }

    private static void DesenharFaixaDaMargem(Graphics g, RectangleF papel, Retangulo imprime)
    {
        using var faixa = new Region(papel);
        faixa.Exclude(new RectangleF((float)imprime.X, (float)imprime.Y, (float)imprime.Largura, (float)imprime.Altura));
        using var hachura = new HatchBrush(HatchStyle.BackwardDiagonal, Color.FromArgb(135, 140, 155), Color.FromArgb(236, 238, 243));
        g.FillRegion(hachura, faixa);
    }

    /// <summary>
    /// Onde uma folha encontra a outra: tracejado vermelho sobre uma faixa branca, que aparece em qualquer foto (o vermelho
    /// some em foto vermelha; o branco, em foto clara). Só na tela, sempre da mesma grossura, com qualquer zoom.
    /// </summary>
    private static void DesenharDivisas(Graphics g, PlanoPoster plano, float pixelMm)
    {
        using var faixa = new Pen(Color.White, pixelMm * 4);
        using var tracejado = new Pen(CorDivisa, pixelMm * 2) { DashPattern = [5, 3] };
        void Linha(float x1, float y1, float x2, float y2) { g.DrawLine(faixa, x1, y1, x2, y2); g.DrawLine(tracejado, x1, y1, x2, y2); }
        foreach (var f in plano.Folhas)
        {
            var r = f.Regiao;
            if (f.Coluna > 0 && f.Linha == 0) Linha((float)r.X, 0, (float)r.X, (float)plano.AlturaMm);
            if (f.Linha > 0 && f.Coluna == 0) Linha(0, (float)r.Y, (float)plano.LarguraMm, (float)r.Y);
        }
    }

    private static void DesenharTrecho(Graphics g, Bitmap img, int imgLarguraPx, Retangulo origem, Retangulo destino)
    {
        double esc = img.Width / (double)imgLarguraPx;
        var src = new RectangleF((float)(origem.X * esc), (float)(origem.Y * esc), (float)(origem.Largura * esc), (float)(origem.Altura * esc));
        var pontos = new[]
        {
            new PointF((float)destino.X, (float)destino.Y),
            new PointF((float)destino.Direita, (float)destino.Y),
            new PointF((float)destino.X, (float)destino.Inferior),
        };
        using var attrs = new ImageAttributes();
        attrs.SetWrapMode(WrapMode.TileFlipXY);
        g.DrawImage(img, pontos, src, GraphicsUnit.Pixel, attrs);
    }
}
