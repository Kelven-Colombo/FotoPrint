using System.Globalization;
using FotoPrint.Core;

namespace FotoPrint.App;

/// <summary>
/// Medida da foto no painel (largura × altura em cm, cadeado da proporção e ↺). Só mostra e avisa: quem grava na foto é
/// a janela (<c>MainForm.Painel.cs</c>), que sabe se vale para todas as cópias ou só para a peça clicada.
/// </summary>
sealed class MedidaFoto : TableLayoutPanel
{
    private readonly NumericUpDown _numL, _numA;
    private readonly Botao _cadeado, _voltar;
    private readonly ToolTip _dicas = new();
    private bool _mostrando;
    /// <summary>Medida que está nos campos, em mm (base do cadeado).</summary>
    private (double L, double A) _mostrada;

    /// <summary>A pessoa mudou a medida (largura e altura em mm), a cada tecla ou setinha.</summary>
    public event Action<double, double>? Mudou;
    public event EventHandler? CadeadoClicado;
    public event EventHandler? VoltarClicado;

    /// <summary>Cadeado fechado: mudar um lado muda o outro na proporção.</summary>
    public bool Travada { get; private set; } = true;
    /// <summary>A pessoa está com o cursor num dos campos.</summary>
    public bool Digitando => _numL.ContainsFocus || _numA.ContainsFocus;
    /// <summary>Apaga só os campos (com a tabela toda desligada, os rótulos ficavam ilegíveis no tema escuro).</summary>
    public bool Ativa { set => _numL.Enabled = _numA.Enabled = _cadeado.Enabled = _voltar.Enabled = value; }
    public NumericUpDown CampoLargura => _numL;
    public NumericUpDown CampoAltura => _numA;

    /// <summary>Terminou de editar (Enter, Esc ou clicou fora). Só na versão compacta.</summary>
    public event Action? Terminou;

    /// <summary>Põe o cursor na largura, com o número todo marcado.</summary>
    public void Comecar() { _numL.Focus(); _numL.Select(0, _numL.Text.Length); }

