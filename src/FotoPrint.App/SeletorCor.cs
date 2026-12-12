using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;

namespace FotoPrint.App;

/// <summary>
/// Seletor de cor moderno (no lugar da janela de cores do Windows): quadrado de saturação/brilho, faixa de matiz,
/// código hex, conta-gotas (pega a cor de qualquer lugar da tela), cores prontas e as últimas usadas.
/// Muda ao vivo (<see cref="Mudou"/>); fecha ao clicar fora, Enter ou Esc (Esc volta à cor de antes).
/// </summary>
sealed class SeletorCor : Form
{
    /// <summary>Últimas cores escolhidas (na sessão, as mais novas primeiro).</summary>
    private static readonly List<Color> Recentes = [];
    private static readonly Color[] Prontas =
    [
        Color.Black, Color.FromArgb(64, 64, 64), Color.FromArgb(128, 128, 128), Color.FromArgb(190, 190, 190), Color.White,
        Color.FromArgb(220, 38, 38), Color.FromArgb(249, 115, 22), Color.FromArgb(234, 179, 8), Color.FromArgb(0, 168, 120),
        Color.FromArgb(37, 99, 235), Color.FromArgb(124, 58, 237), Color.FromArgb(236, 72, 153), Color.FromArgb(161, 98, 7),
        Color.FromArgb(212, 175, 55),
    ];

    private readonly Color _inicial;
    private double _h, _s, _v;
    private readonly PainelCor _painel;
    private readonly TextBox _hex;
    private bool _pegando, _escrevendoHex, _fechando;

    public event Action<Color>? Mudou;
    public Color Cor => HsvParaCor(_h, _s, _v);

    public SeletorCor(Color inicial)
    {
        _inicial = inicial;
        (_h, _s, _v) = CorParaHsv(inicial);
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        KeyPreview = true;
        TopMost = true; // fica por cima dos menus suspensos (de onde ele é aberto)
        BackColor = Tema.Atual.Borda; // vira a borda de 1 px
        Padding = new Padding(1);
        _painel = new PainelCor(this) { Dock = DockStyle.Fill };
        Controls.Add(_painel);
        ClientSize = new Size(Tema.E(272), Tema.E(372));

        _hex = new TextBox
        {
            Font = Tema.Fonte(10), Width = Tema.E(104), BorderStyle = BorderStyle.FixedSingle,
            BackColor = Tema.Atual.Superficie, ForeColor = Tema.Atual.Texto, CharacterCasing = CharacterCasing.Upper,
        };
        _hex.Location = new Point(Tema.E(52), Tema.E(214));
        _hex.TextChanged += (_, _) =>
        {
            if (_escrevendoHex) return;
            if (LerHex(_hex.Text) is Color c) { (_h, _s, _v) = CorParaHsv(c, _h); Avisar(atualizarHex: false); }
        };
        _painel.Controls.Add(_hex);
        var contaGotas = new Botao { Text = "💧", Estilo = EstiloBotao.Secundario, Width = Tema.E(40), Height = Tema.E(32) };
        contaGotas.Location = new Point(Tema.E(272) - Tema.E(14) - contaGotas.Width, Tema.E(210));
        new ToolTip().SetToolTip(contaGotas, "Conta-gotas: pegue uma cor de qualquer lugar da tela");
        contaGotas.Click += (_, _) => PegarDaTela();
        _painel.Controls.Add(contaGotas);
        Tema.Aplicar(_painel);
        _painel.BackColor = Tema.Atual.Superficie;
        EscreverHex();
    }

    /// <summary>Abre colado ao controle (embaixo; em cima se não couber na tela).</summary>
    public void Abrir(Control ancora)
    {
        var tela = Screen.FromControl(ancora).WorkingArea;
        var p = ancora.PointToScreen(new Point(0, ancora.Height + 4));
        if (p.Y + Height > tela.Bottom) p.Y = ancora.PointToScreen(Point.Empty).Y - Height - 4;
        p.X = Math.Clamp(p.X, tela.Left, tela.Right - Width);
        Location = p;
        Show(ancora.FindForm());
    }

