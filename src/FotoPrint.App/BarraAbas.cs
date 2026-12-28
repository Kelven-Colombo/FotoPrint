using System.Drawing.Drawing2D;

namespace FotoPrint.App;

/// <summary>
/// Faixa de abas no alto da janela, como no navegador: cada trabalho (projeto, modelo, fotos soltas) é uma aba.
/// Cada aba é uma MainForm; só a ativa fica visível e as outras ficam escondidas no mesmo lugar (Janelas.MostrarAba).
/// Clique = vai para a aba; ✕ ou botão do meio = fecha; ＋ ou duplo clique no vazio = aba nova (página inicial);
/// arrastar = muda a ordem. Fotos arrastadas até uma aba vão para aquele projeto (MainForm.EntreProjetos).
/// </summary>
sealed class BarraAbas : Control
{
    private readonly MainForm _dono;
    private readonly ToolTip _dica = new() { ShowAlways = true };
    private string _dicaAtual = "";
    private int _sob = -1;          // aba sob o mouse
    private bool _sobFechar, _sobMais;
    private int _arrastando = -1, _xInicio;
    private bool _moveu, _apertou;

    public BarraAbas(MainForm dono)
    {
        _dono = dono;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
               | ControlStyles.ResizeRedraw, true);
        SetStyle(ControlStyles.Selectable, false);
        Height = 38;
    }

    private static IReadOnlyList<MainForm> Abas => Janelas.Atual?.Todas ?? [];

    private int LarguraAba
    {
        get
        {
            int n = Math.Max(1, Abas.Count);
            int disponivel = Width - Tema.E(12) - Tema.E(44);
            return Math.Clamp(disponivel / n, Tema.E(96), Tema.E(230));
        }
    }

    private Rectangle RetAba(int i) => new(Tema.E(10) + i * LarguraAba, Tema.E(6), LarguraAba - Tema.E(2), Height - Tema.E(6));

    private Rectangle RetFechar(Rectangle aba)
    {
        int t = Tema.E(20);
        return new Rectangle(aba.Right - t - Tema.E(8), aba.Y + (aba.Height - t) / 2, t, t);
    }

    private Rectangle RetMais()
    {
        int t = Tema.E(28);
        int x = Abas.Count == 0 ? Tema.E(10) : RetAba(Abas.Count - 1).Right + Tema.E(6);
        return new Rectangle(x, Tema.E(6) + (Height - Tema.E(6) - t) / 2, t, t);
    }

    private int AbaEm(Point p)
    {
        for (int i = 0; i < Abas.Count; i++) if (RetAba(i).Contains(p)) return i;
        return -1;
    }

    // ---- Fotos arrastadas para outro projeto ----

    private int _alvo = -1;
    /// <summary>Aba acesa por ter fotos em cima (o número depois da última = o ＋; -1 = nenhuma).</summary>
    public int Alvo { get => _alvo; set { if (_alvo == value) return; _alvo = value; Invalidate(); } }

    /// <summary>A aba de OUTRO projeto (ou o ＋) neste ponto da tela; -1 = nenhuma.</summary>
    public int AlvoEm(Point tela)
    {
        if (Janelas.Atual == null || !Visible) return -1;
        var p = PointToClient(tela);
        if (RetMais().Contains(p)) return Abas.Count;
        int i = AbaEm(p);
        return i >= 0 && Abas[i] != _dono ? i : -1;
    }

    private bool _levando;
    /// <summary>Fotos na mão vindas de outra aba: a faixa segura o mouse até o botão soltar.</summary>
    public bool Levando { get => _levando; set { _levando = value; Capture = value; } }
    public event Action<Point>? MoveuLevando, SoltouLevando;
    public event Action? PerdeuLevando;

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (_levando && !Capture) PerdeuLevando?.Invoke();
    }

    /// <summary>Fundo da faixa: um tom abaixo do cabeçalho, para a aba ativa "encaixar" nele.</summary>
    public static Color CorFundo
    {
        get
        {
            var p = Tema.Atual;
            return p.Escuro ? Tema.Misturar(p.Barra, Color.Black, 0.5f) : Tema.Misturar(p.Fundo, Color.FromArgb(0xD5, 0xDB, 0xE5), 0.55f);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var p = Tema.Atual;
        g.Clear(CorFundo);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var abas = Abas;
        int ativa = -1;
        for (int i = 0; i < abas.Count; i++) if (abas[i] == _dono) ativa = i;

        for (int i = 0; i < abas.Count; i++)
        {
            var f = abas[i];
            var r = RetAba(i);
            bool eAtiva = i == ativa, sob = i == _sob || i == _alvo;
            // Separador fino entre abas que não estão ativas nem sob o mouse.
            if (!eAtiva && !sob && i + 1 != ativa && i + 1 != _sob && i < abas.Count - 1)
                using (var sep = new Pen(Color.FromArgb(p.Escuro ? 40 : 60, p.TextoSecundario)))
                    g.DrawLine(sep, r.Right + Tema.E(1), r.Y + Tema.E(9), r.Right + Tema.E(1), r.Bottom - Tema.E(9));
            if (eAtiva || sob)
            {
                using var forma = CaminhoAba(r, Tema.E(9));
                using var b = new SolidBrush(eAtiva ? p.Barra : Color.FromArgb(p.Escuro ? 60 : 110, p.Superficie));
                g.FillPath(b, forma);
                if (eAtiva)
                {
                    using var borda = new Pen(p.BordaCartao);
                    g.DrawPath(borda, forma);
                    // Filete da cor de destaque no alto da aba ativa.
                    using var filete = new Pen(p.ChaveLigada, Tema.E(2)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                    g.DrawLine(filete, r.X + Tema.E(10), r.Y + Tema.E(1), r.Right - Tema.E(10), r.Y + Tema.E(1));
                }
            }

            if (i == _alvo)
            {
                using var forma = CaminhoAba(r, Tema.E(9));
                using var fundo = new SolidBrush(Color.FromArgb(70, p.Foco));
                using var borda = new Pen(p.Foco, Tema.E(2));
                g.FillPath(fundo, forma);
                g.DrawPath(borda, forma);
            }

            // Ícone: casinha para a página inicial, folha para os trabalhos.
            bool inicio = f.AbaVazia;
            var icone = new RectangleF(r.X + Tema.E(12), r.Y + (r.Height - Tema.E(16)) / 2f, Tema.E(16), Tema.E(16));
            var corTexto = eAtiva ? p.Texto : p.TextoSecundario;
            Icones.Desenhar(g, inicio ? "🏠" : f.AbaDeModelo ? "✦" : "🖼", icone, eAtiva ? p.ChaveLigada : corTexto, 1.7f);

            bool mostraFechar = eAtiva || sob || abas.Count > 1 && LarguraAba > Tema.E(150);
            var rf = RetFechar(r);
            int fimTexto = (mostraFechar ? rf.X : r.Right - Tema.E(8)) - Tema.E(4);
            string titulo = f.TituloAba;
            bool naoSalva = f.AbaNaoSalva;
            var texto = new Rectangle((int)icone.Right + Tema.E(8), r.Y, Math.Max(0, fimTexto - (int)icone.Right - Tema.E(8) - (naoSalva ? Tema.E(12) : 0)), r.Height);
            TextRenderer.DrawText(g, titulo, Tema.Fonte(9.5f, eAtiva ? FontStyle.Bold : FontStyle.Regular), texto, corTexto,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            if (naoSalva)
            {
                int largura = Math.Min(texto.Width, TextRenderer.MeasureText(titulo, Tema.Fonte(9.5f, eAtiva ? FontStyle.Bold : FontStyle.Regular)).Width);
                float cx = texto.X + largura + Tema.E(6), cy = r.Y + r.Height / 2f;
                using var ponto = new SolidBrush(p.ChaveLigada);
                g.FillEllipse(ponto, cx - Tema.E(3), cy - Tema.E(3), Tema.E(6), Tema.E(6));
            }
            if (mostraFechar)
            {
                if (sob && _sobFechar)
                {
                    using var fundo = new SolidBrush(p.SuperficieHover);
                    g.FillEllipse(fundo, rf);
                }
                Icones.Desenhar(g, "✕", RectangleF.Inflate(rf, -Tema.E(4), -Tema.E(4)), sob && _sobFechar ? p.Texto : corTexto, 1.6f);
            }
        }

        var rm = RetMais();
        bool alvoMais = _alvo == abas.Count;
        if (_sobMais || alvoMais)
        {
            using var fundo = new SolidBrush(alvoMais ? Color.FromArgb(110, p.Foco) : p.SuperficieHover);
            using var forma = Tema.Arredondado(rm, Tema.E(8));
            g.FillPath(fundo, forma);
        }
        Icones.Desenhar(g, "+", RectangleF.Inflate(rm, -Tema.E(6), -Tema.E(6)), _sobMais ? p.Texto : p.TextoSecundario, 1.8f);

        // Linha embaixo, menos onde está a aba ativa (ela "abre" para o cabeçalho).
        using var linha = new Pen(p.BordaCartao);
        if (ativa >= 0)
        {
            var ra = RetAba(ativa);
            g.DrawLine(linha, 0, Height - 1, ra.X, Height - 1);
            g.DrawLine(linha, ra.Right, Height - 1, Width, Height - 1);
            using var tampa = new Pen(p.Barra, 2);
            g.DrawLine(tampa, ra.X + 1, Height - 1, ra.Right - 1, Height - 1);
        }
        else g.DrawLine(linha, 0, Height - 1, Width, Height - 1);
    }

    /// <summary>Aba com cantos de cima arredondados e base reta.</summary>
    private static GraphicsPath CaminhoAba(Rectangle r, float raio)
    {
        var gp = new GraphicsPath();
        float d = raio * 2;
        gp.AddLine(r.X, r.Bottom + 1, r.X, r.Y + raio);
        gp.AddArc(r.X, r.Y, d, d, 180, 90);
        gp.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        gp.AddLine(r.Right, r.Y + raio, r.Right, r.Bottom + 1);
        gp.CloseFigure();
        return gp;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_levando) { MoveuLevando?.Invoke(PointToScreen(e.Location)); return; }
        if (_arrastando >= 0 && e.Button == MouseButtons.Left)
        {
            if (Math.Abs(e.X - _xInicio) > Tema.E(6)) _moveu = true;
            if (_moveu)
            {
                int alvo = Math.Clamp((e.X - Tema.E(10)) / Math.Max(1, LarguraAba), 0, Abas.Count - 1);
                if (alvo != _arrastando && Janelas.Atual != null)
                {
                    Janelas.Atual.MoverAba(Abas[_arrastando], alvo);
                    _arrastando = alvo;
                    _sob = alvo;
                }
                Cursor = Cursors.SizeWE;
            }
            return;
        }
        int sob = AbaEm(e.Location);
        bool fechar = sob >= 0 && RetFechar(RetAba(sob)).Contains(e.Location);
        bool mais = RetMais().Contains(e.Location);
        if (sob != _sob || fechar != _sobFechar || mais != _sobMais)
        {
            _sob = sob; _sobFechar = fechar; _sobMais = mais;
            Invalidate();
        }
        string dica = mais ? "Nova aba (Ctrl+T): página inicial"
            : fechar ? "Fechar a aba (Ctrl+W)"
            : sob >= 0 ? Abas[sob].DicaAba : "";
        if (dica != _dicaAtual)
        {
            _dicaAtual = dica;
            _dica.SetToolTip(this, dica);
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _sob = -1; _sobFechar = _sobMais = false;
        _dicaAtual = "";
        _dica.SetToolTip(this, "");
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        _apertou = true;
        int i = AbaEm(e.Location);
        if (e.Button == MouseButtons.Left && i >= 0 && !RetFechar(RetAba(i)).Contains(e.Location))
        {
            _arrastando = i; _xInicio = e.X; _moveu = false;
            Janelas.Atual?.MostrarAba(Abas[i]);
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (_levando) { SoltouLevando?.Invoke(PointToScreen(e.Location)); return; }
        // O botão desceu em outro lugar (arraste que terminou aqui): não fecha nem abre aba.
        if (!_apertou) return;
        _apertou = false;
        bool arrastou = _moveu;
        _arrastando = -1; _moveu = false;
        Cursor = Cursors.Default;
        if (arrastou || Janelas.Atual == null) return;
        int i = AbaEm(e.Location);
        if (e.Button == MouseButtons.Middle && i >= 0) { Janelas.Atual.FecharAba(Abas[i]); return; }
        if (e.Button != MouseButtons.Left) return;
        if (i >= 0 && RetFechar(RetAba(i)).Contains(e.Location)) Janelas.Atual.FecharAba(Abas[i]);
        else if (RetMais().Contains(e.Location)) Janelas.Atual.NovaAba();
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        if (e.Button == MouseButtons.Left && AbaEm(e.Location) < 0 && !RetMais().Contains(e.Location)) Janelas.Atual?.NovaAba();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _dica.Dispose();
        base.Dispose(disposing);
    }
}
