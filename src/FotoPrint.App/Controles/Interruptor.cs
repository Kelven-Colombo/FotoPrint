using System.Drawing.Drawing2D;
using FotoPrint.Core;

namespace FotoPrint.App;

/// <summary>Chave liga/desliga (estilo celular) com texto ao lado.</summary>
sealed class Interruptor : Control
{
    private static int LarguraTrilho => Tema.E(42);
    private bool _ligado;
    private readonly Transicao _bola; // 0 = desligado, 1 = ligado

    public event EventHandler? CheckedChanged;

    public bool Checked
    {
        get => _ligado;
        set
        {
            if (_ligado == value) return;
            _ligado = value;
            _bola.Ir(value ? 1 : 0, 170);
            CheckedChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public Interruptor()
    {
        _bola = new Transicao(this);
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
               | ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.SupportsTransparentBackColor, true);
        SetStyle(ControlStyles.StandardDoubleClick, false); // dois cliques rápidos = liga e desliga
        Cursor = Cursors.Hand;
        Height = 34;
        TabStop = true;
    }

    protected override void OnTextChanged(EventArgs e) { AjustarLargura(); Invalidate(); base.OnTextChanged(e); }
    protected override void OnFontChanged(EventArgs e) { AjustarLargura(); base.OnFontChanged(e); }
    private void AjustarLargura() => Width = LarguraTrilho + Tema.E(10) + (Text.Length == 0 ? 0 : TextRenderer.MeasureText(Text, Font).Width + 4);
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); if (Text.Length > 0) AjustarLargura(); }

    protected override void OnClick(EventArgs e)
    {
        if (Enabled) { Focus(); Checked = !Checked; }
        base.OnClick(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Space && Enabled) Checked = !Checked;
        base.OnKeyDown(e);
    }

    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var p = Tema.Atual;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? p.Fundo);

        float alturaTrilho = Tema.E(24f), bolinha = Tema.E(18f), folga = (alturaTrilho - bolinha) / 2;
        var trilho = new RectangleF(1, (Height - alturaTrilho) / 2f, LarguraTrilho, alturaTrilho);
        var corTrilho = !Enabled ? p.Borda : Tema.Misturar(p.TrilhoDesligado, p.ChaveLigada, _bola.Valor);
        using (var path = Tema.Arredondado(trilho, alturaTrilho / 2))
        using (var b = new SolidBrush(corTrilho))
            g.FillPath(b, path);
        float x = trilho.X + folga + (trilho.Width - bolinha - folga * 2) * _bola.Valor;
        using (var bola = new SolidBrush(!Enabled ? p.Desligado : Tema.Misturar(Color.White, p.ChaveBola, _bola.Valor)))
            g.FillEllipse(bola, x, trilho.Y + folga, bolinha, bolinha);

        if (Focused && ShowFocusCues)
        {
            using var pen = new Pen(p.Foco, 1.5f);
            using var path = Tema.Arredondado(RectangleF.Inflate(trilho, 1, 1), alturaTrilho / 2 + 1);
            g.DrawPath(pen, path);
        }

        var areaTexto = new Rectangle(LarguraTrilho + Tema.E(10), 0, Width - LarguraTrilho - Tema.E(10), Height);
        TextRenderer.DrawText(g, Text, Font, areaTexto, Enabled ? p.Texto : p.Desligado,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
    }
}
