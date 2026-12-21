using System.Drawing.Drawing2D;
using FotoPrint.Core;

namespace FotoPrint.App;

/// <summary>Lista com duas linhas por item (título + detalhe) que segue o tema.</summary>
sealed class ListaTema : ListBox
{
    public Func<object, (string Titulo, string Detalhe, string? Etiqueta)>? Formatar { get; set; }

    public ListaTema()
    {
        DrawMode = DrawMode.OwnerDrawFixed;
        ItemHeight = Tema.E(58);
        BorderStyle = BorderStyle.None;
        IntegralHeight = false;
    }

    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= Items.Count) return;
        var p = Tema.Atual;
        var g = e.Graphics;
        bool selecionado = (e.State & DrawItemState.Selected) != 0;

        using (var b = new SolidBrush(p.Superficie)) g.FillRectangle(b, e.Bounds);
        if (selecionado)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Tema.DesenharBloco(g, new RectangleF(e.Bounds.X + Tema.E(6), e.Bounds.Y + 1.5f, e.Bounds.Width - Tema.E(12), e.Bounds.Height - 5), Tema.E(10f),
                p.LigadoFundo, p.LigadoBorda, luz: Color.Transparent);
        }

        var item = Items[e.Index];
        var (titulo, detalhe, etiqueta) = Formatar?.Invoke(item) ?? (item.ToString() ?? "", "", null);
        using var negrito = new Font(Font, FontStyle.Bold);
        int x = e.Bounds.X + Tema.E(16), largura = e.Bounds.Width - Tema.E(32);
        int yTitulo = e.Bounds.Y + Tema.E(8), yDetalhe = e.Bounds.Y + Tema.E(30), linhaAltura = Tema.E(22);
        TextRenderer.DrawText(g, detalhe, Tema.Fonte(9), new Rectangle(x, yDetalhe, largura, linhaAltura), p.TextoSecundario,
            TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        if (etiqueta != null)
        {
            var (icone, texto, _) = Icones.Separar(etiqueta);
            int tam = TextRenderer.MeasureText(texto, Tema.Fonte(9)).Width, lado = icone != null ? Tema.E(15) : 0;
            int xe = e.Bounds.Right - Tema.E(14) - tam;
            TextRenderer.DrawText(g, texto, Tema.Fonte(9), new Rectangle(xe, yTitulo, tam, linhaAltura), p.TextoSecundario, TextFormatFlags.SingleLine);
            if (icone != null) Icones.Desenhar(g, icone, new RectangleF(xe - lado - 2, yTitulo + 1, lado, lado), p.TextoSecundario);
            largura -= tam + lado + Tema.E(8);
        }
        TextRenderer.DrawText(g, titulo, negrito, new Rectangle(x, yTitulo, largura, linhaAltura), selecionado ? p.LigadoTexto : p.Texto,
            TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

        if (selecionado) return;
        using var linha = new Pen(p.BordaCartao);
        g.DrawLine(linha, e.Bounds.X + 12, e.Bounds.Bottom - 1, e.Bounds.Right - 8, e.Bounds.Bottom - 1);
    }
}
