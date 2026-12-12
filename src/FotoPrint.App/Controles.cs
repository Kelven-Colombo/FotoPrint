using System.Drawing.Drawing2D;
using FotoPrint.Core;

namespace FotoPrint.App;

enum EstiloBotao { Primario, Secundario, Fantasma, Ligado }

/// <summary>Botão com cantos arredondados que segue o tema.</summary>
sealed class Botao : Button
{
    private bool _sobre, _pressionado;
    private EstiloBotao _estilo = EstiloBotao.Secundario;

    public EstiloBotao Estilo { get => _estilo; set { _estilo = value; Invalidate(); } }
    /// <summary>Cor fixa do texto (ex.: vermelho no "remover").</summary>
    public Func<Paleta, Color>? CorTexto { get; set; }

    public Botao()
    {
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

    protected override void OnMouseEnter(EventArgs e) { _sobre = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _sobre = false; _pressionado = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { _pressionado = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _pressionado = false; Invalidate(); base.OnMouseUp(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var p = Tema.Atual;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? p.Fundo);

        Color fundo, texto;
        var borda = Color.Transparent;
        Color? faceBase = null, luz = null;
        switch (_estilo)
        {
            case EstiloBotao.Primario:
                // Degradê da marca; um pouco mais claro sob o mouse.
                float clarear = _sobre && !_pressionado ? 0.1f : 0;
                fundo = !Enabled ? p.Borda : Tema.Misturar(p.Principal, Color.White, clarear);
                faceBase = Enabled ? Tema.Misturar(p.PrincipalBase, Color.White, clarear) : null;
                luz = Color.FromArgb(46, 255, 255, 255);
                texto = p.DestaqueTexto;
                break;
            case EstiloBotao.Secundario:
                fundo = !Enabled ? p.Superficie : _sobre ? p.SuperficieHover : p.CartaoInterno;
                texto = p.Texto;
                borda = Enabled && _sobre ? p.ContornoHover : p.BordaCartao;
                break;
            case EstiloBotao.Ligado:
                fundo = Enabled && _sobre ? Tema.Misturar(p.LigadoFundo, p.Foco, 0.12f) : p.LigadoFundo;
                texto = p.LigadoTexto;
                borda = Enabled && _sobre ? p.Foco : p.LigadoBorda;
                break;
            default:
                fundo = Enabled && _sobre ? p.SuperficieHover : Color.Transparent;
                if (Enabled && _sobre) borda = p.ContornoHover;
                luz = Color.Transparent;
                texto = p.Texto;
                break;
        }
        if (CorTexto != null) texto = CorTexto(p);
        if (!Enabled) texto = p.Desligado;

        // Apertado: encolhe um pouco (o padrão é 97%).
        var faceR = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        if (_pressionado && Enabled) faceR.Inflate(-Math.Min(3, Width * 0.015f), -Math.Min(1.5f, Height * 0.03f));
        float raio = Tema.RaioBotao(Height);
        if (fundo.A > 0) Tema.DesenharBloco(g, faceR, raio, fundo, borda, 1, faceBase, Enabled ? luz : Color.Transparent);
        if (Focused && ShowFocusCues)
            using (var pen = new Pen(_estilo == EstiloBotao.Primario ? p.DestaqueTexto : p.Foco, 2))
            using (var pf = Tema.Arredondado(RectangleF.Inflate(faceR, -1.5f, -1.5f), raio - 1.5f))
                g.DrawPath(pen, pf);

        // Ícone, texto e seta, centralizados juntos.
        var (icone, rotulo, seta) = _partes;
        float total = Math.Min(LarguraConteudo(), faceR.Width - Tema.E(8));
        float x = faceR.X + (faceR.Width - total) / 2, meio = faceR.Y + faceR.Height / 2;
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

/// <summary>Chave liga/desliga (estilo celular) com texto ao lado.</summary>
sealed class Interruptor : Control
{
    private static int LarguraTrilho => Tema.E(42);
    private bool _ligado;

    public event EventHandler? CheckedChanged;

    public bool Checked
    {
        get => _ligado;
        set
        {
            if (_ligado == value) return;
            _ligado = value;
            Invalidate();
            CheckedChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public Interruptor()
    {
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
        var corTrilho = !Enabled ? p.Borda : _ligado ? p.ChaveLigada : p.TrilhoDesligado;
        using (var path = Tema.Arredondado(trilho, alturaTrilho / 2))
        using (var b = new SolidBrush(corTrilho))
            g.FillPath(b, path);
        float x = _ligado ? trilho.Right - bolinha - folga : trilho.X + folga;
        using (var bola = new SolidBrush(!Enabled ? p.Desligado : _ligado ? p.ChaveBola : Color.White))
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

/// <summary>
/// Botões "grudados" em que só um fica escolhido (ex.: Fotos | Pôster, Prontos | Medida | Quantidade).
/// Mais limpo que vários botões soltos.
/// </summary>
sealed class Segmentado : Control
{
    private string[] _opcoes = [];
    private int _selecionado, _sobre = -1;

    /// <summary>Muda quando a PESSOA clica (mudar <see cref="Selecionado"/> pelo código não dispara).</summary>
    public event EventHandler? Escolheu;

    public string[] Opcoes { get => _opcoes; set { _opcoes = value; Invalidate(); } }
    public int Selecionado { get => _selecionado; set { _selecionado = value; Invalidate(); } }

    public Segmentado()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
               | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        SetStyle(ControlStyles.StandardDoubleClick, false);
        Cursor = Cursors.Hand;
        Height = 42;
        TabStop = true;
    }

    /// <summary>Onde começa cada opção (e o fim): a sobra é dividida por igual, então texto maior ganha mais espaço.</summary>
    private float[] Divisoes()
    {
        var bordas = new float[_opcoes.Length + 1];
        float ini = Tema.E(3), util = Width - 2 * ini - 1;
        var precisa = _opcoes.Select(o =>
        {
            var (icone, texto, _) = Icones.Separar(o);
            return TextRenderer.MeasureText(texto, Tema.Fonte(Font.Size, FontStyle.Bold), Size.Empty, TextFormatFlags.NoPadding).Width
                   + (icone != null ? Tema.E(24f) : 0) + Tema.E(12f);
        }).ToArray();
        float soma = precisa.Sum(), sobra = (util - soma) / Math.Max(1, _opcoes.Length);
        bordas[0] = ini;
        for (int i = 0; i < _opcoes.Length; i++)
            bordas[i + 1] = bordas[i] + (sobra >= 0 ? precisa[i] + sobra : precisa[i] * util / soma);
        return bordas;
    }

    private int IndiceEm(int x)
    {
        if (_opcoes.Length == 0) return -1;
        var d = Divisoes();
        for (int i = 0; i < _opcoes.Length; i++) if (x < d[i + 1]) return i;
        return _opcoes.Length - 1;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int i = IndiceEm(e.X);
        if (i != _sobre) { _sobre = i; Invalidate(); }
        base.OnMouseMove(e);
    }
    protected override void OnMouseLeave(EventArgs e) { _sobre = -1; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseClick(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left && Enabled) Escolher(IndiceEm(e.X));
        base.OnMouseClick(e);
    }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Left) Escolher(_selecionado - 1);
        if (e.KeyCode == Keys.Right) Escolher(_selecionado + 1);
        base.OnKeyDown(e);
    }
    protected override bool IsInputKey(Keys k) => k is Keys.Left or Keys.Right || base.IsInputKey(k);
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    private void Escolher(int i)
    {
        if (i < 0 || i >= _opcoes.Length || i == _selecionado) return;
        Selecionado = i;
        Escolheu?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var p = Tema.Atual;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? p.Fundo);
        var trilho = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using (var path = Tema.Arredondado(trilho, Tema.E(13f)))
        {
            using (var b = new SolidBrush(p.Escuro ? p.Entrada : p.FundoPreview)) g.FillPath(b, path);
            using var pen = new Pen(p.BordaCartao);
            g.DrawPath(pen, path);
        }
        if (_opcoes.Length == 0) return;
        var div = Divisoes();
        float raioOpcao = Tema.E(10f), folga = Tema.E(3);
        for (int i = 0; i < _opcoes.Length; i++)
        {
            var r = new RectangleF(div[i], folga, div[i + 1] - div[i] - 0.5f, Height - 2 * folga - 1);
            bool sel = i == _selecionado;
            if (sel)
            {
                // A opção escolhida em relevo leve, na cor de "ligado".
                if (Enabled) Tema.DesenharBloco(g, r, raioOpcao, p.LigadoFundo, p.LigadoBorda);
                else Tema.DesenharBloco(g, r, raioOpcao, p.Superficie, p.BordaCartao);
                if (Focused && ShowFocusCues) using (var pen = new Pen(p.Foco, 2)) using (var pf = Tema.Arredondado(r, raioOpcao)) g.DrawPath(pen, pf);
            }
            else if (i == _sobre && Enabled)
            {
                using var path = Tema.Arredondado(r, raioOpcao);
                using var b = new SolidBrush(p.SuperficieHover);
                g.FillPath(b, path);
                using var pen = new Pen(p.ContornoHover, 1.25f);
                g.DrawPath(pen, path);
            }
            var (icone, rotulo, _) = Icones.Separar(_opcoes[i]);
            var fonte = sel ? Tema.Fonte(Font.Size, FontStyle.Bold) : Font;
            var cor = !Enabled ? p.Desligado : sel ? p.LigadoTexto : p.TextoSecundario;
            float lado = icone != null ? Tema.E(17) : 0, entre = icone != null ? Tema.E(6) : 0;
            float wt = TextRenderer.MeasureText(rotulo, fonte, Size.Empty, TextFormatFlags.NoPadding).Width + 2;
            float x = r.X + Math.Max(Tema.E(4), (r.Width - lado - entre - wt) / 2);
            if (icone != null) Icones.Desenhar(g, icone, new RectangleF(x, r.Y + (r.Height - lado) / 2, lado, lado), sel && Enabled ? p.Foco : cor);
            x += lado + entre;
            TextRenderer.DrawText(g, rotulo, fonte, new Rectangle((int)x, (int)r.Y, (int)Math.Min(wt + 2, r.Right - x), (int)r.Height), cor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }
    }
}

/// <summary>
/// Título de uma seção que abre e fecha (▾ / ▸). Fechada, mostra um resumo do que está escolhido
/// em uma segunda linha, para não precisar abrir só para conferir.
/// </summary>
sealed class CabecalhoSecao : Control
{
    private bool _aberta = true, _sobre;
    private string _resumo = "";

    public event EventHandler? Alternou;
    public bool Aberta { get => _aberta; set { _aberta = value; Height = Tema.E(value || _resumo.Length == 0 ? 48 : 64); Invalidate(); } }
    public string Resumo { get => _resumo; set { _resumo = value; Aberta = _aberta; } }
    /// <summary>Resumo em amarelo (ex.: margem de segurança desligada).</summary>
    public bool ResumoAlerta { get; set; }
    protected override void ScaleControl(SizeF factor, BoundsSpecified specified) { } // já usa a escala da tela

    public CabecalhoSecao()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
               | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        SetStyle(ControlStyles.StandardDoubleClick, false);
        Cursor = Cursors.Hand;
        Height = Tema.E(48);
        TabStop = true;
    }

    protected override void OnMouseEnter(EventArgs e) { _sobre = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _sobre = false; Invalidate(); base.OnMouseLeave(e); }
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
        g.Clear(_sobre ? p.SuperficieHover : p.Superficie);
        var linha = TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter;
        bool comResumo = !_aberta && _resumo.Length > 0;
        int x = Tema.E(16);
        TextRenderer.DrawText(g, Text, Tema.Fonte(11, FontStyle.Bold), new Rectangle(x, comResumo ? Tema.E(6) : 0, Width - Tema.E(60), comResumo ? Tema.E(30) : Height),
            p.Texto, linha | TextFormatFlags.NoPadding);
        Icones.Desenhar(g, _aberta ? "▾" : "▸", new RectangleF(Width - Tema.E(36), (Height - Tema.E(18)) / 2f, Tema.E(18), Tema.E(18)), p.TextoSecundario);
        if (comResumo)
            TextRenderer.DrawText(g, _resumo, Tema.Fonte(8.75f), new Rectangle(x, Tema.E(34), Width - Tema.E(60), Tema.E(20)),
                ResumoAlerta ? p.AvisoTexto : p.TextoSecundario, linha | TextFormatFlags.NoPadding);
        if (Focused && ShowFocusCues)
            using (var pen = new Pen(p.Foco))
            using (var pf = Tema.Arredondado(new RectangleF(2, 2, Width - 5, Height - 5), 12))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.DrawPath(pen, pf);
            }
        Tema.PintarContorno(g, this, emCima: true, embaixo: !_aberta);
    }
}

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

/// <summary>Linha da lista de imagens: miniatura, nome, cópias e remover.</summary>
sealed class LinhaImagem : UserControl
{
    public ItemImagem Item { get; }
    public event EventHandler? CopiasAlteradas;
    public event EventHandler? RemoverClicado;
    public event EventHandler? GirarClicado;
    private readonly PictureBox _foto;

    private Label _nome = null!;
    private string? _papel;

    /// <summary>Frente e verso: "FRENTE 1", "VERSO 1"... antes do nome (null tira).</summary>
    public void DefinirPapel(string? papel)
    {
        if (_papel == papel) return;
        _papel = papel;
        _nome.Text = papel == null ? Item.Nome : $"{papel} · {Item.Nome}";
        bool verso = papel?.StartsWith("VERSO") == true;
        _nome.ForeColor = papel == null ? Tema.Atual.Texto : verso ? Tema.Atual.Perigo : Tema.Atual.TextoDestaque;
        // A quantidade de cartões é a das cópias da FRENTE: no verso o campo não vale.
        _copias.Enabled = !verso;
        _dicaAlerta.SetToolTip(_copias, verso ? "No frente e verso, a quantidade é a das cópias da frente." : "");
    }

    private bool _sincronizando;

    /// <summary>
    /// A linha continua a mesma e só lê o item de novo (cópias, miniatura, nome). Assim a lista não é refeita a cada
    /// mudança e a rolagem fica onde estava.
    /// </summary>
    public void Sincronizar()
    {
        _sincronizando = true;
        try
        {
            int copias = Math.Clamp(Item.Copias, (int)_copias.Minimum, (int)_copias.Maximum);
            if (_copias.Value != copias) _copias.Value = copias;
        }
        finally { _sincronizando = false; }
        var mini = Item.ObterMiniatura();
        if (!ReferenceEquals(_foto.Image, mini)) _foto.Image = mini;
        if (_papel == null && _nome.Text != Item.Nome) _nome.Text = Item.Nome;
    }

    /// <summary>Atualiza a miniatura depois de girar a foto.</summary>
    public void AtualizarMiniatura() => _foto.Image = Item.ObterMiniatura();

    // ---- Medida do elemento (modo livre): Largura × Altura cm + cadeado da proporção ----

    /// <summary>A pessoa mudou a medida ou o cadeado (o item já foi atualizado).</summary>
    public event EventHandler? MedidaAlterada;
    private FlowLayoutPanel _linhaMedida = null!;
    private NumericUpDown _numL = null!, _numA = null!;
    private Botao _cadeado = null!;
    private Botao _voltarMedida = null!;
    private bool _mostrandoMedida;
    /// <summary>Tamanho pronto: a medida digitada vira a medida própria da foto (<see cref="ItemImagem.ProntaLarguraMm"/>).</summary>
    private bool _pronto;
    /// <summary>Medida que está nos campos (base do cadeado no tamanho pronto).</summary>
    private (double L, double A) _mostrada;
    public static int AlturaNormal => Tema.E(96);
    public static int AlturaComMedida => Tema.E(146);
    protected override bool ScaleChildren => false; // já nasce na escala da tela
    protected override void ScaleControl(SizeF factor, BoundsSpecified specified) { }

    /// <summary>
    /// Liga a linha da medida (a linha fica mais alta). <paramref name="pronto"/>: num tamanho pronto, a medida
    /// digitada vale só para esta foto (↺ volta ao tamanho escolhido).
    /// </summary>
    public void DefinirModoLivre(bool mostrar, bool pronto = false)
    {
        if (_pronto != pronto)
        {
            _pronto = pronto;
            _dicaAlerta.SetToolTip(_numL, pronto ? "Largura desta foto na folha (cm). Só esta foto muda; as outras seguem o tamanho escolhido." : "Largura da foto na folha (cm)");
            _dicaAlerta.SetToolTip(_numA, pronto ? "Altura desta foto na folha (cm). Só esta foto muda; as outras seguem o tamanho escolhido." : "Altura da foto na folha (cm)");
        }
        _voltarMedida.Visible = pronto && Item.TemMedidaPronta;
        if (_linhaMedida.Visible == mostrar && Height == (mostrar ? AlturaComMedida : AlturaNormal)) return;
        _linhaMedida.Visible = mostrar;
        // A linha da medida nunca encosta na borda de baixo (o contorno de "selecionada" fica inteiro).
        Height = mostrar ? AlturaComMedida : AlturaNormal;
    }

    /// <summary>Mostra a medida atual do elemento (sem disparar <see cref="MedidaAlterada"/>).</summary>
    public void MostrarMedida(double larguraMm, double alturaMm)
    {
        if (_numL.Focused || _numA.Focused) return; // não atrapalha quem está digitando
        _mostrandoMedida = true;
        _mostrada = (larguraMm, alturaMm);
        _numL.Value = Math.Clamp((decimal)Math.Round(larguraMm / 10, 2), _numL.Minimum, _numL.Maximum);
        _numA.Value = Math.Clamp((decimal)Math.Round(alturaMm / 10, 2), _numA.Minimum, _numA.Maximum);
        AtualizarCadeado();
        _voltarMedida.Visible = _pronto && Item.TemMedidaPronta;
        _mostrandoMedida = false;
    }

    private void AtualizarCadeado()
    {
        _cadeado.Text = Item.ProporcaoTravada ? "🔒" : "🔓";
        _cadeado.Estilo = EstiloBotao.Secundario; // mesma caixa travado ou não: só o ícone muda
        _dicaAlerta.SetToolTip(_cadeado, Item.ProporcaoTravada
            ? "Proporção travada: mudar a largura muda a altura junto (e vice-versa). Clique para destravar."
            : "Proporção destravada: largura e altura livres (a foto é cortada ou sobra branco, conforme \"Cortar\"). Clique para travar.");
    }

    /// <param name="digitado">Valor ainda sendo digitado (cm) no campo que mudou: vale na hora, sem esperar o Enter.</param>
    private void MedidaDigitada(bool mudouLargura, decimal? digitado = null)
    {
        if (_mostrandoMedida) return;
        double l = (double)(mudouLargura && digitado is decimal dl ? dl : _numL.Value) * 10;
        double a = (double)(!mudouLargura && digitado is decimal da ? da : _numA.Value) * 10;
        // Base do cadeado: a medida atual (no pronto, a própria da foto ou a do tamanho escolhido).
        var (bl, ba) = _pronto ? _mostrada : (Item.LarguraMm, Item.AlturaMm);
        if (Item.ProporcaoTravada && bl > 0 && ba > 0)
        {
            double proporcao = ba / bl;
            if (mudouLargura) a = l * proporcao; else l = a / proporcao;
            _mostrandoMedida = true;
            // O campo em que se está digitando não é reescrito (o cursor não pula); só o outro acompanha.
            if (digitado == null || !mudouLargura) _numL.Value = Math.Clamp((decimal)Math.Round(l / 10, 2), _numL.Minimum, _numL.Maximum);
            if (digitado == null || mudouLargura) _numA.Value = Math.Clamp((decimal)Math.Round(a / 10, 2), _numA.Minimum, _numA.Maximum);
            _mostrandoMedida = false;
        }
        // Nada mudou (ex.: o Enter depois de já ter valido digitando): não recalcula de novo.
        if (Math.Abs(l - _mostrada.L) < 0.001 && Math.Abs(a - _mostrada.A) < 0.001) return;
        _mostrada = (l, a);
        if (_pronto)
        {
            Item.ProntaLarguraMm = l;
            Item.ProntaAlturaMm = a;
            _voltarMedida.Visible = true;
        }
        else
        {
            Item.LarguraMm = l;
            Item.AlturaMm = a;
        }
        MedidaAlterada?.Invoke(this, EventArgs.Empty);
    }

    private void MontarLinhaMedida()
    {
        NumericUpDown Num() => new() { Minimum = 0.5m, Maximum = 100m, DecimalPlaces = 2, Increment = 0.5m, Width = Tema.E(64), Margin = Padding.Empty };
        _numL = Num();
        _numA = Num();
        _cadeado = new Botao { Width = Tema.E(34), Height = Tema.E(36), Margin = Tema.E(new Padding(6, 0, 0, 0)) };
        _numL.ValueChanged += (_, _) => MedidaDigitada(true);
        _numA.ValueChanged += (_, _) => MedidaDigitada(false);
        // Vale enquanto digita (sem esperar Enter ou sair do campo), como no Canva.
        void AoDigitar(NumericUpDown n, bool largura)
        {
            if (_mostrandoMedida || !n.ContainsFocus) return;
            if (decimal.TryParse(n.Text.Replace('.', ','), System.Globalization.NumberStyles.Number,
                    System.Globalization.CultureInfo.GetCultureInfo("pt-BR"), out var v) && v >= n.Minimum && v <= n.Maximum)
                MedidaDigitada(largura, v);
        }
        _numL.TextChanged += (_, _) => AoDigitar(_numL, true);
        _numA.TextChanged += (_, _) => AoDigitar(_numA, false);
        _cadeado.Click += (_, _) =>
        {
            Item.ProporcaoTravada = !Item.ProporcaoTravada;
            AtualizarCadeado();
            MedidaAlterada?.Invoke(this, EventArgs.Empty);
        };
        _voltarMedida = new Botao { Text = "↺", Estilo = EstiloBotao.Fantasma, Width = Tema.E(30), Height = Tema.E(36), Margin = Tema.E(new Padding(2, 0, 0, 0)), Visible = false };
        _voltarMedida.Click += (_, _) =>
        {
            Item.ProntaLarguraMm = Item.ProntaAlturaMm = 0;
            _voltarMedida.Visible = false;
            MedidaAlterada?.Invoke(this, EventArgs.Empty);
        };
        _dicaAlerta.SetToolTip(_voltarMedida, "Voltar ao tamanho escolhido (como as outras fotos)");
        _dicaAlerta.SetToolTip(_numL, "Largura da foto na folha (cm)");
        _dicaAlerta.SetToolTip(_numA, "Altura da foto na folha (cm)");
        _linhaMedida = new FlowLayoutPanel
        {
            // Altura fixa: com AutoSize ela crescia (moldura dos campos) e a linha ficava alta demais.
            AutoSize = false, WrapContents = false, Location = new Point(Tema.E(24), Tema.E(90)),
            Size = new Size(Tema.E(280), Tema.E(48)), Visible = false, Margin = Padding.Empty,
        };
        _linhaMedida.Controls.AddRange([
            _numL,
            new Label { Text = "×", AutoSize = true, Margin = Tema.E(new Padding(3, 8, 3, 0)) },
            _numA,
            new Label { Text = "cm", AutoSize = true, Tag = "secundario", Margin = Tema.E(new Padding(3, 8, 0, 0)) },
            _cadeado,
            _voltarMedida,
        ]);
        Controls.Add(_linhaMedida);
    }

    public LinhaImagem(ItemImagem item)
    {
        Item = item;
        Height = AlturaNormal;
        Margin = Tema.E(new Padding(0, 0, 0, 8));
        Tag = "superficie";
        DoubleBuffered = true;

        var foto = _foto = new PictureBox
        {
            Image = item.ObterMiniatura(),
            SizeMode = PictureBoxSizeMode.Zoom,
            Size = new Size(Tema.E(56), Tema.E(64)),
            Location = new Point(Tema.E(24), Tema.E(16)),
        };
        var nome = _nome = new Label
        {
            Text = item.Nome,
            AutoEllipsis = true,
            Location = new Point(Tema.E(92), Tema.E(12)),
            Height = Tema.E(24),
            Font = new Font(Font.FontFamily, 9.75f, FontStyle.Bold),
        };
        var rotulo = new Label { Text = "Cópias", AutoSize = true, Location = new Point(Tema.E(92), Tema.E(53)), Tag = "secundario", Font = Tema.Fonte(9) };
        var copias = _copias = new NumericUpDown
        {
            Minimum = 1,
            Maximum = 999,
            Value = item.Copias,
            Width = Tema.E(50),
            Location = new Point(Tema.E(140), Tema.E(44)),
        };
        copias.ValueChanged += (_, _) =>
        {
            if (_sincronizando) return;
            Item.Copias = (int)copias.Value;
            CopiasAlteradas?.Invoke(this, EventArgs.Empty);
        };
        _alerta = new Label
        {
            Text = "⚠",
            AutoSize = true,
            Location = new Point(Tema.E(22), Tema.E(60)), // selo no canto da miniatura
            Tag = "aviso",
            Padding = new Padding(3, 1, 3, 1),
            Font = new Font(Font.FontFamily, 8.5f, FontStyle.Bold),
            Visible = false,
        };
        Controls.Add(_alerta);
        _alerta.BringToFront();
        var remover = new Botao
        {
            Text = "✕",
            Width = Tema.E(30),
            Height = Tema.E(36),
            Estilo = EstiloBotao.Fantasma,
            CorTexto = p => p.Perigo,
        };
        new ToolTip().SetToolTip(remover, "Remover da lista");
        remover.Click += (_, _) => RemoverClicado?.Invoke(this, EventArgs.Empty);
        var girar = new Botao
        {
            Text = "⟳",
            Width = Tema.E(30),
            Height = Tema.E(36),
            Estilo = EstiloBotao.Fantasma,
            Font = new Font(Font.FontFamily, 12f),
        };
        new ToolTip().SetToolTip(girar, "Girar a foto 90° dentro do quadro (todas as cópias)");
        girar.Click += (_, _) => GirarClicado?.Invoke(this, EventArgs.Empty);
        var cortar = _cortar = new Botao { Text = "✂", Width = Tema.E(30), Height = Tema.E(36), Estilo = EstiloBotao.Fantasma };
        cortar.Click += (_, _) =>
        {
            // Inverte só esta foto; se ficar igual ao geral, volta a seguir o geral.
            var nova = Item.EncaixeCom(_encaixeGeral) == Encaixe.Preencher ? Encaixe.Ajustar : Encaixe.Preencher;
            Item.EncaixeProprio = nova == _encaixeGeral ? null : nova;
            MostrarCorte(_encaixeGeral);
            CorteAlterado?.Invoke(this, EventArgs.Empty);
        };

        Controls.AddRange([foto, nome, rotulo, copias, cortar, girar, remover]);
        MontarLinhaMedida();
        AcompanharMouse(this);
        Resize += (_, _) =>
        {
            remover.Location = new Point(ClientSize.Width - remover.Width - Tema.E(6), Tema.E(44));
            girar.Location = new Point(remover.Left - girar.Width - Tema.E(2), Tema.E(44));
            cortar.Location = new Point(girar.Left - cortar.Width - Tema.E(2), Tema.E(44));
            nome.Width = ClientSize.Width - nome.Left - Tema.E(12);
            _linhaMedida.Width = Math.Max(Tema.E(100), ClientSize.Width - _linhaMedida.Left - Tema.E(6));
        };

        // Segurar e arrastar (pela foto, pelo nome ou pelo fundo) muda a ordem na lista.
        var dica = new ToolTip();
        foreach (var c in new Control[] { this, foto, nome, rotulo })
        {
            c.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) _inicioArraste = c.PointToScreen(e.Location); };
            c.MouseUp += (_, e) =>
            {
                if (_arrastando)
                {
                    _arrastando = false;
                    _inicioArraste = null;
                    ArrasteTerminou?.Invoke(this);
                    return;
                }
                // Clique sem arrastar: seleciona as peças desta foto na folha (como clicar numa camada no Canva).
                if (_inicioArraste != null && e.Button == MouseButtons.Left) Clicada?.Invoke(this, EventArgs.Empty);
                // Botão direito: o mesmo menu da peça na folha (como no painel de camadas do Canva).
                if (e.Button == MouseButtons.Right) MenuPedido?.Invoke(this, PointToClient(c.PointToScreen(e.Location)));
                _inicioArraste = null;
            };
            c.MouseMove += (_, e) =>
            {
                if (_arrastando) ArrasteMoveu?.Invoke(c.PointToScreen(e.Location));
                else IniciarArrasteSePreciso(c, e);
            };
            // Perdeu o mouse no meio do arraste (outra janela por cima): termina onde está.
            c.MouseCaptureChanged += (_, _) =>
            {
                if (_arrastando && !c.Capture) { _arrastando = false; ArrasteTerminou?.Invoke(this); }
            };
            if (c == this)
                MouseMove += (_, e) => { if (_inicioArraste == null) Cursor = NaAlca(e.Location) ? Cursors.SizeAll : Cursors.Default; };
            if (c != this) { c.Cursor = Cursors.Hand; dica.SetToolTip(c, "Clique para selecionar na folha · arraste (ou pela alça ⠿) para mudar a ordem das fotos nas folhas"); }
        }
    }

