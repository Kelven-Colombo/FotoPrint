using FotoPrint.Core;

namespace FotoPrint.App;

/// <summary>
/// Calibrar o frente e verso de UMA impressora, em um modo (margem longa ou curta):
/// 1) escolher "Manual" nas preferências do driver, 2) imprimir a folha de calibração, 3) digitar X e Y lidos no verso.
/// </summary>
sealed class CalibracaoForm : Form
{
    private readonly string _impressora;
    private readonly ConfigApp _config;
    private readonly Action _salvar;
    private readonly Func<byte[]?> _devmode;
    private readonly Segmentado _segUniao;
    private readonly NumericUpDown _numX, _numY;
    private readonly Label _status;
    private Label _notaCurta = null!;

    public UniaoMargem Uniao => _segUniao.Selecionado == 1 ? UniaoMargem.Curta : UniaoMargem.Longa;

    public CalibracaoForm(string impressora, UniaoMargem uniao, ConfigApp config, Action salvar,
        Action<IWin32Window> abrirPreferencias, Func<byte[]?> devmode)
    {
        _impressora = impressora;
        _config = config;
        _salvar = salvar;
        _devmode = devmode;

        Text = "Calibrar frente e verso — FotoPrint";
        Font = Tema.Fonte(10);
        Size = new Size(660, 700);
        MinimumSize = new Size(560, 560);
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        MinimizeBox = MaximizeBox = false;

        var raiz = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Padding = new Padding(20, 16, 20, 16) };
        Label Texto(string t, bool negrito = false, string? tag = null, int topo = 0) => new()
        {
            Text = t, AutoSize = true, MaximumSize = new Size(560, 0), Tag = tag,
            Font = negrito ? Tema.Fonte(10.5f, FontStyle.Bold) : Tema.Fonte(10), Margin = new Padding(0, topo, 0, 4),
        };

        raiz.Controls.Add(new Label { Text = "Calibrar frente e verso", AutoSize = true, Font = Tema.Fonte(13, FontStyle.Bold), Margin = new Padding(0, 0, 0, 2) });
        raiz.Controls.Add(Texto($"Impressora: {impressora}", tag: "secundario"));
        raiz.Controls.Add(Texto("Cada impressora (e cada modo) tem o seu deslocamento. Faça uma vez em cada uma, " +
                                "de preferência no papel dos cartões.", tag: "secundario"));

        raiz.Controls.Add(Texto("Modo usado no driver", true, topo: 10));
        _segUniao = new Segmentado { Opcoes = ["Margem longa (vertical)", "Margem curta (horizontal)"], Width = 480, Selecionado = uniao == UniaoMargem.Curta ? 1 : 0 };
        raiz.Controls.Add(_segUniao);

        raiz.Controls.Add(Texto("1. Nas preferências da impressora, escolha \"Impressão frente e verso: Manual\" com a mesma união acima.", true, topo: 14));
        var btnPref = new Botao { Text = "⚙  Abrir preferências da impressora", Width = 300, Height = 42 };
        btnPref.Click += (_, _) => abrirPreferencias(this);
        raiz.Controls.Add(btnPref);

        raiz.Controls.Add(Texto("2. Imprima a folha de calibração. Quando o driver pedir, vire a folha para a direita e devolva à bandeja.", true, topo: 14));
        var btnImprimir = new Botao { Text = "🖨  Imprimir folha de calibração", Width = 300, Height = 42, Estilo = EstiloBotao.Primario };
        btnImprimir.Click += (_, _) => ImprimirFolha();
        raiz.Controls.Add(btnImprimir);

