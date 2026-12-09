using System.Drawing.Drawing2D;

namespace FotoPrint.App;

/// <summary>
/// Aba "Camadas" do painel Posição, como no Canva, com TODAS as folhas (um título por folha). Em cada folha as peças
/// vão da FRENTE para o FUNDO (a de cima da lista é a que fica por cima na folha). Cada linha tem a alça ⠿, a
/// miniatura, o nome e a medida. Clicar seleciona a peça (Ctrl/Shift soma), botão direito abre o menu da peça e
/// arrastar muda a ordem: a linha segue o mouse e as outras deslizam para abrir espaço assim que o meio dela passa
/// do meio da vizinha. Embaixo, apagadas, as fotos que foram arrastadas para fora da folha (clique para repor).
/// </summary>
sealed class ListaCamadas : Control
{
    public sealed record Linha(int Indice, ItemImagem Item, string Medida, bool Agrupada);
    /// <summary>Uma folha e as peças dela, na ordem da tela (frente primeiro).</summary>
    public sealed record Folha(int Numero, IReadOnlyList<Linha> Linhas);
    /// <summary>Foto tirada da folha (arrastada para fora): fica aqui, apagada, para poder voltar.</summary>
    public sealed record Fora(ItemImagem Item, string Medida);

    private enum Tipo { Cabecalho, Linha, Vazia, CabecalhoFora, Fora }
    private readonly record struct Elem(Tipo Tipo, int Folha, int K, float Y, float H);

