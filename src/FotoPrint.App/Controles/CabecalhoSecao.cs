using System.Drawing.Drawing2D;
using FotoPrint.Core;

namespace FotoPrint.App;

/// <summary>
/// Título de uma seção que abre e fecha (▾ / ▸). Fechada, mostra um resumo do que está escolhido
/// em uma segunda linha, para não precisar abrir só para conferir.
/// </summary>
sealed class CabecalhoSecao : Control
{
    private bool _aberta = true;
    private string _resumo = "";
    private readonly Transicao _luz, _seta; // mouse em cima; 0 = fechada, 1 = aberta

    public event EventHandler? Alternou;
    /// <summary>Ícone de traço à esquerda do título (vazio = sem ícone).</summary>
    public string Icone { get; init; } = "";
    private bool _destacado;
    /// <summary>Contorno aceso por um instante (o "Procurar" trouxe a pessoa até aqui).</summary>
    public bool Destacado { get => _destacado; set { _destacado = value; Invalidate(); } }
    public bool Aberta { get => _aberta; set { _aberta = value; _seta.Ir(value ? 1 : 0, 200); Height = Tema.E(value || _resumo.Length == 0 ? 48 : 64); Invalidate(); } }
    public string Resumo { get => _resumo; set { _resumo = value; Aberta = _aberta; } }
    /// <summary>Resumo em amarelo (ex.: margem de segurança desligada).</summary>
    public bool ResumoAlerta { get; set; }
    protected override void ScaleControl(SizeF factor, BoundsSpecified specified) { } // já usa a escala da tela

    public CabecalhoSecao()
    {
        _luz = new Transicao(this);
        _seta = new Transicao(this, 1);
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
               | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        SetStyle(ControlStyles.StandardDoubleClick, false);
        Cursor = Cursors.Hand;
        Height = Tema.E(48);
        TabStop = true;
    }

    protected override void OnMouseEnter(EventArgs e) { _luz.Ir(1, 120); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _luz.Ir(0, 180); base.OnMouseLeave(e); }
    protected override void OnClick(EventArgs e) { Alternar(); base.OnClick(e); }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Enter or Keys.Space) Alternar();
        base.OnKeyDown(e);
    }

    private void Alternar()
    {
        Aberta = !Aberta;
        Alternou?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var p = Tema.Atual;
        var g = e.Graphics;
        g.Clear(Tema.Misturar(p.Superficie, p.SuperficieHover, _luz.Valor));
        var linha = TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter;
        bool comResumo = !_aberta && _resumo.Length > 0;
        int x = Tema.E(14);
        if (Icone.Length > 0)
        {
            int lado = Tema.E(18);
            Icones.Desenhar(g, Icone, new RectangleF(x, (Height - lado) / 2f, lado, lado), _aberta ? p.TextoDestaque : p.TextoSecundario);
            x += Tema.E(28);
        }
        TextRenderer.DrawText(g, Text, Tema.Fonte(10.5f, FontStyle.Bold), new Rectangle(x, comResumo ? Tema.E(6) : 0, Width - x - Tema.E(42), comResumo ? Tema.E(30) : Height),
            p.Texto, linha | TextFormatFlags.NoPadding);
        // A seta gira de ▸ para ▾.
        var antes = g.Save();
        g.TranslateTransform(Width - Tema.E(27), Height / 2f);
        g.RotateTransform(90 * _seta.Valor);
        Icones.Desenhar(g, "▸", new RectangleF(-Tema.E(9), -Tema.E(9), Tema.E(18), Tema.E(18)), p.TextoSecundario);
        g.Restore(antes);
        if (comResumo)
            TextRenderer.DrawText(g, _resumo, Tema.Fonte(8.75f), new Rectangle(x, Tema.E(33), Width - x - Tema.E(42), Tema.E(20)),
                ResumoAlerta ? p.AvisoTexto : p.TextoSecundario, linha | TextFormatFlags.NoPadding);
        if (Focused && ShowFocusCues)
            using (var pen = new Pen(p.Foco))
            using (var pf = Tema.Arredondado(new RectangleF(2, 2, Width - 5, Height - 5), 12))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.DrawPath(pen, pf);
            }
        Tema.PintarContorno(g, this, emCima: true, embaixo: !_aberta);
        if (!_destacado) return;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var aceso = new Pen(p.Foco, 2);
        using var forma = Tema.Arredondado(new RectangleF(1, 1, Width - 3, Height - 3), Tema.RaioCartao);
        g.DrawPath(aceso, forma);
    }
}
