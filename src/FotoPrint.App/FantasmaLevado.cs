using System.Drawing.Drawing2D;

namespace FotoPrint.App;

/// <summary>
/// A foto "na mão" ao arrastar para outra aba: miniatura, quantidade e o que vai acontecer ao soltar, ao lado do mouse.
/// É uma janelinha à parte porque a janela do projeto troca no meio do caminho. O mouse passa direto por ela.
/// </summary>
sealed class FantasmaLevado : Form
{
    private readonly Bitmap? _foto;
    private readonly int _quantas;
    private string _texto = "";

    public FantasmaLevado(Bitmap? foto, int quantas)
    {
        _foto = foto == null ? null : (Bitmap)foto.Clone();
        _quantas = quantas;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        DoubleBuffered = true;
        Opacity = 0.94;
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x08000000 /* não ativa */ | 0x20 /* o mouse atravessa */ | 0x80 /* fora do Alt+Tab */ | 0x8 /* por cima */;
            return cp;
        }
    }

    public void Seguir(Point tela, string texto)
    {
        if (texto != _texto)
        {
            _texto = texto;
            int lado = Tema.E(44);
            int largura = Tema.E(8) + lado + Tema.E(10) + TextRenderer.MeasureText(texto, Tema.Fonte(9.5f, FontStyle.Bold)).Width + Tema.E(12);
            Size = new Size(largura, lado + Tema.E(16));
            using var forma = Tema.Arredondado(new RectangleF(0, 0, Width, Height), Tema.E(12));
            Region?.Dispose();
            Region = new Region(forma);
            Invalidate();
        }
        var area = Screen.FromPoint(tela).WorkingArea;
        Location = new Point(Math.Min(tela.X + Tema.E(16), area.Right - Width), Math.Min(tela.Y + Tema.E(18), area.Bottom - Height));
        if (!Visible) Show();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var (g, p) = (e.Graphics, Tema.Atual);
        g.Clear(p.Superficie);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int lado = Tema.E(44), m = Tema.E(8);
        if (_foto != null)
        {
            float s = Math.Min((float)lado / _foto.Width, (float)lado / _foto.Height);
            float l = _foto.Width * s, a = _foto.Height * s;
            g.DrawImage(_foto, m + (lado - l) / 2, m + (lado - a) / 2, l, a);
        }
        if (_quantas > 1)
        {
            string n = _quantas > 99 ? "99+" : _quantas.ToString();
            var fonte = Tema.Fonte(8, FontStyle.Bold);
            int h = Tema.E(18), w = Math.Max(h, TextRenderer.MeasureText(n, fonte).Width + Tema.E(2));
            var r = new Rectangle(m + lado - w + Tema.E(4), m - Tema.E(4), w, h);
            using var b = new SolidBrush(p.PrincipalBase);
            using var c = Tema.Arredondado(r, h / 2f);
            g.FillPath(b, c);
            TextRenderer.DrawText(g, n, fonte, r, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
        TextRenderer.DrawText(g, _texto, Tema.Fonte(9.5f, FontStyle.Bold), new Rectangle(m + lado + Tema.E(10), 0, Width, Height), p.Texto,
            TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        using var borda = new Pen(p.Foco, Tema.E(1.5f));
        using var contorno = Tema.Arredondado(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Tema.E(12));
        g.DrawPath(borda, contorno);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _foto?.Dispose();
        base.Dispose(disposing);
    }
}
