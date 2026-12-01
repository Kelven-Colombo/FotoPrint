using FotoPrint.Core;

namespace FotoPrint.App;

/// <summary>Item de ComboBox com valor e texto.</summary>
sealed record Opcao<T>(T Valor, string Texto)
{
    public override string ToString() => Texto;
}

/// <summary>Janela para criar, duplicar, editar e excluir presets e papéis, e exportar/importar.</summary>
sealed class EditorPresetsForm : Form
{
    private readonly List<Preset> _presets;
    private readonly List<Papel> _papeis;
    private readonly Armazenamento _arm;
    private readonly Func<Papel, Margens> _margens;

    /// <summary>True se algo foi salvo (a tela principal recarrega os cards).</summary>
    public bool Alterado { get; private set; }

    private bool _carregando;

    // Abas
    private Botao _abaPresets = null!, _abaPapeis = null!;
    private Control _painelPresets = null!, _painelPapeis = null!;

    // Presets
    private ListaTema _lista = null!;
    private Botao _btnNovo = null!, _btnDuplicar = null!, _btnExcluir = null!, _btnSalvar = null!;
    private TextBox _txtNome = null!;
    // "Espaço entre fotos" fica na tela principal e vale para todos os presets.
    // "Foto no quadro" e "Margem de segurança" são do preset (a tela principal carrega ao selecionar).
    private ComboBox _cmbCategoria = null!, _cmbFormato = null!, _cmbOrientacao = null!, _cmbPapel = null!, _cmbEncaixe = null!;
    private NumericUpDown _numLargura = null!, _numAltura = null!, _numMargem = null!;
    private Interruptor _swLinha = null!, _swGirar = null!;
    private Label _avisoFabrica = null!, _lblErro = null!, _lblContagem = null!;
    private PreviewPagina _preview = null!;
    private Preset? _selecionado;
    private bool _sujo;
    private int _indiceAnterior = -1;

    // Papéis
    private ListaTema _listaPapeis = null!;
    private Botao _btnNovoPapel = null!, _btnExcluirPapel = null!, _btnSalvarPapel = null!;
    private TextBox _txtNomePapel = null!;
    private NumericUpDown _numLargPapel = null!, _numAltPapel = null!;
    private Label _avisoPapelFixo = null!, _lblErroPapel = null!;
    private Papel? _papelSel;
    private bool _sujoPapel;
    private int _indicePapelAnterior = -1;

