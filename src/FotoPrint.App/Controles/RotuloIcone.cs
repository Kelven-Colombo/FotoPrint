using System.Drawing.Drawing2D;
using FotoPrint.Core;

namespace FotoPrint.App;

/// <summary>Título com ícone de traço (cartões dos Ajustes).</summary>
sealed class RotuloIcone : Control
{
    private string _icone = "";
    public string Icone { get => _icone; set { _icone = value; Medir(); Invalidate(); } }
    protected override void ScaleControl(SizeF factor, BoundsSpecified specified) { } // já nasce na escala

    public RotuloIcone()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        TabStop = false;
    }

    protected override void OnTextChanged(EventArgs e) { Medir(); base.OnTextChanged(e); }
    protected override void OnFontChanged(EventArgs e) { Medir(); base.OnFontChanged(e); }

    private void Medir()
    {
        var t = TextRenderer.MeasureText(Text, Font);
        Size = new Size(Tema.E(26) + t.Width + Tema.E(4), Math.Max(Tema.E(30), t.Height + Tema.E(6)));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var p = Tema.Atual;
        e.Graphics.Clear(Parent?.BackColor ?? p.Superficie);
        int lado = Tema.E(18);
        Icones.Desenhar(e.Graphics, _icone, new RectangleF(0, (Height - lado) / 2f, lado, lado), p.TextoDestaque);
        TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(Tema.E(26), 0, Width - Tema.E(26), Height), p.Texto,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding);
    }
}