    private Point? _inicioArraste;
    private bool _arrastando;
    private readonly Botao _cortar;

    /// <summary>Começou a arrastar a linha (ponto na tela): a janela mostra o arraste animado.</summary>
    public event Action<LinhaImagem, Point>? ArrasteComecou;
    /// <summary>O mouse andou durante o arraste (ponto na tela).</summary>
    public event Action<Point>? ArrasteMoveu;
    /// <summary>Soltou (ou perdeu o mouse).</summary>
    public event Action<LinhaImagem>? ArrasteTerminou;

    /// <summary>Clicou na linha (sem arrastar).</summary>
    public event EventHandler? Clicada;
    /// <summary>Botão direito na linha: ponto (na linha) onde abrir o menu.</summary>
    public event Action<LinhaImagem, Point>? MenuPedido;

    private bool _selecionada;
    /// <summary>Alguma peça desta foto está selecionada na folha: a linha ganha o contorno de "escolhido".</summary>
    public bool Selecionada
    {
        get => _selecionada;
        set { if (_selecionada == value) return; _selecionada = value; Invalidate(); }
    }

    private bool _sobre;
    /// <summary>
    /// Mouse em cima da linha (ou de qualquer coisa dentro dela): contorno de destaque, como no Canva. Os controles de
    /// dentro cobrem a linha, então todos avisam; sair de um para o outro não conta como sair da linha.
    /// </summary>
    private void AcompanharMouse(Control c)
    {
        c.MouseEnter += (_, _) => { if (!_sobre) { _sobre = true; Invalidate(); } };
        c.MouseLeave += (_, _) =>
        {
            bool dentro = !IsDisposed && ClientRectangle.Contains(PointToClient(Cursor.Position));
            if (_sobre != dentro) { _sobre = dentro; Invalidate(); }
        };
        foreach (Control k in c.Controls) AcompanharMouse(k);
        c.ControlAdded += (_, e) => { if (e.Control != null) AcompanharMouse(e.Control); };
    }