    public EditorPresetsForm(List<Preset> presets, List<Papel> papeis, Armazenamento arm, Func<Papel, Margens> margens)
    {
        _presets = presets;
        _papeis = papeis;
        _arm = arm;
        _margens = margens;

        Text = "Gerenciar presets — FotoPrint";
        Font = Tema.Fonte(10);
        Size = new Size(1220, 728);
        MinimumSize = new Size(1000, 620);
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        MinimizeBox = false;

        var raiz = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1, Margin = Padding.Empty };
        raiz.RowStyles.Add(new RowStyle(SizeType.Absolute, 64));
        raiz.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var abas = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(16, 12, 0, 0), Margin = Padding.Empty, Tag = "barra" };
        _abaPresets = new Botao { Text = "Presets", Width = 120 };
        _abaPapeis = new Botao { Text = "Papéis", Width = 120 };
        abas.Controls.AddRange([_abaPresets, _abaPapeis]);

        _painelPresets = MontarPainelPresets();
        _painelPapeis = MontarPainelPapeis();
        var conteudo = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16) };
        conteudo.Controls.Add(_painelPresets);
        conteudo.Controls.Add(_painelPapeis);

        raiz.Controls.Add(abas, 0, 0);
        raiz.Controls.Add(conteudo, 0, 1);
        Controls.Add(raiz);

        _abaPresets.Click += (_, _) => MostrarAba(presets: true);
        _abaPapeis.Click += (_, _) => MostrarAba(presets: false);

        PreencherListaPresets();
        PreencherListaPapeis();
        RecarregarCombos();
        MostrarAba(presets: true);

        Tema.Escalar(this);
        Tema.Aplicar(this);

        Shown += (_, _) =>
        {
            var primeiroPersonalizado = _presets.FirstOrDefault(p => !p.Protegido);
            SelecionarNaLista(primeiroPersonalizado ?? _presets.FirstOrDefault());
            SelecionarPapelNaLista(_papeis.FirstOrDefault());
        };
        FormClosing += (_, e) =>
        {
            if (!ConfirmarDescarte() || !ConfirmarDescartePapel()) e.Cancel = true;
        };
    }

    private void MostrarAba(bool presets)
    {
        _painelPresets.Visible = presets;
        _painelPapeis.Visible = !presets;
        _abaPresets.Estilo = presets ? EstiloBotao.Ligado : EstiloBotao.Secundario;
        _abaPapeis.Estilo = presets ? EstiloBotao.Secundario : EstiloBotao.Ligado;
        if (presets) { RecarregarCombos(); AtualizarPrevia(); }
    }

    // ======================================================================
    // Montagem da tela
    // ======================================================================

    private Control MontarPainelPresets()
    {
        var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Margin = Padding.Empty };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 316));
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 320));
        t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        // --- Lista ---
        var colLista = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 12, 0), Padding = new Padding(1, 10, 1, 10), Tag = "superficie" };
        _lista = new ListaTema { Dock = DockStyle.Fill, Formatar = FormatarPreset };
        var botoesLista = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 104, Padding = new Padding(10, 8, 4, 4) };
        _btnNovo = new Botao { Text = "+ Novo", Width = 88 };
        _btnDuplicar = new Botao { Text = "Duplicar", Width = 88 };
        _btnExcluir = new Botao { Text = "Excluir", Width = 82, CorTexto = p => p.Perigo };
        var btnExportar = new Botao { Text = "Exportar…", Width = 136 };
        var btnImportar = new Botao { Text = "Importar…", Width = 136 };
        botoesLista.Controls.AddRange([_btnNovo, _btnDuplicar, _btnExcluir, btnExportar, btnImportar]);
        colLista.Controls.Add(_lista);
        colLista.Controls.Add(botoesLista);

        // --- Formulário ---
        var colForm = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 12, 0), Padding = new Padding(18, 14, 18, 14), Tag = "superficie" };
        var campos = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2 };
        campos.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
        campos.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        _txtNome = new TextBox();
        _cmbCategoria = new ComboBox { DropDownStyle = ComboBoxStyle.DropDown };
        _numLargura = NumeroCm(0.5m, 100m, 0.5m);
        _numAltura = NumeroCm(0.5m, 100m, 0.5m);
        _cmbFormato = Combo(new Opcao<Formato>(Formato.Retangulo, "Retângulo"), new Opcao<Formato>(Formato.Circulo, "Círculo (molde redondo)"));
        _cmbEncaixe = Combo(
            new Opcao<Encaixe>(Encaixe.Preencher, "Cortar para preencher a peça"),
            new Opcao<Encaixe>(Encaixe.Ajustar, "Imagem inteira (sem cortes)"));
        _numMargem = NumeroCm(0.1m, 5m, 0.1m);
        _cmbOrientacao = Combo(
            new Opcao<Orientacao>(Orientacao.Automatica, "Automática (a que cabe mais)"),
            new Opcao<Orientacao>(Orientacao.Retrato, "Peça em pé"),
            new Opcao<Orientacao>(Orientacao.Paisagem, "Peça deitada"));
        _cmbPapel = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        _swLinha = new Interruptor { Text = "Linha de corte em volta de cada peça" };
        _swGirar = new Interruptor { Text = "Girar a foto para encaixar na peça" };

        Campo(campos, "Nome", _txtNome);
        Campo(campos, "Categoria", _cmbCategoria);
        Campo(campos, "Largura (cm)", _numLargura);
        Campo(campos, "Altura (cm)", _numAltura);
        Campo(campos, "Formato", _cmbFormato);
        Campo(campos, "Orientação", _cmbOrientacao);
        Campo(campos, "Foto no quadro", _cmbEncaixe);
        Campo(campos, "Margem de seg. (cm)", _numMargem);
        Campo(campos, "Papel", _cmbPapel);
        LinhaInteira(campos, _swLinha);
        LinhaInteira(campos, _swGirar);

        _avisoFabrica = new Label
        {
            Text = "🔒 Preset de fábrica: não pode ser alterado. Use \"Duplicar\" para criar uma cópia editável.",
            Dock = DockStyle.Top,
            Height = 50,
            Tag = "aviso",
            Padding = new Padding(8, 4, 8, 4),
            TextAlign = ContentAlignment.MiddleLeft,
        };
        var rodapeForm = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        _lblErro = new Label { AutoSize = true, MaximumSize = new Size(420, 0), Tag = "perigo", Margin = new Padding(0, 0, 0, 6) };
        _btnSalvar = new Botao { Text = "Salvar", Estilo = EstiloBotao.Primario, Width = 150, Height = 46, Font = Tema.Fonte(10.5f, FontStyle.Bold) };
        rodapeForm.Controls.AddRange([_lblErro, _btnSalvar]);
        colForm.Controls.Add(campos);
        colForm.Controls.Add(_avisoFabrica);
        colForm.Controls.Add(rodapeForm);

        // --- Prévia ---
        var colPrev = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12), Tag = "superficie", Margin = Padding.Empty };
        var tituloPrev = new Label { Text = "Prévia da folha", Dock = DockStyle.Top, Height = 26, Font = Tema.Fonte(10.5f, FontStyle.Bold) };
        _preview = new PreviewPagina { Dock = DockStyle.Fill };
        _lblContagem = new Label { Dock = DockStyle.Bottom, Height = 34, TextAlign = ContentAlignment.MiddleCenter, Font = Tema.Fonte(11, FontStyle.Bold) };
        colPrev.Controls.Add(_preview);
        colPrev.Controls.Add(_lblContagem);
        colPrev.Controls.Add(tituloPrev);

        t.Controls.Add(colLista, 0, 0);
        t.Controls.Add(colForm, 1, 0);
        t.Controls.Add(colPrev, 2, 0);

        // --- Eventos ---
        _lista.SelectedIndexChanged += (_, _) =>
        {
            if (_carregando || _lista.SelectedIndex == _indiceAnterior) return;
            if (!ConfirmarDescarte())
            {
                _carregando = true;
                _lista.SelectedIndex = _indiceAnterior;
                _carregando = false;
                return;
            }
            CarregarSelecionado();
        };
        _btnNovo.Click += (_, _) => NovoPreset();
        _btnDuplicar.Click += (_, _) => DuplicarPreset();
        _btnExcluir.Click += (_, _) => ExcluirPreset();
        _btnSalvar.Click += (_, _) => Salvar();
        btnExportar.Click += (_, _) => Exportar();
        btnImportar.Click += (_, _) => Importar();

        _txtNome.TextChanged += (_, _) => MarcarAlterado();
        _cmbCategoria.TextChanged += (_, _) => MarcarAlterado();
        _cmbEncaixe.SelectedIndexChanged += (_, _) => MarcarAlterado();
        foreach (var n in new[] { _numLargura, _numAltura, _numMargem })
        {
            n.ValueChanged += (_, _) => MarcarAlterado();
            // Enquanto digita (antes de sair do campo) só libera o Salvar; a prévia atualiza ao sair.
            n.TextChanged += (_, _) =>
            {
                if (_carregando || _selecionado is not { Protegido: false }) return;
                _sujo = true;
                AtualizarBotoes();
            };
        }
        foreach (var c in new[] { _cmbFormato, _cmbOrientacao, _cmbPapel }) c.SelectedIndexChanged += (_, _) => MarcarAlterado();
        _swLinha.CheckedChanged += (_, _) => MarcarAlterado();
        _swGirar.CheckedChanged += (_, _) => MarcarAlterado();

        return t;
    }

    private Control MontarPainelPapeis()
    {
        var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 316));
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var colLista = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 12, 0), Padding = new Padding(1, 10, 1, 10), Tag = "superficie" };
        _listaPapeis = new ListaTema
        {
            Dock = DockStyle.Fill,
            Formatar = o =>
            {
                var p = (Papel)o;
                return (p.Nome, Medidas.FormatarTamanhoCm(p.LarguraMm, p.AlturaMm), Catalogo.EhPapelFixo(p) ? "🔒 padrão" : null);
            },
        };
        var botoes = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 60, Padding = new Padding(10, 8, 4, 4) };
        _btnNovoPapel = new Botao { Text = "+ Novo", Width = 90 };
        _btnExcluirPapel = new Botao { Text = "Excluir", Width = 90, CorTexto = p => p.Perigo };
        botoes.Controls.AddRange([_btnNovoPapel, _btnExcluirPapel]);
        colLista.Controls.Add(_listaPapeis);
        colLista.Controls.Add(botoes);

        var colForm = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Padding = new Padding(18, 14, 18, 14),
            Margin = Padding.Empty,
            Tag = "superficie",
        };
        var campos = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Width = 470 };
        campos.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
        campos.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 300));
        _txtNomePapel = new TextBox();
        _numLargPapel = NumeroCm(1m, 100m, 0.5m);
        _numAltPapel = NumeroCm(1m, 100m, 0.5m);
        Campo(campos, "Nome", _txtNomePapel);
        Campo(campos, "Largura (cm)", _numLargPapel);
        Campo(campos, "Altura (cm)", _numAltPapel);
        _avisoPapelFixo = new Label
        {
            Text = "🔒 O A4 é o papel padrão e não pode ser alterado.",
            AutoSize = true,
            Tag = "aviso",
            Padding = new Padding(8, 4, 8, 4),
            Margin = new Padding(0, 0, 0, 10),
        };
        var dica = new Label
        {
            Text = "O papel é sempre guardado em pé (largura menor que a altura). " +
                   "As peças são giradas sozinhas para caber o máximo possível.",
            AutoSize = true,
            MaximumSize = new Size(460, 0),
            Tag = "secundario",
            Margin = new Padding(0, 6, 0, 12),
        };
        _lblErroPapel = new Label { AutoSize = true, MaximumSize = new Size(460, 0), Tag = "perigo", Margin = new Padding(0, 0, 0, 6) };
        _btnSalvarPapel = new Botao { Text = "Salvar", Estilo = EstiloBotao.Primario, Width = 150, Height = 46, Font = Tema.Fonte(10.5f, FontStyle.Bold) };
        colForm.Controls.AddRange([_avisoPapelFixo, campos, dica, _lblErroPapel, _btnSalvarPapel]);

        t.Controls.Add(colLista, 0, 0);
        t.Controls.Add(colForm, 1, 0);

        _listaPapeis.SelectedIndexChanged += (_, _) =>
        {
            if (_carregando || _listaPapeis.SelectedIndex == _indicePapelAnterior) return;
            if (!ConfirmarDescartePapel())
            {
                _carregando = true;
                _listaPapeis.SelectedIndex = _indicePapelAnterior;
                _carregando = false;
                return;
            }
            CarregarPapelSelecionado();
        };
        _btnNovoPapel.Click += (_, _) => NovoPapel();
        _btnExcluirPapel.Click += (_, _) => ExcluirPapel();
        _btnSalvarPapel.Click += (_, _) => SalvarPapel();
        _txtNomePapel.TextChanged += (_, _) => MarcarPapelAlterado();
        _numLargPapel.ValueChanged += (_, _) => MarcarPapelAlterado();
        _numAltPapel.ValueChanged += (_, _) => MarcarPapelAlterado();
        _numLargPapel.TextChanged += (_, _) => MarcarPapelAlterado();
        _numAltPapel.TextChanged += (_, _) => MarcarPapelAlterado();

        return t;
    }

    private static NumericUpDown NumeroCm(decimal min, decimal max, decimal passo) => new()
    {
        DecimalPlaces = 2,
        Minimum = min,
        Maximum = max,
        Increment = passo,
        Width = 110,
    };

    private static ComboBox Combo<T>(params Opcao<T>[] opcoes)
    {
        var c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        c.Items.AddRange(opcoes);
        return c;
    }

    private static void Campo(TableLayoutPanel t, string rotulo, Control controle)
    {
        int linha = t.RowCount++;
        t.Controls.Add(new Label { Text = rotulo, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 5, 8, 5) }, 0, linha);
        controle.Margin = controle is TextBox or NumericUpDown ? new Padding(0, 1, 0, 1) : new Padding(0, 2, 0, 2); // a moldura soma o resto
        controle.Anchor = controle is NumericUpDown ? AnchorStyles.Left : AnchorStyles.Left | AnchorStyles.Right;
        t.Controls.Add(controle, 1, linha);
        // A lista suspensa informa ao painel a altura antiga dela: a linha tem altura fixa.
        while (t.RowStyles.Count <= linha) t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        if (controle is ComboBox) t.RowStyles[linha] = new RowStyle(SizeType.Absolute, 38);
    }

    private static void LinhaInteira(TableLayoutPanel t, Control controle)
    {
        int linha = t.RowCount++;
        controle.Margin = new Padding(0, 6, 0, 2);
        t.Controls.Add(controle, 0, linha);
        t.SetColumnSpan(controle, 2);
    }

    private static (string, string, string?) FormatarPreset(object o)
    {
        var p = (Preset)o;
        var detalhe = $"{p.Categoria} · {p.DescricaoTamanho}";
        if (p.Formato == Formato.Circulo) detalhe += " · redondo";
        return (p.Nome, detalhe, p.Protegido ? "🔒 fábrica" : null);
    }

    // ======================================================================
    // Presets
    // ======================================================================

    private void PreencherListaPresets()
    {
        _carregando = true;
        _lista.BeginUpdate();
        _lista.Items.Clear();
        foreach (var p in _presets) _lista.Items.Add(p);
        _lista.EndUpdate();
        _indiceAnterior = -1;
        _carregando = false;
    }

    private void RecarregarCombos()
    {
        bool antes = _carregando;
        _carregando = true;

        var categoria = _cmbCategoria.Text;
        _cmbCategoria.Items.Clear();
        _cmbCategoria.Items.AddRange([.. _presets.Select(p => p.Categoria).Where(c => !string.IsNullOrWhiteSpace(c)).Distinct(StringComparer.OrdinalIgnoreCase)]);
        _cmbCategoria.Text = categoria;

        var papel = _cmbPapel.SelectedItem as string;
        _cmbPapel.Items.Clear();
        _cmbPapel.Items.AddRange([.. _papeis.Select(p => p.Nome)]);
        _cmbPapel.SelectedItem = papel != null && _cmbPapel.Items.Contains(papel) ? papel : _selecionado?.Papel;
        if (_cmbPapel.SelectedIndex < 0 && _cmbPapel.Items.Count > 0) _cmbPapel.SelectedIndex = 0;

        _carregando = antes;
    }

    private void SelecionarNaLista(Preset? p)
    {
        if (p == null) return;
        _carregando = true;
        _lista.SelectedItem = p;
        _carregando = false;
        CarregarSelecionado();
    }

    private void CarregarSelecionado()
    {
        _carregando = true;
        _selecionado = _lista.SelectedItem as Preset;
        _indiceAnterior = _lista.SelectedIndex;
        var p = _selecionado;
        if (p != null)
        {
            _txtNome.Text = p.Nome;
            _cmbCategoria.Text = p.Categoria;
            DefinirCm(_numLargura, p.LarguraMm);
            DefinirCm(_numAltura, p.AlturaMm);
            Selecionar(_cmbFormato, p.Formato);
            Selecionar(_cmbOrientacao, p.Orientacao);
            Selecionar(_cmbEncaixe, p.Encaixe);
            DefinirCm(_numMargem, p.MargemSegurancaEfetivaMm);
            var papel = Catalogo.BuscarPapel(p.Papel, _papeis);
            _cmbPapel.SelectedItem = papel.Nome;
            _swLinha.Checked = p.LinhaCorte;
            _swGirar.Checked = p.GirarImagemAuto;
        }

        bool editavel = p is { Protegido: false };
        foreach (Control c in new Control[] { _txtNome, _cmbCategoria, _cmbFormato, _cmbOrientacao, _cmbEncaixe, _numMargem, _cmbPapel, _swLinha, _swGirar })
            c.Enabled = editavel;
        _numLargura.Enabled = _numAltura.Enabled = editavel && p is { UsarAreaUtil: false };
        _avisoFabrica.Visible = p is { Protegido: true };

        _carregando = false;
        _sujo = false;
        _lblErro.Text = "";
        AtualizarPrevia();
        AtualizarBotoes();
    }

    private void MarcarAlterado()
    {
        if (_carregando || _selecionado == null) return;
        _sujo = true;
        _lblErro.Text = "";
        AtualizarPrevia();
        AtualizarBotoes();
    }

    private void AtualizarBotoes()
    {
        bool editavel = _selecionado is { Protegido: false };
        _btnSalvar.Enabled = editavel && _sujo;
        _btnExcluir.Enabled = editavel;
        _btnDuplicar.Enabled = _selecionado != null;
    }

    private void AtualizarPrevia()
    {
        if (_selecionado == null)
        {
            _preview.LayoutFolha = null;
            _preview.Invalidate();
            _lblContagem.Text = "";
            return;
        }
        var p = _selecionado.Protegido ? _selecionado : LerFormulario();
        var papel = Catalogo.BuscarPapel(p.Papel, _papeis);
        var layout = MotorLayout.Calcular(p, papel, _margens(papel), margemSeguranca: true);
        _preview.LayoutFolha = layout;
        _preview.Preset = p;
        _preview.Invalidate();
        _lblContagem.Text = layout.PorFolha switch
        {
            0 => "Não cabe na folha",
            1 => $"1 por folha · {papel.Nome}",
            var n => $"{n} por folha · {papel.Nome}",
        };
        _lblContagem.ForeColor = layout.PorFolha == 0 ? Tema.Atual.Perigo : Tema.Atual.TextoDestaque;
    }

    /// <summary>Cópia do preset selecionado com os valores digitados.</summary>
    private Preset LerFormulario()
    {
        var p = _selecionado!.Clonar();
        p.Nome = _txtNome.Text.Trim();
        p.Categoria = string.IsNullOrWhiteSpace(_cmbCategoria.Text) ? Catalogo.CategoriaPadrao : _cmbCategoria.Text.Trim();
        if (!p.UsarAreaUtil)
        {
            p.LarguraMm = Medidas.CmParaMm((double)_numLargura.Value);
            p.AlturaMm = Medidas.CmParaMm((double)_numAltura.Value);
        }
        p.Formato = Valor<Formato>(_cmbFormato);
        p.Encaixe = Valor<Encaixe>(_cmbEncaixe);
        double margem = Medidas.CmParaMm((double)_numMargem.Value);
        // Igual ao padrão: guarda "sem valor" (se o padrão mudar um dia, o preset acompanha).
        p.MargemSegurancaMm = Math.Abs(margem - Medidas.MargemSegurancaMm) < 0.01 ? null : margem;
        p.Orientacao = Valor<Orientacao>(_cmbOrientacao);
        p.Papel = _cmbPapel.SelectedItem as string ?? Papel.A4.Nome;
        p.LinhaCorte = _swLinha.Checked;
        p.GirarImagemAuto = _swGirar.Checked;
        return p;
    }

    private bool Salvar()
    {
        if (_selecionado == null || _selecionado.Protegido) return true;
        var novo = LerFormulario();
        var erro = Catalogo.ValidarPreset(novo, _presets.Where(p => !ReferenceEquals(p, _selecionado)), _papeis);
        if (erro != null)
        {
            _lblErro.Text = erro;
            return false;
        }
        var anterior = _selecionado.Clonar();
        _selecionado.CopiarDe(novo);
        if (!Gravar(() => _arm.SalvarPresets(_presets)))
        {
            _selecionado.CopiarDe(anterior);
            return false;
        }
        Alterado = true;
        _sujo = false;
        _lista.Invalidate();
        RecarregarCombos();
        AtualizarBotoes();
        return true;
    }

    /// <summary>Pergunta o que fazer com alterações não salvas. False = o usuário cancelou.</summary>
    private bool ConfirmarDescarte()
    {
        if (!_sujo || _selecionado is not { Protegido: false }) return true;
        var r = MessageBox.Show(this, $"Salvar as alterações em \"{_selecionado.Nome}\"?", "FotoPrint",
            MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
        if (r == DialogResult.Cancel) return false;
        if (r == DialogResult.Yes) return Salvar();
        _sujo = false;
        return true;
    }

    private void NovoPreset()
    {
        if (!ConfirmarDescarte()) return;
        AdicionarPreset(Catalogo.NovoPreset(_presets.Select(p => p.Nome)));
    }

    private void DuplicarPreset()
    {
        if (_selecionado == null || !ConfirmarDescarte()) return;
        AdicionarPreset(Catalogo.Duplicar(_selecionado, _presets.Select(p => p.Nome)));
    }

    private void AdicionarPreset(Preset p)
    {
        _presets.Add(p);
        if (!Gravar(() => _arm.SalvarPresets(_presets)))
        {
            _presets.Remove(p);
            return;
        }
        Alterado = true;
        _lista.Items.Add(p);
        SelecionarNaLista(p);
        RecarregarCombos();
        _txtNome.Focus();
        _txtNome.SelectAll();
    }

    private void ExcluirPreset()
    {
        if (_selecionado is not { Protegido: false } p) return;
        if (MessageBox.Show(this, $"Excluir o preset \"{p.Nome}\"?", "FotoPrint",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;

        int indice = _lista.SelectedIndex;
        _presets.Remove(p);
        if (!Gravar(() => _arm.SalvarPresets(_presets)))
        {
            _presets.Insert(Math.Min(indice, _presets.Count), p);
            return;
        }
        Alterado = true;
        _sujo = false;
        _carregando = true;
        _lista.Items.Remove(p);
        _carregando = false;
        _indiceAnterior = -1;
        if (_lista.Items.Count > 0)
            SelecionarNaLista((Preset)_lista.Items[Math.Min(indice, _lista.Items.Count - 1)]);
    }

    private void Exportar()
    {
        if (!ConfirmarDescarte()) return;
        var meus = _presets.Where(p => !p.Protegido).ToList();
        if (meus.Count == 0)
        {
            MessageBox.Show(this, "Ainda não há presets personalizados para exportar.\nOs de fábrica já vêm em todos os PCs.",
                "FotoPrint", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        using var dlg = new SaveFileDialog
        {
            Title = "Exportar presets",
            Filter = "Presets do FotoPrint (*.json)|*.json",
            FileName = "presets-fotoprint.json",
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            Armazenamento.Exportar(dlg.FileName, new PacotePresets
            {
                Presets = meus,
                Papeis = _papeis.Where(p => !Catalogo.EhPapelFixo(p)).ToList(),
            });
            MessageBox.Show(this, $"{meus.Count} preset(s) exportado(s).\n\nNo outro PC, use \"Importar…\" e escolha este arquivo.",
                "FotoPrint", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Não foi possível exportar:\n\n" + ex.Message, "FotoPrint", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void Importar()
    {
        if (!ConfirmarDescarte() || !ConfirmarDescartePapel()) return;
        using var dlg = new OpenFileDialog
        {
            Title = "Importar presets",
            Filter = "Presets do FotoPrint (*.json)|*.json|Todos os arquivos|*.*",
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            var pacote = Armazenamento.Importar(dlg.FileName);
            var r = Catalogo.Mesclar(_presets, _papeis, pacote);
            _arm.SalvarPapeis(_papeis);
            _arm.SalvarPresets(_presets);
            Alterado = true;
            PreencherListaPresets();
            PreencherListaPapeis();
            RecarregarCombos();
            SelecionarNaLista(r.UltimoPreset ?? _selecionado ?? _presets.FirstOrDefault());
            SelecionarPapelNaLista(_papeis.FirstOrDefault());
            MessageBox.Show(this,
                r.Presets == 0 ? "Nenhum preset novo no arquivo." : $"Importado(s): {r.Presets} preset(s) e {r.Papeis} papel(éis).\nNomes repetidos ganham um número no final.",
                "FotoPrint", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Não foi possível importar:\n\n" + ex.Message, "FotoPrint", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    // ======================================================================
    // Papéis
    // ======================================================================

    private void PreencherListaPapeis()
    {
        _carregando = true;
        _listaPapeis.BeginUpdate();
        _listaPapeis.Items.Clear();
        foreach (var p in _papeis) _listaPapeis.Items.Add(p);
        _listaPapeis.EndUpdate();
        _indicePapelAnterior = -1;
        _carregando = false;
    }

    private void SelecionarPapelNaLista(Papel? p)
    {
        if (p == null) return;
        _carregando = true;
        _listaPapeis.SelectedIndex = _papeis.FindIndex(x => ReferenceEquals(x, p));
        _carregando = false;
        CarregarPapelSelecionado();
    }

    private void CarregarPapelSelecionado()
    {
        _carregando = true;
        _papelSel = _listaPapeis.SelectedItem as Papel;
        _indicePapelAnterior = _listaPapeis.SelectedIndex;
        if (_papelSel != null)
        {
            _txtNomePapel.Text = _papelSel.Nome;
            DefinirCm(_numLargPapel, _papelSel.LarguraMm);
            DefinirCm(_numAltPapel, _papelSel.AlturaMm);
        }
        bool editavel = _papelSel != null && !Catalogo.EhPapelFixo(_papelSel);
        _txtNomePapel.Enabled = _numLargPapel.Enabled = _numAltPapel.Enabled = editavel;
        _avisoPapelFixo.Visible = !editavel;
        _btnExcluirPapel.Enabled = editavel;
        _carregando = false;
        _sujoPapel = false;
        _lblErroPapel.Text = "";
        _btnSalvarPapel.Enabled = false;
    }

    private void MarcarPapelAlterado()
    {
        if (_carregando || _papelSel == null) return;
        _sujoPapel = true;
        _lblErroPapel.Text = "";
        _btnSalvarPapel.Enabled = !Catalogo.EhPapelFixo(_papelSel);
    }

    private bool SalvarPapel()
    {
        if (_papelSel == null || Catalogo.EhPapelFixo(_papelSel)) return true;
        var novo = new Papel(_txtNomePapel.Text.Trim(),
            Medidas.CmParaMm((double)_numLargPapel.Value), Medidas.CmParaMm((double)_numAltPapel.Value));
        var atual = _papelSel;
        var erro = Catalogo.ValidarPapel(novo, _papeis.Where(p => !ReferenceEquals(p, atual)));
        if (erro != null)
        {
            _lblErroPapel.Text = erro;
            return false;
        }
        novo = Catalogo.EmRetrato(novo);

        int indice = _papeis.FindIndex(p => ReferenceEquals(p, atual));
        _papeis[indice] = novo;
        // Renomeou: os presets que usavam o nome antigo passam a usar o novo.
        var afetados = _presets.Where(p => Catalogo.MesmoNome(p.Papel, atual.Nome)).ToList();
        foreach (var p in afetados) p.Papel = novo.Nome;

        if (!Gravar(() => { _arm.SalvarPapeis(_papeis); _arm.SalvarPresets(_presets); }))
        {
            _papeis[indice] = atual;
            foreach (var p in afetados) p.Papel = atual.Nome;
            return false;
        }
        Alterado = true;
        _sujoPapel = false;
        _carregando = true;
        _listaPapeis.Items[indice] = novo;
        _carregando = false;
        SelecionarPapelNaLista(novo);
        RecarregarCombos();
        _lista.Invalidate();
        return true;
    }

    private bool ConfirmarDescartePapel()
    {
        if (!_sujoPapel || _papelSel == null || Catalogo.EhPapelFixo(_papelSel)) return true;
        var r = MessageBox.Show(this, $"Salvar as alterações no papel \"{_papelSel.Nome}\"?", "FotoPrint",
            MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
        if (r == DialogResult.Cancel) return false;
        if (r == DialogResult.Yes) return SalvarPapel();
        _sujoPapel = false;
        return true;
    }

    private void NovoPapel()
    {
        if (!ConfirmarDescartePapel()) return;
        var papel = new Papel(Catalogo.NomeLivre("Novo papel", _papeis.Select(p => p.Nome)), 100, 150);
        _papeis.Add(papel);
        if (!Gravar(() => _arm.SalvarPapeis(_papeis)))
        {
            _papeis.Remove(papel);
            return;
        }
        Alterado = true;
        _listaPapeis.Items.Add(papel);
        SelecionarPapelNaLista(papel);
        RecarregarCombos();
        _txtNomePapel.Focus();
        _txtNomePapel.SelectAll();
    }

    private void ExcluirPapel()
    {
        if (_papelSel == null || Catalogo.EhPapelFixo(_papelSel)) return;
        var papel = _papelSel;
        var usados = _presets.Where(p => Catalogo.MesmoNome(p.Papel, papel.Nome)).Select(p => p.Nome).ToList();
        if (usados.Count > 0)
        {
            MessageBox.Show(this,
                $"O papel \"{papel.Nome}\" é usado por:\n\n{string.Join("\n", usados.Take(15))}\n\nMude o papel desses presets antes de excluir.",
                "FotoPrint", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (MessageBox.Show(this, $"Excluir o papel \"{papel.Nome}\"?", "FotoPrint",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;

        int indice = _papeis.FindIndex(p => ReferenceEquals(p, papel));
        _papeis.RemoveAt(indice);
        if (!Gravar(() => _arm.SalvarPapeis(_papeis)))
        {
            _papeis.Insert(indice, papel);
            return;
        }
        Alterado = true;
        _sujoPapel = false;
        _carregando = true;
        _listaPapeis.Items.RemoveAt(indice);
        _carregando = false;
        _indicePapelAnterior = -1;
        SelecionarPapelNaLista(_papeis[Math.Min(indice, _papeis.Count - 1)]);
        RecarregarCombos();
    }

    // ======================================================================
    // Utilitários
    // ======================================================================

    private bool Gravar(Action acao)
    {
        try
        {
            acao();
            return true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Não foi possível salvar:\n\n" + ex.Message, "FotoPrint", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return false;
        }
    }

    private static void DefinirCm(NumericUpDown n, double mm)
    {
        var v = (decimal)Math.Round(Medidas.MmParaCm(mm), 2);
        n.Value = Math.Clamp(v, n.Minimum, n.Maximum);
    }

    private static T Valor<T>(ComboBox c) => c.SelectedItem is Opcao<T> o ? o.Valor : default!;

    private static void Selecionar<T>(ComboBox c, T valor)
    {
        for (int i = 0; i < c.Items.Count; i++)
            if (c.Items[i] is Opcao<T> o && EqualityComparer<T>.Default.Equals(o.Valor, valor))
            {
                c.SelectedIndex = i;
                return;
            }
    }
}
