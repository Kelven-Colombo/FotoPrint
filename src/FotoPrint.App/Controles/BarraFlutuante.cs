using System.Drawing.Drawing2D;
using FotoPrint.Core;

namespace FotoPrint.App;

/// <summary>Barrinha com cantos arredondados que flutua sobre a prévia (zoom).</summary>
sealed class BarraFlutuante : FlowLayoutPanel
{
    public BarraFlutuante()
    {
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        WrapContents = false;
        Padding = new Padding(4);
        Tag = "superficie";
        DoubleBuffered = true;
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        using var path = Tema.Arredondado(new RectangleF(0, 0, Width, Height), Tema.RaioCartao);
        Region = new Region(path);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var pen = new Pen(Tema.Atual.Borda);
        using var path = Tema.Arredondado(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Tema.RaioCartao);
        e.Graphics.DrawPath(pen, path);
    }
}
