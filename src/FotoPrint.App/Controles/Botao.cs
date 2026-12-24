using System.Drawing.Drawing2D;
using FotoPrint.Core;

namespace FotoPrint.App;

enum EstiloBotao { Primario, Secundario, Fantasma, Ligado, Perigo }

/// <summary>Botão com cantos arredondados que segue o tema.</summary>
sealed class Botao : Button
{
    private readonly Transicao _luz, _aperto; // 0 a 1: mouse em cima, apertado
    private EstiloBotao _estilo = EstiloBotao.Secundario;

    public EstiloBotao Estilo { get => _estilo; set { _estilo = value; Invalidate(); } }
    /// <summary>Ícone e texto encostados à esquerda (botões em colunas, para os ícones ficarem alinhados).</summary>
    public bool AEsquerda { get; init; }
    /// <summary>Cor fixa do texto (ex.: vermelho no "remover").</summary>
    public Func<Paleta, Color>? CorTexto { get; set; }

    public Botao()
    {
        _luz = new Transicao(this);
        _aperto = new Transicao(this);
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
               | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Cursor = Cursors.Hand;
        Height = 40;
    }

    // ---- Largura: nunca menor que o texto (as medidas do código são um mínimo) ----

    private (string? Icone, string Texto, bool Seta) _partes = (null, "", false);
    private int LadoIcone => Tema.E(18);

    protected override void OnTextChanged(EventArgs e)
    {
        _partes = Icones.Separar(Text);
        GarantirLargura();
        Invalidate();
        base.OnTextChanged(e);
    }
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); GarantirLargura(); }
    protected override void OnParentFontChanged(EventArgs e) { base.OnParentFontChanged(e); GarantirLargura(); }

    private int LarguraConteudo()
    {
        int w = _partes.Texto.Length > 0 ? TextRenderer.MeasureText(_partes.Texto, Font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width + 2 : 0;
        if (_partes.Icone != null) w += LadoIcone + (w > 0 ? Tema.E(8) : 0);
        if (_partes.Seta) w += Tema.E(6) + Tema.E(14);
        return w;
    }

    private void GarantirLargura()
    {
        // Antes de aparecer, a janela ainda vai ser escalada: só confere depois.
        if (!IsHandleCreated || Dock != DockStyle.None || _partes.Texto.Length == 0) return;
        int precisa = LarguraConteudo() + Tema.E(28);
        if (Width < precisa) Width = precisa;
    }

    protected override void OnMouseEnter(EventArgs e) { _luz.Ir(1, 120); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _luz.Ir(0, 180); _aperto.Ir(0); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { _aperto.Ir(1, 80); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _aperto.Ir(0, 160); base.OnMouseUp(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var p = Tema.Atual;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? p.Fundo);

        float luzMouse = Enabled ? _luz.Valor : 0;
        Color Aceso(Color c) => Color.FromArgb((int)(c.A * luzMouse), c);
        Color fundo, texto;
        var borda = Color.Transparent;
        Color? faceBase = null, luz = null;
        switch (_estilo)
        {
            case EstiloBotao.Primario:
                // Degradê da marca; um pouco mais claro sob o mouse.
                float clarear = 0.1f * luzMouse * (1 - _aperto.Valor);
                fundo = !Enabled ? p.Borda : Tema.Misturar(p.Principal, Color.White, clarear);
                faceBase = Enabled ? Tema.Misturar(p.PrincipalBase, Color.White, clarear) : null;
                luz = Color.FromArgb(46, 255, 255, 255);
                texto = p.DestaqueTexto;
                break;
            case EstiloBotao.Perigo:
                fundo = Tema.Misturar(Color.FromArgb(0xD9, 0x2D, 0x37), Color.White, 0.1f * luzMouse * (1 - _aperto.Valor));
                faceBase = Tema.Misturar(fundo, Color.Black, 0.15f);
                luz = Color.FromArgb(46, 255, 255, 255);
                texto = Color.White;
                break;
            case EstiloBotao.Secundario:
                fundo = !Enabled ? p.Superficie : Tema.Misturar(p.CartaoInterno, p.SuperficieHover, luzMouse);
                texto = p.Texto;
                borda = Tema.MisturarComAlfa(p.BordaCartao, p.ContornoHover, luzMouse);
                break;
            case EstiloBotao.Ligado:
                fundo = Tema.Misturar(p.LigadoFundo, p.Foco, 0.12f * luzMouse);
                texto = p.LigadoTexto;
                borda = Tema.MisturarComAlfa(p.LigadoBorda, p.Foco, luzMouse);
                break;
            default:
                fundo = Aceso(p.SuperficieHover);
                borda = Aceso(p.ContornoHover);
                luz = Color.Transparent;
                texto = p.Texto;
                break;
        }
        if (CorTexto != null) texto = CorTexto(p);
        if (!Enabled) texto = p.Desligado;

        // Apertado: encolhe um pouco (o padrão é 97%).
        var faceR = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        if (Enabled) faceR.Inflate(-Math.Min(3, Width * 0.015f) * _aperto.Valor, -Math.Min(1.5f, Height * 0.03f) * _aperto.Valor);
        float raio = Tema.RaioBotao(Height);
        if (fundo.A > 0) Tema.DesenharBloco(g, faceR, raio, fundo, borda, 1, faceBase, Enabled ? luz : Color.Transparent);
        if (Focused && ShowFocusCues)
            using (var pen = new Pen(_estilo is EstiloBotao.Primario or EstiloBotao.Perigo ? p.DestaqueTexto : p.Foco, 2))
            using (var pf = Tema.Arredondado(RectangleF.Inflate(faceR, -1.5f, -1.5f), raio - 1.5f))
                g.DrawPath(pen, pf);

        // Ícone, texto e seta, centralizados juntos.
        var (icone, rotulo, seta) = _partes;
        float total = Math.Min(LarguraConteudo(), faceR.Width - Tema.E(8));
        float x = AEsquerda ? faceR.X + Math.Min(Tema.E(12f), Math.Max(0, faceR.Width - total)) : faceR.X + (faceR.Width - total) / 2, meio = faceR.Y + faceR.Height / 2;
        float fimTexto = x + total - (seta ? Tema.E(20) : 0);
        if (icone != null)
        {
            int lado = LadoIcone;
            if (rotulo.Length == 0) x = faceR.X + (faceR.Width - lado) / 2;
            Icones.Desenhar(g, icone, new RectangleF(x, meio - lado / 2f, lado, lado), texto);
            x += lado + Tema.E(8);
        }
        if (rotulo.Length > 0)
            TextRenderer.DrawText(g, rotulo, Font, Rectangle.FromLTRB((int)x, (int)faceR.Y, (int)Math.Ceiling(fimTexto), (int)faceR.Bottom), texto,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        if (seta) Icones.Desenhar(g, "▾", new RectangleF(fimTexto + Tema.E(6), meio - Tema.E(7), Tema.E(14), Tema.E(14)), texto, 2.2f);
    }
}
