using System.Drawing.Drawing2D;

namespace FotoPrint.App;

/// <summary>
/// Faixa com as miniaturas das folhas embaixo da prévia (como a "visão das páginas" do Canva): clicar vai para a
/// folha; arrastar uma miniatura para outro lugar muda a ordem das folhas. As miniaturas ficam guardadas e só são
/// desenhadas de novo depois de <see cref="Atualizar"/>.
/// </summary>
sealed class MiniaturasFolhas : Control
{
    /// <summary>Quantas folhas há.</summary>
    public Func<int> Quantidade { get; set; } = () => 0;
    /// <summary>Tamanho do papel (mm) da folha.</summary>
    public Func<int, (double L, double A)> Tamanho { get; set; } = _ => (210, 297);
    /// <summary>Desenha a folha (Graphics já em mm, com a escala em px por mm).</summary>
    public Action<Graphics, int, float>? Desenhar { get; set; }
    /// <summary>Dá para mudar a ordem (folhas manuais possíveis).</summary>
    public Func<bool> PodeReordenar { get; set; } = () => true;
    /// <summary>Folha ativa (contorno em destaque).</summary>
    public int Ativa { get => _ativa; set { if (_ativa != value) { _ativa = value; MostrarAtiva(); Invalidate(); } } }

    public event Action<int>? Escolheu;
    /// <summary>Folha <c>de</c> passa a ser a <c>para</c> (posição final).</summary>
    public event Action<int, int>? Reordenou;

    private int _ativa;
    private readonly List<Bitmap?> _cache = [];
    private float _rolagem;
    private int _sobre = -1;
    // Arraste
    private int _pegou = -1;
    private Point _inicio;
    private bool _arrastando;
    private int _mouseX;

