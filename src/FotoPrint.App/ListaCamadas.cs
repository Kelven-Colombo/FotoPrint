using System.Drawing.Drawing2D;

namespace FotoPrint.App;

/// <summary>
/// Aba "Camadas" do painel Posição, como no Canva: as peças da folha da FRENTE para o FUNDO (a de cima da lista é a
/// que fica por cima na folha). Cada linha tem a alça ⠿, a miniatura, o nome e a medida. Clicar seleciona a peça
/// (Ctrl/Shift soma), botão direito abre o menu da peça e arrastar a linha muda a ordem (uma barra mostra onde entra).
/// </summary>
sealed class ListaCamadas : Control
{
    public sealed record Linha(int Indice, ItemImagem Item, string Medida, bool Agrupada);

    private IReadOnlyList<Linha> _linhas = [];
    private HashSet<int> _selecionadas = [];
    private int _sob = -1, _apertada = -1, _insercao = -1;
    private Point _inicio;
    private bool _arrastando;

    /// <summary>Peça clicada (índice na folha) e se é para somar à seleção.</summary>
    public event Action<int, bool>? Clicou;
    /// <summary>Botão direito numa linha: índice na folha e ponto (neste controle).</summary>
    public event Action<int, Point>? MenuPedido;
    /// <summary>Linha arrastada: índice na folha e a nova posição na ordem de DESENHO (0 = fundo).</summary>
    public event Action<int, int>? Reordenou;

