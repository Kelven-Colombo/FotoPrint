using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace FotoPrint.App;

/// <summary>
/// "Fora das folhas", no pé do painel Camadas: as fotos arrastadas para fora do papel, apagadas (não são impressas).
/// Clicar repõe a foto na folha ativa; o botão direito abre o menu.
/// </summary>
sealed class ListaFora : Control
{
    private IReadOnlyList<ItemImagem> _fotos = [];
    private int _sob = -1;

    public event Action<ItemImagem>? Repor;
    public event Action<ItemImagem, Point>? MenuPedido;

    private static int AlturaTitulo => Tema.E(50);
    private static int AlturaLinha => Tema.E(56);
    public static int AlturaPara(int fotos) => AlturaTitulo + fotos * AlturaLinha;

    public ListaFora()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        SetStyle(ControlStyles.StandardDoubleClick, false);
    }

    // A altura sai do conteúdo, já na escala da tela.
    protected override void ScaleControl(SizeF factor, BoundsSpecified specified) { }

    public void Definir(IReadOnlyList<ItemImagem> fotos)
    {
        _fotos = [.. fotos];
        _sob = -1;
        Height = AlturaPara(_fotos.Count);
        Invalidate();
    }

    private int Em(Point p) => p.Y < AlturaTitulo ? -1 : (p.Y - AlturaTitulo) / AlturaLinha is var k && k < _fotos.Count ? k : -1;

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int k = Em(e.Location);
        Cursor = k >= 0 ? Cursors.Hand : Cursors.Default;
        if (k != _sob) { _sob = k; Invalidate(); }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_sob >= 0) { _sob = -1; Invalidate(); }
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (Em(e.Location) is not (>= 0 and var k)) return;
        if (e.Button == MouseButtons.Left) Repor?.Invoke(_fotos[k]);
        else if (e.Button == MouseButtons.Right) MenuPedido?.Invoke(_fotos[k], e.Location);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var (g, t) = (e.Graphics, Tema.Atual);
        g.Clear(Parent?.BackColor ?? t.Fundo);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        const TextFormatFlags texto = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
        using (var pen = new Pen(t.BordaCartao)) g.DrawLine(pen, 0, 1, Width, 1);
        TextRenderer.DrawText(g, "Fora das folhas", Tema.Fonte(9.5f, FontStyle.Bold), new Rectangle(0, Tema.E(6), Width, Tema.E(22)), t.TextoSecundario, texto);
        TextRenderer.DrawText(g, "Não imprimem. Clique para repor na folha.", Tema.Fonte(8.25f), new Rectangle(0, Tema.E(26), Width, Tema.E(20)), t.TextoSecundario, texto);

        using var apagada = new ImageAttributes();
        apagada.SetColorMatrix(new ColorMatrix { Matrix33 = 0.45f });
        for (int k = 0; k < _fotos.Count; k++)
        {
            bool sob = k == _sob;
            var r = new RectangleF(0.5f, AlturaTitulo + k * AlturaLinha + 0.5f, Width - 1.5f, AlturaLinha - Tema.E(6));
            Tema.DesenharBloco(g, r, Tema.E(10f), sob ? t.SuperficieHover : t.Superficie, sob ? t.ContornoHover : t.BordaCartao, 1);
            float lado = Tema.E(38f);
            var mini = _fotos[k].ObterMiniatura();
            float s = Math.Min(lado / mini.Width, lado / mini.Height);
            var foto = Rectangle.Round(new RectangleF(r.X + Tema.E(8f) + (lado - mini.Width * s) / 2, r.Y + (r.Height - mini.Height * s) / 2, mini.Width * s, mini.Height * s));
            g.DrawImage(mini, foto, 0, 0, mini.Width, mini.Height, GraphicsUnit.Pixel, apagada);
            int x = (int)(r.X + lado) + Tema.E(18), direita = sob ? Tema.E(72) : Tema.E(8);
            TextRenderer.DrawText(g, _fotos[k].Nome, Tema.Fonte(9.5f), new Rectangle(x, (int)r.Y, Math.Max(0, Width - x - direita), (int)r.Height), t.TextoSecundario, texto);
            if (sob)
                TextRenderer.DrawText(g, "↩ Repor", Tema.Fonte(8.5f, FontStyle.Bold), new Rectangle(Width - Tema.E(72), (int)r.Y, Tema.E(64), (int)r.Height),
                    t.TextoDestaque, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }
    }
}
