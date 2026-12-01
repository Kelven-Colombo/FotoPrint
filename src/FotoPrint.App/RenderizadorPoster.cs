using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using FotoPrint.Core;

namespace FotoPrint.App;

/// <summary>Desenho do pôster: cada folha (tela e impressora) e a visão geral (só na tela). Coordenadas em mm.</summary>
static class RenderizadorPoster
{
    private static readonly Color CorMarca = Color.FromArgb(120, 120, 120);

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

        using var contorno = new Pen(Color.FromArgb(200, 90, 90, 90), pixelMm) { DashStyle = DashStyle.Dash };
        float menorLado = (float)Math.Min(plano.AreaImpressao.Largura, plano.AreaImpressao.Altura);
        using var fonte = new Font("Segoe UI", menorLado / 7, FontStyle.Bold, GraphicsUnit.World);
        using var formato = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        using var sombra = new SolidBrush(Color.FromArgb(110, 0, 0, 0));
        using var texto = new SolidBrush(Color.FromArgb(220, 255, 255, 255));
        foreach (var f in plano.Folhas)
        {
            var r = f.Regiao;
            var rf = new RectangleF((float)r.X, (float)r.Y, (float)r.Largura, (float)r.Altura);
            g.DrawRectangle(contorno, rf.X, rf.Y, rf.Width, rf.Height);
            var sombraRet = rf;
            sombraRet.Offset(pixelMm * 1.5f, pixelMm * 1.5f);
            g.DrawString(f.Nome, fonte, sombra, sombraRet, formato);
            g.DrawString(f.Nome, fonte, texto, rf, formato);
        }

        var a = atual.Regiao;
        using var caneta = new Pen(destaque, pixelMm * 3);
        g.DrawRectangle(caneta, (float)a.X, (float)a.Y, (float)a.Largura, (float)a.Altura);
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
