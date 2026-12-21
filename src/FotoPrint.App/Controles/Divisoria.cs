using System.Drawing.Drawing2D;
using FotoPrint.Core;

namespace FotoPrint.App;

/// <summary>Traço vertical fino que separa seções de uma barra de ferramentas.</summary>
sealed class Divisoria : Control
{
    protected override void ScaleControl(SizeF factor, BoundsSpecified specified) { }
    public Divisoria()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        Size = new Size(Tema.E(1), Tema.E(24));
        TabStop = false;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent?.BackColor ?? Tema.Atual.Barra);
        using var b = new SolidBrush(Tema.Atual.Borda);
        e.Graphics.FillRectangle(b, 0, 0, Width, Height);
    }
}
