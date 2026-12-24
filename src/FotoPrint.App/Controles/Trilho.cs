using System.Drawing.Drawing2D;

namespace FotoPrint.App;

/// <summary>
/// Coluna de ícones na ponta esquerda: o tipo de trabalho (Fotos, Frente e verso, Pôster, Silhouette). Tipo novo de
/// trabalho entra aqui; cabem uns 7.
/// </summary>
sealed class Trilho : Control
{
    private int _selecionado, _sobre = -1;
    private readonly ToolTip _dicas = new();
    private readonly Transicao _lugar; // onde está a pílula (desliza até o escolhido)

    /// <summary>Muda quando a PESSOA escolhe (mudar <see cref="Selecionado"/> pelo código não dispara).</summary>
    public event EventHandler? Escolheu;

    public (string Icone, string Texto, string Dica)[] Opcoes { get; init; } = [];
    public int Selecionado { get => _selecionado; set { if (_selecionado == value) return; _selecionado = value; _lugar.Ir(value, 240); } }

    public Trilho()
    {
        _lugar = new Transicao(this);
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
               | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        SetStyle(ControlStyles.StandardDoubleClick, false);
        Tag = "barra";
        TabStop = true;
        AccessibleName = "Tipo de trabalho";
    }

    private static int AlturaItem => Tema.E(68);
    private Rectangle Item(int i) => new(Tema.E(6), Tema.E(12) + i * (AlturaItem + Tema.E(4)), Width - Tema.E(13), AlturaItem);
    private int Em(Point p) { for (int i = 0; i < Opcoes.Length; i++) if (Item(i).Contains(p)) return i; return -1; }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int i = Em(e.Location);
        if (i == _sobre) return;
        _sobre = i;
        Cursor = i >= 0 ? Cursors.Hand : Cursors.Default;
        _dicas.SetToolTip(this, i >= 0 ? Opcoes[i].Dica : null);
        Invalidate();
    }
    protected override void OnMouseLeave(EventArgs e) { _sobre = -1; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button == MouseButtons.Left) Escolher(Em(e.Location));
    }
    protected override bool IsInputKey(Keys k) => k is Keys.Up or Keys.Down || base.IsInputKey(k);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Up) Escolher(_selecionado - 1);
        if (e.KeyCode == Keys.Down) Escolher(_selecionado + 1);
        base.OnKeyDown(e);
    }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    private void Escolher(int i)
    {
        if (i < 0 || i >= Opcoes.Length || i == _selecionado) return;
        Selecionado = i;
        Escolheu?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var p = Tema.Atual;
        var g = e.Graphics;
        // Escuro nos dois temas.
        using (var fundo = new LinearGradientBrush(new Rectangle(0, -1, Width, Height + 2), p.Escuro ? Color.FromArgb(0x11, 0x16, 0x20) : Color.FromArgb(0x16, 0x24, 0x4C), p.Escuro ? Color.FromArgb(0x0B, 0x0E, 0x15) : Color.FromArgb(0x0F, 0x1A, 0x39), 90f))
            g.FillRectangle(fundo, ClientRectangle);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (Opcoes.Length > 0)
        {
            int de = Math.Clamp((int)_lugar.Valor, 0, Opcoes.Length - 1), ate = Math.Min(de + 1, Opcoes.Length - 1);
            float meio = _lugar.Valor - de;
            var pilula = (RectangleF)Item(de);
            pilula.Y += (Item(ate).Y - pilula.Y) * meio;
            var (a, b) = (Tema.Areas[de], Tema.Areas[ate]);
            Tema.Cheio(g, pilula, Tema.E(14f), (Tema.Misturar(a.A, b.A, meio), Tema.Misturar(a.B, b.B, meio)));
            if (Focused && ShowFocusCues) using (var pen = new Pen(Color.White, 2)) using (var pf = Tema.Arredondado(pilula, Tema.E(14f))) g.DrawPath(pen, pf);
        }
        for (int i = 0; i < Opcoes.Length; i++)
        {
            var r = Item(i);
            bool sel = i == _selecionado;
            if (!sel && i == _sobre) Tema.DesenharBloco(g, r, Tema.E(12f), Color.FromArgb(28, 255, 255, 255), Color.Transparent, luz: Color.Transparent);
            int lado = Tema.E(20);
            var formato = TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding;
            var fonte = Tema.Fonte(8.25f, sel ? FontStyle.Bold : FontStyle.Regular);
            int alt = TextRenderer.MeasureText(g, Opcoes[i].Texto, fonte, new Size(r.Width - 2, 0), formato).Height;
            int y = r.Y + (r.Height - lado - Tema.E(4) - alt) / 2;
            Icones.Desenhar(g, Opcoes[i].Icone, new RectangleF(r.X + (r.Width - lado) / 2f, y, lado, lado), sel ? Color.White : Tema.Misturar(Color.White, Tema.Areas[i].A, 0.48f));
            TextRenderer.DrawText(g, Opcoes[i].Texto, fonte, new Rectangle(r.X + 1, y + lado + Tema.E(4), r.Width - 2, alt), sel ? Color.White : Color.FromArgb(0xBC, 0xC4, 0xD2), formato);
        }
    }
}
