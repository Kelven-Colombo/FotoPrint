using System.Drawing.Drawing2D;
using FotoPrint.Core;

namespace FotoPrint.App;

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
