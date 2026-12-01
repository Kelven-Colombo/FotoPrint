using System.Drawing.Drawing2D;

namespace FotoPrint.App;

/// <summary>
/// Envolve uma coluna com rolagem e troca a barra do Windows (larga e cinza) por uma fina, na cor do tema.
/// A barra do Windows continua funcionando, só fica escondida para fora da borda.
/// </summary>
sealed class RolagemFina : Panel
{
    private readonly Barra _barra;
    public ScrollableControl Conteudo { get; }

    /// <summary>Largura livre para o conteúdo (sem a barra fina).</summary>
    public int LarguraUtil => Math.Max(Tema.E(200), Width - Tema.E(12));

    public RolagemFina(ScrollableControl conteudo)
    {
        Conteudo = conteudo;
        Margin = Padding.Empty;
        conteudo.Dock = DockStyle.None;
        _barra = new Barra(this);
        Controls.Add(conteudo);
        Controls.Add(_barra);
        _barra.BringToFront();
        conteudo.Layout += (_, _) => Atualizar();
        conteudo.Scroll += (_, _) => Atualizar();
        foreach (Control c in conteudo.Controls) Seguir(c);
        conteudo.ControlAdded += (_, e) => Seguir(e.Control!);
        Resize += (_, _) => Arrumar();
        VisibleChanged += (_, _) => Arrumar();
    }

    private void Seguir(Control c) => c.LocationChanged += (_, _) => Atualizar(); // rolar move os filhos

    protected override void ScaleControl(SizeF factor, BoundsSpecified specified)
    {
        base.ScaleControl(factor, specified);
        BeginInvokeSePuder(Arrumar);
    }

    private void BeginInvokeSePuder(Action a) { if (IsHandleCreated) BeginInvoke(a); }
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); BeginInvoke(Arrumar); }

    public void Arrumar()
    {
        if (Width < 10 || Height < 10) return;
        Conteudo.Bounds = new Rectangle(0, 0, Width + SystemInformation.VerticalScrollBarWidth, Height);
        _barra.Bounds = new Rectangle(Width - Tema.E(8), 0, Tema.E(8), Height);
        Atualizar();
    }

    private void Atualizar()
    {
        bool precisa = Conteudo.DisplayRectangle.Height > Conteudo.ClientSize.Height + 1;
        if (_barra.Visible != precisa) _barra.Visible = precisa;
        _barra.Invalidate();
    }

    private sealed class Barra : Control
    {
        private readonly RolagemFina _dono;
        private bool _sobre;
        private int? _pegou;

        public Barra(RolagemFina dono)
        {
            _dono = dono;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
        }

        private (float Y, float Altura, int Total) Polegar()
        {
            var c = _dono.Conteudo;
            int total = Math.Max(1, c.DisplayRectangle.Height), visivel = c.ClientSize.Height;
            float altura = Math.Max(Tema.E(32), (float)Height * visivel / total);
            float percurso = Math.Max(1, total - visivel);
            float y = (Height - altura) * Math.Clamp(-c.AutoScrollPosition.Y / percurso, 0, 1);
            return (y, altura, total);
        }

        private void RolarPara(float y)
        {
            var c = _dono.Conteudo;
            var (_, altura, total) = Polegar();
            float livre = Math.Max(1, Height - altura);
            c.AutoScrollPosition = new Point(0, (int)(Math.Clamp(y / livre, 0, 1) * (total - c.ClientSize.Height)));
            c.Update();
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { _sobre = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _sobre = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _pegou = null; Invalidate(); base.OnMouseUp(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            var (y, altura, _) = Polegar();
            if (e.Y < y || e.Y > y + altura) RolarPara(e.Y - altura / 2);
            _pegou = e.Y - (int)Polegar().Y;
            base.OnMouseDown(e);
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (_pegou is int d) RolarPara(e.Y - d);
            base.OnMouseMove(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var p = Tema.Atual;
            var g = e.Graphics;
            g.Clear(_dono.Parent?.BackColor ?? p.Fundo);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var (y, altura, _) = Polegar();
            float largura = _sobre || _pegou != null ? Tema.E(6) : Tema.E(4);
            using var b = new SolidBrush(_sobre || _pegou != null ? p.Desligado : p.Borda);
            using var path = Tema.Arredondado(new RectangleF(Width - largura - 1, y, largura, altura - 1), largura / 2);
            g.FillPath(b, path);
        }
    }
}