    /// <summary>Alça ⠿ na ponta esquerda: segurar e arrastar muda a ordem (e a camada na folha).</summary>
    private bool NaAlca(Point p) => p.X < Tema.E(22);

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        {
            var aa = g.SmoothingMode;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            float cx = Tema.E(12f), cy = Tema.E(48f), d = Tema.E(2.4f), esp = Tema.E(5f);
            using var ponto = new SolidBrush(Tema.Atual.Desligado);
            for (int c = 0; c < 2; c++)
                for (int l = -1; l <= 1; l++)
                    g.FillEllipse(ponto, cx + (c - 0.5f) * esp - d / 2, cy + l * esp - d / 2, d, d);
            g.SmoothingMode = aa;
        }
        if (!_selecionada && !_sobre) return;
        var antes = g.SmoothingMode;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using var path = Tema.Arredondado(new RectangleF(1, 1, Width - 3, Height - 3), Tema.RaioCartao);
        using var pen = new Pen(_selecionada ? Tema.Atual.Foco : Tema.Atual.ContornoHover, _selecionada ? 2 : 1.5f);
        g.DrawPath(pen, path);
        g.SmoothingMode = antes;
    }
    private Encaixe _encaixeGeral = Encaixe.Preencher;

    /// <summary>A pessoa ligou/desligou o "Cortar para preencher" só desta foto (o item já foi atualizado).</summary>
    public event EventHandler? CorteAlterado;

    /// <summary>Mostra o ✂ aceso se esta foto é cortada para preencher (a dela, ou o geral da tela).</summary>
    public void MostrarCorte(Encaixe geral)
    {
        _encaixeGeral = geral;
        bool corta = Item.EncaixeCom(geral) == Encaixe.Preencher;
        bool propria = Item.EncaixeProprio != null;
        _cortar.Estilo = corta ? EstiloBotao.Ligado : EstiloBotao.Fantasma;
        if (Item.EncaixeProprio == Encaixe.Esticar)
        {
            _dicaAlerta.SetToolTip(_cortar, "Esta foto está esticada (deformada) para ocupar a peça. " +
                "Clique para voltar a cortar para preencher.");
            _cortar.Invalidate();
            return;
        }
        _dicaAlerta.SetToolTip(_cortar, (corta ? "Esta foto é cortada para preencher a peça." : "Esta foto sai inteira, sem cortes.")
            + (propria && Item.EncaixeProprio != geral ? "\nSó esta foto (a chave geral diz o contrário)." : "\nIgual à chave geral \"Cortar para preencher\".")
            + "\nClique para trocar só nesta foto.");
        _cortar.Invalidate();
    }
    private readonly NumericUpDown _copias;
    private readonly Label _alerta;
    private readonly ToolTip _dicaAlerta = new();

    /// <summary>Muda as cópias pela tela (dispara <see cref="CopiasAlteradas"/>).</summary>
    public void DefinirCopias(int copias) => _copias.Value = Math.Clamp(copias, (int)_copias.Minimum, (int)_copias.Maximum);

    /// <summary>Mostra o alerta de resolução baixa (dpi = null esconde).</summary>
    public bool AlertaResolucao => _alerta.Visible;

    public void MostrarAlertaResolucao(double? dpi)
    {
        _alerta.Visible = dpi != null;
        if (dpi != null) _alerta.BringToFront();
        if (dpi is double d)
            _dicaAlerta.SetToolTip(_alerta,
                $"Resolução baixa para este tamanho: cerca de {d:0} DPI.\n" +
                $"A foto pode sair borrada (o ideal é {EncaixeImagem.DpiMinimoRecomendado:0} DPI ou mais).\n" +
                "Dá para imprimir mesmo assim.");
    }

    private void IniciarArrasteSePreciso(Control origem, MouseEventArgs e)
    {
        if (_inicioArraste is not Point inicio || e.Button != MouseButtons.Left) return;
        var agora = origem.PointToScreen(e.Location);
        var limite = SystemInformation.DragSize;
        if (Math.Abs(agora.X - inicio.X) < limite.Width && Math.Abs(agora.Y - inicio.Y) < limite.Height) return;
        _inicioArraste = null;
        _arrastando = true;
        ArrasteComecou?.Invoke(this, inicio);
        ArrasteMoveu?.Invoke(agora);
    }
}