    // Fecha com um clique FORA dele (em qualquer janela do programa), Enter ou Esc. Antes fechava ao perder o foco, e
    // aberto de dentro de uma janelinha (linhas de corte, molduras) a janelinha pegava o foco de volta no mesmo
    // instante: o seletor abria e fechava na hora ("clico no + e nada acontece").
    private FiltroClique? _filtro;

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        _filtro = new FiltroClique(this);
        Application.AddMessageFilter(_filtro);
        BeginInvoke(Activate);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        if (_filtro != null) Application.RemoveMessageFilter(_filtro);
        base.OnFormClosed(e);
    }

    private sealed class FiltroClique(SeletorCor seletor) : IMessageFilter
    {
        public bool PreFilterMessage(ref Message m)
        {
            if (m.Msg is 0x201 or 0x204 or 0x207 or 0xA1 or 0xA4 && !seletor._pegando && !seletor._fechando
                && !seletor.Bounds.Contains(Cursor.Position))
                seletor.Concluir();
            return false;
        }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape) { (_h, _s, _v) = CorParaHsv(_inicial); Mudou?.Invoke(_inicial); _fechando = true; Close(); return true; }
        if (keyData == Keys.Enter) { Concluir(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private void Concluir()
    {
        if (_fechando) return;
        _fechando = true;
        var c = Cor;
        Recentes.RemoveAll(r => r.ToArgb() == c.ToArgb());
        Recentes.Insert(0, c);
        if (Recentes.Count > 9) Recentes.RemoveAt(9);
        BeginInvoke(Close);
    }

    private void Avisar(bool atualizarHex = true)
    {
        if (atualizarHex) EscreverHex();
        _painel.Invalidate();
        Mudou?.Invoke(Cor);
    }

    private void EscreverHex()
    {
        _escrevendoHex = true;
        var c = Cor;
        if (!_hex.Focused) _hex.Text = $"#{c.R:X2}{c.G:X2}{c.B:X2}";
        _escrevendoHex = false;
    }

    private void Definir(Color c) { (_h, _s, _v) = CorParaHsv(c, _h); Avisar(); }

    private void PegarDaTela()
    {
        _pegando = true;
        Opacity = 0;
        try
        {
            if (ContaGotas.Pegar() is Color c) Definir(c);
        }
        finally
        {
            Opacity = 1;
            Activate();
            _pegando = false;
        }
    }

    private static Color? LerHex(string t)
    {
        t = t.Trim().TrimStart('#');
        if (t.Length == 3) t = string.Concat(t.Select(ch => $"{ch}{ch}"));
        return t.Length == 6 && int.TryParse(t, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int v)
            ? Color.FromArgb((v >> 16) & 255, (v >> 8) & 255, v & 255) : null;
    }

    // ---------------- HSV ----------------

    public static Color HsvParaCor(double h, double s, double v)
    {
        double c = v * s, x = c * (1 - Math.Abs(h / 60 % 2 - 1)), m = v - c;
        var (r, g, b) = (h % 360) switch
        {
            < 60 => (c, x, 0.0), < 120 => (x, c, 0.0), < 180 => (0.0, c, x),
            < 240 => (0.0, x, c), < 300 => (x, 0.0, c), _ => (c, 0.0, x),
        };
        int B(double k) => (int)Math.Round(Math.Clamp((k + m) * 255, 0, 255));
        return Color.FromArgb(B(r), B(g), B(b));
    }

    /// <param name="matizAtual">Cinza não tem matiz: mantém a que estava (a faixa não pula).</param>
    public static (double H, double S, double V) CorParaHsv(Color c, double matizAtual = 0)
    {
        double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0;
        double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), d = max - min;
        double h = matizAtual;
        if (d > 1e-9)
        {
            h = max == r ? 60 * (((g - b) / d) % 6) : max == g ? 60 * ((b - r) / d + 2) : 60 * ((r - g) / d + 4);
            if (h < 0) h += 360;
        }
        return (h, max <= 0 ? 0 : d / max, max);
    }

    /// <summary>Tudo desenhado num controle só: quadrado, faixa de matiz, amostra, cores prontas e recentes.</summary>
    private sealed class PainelCor : Panel
    {
        private readonly SeletorCor _dono;
        private Bitmap? _quadrado;
        private double _matizDoQuadrado = -1;
        private Bitmap? _faixa;
        private int _arrastando; // 1 = quadrado, 2 = faixa

        public PainelCor(SeletorCor dono)
        {
            _dono = dono;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        private int M => Tema.E(14);
        private Rectangle Quadrado => new(M, M, Width - 2 * M, Tema.E(150));
        private Rectangle Faixa => new(M, Quadrado.Bottom + Tema.E(14), Width - 2 * M, Tema.E(14));
        private Rectangle Amostra => new(M, Tema.E(210), Tema.E(30), Tema.E(30));
        private int TopoProntas => Tema.E(258);
        private int Passo => (Width - 2 * M) / 7;
        private int Lado => Tema.E(26);

        private IEnumerable<(Rectangle R, Color C)> Bolinhas()
        {
            for (int i = 0; i < Prontas.Length; i++)
                yield return (new Rectangle(M + i % 7 * Passo + (Passo - Lado) / 2, TopoProntas + Tema.E(18) + i / 7 * (Lado + Tema.E(6)), Lado, Lado), Prontas[i]);
            int topoRec = TopoProntas + Tema.E(18) + 2 * (Lado + Tema.E(6)) + Tema.E(20);
            for (int i = 0; i < Math.Min(7, Recentes.Count); i++)
                yield return (new Rectangle(M + i * Passo + (Passo - Lado) / 2, topoRec, Lado, Lado), Recentes[i]);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (Quadrado.Contains(e.Location)) { _arrastando = 1; Mexer(e.Location); return; }
            var faixa = Faixa; faixa.Inflate(0, Tema.E(6));
            if (faixa.Contains(e.Location)) { _arrastando = 2; Mexer(e.Location); return; }
            foreach (var (r, c) in Bolinhas())
                if (r.Contains(e.Location)) { _dono.Definir(c); return; }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_arrastando > 0) Mexer(e.Location);
            else Cursor = Quadrado.Contains(e.Location) || Bolinhas().Any(b => b.R.Contains(e.Location)) ? Cursors.Hand : Cursors.Default;
        }

        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); _arrastando = 0; }

        private void Mexer(Point p)
        {
            if (_arrastando == 1)
            {
                var q = Quadrado;
                _dono._s = Math.Clamp((p.X - q.X) / (double)q.Width, 0, 1);
                _dono._v = 1 - Math.Clamp((p.Y - q.Y) / (double)q.Height, 0, 1);
            }
            else
            {
                var f = Faixa;
                _dono._h = Math.Clamp((p.X - f.X) / (double)f.Width, 0, 0.9999) * 360;
            }
            _dono.Avisar();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var p = Tema.Atual;
            g.Clear(p.Superficie);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var q = Quadrado;
            if (_quadrado == null || Math.Abs(_matizDoQuadrado - _dono._h) > 0.01 || _quadrado.Size != q.Size)
            {
                _quadrado?.Dispose();
                _quadrado = GerarQuadrado(q.Size, _dono._h);
                _matizDoQuadrado = _dono._h;
            }
            using (var forma = Tema.Arredondado(q, Tema.E(8)))
            {
                var antes = g.Clip;
                g.SetClip(forma);
                g.DrawImageUnscaled(_quadrado, q.Location);
                g.Clip = antes;
            }
            var f = Faixa;
            if (_faixa == null || _faixa.Size != f.Size) { _faixa?.Dispose(); _faixa = GerarFaixa(f.Size); }
            using (var forma = Tema.Arredondado(f, f.Height / 2f))
            {
                var antes = g.Clip;
                g.SetClip(forma);
                g.DrawImageUnscaled(_faixa, f.Location);
                g.Clip = antes;
            }
            // Marcadores (bolinha branca com contorno, como no Canva).
            var cor = _dono.Cor;
            Marcador(g, new PointF(q.X + (float)_dono._s * q.Width, q.Y + (1 - (float)_dono._v) * q.Height), cor, Tema.E(8));
            Marcador(g, new PointF(f.X + (float)(_dono._h / 360) * f.Width, f.Y + f.Height / 2f), HsvParaCor(_dono._h, 1, 1), Tema.E(9));
            // Amostra da cor atual.
            using (var b = new SolidBrush(cor)) g.FillEllipse(b, Amostra);
            using (var borda = new Pen(p.Borda)) g.DrawEllipse(borda, Amostra);
            var fonte = Tema.Fonte(9);
            TextRenderer.DrawText(g, "Cores prontas", fonte, new Point(M, TopoProntas), p.TextoSecundario);
            if (Recentes.Count > 0)
                TextRenderer.DrawText(g, "Usadas há pouco", fonte, new Point(M, TopoProntas + Tema.E(18) + 2 * (Lado + Tema.E(6)) + Tema.E(2)), p.TextoSecundario);
            foreach (var (r, c) in Bolinhas())
            {
                using (var b = new SolidBrush(c)) g.FillEllipse(b, r);
                bool igual = c.ToArgb() == cor.ToArgb();
                using var contorno = new Pen(igual ? p.Foco : p.Borda, igual ? 2.5f : 1f);
                g.DrawEllipse(contorno, igual ? Rectangle.Inflate(r, 2, 2) : r);
            }
        }

        private static void Marcador(Graphics g, PointF c, Color cor, float raio)
        {
            using (var sombra = new SolidBrush(Color.FromArgb(60, 0, 0, 0))) g.FillEllipse(sombra, c.X - raio, c.Y - raio + 1, raio * 2, raio * 2);
            using (var b = new SolidBrush(cor)) g.FillEllipse(b, c.X - raio, c.Y - raio, raio * 2, raio * 2);
            using var branca = new Pen(Color.White, 2.5f);
            g.DrawEllipse(branca, c.X - raio, c.Y - raio, raio * 2, raio * 2);
        }

        private static Bitmap GerarQuadrado(Size t, double h)
        {
            var bmp = new Bitmap(Math.Max(1, t.Width), Math.Max(1, t.Height), PixelFormat.Format32bppArgb);
            var dados = bmp.LockBits(new Rectangle(Point.Empty, bmp.Size), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            var px = new int[bmp.Width * bmp.Height];
            for (int y = 0; y < bmp.Height; y++)
                for (int x = 0; x < bmp.Width; x++)
                    px[y * bmp.Width + x] = HsvParaCor(h, x / (double)Math.Max(1, bmp.Width - 1), 1 - y / (double)Math.Max(1, bmp.Height - 1)).ToArgb();
            System.Runtime.InteropServices.Marshal.Copy(px, 0, dados.Scan0, px.Length);
            bmp.UnlockBits(dados);
            return bmp;
        }

        private static Bitmap GerarFaixa(Size t)
        {
            var bmp = new Bitmap(Math.Max(1, t.Width), Math.Max(1, t.Height));
            using var g = Graphics.FromImage(bmp);
            for (int x = 0; x < bmp.Width; x++)
                using (var pen = new Pen(HsvParaCor(x / (double)bmp.Width * 360, 1, 1))) g.DrawLine(pen, x, 0, x, bmp.Height);
            return bmp;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { _quadrado?.Dispose(); _faixa?.Dispose(); }
            base.Dispose(disposing);
        }
    }
}