    private IReadOnlyList<Folha> _folhas = [];
    private IReadOnlyList<Fora> _fora = [];
    private List<Elem> _elems = [];
    private int _ativa;
    private HashSet<int> _selecionadas = [];
    private int _sob = -1;             // elemento sob o mouse
    private int _apertado = -1;        // elemento onde o botão desceu
    private Point _inicio;
    private ReordenarAnimado? _anim;   // arrastando (só dentro da mesma folha)
    private int _animFolha = -1;       // posição da folha em _folhas
    private bool _soltando;            // soltou: a animação termina antes de avisar
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 15 };
    private Point _mouse;

    /// <summary>Peça clicada (folha, índice na folha) e se é para somar à seleção.</summary>
    public event Action<int, int, bool>? Clicou;
    /// <summary>Botão direito numa linha: folha, índice na folha e ponto (neste controle).</summary>
    public event Action<int, int, Point>? MenuPedido;
    /// <summary>Linha arrastada: folha, índice na folha e a nova posição na ordem de DESENHO (0 = fundo).</summary>
    public event Action<int, int, int>? Reordenou;
    /// <summary>Clicou no título de uma folha.</summary>
    public event Action<int>? ClicouFolha;
    /// <summary>Clicou numa foto que está fora da folha: repor.</summary>
    public event Action<ItemImagem>? Repor;
    /// <summary>Botão direito numa foto fora da folha.</summary>
    public event Action<ItemImagem, Point>? MenuFora;

    public ListaCamadas()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
               | ControlStyles.ResizeRedraw, true);
        SetStyle(ControlStyles.StandardDoubleClick, false);
        _timer.Tick += (_, _) => Animar();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _timer.Dispose(); _rodinha?.Dispose(); }
        base.Dispose(disposing);
    }

    private static int AlturaLinha => Tema.E(60);
    private static int Vao => Tema.E(6);
    private static int AlturaCabecalho => Tema.E(34);

    /// <summary>Está arrastando uma linha (a janela não deve refazer a lista agora).</summary>
    public bool Arrastando => _anim != null;

    /// <summary>Folhas (com as peças, frente primeiro), a folha ativa, as peças selecionadas nela e as fotos fora.</summary>
    public void Definir(IReadOnlyList<Folha> folhas, int ativa, IEnumerable<int> selecionadas, IReadOnlyList<Fora> fora)
    {
        if (_anim != null) return; // não muda a lista no meio de um arraste
        _folhas = folhas;
        _ativa = ativa;
        _selecionadas = [.. selecionadas];
        _fora = fora;
        Montar();
        Invalidate();
    }

    private void Montar()
    {
        var elems = new List<Elem>();
        float y = 0;
        for (int f = 0; f < _folhas.Count; f++)
        {
            if (f > 0) y += Tema.E(8);
            elems.Add(new(Tipo.Cabecalho, f, -1, y, AlturaCabecalho));
            y += AlturaCabecalho;
            if (_folhas[f].Linhas.Count == 0)
            {
                elems.Add(new(Tipo.Vazia, f, -1, y, Tema.E(30)));
                y += Tema.E(30);
            }
            for (int k = 0; k < _folhas[f].Linhas.Count; k++)
            {
                elems.Add(new(Tipo.Linha, f, k, y, AlturaLinha));
                y += AlturaLinha + Vao;
            }
        }
        if (_fora.Count > 0)
        {
            y += Tema.E(10);
            elems.Add(new(Tipo.CabecalhoFora, -1, -1, y, Tema.E(52)));
            y += Tema.E(52);
            for (int k = 0; k < _fora.Count; k++)
            {
                elems.Add(new(Tipo.Fora, -1, k, y, AlturaLinha));
                y += AlturaLinha + Vao;
            }
        }
        _elems = elems;
        Height = Math.Max(Tema.E(10), (int)Math.Ceiling(y));
    }

    /// <summary>Retângulo da peça (folha, índice na folha), para rolar até ela; null se não está na lista.</summary>
    public Rectangle? RetanguloDa(int folha, int indice)
    {
        foreach (var e in _elems)
            if (e.Tipo == Tipo.Linha && _folhas[e.Folha].Numero == folha && _folhas[e.Folha].Linhas[e.K].Indice == indice)
                return new Rectangle(0, (int)e.Y, Width, (int)e.H);
        return null;
    }

    /// <summary>Retângulo do título da folha, para rolar até ela.</summary>
    public Rectangle? RetanguloDaFolha(int folha)
    {
        foreach (var e in _elems)
            if (e.Tipo == Tipo.Cabecalho && _folhas[e.Folha].Numero == folha) return new Rectangle(0, (int)e.Y, Width, (int)e.H);
        return null;
    }

    private int ElemEm(Point p)
    {
        for (int i = 0; i < _elems.Count; i++)
            if (p.Y >= _elems[i].Y && p.Y < _elems[i].Y + _elems[i].H) return i;
        return -1;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (_anim != null) return;
        int k = ElemEm(e.Location);
        if (k < 0) return;
        if (e.Button == MouseButtons.Left) { _apertado = k; _inicio = e.Location; Capture = true; }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        _mouse = e.Location;
        if (_anim != null)
        {
            _anim.Mover(e.Y);
            if (!_timer.Enabled) _timer.Start();
            Invalidate();
            return;
        }
        if (_apertado >= 0 && e.Button == MouseButtons.Left && _elems[_apertado] is { Tipo: Tipo.Linha } el
            && Math.Abs(e.Y - _inicio.Y) > SystemInformation.DragSize.Height
            && _folhas[el.Folha].Linhas.Count > 1)
        {
            // Começa a levar: as linhas desta folha entram na animação.
            var linhas = _elems.Where(x => x.Tipo == Tipo.Linha && x.Folha == el.Folha).ToList();
            _anim = new ReordenarAnimado([.. linhas.Select(x => x.H)], Vao, linhas[0].Y, el.K, _inicio.Y);
            _anim.Mover(e.Y);
            _animFolha = el.Folha;
            _rodinha?.Dispose();
            _rodinha = FiltroRodinha.Ligar(Rodinha);
            Cursor = Cursors.SizeAll;
            _timer.Start();
            Invalidate();
            return;
        }
        int sob = ElemEm(e.Location);
        if (sob >= 0 && _elems[sob].Tipo is Tipo.Vazia) sob = -1;
        if (sob != _sob) { _sob = sob; Invalidate(); }
        Cursor = sob < 0 ? Cursors.Default : _elems[sob].Tipo == Tipo.Linha && e.X < Tema.E(26) ? Cursors.SizeAll : Cursors.Hand;
    }

    /// <summary>Um passo da animação; arrastando perto da borda de cima/baixo do painel, rola a lista.</summary>
    private void Animar()
    {
        if (_anim == null) { _timer.Stop(); return; }
        bool andando = _anim.Passo();
        if (_soltando)
        {
            // Depois de soltar, a linha desliza até o lugar e só então a ordem muda de verdade.
            if (!andando) { Terminar(); return; }
        }
        else if (RolarSePerto()) _anim.Mover(_mouse.Y);
        Invalidate();
    }

    private IDisposable? _rodinha;

    /// <summary>Rodinha do mouse com a linha na mão: rola o painel e a linha continua sob o mouse.</summary>
    private void Rodinha(int delta)
    {
        if (_anim == null || _soltando || Parent is not ScrollableControl rolavel) return;
        int y = -rolavel.AutoScrollPosition.Y;
        rolavel.AutoScrollPosition = new Point(0, Math.Max(0, y - (int)(delta / 120f * Tema.E(72))));
        int depois = -rolavel.AutoScrollPosition.Y;
        if (depois == y) return;
        _mouse.Y += depois - y; // o conteúdo andou por baixo do mouse
        _anim.Mover(_mouse.Y);
        Invalidate();
    }

    private bool RolarSePerto()
    {
        if (Parent is not ScrollableControl rolavel) return false;
        var naTela = rolavel.PointToClient(PointToScreen(_mouse));
        int margem = Tema.E(28);
        int y = -rolavel.AutoScrollPosition.Y;
        int passo = 0;
        if (naTela.Y < margem) passo = -Math.Max(2, (margem - naTela.Y) / 2);
        else if (naTela.Y > rolavel.ClientSize.Height - margem) passo = Math.Max(2, (naTela.Y - rolavel.ClientSize.Height + margem) / 2);
        if (passo == 0) return false;
        int novo = Math.Max(0, y + passo);
        if (novo == y) return false;
        rolavel.AutoScrollPosition = new Point(0, novo);
        int depois = -rolavel.AutoScrollPosition.Y;
        if (depois == y) return false;
        _mouse.Y += depois - y; // o conteúdo andou por baixo do mouse
        return true;
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        Capture = false;
        int k = ElemEm(e.Location);
        if (_anim != null)
        {
            if (e.Button == MouseButtons.Left) { _soltando = _anim.Soltando = true; _timer.Start(); }
            return;
        }
        int apertado = _apertado;
        _apertado = -1;
        if (k < 0) return;
        var el = _elems[k];
        if (e.Button == MouseButtons.Right)
        {
            if (el.Tipo == Tipo.Linha) MenuPedido?.Invoke(_folhas[el.Folha].Numero, _folhas[el.Folha].Linhas[el.K].Indice, e.Location);
            else if (el.Tipo == Tipo.Fora) MenuFora?.Invoke(_fora[el.K].Item, e.Location);
            return;
        }
        if (k != apertado || e.Button != MouseButtons.Left) return;
        switch (el.Tipo)
        {
            case Tipo.Linha:
                Clicou?.Invoke(_folhas[el.Folha].Numero, _folhas[el.Folha].Linhas[el.K].Indice, (ModifierKeys & (Keys.Control | Keys.Shift)) != 0);
                break;
            case Tipo.Cabecalho:
            case Tipo.Vazia:
                ClicouFolha?.Invoke(_folhas[el.Folha].Numero);
                break;
            case Tipo.Fora:
                Repor?.Invoke(_fora[el.K].Item);
                break;
        }
    }

    /// <summary>Soltou e a animação acabou: avisa a nova ordem.</summary>
    private void Terminar()
    {
        _timer.Stop();
        _rodinha?.Dispose();
        _rodinha = null;
        var anim = _anim!;
        int f = _animFolha;
        _anim = null;
        _soltando = false;
        _animFolha = -1;
        _apertado = -1;
        Cursor = Cursors.Default;
        Invalidate();
        if (anim.Destino == anim.Levada || f < 0 || f >= _folhas.Count) return;
        var folha = _folhas[f];
        int n = folha.Linhas.Count;
        // Posição na tela (frente primeiro) → posição na ordem de desenho (fundo primeiro).
        Reordenou?.Invoke(folha.Numero, folha.Linhas[anim.Levada].Indice, n - 1 - anim.Destino);
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        // Perdeu o mouse no meio (outra janela, Esc...): volta tudo ao lugar.
        if (_anim != null && !_soltando && !Capture && MouseButtons == MouseButtons.None) { _soltando = _anim.Soltando = true; _timer.Start(); }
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
        int levadaElem = -1;
        for (int i = 0; i < _elems.Count; i++)
        {
            var el = _elems[i];
            float y = el.Y;
            bool naAnim = _anim != null && el.Tipo == Tipo.Linha && el.Folha == _animFolha;
            if (naAnim)
            {
                if (el.K == _anim!.Levada) { levadaElem = i; continue; } // desenhada por último, por cima
                y = _anim.Y(el.K);
            }
            if (y + el.H < e.ClipRectangle.Top || y > e.ClipRectangle.Bottom) continue;
            switch (el.Tipo)
            {
                case Tipo.Cabecalho: DesenharCabecalho(g, t, el, y, i == _sob); break;
                case Tipo.Vazia:
                    TextRenderer.DrawText(g, "Folha em branco", Tema.Fonte(8.5f), new Rectangle(Tema.E(10), (int)y, Width - Tema.E(20), (int)el.H),
                        t.Desligado, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
                    break;
                case Tipo.CabecalhoFora: DesenharCabecalhoFora(g, t, el); break;
                case Tipo.Linha:
                {
                    var linha = _folhas[el.Folha].Linhas[el.K];
                    bool ativa = _folhas[el.Folha].Numero == _ativa;
                    bool sel = ativa && _selecionadas.Contains(linha.Indice);
                    bool afetada = naAnim && _anim!.Afetada(el.K);
                    DesenharLinha(g, t, new RectangleF(0.5f, y + 0.5f, Width - 1.5f, el.H - 1), linha.Item,
                        linha.Agrupada ? linha.Medida + "  ·  em grupo" : linha.Medida, sel, i == _sob && _anim == null, afetada, 1f);
                    break;
                }
                case Tipo.Fora:
                {
                    var fora = _fora[el.K];
                    DesenharLinha(g, t, new RectangleF(0.5f, y + 0.5f, Width - 1.5f, el.H - 1), fora.Item, fora.Medida,
                        false, i == _sob, false, 0.45f, i == _sob ? "↩ Repor" : null);
                    break;
                }
            }
        }
        if (_anim != null && levadaElem >= 0)
        {
            // Espaço onde a linha vai cair: contorno tracejado.
            var lugar = new RectangleF(Tema.E(2f), _anim.TopoDoDestino + Tema.E(2f), Width - Tema.E(5f), AlturaLinha - Tema.E(4f));
            using (var path = Tema.Arredondado(lugar, Tema.E(10f)))
            using (var pen = new Pen(Color.FromArgb(200, t.Foco), Tema.E(1.6f)) { DashStyle = DashStyle.Dash })
            using (var fundo = new SolidBrush(Color.FromArgb(28, t.Foco)))
            {
                g.FillPath(fundo, path);
                g.DrawPath(pen, path);
            }
            // A linha levada: "levantada" (sombra, um pouco maior, contorno forte), seguindo o mouse.
            var el = _elems[levadaElem];
            var linha = _folhas[el.Folha].Linhas[el.K];
            float yl = _anim.YLevada;
            var r = new RectangleF(-Tema.E(2f) + 0.5f, yl - Tema.E(2f), Width + Tema.E(4f) - 1.5f, el.H + Tema.E(4f));
            r.Intersect(new RectangleF(0, -10000, Width, 20000));
            for (int s = 3; s >= 1; s--)
                using (var sombra = new SolidBrush(Color.FromArgb(t.Escuro ? 34 : 18, 0, 0, 0)))
                using (var ps = Tema.Arredondado(new RectangleF(r.X + s, r.Y + s * 2, r.Width - s, r.Height), Tema.E(10f)))
                    g.FillPath(sombra, ps);
            DesenharLinha(g, t, r, linha.Item, linha.Medida, true, false, false, 1f, levada: true);
        }
    }

    private void DesenharCabecalho(Graphics g, Paleta t, Elem el, float y, bool sob)
    {
        var folha = _folhas[el.Folha];
        bool ativa = folha.Numero == _ativa;
        int n = folha.Linhas.Count;
        string titulo = $"Folha {folha.Numero + 1}";
        string info = n == 0 ? "" : n == 1 ? "1 foto" : $"{n} fotos";
        var r = new Rectangle(0, (int)y, Width, (int)el.H - Tema.E(6));
        if (ativa)
        {
            // Marca da folha ativa (onde a seleção e o menu valem).
            using var b = new SolidBrush(t.Foco);
            using var p = Tema.Arredondado(new RectangleF(0, y + Tema.E(8f), Tema.E(4f), el.H - Tema.E(20f)), Tema.E(2f));
            g.FillPath(b, p);
        }
        var cor = ativa ? t.TextoDestaque : sob ? t.Texto : t.TextoSecundario;
        TextRenderer.DrawText(g, titulo, Tema.Fonte(9.5f, FontStyle.Bold), new Rectangle(r.X + Tema.E(10), r.Y, r.Width, r.Height), cor,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        TextRenderer.DrawText(g, info + (ativa ? "  ·  ativa" : ""), Tema.Fonte(8.5f), new Rectangle(r.X, r.Y, r.Width - Tema.E(6), r.Height),
            t.TextoSecundario, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
    }

    private void DesenharCabecalhoFora(Graphics g, Paleta t, Elem el)
    {
        using (var pen = new Pen(t.BordaCartao))
            g.DrawLine(pen, 0, el.Y + Tema.E(2f), Width, el.Y + Tema.E(2f));
        TextRenderer.DrawText(g, "Fora das folhas", Tema.Fonte(9.5f, FontStyle.Bold),
            new Rectangle(Tema.E(10), (int)el.Y + Tema.E(6), Width, Tema.E(22)), t.TextoSecundario,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        TextRenderer.DrawText(g, "Não saem na impressão. Clique para repor na folha ativa.", Tema.Fonte(8.25f),
            new Rectangle(Tema.E(10), (int)el.Y + Tema.E(26), Width - Tema.E(12), Tema.E(20)), t.Desligado,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }

    private static void DesenharLinha(Graphics g, Paleta t, RectangleF r, ItemImagem item, string medida, bool sel, bool sob,
        bool afetada, float opacidade, string? acao = null, bool levada = false)
    {
        var face = levada ? t.LigadoFundo : sel ? t.LigadoFundo : afetada ? Tema.Misturar(t.Superficie, t.LigadoFundo, 0.55f)
            : sob ? t.SuperficieHover : t.Superficie;
        var borda = levada ? t.Foco : sel ? (sob ? t.Foco : t.LigadoBorda) : afetada ? Tema.Misturar(t.BordaCartao, t.Foco, 0.5f)
            : sob ? t.ContornoHover : t.BordaCartao;
        if (opacidade < 1)
        {
            face = Tema.Misturar(t.Fundo, face, opacidade + 0.2f);
            borda = Tema.Misturar(t.Fundo, borda, opacidade + 0.2f);
        }
        Tema.DesenharBloco(g, r, Tema.E(10f), face, borda, levada ? Tema.E(2f) : sel || sob ? 1.5f : 1);

        // Alça ⠿ (2 colunas de 3 pontos): é por ela que se vê que dá para arrastar.
        if (opacidade >= 1)
        {
            float cx = r.X + Tema.E(14f), cy = r.Y + r.Height / 2, d = Tema.E(2.4f), esp = Tema.E(5f);
            using var ponto = new SolidBrush(levada ? t.Foco : t.Desligado);
            for (int c = 0; c < 2; c++)
                for (int li = -1; li <= 1; li++)
                    g.FillEllipse(ponto, cx + (c - 0.5f) * esp - d / 2, cy + li * esp - d / 2, d, d);
        }

        // Miniatura (como a foto fica: recorte, giro e espelho).
        int lado = Tema.E(44);
        var caixa = new RectangleF(r.X + Tema.E(28f), r.Y + (r.Height - lado) / 2, lado, lado);
        try
        {
            var mini = item.ObterMiniatura();
            float esc = Math.Min(caixa.Width / mini.Width, caixa.Height / mini.Height);
            float lm = mini.Width * esc, am = mini.Height * esc;
            var destino = new RectangleF(caixa.X + (caixa.Width - lm) / 2, caixa.Y + (caixa.Height - am) / 2, lm, am);
            g.FillRectangle(Brushes.White, destino);
            if (opacidade < 1)
            {
                using var atributos = new System.Drawing.Imaging.ImageAttributes();
                atributos.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix { Matrix33 = opacidade });
                g.DrawImage(mini, Rectangle.Round(destino), 0, 0, mini.Width, mini.Height, GraphicsUnit.Pixel, atributos);
            }
            else g.DrawImage(mini, destino);
            using var contorno = new Pen(t.BordaCartao);
            g.DrawRectangle(contorno, destino.X, destino.Y, destino.Width, destino.Height);
        }
        catch (Exception) { /* miniatura liberada: a linha fica sem a foto */ }

        float xt = caixa.Right + Tema.E(10f), lt = r.Right - xt - Tema.E(10f);
        var cor = sel || levada ? t.LigadoTexto : t.Texto;
        var cor2 = sel || levada ? t.LigadoTexto : t.TextoSecundario;
        if (opacidade < 1) { cor = Tema.Misturar(t.Fundo, cor, opacidade + 0.15f); cor2 = Tema.Misturar(t.Fundo, cor2, opacidade + 0.15f); }
        var fmt = TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.Left | TextFormatFlags.VerticalCenter;
        float la = 0;
        if (acao != null)
        {
            var fA = Tema.Fonte(8.5f, FontStyle.Bold);
            la = TextRenderer.MeasureText(acao, fA).Width + Tema.E(8);
            TextRenderer.DrawText(g, acao, fA, Rectangle.Round(new RectangleF(r.Right - la - Tema.E(6f), r.Y, la, r.Height)), t.TextoDestaque,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }
        TextRenderer.DrawText(g, item.Nome, Tema.Fonte(9.5f, FontStyle.Bold), Rectangle.Round(new RectangleF(xt, r.Y + Tema.E(9f), lt - la, Tema.E(20f))), cor, fmt);
        TextRenderer.DrawText(g, medida, Tema.Fonte(8.5f), Rectangle.Round(new RectangleF(xt, r.Y + Tema.E(30f), lt - la, Tema.E(18f))), cor2, fmt);
    }
}
