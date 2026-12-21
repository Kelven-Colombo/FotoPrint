using System.Drawing.Drawing2D;
using FotoPrint.Core;

namespace FotoPrint.App;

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