/// <summary>Painel cujos filhos já nascem na escala da tela (não são escalados de novo com a janela).</summary>
sealed class PainelDeCards : FlowLayoutPanel
{
    protected override bool ScaleChildren => false;
}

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

/// <summary>Amostras de cor clicáveis (linhas de corte). A última abre a escolha de outra cor.</summary>
sealed class EscolhaCor : Control
{
    public static readonly Color[] Cores =
    [
        Color.FromArgb(190, 190, 190), Color.FromArgb(128, 128, 128), Color.Black,
        Color.FromArgb(220, 38, 38), Color.FromArgb(37, 99, 235), Color.FromArgb(0, 168, 120), Color.FromArgb(236, 72, 153),
    ];
    private static readonly string[] Nomes = ["Cinza claro", "Cinza", "Preto", "Vermelho", "Azul", "Verde", "Rosa"];
    private readonly Color[] _cores;
    private readonly string[] _nomes;
    private Color _cor;
    private int _sobre = -1;
    private readonly ToolTip _dica = new();
    public event Action<Color>? Escolheu;
    /// <summary>Antes/depois da janela "Outra cor…" (quem está num menu suspenso não deixa ele fechar).</summary>
    public event Action<bool>? DialogoAberto;
    public Color Cor { get => _cor; set { _cor = value; Invalidate(); } }
    protected override void ScaleControl(SizeF factor, BoundsSpecified specified) { }

