using System.Drawing.Drawing2D;
using System.Globalization;

namespace FotoPrint.App;

/// <summary>Controle deslizante (slider) no estilo do Canva: trilho fino, parte cheia na cor de destaque e bolinha branca.</summary>
sealed class Deslizador : Control
{
    private double _valor;
    private bool _segurando, _sobre;

    public double Minimo { get; set; }
    public double Maximo { get; set; } = 100;

    public double Valor
    {
        get => _valor;
        set
        {
            value = Math.Clamp(value, Minimo, Maximo);
            if (Math.Abs(value - _valor) < 1e-9) return;
            _valor = value;
            Invalidate();
        }
    }

    /// <summary>A pessoa mexeu (arrastando, clicando ou pelas setas).</summary>
    public event EventHandler? ValorMudou;
    /// <summary>Soltou o mouse (fim de uma mudança: vira um passo do Ctrl+Z).</summary>
    public event EventHandler? Soltou;

    public Deslizador()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
               | ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.SupportsTransparentBackColor, true);
        Height = Tema.E(32);
        Cursor = Cursors.Hand;
        TabStop = true;
    }

    private float Raio => Tema.E(10f);
    private float X0 => Raio + 2;
    private float X1 => Width - Raio - 3;
    private float Fracao => Maximo > Minimo ? (float)((_valor - Minimo) / (Maximo - Minimo)) : 0;

    private void Definir(double v)
    {
        v = Math.Round(Math.Clamp(v, Minimo, Maximo));
        if (Math.Abs(v - _valor) < 1e-9) return;
        _valor = v;
        Invalidate();
        ValorMudou?.Invoke(this, EventArgs.Empty);
    }

    private void PeloMouse(int x) => Definir(Minimo + (x - X0) / Math.Max(1, X1 - X0) * (Maximo - Minimo));

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        Focus();
        _segurando = true;
        PeloMouse(e.X);
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_segurando) PeloMouse(e.X);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (!_segurando) return;
        _segurando = false;
        Invalidate();
        Soltou?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _sobre = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _sobre = false; Invalidate(); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

    protected override bool IsInputKey(Keys keyData) =>
        (keyData & Keys.KeyCode) is Keys.Left or Keys.Right or Keys.Up or Keys.Down || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        double passo = e.KeyCode switch
        {
            Keys.Left or Keys.Down => -1,
            Keys.Right or Keys.Up => 1,
            Keys.PageDown => -10,
            Keys.PageUp => 10,
            Keys.Home => -1e9,
            Keys.End => 1e9,
            _ => 0,
        };
        if (passo == 0) return;
        if (e.Shift) passo *= 10;
        Definir(_valor + passo);
        e.Handled = true;
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);
        if (e.KeyCode is Keys.Left or Keys.Right or Keys.Up or Keys.Down or Keys.PageUp or Keys.PageDown or Keys.Home or Keys.End)
            Soltou?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var t = Tema.Atual;
        g.Clear(Parent?.BackColor ?? t.Fundo);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float cy = Height / 2f, h = Tema.E(6f);
        float xb = X0 + (X1 - X0) * Fracao;
        using (var trilho = new SolidBrush(Enabled ? Tema.Misturar(t.TrilhoDesligado, t.Fundo, 0.45f) : t.BordaCartao))
        using (var p = Tema.Arredondado(new RectangleF(X0 - h / 2, cy - h / 2, X1 - X0 + h, h), h / 2))
            g.FillPath(trilho, p);
        if (xb > X0)
            using (var cheio = new SolidBrush(Enabled ? t.ChaveLigada : t.Desligado))
            using (var p = Tema.Arredondado(new RectangleF(X0 - h / 2, cy - h / 2, xb - X0 + h, h), h / 2))
                g.FillPath(cheio, p);
        // Bolinha (um pouco maior ao segurar).
        float r = Raio * (_segurando ? 1.1f : _sobre ? 1.04f : 1f);
        using (var sombra = new SolidBrush(Color.FromArgb(t.Escuro ? 90 : 50, 0, 0, 0)))
            g.FillEllipse(sombra, xb - r + 0.5f, cy - r + 2, 2 * r, 2 * r);
        g.FillEllipse(Brushes.White, xb - r, cy - r, 2 * r, 2 * r);
        using (var borda = new Pen(Focused ? t.Foco : Color.FromArgb(40, 0, 0, 0), Focused ? 2 : 1))
            g.DrawEllipse(borda, xb - r, cy - r, 2 * r, 2 * r);
    }
}

