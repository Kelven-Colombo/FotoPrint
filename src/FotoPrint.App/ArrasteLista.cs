using System.Drawing.Drawing2D;

namespace FotoPrint.App;

/// <summary>
/// Arrastar uma linha da lista de imagens, como no Canva: enquanto arrasta, este controle cobre a lista e a desenha
/// (uma "foto" de cada linha): a levada fica levantada (sombra e contorno) e segue o mouse; assim que o meio dela
/// passa do meio da vizinha, as outras deslizam para abrir espaço e o lugar onde ela vai cair aparece tracejado.
/// Ao soltar, a linha desliza até o lugar e a janela recebe a ordem nova.
/// </summary>
sealed class ArrasteLista : Control
{
    private readonly ScrollableControl _lista;
    private readonly IReadOnlyList<Control> _linhas;
    private readonly Bitmap?[] _fotos;
    private readonly ReordenarAnimado _anim;
    private readonly float _maxRolagem;
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 15 };
    private float _rolagem;
    private Point _mouse;
    private bool _acabou;

    /// <summary>Ordem final (índices das linhas de antes); null = nada mudou.</summary>
    public event Action<List<int>?, int>? Terminou;

    public ArrasteLista(ScrollableControl lista, IReadOnlyList<Control> linhas, int levada, Point telaMouse)
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        _lista = lista;
        _linhas = linhas;
        _fotos = new Bitmap?[linhas.Count];
        _rolagem = -lista.AutoScrollPosition.Y;
        _maxRolagem = Math.Max(0, lista.DisplayRectangle.Height - lista.ClientSize.Height);
        float vao = linhas.Count > 1 ? Math.Max(0, linhas[1].Top - linhas[0].Bottom) : 0;
        _mouse = lista.PointToClient(telaMouse);
        _anim = new ReordenarAnimado([.. linhas.Select(l => (float)l.Height)], vao, linhas[0].Top + _rolagem, levada, _mouse.Y + _rolagem);
        _timer.Tick += (_, _) => Animar();
        _timer.Start();
        _rodinha = FiltroRodinha.Ligar(Rodinha);
    }

    private readonly IDisposable _rodinha;

    /// <summary>Rodinha do mouse com a linha na mão: rola a lista e a linha continua sob o mouse.</summary>
    private void Rodinha(int delta)
    {
        if (_anim.Soltando) return;
        float novo = Math.Clamp(_rolagem - delta / 120f * Tema.E(72), 0, _maxRolagem);
        if (novo == _rolagem) return;
        _rolagem = novo;
        _anim.Mover(_mouse.Y + _rolagem);
        Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _timer.Dispose();
            _rodinha.Dispose();
            foreach (var f in _fotos) f?.Dispose();
        }
        base.Dispose(disposing);
    }

    /// <summary>O mouse andou (ponto na tela).</summary>
    public void Mover(Point tela)
    {
        if (_anim.Soltando) return;
        _mouse = PointToClient(tela);
        _anim.Mover(_mouse.Y + _rolagem);
        Invalidate();
    }

    /// <summary>Soltou fora da lista (em cima de uma folha): a ordem não muda.</summary>
    public void Cancelar()
    {
        if (_acabou) return;
        _acabou = true;
        _timer.Stop();
        _rodinha.Dispose();
        Terminou?.Invoke(null, (int)Math.Round(_rolagem));
    }

    /// <summary>Soltou: a linha desliza até o lugar e então avisa a ordem nova.</summary>
    public void Soltar()
    {
        _anim.Soltando = true;
        _timer.Start();
    }

    private void Animar()
    {
        bool andando = _anim.Passo();
        if (_anim.Soltando)
        {
            if (!andando && !_acabou)
            {
                _acabou = true;
                _timer.Stop();
                _rodinha.Dispose();
                var ordem = _anim.Destino == _anim.Levada ? null : _anim.OrdemFinal();
                Terminou?.Invoke(ordem, (int)Math.Round(_rolagem));
                return;
            }
        }
        else
        {
            // Perto da borda de cima/baixo: rola a lista (mais rápido quanto mais perto).
            int margem = Tema.E(36);
            float passo = 0;
            if (_mouse.Y < margem) passo = -Math.Max(2, (margem - _mouse.Y) / 2f);
            else if (_mouse.Y > Height - margem) passo = Math.Max(2, (_mouse.Y - Height + margem) / 2f);
            if (passo != 0)
            {
                float novo = Math.Clamp(_rolagem + passo, 0, _maxRolagem);
                if (novo != _rolagem) { _rolagem = novo; _anim.Mover(_mouse.Y + _rolagem); }
            }
        }
        Invalidate();
    }

    private Bitmap? Foto(int i)
    {
        if (_fotos[i] != null) return _fotos[i];
        var c = _linhas[i];
        if (c.Width < 1 || c.Height < 1) return null;
        var bmp = new Bitmap(c.Width, c.Height);
        try { c.DrawToBitmap(bmp, new Rectangle(0, 0, c.Width, c.Height)); }
        catch (Exception) { bmp.Dispose(); return null; }
        return _fotos[i] = bmp;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var t = Tema.Atual;
        g.Clear(_lista.BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float raio = Tema.RaioCartao;
        for (int i = 0; i < _linhas.Count; i++)
        {
            if (i == _anim.Levada) continue;
            var c = _linhas[i];
            float y = _anim.Y(i) - _rolagem;
            if (y + c.Height < 0 || y > Height) continue;
            if (Foto(i) is { } bmp) g.DrawImageUnscaled(bmp, c.Left, (int)Math.Round(y));
            if (_anim.Afetada(i))
            {
                // As que abriram espaço ficam acesas (dá para ver o que está mudando).
                var r = new RectangleF(c.Left + 1, y + 1, c.Width - 3, c.Height - 3);
                using var path = Tema.Arredondado(r, raio);
                using var fundo = new SolidBrush(Color.FromArgb(t.Escuro ? 38 : 30, t.Foco));
                using var pen = new Pen(Color.FromArgb(150, t.Foco), 1.5f);
                g.FillPath(fundo, path);
                g.DrawPath(pen, path);
            }
        }

        var lev = _linhas[_anim.Levada];
        // Lugar onde ela vai cair: tracejado.
        {
            float y = _anim.TopoDoDestino - _rolagem;
            var r = new RectangleF(lev.Left + 2, y + 2, lev.Width - 5, lev.Height - 5);
            using var path = Tema.Arredondado(r, raio);
            using var fundo = new SolidBrush(Color.FromArgb(26, t.Foco));
            using var pen = new Pen(Color.FromArgb(210, t.Foco), Tema.E(1.6f)) { DashStyle = DashStyle.Dash };
            g.FillPath(fundo, path);
            g.DrawPath(pen, path);
        }
        // A levada: levantada, com sombra e contorno forte, seguindo o mouse.
        {
            float y = _anim.YLevada - _rolagem;
            var r = new RectangleF(lev.Left, y, lev.Width - 1, lev.Height - 1);
            for (int s = 4; s >= 1; s--)
                using (var sombra = new SolidBrush(Color.FromArgb(t.Escuro ? 40 : 20, 0, 0, 0)))
                using (var ps = Tema.Arredondado(new RectangleF(r.X + s, r.Y + s * 2, r.Width - s, r.Height), raio))
                    g.FillPath(sombra, ps);
            if (Foto(_anim.Levada) is { } bmp)
            {
                using var clip = Tema.Arredondado(r, raio);
                var estado = g.Save();
                g.SetClip(clip);
                g.DrawImageUnscaled(bmp, lev.Left, (int)Math.Round(y));
                using (var veu = new SolidBrush(Color.FromArgb(t.Escuro ? 40 : 30, t.Foco)))
                    g.FillRectangle(veu, r);
                g.Restore(estado);
            }
            using var path = Tema.Arredondado(new RectangleF(r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2), raio);
            using var pen = new Pen(t.Foco, Tema.E(2.2f));
            g.DrawPath(pen, path);
        }
    }
}
