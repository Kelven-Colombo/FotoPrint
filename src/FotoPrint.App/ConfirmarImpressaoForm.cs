namespace FotoPrint.App;

sealed record ResumoImpressao(List<(string Rotulo, string Valor)> Linhas, List<string> Avisos, bool PodeImprimir = true);

/// <summary>"Confirmar impressão": resumo do trabalho, troca de impressora e atalho para as preferências dela.</summary>
sealed class ConfirmarImpressaoForm : Form
{
    private readonly Func<ResumoImpressao> _obterResumo;
    private readonly TableLayoutPanel _tabela;
    private readonly FlowLayoutPanel _avisos;
    private readonly ComboBox _cmbImpressora;
    private readonly Botao _btnImprimir;
    private readonly Func<string?> _impressoraAtual;
    private readonly Func<bool> _preferenciasAlteradas;
    private readonly Botao _btnPreferencias, _btnPadrao;
    private readonly SeletorFolhas _folhas;
    private bool _podeImprimir = true;
    private readonly PreviaImpressao? _previa;

    /// <summary>Folhas escolhidas (a partir de 0; no frente e verso, folhas de papel), ou null = todas.</summary>
    public List<int>? Folhas => _folhas.Todas ? null : _folhas.Folhas;

    public ConfirmarImpressaoForm(Func<ResumoImpressao> obterResumo, Action<IWin32Window?> abrirPreferencias,
        Action restaurarPadrao, Func<bool> preferenciasAlteradas,
        Func<string[]> impressoras, Func<string> atualizarImpressoras, Func<string?> impressoraAtual, Action<string> trocarImpressora, int totalFolhas = 1,
        PreviaImpressao.Fonte? previa = null)
    {
        _preferenciasAlteradas = preferenciasAlteradas;
        _impressoraAtual = impressoraAtual;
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
        _tabela.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 166));
        _tabela.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 366));
        raiz.Controls.Add(_tabela);

        _avisos = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0, 0, 0, 8) };
        raiz.Controls.Add(_avisos);

        var botoes = new TableLayoutPanel { AutoSize = true, ColumnCount = 3, Width = 560, Margin = new Padding(0, 6, 0, 0) };
        botoes.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 256));
        botoes.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
        botoes.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 174));
        // Preferências (• = alteradas) e ↺ (volta ao padrão do driver): moravam no rodapé da janela.
        var driver = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        var btnPreferencias = _btnPreferencias = new Botao { Text = "⚙  Preferências", Width = 196, Height = 48, Margin = new Padding(0, 0, 4, 0) };
        _btnPadrao = new Botao { Text = "↺", Width = 44, Height = 48, Estilo = EstiloBotao.Fantasma, Font = Tema.Fonte(12), Margin = Padding.Empty };
        var dicas = new ToolTip();
        dicas.SetToolTip(btnPreferencias, "Preferências da impressora (qualidade, tipo de papel, sem margens...)");
        dicas.SetToolTip(_btnPadrao, "Voltar às configurações padrão da impressora");
        driver.Controls.AddRange([btnPreferencias, _btnPadrao]);
        var btnCancelar = new Botao { Text = "Cancelar", Width = 116, Height = 48, DialogResult = DialogResult.Cancel };
        var btnImprimir = _btnImprimir = new Botao
        {
            Text = "🖨  Imprimir",
            Width = 166,
            Height = 48,
            Estilo = EstiloBotao.Primario,
            Font = Tema.Fonte(11.5f, FontStyle.Bold),
            DialogResult = DialogResult.OK,
        };
        botoes.Controls.Add(driver, 0, 0);
        botoes.Controls.Add(btnCancelar, 1, 0);
        botoes.Controls.Add(btnImprimir, 2, 0);
        raiz.Controls.Add(botoes);
        if (previa != null)
        {
            // Ao lado do resumo, a folha como vai sair (pedido da loja: ver antes de gastar papel).
            var lado = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, RowCount = 1, Padding = new Padding(22, 18, 0, 16) };
            lado.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            lado.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            lado.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _previa = new PreviaImpressao(previa) { Dock = DockStyle.Fill, MinimumSize = new Size(400, 540), Margin = Padding.Empty };
            raiz.Padding = new Padding(18, 0, 22, 0);
            lado.Controls.Add(_previa, 0, 0);
            lado.Controls.Add(raiz, 1, 0);
            Controls.Add(lado);
        }
        else Controls.Add(raiz);

        AcceptButton = btnImprimir;
        CancelButton = btnCancelar;
        btnPreferencias.Click += (_, _) =>
        {
            abrirPreferencias(this);
            Preencher(); // margens/papel podem ter mudado
        };
        _btnPadrao.Click += (_, _) =>
        {
            restaurarPadrao();
            Preencher();
        };
        Shown += (_, _) => btnImprimir.Focus();

        Tema.Escalar(this);

        // A impressora é a 1ª linha (altura fixa: a lista suspensa informa ao painel a altura antiga dela).
        _cmbImpressora = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = Tema.E(312), Margin = Tema.E(new Padding(0, 4, 4, 4)) };
        // Ler de novo do Windows: ao abrir a lista e no ⟳ (impressora instalada com esta janela aberta).
        string LerDeNovo()
        {
            var antes = _impressoraAtual();
            string texto = atualizarImpressoras();
            var nomes = impressoras();
            if (!nomes.SequenceEqual(_cmbImpressora.Items.Cast<string>()))
            {
                _cmbImpressora.Items.Clear();
                _cmbImpressora.Items.AddRange(nomes);
            }
            _cmbImpressora.SelectedItem = _impressoraAtual();
            if (antes != _impressoraAtual()) Atualizar(); // a escolhida saiu do Windows
            return texto;
        }
        _cmbImpressora.Items.AddRange(impressoras());
        _cmbImpressora.SelectedItem = impressoraAtual();
        _cmbImpressora.DropDown += (_, _) => LerDeNovo();
        var btnAtualizar = new Botao { Text = "⟳", Width = Tema.E(40), Height = Tema.E(34), Margin = Tema.E(new Padding(0, 2, 0, 0)), AccessibleName = "Atualizar a lista de impressoras" };
        dicas.SetToolTip(btnAtualizar, "Atualizar a lista de impressoras");
        var resposta = new ToolTip();
        btnAtualizar.Click += (_, _) => resposta.Show(LerDeNovo(), btnAtualizar, 0, btnAtualizar.Height + Tema.E(4), 3500);
        Disposed += (_, _) => { dicas.Dispose(); resposta.Dispose(); };
        var linhaImpressora = new FlowLayoutPanel { Size = new Size(Tema.E(364), Tema.E(44)), WrapContents = false, Margin = Padding.Empty };
        linhaImpressora.Controls.AddRange([_cmbImpressora, btnAtualizar]);
        _cmbImpressora.SelectionChangeCommitted += (_, _) =>
        {
            if (_cmbImpressora.SelectedItem is not string nome || nome == _impressoraAtual()) return;
            Cursor = Cursors.WaitCursor; // ler as margens no driver pode levar 1 s
            try { trocarImpressora(nome); }
            finally { Cursor = Cursors.Default; }
            Atualizar();
        };
        // Escolheu: Enter imprime e a rodinha do mouse não troca a impressora sem querer.
        _cmbImpressora.DropDownClosed += (_, _) => BeginInvoke(() => { if (btnImprimir.Enabled) btnImprimir.Focus(); });
        _tabela.RowStyles.Add(new RowStyle(SizeType.Absolute, Tema.E(44)));
        _tabela.RowCount = 1;
        _tabela.Controls.Add(new Label { Text = "Impressora", AutoSize = true, Tag = "secundario", Margin = Tema.E(new Padding(0, 11, 8, 6)) }, 0, 0);
        _tabela.Controls.Add(linhaImpressora, 1, 0);
        // Quais folhas (como no Canva): vazio = todas; "1-3, 5" = só essas.
        _folhas = new SeletorFolhas(Tema.E(200)) { Total = totalFolhas };
        _folhas.Mudou += (_, _) =>
        {
            btnImprimir.Enabled = _podeImprimir && _folhas.Valido;
            if (_previa != null && _folhas.Valido) _previa.Folhas = Folhas;
        };
        _tabela.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _tabela.RowCount = 2;
        _tabela.Controls.Add(new Label { Text = "Quais folhas", AutoSize = true, Tag = "secundario", Margin = Tema.E(new Padding(0, 11, 8, 6)) }, 0, 1);
        _tabela.Controls.Add(_folhas, 1, 1);
        Preencher();
    }

    /// <summary>Lê o resumo de novo (trocou a impressora ou as margens dela mudaram).</summary>
    public void Atualizar()
    {
        if (!IsDisposed) Preencher();
    }

    private void Preencher()
    {
        var resumo = _obterResumo();
        SuspendLayout();

        _cmbImpressora.SelectedItem = _impressoraAtual();
        foreach (var c in _tabela.Controls.Cast<Control>().Where(c => _tabela.GetRow(c) > 1).ToList()) c.Dispose();
        _tabela.RowCount = 2;
        foreach (var (rotulo, valor) in resumo.Linhas)
        {
            int linha = _tabela.RowCount++;
            if (_tabela.RowStyles.Count <= linha) _tabela.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _tabela.Controls.Add(new Label { Text = rotulo, AutoSize = true, Tag = "secundario", Margin = Tema.E(new Padding(0, 6, 8, 6)) }, 0, linha);
            _tabela.Controls.Add(new Label
            {
                Text = valor,
                AutoSize = true,
                MaximumSize = new Size(Tema.E(360), 0),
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

        _podeImprimir = resumo.PodeImprimir;
        _btnImprimir.Enabled = resumo.PodeImprimir && _folhas.Valido;
        bool alteradas = _preferenciasAlteradas();
        _btnPreferencias.Text = alteradas ? "⚙  Preferências •" : "⚙  Preferências";
        _btnPadrao.Enabled = alteradas;
        _btnPreferencias.Enabled = _impressoraAtual() != null;
        ResumeLayout();
        _previa?.Redesenhar();
        Tema.Aplicar(this);
    }
}
