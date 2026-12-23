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

    /// <summary>Muda quando a PESSOA escolhe (mudar <see cref="Selecionado"/> pelo código não dispara).</summary>
    public event EventHandler? Escolheu;

    public (string Icone, string Texto, string Dica)[] Opcoes { get; init; } = [];
    public int Selecionado { get => _selecionado; set { if (_selecionado == value) return; _selecionado = value; Invalidate(); } }

    public Trilho()
    {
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
        g.Clear(p.Barra);
        using (var linha = new Pen(p.BordaCartao)) g.DrawLine(linha, Width - 1, 0, Width - 1, Height);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        for (int i = 0; i < Opcoes.Length; i++)
        {
            var r = Item(i);
            bool sel = i == _selecionado;
            if (sel) Tema.DesenharBloco(g, r, Tema.E(12f), p.LigadoFundo, Focused && ShowFocusCues ? p.Foco : p.LigadoBorda);
            else if (i == _sobre) Tema.DesenharBloco(g, r, Tema.E(12f), p.SuperficieHover, Color.Transparent, luz: Color.Transparent);
            int lado = Tema.E(20);
            var formato = TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding;
            var fonte = Tema.Fonte(8.25f, sel ? FontStyle.Bold : FontStyle.Regular);
            int alt = TextRenderer.MeasureText(g, Opcoes[i].Texto, fonte, new Size(r.Width - 2, 0), formato).Height;
            int y = r.Y + (r.Height - lado - Tema.E(4) - alt) / 2;
            Icones.Desenhar(g, Opcoes[i].Icone, new RectangleF(r.X + (r.Width - lado) / 2f, y, lado, lado), sel ? p.TextoDestaque : p.TextoSecundario);
            TextRenderer.DrawText(g, Opcoes[i].Texto, fonte, new Rectangle(r.X + 1, y + lado + Tema.E(4), r.Width - 2, alt), sel ? p.LigadoTexto : p.TextoSecundario, formato);
        }
    }
}