/// <summary>
/// Conta-gotas: tira uma foto da tela inteira (todos os monitores), cobre com ela e mostra uma lupa com o pixel sob o
/// mouse e o código da cor. Clique pega; Esc ou botão direito cancela.
/// </summary>
sealed class ContaGotas : Form
{
    private readonly Bitmap _tela;
    private Point _mouse;
    private Color? _escolhida;

    public static Color? Pegar()
    {
        var area = SystemInformation.VirtualScreen;
        using var tela = new Bitmap(area.Width, area.Height, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(tela)) g.CopyFromScreen(area.Location, Point.Empty, area.Size);
        using var f = new ContaGotas(tela, area);
        f.ShowDialog();
        return f._escolhida;
    }

    private ContaGotas(Bitmap tela, Rectangle area)
    {
        _tela = tela;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        Bounds = area;
        TopMost = true;
        Cursor = Cursors.Cross;
        DoubleBuffered = true;
        KeyPreview = true;
        _mouse = PointToClient(MousePosition);
    }

    protected override void OnPaintBackground(PaintEventArgs e) { }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.DrawImageUnscaled(_tela, 0, 0);
        // Lupa: 11 × 11 pixels ampliados, ao lado do mouse.
        const int n = 11, z = 12;
        int lado = n * z;
        int lx = _mouse.X + 24, ly = _mouse.Y + 24;
        if (lx + lado > Width) lx = _mouse.X - 24 - lado;
        if (ly + lado + 30 > Height) ly = _mouse.Y - 24 - lado - 30;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var circulo = new Rectangle(lx, ly, lado, lado);
        using (var forma = new GraphicsPath())
        {
            forma.AddEllipse(circulo);
            var antes = g.Clip;
            g.SetClip(forma);
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(_tela, circulo, new Rectangle(_mouse.X - n / 2, _mouse.Y - n / 2, n, n), GraphicsUnit.Pixel);
            g.Clip = antes;
        }
        using (var borda = new Pen(Color.White, 3)) g.DrawEllipse(borda, circulo);
        using (var borda = new Pen(Color.FromArgb(120, 0, 0, 0), 1)) g.DrawEllipse(borda, Rectangle.Inflate(circulo, 2, 2));
        using (var mira = new Pen(Color.Black, 1.5f)) g.DrawRectangle(mira, lx + n / 2 * z, ly + n / 2 * z, z, z);
        var cor = CorEm(_mouse);
        string texto = $"#{cor.R:X2}{cor.G:X2}{cor.B:X2}";
        var fonte = Tema.Fonte(9.5f, FontStyle.Bold);
        var tam = TextRenderer.MeasureText(texto, fonte);
        var etiqueta = new Rectangle(lx + lado / 2 - tam.Width / 2 - 14, ly + lado + 6, tam.Width + 28, tam.Height + 6);
        using (var fundo = new SolidBrush(Color.FromArgb(235, 30, 30, 30)))
        using (var p = Tema.Arredondado(etiqueta, 6)) g.FillPath(fundo, p);
        using (var b = new SolidBrush(cor)) g.FillEllipse(b, etiqueta.X + 6, etiqueta.Y + etiqueta.Height / 2 - 5, 10, 10);
        TextRenderer.DrawText(g, texto, fonte, new Rectangle(etiqueta.X + 16, etiqueta.Y, etiqueta.Width - 16, etiqueta.Height), Color.White,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }

    private Color CorEm(Point p) => _tela.GetPixel(Math.Clamp(p.X, 0, _tela.Width - 1), Math.Clamp(p.Y, 0, _tela.Height - 1));

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        _mouse = e.Location;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left) _escolhida = CorEm(e.Location);
        Close();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape) { Close(); return true; }
        if (keyData == Keys.Enter) { _escolhida = CorEm(_mouse); Close(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }
}