    /// <param name="compacta">Uma linha só, para abrir em cima de uma linha de lista (já nasce na escala da tela).</param>
    public MedidaFoto(bool compacta = false)
    {
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Margin = Padding.Empty;
        ColumnCount = 4;
        RowCount = 2;
        ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        static Label Rotulo(string t) => new()
        {
            Text = t, Dock = DockStyle.Fill, Height = 22, Tag = "secundario", Font = Tema.Fonte(8.5f),
            TextAlign = ContentAlignment.BottomLeft, Margin = new Padding(0, 0, 8, 2),
        };
        static NumericUpDown Num() => new()
        {
            Minimum = 0.5m, Maximum = 100m, DecimalPlaces = 2, Increment = 0.5m,
            Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = new Padding(0, 0, 8, 6), TextAlign = HorizontalAlignment.Right,
        };
        _numL = Num();
        _numA = Num();
        _numL.AccessibleName = "Largura da foto (cm)";
        _numA.AccessibleName = "Altura da foto (cm)";
        _cadeado = new Botao { Text = "🔒", Width = 40, Height = 36, Estilo = EstiloBotao.Fantasma, Margin = new Padding(0, 0, 0, 6) };
        _voltar = new Botao { Text = "↺", Width = 40, Height = 36, Estilo = EstiloBotao.Fantasma, Margin = new Padding(0, 0, 0, 6), Visible = false };
        _dicas.SetToolTip(_voltar, "Voltar ao tamanho escolhido (como as outras fotos)");
        int linha = compacta ? 0 : 1;
        if (compacta)
        {
            AutoSize = false;
            RowCount = 1;
            Tag = "superficie";
            Padding = Tema.E(new Padding(3, 3, 0, 3));
            foreach (var n in new[] { _numL, _numA }) { n.Font = Tema.Fonte(9); n.Margin = Tema.E(new Padding(0, 1, 5, 0)); }
            foreach (var b in new[] { _cadeado, _voltar }) { b.Size = new Size(Tema.E(30), Tema.E(28)); b.Margin = Padding.Empty; }
            foreach (var n in new[] { _numL, _numA })
                n.KeyDown += (_, e) =>
                {
                    if (e.KeyCode is not (Keys.Enter or Keys.Escape)) return;
                    e.SuppressKeyPress = e.Handled = true;
                    Terminou?.Invoke();
                };
            Leave += (_, _) => Terminou?.Invoke();
        }
        else
        {
            Controls.Add(Rotulo("Largura (cm)"), 0, 0);
            Controls.Add(Rotulo("Altura (cm)"), 1, 0);
        }
        Controls.Add(_numL, 0, linha);
        Controls.Add(_numA, 1, linha);
        Controls.Add(_cadeado, 2, linha);
        Controls.Add(_voltar, 3, linha);
        _numL.ValueChanged += (_, _) => Digitada(true);
        _numA.ValueChanged += (_, _) => Digitada(false);
        // Vale enquanto digita (sem esperar Enter ou sair do campo), como no Canva.
        _numL.TextChanged += (_, _) => AoDigitar(_numL, true);
        _numA.TextChanged += (_, _) => AoDigitar(_numA, false);
        _cadeado.Click += (_, _) => CadeadoClicado?.Invoke(this, EventArgs.Empty);
        _voltar.Click += (_, _) => VoltarClicado?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Mostra a medida atual (não avisa <see cref="Mudou"/> nem mexe no que está sendo digitado).</summary>
    public void Mostrar(double larguraMm, double alturaMm, bool travada, bool podeVoltar, decimal maximoCm = 100)
    {
        _mostrando = true;
        try
        {
            Travada = travada;
            _cadeado.Text = travada ? "🔒" : "🔓";
            _dicas.SetToolTip(_cadeado, travada
                ? "Proporção travada: mudar a largura muda a altura junto (e vice-versa). Clique para destravar."
                : "Proporção solta: largura e altura livres (a foto é cortada ou sobra branco). Clique para travar.");
            _voltar.Visible = podeVoltar;
            if (Digitando) return;
            _numL.Maximum = _numA.Maximum = maximoCm; // no pôster, uma foto passa de 1 metro
            _mostrada = (larguraMm, alturaMm);
            Por(_numL, larguraMm);
            Por(_numA, alturaMm);
        }
        finally { _mostrando = false; }
    }

    private static void Por(NumericUpDown n, double mm) => n.Value = Math.Clamp((decimal)Math.Round(mm / 10, 2), n.Minimum, n.Maximum);

    private void AoDigitar(NumericUpDown n, bool largura)
    {
        if (_mostrando || !n.ContainsFocus) return;
        if (decimal.TryParse(n.Text.Replace('.', ','), NumberStyles.Number, CultureInfo.GetCultureInfo("pt-BR"), out var v)
            && v >= n.Minimum && v <= n.Maximum) Digitada(largura, v);
    }

    /// <param name="digitado">Valor ainda sendo digitado (cm) no campo que mudou.</param>
    private void Digitada(bool mudouLargura, decimal? digitado = null)
    {
        if (_mostrando) return;
        double l = (double)(mudouLargura && digitado is decimal dl ? dl : _numL.Value) * 10;
        double a = (double)(!mudouLargura && digitado is decimal da ? da : _numA.Value) * 10;
        if (Travada && _mostrada is { L: > 0, A: > 0 })
        {
            double proporcao = _mostrada.A / _mostrada.L;
            if (mudouLargura) a = l * proporcao; else l = a / proporcao;
            _mostrando = true;
            // O campo em que se está digitando não é reescrito (o cursor não pula); só o outro acompanha.
            if (digitado == null || !mudouLargura) Por(_numL, l);
            if (digitado == null || mudouLargura) Por(_numA, a);
            _mostrando = false;
        }
        // Nada mudou (ex.: o Enter depois de já ter valido digitando): não recalcula de novo.
        if (Math.Abs(l - _mostrada.L) < 0.001 && Math.Abs(a - _mostrada.A) < 0.001) return;
        _mostrada = (l, a);
        Mudou?.Invoke(l, a);
    }

    protected override void Dispose(bool disposing) { if (disposing) _dicas.Dispose(); base.Dispose(disposing); }
}
