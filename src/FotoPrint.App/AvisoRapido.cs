using System.Drawing.Drawing2D;

namespace FotoPrint.App;

/// <summary>
/// Aviso rápido (toast), como no Canva: pílula escura embaixo da folha, com o texto e, se der, um "Desfazer".
/// Some sozinho depois de alguns segundos (para enquanto o mouse está em cima). Não rouba o foco.
/// </summary>
sealed class AvisoRapido : Control
{
    private readonly System.Windows.Forms.Timer _timer = new();
    private string _texto = "";
    private string? _acao;
    private Action? _aoClicar;
    private bool _sobreAcao;
    private Rectangle _areaAcao;
    private readonly Transicao _subida; // 0 = embaixo, 1 = no lugar

    public AvisoRapido()
    {
        _subida = new Transicao(this, 1, Reposicionar);
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
                 | ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
        SetStyle(ControlStyles.Selectable, false);
        BackColor = Color.Transparent;
        Visible = false;
        _timer.Tick += (_, _) =>
        {
            if (ClientRectangle.Contains(PointToClient(Cursor.Position))) return; // lendo: espera
            Esconder();
        };
    }

    /// <summary>Mostra <paramref name="texto"/> (e o botão <paramref name="acao"/>, se houver) por <paramref name="ms"/>.</summary>
    public void Mostrar(string texto, string? acao = null, Action? aoClicar = null, int ms = 4000)
    {
        _texto = texto;
        _acao = aoClicar != null ? acao : null;
        _aoClicar = aoClicar;
        var fonte = Tema.Fonte(10f);
        var negrito = Tema.Fonte(10f, FontStyle.Bold);
        int folga = Tema.E(18);
        var tamTexto = TextRenderer.MeasureText(_texto, fonte, Size.Empty, TextFormatFlags.NoPadding);
        int largura = folga + tamTexto.Width + folga;
        if (_acao != null)
        {
            var tamAcao = TextRenderer.MeasureText(_acao, negrito, Size.Empty, TextFormatFlags.NoPadding);
            _areaAcao = new Rectangle(largura - Tema.E(6), 0, tamAcao.Width + Tema.E(24), Tema.E(40));
            largura = _areaAcao.Right + Tema.E(6);
        }
        Size = new Size(largura, Tema.E(40));
        // Recorta no formato da pílula (os cantos não mostram o fundo do controle de baixo).
        using (var forma = Tema.Arredondado(new RectangleF(0, 0, Width, Height), Height / 2f))
        {
            Region?.Dispose();
            Region = new Region(forma);
        }
        bool chegando = !Visible;
        if (chegando) _subida.Pular(0);
        Reposicionar();
        Visible = true;
        if (chegando) _subida.Ir(1, 220);
        BringToFront();
        Invalidate();
        _timer.Stop();
        _timer.Interval = ms;
        _timer.Start();
    }

    public void Esconder()
    {
        _timer.Stop();
        Visible = false;
    }

    /// <summary>Embaixo, no meio do controle onde está (acima das pílulas de página e zoom).</summary>
    public void Reposicionar()
    {
        if (Parent == null) return;
        Location = new Point((Parent.ClientSize.Width - Width) / 2, Parent.ClientSize.Height - Height - Tema.E(78) + (int)(Tema.E(26) * (1 - _subida.Valor)));
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        bool sobre = _acao != null && _areaAcao.Contains(e.Location);
        if (sobre != _sobreAcao) { _sobreAcao = sobre; Cursor = sobre ? Cursors.Hand : Cursors.Default; Invalidate(); }
        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        if (_sobreAcao) { _sobreAcao = false; Invalidate(); }
        base.OnMouseLeave(e);
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button != MouseButtons.Left) return;
        if (_acao != null && _areaAcao.Contains(e.Location))
        {
            var acao = _aoClicar;
            Esconder();
            acao?.Invoke();
        }
        else Esconder();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using (var path = Tema.Arredondado(r, r.Height / 2))
        {
            using var fundo = new SolidBrush(Tema.FaixaEscura);
            g.FillPath(fundo, path);
            using var borda = new Pen(Color.FromArgb(40, 255, 255, 255));
            g.DrawPath(borda, path);
        }
        int folga = Tema.E(18);
        TextRenderer.DrawText(g, _texto, Tema.Fonte(10f), new Rectangle(folga, 0, Width - folga, Height), Color.White,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
        if (_acao == null) return;
        var area = Rectangle.Inflate(_areaAcao, -Tema.E(2), -Tema.E(6));
        if (_sobreAcao)
            using (var hover = new SolidBrush(Color.FromArgb(40, 255, 255, 255)))
            using (var path = Tema.Arredondado(area, area.Height / 2f))
                g.FillPath(hover, path);
        TextRenderer.DrawText(g, _acao, Tema.Fonte(10f, FontStyle.Bold), area, Color.FromArgb(0x4C, 0xC9, 0xF0),
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _timer.Dispose();
        base.Dispose(disposing);
    }
}