/// <summary>
/// "Arredondamento dos cantos", como no Canva: o deslizador e o valor (0 a 100) que dá para digitar. Muda ao vivo
/// (<see cref="Mudou"/>, fração 0–1) e avisa quando a pessoa termina (<see cref="Concluiu"/>).
/// </summary>
sealed class ControleCantos : TableLayoutPanel
{
    private readonly Deslizador _deslizador;
    private readonly NumericUpDown _numero;
    private bool _mudando;

    public event Action<double>? Mudou;
    public event EventHandler? Concluiu;

    public ControleCantos(bool comTitulo = true)
    {
        ColumnCount = 2;
        RowCount = comTitulo ? 2 : 1;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Margin = Padding.Empty;
        ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        if (comTitulo)
        {
            var titulo = new Label
            {
                Text = "Arredondamento dos cantos", AutoSize = true, Font = Tema.Fonte(10),
                Margin = new Padding(0, 0, 0, Tema.E(4)),
            };
            Controls.Add(titulo, 0, 0);
            SetColumnSpan(titulo, 2);
        }
        _deslizador = new Deslizador { Dock = DockStyle.Fill, Minimo = 0, Maximo = 100, Margin = new Padding(0, Tema.E(6), Tema.E(10), 0) };
        _numero = new NumericUpDown
        {
            Minimum = 0, Maximum = 100, DecimalPlaces = 0, Increment = 1, Width = Tema.E(64),
            TextAlign = HorizontalAlignment.Right, Anchor = AnchorStyles.Left, Margin = Padding.Empty,
        };
        Controls.Add(_deslizador, 0, comTitulo ? 1 : 0);
        Controls.Add(_numero, 1, comTitulo ? 1 : 0);

        _deslizador.ValorMudou += (_, _) =>
        {
            if (_mudando) return;
            _mudando = true;
            _numero.Value = (decimal)_deslizador.Valor;
            _mudando = false;
            Mudou?.Invoke(_deslizador.Valor / 100);
        };
        _deslizador.Soltou += (_, _) => Concluiu?.Invoke(this, EventArgs.Empty);
        // O número vale a cada tecla (sem esperar o Enter) e pelas setinhas.
        void PeloNumero(decimal v)
        {
            if (_mudando) return;
            _mudando = true;
            _deslizador.Valor = (double)v;
            _mudando = false;
            Mudou?.Invoke((double)v / 100);
        }
        _numero.ValueChanged += (_, _) => PeloNumero(_numero.Value);
        _numero.TextChanged += (_, _) =>
        {
            if (decimal.TryParse(_numero.Text, NumberStyles.Number, CultureInfo.CurrentCulture, out var v) && v >= 0 && v <= 100)
                PeloNumero(v);
        };
        _numero.Leave += (_, _) => Concluiu?.Invoke(this, EventArgs.Empty);
        _numero.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Concluiu?.Invoke(this, EventArgs.Empty); } };
    }

    /// <summary>Valor (fração 0–1) mostrado, sem avisar. O campo onde a pessoa está digitando não é reescrito.</summary>
    public double Valor
    {
        get => _deslizador.Valor / 100;
        set
        {
            _mudando = true;
            double v = Math.Round(Math.Clamp(value, 0, 1) * 100);
            _deslizador.Valor = v;
            if (!_numero.ContainsFocus) _numero.Value = (decimal)v;
            _mudando = false;
        }
    }

    public Control CampoNumero => _numero;
    public Control CampoDeslizador => _deslizador;
}

