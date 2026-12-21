using System.Drawing.Drawing2D;
using FotoPrint.Core;

namespace FotoPrint.App;

/// <summary>Card de um preset de pôster: miniatura da grade de folhas, quantas folhas e o tamanho final.</summary>
sealed class CardPoster : Control
{
    protected override void ScaleControl(SizeF factor, BoundsSpecified specified) { } // já nasce na escala da tela
    public PresetPoster Preset { get; }
    private PlanoPoster? _plano;
    private bool _selecionado, _sobre;

    /// <summary>Plano calculado para a foto de referência (decide grade, folhas em pé/deitadas e tamanho).</summary>
    public PlanoPoster? Plano { get => _plano; set { _plano = value; Invalidate(); } }
    public bool Selecionado { get => _selecionado; set { _selecionado = value; Invalidate(); } }

    public CardPoster(PresetPoster preset)
    {
        Preset = preset;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
               | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        SetStyle(ControlStyles.StandardDoubleClick, false);
        Cursor = Cursors.Hand;
        Height = CardPreset.AlturaCard;
        Margin = Tema.E(new Padding(0, 0, 8, 8));
        TabStop = true;
    }

    protected override void OnMouseEnter(EventArgs e) { _sobre = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _sobre = false; Invalidate(); base.OnMouseLeave(e); }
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

        // Miniatura: grade de folhas (cada folha com a proporção do A4, em pé ou deitada).
        int cols = _plano?.Colunas ?? Preset.Colunas, lins = _plano?.Linhas ?? Preset.Linhas;
        bool deitada = _plano?.FolhaDeitada ?? false;
        float fl = deitada ? 297 : 210, fa = deitada ? 210 : 297;
        float caixa = Tema.E(36);
        float esc = Math.Min(caixa / (cols * fl), caixa / (lins * fa));
        float gl = cols * fl * esc, ga = lins * fa * esc;
        float gx = Tema.E(10) + (caixa - gl) / 2, gy = (Height - ga) / 2;
        using (var folha = new SolidBrush(_selecionado ? p.MiniPecaLigada : p.MiniPeca))
            for (int c = 0; c < cols; c++)
                for (int l = 0; l < lins; l++)
                {
                    var fr = new RectangleF(gx + c * fl * esc, gy + l * fa * esc, fl * esc, fa * esc);
                    g.FillRectangle(folha, fr);
                    g.DrawRectangle(Pens.White, fr.X, fr.Y, fr.Width, fr.Height);
                }

        string tamanho = _plano == null ? "—" : "≈ " + Medidas.FormatarTamanhoCm(_plano.AreaImagem.Largura, _plano.AreaImagem.Altura);
        CardPreset.DesenharTextos(this, g, p, (int)(caixa + Tema.E(18)), Preset.Nome, $"{cols} × {lins}{(deitada ? " deitadas" : "")}",
            tamanho, _selecionado ? p.TextoDestaque : p.TextoSecundario);
    }
}