        raiz.Controls.Add(Texto("3. Contra a luz, olhando o VERSO, leia no ponto 1 (centro) o número das réguas onde passa a cruz da frente:", true, topo: 14));
        _numX = Numero();
        _numY = Numero();
        var linha = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 4, 0, 0) };
        linha.Controls.AddRange([
            new Label { Text = "X (régua deitada)", AutoSize = true, Margin = new Padding(0, 10, 6, 0) }, _numX,
            new Label { Text = "mm", AutoSize = true, Margin = new Padding(0, 10, 24, 0) },
            new Label { Text = "Y (régua em pé)", AutoSize = true, Margin = new Padding(0, 10, 6, 0) }, _numY,
            new Label { Text = "mm", AutoSize = true, Margin = new Padding(0, 10, 0, 0) },
        ]);
        raiz.Controls.Add(linha);
        raiz.Controls.Add(Texto("Os números podem ser negativos e ter meio (ex.: −1,5). Cruz no 0 das duas réguas = sem deslocamento.", tag: "secundario"));
        _notaCurta = Texto("Margem curta: o verso fica de cabeça para baixo em relação à frente quando se vira a folha para a direita. " +
                           "É normal (o driver gira o verso 180°). Gire a folha até o texto vermelho ficar certo e leia os números normalmente.", tag: "aviso");
        raiz.Controls.Add(_notaCurta);
        _status = Texto("", tag: "secundario", topo: 6);
        raiz.Controls.Add(_status);

        var botoes = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 14, 0, 0) };
        var btnSalvar = new Botao { Text = "Salvar", Width = 130, Height = 42, Estilo = EstiloBotao.Primario };
        var btnZerar = new Botao { Text = "Zerar", Width = 100, Height = 42 };
        var btnFechar = new Botao { Text = "Fechar", Width = 100, Height = 42, Estilo = EstiloBotao.Fantasma };
        btnSalvar.Click += (_, _) => Salvar();
        btnZerar.Click += (_, _) => { _numX.Value = _numY.Value = 0; };
        btnFechar.Click += (_, _) => Close();
        botoes.Controls.AddRange([btnSalvar, btnZerar, btnFechar]);
        raiz.Controls.Add(botoes);
        Controls.Add(raiz);

        _segUniao.Escolheu += (_, _) => CarregarValores();
        CarregarValores();
        Tema.Escalar(this);
        Tema.Aplicar(this);
    }

    private static NumericUpDown Numero() => new()
    {
        Minimum = -10, Maximum = 10, DecimalPlaces = 2, Increment = 0.25m, Width = 84, Margin = new Padding(0, 3, 4, 0),
    };

    private void CarregarValores()
    {
        _notaCurta.Visible = Uniao == UniaoMargem.Curta;
        if (_config.AjustesVerso.TryGetValue(ConfigApp.ChaveVerso(_impressora, Uniao), out var a))
        {
            _numX.Value = Math.Clamp((decimal)Math.Round(a.XMm, 2), _numX.Minimum, _numX.Maximum);
            _numY.Value = Math.Clamp((decimal)Math.Round(a.YMm, 2), _numY.Minimum, _numY.Maximum);
            _status.Text = $"Valor salvo para este modo: X {a.XMm:+0.##;−0.##;0} mm · Y {a.YMm:+0.##;−0.##;0} mm.";
        }
        else if (ConfigApp.VersoPadrao(_impressora, Uniao) is { } p)
        {
            _numX.Value = (decimal)p.XMm;
            _numY.Value = (decimal)p.YMm;
            _status.Text = "Valores padrão da L3250 (medidos na loja). Se o verso ainda sair torto nesta impressora, calibre e salve.";
        }
        else
        {
            _numX.Value = _numY.Value = 0;
            _status.Text = "Este modo ainda não foi calibrado nesta impressora.";
            // Mesma impressora, mesmo jeito de virar a folha: na margem curta o driver gira o verso 180°,
            // então o número costuma ser o da outra margem com o sinal trocado. Só uma dica para conferir.
            var outra = Uniao == UniaoMargem.Curta ? UniaoMargem.Longa : UniaoMargem.Curta;
            if (_config.AjustesVerso.TryGetValue(ConfigApp.ChaveVerso(_impressora, outra), out var o))
                _status.Text += $"\nDica: costuma dar perto de X {-o.XMm:+0.##;−0.##;0} · Y {-o.YMm:+0.##;−0.##;0} " +
                                $"(o da {(outra == UniaoMargem.Longa ? "margem longa" : "margem curta")} com o sinal trocado). Confira na folha.";
        }
    }

    private void ImprimirFolha()
    {
        Cursor = Cursors.WaitCursor;
        try { FolhaCalibracao.Imprimir(_impressora, Uniao, _devmode()); }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Não foi possível imprimir:\n\n" + ex.Message, "FotoPrint", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally { Cursor = Cursors.Default; }
    }

    private void Salvar()
    {
        _config.AjustesVerso[ConfigApp.ChaveVerso(_impressora, Uniao)] = new AjusteVerso((double)_numX.Value, (double)_numY.Value);
        _salvar();
        CarregarValores();
        DialogResult = DialogResult.OK;
        MessageBox.Show(this, $"Calibração salva para {_impressora} ({(Uniao == UniaoMargem.Longa ? "margem longa" : "margem curta")}).\n" +
            "O verso dos trabalhos de frente e verso já sai corrigido.", "FotoPrint", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }
}