/// <summary>
/// Deslizador + número lado a lado (como no Canva), em qualquer unidade: arrastar ou digitar muda ao vivo
/// (<see cref="Mudou"/>); soltar o mouse, Enter ou sair do campo = <see cref="Concluiu"/>.
/// </summary>
sealed class DeslizadorComNumero : TableLayoutPanel
{
    private readonly Deslizador _deslizador;
    private readonly NumericUpDown _numero;
    private readonly double _passo;
    private bool _mudando;

    public event Action<double>? Mudou;
    public event EventHandler? Concluiu;

    // Já nasce na escala da tela: não escalar de novo com a janela.
    protected override bool ScaleChildren => false;
    protected override void ScaleControl(SizeF factor, BoundsSpecified specified) { }

    public DeslizadorComNumero(double minimo, double maximo, double passo, int casas, string? unidade = null)
    {
        _passo = passo;
        ColumnCount = unidade == null ? 2 : 3;
        RowCount = 1;
        // Largura fixa (quem cria define o Width): com AutoSize a coluna do deslizador encolhia até sumir.
        AutoSize = false;
        Height = Tema.E(38); // o campo e a moldura dele, sem cortar embaixo
        Margin = Padding.Empty;
        ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        if (unidade != null) ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _deslizador = new Deslizador { Dock = DockStyle.Fill, Minimo = minimo, Maximo = maximo, Margin = new Padding(0, Tema.E(6), Tema.E(10), 0) };
        _numero = new NumericUpDown
        {
            Minimum = (decimal)minimo, Maximum = (decimal)maximo, DecimalPlaces = casas, Increment = (decimal)passo,
            Width = Tema.E(70), TextAlign = HorizontalAlignment.Right, Anchor = AnchorStyles.Left, Margin = Padding.Empty,
        };
        Controls.Add(_deslizador, 0, 0);
        Controls.Add(_numero, 1, 0);
        if (unidade != null)
            Controls.Add(new Label { Text = unidade, AutoSize = true, Tag = "secundario", Anchor = AnchorStyles.Left, Margin = new Padding(Tema.E(4), 0, 0, 0) }, 2, 0);

        _deslizador.ValorMudou += (_, _) =>
        {
            if (_mudando) return;
            double v = Math.Round(_deslizador.Valor / _passo) * _passo; // anda em passos (0,05 mm...)
            _mudando = true;
            _numero.Value = Math.Clamp((decimal)v, _numero.Minimum, _numero.Maximum);
            _mudando = false;
            Mudou?.Invoke(v);
        };
        _deslizador.Soltou += (_, _) => Concluiu?.Invoke(this, EventArgs.Empty);
        void PeloNumero(decimal v)
        {
            if (_mudando) return;
            _mudando = true;
            _deslizador.Valor = (double)v;
            _mudando = false;
            Mudou?.Invoke((double)v);
        }
        _numero.ValueChanged += (_, _) => PeloNumero(_numero.Value);
        _numero.TextChanged += (_, _) =>
        {
            if (decimal.TryParse(_numero.Text, NumberStyles.Number, CultureInfo.CurrentCulture, out var v)
                && v >= _numero.Minimum && v <= _numero.Maximum)
                PeloNumero(v);
        };
        _numero.Leave += (_, _) => Concluiu?.Invoke(this, EventArgs.Empty);
        _numero.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Concluiu?.Invoke(this, EventArgs.Empty); } };
    }

    /// <summary>Valor mostrado, sem avisar. O campo onde a pessoa está digitando não é reescrito.</summary>
    public double Valor
    {
        get => _deslizador.Valor;
        set
        {
            _mudando = true;
            _deslizador.Valor = value;
            if (!_numero.ContainsFocus) _numero.Value = Math.Clamp((decimal)value, _numero.Minimum, _numero.Maximum);
            _mudando = false;
        }
    }

    public Control CampoNumero => _numero;
}