    public MiniaturasFolhas()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                 | ControlStyles.ResizeRedraw, true);
        Cursor = Cursors.Hand;
    }

    /// <summary>As folhas mudaram: refaz as miniaturas (só as que aparecem, na hora de pintar).</summary>
    public void Atualizar()
    {
        foreach (var b in _cache) b?.Dispose();
        _cache.Clear();
        Rolar(0);
        Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) foreach (var b in _cache) b?.Dispose();
        base.Dispose(disposing);
    }

    private int Folga => Tema.E(10);
    private int AlturaMini => Math.Max(20, Height - Tema.E(34));

    private int LarguraMini(int p)
    {
        var (l, a) = Tamanho(p);
        return Math.Max(10, (int)Math.Round(AlturaMini * l / Math.Max(1, a)));
    }

    /// <summary>Retângulo da miniatura <paramref name="p"/> na tela (com a rolagem).</summary>
    private Rectangle Caixa(int p)
    {
        int x = Folga;
        for (int k = 0; k < p; k++) x += LarguraMini(k) + Folga;
        return new Rectangle(x - (int)_rolagem, Tema.E(8), LarguraMini(p), AlturaMini);
    }

    private int Total()
    {
        int n = Quantidade(), x = Folga;
        for (int k = 0; k < n; k++) x += LarguraMini(k) + Folga;
        return x;
    }

    private void Rolar(float delta)
    {
        _rolagem = Math.Clamp(_rolagem + delta, 0, Math.Max(0, Total() - Width));
        Invalidate();
    }

    private void MostrarAtiva()
    {
        if (_ativa < 0 || _ativa >= Quantidade() || Width <= 0) return;
        var r = Caixa(_ativa);
        if (r.Left < 0) Rolar(r.Left - Folga);
        else if (r.Right > Width) Rolar(r.Right - Width + Folga);
    }

    private int MiniEm(Point p)
    {
        int n = Quantidade();
        for (int k = 0; k < n; k++) if (Rectangle.Inflate(Caixa(k), 4, 4).Contains(p)) return k;
        return -1;
    }

    /// <summary>Onde a miniatura levada cairia (posição final), pelo meio dela em relação ao meio das outras.</summary>
    private int Destino()
    {
        int n = Quantidade(), lugar = 0;
        for (int k = 0; k < n; k++)
        {
            if (k == _pegou) continue;
            var r = Caixa(k);
            if (_mouseX > r.Left + r.Width / 2) lugar++;
        }
        return lugar;
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        Rolar(-e.Delta / 120f * Tema.E(60));
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        _pegou = MiniEm(e.Location);
        _inicio = e.Location;
        _arrastando = false;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        _mouseX = e.X;
        if (_pegou >= 0 && e.Button == MouseButtons.Left)
        {
            if (!_arrastando && Math.Abs(e.X - _inicio.X) > SystemInformation.DragSize.Width && Quantidade() > 1 && PodeReordenar())
                _arrastando = true;
            if (_arrastando)
            {
                // Perto das pontas, a faixa rola sozinha.
                int borda = Tema.E(40);
                if (e.X < borda) Rolar(-Tema.E(12));
                else if (e.X > Width - borda) Rolar(Tema.E(12));
                Invalidate();
            }
            return;
        }
        int sobre = MiniEm(e.Location);
        if (sobre != _sobre) { _sobre = sobre; Invalidate(); }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        int pegou = _pegou;
        bool arrastou = _arrastando;
        _pegou = -1;
        _arrastando = false;
        Invalidate();
        if (pegou < 0 || e.Button != MouseButtons.Left) return;
        if (!arrastou) { Escolheu?.Invoke(pegou); return; }
        int para = Destino();
        if (para != pegou) Reordenou?.Invoke(pegou, para);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_sobre != -1) { _sobre = -1; Invalidate(); }
    }

    private Bitmap? Miniatura(int p)
    {
        while (_cache.Count <= p) _cache.Add(null);
        if (_cache[p] != null || Desenhar == null) return _cache[p];
        var (l, a) = Tamanho(p);
        int w = LarguraMini(p), h = AlturaMini;
        var bmp = new Bitmap(w, h);
        using (var g = Graphics.FromImage(bmp))
        {
            g.Clear(Color.White); // o papel é branco nos dois temas
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBilinear;
            float escala = (float)(w / Math.Max(1, l));
            g.ScaleTransform(escala, escala);
            try { Desenhar(g, p, escala); }
            catch (Exception ex) { Registro.Erro("Miniatura da folha", ex); }
        }
        _cache[p] = bmp;
        return bmp;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var tema = Tema.Atual;
        g.Clear(tema.FundoPreview);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int n = Quantidade();
        using var fonte = new Font(Font.FontFamily, 8.5f);
        int destino = _arrastando ? Destino() : -1;
        // Com uma miniatura levada, as outras abrem espaço para ela (a de cada lado do lugar onde vai cair).
        int larguraPegou = _arrastando ? LarguraMini(_pegou) + Folga : 0;
        int lugar = 0;
        for (int k = 0; k < n; k++)
        {
            if (k == _pegou && _arrastando) continue;
            var r = Caixa(k);
            if (_arrastando)
            {
                // Posição sem a levada + espaço aberto antes do destino.
                if (k > _pegou) r.X -= larguraPegou;
                if (lugar >= destino) r.X += larguraPegou;
                lugar++;
            }
            if (r.Right < 0 || r.Left > Width) continue;
            DesenharMini(g, tema, fonte, k, r, k == _ativa, k == _sobre && !_arrastando);
        }
        if (_arrastando)
        {
            // Lugar onde vai cair (tracejado) e a miniatura levada seguindo o mouse.
            int x = Folga - (int)_rolagem;
            for (int k = 0, pos = 0; k < n && pos < destino; k++)
            {
                if (k == _pegou) continue;
                x += LarguraMini(k) + Folga;
                pos++;
            }
            var vaga = new Rectangle(x, Tema.E(8), LarguraMini(_pegou), AlturaMini);
            using (var tracejado = new Pen(tema.Destaque, 2) { DashStyle = DashStyle.Dash })
            using (var caminho = Tema.Arredondado(vaga, 4))
                g.DrawPath(tracejado, caminho);
            var levada = new Rectangle(_mouseX - vaga.Width / 2, vaga.Y - Tema.E(4), vaga.Width, vaga.Height);
            using (var sombra = new SolidBrush(Color.FromArgb(70, 0, 0, 0)))
                g.FillRectangle(sombra, levada.X + 3, levada.Y + 4, levada.Width, levada.Height);
            DesenharMini(g, tema, fonte, _pegou, levada, true, false);
        }
    }

    private void DesenharMini(Graphics g, Paleta tema, Font fonte, int p, Rectangle r, bool ativa, bool sobre)
    {
        if (Miniatura(p) is { } bmp) g.DrawImage(bmp, r);
        else g.FillRectangle(Brushes.White, r);
        if (ativa || sobre)
        {
            using var contorno = new Pen(ativa ? tema.Destaque : tema.ContornoHover, ativa ? 3 : 2);
            g.DrawRectangle(contorno, r.X - 2, r.Y - 2, r.Width + 3, r.Height + 3);
        }
        else
        {
            using var borda = new Pen(tema.Borda);
            g.DrawRectangle(borda, r.X, r.Y, r.Width - 1, r.Height - 1);
        }
        var rotulo = new Rectangle(r.X - 10, r.Bottom + 2, r.Width + 20, Tema.E(22));
        TextRenderer.DrawText(g, (p + 1).ToString(), fonte, rotulo, ativa ? tema.TextoDestaque : tema.TextoSecundario,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }
}
