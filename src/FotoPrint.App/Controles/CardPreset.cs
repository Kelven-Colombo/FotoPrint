using System.Drawing.Drawing2D;
using FotoPrint.Core;

namespace FotoPrint.App;

/// <summary>Card de um preset: miniatura do layout, nome, tamanho em cm e quantidade por folha.</summary>
sealed class CardPreset : Control
{
    public Preset Preset { get; }
    private LayoutPagina? _layout;
    private bool _selecionado, _sobre;

    public LayoutPagina? LayoutFolha
    {
        get => _layout;
        set
        {
            // Só repinta se mudou (o Recalcular passa por todos os cards a cada mudança).
            bool igual = _layout != null && value != null && _layout.Papel == value.Papel && _layout.Celulas.SequenceEqual(value.Celulas);
            _layout = value;
            if (!igual) Invalidate();
        }
    }
    public bool Selecionado { get => _selecionado; set { if (_selecionado == value) return; _selecionado = value; Invalidate(); } }

    private int _marcaArraste;
    /// <summary>Arrastando outro card por cima: −1 = vai entrar antes deste (barra à esquerda), +1 = depois, 0 = nada.</summary>
    public int MarcaArraste { get => _marcaArraste; set { if (_marcaArraste == value) return; _marcaArraste = value; Invalidate(); } }

    public CardPreset(Preset preset)
    {
        Preset = preset;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
               | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        SetStyle(ControlStyles.StandardDoubleClick, false);
        Cursor = Cursors.Hand;
        Height = AlturaCard;
        Margin = Tema.E(new Padding(0, 0, 8, 8));
        TabStop = true;
        Dicas.SetToolTip(this, $"{preset.Nome}  ·  {preset.DescricaoTamanho}");
    }

    /// <summary>Altura dos cards compactos (dois por linha na lateral).</summary>
    public static int AlturaCard => Tema.E(80);
    protected override void ScaleControl(SizeF factor, BoundsSpecified specified) { } // já nasce na escala da tela
    internal static readonly ToolTip Dicas = new();

    protected override void OnMouseEnter(EventArgs e) { _sobre = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _sobre = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Enter or Keys.Space) OnClick(EventArgs.Empty);
        base.OnKeyDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var p = Tema.Atual;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? p.Fundo);

        var fundo = _selecionado ? p.LigadoFundo : _sobre ? p.SuperficieHover : p.Superficie;
        Tema.DesenharBloco(g, new RectangleF(1, 1, Width - 2.5f, Height - 2.5f), Tema.RaioCartao, fundo,
            _selecionado ? (_sobre ? p.Foco : p.LigadoBorda) : Focused ? p.Foco : _sobre ? p.ContornoHover : p.BordaCartao,
            _selecionado || _sobre ? 2 : 1);

        // Miniatura da folha (sempre branca) com as peças.
        int alturaMini = Height - Tema.E(24);
        var papel = _layout?.Papel ?? Papel.A4;
        float esc = (float)(alturaMini / papel.AlturaMm);
        var mini = new RectangleF(Tema.E(12), Tema.E(12), (float)(papel.LarguraMm * esc), alturaMini);
        g.FillRectangle(Brushes.White, mini);
        using (var pen = new Pen(p.Borda)) g.DrawRectangle(pen, mini.X, mini.Y, mini.Width, mini.Height);
        if (_layout != null)
        {
            using var peca = new SolidBrush(_selecionado ? p.MiniPecaLigada : p.MiniPeca);
            foreach (var c in _layout.Celulas)
            {
                var cr = new RectangleF(mini.X + (float)c.X * esc, mini.Y + (float)c.Y * esc, (float)c.Largura * esc, (float)c.Altura * esc);
                if (Preset.Formato == Formato.Circulo) g.FillEllipse(peca, cr);
                else
                {
                    g.FillRectangle(peca, cr);
                    g.DrawRectangle(Pens.White, cr.X, cr.Y, cr.Width, cr.Height);
                }
            }
        }

        int n = _layout?.PorFolha ?? 0;
        string qtd = n == 0 ? "Não cabe" : n == 1 ? "1 por folha" : $"{n} por folha";
        // Nome com a medida embaixo se couber em uma linha; nome comprido ocupa duas linhas.
        string? detalhe = Catalogo.MesmoNome(Preset.Nome.Replace(" ", ""), Preset.DescricaoTamanho.Replace(" cm", "").Replace(" ", ""))
            ? null : Preset.DescricaoTamanho;
        DesenharTextos(this, g, p, (int)(mini.Right + Tema.E(11)), Preset.Nome, detalhe, qtd, n == 0 ? p.Perigo : _selecionado ? p.TextoDestaque : p.TextoSecundario);
        if (_marcaArraste != 0)
        {
            using var barra = new SolidBrush(p.Foco);
            g.FillRectangle(barra, _marcaArraste < 0 ? 0 : Width - 4, 2, 4, Height - 4);
        }
    }

    /// <summary>Texto dos cards compactos: nome (até 2 linhas), detalhe (se couber) e a linha de destaque.</summary>
    internal static void DesenharTextos(Control c, Graphics g, Paleta p, int xt, string nome, string? detalhe, string destaque, Color corDestaque)
    {
        int largura = c.Width - xt - Tema.E(4), altura = c.Height;
        var fonteNome = Tema.Fonte(10, FontStyle.Bold);
        var fontePequena = Tema.Fonte(8.5f);
        var quebra = TextFormatFlags.Left | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding;
        var linha = TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding;
        int umaLinha = fonteNome.Height;
        int alturaNome = Math.Min(umaLinha * 2, TextRenderer.MeasureText(g, nome, fonteNome, new Size(largura, 0), quebra).Height);
        bool comDetalhe = detalhe != null && alturaNome <= umaLinha + 2;
        // Bloco de textos centralizado na altura do card.
        int total = alturaNome + (comDetalhe ? fontePequena.Height : 0) + fontePequena.Height + Tema.E(2);
        int y = Math.Max(Tema.E(4), (altura - total) / 2);
        TextRenderer.DrawText(g, nome, fonteNome, new Rectangle(xt, y, largura, alturaNome), p.Texto, quebra);
        y += alturaNome + Tema.E(1);
        if (comDetalhe)
        {
            TextRenderer.DrawText(g, detalhe, fontePequena, new Rectangle(xt, y, largura, fontePequena.Height), p.TextoSecundario, linha);
            y += fontePequena.Height;
        }
        TextRenderer.DrawText(g, destaque, fontePequena, new Rectangle(xt, y + Tema.E(1), largura, fontePequena.Height + 2), corDestaque, linha);
    }
}