    public ListaCamadas()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
               | ControlStyles.ResizeRedraw, true);
        SetStyle(ControlStyles.StandardDoubleClick, false);
    }

    private int AlturaLinha => Tema.E(60);
    private int Passo => AlturaLinha + Tema.E(6);

    /// <summary>Linhas na ordem da tela (frente primeiro) e as peças selecionadas.</summary>
    public void Definir(IReadOnlyList<Linha> linhas, IEnumerable<int> selecionadas)
    {
        _linhas = linhas;
        _selecionadas = [.. selecionadas];
        Height = Math.Max(Tema.E(10), _linhas.Count * Passo);
        Invalidate();
    }

    public int Quantidade => _linhas.Count;

    /// <summary>Retângulo da linha k da tela (para rolar até ela).</summary>
    public Rectangle RetanguloDa(int k) => new(0, k * Passo, Width, AlturaLinha);

    private int LinhaEm(Point p) => p.Y >= 0 && p.Y / Passo < _linhas.Count && p.Y % Passo < AlturaLinha ? p.Y / Passo : -1;

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        int k = LinhaEm(e.Location);
        if (k < 0) return;
        if (e.Button == MouseButtons.Left) { _apertada = k; _inicio = e.Location; _arrastando = false; Capture = true; }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_apertada >= 0 && e.Button == MouseButtons.Left)
        {
            if (!_arrastando && Math.Abs(e.Y - _inicio.Y) > SystemInformation.DragSize.Height) _arrastando = true;
            if (_arrastando)
            {
                // Onde entra: entre as linhas, na metade mais perto.
                int ins = Math.Clamp((e.Y + Passo / 2) / Passo, 0, _linhas.Count);
                if (ins != _insercao) { _insercao = ins; Invalidate(); }
                Cursor = Cursors.SizeNS;
                RolarSePerto(e.Location);
                return;
            }
        }
        int sob = LinhaEm(e.Location);
        if (sob != _sob) { _sob = sob; Invalidate(); }
        Cursor = sob >= 0 ? Cursors.Hand : Cursors.Default;
    }

    /// <summary>Arrastando perto da borda de cima/baixo do painel: rola a lista.</summary>
    private void RolarSePerto(Point p)
    {
        if (Parent is not ScrollableControl rolavel) return;
        var naTela = rolavel.PointToClient(PointToScreen(p));
        int margem = Tema.E(24), passo = Tema.E(16);
        int y = -rolavel.AutoScrollPosition.Y;
        if (naTela.Y < margem) rolavel.AutoScrollPosition = new Point(0, Math.Max(0, y - passo));
        else if (naTela.Y > rolavel.ClientSize.Height - margem) rolavel.AutoScrollPosition = new Point(0, y + passo);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        Capture = false;
        int k = LinhaEm(e.Location);
        if (e.Button == MouseButtons.Right)
        {
            if (k >= 0) MenuPedido?.Invoke(_linhas[k].Indice, e.Location);
            return;
        }
        int apertada = _apertada, ins = _insercao;
        bool arrastou = _arrastando;
        _apertada = -1; _insercao = -1; _arrastando = false;
        Cursor = Cursors.Default;
        Invalidate();
        if (apertada < 0 || apertada >= _linhas.Count) return;
        if (arrastou)
        {
            if (ins < 0 || ins == apertada || ins == apertada + 1) return; // soltou no mesmo lugar
            // Posição na tela (frente primeiro) → posição na ordem de desenho (fundo primeiro).
            int n = _linhas.Count;
            int naTela = ins > apertada ? ins - 1 : ins; // lugar final da linha na tela
            Reordenou?.Invoke(_linhas[apertada].Indice, n - 1 - naTela);
            return;
        }
        if (k == apertada) Clicou?.Invoke(_linhas[k].Indice, (ModifierKeys & (Keys.Control | Keys.Shift)) != 0);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_sob != -1) { _sob = -1; Invalidate(); }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var t = Tema.Atual;
        g.Clear(Parent?.BackColor ?? t.Fundo);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        var fNome = Tema.Fonte(9.5f, FontStyle.Bold);
        var fMedida = Tema.Fonte(8.5f);
        for (int k = 0; k < _linhas.Count; k++)
        {
            var l = _linhas[k];
            var r = new RectangleF(0.5f, k * Passo + 0.5f, Width - 1.5f, AlturaLinha - 1);
            if (r.Bottom < e.ClipRectangle.Top || r.Top > e.ClipRectangle.Bottom) continue;
            bool sel = _selecionadas.Contains(l.Indice);
            bool levando = _arrastando && k == _apertada;
            var face = sel ? t.LigadoFundo : k == _sob ? t.SuperficieHover : t.Superficie;
            var borda = sel ? t.LigadoBorda : t.BordaCartao;
            Tema.DesenharBloco(g, r, Tema.E(10f), levando ? Tema.Misturar(face, t.Fundo, 0.5f) : face, borda, sel ? 1.5f : 1);

            // Alça ⠿ (2 colunas de 3 pontos): é por ela que se vê que dá para arrastar.
            float cx = r.X + Tema.E(14f), cy = r.Y + r.Height / 2, d = Tema.E(2.2f), esp = Tema.E(5f);
            using (var ponto = new SolidBrush(t.Desligado))
                for (int c = 0; c < 2; c++)
                    for (int li = -1; li <= 1; li++)
                        g.FillEllipse(ponto, cx + (c - 0.5f) * esp - d / 2, cy + li * esp - d / 2, d, d);

            // Miniatura (como a foto fica: recorte, giro e espelho).
            int lado = Tema.E(44);
            var caixa = new RectangleF(r.X + Tema.E(28f), r.Y + (r.Height - lado) / 2, lado, lado);
            try
            {
                var mini = l.Item.ObterMiniatura();
                float esc = Math.Min(caixa.Width / mini.Width, caixa.Height / mini.Height);
                float lm = mini.Width * esc, am = mini.Height * esc;
                var destino = new RectangleF(caixa.X + (caixa.Width - lm) / 2, caixa.Y + (caixa.Height - am) / 2, lm, am);
                using (var fundo = new SolidBrush(Color.White)) g.FillRectangle(fundo, destino);
                g.DrawImage(mini, destino);
                using var contorno = new Pen(t.BordaCartao);
                g.DrawRectangle(contorno, destino.X, destino.Y, destino.Width, destino.Height);
            }
            catch (Exception) { /* miniatura liberada: a linha fica sem a foto */ }

            float xt = caixa.Right + Tema.E(10f), lt = r.Right - xt - Tema.E(10f);
            var cor = sel ? t.LigadoTexto : t.Texto;
            var fmt = TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.Left | TextFormatFlags.VerticalCenter;
            TextRenderer.DrawText(g, l.Item.Nome, fNome, Rectangle.Round(new RectangleF(xt, r.Y + Tema.E(9f), lt, Tema.E(20f))), cor, fmt);
            string medida = l.Agrupada ? l.Medida + "  ·  em grupo" : l.Medida;
            TextRenderer.DrawText(g, medida, fMedida, Rectangle.Round(new RectangleF(xt, r.Y + Tema.E(30f), lt, Tema.E(18f))),
                sel ? t.LigadoTexto : t.TextoSecundario, fmt);
        }
        if (_arrastando && _insercao >= 0)
        {
            // Barra azul onde a linha vai entrar (igual à dos cards dos presets).
            float y = Math.Clamp(_insercao * Passo - Tema.E(3f), 1, Height - 2);
            using var pen = new Pen(t.Foco, Tema.E(3f)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawLine(pen, Tema.E(4f), y, Width - Tema.E(4f), y);
        }
    }
}