    public EscolhaCor() : this(Cores, Nomes) { }

    /// <summary>Com amostras próprias (ex.: as cores de moldura).</summary>
    public EscolhaCor(Color[] cores, string[] nomes)
    {
        _cores = cores;
        _nomes = nomes;
        _cor = cores[0];
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Size = new Size(Tema.E(30) * (_cores.Length + 1), Tema.E(32));
        Cursor = Cursors.Hand;
    }

    private int Indice(Point pt) => pt.X / Tema.E(30) is int i && i <= _cores.Length && pt.Y >= 0 && pt.Y < Height ? i : -1;

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int i = Indice(e.Location);
        if (i != _sobre) { _sobre = i; Invalidate(); _dica.SetToolTip(this, i < 0 ? "" : i < _cores.Length ? _nomes[i] : "Outra cor…"); }
        base.OnMouseMove(e);
    }
    protected override void OnMouseLeave(EventArgs e) { _sobre = -1; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        int i = Indice(e.Location);
        if (i < 0) return;
        if (i < _cores.Length)
        {
            Cor = _cores[i];
            Escolheu?.Invoke(_cor);
            return;
        }
        // "Outra cor…": seletor moderno (quadrado + matiz + hex + conta-gotas), muda ao vivo.
        var seletor = new SeletorCor(_cor);
        seletor.Mudou += c => { if (IsDisposed) return; Cor = c; Escolheu?.Invoke(c); };
        seletor.FormClosed += (_, _) => { DialogoAberto?.Invoke(false); seletor.Dispose(); };
        DialogoAberto?.Invoke(true);
        seletor.Abrir(this);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var p = Tema.Atual;
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? p.Superficie);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        int passo = Tema.E(30), lado = Tema.E(22);
        bool achou = false;
        for (int i = 0; i <= _cores.Length; i++)
        {
            var r = new RectangleF(i * passo + (passo - lado) / 2f, (Height - lado) / 2f, lado, lado);
            bool escolhida = i < _cores.Length ? _cores[i].ToArgb() == _cor.ToArgb() : !achou;
            if (i < _cores.Length && escolhida) achou = true;
            if (i < _cores.Length)
            {
                using var b = new SolidBrush(_cores[i]);
                g.FillEllipse(b, r);
            }
            else
            {
                // "Outra": a cor escolhida fora da lista, ou um "+".
                if (escolhida) { using var b = new SolidBrush(_cor); g.FillEllipse(b, r); }
                else Icones.Desenhar(g, "+", RectangleF.Inflate(r, -3, -3), p.TextoSecundario);
            }
            using (var pen = new Pen(p.Borda)) g.DrawEllipse(pen, r);
            if (escolhida || i == _sobre)
                using (var pen = new Pen(escolhida ? p.Foco : p.ContornoHover, Tema.E(2))) g.DrawEllipse(pen, RectangleF.Inflate(r, Tema.E(3), Tema.E(3)));
        }
    }
}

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
