namespace FotoPrint.App;

sealed record ResumoImpressao(List<(string Rotulo, string Valor)> Linhas, List<string> Avisos);

/// <summary>"Confirmar impressão": resumo do trabalho + atalho para as preferências da impressora.</summary>
sealed class ConfirmarImpressaoForm : Form
{
    private readonly Func<ResumoImpressao> _obterResumo;
    private readonly TableLayoutPanel _tabela;
    private readonly FlowLayoutPanel _avisos;

    public ConfirmarImpressaoForm(Func<ResumoImpressao> obterResumo, Action<IWin32Window?> abrirPreferencias)
    {
        _obterResumo = obterResumo;
        Text = "Confirmar impressão — FotoPrint";
        Font = Tema.Fonte(10);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        MinimizeBox = false;
        MaximizeBox = false;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;

        var raiz = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Padding = new Padding(22, 18, 22, 16),
        };
        raiz.Controls.Add(new Label { Text = "Confirmar impressão", AutoSize = true, Font = Tema.Fonte(14, FontStyle.Bold), Margin = new Padding(0, 0, 0, 12) });

        _tabela = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Tag = "superficie", Padding = new Padding(14, 10, 14, 10), Margin = new Padding(0, 0, 0, 10) };
        _tabela.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
        _tabela.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 382));
        raiz.Controls.Add(_tabela);

        _avisos = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0, 0, 0, 8) };
        raiz.Controls.Add(_avisos);

        var botoes = new TableLayoutPanel { AutoSize = true, ColumnCount = 3, Width = 560, Margin = new Padding(0, 6, 0, 0) };
        botoes.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 256));
        botoes.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
        botoes.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 174));
        var btnPreferencias = new Botao { Text = "Preferências da impressora", Width = 236, Height = 48 };
        var btnCancelar = new Botao { Text = "Cancelar", Width = 116, Height = 48, DialogResult = DialogResult.Cancel };
        var btnImprimir = new Botao
        {
            Text = "🖨  Imprimir",
            Width = 166,
            Height = 48,
            Estilo = EstiloBotao.Primario,
            Font = Tema.Fonte(11.5f, FontStyle.Bold),
            DialogResult = DialogResult.OK,
        };
        botoes.Controls.Add(btnPreferencias, 0, 0);
        botoes.Controls.Add(btnCancelar, 1, 0);
        botoes.Controls.Add(btnImprimir, 2, 0);
        raiz.Controls.Add(botoes);
        Controls.Add(raiz);

        AcceptButton = btnImprimir;
        CancelButton = btnCancelar;
        btnPreferencias.Click += (_, _) =>
        {
            abrirPreferencias(this);
            Preencher(); // margens/papel podem ter mudado
        };
        Shown += (_, _) => btnImprimir.Focus();

        Tema.Escalar(this);
        Preencher();
    }

    private void Preencher()
    {
        var resumo = _obterResumo();
        SuspendLayout();

        _tabela.Controls.Clear();
        _tabela.RowCount = 0;
        foreach (var (rotulo, valor) in resumo.Linhas)
        {
            int linha = _tabela.RowCount++;
            _tabela.Controls.Add(new Label { Text = rotulo, AutoSize = true, Tag = "secundario", Margin = Tema.E(new Padding(0, 6, 8, 6)) }, 0, linha);
            _tabela.Controls.Add(new Label
            {
                Text = valor,
                AutoSize = true,
                MaximumSize = new Size(Tema.E(376), 0),
                Font = Tema.Fonte(10, FontStyle.Bold),
                Margin = Tema.E(new Padding(0, 6, 0, 6)),
            }, 1, linha);
        }

        _avisos.Controls.Clear();
        foreach (var aviso in resumo.Avisos)
            _avisos.Controls.Add(new Label
            {
                Text = "⚠ " + aviso,
                AutoSize = true,
                MaximumSize = new Size(Tema.E(540), 0),
                Tag = "aviso",
                Padding = Tema.E(new Padding(10, 6, 10, 6)),
                Margin = Tema.E(new Padding(0, 0, 0, 6)),
            });

        ResumeLayout();
        Tema.Aplicar(this);
    }
}
