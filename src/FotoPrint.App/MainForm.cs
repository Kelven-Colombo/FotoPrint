using FotoPrint.Core;

namespace FotoPrint.App;

sealed class MainForm : Form
{
    private const decimal EspacoPadraoCm = 0.2m;

    private readonly Armazenamento _arm = new(Armazenamento.PastaPadrao);
    private readonly ConfigApp _config;
    private readonly List<Preset> _presets = [];   // fábrica + personalizados
    private readonly List<Papel> _papeis = [];     // A4 + personalizados
    private readonly List<ItemImagem> _itens = [];
    private readonly List<CardPreset> _cards = [];
    private readonly Dictionary<(string, double, double, string?), Margens> _cacheMargens = [];

    private Preset _presetAtual = null!;
    private Preset _presetEfetivo = null!;  // preset + opções da tela (cortar, espaço)
    private LayoutPagina _layout = null!;
    private List<List<ItemImagem>> _paginas = [];
    private int _paginaAtual;
    private bool _carregando = true;

    private readonly FlowLayoutPanel _listaImagens;
    private readonly RolagemFina _rolagemLista;
    private readonly Label _resumoLista;
    private readonly PreviewPagina _preview;
    private readonly Label _rotuloPagina;
    private readonly Botao _btnAnterior, _btnProxima, _btnImprimir, _btnTema;
    private Botao _btnNovaFolha = null!, _btnDuplicarFolha = null!;
    private FlowLayoutPanel _painelPresets = null!;
    private readonly ComboBox _cmbImpressora;
    private Interruptor _swCortar = null!, _swEspaco = null!, _swMargem = null!, _swContorno = null!;
    private NumericUpDown _numEspaco = null!, _numMargem = null!;
    private Label _dicaCortar = null!, _infoMargem = null!, _avisoMargem = null!;
    private readonly NumericUpDown _multiplicador;
    private readonly ToolTip _dicaTema;

    // Lateral da aba Fotos: opções (abre e fecha) e tamanho (Prontos | Medida | Quantidade)
    private CabecalhoSecao _secaoOpcoes = null!;
    private FlowLayoutPanel _opcoesFotos = null!, _painelLivre = null!;
    private Interruptor _swJuntar = null!;
    private Control _grupoFolhas = null!, _linhaJuntar = null!;
    private Segmentado _segModo = null!, _segTamanho = null!, _segFormatoLivre = null!, _segPoster = null!, _segVisao = null!;
    private Control _grupoMedida = null!, _grupoQuantidade = null!;
    private NumericUpDown _numLivreLargura = null!, _numLivreAltura = null!, _numLivreQtd = null!;
    private Label _infoLivre = null!, _dicaQtd = null!;
    private Botao _btnSalvarLivre = null!, _btnAlturaFoto = null!;

    // Zoom, edição da página e linhas até a borda
    private readonly Interruptor _swMoverFoto, _swEditar;
    private Interruptor _swLinhasBorda = null!;
    private readonly Botao _btnAcaoEdicao, _btnDesfazer, _btnRefazer, _btnAlinhar;
    private readonly ContextMenuStrip _menuAlinhar;

    // ---------------- Pôster ----------------
    private bool _modoPoster;
    private bool _visaoGeral = true;
    private readonly Control _conteudoFotos, _conteudoPoster;
    private FlowLayoutPanel _painelPresetsPoster = null!;
    private readonly List<CardPoster> _cardsPoster = [];
    private NumericUpDown _numColunas = null!, _numLinhas = null!, _numLarguraFinal = null!;
    private Interruptor _swPosterCortar = null!, _swEmendas = null!;
    private Label _infoPoster = null!, _dicaAlturaPoster = null!, _dicaCortarPoster = null!;
    private Control _grupoPorFolhas = null!, _grupoPorTamanho = null!;
    /// <summary>False = o usuário escolhe quantas folhas; true = escolhe a largura da foto em cm.</summary>
    private bool _posterPorTamanho;
    private readonly List<(ItemImagem Item, PlanoPoster Plano, FolhaPoster Folha)> _folhasPoster = [];

    // ---------------- Lateral direita ----------------

    private static NumericUpDown Numero(decimal min, decimal max, decimal valor, decimal passo, int casas, int largura = 72) => new()
    {
        Minimum = min, Maximum = max, Value = valor, Increment = passo, DecimalPlaces = casas, Width = largura,
        Margin = new Padding(4, 2, 4, 2),
    };

    private static Label Texto(string t, int largura = 0) => new()
    {
        Text = t, AutoSize = largura == 0, Width = largura, Height = 26, TextAlign = ContentAlignment.MiddleLeft,
        Margin = new Padding(0, 8, 0, 0),
    };

    private static FlowLayoutPanel Linha(params Control[] c)
    {
        var f = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 3, 0, 0) };
        f.Controls.AddRange(c);
        return f;
    }

    private static Label DicaBloco() => new()
    {
        AutoSize = true, MaximumSize = new Size(330, 0), Tag = "secundario", Font = Tema.Fonte(9),
        Margin = new Padding(0, 2, 0, 4),
    };

    /// <summary>Bloco com fundo de "cartão" (superfície), em coluna.</summary>
    private static FlowLayoutPanel Bloco(Padding? padding = null) => new()
    {
        AutoSize = true,
        AutoSizeMode = AutoSizeMode.GrowAndShrink,
        FlowDirection = FlowDirection.TopDown,
        WrapContents = false,
        Padding = padding ?? new Padding(16, 12, 16, 16),
        Tag = "superficie",
    };

    /// <summary>Painel de cards em duas colunas (tamanhos prontos e atalhos de pôster).</summary>
    private static FlowLayoutPanel GradeCards() => new PainelDeCards
    {
        AutoSize = true,
        AutoSizeMode = AutoSizeMode.GrowAndShrink,
        FlowDirection = FlowDirection.LeftToRight,
        WrapContents = true,
        Padding = Padding.Empty,
        Margin = new Padding(0, 0, 0, 8),
    };

    /// <summary>
    /// Aba Fotos: "Opções da impressão" (abre e fecha) e o tamanho, escolhido do mesmo jeito que no pôster:
    /// <b>Prontos</b> (cards), <b>Medida</b> (digitar a medida em cm) ou <b>Quantidade</b> (quantas por folha).
    /// </summary>
    private Control MontarPainelFotos()
    {
        // --- Opções da impressão ---
        _secaoOpcoes = new CabecalhoSecao { Text = "Opções da impressão", Tag = "superficie", Margin = Padding.Empty };
        _opcoesFotos = Bloco(new Padding(16, 0, 14, 14));
        _opcoesFotos.Margin = new Padding(0, 0, 0, 10);
        _opcoesFotos.Tag = "superficie-baixo"; // continua o cartão do cabeçalho
        var dicas = new ToolTip();
        // Chaves sem texto: o nome fica à esquerda da linha e a chave alinhada à direita (como nas configurações do celular).
        _swCortar = new Interruptor { Checked = true, Width = 44 };
        _swContorno = new Interruptor { Checked = false, Width = 44 };
        _swLinhasBorda = new Interruptor { Width = 44 };
        _swEspaco = new Interruptor { Width = 44 };
        _swMargem = new Interruptor { Checked = true, Width = 44 };
        _swJuntar = new Interruptor { Width = 44 };
        _numEspaco = Numero(0.1m, 5m, EspacoPadraoCm, 0.1m, 1, 62);
        _numEspaco.Enabled = false;
        _numMargem = Numero(0.1m, 5m, 0.3m, 0.1m, 1, 62);
        _dicaCortar = Dica();
        _infoMargem = Dica();
        var linhaCortar = LinhaOpcao("Cortar para preencher", _swCortar, null, dicas,
            "Ligado: a foto ocupa a peça toda e o que passar é cortado.\nDesligado: a foto sai inteira, sem cortes.");
        var linhaContorno = LinhaOpcao("Em volta das fotos", _swContorno, null, dicas,
            "Linha cinza fina no contorno de cada foto (guia para cortar).\nDesligada: as fotos saem sem borda nenhuma.");
        var linhaBorda = LinhaOpcao("Até a borda (refiladora)", _swLinhasBorda, null, dicas,
            "Prolonga as linhas de corte até a borda da folha, alinhadas com as peças,\npara cortar na refiladora. As linhas nunca passam por cima das fotos.");
        var linhaEspaco = LinhaOpcao("Entre as fotos", _swEspaco, _numEspaco, dicas, "Espaço em branco entre uma foto e outra.");
        var linhaMargem = LinhaOpcao("Margem de segurança", _swMargem, _numMargem, dicas,
            "Distância mínima das peças até a borda da folha.\nCada tamanho tem a sua (ex.: 3×4 usa 0,6 cm para o alicate de corte).");
        var linhaJuntar = LinhaOpcao("Juntar tudo na mesma folha", _swJuntar, null, dicas,
            "Só no modo livre.\nDesligado: cada página de PDF fica numa folha só dela (as fotos continuam juntas).\n" +
            "Ligado: as páginas de PDF também dividem a folha com o que couber.");
        _grupoFolhas = GrupoOpcoes("Folhas");
        _linhaJuntar = linhaJuntar;
        _avisoMargem = new Label
        {
            Text = "⚠ Margem de segurança desligada",
            AutoSize = true,
            Tag = "aviso",
            Padding = new Padding(6, 3, 6, 3),
            Margin = new Padding(0, 4, 0, 0),
            Visible = false,
        };
        _opcoesFotos.Controls.AddRange([
            GrupoOpcoes("Foto no quadro", primeiro: true), linhaCortar, _dicaCortar,
            GrupoOpcoes("Linhas de corte"), linhaContorno, linhaBorda,
            GrupoOpcoes("Espaços"), linhaEspaco, linhaMargem, _infoMargem, _avisoMargem,
            _grupoFolhas, linhaJuntar,
        ]);
        // Linhas na largura toda do bloco (o nome à esquerda, a chave encostada à direita).
        _opcoesFotos.SizeChanged += (_, _) =>
        {
            int w = _opcoesFotos.ClientSize.Width - _opcoesFotos.Padding.Horizontal;
            if (w < 100) return;
            foreach (Control c in _opcoesFotos.Controls)
            {
                if (c is TableLayoutPanel) c.Width = w;
                else if (c is Label { AutoSize: true } l && l.Tag as string == "secundario") l.MaximumSize = new Size(w, 0);
            }
        };

        _secaoOpcoes.Aberta = _config.OpcoesAbertas;
        _opcoesFotos.Visible = _config.OpcoesAbertas;
        _secaoOpcoes.Alternou += (_, _) =>
        {
            _opcoesFotos.Visible = _secaoOpcoes.Aberta;
            _config.OpcoesAbertas = _secaoOpcoes.Aberta;
            SalvarConfig();
        };

        // --- Tamanho: Prontos | Medida | Quantidade ---
        var tituloTamanho = new Label { Text = "Tamanho", AutoSize = true, Font = Tema.Fonte(11, FontStyle.Bold), Margin = new Padding(2, 8, 0, 8) };
        _segTamanho = new Segmentado { Opcoes = ["Livre", "Prontos", "Medida", "Por folha"], Margin = new Padding(0, 0, 0, 12), Font = Tema.Fonte(9.5f) };
        dicas.SetToolTip(_segTamanho, "Livre: cada foto com a sua medida (ajuste na lista, com o cadeado da proporção).\n" +
            "Prontos: as fotos entram no molde do tamanho escolhido.\nMedida: digite a medida do molde em cm.\nPor folha: diga quantas fotos quer em cada folha.");
        _segTamanho.Escolheu += (_, _) => EscolherModoTamanho(ModoDoSeg(_segTamanho.Selecionado));
        _dicaElementos = DicaBloco();
        _dicaElementos.Text = "Cada foto com a sua medida: mude na lista (o cadeado trava a proporção). " +
                              "Para encaixar todas num molde, clique num tamanho abaixo.";
        _dicaElementos.Margin = new Padding(2, 0, 0, 8);

        _painelPresets = GradeCards();
        _painelLivre = MontarPainelLivre();
        _painelLivre.Visible = false;
        _blocoFrenteVerso = MontarBlocoFrenteVerso();

        return ColunaRolavel(largura =>
        {
            _larguraCards = largura;
            AjustarLarguraCards();
        }, _blocoFrenteVerso, _secaoOpcoes, _opcoesFotos, tituloTamanho, _segTamanho, _dicaElementos, _painelPresets, _painelLivre);
    }

    /// <summary>Tamanho livre: pela medida (cm) ou pela quantidade por folha (o programa calcula a medida).</summary>
    private FlowLayoutPanel MontarPainelLivre()
    {
        var bloco = Bloco(new Padding(16, 14, 16, 16));
        bloco.Margin = new Padding(0, 0, 0, 10);
        var dicas = new ToolTip();

        // Pela medida: começa VAZIA (cada foto com a sua medida) até a pessoa digitar. Cadeado entre largura e altura.
        _numLivreLargura = Numero(0.5m, 100m, 10m, 0.5m, 2, 84);
        _numLivreAltura = Numero(0.5m, 100m, 15m, 0.5m, 2, 84);
        var btnInverter = new Botao { Text = "⇄  Inverter", Width = 110, Height = 38, Estilo = EstiloBotao.Fantasma, Margin = new Padding(0, 4, 0, 0) };
        dicas.SetToolTip(btnInverter, "Trocar largura e altura");
        _btnAlturaFoto = new Botao { Visible = false }; // substituído pelo cadeado
        _btnTravaMedida = new Botao { Width = 112, Height = 74, Margin = new Padding(8, 4, 0, 0), Font = Tema.Fonte(10, FontStyle.Bold) };
        _btnTravaMedida.Click += (_, _) => { _medidaTravada = !_medidaTravada; AtualizarCadeadoMedida(); RegistrarEstado(); };
        _dicasMedida = dicas;
        var tabela = new TableLayoutPanel { ColumnCount = 4, RowCount = 2, AutoSize = true, Margin = Padding.Empty };
        tabela.Controls.Add(Texto("Largura", 64), 0, 0);
        tabela.Controls.Add(_numLivreLargura, 1, 0);
        tabela.Controls.Add(Texto("cm"), 2, 0);
        tabela.Controls.Add(Texto("Altura", 64), 0, 1);
        tabela.Controls.Add(_numLivreAltura, 1, 1);
        tabela.Controls.Add(Texto("cm"), 2, 1);
        tabela.Controls.Add(_btnTravaMedida, 3, 0);
        tabela.SetRowSpan(_btnTravaMedida, 2);
        _dicaMedida = DicaBloco();
        var grupoMedida = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = Padding.Empty };
        grupoMedida.Controls.AddRange([tabela, btnInverter, _dicaMedida]);
        _grupoMedida = grupoMedida;
        AtualizarCadeadoMedida();

        // Pela quantidade
        _numLivreQtd = Numero(1, 200, 6, 1, 0, 76);
        _dicaQtd = DicaBloco();
        var grupoQtd = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = Padding.Empty, Visible = false };
        grupoQtd.Controls.AddRange([Linha(Texto("Fotos por folha", 112), _numLivreQtd), _dicaQtd]);
        _grupoQuantidade = grupoQtd;

        // Comum: formato, resultado e salvar
        _segFormatoLivre = new Segmentado { Opcoes = ["▭  Retangular", "◯  Redondo"], Width = 316, Height = 42, Margin = new Padding(0, 8, 0, 0) };
        _infoLivre = new Label { AutoSize = true, MaximumSize = new Size(316, 0), Font = Tema.Fonte(10.5f, FontStyle.Bold), Margin = new Padding(0, 10, 0, 0) };
        _btnSalvarLivre = new Botao { Text = "💾  Salvar nos tamanhos prontos", Width = 316, Height = 42, Margin = new Padding(0, 12, 0, 0) };
        dicas.SetToolTip(_btnSalvarLivre, "Guarda este tamanho na lista de prontos (categoria \"Meus tamanhos\").");
        bloco.Controls.AddRange([grupoMedida, grupoQtd, _segFormatoLivre, _infoLivre, _btnSalvarLivre]);

        void Mudou() { if (!_carregando) { _paginaAtual = 0; Recalcular(); } }
        // Medida: vale o que a pessoa DIGITA (TextChanged só enquanto digita; ValueChanged pelas setinhas/ao confirmar).
        foreach (var (campo, largura) in new[] { (_numLivreLargura, true), (_numLivreAltura, false) })
        {
            campo.KeyDown += (_, _) => _digitandoMedida = true;
            campo.Leave += (_, _) => _digitandoMedida = false;
            campo.TextChanged += (_, _) =>
            {
                if (_carregando || !_digitandoMedida || !campo.Focused) return;
                if (LerCm(campo.Text) is decimal v) MedidaDigitada(largura, v);
            };
            campo.ValueChanged += (_, _) => { if (!_carregando) MedidaDigitada(largura, campo.Value); };
        }
        _numLivreQtd.ValueChanged += (_, _) => Mudou();
        _segFormatoLivre.Escolheu += (_, _) =>
        {
            bool redondo = _segFormatoLivre.Selecionado == 1;
            _numLivreAltura.Enabled = btnInverter.Enabled = _btnTravaMedida.Enabled = !redondo;
            if (redondo && _medidaL > 0) MostrarMedidaNosCampos(_medidaL, _medidaL);
            Mudou();
        };
        btnInverter.Click += (_, _) =>
        {
            if (_medidaL <= 0 && _medidaA <= 0) return;
            (_medidaL, _medidaA) = (_medidaA, _medidaL);
            MostrarMedidaNosCampos(_medidaL, _medidaA);
            Mudou();
        };
        _btnAlturaFoto.Click += (_, _) =>
        {
            var foto = _itens.FirstOrDefault();
            if (foto == null) return;
            _numLivreAltura.Value = Limitar(_numLivreAltura, Math.Round(_numLivreLargura.Value * foto.AlturaGirada / foto.LarguraGirada, 2));
        };
        _btnSalvarLivre.Click += (_, _) => SalvarTamanhoLivre();
        return bloco;
    }

    /// <summary>
    /// Junta os blocos numa coluna só, com UMA barra de rolagem para tudo
    /// (antes a lista de tamanhos rolava sozinha num espaço apertado).
    /// </summary>
    private static RolagemFina ColunaRolavel(Action<int> larguraCards, params Control[] blocos)
    {
        var coluna = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
        };
        // Só rolagem vertical (sem barra horizontal se algum texto passar um pouco da largura).
        coluna.AutoScroll = false;
        coluna.HorizontalScroll.Enabled = false;
        coluna.HorizontalScroll.Visible = false;
        coluna.HorizontalScroll.Maximum = 0;
        coluna.AutoScroll = true;
        foreach (var b in blocos) b.Dock = DockStyle.None;
        coluna.Controls.AddRange(blocos);

        var rolagem = new RolagemFina(coluna) { Dock = DockStyle.Fill };
        void Ajustar()
        {
            // Sempre desconta a barra de rolagem: a largura não "pula" quando ela aparece/some.
            int w = rolagem.LarguraUtil;
            foreach (var b in blocos)
            {
                if (b.AutoSize) b.MinimumSize = b.MaximumSize = new Size(w, 0);
                else b.Width = w;
            }
            larguraCards(w);
        }
        rolagem.Resize += (_, _) => Ajustar();
        rolagem.HandleCreated += (_, _) => Ajustar(); // depois que a janela foi para a escala da tela
        Ajustar();
        return rolagem;
    }

    /// <summary>
    /// Aba Pôster, no padrão do pôster da própria Epson: cada folha com a sua margem, sem sobreposição.
    /// Depois de imprimir, corta-se a borda branca e emendam-se as folhas lado a lado.
    /// </summary>
    private Control MontarPainelPoster()
    {
        var opcoes = Bloco(new Padding(16, 14, 16, 16));
        opcoes.Margin = new Padding(0, 0, 0, 10);

        _segPoster = new Segmentado { Opcoes = ["Nº de folhas", "Tamanho em cm"], Width = 316, Margin = new Padding(0, 4, 0, 6) };

        _numColunas = Numero(1, 10, 2, 1, 0, 72);
        _numLinhas = Numero(1, 10, 2, 1, 0, 72);
        var grupoFolhas = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = Padding.Empty };
        var dicaGrade = DicaBloco();
        dicaGrade.Text = "Se a foto for deitada, o programa vira a grade sozinho.";
        grupoFolhas.Controls.AddRange([
            Linha(Texto("Na largura:", 110), _numColunas, Texto("folhas")),
            Linha(Texto("Na altura:", 110), _numLinhas, Texto("folhas")),
            dicaGrade,
        ]);
        _grupoPorFolhas = grupoFolhas;

        _numLarguraFinal = Numero(10, 500, 60, 5, 1, 88);
        _dicaAlturaPoster = DicaBloco();
        var grupoTamanho = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = Padding.Empty, Visible = false };
        grupoTamanho.Controls.AddRange([
            Linha(Texto("Largura da foto:", 110), _numLarguraFinal, Texto("cm")),
            _dicaAlturaPoster,
        ]);
        _grupoPorTamanho = grupoTamanho;

        _swPosterCortar = new Interruptor { Text = "Cortar para preencher", Margin = new Padding(0, 4, 0, 0) };
        _dicaCortarPoster = DicaBloco();
        _swEmendas = new Interruptor { Text = "Linhas de corte nas emendas", Checked = true, Margin = new Padding(0, 4, 0, 0) };
        var dicaEmendas = DicaBloco();
        dicaEmendas.Text = "Linha fina na borda da foto onde uma folha encontra a outra, para cortar o branco certinho.";
        _infoPoster = new Label { AutoSize = true, MaximumSize = new Size(330, 0), Font = Tema.Fonte(10, FontStyle.Bold), Margin = new Padding(0, 8, 0, 0) };

        opcoes.Controls.AddRange([
            new Label { Text = "Tamanho do pôster", AutoSize = true, Font = Tema.Fonte(11, FontStyle.Bold), Margin = new Padding(0, 0, 0, 2) },
            _segPoster,
            _grupoPorFolhas,
            _grupoPorTamanho,
            _swPosterCortar,
            _dicaCortarPoster,
            _swEmendas,
            dicaEmendas,
            _infoPoster,
        ]);

        _painelPresetsPoster = GradeCards();
        foreach (var preset in PresetsPoster.Criar())
        {
            var card = new CardPoster(preset);
            card.Click += (_, _) =>
            {
                _carregando = true;
                DefinirPosterPorTamanho(false);
                _numColunas.Value = preset.Colunas;
                _numLinhas.Value = preset.Linhas;
                _carregando = false;
                _paginaAtual = 0;
                Recalcular();
            };
            _cardsPoster.Add(card);
            _painelPresetsPoster.Controls.Add(card);
        }
        var titulo = new Label { Text = "Atalhos de pôster", AutoSize = true, Font = Tema.Fonte(11, FontStyle.Bold), Margin = new Padding(2, 8, 0, 8) };

        void Mudou() { if (!_carregando) { _paginaAtual = 0; Recalcular(); } }
        _numColunas.ValueChanged += (_, _) => Mudou();
        _numLinhas.ValueChanged += (_, _) => Mudou();
        _numLarguraFinal.ValueChanged += (_, _) => Mudou();
        _swPosterCortar.CheckedChanged += (_, _) => Mudou();
        _segPoster.Escolheu += (_, _) => { DefinirPosterPorTamanho(_segPoster.Selecionado == 1); Mudou(); };
        _swEmendas.CheckedChanged += (_, _) => { IrParaPagina(_paginaAtual); RegistrarEstado(); };
        DefinirPosterPorTamanho(false);

        return ColunaRolavel(largura =>
        {
            int w = Math.Max(120, largura / 2 - Tema.E(8));
            foreach (var c in _cardsPoster) c.Width = w;
        }, opcoes, titulo, _painelPresetsPoster);
    }

    private void DefinirPosterPorTamanho(bool porTamanho)
    {
        _posterPorTamanho = porTamanho;
        _segPoster.Selecionado = porTamanho ? 1 : 0;
        _grupoPorFolhas.Visible = !porTamanho;
        _grupoPorTamanho.Visible = porTamanho;
        // Pelo tamanho a foto sai sempre inteira: "cortar" não se aplica.
        _swPosterCortar.Visible = _dicaCortarPoster.Visible = !porTamanho;
    }

    /// <summary>Modo da lateral: 0 = Fotos, 1 = Frente e verso, 2 = Pôster.</summary>
    private int ModoAtual => _modoPoster ? 2 : _frenteVerso ? 1 : 0;

    private void AplicarModo(int modo)
    {
        _modoPoster = modo == 2;
        _frenteVerso = modo == 1;
        _segModo.Selecionado = modo;
        _conteudoFotos.Visible = !_modoPoster;
        _conteudoPoster.Visible = _modoPoster;
        _blocoFrenteVerso.Visible = _frenteVerso;
        // Frente e verso precisa de molde (as frentes e os versos se casam pela grade).
        // "Medida" ainda vazia também não é molde: vale o último tamanho pronto.
        if (_frenteVerso && (_modoTamanho == ModoElementos || (_modoTamanho == 1 && !MedidaDefinida)))
        {
            _modoTamanho = 0;
            _presetAtual = _presetPronto;
            _segTamanho.Selecionado = SegDoModo(0);
            MostrarModoTamanho();
        }
        if (modo != 0) _swEditar.Checked = false;      // frente e verso e pôster: peças sempre na grade
        if (_modoPoster) _swMoverFoto.Checked = false;
        _swEditar.Visible = modo == 0;
        _swMoverFoto.Visible = !_modoPoster;
        _btnCompletar.Visible = !_modoPoster;
        AtualizarBotoesVisao();
    }

    private void AlternarModo(int modo)
    {
        if (ModoAtual == modo) return;
        AplicarModo(modo);
        _preview.DefinirZoom(1f);
        _paginaAtual = 0;
        Recalcular();
        AtualizarBarraEdicao();
    }

    private void AlternarModoPoster(bool poster) => AlternarModo(poster ? 2 : 0);

    // ---------------- Frente e verso ----------------

    private bool _frenteVerso;
    private UniaoMargem _uniao = UniaoMargem.Longa;
    /// <summary>Inverte a regra automática do verso (para cartões que viram "como calendário").</summary>
    private bool _verso180Manual;
    /// <summary>Versos girados 180° (cópias da foto, uma por verso), reaproveitadas a cada recálculo.</summary>
    private readonly Dictionary<ItemImagem, ItemImagem> _versosGirados = [];
    private FlowLayoutPanel _blocoFrenteVerso = null!;
    private Segmentado _segUniao = null!;
    private Interruptor _swVerso180 = null!;
    private Label _infoCalibracao = null!, _dicaDriverFV = null!;

    private AjusteVerso? AjusteVersoAtual =>
        ImpressoraSelecionada is string imp && _config.AjustesVerso.TryGetValue(ConfigApp.ChaveVerso(imp, _uniao), out var a) ? a : null;

    private FlowLayoutPanel MontarBlocoFrenteVerso()
    {
        var bloco = Bloco(new Padding(16, 14, 16, 16));
        bloco.Margin = new Padding(0, 0, 0, 10);
        bloco.Visible = false;
        var dicas = new ToolTip();
        var explica = DicaBloco();
        explica.Text = "Na lista: 1ª foto = FRENTE, 2ª = VERSO (3ª = frente de outro cartão, e assim por diante). " +
                       "A quantidade é a das cópias da frente. Arraste para trocar a ordem.";
        _segUniao = new Segmentado { Opcoes = ["Margem longa", "Margem curta"], Width = 316, Margin = new Padding(0, 6, 0, 2) };
        dicas.SetToolTip(_segUniao, "A mesma opção escolhida no driver: Impressão frente e verso → Manual (União de margem longa/curta).");
        _dicaDriverFV = DicaBloco();
        _swVerso180 = new Interruptor { Text = "Girar o verso 180°", Margin = new Padding(0, 4, 0, 0) };
        dicas.SetToolTip(_swVerso180, "O verso já sai na posição certa para virar o cartão de lado.\nLigue se o verso deste cartão tiver que ficar de cabeça para baixo.");
        _infoCalibracao = new Label { AutoSize = true, MaximumSize = new Size(330, 0), Font = Tema.Fonte(9.5f, FontStyle.Bold), Margin = new Padding(0, 8, 0, 4) };
        var btnCalibrar = new Botao { Text = "🎯  Calibrar esta impressora…", Width = 316, Height = 42 };
        dicas.SetToolTip(btnCalibrar, "Imprime uma folha de teste e guarda o deslocamento do verso desta impressora.");
        bloco.Controls.AddRange([
            new Label { Text = "Frente e verso", AutoSize = true, Font = Tema.Fonte(11, FontStyle.Bold), Margin = new Padding(0, 0, 0, 2) },
            explica, _segUniao, _dicaDriverFV, _swVerso180, _infoCalibracao, btnCalibrar,
        ]);
        _segUniao.Escolheu += (_, _) => { _uniao = _segUniao.Selecionado == 1 ? UniaoMargem.Curta : UniaoMargem.Longa; Recalcular(); };
        _swVerso180.CheckedChanged += (_, _) => { _verso180Manual = _swVerso180.Checked; if (!_carregando) Recalcular(); };
        btnCalibrar.Click += (_, _) => AbrirCalibracao();
        return bloco;
    }

    private void AtualizarInfoFrenteVerso()
    {
        string uniao = _uniao == UniaoMargem.Longa ? "margem longa" : "margem curta";
        _dicaDriverFV.Text = $"No driver: Impressão frente e verso → Manual (União de {uniao}).";
        if (AjusteVersoAtual is AjusteVerso a)
        {
            _infoCalibracao.ForeColor = Tema.Atual.TextoDestaque;
            _infoCalibracao.Text = $"✔ Verso corrigido nesta impressora ({uniao}): X {a.XMm:+0.##;−0.##;0} mm · Y {a.YMm:+0.##;−0.##;0} mm";
        }
        else
        {
            _infoCalibracao.ForeColor = Tema.Atual.AvisoTexto;
            _infoCalibracao.Text = $"⚠ Esta impressora ainda não foi calibrada para {uniao}: o verso sai sem correção.";
        }
    }

    private void AbrirCalibracao()
    {
        var impressora = ImpressoraSelecionada;
        if (impressora == null) return;
        using var f = new CalibracaoForm(impressora, _uniao, _config, SalvarConfig, dono => AbrirPreferenciasDriver(dono), DevmodeAtual);
        f.ShowDialog(this);
        AtualizarInfoFrenteVerso();
    }

    /// <summary>Pares (frente, verso) da lista: 1ª+2ª, 3ª+4ª... A quantidade é a das cópias da frente.</summary>
    private List<(ItemImagem Frente, ItemImagem Verso, int Copias)> ParesFrenteVerso()
    {
        var pares = new List<(ItemImagem, ItemImagem, int)>();
        if (_layout == null || _layout.PorFolha == 0) return pares;
        for (int i = 0; i + 1 < _itens.Count; i += 2)
            pares.Add((_itens[i], VersoEfetivo(_itens[i], _itens[i + 1]), _itens[i].Copias));
        return pares;
    }

    /// <summary>O verso como vai para a folha: girado 180° quando a folha vira "por cima" do cartão (ou se pedido).</summary>
    private ItemImagem VersoEfetivo(ItemImagem frente, ItemImagem verso)
    {
        var (_, rotFrente) = EncaixeImagem.CalcularComRotacao(frente.LarguraPx, frente.AlturaPx, _layout.Celulas[0],
            frente.EncaixeCom(_presetEfetivo.Encaixe), _presetEfetivo.GirarImagemAuto, frente.Rotacao);
        bool girar = FrenteVerso.VersoPrecisaGirar180(rotFrente, _uniao) ^ _verso180Manual;
        if (!girar) return verso;
        if (!_versosGirados.TryGetValue(verso, out var copia))
            _versosGirados[verso] = copia = verso.CriarCopia();
        copia.Rotacao = (verso.Rotacao + 180) % 360;
        copia.DeslocX = -verso.DeslocX;
        copia.DeslocY = -verso.DeslocY;
        return copia;
    }

    /// <summary>Modo livre: "preset" só com as opções da tela (cortar, contorno, margem); a medida é de cada foto.</summary>
    private Preset PresetDosElementos() => new()
    {
        Nome = "Livre",
        Categoria = "Livre",
        Papel = _presetPronto.Papel,
        Formato = Formato.Retangulo,
        Encaixe = _swCortar.Checked ? Encaixe.Preencher : Encaixe.Ajustar,
        LinhaCorte = _swContorno.Checked,
        MargemSegurancaMm = Medidas.CmParaMm((double)_numMargem.Value),
        Orientacao = Orientacao.Automatica,
        // A moldura já tem a proporção da foto: não gira a foto sozinha (gira com o ⟳, como no Canva).
        GirarImagemAuto = false,
    };

    /// <summary>
    /// Modo livre: cada foto (× cópias × multiplicador) vira uma peça na SUA medida; o <see cref="MotorLivre"/>
    /// arruma em linhas e abre folhas novas quando precisa.
    /// Tamanho pronto "solto" (<paramref name="grade"/> não nulo): o mesmo motor, com cada peça no tamanho escolhido
    /// ou na medida própria da foto; peças iguais saem na mesma grade do tamanho pronto.
    /// </summary>
    private void MontarFolhasLivres(Papel papel, Margens fisicas, bool margem, LayoutPagina? grade = null)
    {
        var area = grade?.AreaUtil ?? MotorLayout.CalcularAreaUtil(papel, fisicas, margem, _presetEfetivo.MargemSegurancaEfetivaMm);
        // Foto nova ganha a medida natural (300 DPI, sem passar da folha) e passa a ter medida própria.
        if (grade == null)
            foreach (var item in _itens)
                if (item.LarguraMm <= 0 || item.AlturaMm <= 0)
                    (item.LarguraMm, item.AlturaMm) = item.MedidaNatural(area);
        (double, double) Tamanho(ItemImagem i) => grade != null ? TamanhoPronto(i, grade) : i.Medida(area);
        int mult = (int)_multiplicador.Value;
        // Peças fixas (folhas manuais) vêm primeiro, na ordem das folhas; o resto o motor arruma em folhas novas depois delas.
        // Uma foto fixa com mais cópias: a 1ª fica fixa e as outras são arrumadas sozinhas.
        var fila = Fila.Montar(_itens.Select(i => (i, i.Fixa ? i.Copias - 1 : i.Copias)), mult);
        bool juntar = _swJuntar.Checked || grade != null;
        var folhas = MotorLivre.Empacotar(fila.Select(Tamanho).ToList(), area, _presetEfetivo.EspacamentoMm,
            juntar ? null : fila.Select(i => i.PaginaPdf).ToList());
        _paginas = [];
        _moldurasLivres = [];
        _paginaManual = [];
        int novaFolha = 0;
        // Folhas manuais: as que têm peças fixas e as em branco ("Nova folha"), na ordem do número.
        var fixas = _itens.Where(i => i.Fixa && i.Copias > 0).ToList();
        var grupos = fixas.Select(i => i.FolhaFixa).Concat(_folhasEmBranco).Distinct().Order()
            .Select(k => fixas.Where(i => i.FolhaFixa == k).ToList()).ToList();
        var brancas = new HashSet<int>();
        foreach (var grupo in grupos)
        {
            // Numera as folhas manuais sem buracos (uma que ficou vazia some, menos as em branco de propósito).
            foreach (var item in grupo) item.FolhaFixa = novaFolha;
            if (grupo.Count == 0) brancas.Add(novaFolha);
            novaFolha++;
            _paginas.Add(grupo);
            // Pronto: a peça fixa segue o tamanho (o escolhido ou o próprio da foto), com o centro no mesmo lugar.
            _moldurasLivres.Add(grupo.Select(i => FixaNaArea(grade == null ? i.MolduraFixa : NoTamanho(i.MolduraFixa, Tamanho(i)), area)).ToList());
            _paginaManual.Add(true);
        }
        _folhasEmBranco = brancas;
        foreach (var f in folhas)
        {
            _paginas.Add(f.Indices.Select(k => fila[k]).ToList());
            _moldurasLivres.Add(f.Molduras);
            _paginaManual.Add(false);
        }
        if (grade != null) return; // pronto: a grade continua sendo o layout (papel, área, tamanho da peça)
        _layout = new LayoutPagina
        {
            Papel = papel,
            AreaUtil = area,
            Colunas = 0,
            Linhas = 0,
            LarguraPecaMm = 0,
            AlturaPecaMm = 0,
            PecaGirada = false,
            Celulas = _moldurasLivres.FirstOrDefault() ?? [],
        };
    }

    private void AtualizarBotoesVisao()
    {
        _segVisao.Visible = _modoPoster;
        _segVisao.Selecionado = _visaoGeral ? 0 : 1;
    }

    // ---------------- Tamanho livre (aba Fotos) ----------------

    /// <summary>0 = Prontos (cards), 1 = Medida em cm, 2 = Quantidade por folha, 3 = Livre (cada foto com a sua medida).</summary>
    private int _modoTamanho;
    /// <summary>Modo livre (padrão ao abrir): cada foto é um elemento com a sua medida, como no Canva.</summary>
    private const int ModoElementos = 3;
    /// <summary>Posição dos botões na tela: Livre | Prontos | Medida | Quantidade.</summary>
    private static int SegDoModo(int modo) => modo == ModoElementos ? 0 : modo + 1;
    private static int ModoDoSeg(int seg) => seg == 0 ? ModoElementos : seg - 1;
    private bool ModoLivreElementos => (_modoTamanho == ModoElementos || (_modoTamanho == 1 && !MedidaDefinida)) && !_frenteVerso && !_modoPoster;
    /// <summary>Modo livre: molduras de cada folha (vindas do <see cref="MotorLivre"/>, ou das peças fixas nas folhas manuais).</summary>
    private List<IReadOnlyList<Retangulo>> _moldurasLivres = [];
    /// <summary>Modo livre: folha manual (peças fixas, como no Canva) ou arrumada pelo motor.</summary>
    private List<bool> _paginaManual = [];
    /// <summary>Modo livre: folhas manuais em branco (pelo número da folha), criadas com "Nova folha em branco".</summary>
    private HashSet<int> _folhasEmBranco = [];

    private bool PaginaManual(int pagina) => _soltas && pagina >= 0 && pagina < _paginaManual.Count && _paginaManual[pagina];

    /// <summary>Tamanho pronto (grade, Medida ou Quantidade), fora do frente e verso e do pôster.</summary>
    private bool ProntoSimples => !ModoLivreElementos && !_frenteVerso && !_modoPoster;

    /// <summary>
    /// Folhas montadas peça a peça (<see cref="MotorLivre"/>, folhas manuais, folhas em branco): sempre no modo livre;
    /// no tamanho pronto, quando alguma foto tem medida própria ou há folhas manuais/em branco. Senão, a grade.
    /// Calculado no <see cref="Recalcular"/>.
    /// </summary>
    private bool _soltas;

    /// <summary>
    /// As folhas manuais e em branco são de um modo só: livre ou pronto (as medidas são outras). Ao trocar, as do
    /// outro modo ficam guardadas aqui e voltam quando a pessoa volta para ele.
    /// </summary>
    private bool _fixasNoPronto;
    private sealed record FixasGuardadas(bool NoPronto, Dictionary<ItemImagem, (int Folha, Retangulo Moldura, double Giro)> Pecas, HashSet<int> Brancas);
    private FixasGuardadas? _fixasGuardadas;

    private void TrocarModoDasFixas()
    {
        bool pronto = !ModoLivreElementos;
        if (pronto == _fixasNoPronto) return;
        var atuais = new FixasGuardadas(_fixasNoPronto,
            _itens.Where(i => i.Fixa).ToDictionary(i => i, i => (i.FolhaFixa, i.MolduraFixa, i.GiroFixo)), [.. _folhasEmBranco]);
        foreach (var item in _itens) item.FolhaFixa = -1;
        _folhasEmBranco = [];
        if (_fixasGuardadas is { } g && g.NoPronto == pronto)
        {
            foreach (var (item, (folha, moldura, giro)) in g.Pecas)
                if (_itens.Contains(item)) (item.FolhaFixa, item.MolduraFixa, item.GiroFixo) = (folha, moldura, giro);
            _folhasEmBranco = [.. g.Brancas];
        }
        _fixasGuardadas = atuais.Pecas.Count + atuais.Brancas.Count > 0 ? atuais : null;
        _fixasNoPronto = pronto;
    }

    /// <summary>Tamanho pronto: a medida própria da foto, ou a peça do tamanho escolhido (como fica na folha).</summary>
    private static (double Largura, double Altura) TamanhoPronto(ItemImagem item, LayoutPagina grade) =>
        item.TemMedidaPronta ? (item.ProntaLarguraMm, item.ProntaAlturaMm) : (grade.LarguraPecaMm, grade.AlturaPecaMm);

    private (double Largura, double Altura) TamanhoNaFolha(ItemImagem item) =>
        ModoLivreElementos ? item.Medida(_layout.AreaUtil) : TamanhoPronto(item, _layout);

    /// <summary>A moldura com outro tamanho, no mesmo centro.</summary>
    private static Retangulo NoTamanho(Retangulo r, (double Largura, double Altura) t) =>
        Math.Abs(r.Largura - t.Largura) < 0.01 && Math.Abs(r.Altura - t.Altura) < 0.01 ? r
            : new Retangulo(r.X + (r.Largura - t.Largura) / 2, r.Y + (r.Altura - t.Altura) / 2, t.Largura, t.Altura);

    /// <summary>
    /// Peça de folha manual mudou na tela. No pronto, mudar o tamanho à mão vira a medida própria da foto
    /// (senão o tamanho escolhido a puxaria de volta).
    /// </summary>
    private void GravarMolduraFixa(ItemImagem item, Retangulo r)
    {
        item.MolduraFixa = r;
        // Livre: a medida da foto é a da peça (a lista mostra o tamanho de verdade).
        if (ModoLivreElementos) { (item.LarguraMm, item.AlturaMm) = (r.Largura, r.Altura); return; }
        if (_layout == null) return;
        var (l, a) = TamanhoPronto(item, _layout);
        if (Math.Abs(l - r.Largura) > 0.01 || Math.Abs(a - r.Altura) > 0.01)
            (item.ProntaLarguraMm, item.ProntaAlturaMm) = (r.Largura, r.Altura);
    }

    /// <summary>Moldura fixa dentro da área útil (a margem pode ter mudado depois): diminui se precisar e encosta na borda.</summary>
    private static Retangulo FixaNaArea(Retangulo r, Retangulo area)
    {
        var (l, a) = MotorLivre.CaberNaArea(r.Largura, r.Altura, area);
        return EdicaoPagina.Mover(r with { Largura = l, Altura = a }, 0, 0, area);
    }
    private Label _dicaElementos = null!;

    // ---- Medida (molde digitado) ----
    /// <summary>Medida do molde em cm (0 = ainda não digitada: cada foto fica com a sua medida).</summary>
    private decimal _medidaL, _medidaA;
    /// <summary>Cadeado do menu Medida: mudar um lado muda o outro na proporção.</summary>
    private bool _medidaTravada = true;
    private bool _digitandoMedida;
    private Botao _btnTravaMedida = null!;
    private ToolTip _dicasMedida = null!;
    private Label _dicaMedida = null!;

    private bool MedidaDefinida => _medidaL > 0 || _medidaA > 0;
    /// <summary>No frente e verso, "Medida" escolhida e nada digitado: ainda não há molde (não é "não cabe").</summary>
    private bool FaltaMedida => _frenteVerso && _modoTamanho == 1 && !MedidaDefinida;

    private static decimal? LerCm(string texto)
    {
        var t = texto.Trim().Replace('.', ',');
        return decimal.TryParse(t, System.Globalization.NumberStyles.Number, new System.Globalization.CultureInfo("pt-BR"), out var v)
               && v >= 0.5m && v <= 100m ? v : null;
    }

    /// <summary>Altura ÷ largura usada pelo cadeado: a da medida atual, ou a da 1ª foto (ou 10 × 15) se ainda não há.</summary>
    private decimal ProporcaoMedida()
    {
        if (_medidaL > 0 && _medidaA > 0) return _medidaA / _medidaL;
        var foto = _itens.FirstOrDefault();
        return foto != null && foto.LarguraGirada > 0 ? (decimal)foto.AlturaGirada / foto.LarguraGirada : 1.5m;
    }

    /// <summary>A pessoa digitou (ou usou as setinhas) num lado: com o cadeado fechado, o outro acompanha.</summary>
    private void MedidaDigitada(bool largura, decimal v)
    {
        if (v <= 0) return;
        bool redondo = _segFormatoLivre.Selecionado == 1;
        decimal proporcao = ProporcaoMedida();
        if (largura)
        {
            _medidaL = v;
            if (redondo) _medidaA = v;
            else if (_medidaTravada || _medidaA <= 0) _medidaA = Math.Clamp(Math.Round(v * proporcao, 2), 0.5m, 100m);
        }
        else
        {
            _medidaA = v;
            if (_medidaTravada || _medidaL <= 0) _medidaL = Math.Clamp(Math.Round(v / proporcao, 2), 0.5m, 100m);
        }
        // Mostra o outro lado (o que está sendo digitado não é mexido, para não atrapalhar).
        _carregando = true;
        Mostrar(largura ? _numLivreAltura : _numLivreLargura, largura ? _medidaA : _medidaL);
        _carregando = false;
        _paginaAtual = 0;
        Recalcular();
    }

    private void MostrarMedidaNosCampos(decimal l, decimal a)
    {
        bool antes = _carregando;
        _carregando = true;
        Mostrar(_numLivreLargura, l);
        Mostrar(_numLivreAltura, a);
        _carregando = antes;
    }

    /// <summary>0 = campo vazio.</summary>
    private static void Mostrar(NumericUpDown campo, decimal v)
    {
        if (v <= 0) { campo.Text = ""; return; }
        campo.Value = Limitar(campo, v);
        campo.Text = campo.Value.ToString("F2");
    }

    private (decimal L, decimal A) MedidaDoMolde()
    {
        decimal p = ProporcaoMedida();
        decimal l = _medidaL > 0 ? _medidaL : _medidaA / p;
        decimal a = _medidaA > 0 ? _medidaA : _medidaL * p;
        return (l, a);
    }

    private void AtualizarCadeadoMedida()
    {
        _btnTravaMedida.Text = _medidaTravada ? "🔒 Travado" : "🔓 Solto";
        _btnTravaMedida.Estilo = _medidaTravada ? EstiloBotao.Secundario : EstiloBotao.Fantasma;
        _dicasMedida.SetToolTip(_btnTravaMedida, _medidaTravada
            ? "Proporção travada: mudar a largura muda a altura junto (e vice-versa). Clique para destravar."
            : "Proporção destravada: largura e altura livres. Clique para travar.");
        _dicaMedida.Text = _medidaTravada
            ? "Travado: digite um lado e o outro acompanha (na proporção da foto)."
            : "Solto: largura e altura independentes (a foto é cortada ou sobra branco, conforme \"Cortar\").";
    }
    /// <summary>Último tamanho pronto escolhido (volta para ele ao clicar em "Prontos").</summary>
    private Preset _presetPronto = null!;

    /// <summary>
    /// Opções do tamanho livre (entram no Ctrl+Z e no projeto).
    /// Largura/Altura 0 = medida ainda não digitada (cada foto fica com a sua).
    /// </summary>
    private readonly record struct ConfigLivre(int Modo, decimal Largura, decimal Altura, decimal Quantidade, bool Redondo, bool Travada = true,
        bool Juntar = false);

    private ConfigLivre LivreAtual() => new(_modoTamanho, _medidaL, _medidaA, _numLivreQtd.Value, _segFormatoLivre.Selecionado == 1, _medidaTravada,
        _swJuntar.Checked);

    private void AplicarLivre(ConfigLivre c)
    {
        _modoTamanho = c.Modo;
        _segTamanho.Selecionado = SegDoModo(c.Modo);
        _medidaL = c.Largura;
        _medidaA = c.Altura;
        _medidaTravada = c.Travada;
        _swJuntar.Checked = c.Juntar;
        MostrarMedidaNosCampos(_medidaL, _medidaA);
        AtualizarCadeadoMedida();
        _numLivreQtd.Value = Limitar(_numLivreQtd, c.Quantidade);
        _segFormatoLivre.Selecionado = c.Redondo ? 1 : 0;
        _numLivreAltura.Enabled = _btnTravaMedida.Enabled = !c.Redondo;
        MostrarModoTamanho();
    }

    private void MostrarModoTamanho()
    {
        _painelPresets.Visible = _modoTamanho is 0 or ModoElementos;
        _painelLivre.Visible = _modoTamanho is 1 or 2;
        _dicaElementos.Visible = _modoTamanho == ModoElementos;
        _grupoMedida.Visible = _modoTamanho == 1;
        _grupoQuantidade.Visible = _modoTamanho == 2;
        foreach (var card in _cards) card.Selecionado = _modoTamanho == 0 && card.Preset == _presetAtual;
    }

    /// <summary>Troca entre Prontos / Medida / Quantidade. A medida começa do tamanho que estava escolhido.</summary>
    private void EscolherModoTamanho(int modo)
    {
        if (modo == _modoTamanho) return;
        if (modo == ModoElementos && _frenteVerso)
        {
            MessageBox.Show(this, "No frente e verso as fotos usam um molde: escolha um tamanho pronto, uma medida ou uma quantidade.",
                "FotoPrint", MessageBoxButtons.OK, MessageBoxIcon.Information);
            _segTamanho.Selecionado = SegDoModo(_modoTamanho);
            return;
        }
        _carregando = true;
        if (modo == 1)
        {
            // Medida começa VAZIA: nada muda até a pessoa digitar (cada foto continua com a sua medida).
            _medidaL = _medidaA = 0;
            MostrarMedidaNosCampos(0, 0);
        }
        if (modo == 2 && _modoTamanho == 0 && _layout != null)
        {
            // Começa do tamanho que estava na tela (ex.: 10×15 → Medida 10 × 15; 9 por folha → Quantidade 9).
            var p = _presetAtual;
            _segFormatoLivre.Selecionado = p.Formato == Formato.Circulo ? 1 : 0;
            _numLivreAltura.Enabled = _btnTravaMedida.Enabled = p.Formato != Formato.Circulo;
            if (_layout.PorFolha > 0) _numLivreQtd.Value = Limitar(_numLivreQtd, _layout.PorFolha);
        }
        _modoTamanho = modo;
        _segTamanho.Selecionado = SegDoModo(modo);
        if (modo == 0) _presetAtual = _presetPronto;
        _carregando = false;
        MostrarModoTamanho();
        _paginaAtual = 0;
        Recalcular();
        // Mostra o resultado ("Cada foto: ..."), que pode ter ficado abaixo da parte visível.
        if (modo is 1 or 2 && _conteudoFotos is RolagemFina rolagem) rolagem.Conteudo.ScrollControlIntoView(_btnSalvarLivre);
    }

    /// <summary>Monta o preset do tamanho livre com o que está na tela (a quantidade depende da área útil e da 1ª foto).</summary>
    private const string TextoFaltaMedida = "Digite a largura ou a altura.";

    private Preset MontarPresetLivre(Papel papel, Margens fisicas)
    {
        bool redondo = _segFormatoLivre.Selecionado == 1;
        var p = new Preset
        {
            Categoria = "Tamanho livre",
            Papel = papel.Nome,
            Formato = redondo ? Formato.Circulo : Formato.Retangulo,
            Encaixe = _swCortar.Checked ? Encaixe.Preencher : Encaixe.Ajustar,
            LinhaCorte = _swContorno.Checked,
            MargemSegurancaMm = Medidas.CmParaMm((double)_numMargem.Value),
            Orientacao = Orientacao.Automatica,
            GirarImagemAuto = true,
        };
        if (_modoTamanho == 1)
        {
            var (l, a) = MedidaDoMolde();
            p.LarguraMm = Medidas.CmParaMm((double)l);
            p.AlturaMm = redondo ? p.LarguraMm : Medidas.CmParaMm((double)a);
        }
        else
        {
            var foto = _itens.FirstOrDefault();
            double proporcao = redondo ? 1 : foto != null ? (double)foto.LarguraGirada / foto.AlturaGirada : 0.75;
            var area = MotorLayout.CalcularAreaUtil(papel, fisicas, _swMargem.Checked, Medidas.CmParaMm((double)_numMargem.Value));
            double esp = _swEspaco.Checked ? Medidas.CmParaMm((double)_numEspaco.Value) : 0;
            var r = TamanhoLivre.PorQuantidade(area, (int)_numLivreQtd.Value, proporcao, esp);
            (p.LarguraMm, p.AlturaMm) = r is ResultadoLivre ok ? (ok.LarguraMm, ok.AlturaMm) : (0, 0);
            _dicaQtd.Text = redondo ? "Fotos redondas, do maior tamanho que cabe."
                : foto != null ? $"Na proporção da 1ª foto da lista ({(foto.LarguraGirada >= foto.AlturaGirada ? "deitada" : "em pé")})."
                : "Sem fotos na lista: usa a proporção 3 × 4 (em pé).";
        }
        p.Nome = redondo ? $"Redondo {Medidas.FormatarCm(p.LarguraMm)} cm" : Medidas.FormatarTamanhoCm(p.LarguraMm, p.AlturaMm);
        return p;
    }

    /// <summary>Texto do resultado do tamanho livre ("6 por folha" ou "Cada foto: 9,8 × 13,1 cm").</summary>
    private void AtualizarInfoLivre()
    {
        if (_modoTamanho is 0 or ModoElementos) return;
        if (_modoTamanho == 1 && !MedidaDefinida)
        {
            _infoLivre.ForeColor = Tema.Atual.TextoSecundario;
            _infoLivre.Text = "Digite a largura ou a altura para encaixar todas as fotos nessa medida.";
            _btnSalvarLivre.Enabled = false;
            return;
        }
        int n = _layout.PorFolha;
        bool cabe = n > 0 && _presetAtual.LarguraMm > 0;
        _infoLivre.ForeColor = cabe ? Tema.Atual.TextoDestaque : Tema.Atual.Perigo;
        _btnSalvarLivre.Enabled = cabe;
        string grade = $"{_layout.Colunas} × {_layout.Linhas}";
        if (!cabe)
            _infoLivre.Text = _modoTamanho == 2 ? "Não cabe tudo isso na folha.\nDiminua a quantidade." : "Não cabe na folha.";
        else if (_modoTamanho == 1)
            _infoLivre.Text = $"→ {n} por folha ({grade})";
        else
        {
            string medida = _presetAtual.Formato == Formato.Circulo
                ? $"{Medidas.FormatarCm(_presetAtual.LarguraMm)} cm de diâmetro"
                : Medidas.FormatarTamanhoCm(_presetAtual.LarguraMm, _presetAtual.AlturaMm);
            _infoLivre.Text = $"→ Cada foto: {medida}" + (n > (int)_numLivreQtd.Value ? $"\n(cabem {n} por folha)" : "");
        }
    }

    /// <summary>Guarda o tamanho livre como preset pronto (categoria "Meus tamanhos") e passa a usá-lo.</summary>
    private void SalvarTamanhoLivre()
    {
        if (_modoTamanho == 0 || _presetAtual.LarguraMm <= 0) return;
        var novo = _presetAtual.Clonar();
        novo.Categoria = "Meus tamanhos";
        novo.Protegido = false;
        novo.Nome = Catalogo.NomeLivre(novo.Nome, _presets.Select(p => p.Nome));
        _presets.Add(novo);
        try { _arm.SalvarPresets(_presets.Where(p => !p.Protegido)); }
        catch (Exception ex)
        {
            _presets.Remove(novo);
            MessageBox.Show(this, "Não foi possível salvar o tamanho:\n\n" + ex.Message, "FotoPrint", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        MontarCardsPresets();
        _carregando = true;
        _modoTamanho = 0;
        _segTamanho.Selecionado = SegDoModo(0);
        _carregando = false;
        SelecionarPreset(novo);
        MostrarModoTamanho();
        MessageBox.Show(this, $"\"{novo.Nome}\" foi salvo nos tamanhos prontos (em \"Meus tamanhos\").", "FotoPrint",
            MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    /// <summary>Resumo das opções que aparece com a seção "Opções da impressão" fechada.</summary>
    private void AtualizarResumoOpcoes()
    {
        var partes = new List<string> { _swCortar.Checked ? "Cortar" : "Foto inteira" };
        if (_swContorno.Checked) partes.Add("contorno");
        if (_swEspaco.Checked) partes.Add($"espaço {_numEspaco.Value:0.0}");
        if (_swLinhasBorda.Checked) partes.Add("linhas até a borda");
        partes.Add(_swMargem.Checked ? $"margem {_numMargem.Value:0.0} cm" : "⚠ SEM margem");
        _secaoOpcoes.ResumoAlerta = !_swMargem.Checked;
        _secaoOpcoes.Resumo = string.Join(" · ", partes);
    }

    /// <summary>Como esta foto vira pôster com as opções da aba Pôster (sem sobreposição: padrão Epson).</summary>
    private PlanoPoster? PlanoPara(int larguraPx, int alturaPx)
    {
        var papel = Papel.A4;
        var fisicas = MargensPara(papel);
        if (_posterPorTamanho)
            return MotorPoster.PorTamanho(larguraPx, alturaPx, papel, fisicas, Medidas.CmParaMm((double)_numLarguraFinal.Value), 0);
        return MotorPoster.PlanejarAutomatico(larguraPx, alturaPx, papel, fisicas,
            (int)_numColunas.Value, (int)_numLinhas.Value, 0, _swPosterCortar.Checked ? Encaixe.Preencher : Encaixe.Ajustar);
    }

    /// <summary>Cada foto da lista (com cópias e multiplicador) vira um pôster; junta todas as folhas em ordem.</summary>
    private void MontarFolhasPoster()
    {
        _folhasPoster.Clear();
        var fila = Fila.Montar(_itens.Select(i => (i, i.Copias)), (int)_multiplicador.Value);
        var planos = new Dictionary<ItemImagem, PlanoPoster?>();
        foreach (var item in fila)
        {
            if (!planos.TryGetValue(item, out var plano)) planos[item] = plano = PlanoPara(item.LarguraGirada, item.AlturaGirada);
            if (plano == null) continue;
            foreach (var folha in plano.Folhas) _folhasPoster.Add((item, plano, folha));
        }

        // Cards e resumo usam a primeira foto (ou uma foto 3:4 em pé, se a lista estiver vazia).
        var referencia = _itens.FirstOrDefault();
        int rl = referencia?.LarguraGirada ?? 3000, ra = referencia?.AlturaGirada ?? 4000;
        var fisicas = MargensPara(Papel.A4);
        var encaixe = _swPosterCortar.Checked ? Encaixe.Preencher : Encaixe.Ajustar;
        foreach (var card in _cardsPoster)
        {
            card.Plano = MotorPoster.PlanejarAutomatico(rl, ra, Papel.A4, fisicas, card.Preset.Colunas, card.Preset.Linhas, 0, encaixe);
            card.Selecionado = !_posterPorTamanho
                && ((card.Preset.Colunas == _numColunas.Value && card.Preset.Linhas == _numLinhas.Value)
                    || (card.Preset.Colunas == _numLinhas.Value && card.Preset.Linhas == _numColunas.Value));
        }

        double largura = (double)_numLarguraFinal.Value;
        _dicaAlturaPoster.Text = referencia == null
            ? "A altura segue a proporção da foto."
            : $"Altura: {Medidas.FormatarCm(Medidas.CmParaMm(largura) * ra / rl)} cm (segue a proporção da foto).";
        _dicaCortarPoster.Text = _swPosterCortar.Checked
            ? "A foto cobre todas as folhas; o que sobrar é cortado."
            : "A foto sai inteira; pode sobrar branco nas pontas.";

        var p = PlanoPara(rl, ra);
        _infoPoster.ForeColor = p == null ? Tema.Atual.Perigo : Tema.Atual.TextoDestaque;
        _infoPoster.Text = p == null
            ? "Não foi possível montar o pôster."
            : $"{(referencia == null ? "Ex.: foto 3:4 → " : "")}Pôster de {Medidas.FormatarTamanhoCm(p.AreaImagem.Largura, p.AreaImagem.Altura)}\n" +
              $"{p.Folhas.Count} folhas A4 {(p.FolhaDeitada ? "deitadas" : "em pé")} ({p.Colunas} na largura × {p.Linhas} na altura)" +
              (p.Colunas > 10 || p.Linhas > 10 ? "\n⚠ Muitas folhas: confira o tamanho." : "");
    }

    private ContextMenuStrip MontarMenuAlinhar()
    {
        var menu = new ContextMenuStrip { ShowImageMargin = false, ShowCheckMargin = true, Font = Tema.Fonte(10) };
        var aviso = new ToolStripMenuItem("Selecione uma ou mais peças") { Enabled = false };
        var itens = new List<(ToolStripMenuItem Item, Alinhamento Modo)>
        {
            (new("⇤  Alinhar à esquerda"), Alinhamento.Esquerda),
            (new("↔  Centralizar na horizontal"), Alinhamento.CentroHorizontal),
            (new("⇥  Alinhar à direita"), Alinhamento.Direita),
            (new("⤒  Alinhar no topo"), Alinhamento.Topo),
            (new("↕  Centralizar na vertical"), Alinhamento.Meio),
            (new("⤓  Alinhar na base"), Alinhamento.Base),
            (new("⋯  Distribuir na horizontal"), Alinhamento.DistribuirHorizontal),
            (new("⋮  Distribuir na vertical"), Alinhamento.DistribuirVertical),
        };
        // Referência: a folha ou as próprias peças (com 2 ou mais selecionadas, como no Canva).
        var refFolha = new ToolStripMenuItem("Em relação à folha");
        var refPecas = new ToolStripMenuItem("Entre as peças selecionadas");
        // Escolher a referência não fecha o menu (escolhe e já clica no alinhamento).
        bool manterAberto = false;
        menu.ItemClicked += (_, e) =>
        {
            if (e.ClickedItem != refFolha && e.ClickedItem != refPecas) return;
            _alinharEntrePecas = e.ClickedItem == refPecas;
            refPecas.Checked = _alinharEntrePecas;
            refFolha.Checked = !_alinharEntrePecas;
            manterAberto = true;
        };
        menu.Closing += (_, e) =>
        {
            if (manterAberto && e.CloseReason == ToolStripDropDownCloseReason.ItemClicked) e.Cancel = true;
            manterAberto = false;
        };
        var sobrepor = new ToolStripMenuItem("Peças podem ficar uma por cima da outra") { CheckOnClick = true };
        sobrepor.CheckedChanged += (_, _) =>
        {
            if (_preview.PermitirSobrepor == sobrepor.Checked) return;
            _preview.PermitirSobrepor = _config.PermitirSobrepor = sobrepor.Checked;
            SalvarConfig();
        };
        var desfazerFolha = new ToolStripMenuItem("↺  Voltar a folha ao original");
        desfazerFolha.Click += (_, _) => DesfazerEdicao();
        var soltarTudo = new ToolStripMenuItem("⟲  Arrumar todas as folhas sozinho");
        soltarTudo.Click += (_, _) => SoltarFolhasManuais();

        menu.Items.Add(aviso);
        menu.Items.Add(refPecas);
        menu.Items.Add(refFolha);
        var sepRef = new ToolStripSeparator();
        menu.Items.Add(sepRef);
        for (int i = 0; i < itens.Count; i++)
        {
            if (i is 3 or 6) menu.Items.Add(new ToolStripSeparator());
            var (item, modo) = itens[i];
            item.Click += (_, _) => AlinharSelecao(modo);
            menu.Items.Add(item);
        }
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(sobrepor);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(desfazerFolha);
        menu.Items.Add(soltarTudo);

        menu.Opening += (_, _) =>
        {
            int n = _preview.QuantidadeSelecionada;
            aviso.Visible = n == 0;
            bool entre = _alinharEntrePecas && n >= 2;
            refPecas.Visible = refFolha.Visible = sepRef.Visible = n >= 2;
            refPecas.Checked = entre;
            refFolha.Checked = !entre;
            sobrepor.Checked = _preview.PermitirSobrepor;
            foreach (var (item, modo) in itens)
                item.Enabled = modo is Alinhamento.DistribuirHorizontal or Alinhamento.DistribuirVertical ? n >= 3 : n >= 1;
            desfazerFolha.Enabled = PaginaTemAjustes(_paginaAtual);
            desfazerFolha.Visible = !PaginaManual(_paginaAtual);
            // Folhas manuais (peças levadas de uma folha para outra): voltar a arrumar tudo automaticamente.
            soltarTudo.Visible = _soltas && _itens.Any(i => i.Fixa);
            // Cores do tema (o menu padrão do Windows é sempre claro).
            var p = Tema.Atual;
            menu.BackColor = p.Superficie;
            foreach (ToolStripItem i in menu.Items) { i.BackColor = p.Superficie; i.ForeColor = p.Texto; }
        };
        return menu;
    }

    /// <summary>Alinhar com várias peças selecionadas: umas com as outras (padrão, como no Canva) ou com a folha.</summary>
    private bool _alinharEntrePecas = true;

    private void AlinharSelecao(Alinhamento modo)
    {
        bool entre = _alinharEntrePecas && _preview.QuantidadeSelecionada >= 2;
        if (!_preview.AlinharSelecao(modo, entre))
            MessageBox.Show(this,
                "Não dá para alinhar assim: as peças ficariam umas por cima das outras.\n" +
                "Afaste ou diminua alguma peça, ou ligue \"Peças podem ficar uma por cima da outra\" no menu Alinhar.",
                "FotoPrint", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    /// <summary>
    /// Retrato de tudo que muda a impressão (para Ctrl+Z / Ctrl+Y): fotos (ordem, cópias, enquadramento),
    /// tamanho escolhido, opções, ajustes à mão e pôster. Impressora e tema não entram.
    /// </summary>
    private sealed record EstadoTela(
        List<FotoNaLista> Itens,
        Preset Preset,
        bool Cortar, bool Contorno, bool Espaco, decimal EspacoCm, bool LinhasBorda, bool Margem, decimal MargemCm, decimal Multiplicador,
        Dictionary<(int Pagina, int Celula), Retangulo> Ajustes, Dictionary<(int Pagina, int Celula), double> Giros, string ChaveLayout,
        bool ModoPoster, decimal Colunas, decimal Linhas, bool PorTamanho, decimal LarguraFinal, bool PosterCortar, bool Emendas,
        ConfigLivre Livre, bool FrenteVersoLigado, bool MargemCurta, bool Verso180, int[]? Brancas = null);

    private const int LimiteHistorico = 80;
    private readonly List<EstadoTela> _historico = [];
    private int _posHistorico = -1;
    private bool _restaurando;
    /// <summary>Maior que zero = não registrar no histórico (ex.: enquanto adiciona várias fotos).</summary>
    private int _historicoSuspenso;
    /// <summary>Todas as fotos que já passaram pela lista (removidas podem voltar com Ctrl+Z).</summary>
    private readonly HashSet<ItemImagem> _todasAsFotos = [];
    private readonly Label _rotuloZoom;
    /// <summary>Peças movidas/redimensionadas à mão: (folha, célula) → nova posição.</summary>
    private readonly Dictionary<(int Pagina, int Celula), Retangulo> _ajustes = [];
    /// <summary>
    /// Peças giradas na folha: (folha, célula) → ângulo em graus (qualquer um). A moldura em _ajustes continua
    /// "reta" (tamanho original); o desenho gira a peça em volta do centro.
    /// </summary>
    private readonly Dictionary<(int Pagina, int Celula), double> _girosPeca = [];

    private void AtualizarCelulasPreview()
    {
        _preview.Celulas = CelulasDaPagina(_paginaAtual);
        _preview.GiroDasPecas = GiroDasPecas(_paginaAtual);
    }

    private IReadOnlyList<double>? GiroDasPecas(int pagina)
    {
        if (_layout == null || _frenteVerso) return null;
        if (PaginaManual(pagina))
        {
            var pecas = _paginas[pagina];
            return pecas.Any(i => i.GiroFixo != 0) ? pecas.Select(i => i.GiroFixo).ToList() : null;
        }
        if (_girosPeca.Count == 0) return null;
        var lista = new double[CelulasDaPagina(pagina).Count];
        foreach (var ((p, c), g) in _girosPeca)
            if (p == pagina && c < lista.Length) lista[c] = g;
        return lista;
    }

    private void DefinirGiro(int pagina, int celula, double giro, Retangulo moldura)
    {
        giro = ((giro % 360) + 360) % 360;
        if (PaginaManual(pagina))
        {
            if (celula >= _paginas[pagina].Count) return;
            var item = _paginas[pagina][celula];
            GravarMolduraFixa(item, moldura);
            item.GiroFixo = giro < 0.01 || giro > 359.99 ? 0 : giro;
            AtualizarMoldurasManuais(pagina);
            return;
        }
        _ajustes[(pagina, celula)] = moldura;
        if (giro < 0.01 || giro > 359.99) _girosPeca.Remove((pagina, celula));
        else _girosPeca[(pagina, celula)] = giro;
    }

    /// <summary>
    /// Gira as peças +90° na folha (moldura + foto), cada uma em volta do próprio centro.
    /// Nunca recusa: se girada não couber, diminui só o necessário e fica dentro da margem.
    /// </summary>
    private void GirarPecasNaFolha(IReadOnlyList<int> indices)
    {
        var celulas = CelulasDaPagina(_paginaAtual);
        int ocupadas = Math.Min(_preview.Pecas.Count, celulas.Count);
        foreach (var i in indices.Where(i => i >= 0 && i < ocupadas))
        {
            _girosPeca.TryGetValue((_paginaAtual, i), out var giro);
            giro += 90;
            DefinirGiro(_paginaAtual, i, giro, EdicaoPagina.CaberGirado(celulas[i], giro, _layout.AreaUtil));
        }
        AtualizarCelulasPreview();
        _preview.Invalidate();
        RegistrarEstado();
    }
    private string _chaveLayout = "";

    /// <summary>Número da janela (1, 2, 3...): aparece no título quando há mais de uma.</summary>
    private readonly int _numeroJanela;

    public MainForm(string[] arquivosIniciais) : this(arquivosIniciais, 1) { }

    public MainForm(string[] arquivosIniciais, int numeroJanela)
    {
        _numeroJanela = numeroJanela;
        // Todas as janelas usam a MESMA configuração (senão uma apagaria o que a outra gravou).
        _config = Janelas.Config ?? _arm.CarregarConfig();
        Tema.Definir(_config.TemaEscuro ?? Tema.WindowsEstaEscuro());
        CarregarCatalogo();

        Text = "FotoPrint — MC Serviços";
        Font = Tema.Fonte(10);
        // Os PCs da loja podem ter tela 1366 × 768: abre maximizado e aceita janela pequena.
        Size = new Size(1280, 720);
        MinimumSize = new Size(1000, 600);
        StartPosition = FormStartPosition.CenterScreen;
        WindowState = FormWindowState.Maximized;

        // Layout: UMA faixa em cima (marca, Arquivo, modos da prévia, ações), lista de imagens à esquerda, prévia no meio
        // (páginas e zoom flutuando nos cantos de baixo) e, à direita, tamanhos/opções com o cartão de impressão no pé.
        // Sem rodapé: a folha fica o maior possível (também em 1366 × 768).
        var raiz = _raiz = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 2, Margin = Padding.Empty };
        raiz.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, LarguraLista));
        raiz.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        raiz.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, LarguraLateral));
        raiz.RowStyles.Add(new RowStyle(SizeType.Absolute, AlturaCabecalho));
        raiz.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var dicas = new ToolTip();

        // ---------- Cabeçalho: marca, Arquivo, desfazer/refazer | modos da prévia | presets, configurações, tema ----------
        var cabecalho = _cabecalho = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty, Padding = new Padding(0, 0, 0, 1), Tag = "barra" };
        cabecalho.Paint += (_, e) => { using var pen = new Pen(Tema.Atual.BordaCartao); e.Graphics.DrawLine(pen, 0, cabecalho.Height - 1, cabecalho.Width, cabecalho.Height - 1); };
        var marca = new FlowLayoutPanel { Dock = DockStyle.Left, AutoSize = true, WrapContents = false, Padding = new Padding(20, 11, 0, 0) };
        marca.Controls.Add(new Label { Text = "FotoPrint", AutoSize = true, Font = Tema.Fonte(15, FontStyle.Bold), Margin = new Padding(0, 4, 0, 0) });
        var rotuloEmpresa = new Label { Text = "MC Serviços", AutoSize = true, Tag = "secundario", Font = Tema.Fonte(9), Margin = new Padding(6, 14, 18, 0) };
        marca.Controls.Add(rotuloEmpresa);
        var btnArquivo = new Botao { Text = "📁  Arquivo  ▾", Width = 120, Height = 40, Estilo = EstiloBotao.Fantasma, Margin = new Padding(0, 0, 8, 0) };
        var menuArquivo = MontarMenuArquivo();
        btnArquivo.Click += (_, _) => menuArquivo.Show(btnArquivo, 0, btnArquivo.Height + 2);
        dicas.SetToolTip(btnArquivo, "Novo, abrir e salvar projeto, exportar PDF");
        _btnDesfazer = new Botao { Text = "↶", Width = 42, Height = 40, Estilo = EstiloBotao.Fantasma, Margin = Padding.Empty, Font = Tema.Fonte(13) };
        _btnRefazer = new Botao { Text = "↷", Width = 42, Height = 40, Estilo = EstiloBotao.Fantasma, Margin = Padding.Empty, Font = Tema.Fonte(13) };
        dicas.SetToolTip(_btnDesfazer, "Desfazer (Ctrl+Z)");
        dicas.SetToolTip(_btnRefazer, "Refazer (Ctrl+Y)");
        marca.Controls.AddRange([btnArquivo, _btnDesfazer, _btnRefazer]);

        var acoes = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, WrapContents = false, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(0, 11, 14, 0) };
        _btnTema = new Botao { Estilo = EstiloBotao.Fantasma, Width = 42, Height = 40, Font = Tema.Fonte(12), Margin = Padding.Empty };
        _dicaTema = dicas;
        var btnConfig = new Botao { Text = "⚙  Configurações", Width = 146, Height = 40, Estilo = EstiloBotao.Fantasma, Margin = new Padding(0, 0, 2, 0) };
        var btnPresets = new Botao { Text = "☰  Gerenciar presets", Width = 168, Height = 40, Estilo = EstiloBotao.Fantasma, Margin = new Padding(0, 0, 2, 0) };
        dicas.SetToolTip(btnPresets, "Gerenciar presets: criar, editar, exportar e importar tamanhos");
        dicas.SetToolTip(btnConfig, "Configurações");
        btnConfig.Click += (_, _) =>
        {
            using var f = new ConfiguracoesForm(_config, SalvarConfig);
            f.ShowDialog(this);
        };
        var btnTelaCheia = new Botao { Text = "⛶", Width = 42, Height = 40, Estilo = EstiloBotao.Fantasma, Font = Tema.Fonte(12), Margin = Padding.Empty };
        dicas.SetToolTip(btnTelaCheia, "Tela cheia (F11)");
        btnTelaCheia.Click += (_, _) => AlternarTelaCheia();
        // Com a lateral direita escondida, o Imprimir (que mora no pé dela) aparece aqui em cima.
        _btnImprimirTopo = new Botao { Text = "🖨  Imprimir", Width = 130, Height = 40, Estilo = EstiloBotao.Primario, Margin = new Padding(8, 0, 0, 0), Visible = false };
        dicas.SetToolTip(_btnImprimirTopo, "Imprimir (Ctrl+P): mostra um resumo antes");
        acoes.Controls.AddRange([_btnImprimirTopo, _btnTema, btnTelaCheia, btnConfig, btnPresets]);

        // Meio da faixa: « (lista) | Mover foto, Editar página, Alinhar... (ou Pôster inteiro | Folha a folha) | » (lateral)
        var barra = _barraCentro = new Panel { Dock = DockStyle.Fill, Padding = new Padding(4, 11, 4, 11) };
        var barraEdicao = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Padding = new Padding(6, 0, 0, 0) };
        _swMoverFoto = new Interruptor { Text = "Mover foto", Margin = new Padding(0, 3, 12, 0) };
        _swEditar = new Interruptor { Text = "Editar página", Margin = new Padding(0, 3, 10, 0) };
        _btnAcaoEdicao = new Botao { Estilo = EstiloBotao.Fantasma, Width = 160, Height = 40, Visible = false };
        dicas.SetToolTip(_swMoverFoto, "Ligado: arraste uma foto para escolher a parte que aparece dentro do quadro.");
        dicas.SetToolTip(_swEditar,
            "Ligado: clique numa peça para selecionar, arraste para mover, puxe os cantos para mudar o tamanho.\n" +
            "Ctrl + clique ou arrastar no fundo: selecionar várias.  Ctrl+A: todas.\n" +
            "Setas: ajuste fino (Shift = 0,5 cm).  Ctrl+Z / Ctrl+Y: desfazer / refazer.\n" +
            "Ctrl+C / Ctrl+V: copiar / colar.  Ctrl+D: duplicar.  Delete: remover.  Botão direito: menu da foto.\n" +
            "Duplo clique numa foto: recortar.");
        _btnAlinhar = new Botao { Text = "Alinhar  ▾", Width = 100, Height = 40, Visible = false, Margin = new Padding(0, 0, 6, 0) };
        dicas.SetToolTip(_btnAlinhar, "Alinhar ou distribuir as peças selecionadas, em relação à folha.");
        _menuAlinhar = MontarMenuAlinhar();
        _btnAlinhar.Click += (_, _) => _menuAlinhar.Show(_btnAlinhar, 0, _btnAlinhar.Height + 2);
        // Só no modo pôster: ver o pôster inteiro ou folha por folha.
        _segVisao = new Segmentado { Opcoes = ["Pôster inteiro", "Folha a folha"], Width = 236, Height = 40, Visible = false, Margin = Padding.Empty };
        _segVisao.Escolheu += (_, _) => { _visaoGeral = _segVisao.Selecionado == 0; IrParaPagina(_paginaAtual); };
        barraEdicao.Controls.AddRange([_swMoverFoto, _swEditar, _btnAlinhar, _btnAcaoEdicao, _segVisao]);
        // « » : recolher/mostrar a lista de imagens e a lateral de tamanhos (prévia maior).
        _btnLista = new Botao { Width = 36, Height = 40, Dock = DockStyle.Left, Estilo = EstiloBotao.Fantasma, Font = Tema.Fonte(16, FontStyle.Bold) };
        _btnLateral = new Botao { Width = 36, Height = 40, Dock = DockStyle.Right, Estilo = EstiloBotao.Fantasma, Font = Tema.Fonte(16, FontStyle.Bold) };
        _listaAberta = !_config.ListaRecolhida;
        _lateralAberta = !_config.LateralRecolhida;
        _btnLista.Click += (_, _) => { _listaAberta = !_listaAberta; _config.ListaRecolhida = !_listaAberta; AplicarLaterais(); SalvarConfig(); };
        _btnLateral.Click += (_, _) => { _lateralAberta = !_lateralAberta; _config.LateralRecolhida = !_lateralAberta; AplicarLaterais(); SalvarConfig(); };
        _dicasLaterais = dicas;
        barra.Controls.Add(barraEdicao);
        barra.Controls.Add(_btnLista);
        barra.Controls.Add(_btnLateral);
        cabecalho.Controls.Add(barra);
        cabecalho.Controls.Add(acoes);
        cabecalho.Controls.Add(marca);
        barra.BringToFront(); // o meio ocupa o que sobra entre a marca e as ações

        // Tela estreita (1366): "Gerenciar presets" e "Configurações" viram só ícone, sem o "MC Serviços".
        bool? compacto = null;
        void ConferirCabecalho()
        {
            if (!_escalada) return;
            // Quanto a faixa precisa com os textos inteiros (no pior caso do meio: Editar página com Alinhar e o botão de ação).
            int marcaInteira = marca.PreferredSize.Width + (rotuloEmpresa.Visible ? 0 : rotuloEmpresa.PreferredSize.Width + rotuloEmpresa.Margin.Horizontal);
            int acoesInteiras = acoes.Controls.Cast<Control>().Where(x => x.Visible && x != btnPresets && x != btnConfig).Sum(x => x.Width + x.Margin.Horizontal)
                                + Med(168 + 146 + 4) + acoes.Padding.Horizontal;
            int meio = _swMoverFoto.Width + _swMoverFoto.Margin.Horizontal + _swEditar.Width + _swEditar.Margin.Horizontal
                       + Med(106 + 166 + 36 + 36 + 6 + 8 + 16);
            bool c = cabecalho.Width < marcaInteira + acoesInteiras + meio;
            if (c == compacto || !_escalada) return;
            compacto = c;
            rotuloEmpresa.Visible = !c;
            btnPresets.Text = c ? "☰" : "☰  Gerenciar presets";
            btnPresets.Width = Med(c ? 42 : 168);
            btnConfig.Text = c ? "⚙" : "⚙  Configurações";
            btnConfig.Width = Med(c ? 42 : 146);
        }
        cabecalho.Resize += (_, _) => ConferirCabecalho();
        _btnImprimirTopo.VisibleChanged += (_, _) => ConferirCabecalho();

        // ---------- Esquerda: imagens ----------
        var esquerda = _painelEsquerdo = new Panel { Dock = DockStyle.Fill, Margin = new Padding(16, 12, 6, 0) };
        var btnAdicionar = new Botao { Text = "+  Adicionar imagens", Dock = DockStyle.Top, Height = 48, Font = Tema.Fonte(10.5f, FontStyle.Bold) };
        dicas.SetToolTip(btnAdicionar, "Fotos ou PDF. Também dá para arrastar fotos, PDFs e pastas para a janela.");
        _resumoLista = new Label { Dock = DockStyle.Bottom, Height = 46, TextAlign = ContentAlignment.MiddleLeft, Tag = "secundario" };
        _listaImagens = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            Padding = new Padding(0, 12, 0, 0),
        };
        _listaImagens.Resize += (_, _) => AjustarLarguraLinhas();
        _btnCompletar = new Botao { Text = "Completar folha", Dock = DockStyle.Bottom, Height = 44, Enabled = false };
        dicas.SetToolTip(_btnCompletar, "Aumenta as cópias da última foto da lista até a última folha ficar cheia.");
        _btnCompletar.Click += (_, _) => CompletarFolha();
        _rolagemLista = new RolagemFina(_listaImagens) { Dock = DockStyle.Fill };
        _listaImagens.HorizontalScroll.Maximum = 0;
        esquerda.Controls.Add(_rolagemLista);
        // Com aviso ("⚠ ...") o resumo ocupa mais linhas.
        _resumoLista.TextChanged += (_, _) => _resumoLista.Height = Med(_resumoLista.Text.Contains((char)10) ? 70 : 46);
        esquerda.Controls.Add(_resumoLista);
        // Multiplicar a lista inteira (antes ficava no rodapé): perto das cópias, que é o que ele muda.
        _multiplicador = new NumericUpDown { Minimum = 1, Maximum = 99, Value = 1, Width = 60, Anchor = AnchorStyles.Right, Margin = Padding.Empty };
        dicas.SetToolTip(_multiplicador, "Multiplica a lista inteira (ex.: ×2 = tudo em dobro).");
        // Tabela (e não Panel): a moldura do campo é desenhada pelo pai, em volta dele, e precisa da margem.
        var linhaMult = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = 50, ColumnCount = 2, RowCount = 1, Padding = new Padding(0, 0, 2, 4) };
        linhaMult.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        linhaMult.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        linhaMult.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var rotuloMult = new Label { Text = "Multiplicar a lista ×", AutoSize = true, Anchor = AnchorStyles.Left, Margin = Padding.Empty };
        dicas.SetToolTip(rotuloMult, "Multiplica a lista inteira (ex.: ×2 = tudo em dobro).");
        linhaMult.Controls.Add(rotuloMult, 0, 0);
        linhaMult.Controls.Add(_multiplicador, 1, 0);
        esquerda.Controls.Add(linhaMult);
        esquerda.Controls.Add(_btnCompletar);
        esquerda.Controls.Add(btnAdicionar);
        var tituloImagens = Titulo("Imagens");
        tituloImagens.Height = 34;
        esquerda.Controls.Add(tituloImagens);

        // ---------- Centro: só a prévia; páginas (canto esquerdo) e zoom (canto direito) flutuam embaixo ----------
        var centro = _centro = new Panel { Dock = DockStyle.Fill, Margin = new Padding(6, 10, 6, 10) };
        _preview = new PreviewPagina { Dock = DockStyle.Fill, PermitirSobrepor = _config.PermitirSobrepor };

        var barraPaginas = _barraPaginas = new BarraFlutuante();
        _btnAnterior = new Botao { Text = "◀", Width = 36, Height = 36, Estilo = EstiloBotao.Fantasma, Margin = Padding.Empty };
        _btnProxima = new Botao { Text = "▶", Width = 36, Height = 36, Estilo = EstiloBotao.Fantasma, Margin = Padding.Empty };
        _rotuloPagina = new Label { AutoSize = true, MinimumSize = new Size(96, 36), TextAlign = ContentAlignment.MiddleCenter, Font = Tema.Fonte(10), Margin = Padding.Empty, Padding = new Padding(4, 0, 4, 0) };
        dicas.SetToolTip(_btnAnterior, "Folha anterior (rodinha do mouse)");
        dicas.SetToolTip(_btnProxima, "Próxima folha (rodinha do mouse)");
        _btnAnterior.Click += (_, _) => IrParaPagina(PaginaNaTela - 1, rolar: true);
        _btnProxima.Click += (_, _) => IrParaPagina(PaginaNaTela + 1, rolar: true);
        // Como no Canva: folha nova em branco e duplicar a folha, ao lado da troca de folhas.
        _btnNovaFolha = new Botao { Text = "＋", Width = 36, Height = 36, Estilo = EstiloBotao.Fantasma, Margin = new Padding(6, 0, 0, 0) };
        _btnDuplicarFolha = new Botao { Text = "⧉", Width = 36, Height = 36, Estilo = EstiloBotao.Fantasma, Margin = Padding.Empty };
        dicas.SetToolTip(_btnNovaFolha, "Nova folha em branco abaixo desta (Ctrl+Enter) — no modo Livre");
        dicas.SetToolTip(_btnDuplicarFolha, "Duplicar esta folha (Ctrl+Shift+D)");
        _btnNovaFolha.Click += (_, _) => NovaFolhaEmBranco();
        _btnDuplicarFolha.Click += (_, _) => DuplicarFolha();
        barraPaginas.Controls.AddRange([_btnAnterior, _rotuloPagina, _btnProxima, _btnNovaFolha, _btnDuplicarFolha]);
        _preview.Controls.Add(barraPaginas);

        // Zoom: barrinha flutuando no canto da prévia (não gasta altura da tela).
        var barraZoom = _barraZoom = new BarraFlutuante();
        var btnMenos = new Botao { Text = "−", Width = 36, Height = 36, Estilo = EstiloBotao.Fantasma, Margin = Padding.Empty };
        _rotuloZoom = new Label { Width = 56, Height = 36, TextAlign = ContentAlignment.MiddleCenter, Tag = "secundario", Margin = Padding.Empty };
        var btnMais = new Botao { Text = "+", Width = 36, Height = 36, Estilo = EstiloBotao.Fantasma, Margin = Padding.Empty };
        var btnAjustar = new Botao { Text = "⤢", Width = 36, Height = 36, Estilo = EstiloBotao.Fantasma, Margin = new Padding(2, 0, 0, 0) };
        dicas.SetToolTip(btnMenos, "Afastar (Ctrl + rodinha para trás, ou Ctrl −)");
        dicas.SetToolTip(btnMais, "Aproximar (Ctrl + rodinha para frente, ou Ctrl +)");
        dicas.SetToolTip(btnAjustar, "Ver a folha inteira (Ctrl 0)");
        btnMenos.Click += (_, _) => _preview.DefinirZoom(_preview.Zoom / 1.25f);
        btnMais.Click += (_, _) => _preview.DefinirZoom(_preview.Zoom * 1.25f);
        btnAjustar.Click += (_, _) => _preview.DefinirZoom(1f);
        barraZoom.Controls.AddRange([btnMenos, _rotuloZoom, btnMais, btnAjustar]);
        _preview.Controls.Add(barraZoom);
        void PosicionarFlutuantes()
        {
            int folga = Tema.E(14);
            // Prévia estreita: "1 / 3" no lugar de "Página 1 de 3" e o zoom sem o "100%", para as duas caberem.
            bool curta = _preview.Width < Tema.E(300 + 230) + 3 * folga;
            if (curta != _paginaCurta && _escalada)
            {
                _paginaCurta = curta;
                _rotuloZoom.Visible = !curta;
                BeginInvoke(() => { if (_modoPoster) IrParaPagina(_paginaAtual); else AtualizarRotuloPagina(); });
            }
            barraZoom.Location = new Point(_preview.Width - barraZoom.Width - folga, _preview.Height - barraZoom.Height - folga);
            barraPaginas.Location = new Point(folga, _preview.Height - barraPaginas.Height - folga);
            // A folha desvia das duas barrinhas (quando chegaria nos cantos de baixo).
            _preview.LarguraFlutuantes = Math.Max(barraZoom.Width, barraPaginas.Width) + folga;
        }
        _preview.Resize += (_, _) => PosicionarFlutuantes();
        barraZoom.SizeChanged += (_, _) => PosicionarFlutuantes();
        barraPaginas.SizeChanged += (_, _) => PosicionarFlutuantes();

        centro.Controls.Add(_preview);

        // ---------- Direita: Fotos | Frente/verso | Pôster, e o cartão de impressão fixo no pé ----------
        var direita = _painelDireito = new Panel { Dock = DockStyle.Fill, Margin = new Padding(6, 12, 10, 10) };
        _segModo = new Segmentado { Opcoes = ["📷 Fotos", "Frente/verso", "🖼 Pôster"], Dock = DockStyle.Top, Height = 46 };
        _segModo.Escolheu += (_, _) => AlternarModo(_segModo.Selecionado);
        var espaco = new Panel { Dock = DockStyle.Top, Height = 12 };

        _conteudoFotos = MontarPainelFotos();
        _conteudoPoster = MontarPainelPoster();
        _conteudoPoster.Visible = false;

        // Cartão de impressão: só a impressora e o Imprimir. Preferências da impressora e papel ficam na confirmação.
        var cartaoImprimir = new TableLayoutPanel
        {
            Dock = DockStyle.Bottom, ColumnCount = 1, RowCount = 2, Height = 118,
            Padding = new Padding(12, 12, 12, 12), Margin = Padding.Empty, Tag = "superficie",
        };
        cartaoImprimir.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        foreach (var h in new[] { 44, 50 }) cartaoImprimir.RowStyles.Add(new RowStyle(SizeType.Absolute, h));
        _cmbImpressora = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill, Margin = new Padding(0, 2, 0, 4) };
        dicas.SetToolTip(_cmbImpressora, "Impressora (as preferências dela ficam no Imprimir)");
        _btnImprimir = new Botao { Text = "🖨  Imprimir", Dock = DockStyle.Fill, Estilo = EstiloBotao.Primario, Font = Tema.Fonte(12.5f, FontStyle.Bold), Margin = new Padding(0, 2, 0, 0) };
        dicas.SetToolTip(_btnImprimir, "Imprimir (Ctrl+P): mostra um resumo antes");
        _btnImprimir.EnabledChanged += (_, _) => _btnImprimirTopo.Enabled = _btnImprimir.Enabled;
        cartaoImprimir.Controls.Add(_cmbImpressora, 0, 0);
        cartaoImprimir.Controls.Add(_btnImprimir, 0, 1);
        var espacoImprimir = new Panel { Dock = DockStyle.Bottom, Height = 10 };

        direita.Controls.Add(_conteudoFotos);
        direita.Controls.Add(_conteudoPoster);
        direita.Controls.Add(espaco);
        direita.Controls.Add(_segModo);
        direita.Controls.Add(espacoImprimir);
        direita.Controls.Add(cartaoImprimir);

        raiz.Controls.Add(cabecalho, 0, 0);
        raiz.SetColumnSpan(cabecalho, 3);
        raiz.Controls.Add(esquerda, 0, 1);
        raiz.Controls.Add(centro, 1, 1);
        raiz.Controls.Add(direita, 2, 1);
        Controls.Add(raiz);
        if (_config.LarguraLista > 0) _larguraLista = Math.Clamp(_config.LarguraLista, ListaMin, ListaMax);
        if (_config.LarguraLateral > 0) _larguraLateral = Math.Clamp(_config.LarguraLateral, LateralMin, LateralMax);
        PrepararDivisorasLaterais();
        AplicarLaterais();

        // ---------- Estado inicial ----------
        MontarCardsPresets();
        CarregarImpressoras();

        btnAdicionar.Click += async (_, _) => await EscolherArquivos();
        btnPresets.Click += (_, _) => AbrirEditor();
        _btnTema.Click += (_, _) => AlternarTema();
        _btnImprimir.Click += (_, _) => Imprimir();
        _btnImprimirTopo.Click += (_, _) => Imprimir();
        _cmbImpressora.SelectedIndexChanged += (_, _) =>
        {
            _config.UltimaImpressora = ImpressoraSelecionada;
            SalvarConfig();
            Recalcular();
        };
        // Chaves que o programa lembra (a margem de segurança não: sempre começa ligada).
        _swEspaco.Checked = _config.UsarEspacamento;
        _numEspaco.Value = Math.Clamp((decimal)Math.Round(_config.EspacamentoCm, 1), _numEspaco.Minimum, _numEspaco.Maximum);
        _numEspaco.Enabled = _swEspaco.Checked;
        _swCortar.CheckedChanged += (_, _) => OpcoesAlteradas();
        _swContorno.CheckedChanged += (_, _) => { if (!_carregando) Recalcular(); };
        _swJuntar.CheckedChanged += (_, _) => { if (!_carregando) Recalcular(); };
        _swEspaco.CheckedChanged += (_, _) => { _numEspaco.Enabled = _swEspaco.Checked; OpcoesAlteradas(); };
        _numEspaco.ValueChanged += (_, _) => OpcoesAlteradas();
        _swMargem.CheckedChanged += (_, _) => { _numMargem.Enabled = _swMargem.Checked; if (!_carregando) Recalcular(); };
        _numMargem.ValueChanged += (_, _) => { if (!_carregando) Recalcular(); };
        _multiplicador.ValueChanged += (_, _) => { if (!_carregando) Recalcular(); };

        // Linhas até a borda: sempre começa desligada (não é lembrada).
        _swLinhasBorda.CheckedChanged += (_, _) =>
        {
            _preview.LinhasAteBorda = _swLinhasBorda.Checked;
            _preview.Invalidate();
            RegistrarEstado();
        };
        _swMoverFoto.CheckedChanged += (_, _) => { if (_swMoverFoto.Checked) _swEditar.Checked = false; AtualizarModo(); };
        _swEditar.CheckedChanged += (_, _) => { if (_swEditar.Checked) _swMoverFoto.Checked = false; AtualizarModo(); };
        // Abre editando a página (pedido da loja): clicar já seleciona, arrastar já move.
        _swEditar.Checked = true;
        _btnAcaoEdicao.Click += (_, _) => DesfazerEdicao();
        _btnDesfazer.Click += (_, _) => Desfazer();
        _btnRefazer.Click += (_, _) => Refazer();
        _preview.CelulasAlteradas += novos =>
        {
            if (PaginaManual(_paginaAtual))
            {
                // Folha manual: a posição fica na própria peça.
                var pecas = _paginas[_paginaAtual];
                foreach (var (indice, r) in novos) if (indice < pecas.Count) GravarMolduraFixa(pecas[indice], r);
                AtualizarMoldurasManuais(_paginaAtual);
            }
            else foreach (var (indice, r) in novos) _ajustes[(_paginaAtual, indice)] = r;
            AtualizarCelulasPreview();
            _preview.Invalidate();
            // A medida na lista acompanha enquanto arrasta a alça (como o L × A do Canva).
            if (_soltas && novos.Count == 1)
                foreach (var (indice, r) in novos)
                    if (indice < _preview.Pecas.Count
                        && _listaImagens.Controls.OfType<LinhaImagem>().FirstOrDefault(l => l.Item == _preview.Pecas[indice]) is { } linha)
                        linha.MostrarMedida(r.Largura, r.Altura);
        };
        _preview.Esticou += esticadas => _esticadas = (_paginaAtual, esticadas);
        _preview.EdicaoConcluida += AoConcluirEdicao;
        _preview.SelecaoMudou += () => { MarcarLinhasSelecionadas(); MostrarLinhaSelecionada(); };
        _preview.RolarPagina += direcao => IrParaPagina(_paginaAtual + direcao);
        // Folhas uma embaixo da outra (como no Canva): clicar numa folha a torna a ativa; o rótulo segue a do meio da tela.
        _preview.DadosDaPagina = p => p >= 0 && p < _paginas.Count ? (_paginas[p], CelulasDaPagina(p), GiroDasPecas(p)) : ([], [], null);
        _preview.PaginaAtivada += p => IrParaPagina(p);
        _preview.PaginaVisivelMudou += _ => AtualizarRotuloPagina();
        _preview.MoverParaFolha += MoverEntreFolhas;
        _preview.MenuPeca += (indices, ponto) => MostrarMenuPeca(indices, ponto);
        _preview.MenuFolha += MostrarMenuFolha;
        _preview.GiroAlterado += (indice, giro, moldura) =>
        {
            DefinirGiro(_paginaAtual, indice, giro, moldura);
            AtualizarCelulasPreview();
            _preview.Invalidate();
        };
        _preview.ZoomMudou += AtualizarZoom;
        _preview.RecorteAplicado += AplicarRecorte;
        AtualizarZoom();

        // Sempre abre na folha inteira, com a foto sem cortes (como o "Imprimir Imagens" do Windows).
        SelecionarPreset(_presets.FirstOrDefault(p => p.Nome == PresetsFabrica.Inicial) ?? _presets[0]);
        // Abre no modo livre: cada foto com a sua medida (o "Folha A4 inteira" fica como último pronto).
        _modoTamanho = ModoElementos;
        _segTamanho.Selecionado = SegDoModo(ModoElementos);
        MostrarModoTamanho();
        _carregando = false;
        Recalcular();
        _estadoInicial = CapturarEstado(); // o "Novo" volta para cá
        AtualizarTitulo(); // "janela 2", "janela 3"... quando há mais de uma

        AtualizarTextoTema();
        Tema.Escalar(this);
        _escalada = true;
        AplicarLaterais();
        Tema.Aplicar(this);

        // Arrastar fotos/pastas do Windows para qualquer parte da janela.
        AllowDrop = true;
        DragEnter += (_, e) => AoArrastarPorCima(e);
        DragOver += (_, e) => AoArrastarPorCima(e);
        DragDrop += (_, e) => AoSoltar(e);
        _listaImagens.AllowDrop = true;
        _listaImagens.DragEnter += (_, e) => AoArrastarPorCima(e);
        _listaImagens.DragOver += (_, e) => AoArrastarPorCima(e);
        _listaImagens.DragDrop += (_, e) => AoSoltar(e);

        _dicaVazia = new Label
        {
            Text = "Arraste as fotos para cá\nou clique em \"Adicionar imagens\".\n\n" +
                   "No Windows, também dá para clicar com o botão direito nas fotos " +
                   "e escolher \"Imprimir com FotoPrint\" (ative em Configurações).",
            AutoSize = false,
            Height = Tema.E(220),
            TextAlign = ContentAlignment.MiddleCenter,
            Tag = "secundario",
            Margin = new Padding(0, 20, 0, 0),
        };
        _listaImagens.Controls.Add(_dicaVazia);
        Tema.Aplicar(_dicaVazia);

        _timerChegada = new System.Windows.Forms.Timer { Interval = 400 };
        _timerChegada.Tick += async (_, _) =>
        {
            _timerChegada.Stop();
            var lote = _pendentes.ToList();
            _pendentes.Clear();
            if (lote.Count > 0) await AdicionarArquivos(lote);
        };

        Shown += (_, _) =>
        {
            LerMargensDasOutrasImpressoras();
            if (_arm.Avisos.Count > 0)
                MessageBox.Show(this, string.Join("\n\n", _arm.Avisos), "FotoPrint", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            if (arquivosIniciais.Length > 0)
                ReceberArquivos(arquivosIniciais);
        };
    }

    private readonly Label _dicaVazia;
    private readonly Botao _btnCompletar;

    private void CompletarFolha()
    {
        var linhas = _listaImagens.Controls.OfType<LinhaImagem>().ToList();
        var ultima = _frenteVerso
            ? (linhas.Count >= 2 ? linhas[(linhas.Count / 2 - 1) * 2] : null)
            : linhas.LastOrDefault();
        if (ultima == null) return;
        int total = _frenteVerso ? PecasFrente() : _paginas.Sum(p => p.Count);
        int mult = (int)_multiplicador.Value;
        int extra = Fila.CopiasParaCompletar(total, _layout.PorFolha, mult);
        if (extra == 0)
        {
            if (Fila.PecasFaltando(total, _layout.PorFolha) > 0)
                MessageBox.Show(this,
                    $"Com o multiplicador ×{mult}, cada cópia a mais vira {mult} peças e passaria para uma folha nova.\n" +
                    "Volte o multiplicador para ×1 ou ajuste as cópias à mão.",
                    "FotoPrint", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        ultima.DefinirCopias(ultima.Item.Copias + extra); // recalcula pelo evento de cópias
        IrParaPagina(_frenteVerso ? Math.Max(0, _paginas.Count - 2) : _paginas.Count - 1, rolar: true);
    }

    /// <summary>Frente e verso: quantos cartões (peças das folhas da FRENTE).</summary>
    private int PecasFrente() => _paginas.Where((_, i) => i % 2 == 0).Sum(p => p.Count);
    private readonly System.Windows.Forms.Timer _timerChegada;
    private readonly List<string> _pendentes = [];

    // ---------------- Edição da página, zoom ----------------

    /// <summary>Posição das peças na folha, com os ajustes feitos à mão (se houver).</summary>
    private IReadOnlyList<Retangulo> CelulasDaPagina(int pagina)
    {
        // Frente e verso: peças sempre na grade; no verso, cada peça fica exatamente atrás da sua frente.
        if (_frenteVerso)
            return pagina % 2 == 0 ? _layout.Celulas : _layout.Celulas.Select(c => FrenteVerso.NoVerso(c, _layout.Papel, _uniao)).ToList();
        IReadOnlyList<Retangulo> base_ = _soltas
            ? (pagina >= 0 && pagina < _moldurasLivres.Count ? _moldurasLivres[pagina] : [])
            : _layout.Celulas;
        if (_ajustes.Count == 0) return base_;
        var lista = base_.ToList();
        for (int i = 0; i < lista.Count; i++)
            if (_ajustes.TryGetValue((pagina, i), out var r)) lista[i] = r;
        return lista;
    }

    private bool PaginaTemAjustes(int pagina) => _ajustes.Keys.Any(k => k.Pagina == pagina);

    /// <summary>Folha manual: refaz as molduras dela a partir das peças (depois de mover/girar na tela).</summary>
    private void AtualizarMoldurasManuais(int pagina)
    {
        if (pagina >= 0 && pagina < _moldurasLivres.Count)
            _moldurasLivres[pagina] = _paginas[pagina].Select(i => i.MolduraFixa).ToList();
    }

    /// <summary>Volta tudo para o arrumado automático (desfaz as folhas manuais).</summary>
    private void SoltarFolhasManuais()
    {
        foreach (var item in _itens) item.FolhaFixa = -1;
        _preview.LimparSelecao();
        RecriarLinhas();
        Recalcular();
    }

    private void AtualizarModo()
    {
        _preview.Modo = _swMoverFoto.Checked ? ModoEdicao.MoverFoto
                      : _swEditar.Checked ? ModoEdicao.Layout
                      : ModoEdicao.Nenhum;
        AtualizarBarraEdicao();
    }

    // ---------------- Desfazer / refazer ----------------

    private EstadoTela CapturarEstado() => new(
        _itens.Select(FotoNaLista.De).ToList(),
        _presetAtual,
        _swCortar.Checked, _swContorno.Checked, _swEspaco.Checked, _numEspaco.Value, _swLinhasBorda.Checked, _swMargem.Checked, _numMargem.Value,
        _multiplicador.Value,
        new Dictionary<(int, int), Retangulo>(_ajustes), new Dictionary<(int, int), double>(_girosPeca), _chaveLayout,
        _modoPoster, _numColunas.Value, _numLinhas.Value, _posterPorTamanho, _numLarguraFinal.Value,
        _swPosterCortar.Checked, _swEmendas.Checked, LivreAtual(), _frenteVerso, _uniao == UniaoMargem.Curta, _verso180Manual,
        [.. _folhasEmBranco.Order()]);

    private static bool Iguais(EstadoTela a, EstadoTela b) =>
        a.Itens.SequenceEqual(b.Itens)
        && (a.Brancas ?? []).SequenceEqual(b.Brancas ?? [])
        // Tamanho livre: o preset é refeito a cada mudança; vale comparar as opções dele.
        && a.Livre == b.Livre
        && (a.FrenteVersoLigado, a.MargemCurta, a.Verso180) == (b.FrenteVersoLigado, b.MargemCurta, b.Verso180)
        && (a.Livre.Modo != 0 || ReferenceEquals(a.Preset, b.Preset))
        && (a.Cortar, a.Contorno, a.Espaco, a.EspacoCm, a.LinhasBorda, a.Margem, a.MargemCm, a.Multiplicador)
           == (b.Cortar, b.Contorno, b.Espaco, b.EspacoCm, b.LinhasBorda, b.Margem, b.MargemCm, b.Multiplicador)
        && a.Ajustes.Count == b.Ajustes.Count
        && a.Ajustes.All(kv => b.Ajustes.TryGetValue(kv.Key, out var r) && r == kv.Value)
        && a.Giros.Count == b.Giros.Count
        && a.Giros.All(kv => b.Giros.TryGetValue(kv.Key, out var gb) && gb == kv.Value)
        && (a.ModoPoster, a.Colunas, a.Linhas, a.PorTamanho, a.LarguraFinal, a.PosterCortar, a.Emendas)
           == (b.ModoPoster, b.Colunas, b.Linhas, b.PorTamanho, b.LarguraFinal, b.PosterCortar, b.Emendas);

    /// <summary>Guarda o estado atual no histórico, se mudou desde o último (chamado depois de cada mudança).</summary>
    private void RegistrarEstado()
    {
        if (_restaurando || _carregando || _historicoSuspenso > 0 || _presetAtual == null) return;
        var agora = CapturarEstado();
        if (_posHistorico >= 0 && Iguais(_historico[_posHistorico], agora)) return;
        // Mudou depois de um Ctrl+Z: o que estava "à frente" deixa de valer.
        if (_posHistorico < _historico.Count - 1)
            _historico.RemoveRange(_posHistorico + 1, _historico.Count - _posHistorico - 1);
        _historico.Add(agora);
        if (_historico.Count > LimiteHistorico) _historico.RemoveAt(0);
        _posHistorico = _historico.Count - 1;
        AtualizarBarraEdicao();
        AtualizarTitulo(); // "•" no título quando o projeto aberto tem mudanças
    }

    private void Desfazer()
    {
        if (_posHistorico <= 0) return;
        _posHistorico--;
        Restaurar(_historico[_posHistorico]);
    }

    private void Refazer()
    {
        if (_posHistorico >= _historico.Count - 1) return;
        _posHistorico++;
        Restaurar(_historico[_posHistorico]);
    }

    private void Restaurar(EstadoTela e)
    {
        _restaurando = true;
        bool antes = _carregando;
        _carregando = true;
        try
        {
            // Fotos: refaz a lista na ordem guardada, com cópias e enquadramento.
            _itens.Clear();
            foreach (var f in e.Itens)
            {
                f.AplicarNoItem();
                _itens.Add(f.Item);
            }
            RecriarLinhas();

            _presetAtual = e.Preset;
            if (e.Livre.Modo == 0) _presetPronto = e.Preset;
            AplicarLivre(e.Livre);
            _swCortar.Checked = e.Cortar;
            _swContorno.Checked = e.Contorno;
            _swEspaco.Checked = e.Espaco;
            _numEspaco.Value = e.EspacoCm;
            _numEspaco.Enabled = e.Espaco;
            _swLinhasBorda.Checked = e.LinhasBorda;
            _swMargem.Checked = e.Margem;
            _numMargem.Value = e.MargemCm;
            _numMargem.Enabled = e.Margem;
            _multiplicador.Value = e.Multiplicador;
            _folhasEmBranco = [.. e.Brancas ?? []];

            _ajustes.Clear();
            foreach (var (chave, r) in e.Ajustes) _ajustes[chave] = r;
            _girosPeca.Clear();
            foreach (var (chave, giro) in e.Giros) _girosPeca[chave] = giro;
            _chaveLayout = e.ChaveLayout; // para o Recalcular não apagar os ajustes restaurados

            _numColunas.Value = e.Colunas;
            _numLinhas.Value = e.Linhas;
            _numLarguraFinal.Value = e.LarguraFinal;
            _swPosterCortar.Checked = e.PosterCortar;
            _swEmendas.Checked = e.Emendas;
            DefinirPosterPorTamanho(e.PorTamanho);
            _uniao = e.MargemCurta ? UniaoMargem.Curta : UniaoMargem.Longa;
            _segUniao.Selecionado = e.MargemCurta ? 1 : 0;
            _verso180Manual = e.Verso180;
            _swVerso180.Checked = e.Verso180;
            AplicarModo(e.ModoPoster ? 2 : e.FrenteVersoLigado ? 1 : 0);
        }
        finally
        {
            _carregando = antes;
        }
        _fixasNoPronto = !ModoLivreElementos; // as folhas manuais restauradas são deste modo
        if (_fixasGuardadas?.NoPronto == _fixasNoPronto) _fixasGuardadas = null;
        Recalcular();
        _preview.LimparSelecao();
        _restaurando = false;
        AtualizarBarraEdicao();
    }

    /// <summary>Atalhos da janela: desfazer/refazer e zoom (fora de campos de texto/número).</summary>
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        Control? foco = ActiveControl;
        while (foco is ContainerControl cc && cc.ActiveControl != null) foco = cc.ActiveControl;
        bool digitando = foco is TextBoxBase or NumericUpDown or ComboBox;

        // Modo de recorte: Enter aplica, Esc cancela; o resto espera o recorte terminar.
        if (_preview.Recortando && !digitando)
        {
            switch (keyData)
            {
                case Keys.Enter: _preview.AplicarRecorte(); return true;
                case Keys.Escape:
                case Keys.Control | Keys.Z: _preview.CancelarRecorte(); return true;
            }
        }

        // Peças selecionadas na prévia ("Editar a página"): como no Canva, os atalhos valem para o que está selecionado,
        // esteja o foco onde estiver (menos digitando num campo). Delete/Backspace remove, Ctrl+D duplica.
        if (!digitando && !_modoPoster && !_preview.Recortando && _preview.Selecionadas.Count > 0)
        {
            if (keyData is Keys.Delete or Keys.Back) { RemoverSelecao(_preview.Selecionadas); return true; }
            if (keyData == (Keys.Control | Keys.D)) { DuplicarSelecao(_preview.Selecionadas); return true; }
            if (foco != _preview && (keyData & ~Keys.Shift) is Keys.Left or Keys.Right or Keys.Up or Keys.Down
                && _preview.Empurrar(keyData & ~Keys.Shift, keyData.HasFlag(Keys.Shift))) return true;
            if (keyData == Keys.Escape && !_telaCheia) { _preview.LimparSelecao(); return true; }
            if (keyData == (Keys.Control | Keys.C)) { CopiarPecas(PecasPorFoto(_preview.Selecionadas), _preview.Selecionadas); return true; }
            if (keyData == (Keys.Control | Keys.X)) { RecortarPecas(_preview.Selecionadas); return true; }
            if (keyData == (Keys.Control | Keys.R)) { GirarPecasNaFolha(_preview.Selecionadas); return true; }
            // Camadas (como no Canva/PowerPoint): Ctrl+PageUp/PageDown uma camada; com Shift, até a frente/o fundo.
            // Ctrl+] / Ctrl+[ também (teclado americano).
            switch (keyData)
            {
                case Keys.Control | Keys.PageUp: case Keys.Control | Keys.OemCloseBrackets: MudarCamada(_preview.Selecionadas, 1); return true;
                case Keys.Control | Keys.PageDown: case Keys.Control | Keys.OemOpenBrackets: MudarCamada(_preview.Selecionadas, -1); return true;
                case Keys.Control | Keys.Shift | Keys.PageUp: case Keys.Control | Keys.Alt | Keys.OemCloseBrackets: MudarCamada(_preview.Selecionadas, 2); return true;
                case Keys.Control | Keys.Shift | Keys.PageDown: case Keys.Control | Keys.Alt | Keys.OemOpenBrackets: MudarCamada(_preview.Selecionadas, -2); return true;
            }
        }
        // Colar vale na janela toda (menos digitando num campo): peças copiadas, arquivos ou imagem.
        if (!digitando && keyData == (Keys.Control | Keys.V)) { Colar(); return true; }
        // Ctrl+A seleciona todas as peças da folha ativa (em qualquer lugar da janela, menos digitando).
        if (!digitando && !_modoPoster && keyData == (Keys.Control | Keys.A) && _swEditar.Checked) { _preview.SelecionarTudo(); return true; }
        // Folhas (como no Canva): Ctrl+Enter = nova folha em branco abaixo; Ctrl+Shift+D = duplicar a folha.
        if (!digitando && !_modoPoster && keyData == (Keys.Control | Keys.Enter)) { NovaFolhaEmBranco(); return true; }
        if (!digitando && !_modoPoster && keyData == (Keys.Control | Keys.Shift | Keys.D)) { DuplicarFolha(); return true; }

        // Arquivo
        switch (keyData)
        {
            case Keys.F11: AlternarTelaCheia(); return true;
            case Keys.Escape when _telaCheia: AlternarTelaCheia(); return true;
            case Keys.Control | Keys.N: NovoProjeto(); return true;
            case Keys.Control | Keys.Shift | Keys.N: Janelas.Atual?.NovaJanela(null, this); return true;
            case Keys.Control | Keys.O: AbrirProjetoDialogo(); return true;
            case Keys.Control | Keys.S: SalvarProjeto(comoNovo: false); return true;
            case Keys.Control | Keys.Shift | Keys.S: SalvarProjeto(comoNovo: true); return true;
            case Keys.Control | Keys.E: ExportarPdfDialogo(); return true;
            case Keys.Control | Keys.P:
                // Número digitado e ainda não confirmado (sem Enter/Tab) vale na impressão.
                for (var c = foco; c != null; c = c.Parent) if (c is NumericUpDown n) _ = n.Value;
                if (_btnImprimir.Enabled) Imprimir();
                return true;
            case Keys.Control | Keys.Shift | Keys.E: ExportarImagemDialogo(jpeg: false); return true;
            case Keys.Control | Keys.Shift | Keys.J: ExportarImagemDialogo(jpeg: true); return true;
        }

        if (!digitando)
        {
            switch (keyData)
            {
                case Keys.Control | Keys.Z: Desfazer(); return true;
                case Keys.Control | Keys.Y:
                case Keys.Control | Keys.Shift | Keys.Z: Refazer(); return true;
                case Keys.Control | Keys.Oemplus:
                case Keys.Control | Keys.Add: _preview.DefinirZoom(_preview.Zoom * 1.25f); return true;
                case Keys.Control | Keys.OemMinus:
                case Keys.Control | Keys.Subtract: _preview.DefinirZoom(_preview.Zoom / 1.25f); return true;
                case Keys.Control | Keys.D0:
                case Keys.Control | Keys.NumPad0: _preview.DefinirZoom(1f); return true;
            }
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private void AtualizarBarraEdicao()
    {
        // Desfazer/refazer valem para qualquer mudança: sempre à vista.
        _btnDesfazer.Visible = _btnRefazer.Visible = true;
        _btnDesfazer.Enabled = _posHistorico > 0;
        _btnRefazer.Enabled = _posHistorico < _historico.Count - 1;

        _btnAlinhar.Visible = _swEditar.Checked;
        if (_swEditar.Checked)
        {
            // "Voltar a folha ao original" fica dentro do menu Alinhar (a barra não cabe em telas 1366).
            _btnAcaoEdicao.Visible = false;
        }
        else if (_swMoverFoto.Checked)
        {
            _btnAcaoEdicao.Text = "⌖ Centralizar fotos";
            _btnAcaoEdicao.Width = Tema.E(132);
            _btnAcaoEdicao.Visible = _itens.Any(i => i.DeslocX != 0 || i.DeslocY != 0);
        }
        else _btnAcaoEdicao.Visible = false;
    }

    private void DesfazerEdicao()
    {
        if (_swEditar.Checked)
        {
            foreach (var chave in _ajustes.Keys.Where(k => k.Pagina == _paginaAtual).ToList())
                _ajustes.Remove(chave);
            foreach (var chave in _girosPeca.Keys.Where(k => k.Pagina == _paginaAtual).ToList())
                _girosPeca.Remove(chave);
        }
        else if (_swMoverFoto.Checked)
            foreach (var item in _itens) item.DeslocX = item.DeslocY = 0;

        AtualizarCelulasPreview();
        _preview.LimparSelecao();
        _preview.Invalidate();
        RegistrarEstado();
    }

    private void AtualizarZoom() => _rotuloZoom.Text = $"{_preview.Zoom * 100:0}%";

    /// <summary>
    /// Arquivos vindos do Explorer (menu do botão direito / Enviar para), de outra instância ou da linha de comando.
    /// Pode ser chamado de qualquer thread. Espera ~400 ms sem novos arquivos e adiciona tudo de uma vez.
    /// </summary>
    public void ReceberArquivos(string[] arquivos)
    {
        if (IsDisposed) return;
        if (InvokeRequired)
        {
            BeginInvoke(() => ReceberArquivos(arquivos));
            return;
        }
        TrazerParaFrente();
        if (arquivos.Length == 0) return;
        _pendentes.AddRange(arquivos);
        _timerChegada.Stop();
        _timerChegada.Start();
    }

    // ---------------- Laterais recolhidas e tela cheia ----------------

    private TableLayoutPanel _raiz = null!;
    private Panel _painelEsquerdo = null!, _painelDireito = null!;
    private Botao _btnLista = null!, _btnLateral = null!;
    private ToolTip _dicasLaterais = null!;
    private const int LarguraLista = 304, LarguraLateral = 384, AlturaCabecalho = 62;
    /// <summary>Larguras (a 100%) das laterais, puxadas com o mouse na divisa com a prévia; lembradas no config.</summary>
    private int _larguraLista = LarguraLista, _larguraLateral = LarguraLateral;
    private const int ListaMin = 240, ListaMax = 560, LateralMin = 330, LateralMax = 640;

    /// <summary>
    /// Puxar a divisa entre a prévia e uma lateral (o vão entre as colunas) muda a largura dela, como num divisor.
    /// Duplo clique na divisa volta à largura padrão.
    /// </summary>
    private void PrepararDivisorasLaterais()
    {
        int arrastando = -1, inicioX = 0, inicioLargura = 0;
        int Divisa(Point p)
        {
            if (p.Y < _raiz.GetRowHeights()[0]) return -1;
            var colunas = _raiz.GetColumnWidths();
            int folga = Tema.E(10);
            if (_listaAberta && Math.Abs(p.X - colunas[0]) <= folga) return 0;
            if (_lateralAberta && Math.Abs(p.X - (colunas[0] + colunas[1])) <= folga) return 2;
            return -1;
        }
        void Aplicar(int coluna, int largura100)
        {
            if (coluna == 0) _larguraLista = Math.Clamp(largura100, ListaMin, ListaMax);
            else _larguraLateral = Math.Clamp(largura100, LateralMin, LateralMax);
            AplicarLaterais();
        }
        _raiz.MouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Left || (arrastando = Divisa(e.Location)) < 0) return;
            inicioX = e.X;
            inicioLargura = arrastando == 0 ? _larguraLista : _larguraLateral;
            _raiz.Capture = true;
        };
        _raiz.MouseMove += (_, e) =>
        {
            if (arrastando < 0)
            {
                _raiz.Cursor = Divisa(e.Location) >= 0 ? Cursors.VSplit : Cursors.Default;
                return;
            }
            int dx = (int)Math.Round((e.X - inicioX) / Tema.Esc);
            Aplicar(arrastando, arrastando == 0 ? inicioLargura + dx : inicioLargura - dx);
        };
        _raiz.MouseUp += (_, _) =>
        {
            if (arrastando < 0) return;
            arrastando = -1;
            _raiz.Capture = false;
            _config.LarguraLista = _larguraLista == LarguraLista ? 0 : _larguraLista;
            _config.LarguraLateral = _larguraLateral == LarguraLateral ? 0 : _larguraLateral;
            SalvarConfig();
        };
        _raiz.MouseLeave += (_, _) => { if (arrastando < 0) _raiz.Cursor = Cursors.Default; };
        _raiz.MouseDoubleClick += (_, e) =>
        {
            int coluna = Divisa(e.Location);
            if (coluna < 0) return;
            Aplicar(coluna, coluna == 0 ? LarguraLista : LarguraLateral);
            _config.LarguraLista = coluna == 0 ? 0 : _config.LarguraLista;
            _config.LarguraLateral = coluna == 2 ? 0 : _config.LarguraLateral;
            SalvarConfig();
        };
    }
    private bool _escalada;
    private bool _paginaCurta;
    /// <summary>Antes de a janela ir para a escala da tela, as medidas ainda são as de 100%.</summary>
    private int Med(int px) => _escalada ? Tema.E(px) : px;
    /// <summary>Cada janela tem o seu; o config só guarda como a próxima janela começa.</summary>
    private bool _listaAberta = true, _lateralAberta = true;

    /// <summary>Mostra/esconde as colunas da esquerda (imagens) e da direita (tamanhos e opções).</summary>
    private void AplicarLaterais()
    {
        bool lista = _listaAberta, lateral = _lateralAberta;
        _raiz.SuspendLayout();
        _raiz.ColumnStyles[0].Width = lista ? Med(_larguraLista) : 0;
        _raiz.ColumnStyles[2].Width = lateral ? Med(_larguraLateral) : 0;
        _painelEsquerdo.Visible = lista;
        _painelDireito.Visible = lateral;
        _raiz.ResumeLayout();
        _btnLista.Text = lista ? "«" : "»";
        _btnLateral.Text = lateral ? "»" : "«";
        _btnImprimirTopo.Visible = !lateral && !_telaCheia; // o Imprimir da lateral sumiu junto: aparece em cima
        _dicasLaterais.SetToolTip(_btnLista, lista ? "Esconder a lista de imagens (prévia maior)" : "Mostrar a lista de imagens");
        _dicasLaterais.SetToolTip(_btnLateral, lateral ? "Esconder tamanhos e opções (prévia maior)" : "Mostrar tamanhos e opções");
    }

    private bool _telaCheia;
    private FormWindowState _estadoAntesTelaCheia;
    private Rectangle _limitesAntesTelaCheia;
    private Panel _cabecalho = null!, _centro = null!, _barraCentro = null!;
    private Control _barraZoom = null!, _barraPaginas = null!;
    private Botao _btnImprimirTopo = null!;
    private Label? _avisoTelaCheia;
    private System.Windows.Forms.Timer? _timerAviso;

    /// <summary>
    /// F11: tela cheia só com a folha (sem cabeçalho, rodapé, laterais e barras; por cima da barra de tarefas).
    /// F11 ou Esc volta. A rodinha continua trocando de folha e Ctrl + rodinha dá zoom.
    /// </summary>
    private void AlternarTelaCheia()
    {
        _telaCheia = !_telaCheia;
        SuspendLayout();
        _raiz.SuspendLayout();
        if (_telaCheia)
        {
            _estadoAntesTelaCheia = WindowState;
            _limitesAntesTelaCheia = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
            // Precisa sair do maximizado antes de tirar a borda, senão a barra de tarefas continua por cima.
            WindowState = FormWindowState.Normal;
            FormBorderStyle = FormBorderStyle.None;
            WindowState = FormWindowState.Maximized;
        }
        else
        {
            FormBorderStyle = FormBorderStyle.Sizable;
            if (_estadoAntesTelaCheia == FormWindowState.Normal)
            {
                WindowState = FormWindowState.Normal;
                Bounds = _limitesAntesTelaCheia; // volta exatamente para onde estava
            }
            else WindowState = FormWindowState.Maximized;
        }
        bool menus = !_telaCheia;
        _raiz.RowStyles[0].Height = menus ? Med(AlturaCabecalho) : 0;
        _cabecalho.Visible = _barraZoom.Visible = _barraPaginas.Visible = menus;
        _centro.Margin = menus ? Tema.E(new Padding(6, 10, 6, 10)) : Padding.Empty;
        if (menus) AplicarLaterais();
        else
        {
            _raiz.ColumnStyles[0].Width = _raiz.ColumnStyles[2].Width = 0;
            _painelEsquerdo.Visible = _painelDireito.Visible = false;
        }
        _raiz.ResumeLayout();
        ResumeLayout();
        _preview.DefinirZoom(1f);
        if (_telaCheia) { _preview.Focus(); MostrarAvisoTelaCheia(); }
        else if (_avisoTelaCheia != null) _avisoTelaCheia.Visible = false;
    }

    /// <summary>Avisinho "F11 ou Esc para sair" por alguns segundos no topo da folha.</summary>
    private void MostrarAvisoTelaCheia()
    {
        if (_avisoTelaCheia == null)
        {
            _avisoTelaCheia = new Label
            {
                Text = "Tela cheia  ·  F11 ou Esc para sair",
                AutoSize = true,
                Padding = Tema.E(new Padding(14, 8, 14, 8)),
                Font = Tema.Fonte(10.5f),
                BackColor = Tema.FaixaEscura,
                ForeColor = Color.White,
            };
            _preview.Controls.Add(_avisoTelaCheia);
            _timerAviso = new System.Windows.Forms.Timer { Interval = 2500 };
            _timerAviso.Tick += (_, _) => { _timerAviso.Stop(); _avisoTelaCheia.Visible = false; };
        }
        _avisoTelaCheia.Location = new Point((_preview.Width - _avisoTelaCheia.PreferredSize.Width) / 2, 16);
        _avisoTelaCheia.Visible = true;
        _avisoTelaCheia.BringToFront();
        _timerAviso!.Stop();
        _timerAviso.Start();
    }

    /// <summary>Janela sem trabalho nenhum (sem fotos e sem projeto aberto): fotos de fora entram nela sem perguntar.</summary>
    public bool Vazia => _itens.Count == 0 && _arquivoProjeto == null;

    /// <summary>Arquivos mandados pelo Windows para ESTA janela (o gerenciador de janelas já decidiu).</summary>
    public async Task ReceberDeFora(List<string> arquivos)
    {
        TrazerParaFrente();
        await AdicionarArquivos(arquivos);
    }

    public void ReaplicarTema()
    {
        AtualizarTextoTema();
        Tema.Aplicar(this);
    }

    public void TrazerParaFrente()
    {
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Maximized;
        Activate();
        BringToFront();
    }

    private void AoArrastarPorCima(DragEventArgs e)
    {
        if (e.Data?.GetDataPresent(DataFormats.FileDrop) == true) e.Effect = DragDropEffects.Copy;
        else if (e.Data?.GetData(typeof(LinhaImagem)) is LinhaImagem linha) { e.Effect = DragDropEffects.Move; ReordenarDurante(linha, e); }
        else e.Effect = DragDropEffects.None;
    }

    private async void AoSoltar(DragEventArgs e)
    {
        if (e.Data?.GetData(DataFormats.FileDrop) is string[] arquivos)
        {
            Activate();
            // Soltas em cima de uma folha: entram NELA, no ponto onde o mouse estava (como no Canva).
            if (!_modoPoster && _preview.Visible && _preview.PontoNaFolha(_preview.PointToClient(new Point(e.X, e.Y))) is var (folha, mm))
            {
                _paginaAtual = folha;
                _pontoColar = mm;
                try { await AdicionarNaFolhaAtiva(arquivos.ToList()); }
                finally { _pontoColar = null; }
            }
            else await AdicionarArquivos(arquivos);
        }
        else if (e.Data?.GetData(typeof(LinhaImagem)) is LinhaImagem)
        {
            SincronizarOrdem();
        }
    }

    /// <summary>Enquanto arrasta uma linha da lista, move ela para a posição sob o mouse.</summary>
    private void ReordenarDurante(LinhaImagem arrastada, DragEventArgs e)
    {
        var ponto = _listaImagens.PointToClient(new Point(e.X, e.Y));
        if (_listaImagens.GetChildAtPoint(ponto) is LinhaImagem alvo && alvo != arrastada)
            _listaImagens.Controls.SetChildIndex(arrastada, _listaImagens.Controls.GetChildIndex(alvo));
    }

    /// <summary>A ordem das imagens (e das peças na folha) segue a ordem da lista na tela.</summary>
    private void SincronizarOrdem()
    {
        var ordem = _listaImagens.Controls.OfType<LinhaImagem>().Select(l => l.Item).ToList();
        _itens.Clear();
        _itens.AddRange(ordem);
        Recalcular();
    }

    private static Label Rotulo(string texto) => new()
    {
        Text = texto,
        AutoSize = true,
        Margin = new Padding(0, 4, 6, 0),
    };

    private static Label Titulo(string texto) => new()
    {
        Text = texto,
        Dock = DockStyle.Top,
        Height = 30,
        Font = Tema.Fonte(11, FontStyle.Bold),
        TextAlign = ContentAlignment.MiddleLeft,
    };

    private static Label Dica() => new()
    {
        AutoSize = true,
        MaximumSize = new Size(330, 0),
        Tag = "secundario",
        Font = Tema.Fonte(8.75f),
        Margin = new Padding(0, 0, 0, 4),
    };

    /// <summary>Título de um grupo de opções (com uma linha fina em cima, menos no primeiro).</summary>
    private static Control GrupoOpcoes(string titulo, bool primeiro = false) => new Label
    {
        Text = titulo.ToUpperInvariant(),
        AutoSize = true,
        Tag = "secundario",
        Font = Tema.Fonte(8, FontStyle.Bold),
        Margin = new Padding(0, primeiro ? 6 : 14, 0, 2),
    };

    /// <summary>Uma opção numa linha: nome à esquerda; valor em cm (se houver) e a chave à direita.</summary>
    private static TableLayoutPanel LinhaOpcao(string nome, Interruptor chave, NumericUpDown? numero, ToolTip dicas, string dica)
    {
        var linha = new TableLayoutPanel { ColumnCount = 4, RowCount = 1, Height = 46, Width = 280, Margin = Padding.Empty, Padding = Padding.Empty };
        linha.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        linha.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        linha.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        linha.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var rotulo = new Label { Text = nome, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Margin = Padding.Empty, Cursor = Cursors.Hand };
        rotulo.Click += (_, _) => { if (chave.Enabled) chave.Checked = !chave.Checked; };
        dicas.SetToolTip(rotulo, dica);
        dicas.SetToolTip(chave, dica);
        linha.Controls.Add(rotulo, 0, 0);
        if (numero != null)
        {
            numero.Margin = new Padding(0, 4, 4, 0);
            dicas.SetToolTip(numero, dica);
            linha.Controls.Add(numero, 1, 0);
            linha.Controls.Add(new Label { Text = "cm", AutoSize = true, Tag = "secundario", Margin = new Padding(0, 12, 12, 0) }, 2, 0);
        }
        chave.Margin = new Padding(0, 6, 0, 0);
        linha.Controls.Add(chave, 3, 0);
        return linha;
    }

    // ---------------- Catálogo e presets ----------------

    private void CarregarCatalogo()
    {
        _presets.Clear();
        _presets.AddRange(PresetsFabrica.Criar());
        _presets.AddRange(_arm.CarregarPresets());
        // Ordem escolhida pelo usuário (botão direito no card). Os que não estão na lista ficam no fim, na ordem normal.
        if (_config.OrdemPresets.Count > 0)
        {
            var posicao = _config.OrdemPresets.Select((nome, i) => (nome, i))
                .GroupBy(x => x.nome, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First().i, StringComparer.OrdinalIgnoreCase);
            var ordenados = _presets.Select((p, i) => (p, i))
                .OrderBy(x => posicao.TryGetValue(x.p.Nome, out var k) ? k : int.MaxValue).ThenBy(x => x.i)
                .Select(x => x.p).ToList();
            _presets.Clear();
            _presets.AddRange(ordenados);
        }
        _papeis.Clear();
        _papeis.Add(Papel.A4);
        _papeis.AddRange(_arm.CarregarPapeis());
    }

    // ---------------- Ordem dos presets (botão direito no card) ----------------

    private ContextMenuStrip MenuOrdemPreset(Preset preset)
    {
        var menu = new ContextMenuStrip { ShowImageMargin = false, Font = Tema.Fonte(10) };
        void Item(string texto, Action acao) { var mi = new ToolStripMenuItem(texto); mi.Click += (_, _) => acao(); menu.Items.Add(mi); }
        Item("⇈  Primeiro da categoria", () => MoverPreset(preset, int.MinValue));
        Item("↑  Para cima", () => MoverPreset(preset, -1));
        Item("↓  Para baixo", () => MoverPreset(preset, +1));
        Item("⇊  Último da categoria", () => MoverPreset(preset, int.MaxValue));
        menu.Items.Add(new ToolStripSeparator());
        Item($"↑  Subir a categoria \"{preset.Categoria}\"", () => MoverCategoria(preset, -1));
        Item($"↓  Descer a categoria \"{preset.Categoria}\"", () => MoverCategoria(preset, +1));
        menu.Opening += (_, _) =>
        {
            var p = Tema.Atual;
            menu.BackColor = p.Superficie;
            foreach (ToolStripItem i in menu.Items) { i.BackColor = p.Superficie; i.ForeColor = p.Texto; }
        };
        return menu;
    }

    // Arrastar um card para outro lugar da MESMA categoria muda a ordem (com barra azul mostrando onde entra).
    private Point? _inicioArrasteCard;
    private bool _ignorarCliqueCard;

    private void PrepararArraste(CardPreset card)
    {
        card.AllowDrop = true;
        card.MouseDown += (_, e) =>
        {
            _ignorarCliqueCard = false;
            if (e.Button == MouseButtons.Left) _inicioArrasteCard = e.Location;
        };
        card.MouseUp += (_, _) => _inicioArrasteCard = null;
        card.MouseMove += (_, e) =>
        {
            if (_inicioArrasteCard is not Point ini || e.Button != MouseButtons.Left) return;
            var lim = SystemInformation.DragSize;
            if (Math.Abs(e.X - ini.X) < lim.Width && Math.Abs(e.Y - ini.Y) < lim.Height) return;
            _inicioArrasteCard = null;
            _ignorarCliqueCard = true; // o "soltar" não pode virar clique (selecionar o tamanho)
            card.DoDragDrop(new DataObject(typeof(CardPreset).FullName!, card), DragDropEffects.Move);
            foreach (var c in _cards) c.MarcaArraste = 0;
        };
        card.DragOver += (_, e) =>
        {
            var origem = e.Data?.GetData(typeof(CardPreset).FullName!) as CardPreset;
            bool pode = origem != null && origem != card && Catalogo.MesmoNome(origem.Preset.Categoria, card.Preset.Categoria);
            e.Effect = pode ? DragDropEffects.Move : DragDropEffects.None;
            foreach (var c in _cards) if (c != card) c.MarcaArraste = 0;
            card.MarcaArraste = pode ? (card.PointToClient(new Point(e.X, e.Y)).X < card.Width / 2 ? -1 : 1) : 0;
        };
        card.DragLeave += (_, _) => card.MarcaArraste = 0;
        card.DragDrop += (_, e) =>
        {
            var origem = e.Data?.GetData(typeof(CardPreset).FullName!) as CardPreset;
            int lado = card.MarcaArraste;
            card.MarcaArraste = 0;
            if (origem == null || origem == card || lado == 0) return;
            var grupos = GruposDePresets();
            var grupo = grupos.First(g => g.Contains(card.Preset));
            if (!grupo.Contains(origem.Preset)) return;
            grupo.Remove(origem.Preset);
            int i = grupo.IndexOf(card.Preset) + (lado > 0 ? 1 : 0);
            grupo.Insert(i, origem.Preset);
            BeginInvoke(() => AplicarOrdem(grupos)); // depois que o arraste terminar (os cards são refeitos)
        };
    }

    private List<List<Preset>> GruposDePresets() =>
        _presets.GroupBy(p => p.Categoria, StringComparer.OrdinalIgnoreCase).Select(g => g.ToList()).ToList();

    /// <summary>Move dentro da categoria: −1/+1 = um lugar; int.MinValue/MaxValue = primeiro/último.</summary>
    private void MoverPreset(Preset preset, int passo)
    {
        var grupos = GruposDePresets();
        var grupo = grupos.First(g => g.Contains(preset));
        int i = grupo.IndexOf(preset);
        int novo = passo == int.MinValue ? 0 : passo == int.MaxValue ? grupo.Count - 1 : Math.Clamp(i + passo, 0, grupo.Count - 1);
        if (novo == i) return;
        grupo.RemoveAt(i);
        grupo.Insert(novo, preset);
        AplicarOrdem(grupos);
    }

    private void MoverCategoria(Preset preset, int passo)
    {
        var grupos = GruposDePresets();
        int i = grupos.FindIndex(g => g.Contains(preset));
        int novo = Math.Clamp(i + passo, 0, grupos.Count - 1);
        if (novo == i) return;
        var grupo = grupos[i];
        grupos.RemoveAt(i);
        grupos.Insert(novo, grupo);
        AplicarOrdem(grupos);
    }

    private void AplicarOrdem(List<List<Preset>> grupos)
    {
        _presets.Clear();
        _presets.AddRange(grupos.SelectMany(g => g));
        _config.OrdemPresets = _presets.Select(p => p.Nome).ToList();
        SalvarConfig();
        MontarCardsPresets();
        Recalcular(); // os cards novos precisam do desenho da folha
        MostrarModoTamanho();
    }

    private void MontarCardsPresets()
    {
        // Refazer os cards não pode jogar a lateral de volta para o topo: a rolagem fica onde estava.
        var coluna = (_conteudoFotos as RolagemFina)?.Conteudo;
        var rolagem = coluna?.AutoScrollPosition ?? Point.Empty;
        _painelPresets.SuspendLayout();
        foreach (var c in _painelPresets.Controls.Cast<Control>().ToList()) c.Dispose();
        _painelPresets.Controls.Clear();
        _cards.Clear();

        foreach (var grupo in _presets.GroupBy(p => p.Categoria, StringComparer.OrdinalIgnoreCase))
        {
            // Título da categoria na largura toda: os cards do grupo começam numa linha nova.
            _painelPresets.Controls.Add(new Label
            {
                Text = grupo.Key,
                AutoSize = false,
                Height = Tema.E(26),
                Width = Math.Max(100, _larguraCards - 4),
                TextAlign = ContentAlignment.BottomLeft,
                Tag = "secundario",
                Font = Tema.Fonte(9, FontStyle.Bold),
                Margin = Tema.E(new Padding(2, _painelPresets.Controls.Count == 0 ? 0 : 8, 0, 6)),
            });
            foreach (var preset in grupo)
            {
                var card = new CardPreset(preset) { Selecionado = preset == _presetAtual };
                card.Click += (_, _) =>
                {
                    if (_ignorarCliqueCard) { _ignorarCliqueCard = false; return; }
                    // Clicar no tamanho que já está ativo desliga o molde: volta cada foto para a sua medida.
                    if (_modoTamanho == 0 && preset == _presetAtual && !_frenteVerso) EscolherModoTamanho(ModoElementos);
                    else SelecionarPreset(preset);
                };
                card.ContextMenuStrip = MenuOrdemPreset(preset);
                PrepararArraste(card);
                CardPreset.Dicas.SetToolTip(card, $"{preset.Nome}  ·  {preset.DescricaoTamanho}\nArraste para mudar a ordem (ou botão direito).");
                _cards.Add(card);
                _painelPresets.Controls.Add(card);
            }
        }
        _painelPresets.ResumeLayout();
        AjustarLarguraCards();
        Tema.Aplicar(_painelPresets);
        if (coluna != null) { coluna.AutoScrollPosition = new Point(-rolagem.X, -rolagem.Y); coluna.Parent?.Invalidate(true); }
    }

    private int _larguraCards = 300;

    private void AjustarLarguraCards()
    {
        // Duas colunas de cards (cada card tem 6 px de margem à direita).
        int w = Math.Max(120, _larguraCards / 2 - Tema.E(8));
        foreach (var card in _cards) card.Width = w;
        foreach (var titulo in _painelPresets.Controls.OfType<Label>()) titulo.Width = Math.Max(100, _larguraCards - 4);
    }

    /// <summary>
    /// Seleciona o preset e carrega o que é dele: "Cortar" (foto no quadro) e a margem de segurança.
    /// Ex.: "Folha A4 inteira" vem com a foto inteira; "3×4" vem cortando e com 0,6 cm de margem.
    /// "Espaço entre fotos" e "Linhas até a borda" valem para todos e não mudam.
    /// </summary>
    private void SelecionarPreset(Preset preset)
    {
        _presetAtual = _presetPronto = preset;
        bool antes = _carregando;
        _carregando = true;
        _modoTamanho = 0;
        _segTamanho.Selecionado = SegDoModo(0);
        MostrarModoTamanho();
        _swCortar.Checked = preset.Encaixe == Encaixe.Preencher;
        _swContorno.Checked = preset.LinhaCorte;
        _numMargem.Value = Math.Clamp((decimal)Math.Round(Medidas.MmParaCm(preset.MargemSegurancaEfetivaMm), 1),
            _numMargem.Minimum, _numMargem.Maximum);
        _carregando = antes;

        foreach (var card in _cards) card.Selecionado = card.Preset == preset;
        _paginaAtual = 0;
        if (!_carregando) Recalcular();
    }

    private void OpcoesAlteradas()
    {
        if (_carregando) return;
        _config.UsarEspacamento = _swEspaco.Checked;
        _config.EspacamentoCm = (double)_numEspaco.Value;
        SalvarConfig();
        Recalcular();
    }

    private Preset PresetEfetivo()
    {
        var p = _presetAtual.Clonar();
        p.Encaixe = _swCortar.Checked ? Encaixe.Preencher : Encaixe.Ajustar;
        p.LinhaCorte = _swContorno.Checked;
        p.EspacamentoMm = _swEspaco.Checked ? Medidas.CmParaMm((double)_numEspaco.Value) : 0;
        p.MargemSegurancaMm = Medidas.CmParaMm((double)_numMargem.Value);
        return p;
    }

    private void AbrirEditor()
    {
        using var editor = new EditorPresetsForm(_presets, _papeis, _arm, MargensPara);
        editor.ShowDialog(this);
        if (!editor.Alterado) return;
        var selecionar = _presets.Contains(_presetAtual) ? _presetAtual : _presets[0];
        MontarCardsPresets();
        SelecionarPreset(selecionar);
    }

    // ---------------- Tema ----------------

    private void AlternarTema()
    {
        Tema.Definir(!Tema.Atual.Escuro);
        _config.TemaEscuro = Tema.Atual.Escuro;
        SalvarConfig();
        if (Janelas.Atual != null) Janelas.Atual.AplicarTemaEmTodas();
        else ReaplicarTema();
    }

    private void AtualizarTextoTema()
    {
        _btnTema.Text = Tema.Atual.Escuro ? "☀" : "🌙";
        _dicaTema.SetToolTip(_btnTema, Tema.Atual.Escuro ? "Mudar para o tema claro" : "Mudar para o tema escuro");
    }

    private void SalvarConfig()
    {
        try { _arm.SalvarConfig(_config); }
        catch (Exception) { /* não atrapalha o uso se não conseguir gravar */ }
    }

    // ---------------- Impressora ----------------

    private void CarregarImpressoras()
    {
        var lista = Impressao.ListarImpressoras();
        _cmbImpressora.Items.AddRange([.. lista]);
        int i = _config.UltimaImpressora == null ? -1 : lista.IndexOf(_config.UltimaImpressora);
        if (i < 0)
        {
            var padrao = Impressao.ImpressoraPadrao();
            i = padrao == null ? -1 : lista.IndexOf(padrao);
        }
        if (i < 0 && lista.Count > 0) i = 0;
        _cmbImpressora.SelectedIndex = i;
    }

    private string? ImpressoraSelecionada => _cmbImpressora.SelectedItem as string;

    /// <summary>Margens físicas da impressora atual para o papel (lidas do driver uma vez e guardadas).</summary>
    private Margens MargensPara(Papel papel)
    {
        var impressora = ImpressoraSelecionada ?? "";
        _config.DriverPorImpressora.TryGetValue(impressora, out var devmodeTexto);
        var chave = (impressora, papel.LarguraMm, papel.AlturaMm, devmodeTexto);
        if (_cacheMargens.TryGetValue(chave, out var m)) return m;

        // Ler do driver leva ~1 s (mais em impressora de rede). Já lida antes: usa na hora e confere depois.
        var chaveSalva = ChaveMargens(impressora, papel, devmodeTexto);
        if (_config.MargensSalvas.TryGetValue(chaveSalva, out m))
        {
            _cacheMargens[chave] = m;
            ConferirMargensDepois(impressora, papel, devmodeTexto);
            return m;
        }
        Cursor = Cursors.WaitCursor;
        try { m = Impressao.LerMargensFisicas(ImpressoraSelecionada, papel, DevmodeAtual()); }
        finally { Cursor = Cursors.Default; }
        _cacheMargens[chave] = m;
        _config.MargensSalvas[chaveSalva] = m;
        SalvarConfig();
        return m;
    }

    private static string ChaveMargens(string impressora, Papel papel, string? devmode)
    {
        string preferencias = devmode == null ? "padrao"
            : Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(System.Text.Encoding.ASCII.GetBytes(devmode)))[..12];
        return FormattableString.Invariant($"{impressora}|{papel.LarguraMm:0.##}x{papel.AlturaMm:0.##}|{preferencias}");
    }

    private readonly HashSet<string> _margensConferidas = [];

    /// <summary>
    /// Lê de novo as margens no driver, fora da tela (uma vez por sessão para cada impressora/papel).
    /// Se mudaram (ex.: driver atualizado), guarda e refaz a folha.
    /// </summary>
    private void ConferirMargensDepois(string impressora, Papel papel, string? devmodeTexto)
    {
        var chaveSalva = ChaveMargens(impressora, papel, devmodeTexto);
        if (!_margensConferidas.Add(chaveSalva)) return;
        byte[]? devmode = null;
        if (devmodeTexto != null) try { devmode = Convert.FromBase64String(devmodeTexto); } catch (FormatException) { }
        Task.Run(() =>
        {
            var lidas = Impressao.LerMargensFisicas(impressora, papel, devmode);
            if (IsDisposed || !IsHandleCreated) return;
            BeginInvoke(() =>
            {
                if (_config.MargensSalvas.TryGetValue(chaveSalva, out var antes) && antes == lidas) return;
                _config.MargensSalvas[chaveSalva] = lidas;
                _cacheMargens[(impressora, papel.LarguraMm, papel.AlturaMm, devmodeTexto)] = lidas;
                SalvarConfig();
                if (impressora != (ImpressoraSelecionada ?? "")) return;
                Recalcular();
                _confirmacao?.Atualizar();
            });
        });
    }

    /// <summary>
    /// Depois que a janela aparece: lê em segundo plano as margens das outras impressoras que ainda não
    /// foram lidas, para trocar de impressora ser instantâneo.
    /// </summary>
    private void LerMargensDasOutrasImpressoras()
    {
        var pendentes = _cmbImpressora.Items.Cast<string>()
            .Where(i => !_config.MargensSalvas.ContainsKey(ChaveMargens(i, Papel.A4, ConfigDriverDe(i))))
            .Select(i => (Impressora: i, Devmode: ConfigDriverDe(i)))
            .ToList();
        if (pendentes.Count == 0) return;
        Task.Run(() =>
        {
            foreach (var (impressora, devmodeTexto) in pendentes)
            {
                byte[]? devmode = null;
                if (devmodeTexto != null) try { devmode = Convert.FromBase64String(devmodeTexto); } catch (FormatException) { }
                var m = Impressao.LerMargensFisicas(impressora, Papel.A4, devmode);
                if (IsDisposed || !IsHandleCreated) return;
                BeginInvoke(() =>
                {
                    var chaveSalva = ChaveMargens(impressora, Papel.A4, devmodeTexto);
                    if (_config.MargensSalvas.ContainsKey(chaveSalva)) return;
                    _config.MargensSalvas[chaveSalva] = m;
                    _margensConferidas.Add(chaveSalva);
                    SalvarConfig();
                });
            }
        });
    }

    private string? ConfigDriverDe(string impressora) =>
        _config.DriverPorImpressora.TryGetValue(impressora, out var t) ? t : null;

    // ---------------- Driver da impressora ----------------

    /// <summary>Configurações escolhidas na tela do driver para a impressora atual (null = padrão).</summary>
    private byte[]? DevmodeAtual()
    {
        var impressora = ImpressoraSelecionada;
        if (impressora == null || !_config.DriverPorImpressora.TryGetValue(impressora, out var texto)) return null;
        try { return Convert.FromBase64String(texto); }
        catch (FormatException) { return null; }
    }

    /// <param name="dono">Janela por cima da qual a tela do driver abre (a de confirmação, se for o caso).</param>
    private void AbrirPreferenciasDriver(IWin32Window? dono = null)
    {
        dono ??= this;
        var impressora = ImpressoraSelecionada;
        if (impressora == null) return;
        byte[]? novo;
        try
        {
            novo = Driver.AbrirPreferencias(dono, impressora, DevmodeAtual());
        }
        catch (Exception ex)
        {
            MessageBox.Show(dono, "Não foi possível abrir as preferências da impressora:\n\n" + ex.Message,
                "FotoPrint", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        if (novo == null) return; // cancelou

        _config.DriverPorImpressora[impressora] = Convert.ToBase64String(novo);
        SalvarConfig();
        Recalcular(); // margens podem mudar (ex.: "sem margens")

        // O tamanho do papel quem manda é o preset; avisa se o driver ficou com outro.
        var papel = _layout.Papel;
        if (Driver.PapelEscolhido(impressora, novo) is var (nome, l, a)
            && (Math.Abs(l - papel.LarguraMm) >= 1 || Math.Abs(a - papel.AlturaMm) >= 1))
        {
            MessageBox.Show(dono,
                $"No driver ficou escolhido o papel \"{nome}\", mas este tamanho usa {papel.Descricao}.\n\n" +
                "O FotoPrint vai imprimir no papel do preset. As outras escolhas (qualidade, tipo de papel...) continuam valendo.",
                "FotoPrint", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private void RestaurarDriverPadrao()
    {
        var impressora = ImpressoraSelecionada;
        if (impressora == null) return;
        _config.DriverPorImpressora.Remove(impressora);
        SalvarConfig();
        Recalcular();
    }

    // ---------------- Imagens ----------------

    private async Task EscolherArquivos()
    {
        using var dlg = new OpenFileDialog
        {
            Title = "Adicionar imagens ou PDF",
            Multiselect = true,
            Filter = "Imagens e PDF|*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.tif;*.tiff;*.pdf|Imagens|*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.tif;*.tiff|PDF|*.pdf|Todos os arquivos|*.*",
        };
        if (dlg.ShowDialog(this) == DialogResult.OK)
            await AdicionarArquivos(dlg.FileNames);
    }

    /// <summary>Pastas viram as imagens e PDFs que estão dentro delas (sem subpastas), em ordem de nome.</summary>
    private static IEnumerable<string> ExpandirPastas(IEnumerable<string> caminhos)
    {
        foreach (var caminho in caminhos)
        {
            if (Directory.Exists(caminho))
            {
                IEnumerable<string> arquivos;
                try { arquivos = Directory.EnumerateFiles(caminho).Where(c => ItemImagem.Suportado(c) || PaginasPdf.EhPdf(c)).Order(StringComparer.CurrentCultureIgnoreCase).ToList(); }
                catch (Exception) { arquivos = []; }
                foreach (var a in arquivos) yield return a;
            }
            else yield return caminho;
        }
    }

    private async Task AdicionarArquivos(IEnumerable<string> caminhos)
    {
        // Um projeto .fotoprint (duplo clique, arrastar, botão direito) abre o projeto em vez de virar foto.
        var lista = caminhos.ToList();
        var projeto = lista.FirstOrDefault(Projeto.EhProjeto);
        if (projeto != null)
        {
            // Esta janela já tem trabalho? O projeto abre numa janela nova (trabalhos independentes).
            if (!Vazia && Janelas.Atual != null) Janelas.Atual.NovaJanela([projeto], this);
            else await AbrirProjeto(projeto);
            lista = lista.Where(c => !Projeto.EhProjeto(c)).ToList();
            if (lista.Count == 0) return;
        }
        caminhos = lista;

        var falhas = new List<string>();
        var arquivos = ExpandirPastas(caminhos).ToList();

        // PDF: cada página vira uma imagem e entra na lista como uma foto, na ordem.
        var paginasPdf = new Dictionary<string, PaginasPdf.Pagina>(StringComparer.OrdinalIgnoreCase);
        if (arquivos.Any(PaginasPdf.EhPdf))
        {
            var expandidos = new List<string>();
            foreach (var c in arquivos)
            {
                if (!PaginasPdf.EhPdf(c)) { expandidos.Add(c); continue; }
                string nome = Path.GetFileName(c);
                try
                {
                    var paginas = await Task.Run(() => PaginasPdf.Converter(c,
                        (p, t) => NaTela(() => _resumoLista.Text = t > 1 ? $"Lendo {nome}: página {p} de {t}..." : $"Lendo {nome}...")));
                    foreach (var p in paginas) { paginasPdf[p.Arquivo] = p; expandidos.Add(p.Arquivo); }
                    if (paginas.Count == 0) falhas.Add(nome);
                }
                catch (Exception ex)
                {
                    Registro.Erro("Abrir PDF " + c, ex);
                    falhas.Add(nome + " (PDF protegido por senha ou com problema)");
                }
                if (IsDisposed) return;
            }
            arquivos = expandidos;
        }
        // Abre várias fotos ao mesmo tempo (até 4), mas entram na lista na ordem certa.
        using var limite = new SemaphoreSlim(Math.Clamp(Environment.ProcessorCount - 1, 1, 4));
        var carregando = arquivos.Select(c => File.Exists(c) && ItemImagem.Suportado(c)
            ? Task.Run(async () =>
            {
                await limite.WaitAsync();
                try { return ItemImagem.Carregar(c); }
                finally { limite.Release(); }
            })
            : null).ToList();
        _historicoSuspenso++; // várias fotos de uma vez = um passo só no Ctrl+Z
        try
        {
            for (int i = 0; i < arquivos.Count; i++)
            {
                var caminho = arquivos[i];
                if (carregando[i] is not Task<ItemImagem> tarefa)
                {
                    falhas.Add(Path.GetFileName(caminho));
                    continue;
                }
                try
                {
                    _resumoLista.Text = arquivos.Count > 1 ? $"Abrindo {i + 1} de {arquivos.Count}..." : $"Abrindo {Path.GetFileName(caminho)}...";
                    var item = await tarefa;
                    if (IsDisposed) { item.Dispose(); return; }
                    if (paginasPdf.TryGetValue(caminho, out var pagina))
                    {
                        // Página de PDF: nome do PDF na lista e medida natural = tamanho real da página.
                        item.NomeOriginal = pagina.Nome;
                        item.DpiDaMedida = pagina.Dpi;
                        item.PaginaPdf = true;
                    }
                    _itens.Add(item);
                    AdicionarLinha(item);
                    Recalcular();
                }
                catch
                {
                    falhas.Add(Path.GetFileName(caminho));
                }
            }
        }
        finally
        {
            _historicoSuspenso--;
        }
        if (IsDisposed) return;
        RegistrarEstado();
        AtualizarResumo();
        if (falhas.Count > 0)
        {
            MessageBox.Show(this,
                "Estes arquivos não foram abertos (não são imagens nem PDF, ou estão com problema):\n\n" +
                string.Join("\n", falhas.Take(15)) + (falhas.Count > 15 ? $"\n... e mais {falhas.Count - 15}" : ""),
                "FotoPrint", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    // ---------------- Menu da peça (botão direito na folha) ----------------

    /// <summary>
    /// Fotos por trás das peças clicadas e quantas CÓPIAS isso representa (com multiplicador ×N,
    /// cada cópia vira N peças: arredonda para cima).
    /// </summary>
    private List<(ItemImagem Item, int Copias)> PecasPorFoto(IReadOnlyList<int> indices)
    {
        int mult = (int)_multiplicador.Value;
        var pecas = _preview.Pecas;
        return indices.Where(i => i >= 0 && i < pecas.Count)
            .GroupBy(i => pecas[i])
            .Select(g => (g.Key, Math.Min(g.Key.Copias, (g.Count() + mult - 1) / mult)))
            .ToList();
    }

    private void MostrarMenuPeca(IReadOnlyList<int> indices, Point ponto)
    {
        var alvo = PecasPorFoto(indices);
        if (alvo.Count == 0) return;
        int pecas = indices.Count;
        bool temOutrasCopias = alvo.Any(a => a.Item.Copias > a.Copias);
        string qual = pecas == 1 ? "esta foto" : $"estas {pecas} peças";

        var menu = new ContextMenuStrip { ShowImageMargin = false, Font = Tema.Fonte(10) };
        void Item(string texto, Action acao, string? atalho = null)
        {
            var mi = new ToolStripMenuItem(texto) { ShortcutKeyDisplayString = atalho };
            mi.Click += (_, _) => acao();
            menu.Items.Add(mi);
        }
        // Girar a peça inteira na folha (moldura + foto) — diferente de girar a foto dentro do quadro.
        Item(pecas == 1 ? "↻  Girar a peça na folha" : $"↻  Girar {pecas} peças na folha", () => GirarPecasNaFolha(indices), "Ctrl+R");
        Item(temOutrasCopias ? $"⟳  Girar a foto no quadro (só {qual})" : "⟳  Girar a foto no quadro", () =>
        {
            if (indices.Count == 1 && temOutrasCopias && _multiplicador.Value == 1) GirarUmaPeca(indices[0]);
            else GirarPecas(alvo, todasAsCopias: false);
        });
        if (temOutrasCopias) Item("⟳  Girar a foto no quadro (todas as cópias)", () => GirarPecas(alvo, todasAsCopias: true));
        Item("⇋  Espelhar na horizontal", () => EspelharPecas(indices, horizontal: true));
        Item("⇅  Espelhar na vertical", () => EspelharPecas(indices, horizontal: false));
        // Cortar para preencher só destas fotos (a chave geral continua valendo para as outras).
        var geral = _swCortar.Checked ? Encaixe.Preencher : Encaixe.Ajustar;
        bool cortadas = alvo.All(a => a.Item.EncaixeCom(geral) == Encaixe.Preencher);
        var miCortar = new ToolStripMenuItem("✂  Cortar para preencher (só " + (alvo.Count == 1 ? "esta foto)" : "estas fotos)"))
            { Checked = cortadas, CheckOnClick = false };
        miCortar.Click += (_, _) => DefinirCorteDasFotos(alvo.Select(a => a.Item), !cortadas);
        menu.Items.Add(miCortar);
        // Esticar (deformar) a foto até a peça, como puxar o lado de uma imagem no Word. Desmarcar = volta a cortar.
        bool esticadas = indices.Where(i => i < _preview.Pecas.Count).All(i => _preview.Pecas[i].EncaixeProprio == Encaixe.Esticar);
        if (esticadas || _preview.PermitirEsticar)
        {
            var miEsticar = new ToolStripMenuItem("⤢  Esticar a foto na peça (deformar)") { Checked = esticadas };
            miEsticar.ToolTipText = "Puxe as alças dos lados (ou Shift + canto) para esticar à vontade.";
            miEsticar.Click += (_, _) =>
            {
                if (esticadas) DefinirCorteDasFotos(alvo.Select(a => a.Item), cortar: true);
                else EsticarPecas(indices);
            };
            menu.Items.Add(miEsticar);
        }
        // Camadas: qual peça fica por cima quando uma passa por cima da outra.
        if (!_modoPoster && PodeMexerEntreFolhas(avisar: false) && _preview.Pecas.Count > 1)
        {
            var camadas = new ToolStripMenuItem("☰  Camadas (ordem na folha)");
            void Camada(string texto, int modo, string atalho)
            {
                var mi = new ToolStripMenuItem(texto) { ShortcutKeyDisplayString = atalho };
                mi.Click += (_, _) => MudarCamada(indices, modo);
                camadas.DropDownItems.Add(mi);
            }
            Camada("⇈  Trazer para a frente de todas", 2, "Ctrl+Shift+PgUp");
            Camada("↑  Trazer uma para a frente", 1, "Ctrl+PgUp");
            Camada("↓  Enviar uma para trás", -1, "Ctrl+PgDn");
            Camada("⇊  Enviar para o fundo (atrás de todas)", -2, "Ctrl+Shift+PgDn");
            menu.Items.Add(camadas);
        }
        if (pecas == 1)
        {
            menu.Items.Add(new ToolStripSeparator());
            Item("✂  Recortar a foto", () => _preview.IniciarRecorte(indices[0]), "Duplo clique");
            if (alvo[0].Item.Recorte != null) Item("Tirar o recorte", () => TirarRecorte(alvo[0].Item));
        }
        menu.Items.Add(new ToolStripSeparator());
        Item(pecas == 1 ? "⧉  Duplicar" : $"⧉  Duplicar {pecas} peças", () => DuplicarSelecao(indices), "Ctrl+D");
        menu.Items.Add(new ToolStripSeparator());
        Item(pecas == 1 ? "⎘  Copiar" : $"⎘  Copiar {pecas} peças", () => CopiarPecas(alvo, indices), "Ctrl+C");
        Item(pecas == 1 ? "⇄  Recortar (para colar em outra folha)" : $"⇄  Recortar {pecas} peças", () => RecortarPecas(indices), "Ctrl+X");
        if (PodeColar()) Item("📋  Colar", () => Colar(), "Ctrl+V");
        // Enviar para outra folha (sem arrastar): folhas que existem e, no modo livre, uma folha nova no fim.
        if (!_modoPoster && PodeMexerEntreFolhas(avisar: false) && (_paginas.Count > 1 || _soltas))
        {
            var enviar = new ToolStripMenuItem(pecas == 1 ? "➜  Enviar para a folha" : $"➜  Enviar {pecas} peças para a folha");
            for (int f = 0; f < _paginas.Count; f++)
            {
                if (f == _paginaAtual) continue;
                int destino = f;
                var sub = new ToolStripMenuItem($"Folha {f + 1}");
                sub.Click += (_, _) => EnviarParaFolha(indices, destino);
                enviar.DropDownItems.Add(sub);
            }
            if (_soltas)
            {
                var nova = new ToolStripMenuItem("Nova folha (no fim)");
                nova.Click += (_, _) => EnviarParaFolha(indices, _paginas.Count);
                enviar.DropDownItems.Add(nova);
            }
            if (enviar.DropDownItems.Count > 0) menu.Items.Add(enviar);
        }
        menu.Items.Add(new ToolStripSeparator());
        Item(pecas == 1 ? "✕  Remover da folha" : $"✕  Remover {pecas} peças", () => RemoverSelecao(indices), "Delete");
        MostrarMenu(menu, _preview, ponto);
    }

    /// <summary>Cores do tema no menu e descarte ao fechar.</summary>
    private static void MostrarMenu(ContextMenuStrip menu, Control onde, Point ponto)
    {
        var p = Tema.Atual;
        menu.BackColor = p.Superficie;
        foreach (ToolStripItem i in menu.Items) { i.BackColor = p.Superficie; i.ForeColor = p.Texto; }
        foreach (var sub in menu.Items.OfType<ToolStripMenuItem>().SelectMany(m => m.DropDownItems.Cast<ToolStripItem>()))
        {
            sub.BackColor = p.Superficie;
            sub.ForeColor = p.Texto;
        }
        menu.Closed += (_, _) => onde.BeginInvoke(menu.Dispose);
        menu.Show(onde, ponto);
    }

    /// <summary>Botão direito no papel (fora das peças): colar e mexer na folha (nova, duplicar, excluir).</summary>
    private void MostrarMenuFolha(Point ponto)
    {
        if (_modoPoster) return;
        var menu = new ContextMenuStrip { ShowImageMargin = false, Font = Tema.Fonte(10) };
        void Item(string texto, Action acao, string? atalho = null, bool ativo = true)
        {
            var mi = new ToolStripMenuItem(texto) { ShortcutKeyDisplayString = atalho, Enabled = ativo };
            mi.Click += (_, _) => acao();
            menu.Items.Add(mi);
        }
        Item("📋  Colar aqui", () => Colar(ponto), "Ctrl+V", PodeColar());
        menu.Items.Add(new ToolStripSeparator());
        Item("＋  Nova folha em branco abaixo", NovaFolhaEmBranco, "Ctrl+Enter", ModoLivreElementos || ProntoSimples);
        Item("⧉  Duplicar esta folha", DuplicarFolha, "Ctrl+Shift+D", _paginas.Count > 0);
        Item("🗑  Excluir esta folha", ExcluirFolha, null, _paginas.Count > 0);
        if (_swEditar.Checked && _preview.Pecas.Count > 0)
        {
            menu.Items.Add(new ToolStripSeparator());
            Item("Selecionar tudo", () => _preview.SelecionarTudo(), "Ctrl+A");
        }
        MostrarMenu(menu, _preview, ponto);
    }

    // ---------------- Folhas: nova, duplicar, excluir (como no Canva) ----------------

    /// <summary>A folha ativa, dentro das que existem.</summary>
    private int FolhaAtivaValida => Math.Clamp(_paginaAtual, 0, Math.Max(0, _paginas.Count - 1));

    /// <summary>Modo livre: muda o número das folhas manuais depois de <paramref name="depoisDe"/> (peças e em branco).</summary>
    private void DeslocarFolhasManuais(int depoisDe, int delta)
    {
        foreach (var item in _itens.Where(i => i.Fixa && i.FolhaFixa > depoisDe)) item.FolhaFixa += delta;
        _folhasEmBranco = _folhasEmBranco.Select(f => f > depoisDe ? f + delta : f).ToHashSet();
    }

    /// <summary>Tamanho pronto: os ajustes à mão andam junto com as folhas (folha nova no meio, ou uma folha a menos).</summary>
    private void DeslocarAjustes(int depoisDe, int delta, bool copiarParaAProxima = false)
    {
        Dictionary<(int, int), T> Mover<T>(Dictionary<(int Pagina, int Celula), T> origem)
        {
            var novo = new Dictionary<(int, int), T>();
            foreach (var ((p, c), v) in origem)
            {
                if (delta < 0 && p == depoisDe + 1) continue; // a folha excluída
                if (p > depoisDe) novo[(p + delta, c)] = v;
                else novo[(p, c)] = v;
                if (copiarParaAProxima && p == depoisDe) novo[(p + 1, c)] = v;
            }
            return novo;
        }
        var ajustes = Mover(_ajustes);
        var giros = Mover(_girosPeca);
        _ajustes.Clear();
        foreach (var (k, v) in ajustes) _ajustes[k] = v;
        _girosPeca.Clear();
        foreach (var (k, v) in giros) _girosPeca[k] = v;
    }

    /// <summary>
    /// Ctrl+Enter: folha em branco logo abaixo da ativa. As folhas ficam "manuais" (cada peça onde está), no livre e
    /// também nos tamanhos prontos (lá as peças continuam no tamanho escolhido).
    /// </summary>
    private void NovaFolhaEmBranco()
    {
        if (_modoPoster || !PodeMexerEntreFolhas(avisar: true)) return;
        if (!ModoLivreElementos && !ProntoSimples) return;
        _preview.CancelarRecorte();
        int nova = _paginas.Count == 0 ? 0 : FolhaAtivaValida + 1;
        FixarTodasAsFolhas();
        DeslocarFolhasManuais(nova - 1, +1);
        _folhasEmBranco.Add(nova);
        RecriarLinhas();
        Recalcular();
        IrParaPagina(nova, rolar: true);
    }

    /// <summary>Ctrl+Shift+D: repete a folha ativa logo abaixo dela (no pronto, as mesmas fotos de novo).</summary>
    private void DuplicarFolha()
    {
        if (_modoPoster || _paginas.Count == 0 || !PodeMexerEntreFolhas(avisar: true)) return;
        _preview.CancelarRecorte();
        int p = FolhaAtivaValida;
        if (_soltas)
        {
            var mapa = FixarTodasAsFolhas();
            var pecas = mapa.Where(kv => kv.Key.Pagina == p).OrderBy(kv => kv.Key.Indice).Select(kv => kv.Value).ToList();
            DeslocarFolhasManuais(p, +1);
            if (pecas.Count == 0) _folhasEmBranco.Add(p + 1);
            foreach (var item in pecas)
            {
                var copia = item.CriarCopia();
                copia.Copias = 1;
                copia.FolhaFixa = p + 1;
                copia.MolduraFixa = item.MolduraFixa;
                copia.GiroFixo = item.GiroFixo;
                _itens.Add(copia);
            }
        }
        else
        {
            int porFolha = Math.Max(1, _layout.PorFolha);
            var fila = Fila.Montar(_itens.Select(i => (i, i.Copias)), 1);
            int ini = Math.Min(p * porFolha, fila.Count), fim = Math.Min(fila.Count, ini + porFolha);
            fila.InsertRange(fim, fila.GetRange(ini, fim - ini));
            // Folha cheia: a cópia é uma folha nova, com os mesmos ajustes; as de depois andam uma folha.
            if (fim - ini == porFolha) DeslocarAjustes(p, +1, copiarParaAProxima: true);
            ListaPelaFila(fila);
        }
        RecriarLinhas();
        Recalcular();
        IrParaPagina(Math.Min(p + 1, _paginas.Count - 1), rolar: true);
    }

    /// <summary>Tira a folha ativa com as peças dela (o Ctrl+Z traz de volta).</summary>
    private void ExcluirFolha()
    {
        if (_modoPoster || _paginas.Count == 0 || !PodeMexerEntreFolhas(avisar: true)) return;
        _preview.CancelarRecorte();
        _preview.LimparSelecao();
        int p = FolhaAtivaValida;
        if (_soltas)
        {
            var mapa = FixarTodasAsFolhas();
            foreach (var (chave, item) in mapa) if (chave.Pagina == p) _itens.Remove(item);
            _folhasEmBranco.Remove(p);
            DeslocarFolhasManuais(p, -1);
        }
        else
        {
            int porFolha = Math.Max(1, _layout.PorFolha);
            var fila = Fila.Montar(_itens.Select(i => (i, i.Copias)), 1);
            int ini = Math.Min(p * porFolha, fila.Count), fim = Math.Min(fila.Count, ini + porFolha);
            fila.RemoveRange(ini, fim - ini);
            DeslocarAjustes(p - 1, -1);
            ListaPelaFila(fila);
        }
        RecriarLinhas();
        Recalcular();
        IrParaPagina(Math.Min(p, Math.Max(0, _paginas.Count - 1)), rolar: true);
    }

    /// <summary>"Cortar para preencher" só destas fotos; igual ao geral = volta a seguir o geral.</summary>
    /// <summary>"Esticar a foto na peça" do menu: a foto inteira passa a ocupar a peça inteira (deformada).</summary>
    private void EsticarPecas(IReadOnlyList<int> indices)
    {
        if (_presetEfetivo == null) return;
        var celulas = CelulasDaPagina(_paginaAtual);
        var mapa = new Dictionary<int, int>();
        foreach (int i in indices.Where(i => i < _preview.Pecas.Count && i < celulas.Count))
        {
            var item = _preview.Pecas[i];
            mapa[i] = EncaixeImagem.CalcularComRotacao(item.LarguraPx, item.AlturaPx, celulas[i],
                item.EncaixeCom(_presetEfetivo.Encaixe), _presetEfetivo.GirarImagemAuto, item.Rotacao).Rotacao;
        }
        if (mapa.Count > 0) MarcarEsticadas(_paginaAtual, mapa);
    }

    private void DefinirCorteDasFotos(IEnumerable<ItemImagem> fotos, bool cortar)
    {
        var geral = _swCortar.Checked ? Encaixe.Preencher : Encaixe.Ajustar;
        var novo = cortar ? Encaixe.Preencher : Encaixe.Ajustar;
        foreach (var item in fotos) item.EncaixeProprio = novo == geral ? null : novo;
        Recalcular();
    }

    /// <summary>
    /// Camadas, como no Canva: muda qual peça fica por cima. A ordem das peças de uma folha é a ordem de desenho
    /// (a última fica por cima), então as folhas ficam "manuais" (cada peça onde está) e só a ordem muda.
    /// <paramref name="modo"/>: 1 = uma para a frente, -1 = uma para trás, 2 = à frente de todas, -2 = atrás de todas.
    /// </summary>
    private void MudarCamada(IReadOnlyList<int> indices, int modo)
    {
        if (_modoPoster || _paginas.Count == 0 || indices.Count == 0 || !PodeMexerEntreFolhas(avisar: true)) return;
        _preview.CancelarRecorte();
        int p = FolhaAtivaValida;
        if (_paginas[p].Count < 2) return;
        var mapa = FixarTodasAsFolhas();
        var ordem = mapa.Where(kv => kv.Key.Pagina == p).OrderBy(kv => kv.Key.Indice).Select(kv => kv.Value).ToList();
        var sel = indices.Where(i => mapa.ContainsKey((p, i))).Select(i => mapa[(p, i)]).ToHashSet();
        var nova = modo switch
        {
            2 => [.. ordem.Where(i => !sel.Contains(i)), .. ordem.Where(sel.Contains)],
            -2 => [.. ordem.Where(sel.Contains), .. ordem.Where(i => !sel.Contains(i))],
            _ => ordem.ToList(),
        };
        if (modo == 1)
            for (int k = nova.Count - 2; k >= 0; k--)
                if (sel.Contains(nova[k]) && !sel.Contains(nova[k + 1])) (nova[k], nova[k + 1]) = (nova[k + 1], nova[k]);
        if (modo == -1)
            for (int k = 1; k < nova.Count; k++)
                if (sel.Contains(nova[k]) && !sel.Contains(nova[k - 1])) (nova[k], nova[k - 1]) = (nova[k - 1], nova[k]);
        // Na lista, as peças desta folha ocupam os mesmos lugares, na ordem nova (a de baixo da lista fica por cima).
        var lugares = ordem.Select(i => _itens.IndexOf(i)).Where(i => i >= 0).Order().ToList();
        for (int k = 0; k < lugares.Count && k < nova.Count; k++) _itens[lugares[k]] = nova[k];
        RecriarLinhas();
        Recalcular();
        int pagina = _paginas.FindIndex(pg => pg.Any(sel.Contains));
        if (pagina >= 0)
        {
            IrParaPagina(pagina);
            _preview.Selecionar(_paginas[pagina].Select((it, k) => (it, k)).Where(t => sel.Contains(t.it)).Select(t => t.k));
        }
    }

    /// <summary>"Enviar para a folha": como arrastar até a outra folha, mantendo o lugar na folha.</summary>
    private void EnviarParaFolha(IReadOnlyList<int> indices, int destino)
    {
        var celulas = CelulasDaPagina(_paginaAtual);
        var validos = indices.Where(i => i >= 0 && i < celulas.Count).ToList();
        if (validos.Count == 0) return;
        MoverEntreFolhas(validos, destino, validos.Select(i => celulas[i]).ToList());
        IrParaPagina(_paginaAtual, rolar: true);
    }

    /// <summary>
    /// Espelha a foto das peças (todas as cópias, como o ⟳). A foto é espelhada antes do giro: com ela deitada na tela
    /// (90° ou 270°), espelhar "na horizontal" da tela é espelhar na vertical da foto.
    /// </summary>
    private void EspelharPecas(IReadOnlyList<int> indices, bool horizontal)
    {
        var celulas = CelulasDaPagina(_paginaAtual);
        var feitas = new HashSet<ItemImagem>();
        foreach (var i in indices)
        {
            if (i < 0 || i >= _preview.Pecas.Count || i >= celulas.Count) continue;
            var item = _preview.Pecas[i];
            if (!feitas.Add(item)) continue;
            int rot = EncaixeImagem.RotacaoTotal(item.LarguraPx, item.AlturaPx, celulas[i], _preview.Preset?.GirarImagemAuto ?? false, item.Rotacao);
            if (horizontal == (rot % 180 == 0)) item.EspelharH = !item.EspelharH;
            else item.EspelharV = !item.EspelharV;
        }
        RecriarLinhas();
        Recalcular();
    }

    /// <summary>
    /// Recorte confirmado na prévia (vale para todas as cópias da foto). No modo livre, a peça fica do tamanho
    /// do recorte, como no Word (a foto não muda de escala); num tamanho pronto, a peça continua do mesmo tamanho.
    /// </summary>
    private void AplicarRecorte(int indice, Retangulo recorte, Retangulo naFolha, int rotacaoUsuario, double giro)
    {
        if (indice < 0 || indice >= _preview.Pecas.Count) return;
        int pagina = _paginaAtual;
        var item = _preview.Pecas[indice];
        bool livre = ModoLivreElementos;
        giro = ((giro % 360) + 360) % 360;
        if (giro < 0.01 || giro > 359.99) giro = 0;
        var giros = GiroDasPecas(pagina);
        double giroAntes = giros != null && indice < giros.Count ? giros[indice] : 0;

        // Modo livre com peças arrumadas à mão (movidas ou giradas): o recorte muda o tamanho da peça e o motor
        // arrumaria as folhas de novo, desfazendo o que foi feito. Então as folhas ficam como estão (manuais).
        if (livre && !PaginaManual(pagina) && (_ajustes.Count > 0 || _girosPeca.Count > 0 || giro != 0)
            && PodeMexerEntreFolhas(avisar: false) && FixarTodasAsFolhas().TryGetValue((pagina, indice), out var fixa))
            item = fixa;

        item.Recorte = recorte;
        item.Rotacao = rotacaoUsuario;
        item.DeslocX = item.DeslocY = 0;
        if (livre) (item.LarguraMm, item.AlturaMm) = (naFolha.Largura, naFolha.Altura);
        if (livre && item.Fixa)
        {
            item.MolduraFixa = giro == 0 ? naFolha : EdicaoPagina.CaberGirado(naFolha, giro, _layout.AreaUtil);
            item.GiroFixo = giro;
        }
        else if (!livre && Math.Abs(giro - giroAntes) > 0.01)
        {
            // Tamanho pronto: a casa não muda de tamanho com o recorte; só o giro feito na alça ↻ do recorte.
            var celulas = CelulasDaPagina(pagina);
            if (indice < celulas.Count) DefinirGiro(pagina, indice, giro, EdicaoPagina.CaberGirado(celulas[indice], giro, _layout.AreaUtil));
        }
        RecriarLinhas();
        Recalcular();
    }

    private void TirarRecorte(ItemImagem item)
    {
        item.Recorte = null;
        item.DeslocX = item.DeslocY = 0;
        item.LarguraMm = item.AlturaMm = 0; // modo livre: volta à medida natural da foto inteira
        RecriarLinhas();
        Recalcular();
    }

    /// <summary>
    /// Gira as peças. Se a foto tem outras cópias e o pedido é "só esta", as cópias clicadas viram uma
    /// entrada nova na lista (mesma foto, girada), logo abaixo da original.
    /// </summary>
    private void GirarPecas(List<(ItemImagem Item, int Copias)> alvo, bool todasAsCopias)
    {
        foreach (var (item, copias) in alvo)
        {
            if (todasAsCopias || copias >= item.Copias)
            {
                item.Rotacao = (item.Rotacao + 90) % 360;
                item.DeslocX = item.DeslocY = 0;
                continue;
            }
            var girada = item.CriarCopia();
            girada.Copias = copias;
            girada.Rotacao = (item.Rotacao + 90) % 360;
            girada.DeslocX = girada.DeslocY = 0;
            item.Copias -= copias;
            _itens.Insert(_itens.IndexOf(item) + 1, girada);
        }
        RecriarLinhas();
        Recalcular();
    }

    /// <summary>
    /// Gira só a peça clicada, sem tirá-la do lugar: a foto vira até três entradas na lista
    /// (cópias antes dela, ela girada, cópias depois), na mesma ordem em que aparecem na folha.
    /// </summary>
    private void GirarUmaPeca(int indiceNaFolha)
    {
        var item = _preview.Pecas[indiceNaFolha];
        // Quantas cópias desta foto vêm antes da peça clicada na fila de impressão.
        int global = _paginaAtual * Math.Max(1, _layout.PorFolha) + indiceNaFolha;
        var fila = Fila.Montar(_itens.Select(i => (i, i.Copias)), 1);
        int antes = fila.Take(global).Count(i => ReferenceEquals(i, item));
        int depois = item.Copias - antes - 1;

        var girada = item.CriarCopia();
        girada.Copias = 1;
        girada.Rotacao = (item.Rotacao + 90) % 360;
        girada.DeslocX = girada.DeslocY = 0;

        int pos = _itens.IndexOf(item);
        var partes = new List<ItemImagem>();
        if (antes > 0) { item.Copias = antes; partes.Add(item); }
        partes.Add(girada);
        if (depois > 0)
        {
            var resto = antes > 0 ? item.CriarCopia() : item; // reaproveita a entrada original se ela sobrou
            resto.Copias = depois;
            partes.Add(resto);
        }
        _itens.RemoveAt(pos);
        _itens.InsertRange(pos, partes);
        RecriarLinhas();
        Recalcular();
    }

    // ---------------- Copiar / colar ----------------

    /// <summary>Peças copiadas com Ctrl+C (foto + quantas cópias).</summary>
    private List<(ItemImagem Item, int Copias)> _copiadas = [];
    /// <summary>Marca na área de transferência do Windows: "o último Ctrl+C foi de peças do FotoPrint".</summary>
    private const string FormatoPecas = "FotoPrint.Pecas";

    /// <summary>Onde estavam as peças copiadas (moldura e giro), para colar no mesmo lugar numa folha manual.</summary>
    private List<(Retangulo Moldura, double Giro)> _posicoesCopiadas = [];

    private void CopiarPecas(List<(ItemImagem Item, int Copias)> alvo, IReadOnlyList<int>? indices = null)
    {
        if (alvo.Count == 0) return;
        _copiadas = [.. alvo];
        var celulas = CelulasDaPagina(_paginaAtual);
        var giros = GiroDasPecas(_paginaAtual);
        _posicoesCopiadas = (indices ?? []).Where(i => i >= 0 && i < celulas.Count)
            .Select(i => (celulas[i], giros != null && i < giros.Count ? giros[i] : 0)).ToList();
        try
        {
            var dados = new DataObject();
            dados.SetData(FormatoPecas, "1");
            Clipboard.SetDataObject(dados, copy: false);
        }
        catch (System.Runtime.InteropServices.ExternalException) { /* área de transferência ocupada: segue só com a cópia interna */ }
    }

    private bool PodeColar()
    {
        try
        {
            return _copiadas.Count > 0 || Clipboard.ContainsFileDropList() || Clipboard.ContainsImage();
        }
        catch (System.Runtime.InteropServices.ExternalException) { return _copiadas.Count > 0; }
    }

    /// <summary>
    /// Ctrl+V: peças copiadas aqui viram mais cópias; arquivos copiados no Explorador e imagens copiadas
    /// (ex.: um print) entram na lista.
    /// </summary>
    /// <param name="ponto">Ponto na tela da prévia (botão direito no papel): o que for colado vai para lá.</param>
    private async void Colar(Point? ponto = null)
    {
        if (ponto is Point p && _preview.PontoNaFolha(p) is var (folha, mm)) { _paginaAtual = folha; _pontoColar = mm; }
        try { await ColarDaAreaDeTransferencia(); }
        finally { _pontoColar = null; }
    }

    private async Task ColarDaAreaDeTransferencia()
    {
        try
        {
            if (Clipboard.ContainsData(FormatoPecas) && _copiadas.Count > 0) { ColarPecas(); return; }
            if (Clipboard.ContainsFileDropList())
            {
                await AdicionarNaFolhaAtiva(Clipboard.GetFileDropList().Cast<string>().ToList());
                return;
            }
            if (Clipboard.ContainsImage())
            {
                using var imagem = Clipboard.GetImage();
                if (imagem != null)
                {
                    var pasta = Path.Combine(Path.GetTempPath(), "FotoPrint");
                    Directory.CreateDirectory(pasta);
                    var arquivo = Path.Combine(pasta, $"colada-{DateTime.Now:yyyyMMdd-HHmmss}.png");
                    imagem.Save(arquivo, System.Drawing.Imaging.ImageFormat.Png);
                    await AdicionarNaFolhaAtiva([arquivo]);
                    return;
                }
            }
        }
        catch (System.Runtime.InteropServices.ExternalException) { /* área de transferência ocupada */ }
        if (_copiadas.Count > 0) ColarPecas();
    }

    /// <summary>
    /// Colar arquivos ou imagem de fora (Ctrl+V ou botão direito na folha): as fotos entram na folha ATIVA, como as
    /// peças copiadas aqui. Sem folha ainda (ou no pôster / frente e verso), só entram na lista. Um passo no Ctrl+Z.
    /// </summary>
    private async Task AdicionarNaFolhaAtiva(List<string> arquivos)
    {
        var antes = _itens.ToHashSet();
        int pagina = _paginaAtual;
        bool tinhaFolhas = _paginas.Count > 0 && _itens.Count > 0 || _folhasEmBranco.Count > 0;
        _historicoSuspenso++;
        try
        {
            await AdicionarArquivos(arquivos);
            if (IsDisposed) return;
            var novos = _itens.Where(i => !antes.Contains(i)).ToList();
            if (!tinhaFolhas || novos.Count == 0 || _modoPoster || !PodeMexerEntreFolhas(avisar: false)) return;
            _itens.RemoveAll(novos.Contains);
            RecriarLinhas();
            Recalcular();
            var (copiadas, posicoes) = (_copiadas, _posicoesCopiadas);
            _copiadas = novos.Select(i => (i, i.Copias)).ToList();
            _posicoesCopiadas = [];
            _paginaAtual = Math.Clamp(pagina, 0, Math.Max(0, _paginas.Count - 1));
            if (!ColarNaFolhaAtiva())
            {
                _itens.AddRange(novos);
                RecriarLinhas();
                Recalcular();
            }
            (_copiadas, _posicoesCopiadas) = (copiadas, posicoes);
        }
        finally
        {
            _historicoSuspenso--;
            if (!IsDisposed) RegistrarEstado();
        }
    }

    /// <summary>Ctrl+X: copia e tira as peças; o Ctrl+V põe na folha que estiver ativa (para levar de uma folha a outra).</summary>
    private void RecortarPecas(IReadOnlyList<int> indices)
    {
        var alvo = PecasPorFoto(indices);
        if (alvo.Count == 0) return;
        CopiarPecas(alvo, indices);
        RemoverSelecao(indices);
    }

    private void ColarPecas()
    {
        if (ColarNaFolhaAtiva()) return;
        foreach (var (item, copias) in _copiadas)
        {
            if (_itens.Contains(item)) item.Copias = Math.Min(999, item.Copias + copias);
            else
            {
                // A foto foi removida depois de copiar: volta para a lista.
                item.Copias = copias;
                _itens.Add(item);
            }
        }
        RecriarLinhas();
        Recalcular();
    }

    // ---------------- Entre folhas (arrastar / recortar e colar) ----------------

    /// <summary>Mover entre folhas mexe na ordem das peças uma a uma: com multiplicador, cada cópia vira várias.</summary>
    private bool PodeMexerEntreFolhas(bool avisar)
    {
        string? motivo = _frenteVerso ? "No frente e verso as peças ficam presas ao par (frente e verso)."
            : _multiplicador.Value > 1 ? "Com o \"Multiplicar a lista\" acima de ×1, cada cópia vira várias peças.\nVolte para ×1 para levar peças de uma folha para outra."
            : null;
        if (motivo != null && avisar) MessageBox.Show(this, motivo, "FotoPrint", MessageBoxButtons.OK, MessageBoxIcon.Information);
        return motivo == null;
    }

    /// <summary>
    /// Refaz a lista a partir da fila de peças (uma entrada por peça, na ordem): peças seguidas da mesma foto voltam
    /// a ser uma linha com N cópias.
    /// </summary>
    private void ListaPelaFila(List<ItemImagem> fila)
    {
        _itens.Clear();
        foreach (var (item, copias) in Fila.Compactar(fila, i => i.CriarCopia()))
        {
            item.Copias = copias;
            _itens.Add(item);
        }
    }

    /// <summary>Peças da folha ativa soltas noutra folha (arrastando, como no Canva).</summary>
    private void MoverEntreFolhas(IReadOnlyList<int> indices, int destino, IReadOnlyList<Retangulo> molduras)
    {
        int origem = _paginaAtual;
        // Modo livre aceita uma folha a mais (nova, no fim: "Enviar para a folha" → "Nova folha").
        if (origem < 0 || origem >= _paginas.Count || destino < 0 || destino > _paginas.Count
            || (destino == _paginas.Count && !_soltas)) return;
        var validos = indices.Select((i, k) => (i, k)).Where(t => t.i >= 0 && t.i < _paginas[origem].Count).ToList();
        if (validos.Count == 0 || !PodeMexerEntreFolhas(avisar: true)) { Recalcular(); return; }

        if (!_soltas)
        {
            // Tamanho pronto (grade): a foto entra na casa onde foi solta e as outras andam uma casa.
            int porFolha = Math.Max(1, _layout.PorFolha);
            var centro = molduras[validos[0].k];
            double cx = centro.X + centro.Largura / 2, cy = centro.Y + centro.Altura / 2;
            var casas = _layout.Celulas;
            int casa = Enumerable.Range(0, casas.Count).MinBy(c =>
                Math.Pow(casas[c].X + casas[c].Largura / 2 - cx, 2) + Math.Pow(casas[c].Y + casas[c].Altura / 2 - cy, 2));
            var fila = Fila.Montar(_itens.Select(i => (i, i.Copias)), 1);
            var globais = validos.Select(t => origem * porFolha + t.i).Where(g => g < fila.Count).OrderBy(g => g).ToList();
            var movidas = globais.Select(g => fila[g]).ToList();
            for (int k = globais.Count - 1; k >= 0; k--) fila.RemoveAt(globais[k]);
            int alvo = Math.Min(destino * porFolha + casa, fila.Count);
            fila.InsertRange(alvo, movidas);
            ListaPelaFila(fila);
            RecriarLinhas();
            _paginaAtual = alvo / porFolha;
            Recalcular();
            return;
        }

        // Modo livre: as folhas viram "manuais" (cada peça fica onde está) e as levadas ficam onde foram soltas.
        var mapa = FixarTodasAsFolhas();
        var area = _layout.AreaUtil;
        var levadas = validos.Select(t => mapa[(origem, t.i)]).ToHashSet();
        var ocupadas = _itens.Where(i => i.FolhaFixa == destino && !levadas.Contains(i))
            .Select(i => EdicaoPagina.EnvolventeGirado(i.MolduraFixa, i.GiroFixo)).ToList();
        ItemImagem? primeira = null;
        foreach (var (i, k) in validos)
        {
            var item = mapa[(origem, i)];
            var moldura = molduras[k];
            var caixa = EdicaoPagina.EnvolventeGirado(moldura, item.GiroFixo);
            if (EdicaoPagina.LugarLivre(caixa, area, ocupadas) is Retangulo livre)
            {
                moldura = moldura with { X = moldura.X + livre.X - caixa.X, Y = moldura.Y + livre.Y - caixa.Y };
                caixa = livre;
            }
            ocupadas.Add(caixa);
            item.FolhaFixa = destino;
            item.MolduraFixa = moldura;
            primeira ??= item;
            // Na lista, vai para o fim (fica por cima das outras peças da folha).
            _itens.Remove(item);
            _itens.Add(item);
        }
        RecriarLinhas();
        Recalcular();
        // A folha de origem pode ter sumido (ficou vazia): procura onde a peça foi parar.
        int nova = _paginas.FindIndex(p => p.Contains(primeira!));
        if (nova >= 0) IrParaPagina(nova);
    }

    /// <summary>
    /// Modo livre: deixa todas as folhas "manuais" do jeito que estão na tela (com os ajustes à mão e os giros).
    /// Cada peça vira uma entrada fixa na lista. Devolve (folha, índice na folha) → entrada da peça.
    /// </summary>
    private Dictionary<(int Pagina, int Indice), ItemImagem> FixarTodasAsFolhas()
    {
        var mapa = new Dictionary<(int, int), ItemImagem>();
        for (int p = 0; p < _paginas.Count; p++)
        {
            var pecas = _paginas[p];
            if (PaginaManual(p))
            {
                for (int c = 0; c < pecas.Count; c++) mapa[(p, c)] = pecas[c];
                continue;
            }
            var celulas = CelulasDaPagina(p);
            var giros = GiroDasPecas(p);
            for (int c = 0; c < pecas.Count && c < celulas.Count; c++)
            {
                var item = pecas[c];
                ItemImagem fixa;
                if (!item.Fixa && item.Copias == 1) fixa = item;
                else
                {
                    // Uma cópia sai para uma entrada só dela (as outras continuam onde estão).
                    item.Copias--;
                    fixa = item.CriarCopia();
                    fixa.Copias = 1;
                    _itens.Insert(_itens.IndexOf(item) + 1, fixa);
                }
                fixa.FolhaFixa = p;
                // Tamanho mudado à mão vira a medida da peça (no pronto, a medida própria; senão voltaria à da grade).
                GravarMolduraFixa(fixa, celulas[c]);
                fixa.GiroFixo = giros != null && c < giros.Count ? giros[c] : 0;
                mapa[(p, c)] = fixa;
            }
        }
        // Os ajustes à mão já estão nas peças fixas.
        _ajustes.Clear();
        _girosPeca.Clear();
        return mapa;
    }

    /// <summary>
    /// Ctrl+V de peças copiadas aqui: entram na folha ATIVA (no fim dela; numa folha manual, no lugar de onde
    /// vieram ou no espaço livre mais perto). False = não deu (frente e verso, pôster, multiplicador): soma cópias.
    /// </summary>
    private bool ColarNaFolhaAtiva()
    {
        if (_modoPoster || _copiadas.Count == 0 || _paginas.Count == 0 || !PodeMexerEntreFolhas(avisar: false)) return false;
        int pagina = Math.Clamp(_paginaAtual, 0, _paginas.Count - 1);
        var novas = _copiadas.SelectMany(c => Enumerable.Repeat(c.Item, Math.Max(0, c.Copias))).ToList();
        if (novas.Count == 0) return false;

        bool manual = PaginaManual(pagina);
        // Como no Canva: colar não rearruma nada. As folhas ficam manuais (cada peça onde está) e as coladas entram
        // na folha ativa, no lugar de onde vieram (ou onde a foto foi solta / no meio da folha).
        if (_soltas && !manual)
        {
            FixarTodasAsFolhas();
            manual = true;
        }
        var coladas = new List<ItemImagem>();
        if (manual)
        {
            var area = _layout.AreaUtil;
            var usadas = new HashSet<ItemImagem>(_itens);
            var ocupadas = _itens.Where(i => i.Fixa && i.FolhaFixa == pagina)
                .Select(i => EdicaoPagina.EnvolventeGirado(i.MolduraFixa, i.GiroFixo)).ToList();
            // Colar num ponto (botão direito no papel): o grupo copiado vai junto para lá, sem desmanchar a formação.
            double gdx = 0, gdy = 0;
            if (_pontoColar is PointF alvo && _posicoesCopiadas.Count > 0)
            {
                var caixas = _posicoesCopiadas.Select(p => EdicaoPagina.EnvolventeGirado(p.Moldura, p.Giro)).ToList();
                double x0 = caixas.Min(c => c.X), y0 = caixas.Min(c => c.Y);
                double x1 = caixas.Max(c => c.Direita), y1 = caixas.Max(c => c.Inferior);
                var grupo = EdicaoPagina.Mover(new Retangulo(alvo.X - (x1 - x0) / 2, alvo.Y - (y1 - y0) / 2, x1 - x0, y1 - y0), 0, 0, area);
                (gdx, gdy) = (grupo.X - x0, grupo.Y - y0);
            }
            for (int k = 0; k < novas.Count; k++)
            {
                var origem = novas[k];
                var (l, a) = MotorLivre.CaberNaArea(TamanhoNaFolha(origem).Largura, TamanhoNaFolha(origem).Altura, area);
                // Sem lugar guardado (foto de fora): no ponto onde foi solta, ou no meio da folha, como no Canva.
                double cx = _pontoColar?.X ?? area.X + area.Largura / 2, cy = _pontoColar?.Y ?? area.Y + area.Altura / 2;
                var (moldura, giro) = k < _posicoesCopiadas.Count ? _posicoesCopiadas[k]
                    : (EdicaoPagina.Mover(new Retangulo(cx - l / 2, cy - a / 2, l, a), 0, 0, area), 0d);
                if (k < _posicoesCopiadas.Count) moldura = moldura with { X = moldura.X + gdx, Y = moldura.Y + gdy };
                var caixa = EdicaoPagina.EnvolventeGirado(moldura, giro);
                if (_preview.PermitirSobrepor)
                {
                    // Colar em cima de uma peça igual (mesmo lugar): desce um pouco, para dar para ver as duas.
                    for (int t = 0; t < 30 && ocupadas.Any(o => Math.Abs(o.X - caixa.X) < 0.5 && Math.Abs(o.Y - caixa.Y) < 0.5); t++)
                    {
                        var (dx, dy) = DeslocamentoCopia(caixa, area);
                        moldura = moldura with { X = moldura.X + dx, Y = moldura.Y + dy };
                        caixa = caixa with { X = caixa.X + dx, Y = caixa.Y + dy };
                    }
                }
                else if (EdicaoPagina.LugarLivre(caixa, area, ocupadas) is Retangulo livre)
                {
                    moldura = moldura with { X = moldura.X + livre.X - caixa.X, Y = moldura.Y + livre.Y - caixa.Y };
                    caixa = livre;
                }
                ocupadas.Add(caixa);
                // Foto que não está na lista (colada de fora, ou recortada com Ctrl+X) entra ela mesma na 1ª vez.
                var nova = usadas.Add(origem) ? origem : origem.CriarCopia();
                nova.Copias = 1;
                nova.FolhaFixa = pagina;
                nova.MolduraFixa = moldura;
                nova.GiroFixo = giro;
                _itens.Add(nova);
                coladas.Add(nova);
            }
        }
        else
        {
            // Grade ou modo livre automático: entram logo depois da última peça da folha ativa.
            var fila = Fila.Montar(_itens.Select(i => (i, i.Copias)), 1);
            int antes = _paginas.Take(pagina + 1).Sum(p => p.Count);
            fila.InsertRange(Math.Min(antes, fila.Count), novas);
            ListaPelaFila(fila);
        }
        RecriarLinhas();
        Recalcular();
        SelecionarItensNaFolha(coladas); // o que foi colado fica selecionado, como no Canva
        return true;
    }

    /// <summary>Ponto (mm) onde fotos soltas na folha devem ficar (arrastar arquivos para a prévia); null = meio da folha.</summary>
    private PointF? _pontoColar;

    /// <summary>Quanto uma cópia anda em relação à original (5 mm para baixo e para a direita; para dentro, na borda).</summary>
    private static (double Dx, double Dy) DeslocamentoCopia(Retangulo caixa, Retangulo area)
    {
        const double passo = 5;
        double dx = caixa.Direita + passo <= area.Direita + 0.01 ? passo : caixa.X - passo >= area.X - 0.01 ? -passo : 0;
        double dy = caixa.Inferior + passo <= area.Inferior + 0.01 ? passo : caixa.Y - passo >= area.Y - 0.01 ? -passo : 0;
        return (dx, dy);
    }

    /// <summary>
    /// Terminou de mover/redimensionar/girar na folha. Nas folhas soltas, como no Canva, cada peça passa a guardar o
    /// próprio lugar e tamanho (as folhas ficam manuais): a medida da lista mostra o tamanho de verdade e nada mais
    /// se rearruma depois.
    /// </summary>
    private void AoConcluirEdicao()
    {
        int p = _paginaAtual;
        if (_esticadas is var (pe, esticadas) && pe == p)
        {
            _esticadas = null;
            MarcarEsticadas(p, esticadas);
            return;
        }
        _esticadas = null;
        bool mexida = _ajustes.Keys.Any(k => k.Pagina == p) || _girosPeca.Keys.Any(k => k.Pagina == p);
        if (!_soltas || _modoPoster || PaginaManual(p) || !mexida || !PodeMexerEntreFolhas(avisar: false))
        {
            RegistrarEstado();
            return;
        }
        var selecionadas = _preview.Selecionadas;
        var mapa = FixarTodasAsFolhas();
        var itens = selecionadas.Where(i => mapa.ContainsKey((p, i))).Select(i => mapa[(p, i)]).ToList();
        RecriarLinhas();
        Recalcular();
        SelecionarItensNaFolha(itens);
    }

    /// <summary>Peças esticadas pela alça do lado (folha, peça → giro da foto), esperando o fim da edição.</summary>
    private (int Pagina, IReadOnlyDictionary<int, int> Pecas)? _esticadas;

    /// <summary>
    /// Terminou de esticar: como no Word, a foto fica deformada (esticada até a peça). As folhas ficam manuais (cada
    /// peça uma entrada) para só aquelas peças mudarem; a foto não gira sozinha depois disso.
    /// </summary>
    private void MarcarEsticadas(int p, IReadOnlyDictionary<int, int> esticadas)
    {
        var selecionadas = _preview.Selecionadas;
        var mapa = PaginaManual(p) ? null : FixarTodasAsFolhas();
        ItemImagem? Peca(int i) => mapa != null ? mapa.GetValueOrDefault((p, i))
            : p < _paginas.Count && i < _paginas[p].Count ? _paginas[p][i] : null;
        foreach (var (i, rot) in esticadas)
        {
            if (Peca(i) is not { } item) continue;
            item.EncaixeProprio = Encaixe.Esticar;
            item.Rotacao = rot;
            item.DeslocX = item.DeslocY = 0;
            if (ModoLivreElementos) item.ProporcaoTravada = false;
        }
        var itens = selecionadas.Select(Peca).OfType<ItemImagem>().ToList();
        RecriarLinhas();
        Recalcular();
        SelecionarItensNaFolha(itens);
    }

    /// <summary>A linha da foto selecionada na folha fica à vista na lista.</summary>
    private void MostrarLinhaSelecionada()
    {
        var linha = _listaImagens.Controls.OfType<LinhaImagem>().FirstOrDefault(l => l.Selecionada);
        if (linha == null) return;
        var visivel = _listaImagens.ClientRectangle;
        if (linha.Top < 0 || linha.Bottom > visivel.Bottom) _listaImagens.ScrollControlIntoView(linha);
    }

    /// <summary>Clique numa foto da lista: vai até a folha dela e seleciona as peças dela ali (como as camadas do Canva).</summary>
    private void SelecionarFotoNaFolha(ItemImagem item)
    {
        if (_modoPoster) return;
        if (!_swEditar.Checked) _swEditar.Checked = true;
        SelecionarItensNaFolha([item]);
        _preview.Focus();
    }

    /// <summary>A lista acende as fotos que têm peça selecionada na folha.</summary>
    private void MarcarLinhasSelecionadas()
    {
        var pecas = _preview.Pecas;
        var selecionadas = _preview.Selecionadas.Where(i => i < pecas.Count).Select(i => pecas[i]).ToHashSet();
        foreach (var l in _listaImagens.Controls.OfType<LinhaImagem>()) l.Selecionada = selecionadas.Contains(l.Item);
    }

    /// <summary>Seleciona na prévia as peças destas entradas (na folha da primeira), indo até ela.</summary>
    private void SelecionarItensNaFolha(IReadOnlyCollection<ItemImagem> itens)
    {
        if (itens.Count == 0 || _modoPoster || !_swEditar.Checked) return;
        var conjunto = itens.ToHashSet();
        int pagina = _paginas.FindIndex(pg => pg.Any(conjunto.Contains));
        if (pagina < 0) return;
        if (pagina != _paginaAtual) IrParaPagina(pagina, rolar: true);
        _preview.Selecionar(_paginas[pagina].Select((it, k) => (it, k)).Where(t => conjunto.Contains(t.it)).Select(t => t.k));
        MarcarLinhasSelecionadas(); // a linha acende na hora, sem esperar a prévia repintar
    }

    /// <summary>
    /// Ctrl+D / Duplicar. Folhas soltas (livre, ou pronto com medida própria/folhas manuais): como no Canva, a cópia
    /// aparece logo ao lado da original (5 mm para baixo e para a direita), por cima, já selecionada, e nada mais se
    /// mexe. Grade dos tamanhos prontos: mais uma cópia, na casa seguinte.
    /// </summary>
    private void DuplicarSelecao(IReadOnlyList<int> indices)
    {
        if (!_soltas || _modoPoster || !PodeMexerEntreFolhas(avisar: false)) { DuplicarPecas(PecasPorFoto(indices)); return; }
        _preview.CancelarRecorte();
        int p = FolhaAtivaValida;
        var mapa = FixarTodasAsFolhas();
        var area = _layout.AreaUtil;
        var originais = indices.Order().Where(i => mapa.ContainsKey((p, i))).Select(i => mapa[(p, i)]).ToList();
        if (originais.Count == 0) { Recalcular(); return; }
        // O grupo anda junto (a formação não muda).
        Retangulo Caixa(IEnumerable<ItemImagem> its) =>
            EdicaoPagina.Envolvente(its.Select(o => EdicaoPagina.EnvolventeGirado(o.MolduraFixa, o.GiroFixo)).ToList());
        var envolvente = Caixa(originais);
        var (dx, dy) = DeslocamentoCopia(envolvente, area);
        // Como no Canva: duplicou, levou a cópia para outro lugar e duplicou de novo = a próxima cópia repete o
        // mesmo movimento (a distância entre a original e a cópia), para fazer fileiras com espaço igual.
        if (_ultimaDuplicacao is var (origens, copias) && copias.Count == originais.Count && copias.All(originais.Contains)
            && origens.All(o => _itens.Contains(o) && o.Fixa && o.FolhaFixa == p))
        {
            var antes = Caixa(origens);
            double mx = envolvente.X - antes.X, my = envolvente.Y - antes.Y;
            if (Math.Abs(mx) > 0.01 || Math.Abs(my) > 0.01)
            {
                var destino = EdicaoPagina.Mover(envolvente, mx, my, area);
                (dx, dy) = (destino.X - envolvente.X, destino.Y - envolvente.Y);
            }
        }
        var novos = new List<ItemImagem>();
        foreach (var orig in originais)
        {
            var copia = orig.CriarCopia();
            copia.Copias = 1;
            copia.FolhaFixa = p;
            copia.MolduraFixa = orig.MolduraFixa with { X = orig.MolduraFixa.X + dx, Y = orig.MolduraFixa.Y + dy };
            copia.GiroFixo = orig.GiroFixo;
            _itens.Add(copia);
            novos.Add(copia);
        }
        _ultimaDuplicacao = (originais, novos);
        RecriarLinhas();
        Recalcular();
        SelecionarItensNaFolha(novos);
    }

    /// <summary>Última duplicação (originais → cópias): o próximo Ctrl+D nas cópias repete o movimento.</summary>
    private (List<ItemImagem> Origens, List<ItemImagem> Copias)? _ultimaDuplicacao;

    /// <summary>
    /// Delete / Remover. Folhas soltas: tira só estas peças e nada mais se mexe (a folha fica, mesmo vazia, como no
    /// Canva). Grade dos tamanhos prontos: uma cópia a menos (as outras andam).
    /// </summary>
    private void RemoverSelecao(IReadOnlyList<int> indices)
    {
        if (!_soltas || _modoPoster || !PodeMexerEntreFolhas(avisar: false)) { RemoverPecas(PecasPorFoto(indices)); return; }
        _preview.CancelarRecorte();
        int p = FolhaAtivaValida;
        var mapa = FixarTodasAsFolhas();
        foreach (var i in indices)
            if (mapa.TryGetValue((p, i), out var item)) _itens.Remove(item); // continua guardada para o Ctrl+Z
        if (!_itens.Any(i => i.Fixa && i.FolhaFixa == p)) _folhasEmBranco.Add(p);
        _preview.LimparSelecao();
        RecriarLinhas();
        Recalcular();
    }

    private void DuplicarPecas(List<(ItemImagem Item, int Copias)> alvo)
    {
        foreach (var (item, copias) in alvo) item.Copias = Math.Min(999, item.Copias + copias);
        RecriarLinhas();
        Recalcular();
    }

    private void RemoverPecas(List<(ItemImagem Item, int Copias)> alvo)
    {
        foreach (var (item, copias) in alvo)
        {
            item.Copias -= copias;
            if (item.Copias <= 0) _itens.Remove(item); // a foto continua guardada para o Ctrl+Z
        }
        _preview.LimparSelecao();
        RecriarLinhas();
        Recalcular();
    }

    /// <summary>
    /// Deixa a lista da esquerda igual a <see cref="_itens"/> (ordem, cópias, miniaturas). Reaproveita as linhas que
    /// já existem (só cria as das fotos novas e tira as que saíram), então a rolagem fica onde estava.
    /// </summary>
    private void RecriarLinhas()
    {
        var rolagem = _listaImagens.AutoScrollPosition;
        _listaImagens.SuspendLayout();
        try
        {
            var existentes = new Dictionary<ItemImagem, LinhaImagem>();
            foreach (var linha in _listaImagens.Controls.OfType<LinhaImagem>().ToList())
            {
                if (_itens.Contains(linha.Item) && existentes.TryAdd(linha.Item, linha)) continue;
                _listaImagens.Controls.Remove(linha);
                linha.Dispose();
            }
            int base_ = _listaImagens.Controls.Contains(_dicaVazia) ? 1 : 0;
            for (int k = 0; k < _itens.Count; k++)
            {
                var item = _itens[k];
                if (existentes.TryGetValue(item, out var linha)) linha.Sincronizar();
                else
                {
                    AdicionarLinha(item);
                    linha = _listaImagens.Controls.OfType<LinhaImagem>().Last(l => l.Item == item);
                }
                if (_listaImagens.Controls.GetChildIndex(linha) != base_ + k) _listaImagens.Controls.SetChildIndex(linha, base_ + k);
            }
            _dicaVazia.Visible = _itens.Count == 0;
        }
        finally { _listaImagens.ResumeLayout(); }
        _listaImagens.AutoScrollPosition = new Point(-rolagem.X, -rolagem.Y);
        MarcarLinhasSelecionadas();
    }

    private void AdicionarLinha(ItemImagem item)
    {
        var linha = new LinhaImagem(item);
        linha.CopiasAlteradas += (_, _) => Recalcular();
        linha.CorteAlterado += (_, _) => Recalcular();
        linha.Clicada += (_, _) => SelecionarFotoNaFolha(item);
        linha.MedidaAlterada += (_, _) =>
        {
            // Peça fixa numa folha manual: muda a moldura dela (o canto de cima fica no lugar).
            if (item.Fixa && ModoLivreElementos)
                item.MolduraFixa = item.MolduraFixa with { Largura = item.LarguraMm, Altura = item.AlturaMm };
            Recalcular();
        };
        linha.GirarClicado += (_, _) =>
        {
            item.Rotacao = (item.Rotacao + 90) % 360;
            // Modo livre: a moldura acompanha a foto (deitada ↔ em pé).
            if (ModoLivreElementos && item.LarguraMm > 0)
            {
                (item.LarguraMm, item.AlturaMm) = (item.AlturaMm, item.LarguraMm);
                if (item.Fixa) item.MolduraFixa = item.MolduraFixa with { Largura = item.LarguraMm, Altura = item.AlturaMm };
            }
            item.DeslocX = item.DeslocY = 0; // o enquadramento antigo não vale para a foto girada
            linha.AtualizarMiniatura();
            Recalcular(); // redesenha e entra no Ctrl+Z
        };
        linha.RemoverClicado += (_, _) =>
        {
            _itens.Remove(item);
            _listaImagens.Controls.Remove(linha);
            linha.Dispose();
            // A foto não é descartada aqui: o Ctrl+Z pode trazê-la de volta (descarta ao fechar o programa).
            _dicaVazia.Visible = _itens.Count == 0;
            Recalcular();
        };
        _todasAsFotos.Add(item);
        _dicaVazia.Visible = false;
        _listaImagens.Controls.Add(linha);
        Tema.Aplicar(linha);
        AjustarLarguraLinhas();
    }

    private void AjustarLarguraLinhas()
    {
        if (_rolagemLista == null) return; // ainda montando a tela
        int largura = _rolagemLista.LarguraUtil;
        foreach (Control c in _listaImagens.Controls) c.Width = largura;
    }

    // ---------------- Layout e páginas ----------------

    private void Recalcular()
    {
        if (_presetAtual == null) return;
        TrocarModoDasFixas();
        bool margem = _swMargem.Checked;
        if (ModoLivreElementos || _modoTamanho == ModoElementos)
            _presetAtual = PresetDosElementos();
        else if (_modoTamanho is 1 or 2)
        {
            // Tamanho livre: refaz o preset com a medida/quantidade da tela (no papel do último tamanho pronto).
            var papelLivre = Catalogo.BuscarPapel(_presetPronto.Papel, _papeis);
            _presetAtual = MontarPresetLivre(papelLivre, MargensPara(papelLivre));
        }
        _presetEfetivo = PresetEfetivo();
        var papel = Catalogo.BuscarPapel(_presetEfetivo.Papel, _papeis);
        var fisicas = MargensPara(papel);
        // Pronto "solto": alguma foto com medida própria, ou folhas manuais/em branco (as do pronto).
        _soltas = ModoLivreElementos
                  || ProntoSimples && (_itens.Any(i => i.TemMedidaPronta && i.Copias > 0) || _itens.Any(i => i.Fixa) || _folhasEmBranco.Count > 0);
        if (ModoLivreElementos) MontarFolhasLivres(papel, fisicas, margem);
        else
        {
            _layout = MotorLayout.Calcular(_presetEfetivo, papel, fisicas, margem);
            _moldurasLivres = [];
            _paginaManual = [];
            if (_soltas) MontarFolhasLivres(papel, fisicas, margem, _layout);
        }
        _preview.AvisoNaoCabe = !ModoLivreElementos;
        _preview.TextoNaoCabe = FaltaMedida ? TextoFaltaMedida : null;
        AtualizarInfoLivre();
        AtualizarResumoOpcoes();

        // Ajustes à mão só valem para a grade em que foram feitos: mudou a grade, começam do zero.
        // (Folhas manuais não entram: as peças delas guardam a posição nelas mesmas. Cada folha leva o número dela.)
        var todas = _soltas
            ? _moldurasLivres.SelectMany((m, p) => PaginaManual(p) ? [] : m.Select(c => (p, c)))
            : _layout.Celulas.Select(c => (p: 0, c));
        var chave = papel.Nome + "|" + string.Join(";", todas.Select(t => $"{t.p}:{t.c.X:0.###},{t.c.Y:0.###},{t.c.Largura:0.###},{t.c.Altura:0.###}"));
        if (chave != _chaveLayout)
        {
            _chaveLayout = chave;
            _ajustes.Clear();
            _girosPeca.Clear();
        }
        _preview.LinhasAteBorda = _swLinhasBorda.Checked;
        // Esticar (deformar) deixa as folhas manuais: só onde dá para mexer entre folhas (não no frente e verso/×N).
        _preview.PermitirEsticar = !_modoPoster && (ModoLivreElementos || ProntoSimples) && PodeMexerEntreFolhas(avisar: false);

        foreach (var card in _cards)
        {
            var p = card.Preset == _presetAtual ? _presetEfetivo : card.Preset;
            var papelCard = Catalogo.BuscarPapel(p.Papel, _papeis);
            card.LayoutFolha = MotorLayout.Calcular(p, papelCard, MargensPara(papelCard), margem);
        }

        if (_soltas) { /* folhas já montadas em MontarFolhasLivres */ }
        else if (_frenteVerso)
        {
            // Folhas intercaladas: frente 1, verso 1, frente 2, verso 2... (a ordem que o driver espera).
            _paginas = FrenteVerso.Paginar(ParesFrenteVerso(), _layout.PorFolha, (int)_multiplicador.Value);
            AtualizarInfoFrenteVerso();
        }
        else
        {
            var fila = Fila.Montar(_itens.Select(i => (i, i.Copias)), (int)_multiplicador.Value);
            _paginas = Fila.Paginar(fila, _layout.PorFolha);
        }
        if (_modoPoster) MontarFolhasPoster();
        IrParaPagina(_paginaAtual);
        AtualizarResumo();

        _dicaCortar.Text = _swCortar.Checked
            ? "A foto ocupa a peça toda; o que passar da medida é cortado."
            : "A foto sai inteira, na proporção original, sem cortes.";
        _infoMargem.Text = fisicas.Maior < 0.05
            ? "A impressora não informou margem própria."
            : $"A impressora já não imprime nos {Medidas.FormatarCm(fisicas.Maior)} cm da borda. " +
              "Por isso, desligar só faz diferença em impressão sem bordas.";
        _avisoMargem.Visible = !margem;
        _grupoFolhas.Visible = _linhaJuntar.Visible = ModoLivreElementos;
        RegistrarEstado(); // toda mudança que passa por aqui entra no Ctrl+Z
    }

    /// <summary>Folha que aparece no meio da tela (fotos: a tira rola; pôster: a atual).</summary>
    private int PaginaNaTela => _modoPoster ? _paginaAtual : Math.Clamp(_preview.PaginaVisivel, 0, Math.Max(0, _paginas.Count - 1));

    /// <param name="rolar">Rolar a tira até a folha (◀ ▶, Completar folha). Sem isso, só troca a folha ativa.</param>
    private void IrParaPagina(int indice, bool rolar = false)
    {
        _preview.CancelarRecorte();
        if (_modoPoster)
        {
            int totalFolhas = Math.Max(1, _folhasPoster.Count);
            _paginaAtual = Math.Clamp(indice, 0, totalFolhas - 1);
            if (_folhasPoster.Count > 0)
            {
                var (item, plano, folha) = _folhasPoster[_paginaAtual];
                _preview.Poster = new VisaoPoster(plano, folha, item, _visaoGeral, _swEmendas.Checked);
                _preview.MensagemVazia = null;
                _rotuloPagina.Text = _paginaCurta ? $"{_paginaAtual + 1} / {totalFolhas} · {folha.Nome}" : $"Folha {_paginaAtual + 1} de {totalFolhas}  ·  {folha.Nome}";
            }
            else
            {
                _preview.Poster = null;
                _preview.MensagemVazia = "Adicione uma foto para montar o pôster.\nCada foto da lista vira um pôster.";
                _rotuloPagina.Text = "Nenhuma folha";
            }
            _preview.Invalidate();
            _btnAnterior.Enabled = _paginaAtual > 0;
            _btnProxima.Enabled = _paginaAtual < totalFolhas - 1;
            _btnNovaFolha.Visible = _btnDuplicarFolha.Visible = false;
            return;
        }

        _preview.Poster = null;
        _preview.MensagemVazia = null;
        int total = Math.Max(1, _paginas.Count);
        _paginaAtual = Math.Clamp(indice, 0, total - 1);
        _preview.LayoutFolha = _layout;
        _preview.Preset = _presetEfetivo;
        _preview.Pecas = _paginas.Count > 0 ? _paginas[_paginaAtual] : [];
        _preview.TotalPaginas = total;
        _preview.PaginaAtiva = _paginaAtual;
        AtualizarCelulasPreview();
        _preview.LimparSelecao();
        if (rolar) _preview.RolarAte(_paginaAtual);
        _preview.Invalidate();
        AtualizarBarraEdicao();
        AtualizarRotuloPagina();
    }

    private void AtualizarRotuloPagina()
    {
        if (_modoPoster) return; // o pôster escreve o dele
        int total = Math.Max(1, _paginas.Count);
        int pagina = PaginaNaTela;
        _rotuloPagina.Text = (_frenteVerso && _paginas.Count > 0, _paginaCurta) switch
        {
            (true, false) => $"Folha {pagina / 2 + 1} de {total / 2}  ·  {(pagina % 2 == 0 ? "FRENTE" : "VERSO")}",
            (true, true) => $"{pagina / 2 + 1} / {total / 2} · {(pagina % 2 == 0 ? "Frente" : "Verso")}",
            (false, false) => $"Página {pagina + 1} de {total}",
            (false, true) => $"{pagina + 1} / {total}",
        };
        _btnAnterior.Enabled = pagina > 0;
        _btnProxima.Enabled = pagina < total - 1;
        _btnNovaFolha.Visible = _btnDuplicarFolha.Visible = !_frenteVerso;
        _btnNovaFolha.Enabled = ModoLivreElementos || ProntoSimples;
        _btnDuplicarFolha.Enabled = _paginas.Count > 0 && _itens.Count + _folhasEmBranco.Count > 0;
    }

    private void AtualizarResumo()
    {
        if (_modoPoster)
        {
            _resumoLista.Text = _itens.Count == 0
                ? "Nenhuma imagem"
                : $"{_itens.Count} foto(s) → {_folhasPoster.Count} folha(s) de pôster";
            // Alerta de resolução no tamanho do pôster.
            foreach (var linha in _listaImagens.Controls.OfType<LinhaImagem>())
            {
                var plano = PlanoPara(linha.Item.LarguraGirada, linha.Item.AlturaGirada);
                double dpi = plano == null ? 0 : EncaixeImagem.DpiEfetivo(plano.Imagem);
                linha.MostrarAlertaResolucao(EncaixeImagem.ResolucaoBaixa(dpi) ? dpi : null);
            }
            int baixasPoster = _listaImagens.Controls.OfType<LinhaImagem>().Count(l => l.AlertaResolucao);
            if (baixasPoster > 0) _resumoLista.Text += $"\n⚠ {baixasPoster} com resolução baixa para esse tamanho";
            return;
        }

        // Frente e verso: etiqueta FRENTE / VERSO em cada linha da lista.
        var linhas = _listaImagens.Controls.OfType<LinhaImagem>().ToList();
        for (int i = 0; i < linhas.Count; i++)
            linhas[i].DefinirPapel(!_frenteVerso ? null
                : i % 2 == 0 ? (i + 1 < linhas.Count ? $"FRENTE {i / 2 + 1}" : "SEM VERSO") : $"VERSO {i / 2 + 1}");

        bool livre = ModoLivreElementos;
        // Medida de cada foto: no livre, a dela; num tamanho pronto, a do tamanho escolhido ou a própria da foto.
        bool comMedida = livre || ProntoSimples;
        foreach (var l in linhas)
        {
            l.DefinirModoLivre(comMedida, pronto: !livre);
            l.MostrarCorte(_swCortar.Checked ? Encaixe.Preencher : Encaixe.Ajustar);
            if (comMedida && _layout != null) { var (ml, ma) = TamanhoNaFolha(l.Item); l.MostrarMedida(ml, ma); }
        }
        _btnCompletar.Visible = !_modoPoster && !_soltas;

        int pecas = _frenteVerso ? PecasFrente() : _paginas.Sum(p => p.Count);
        _resumoLista.Text = _itens.Count == 0 ? "Nenhuma imagem"
            : _frenteVerso
                ? $"{pecas} cartão(ões) · {_paginas.Count / 2} folha(s) frente e verso" +
                  (_itens.Count % 2 == 1 ? "\n⚠ A última foto está sem verso (fica de fora)" : _itens.Count < 2 ? "\nAdicione a foto do verso" : "")
                : $"{_itens.Count} imagem(ns) · {pecas} peça(s) · {_paginas.Count} folha(s)";

        if (_btnCompletar == null || _layout == null) return; // ainda montando a tela
        int faltam = Fila.PecasFaltando(pecas, _layout.PorFolha);
        _btnCompletar.Enabled = _itens.Count > 0 && faltam > 0;
        _btnCompletar.Text = _itens.Count == 0 ? "Completar folha"
            : faltam > 0 ? $"Completar folha (faltam {faltam})"
            : "✔ Folha completa";

        // Alerta de resolução: todas as células têm o mesmo tamanho, basta a primeira.
        foreach (var linha in _listaImagens.Controls.OfType<LinhaImagem>())
        {
            double? alerta = null;
            // Modo livre: cada foto na sua medida; com molde: todas as células têm o mesmo tamanho (basta a primeira).
            Retangulo? celula = livre || (ProntoSimples && linha.Item.TemMedidaPronta)
                ? (TamanhoNaFolha(linha.Item) is var (ml, ma) && ml > 0 ? new Retangulo(0, 0, ml, ma) : null)
                : _layout.PorFolha > 0 ? _layout.Celulas[0] : null;
            if (celula is Retangulo cel)
            {
                var (pos, _) = EncaixeImagem.CalcularComRotacao(linha.Item.LarguraPx, linha.Item.AlturaPx, cel,
                    linha.Item.EncaixeCom(_presetEfetivo.Encaixe), _presetEfetivo.GirarImagemAuto, linha.Item.Rotacao);
                double dpi = EncaixeImagem.DpiEfetivo(pos);
                if (EncaixeImagem.ResolucaoBaixa(dpi)) alerta = dpi;
            }
            linha.MostrarAlertaResolucao(alerta);
        }
        int baixas = _listaImagens.Controls.OfType<LinhaImagem>().Count(l => l.AlertaResolucao);
        if (baixas > 0) _resumoLista.Text += $"\n⚠ {baixas} com resolução baixa (passe o mouse no ⚠)";
    }

    // ---------------- Impressão ----------------

    private ConfirmarImpressaoForm? _confirmacao;
    /// <summary>Folhas escolhidas na confirmação da impressão (a partir de 0), ou null = todas.</summary>
    private List<int>? _folhasEscolhidas;

    /// <summary>Folhas que a pessoa vê numeradas: no frente e verso, folhas de papel (frente + verso = 1).</summary>
    private int TotalFolhasParaEscolher => _modoPoster ? _folhasPoster.Count : _frenteVerso ? _paginas.Count / 2 : _paginas.Count;

    /// <summary>Páginas (índices em <c>_paginas</c>) das folhas escolhidas; no frente e verso, a frente e o verso de cada uma.</summary>
    private List<int> PaginasDasFolhas(List<int>? folhas)
    {
        if (folhas == null) return Enumerable.Range(0, _paginas.Count).ToList();
        return _frenteVerso
            ? folhas.SelectMany(f => new[] { 2 * f, 2 * f + 1 }).Where(p => p < _paginas.Count).ToList()
            : folhas.Where(p => p < _paginas.Count).ToList();
    }

    /// <summary>Confirmação: resumo, preferências e troca de impressora (a mesma escolha do rodapé).</summary>
    private bool ConfirmarImpressao()
    {
        // Outra impressora pode ter outra margem, e mudar a grade apaga os ajustes feitos à mão.
        // Guardados aqui, voltam se a pessoa escolher de novo uma impressora com a mesma grade.
        string chave = _chaveLayout;
        var ajustes = _ajustes.ToList();
        var giros = _girosPeca.ToList();
        bool tinhaAjustes = ajustes.Count + giros.Count > 0;

        void Trocar(string impressora)
        {
            _cmbImpressora.SelectedItem = impressora;
            if (!tinhaAjustes || _chaveLayout != chave || _ajustes.Count + _girosPeca.Count > 0) return;
            foreach (var (k, v) in ajustes) _ajustes[k] = v;
            foreach (var (k, v) in giros) _girosPeca[k] = v;
            AtualizarCelulasPreview();
            RegistrarEstado();
        }

        ResumoImpressao Resumo()
        {
            var r = ResumoImpressao();
            if (DevmodeAtual() != null) r.Linhas.Insert(0, ("Preferências", "Alteradas (diferentes do padrão da impressora)"));
            if (tinhaAjustes && _chaveLayout != chave)
                r.Avisos.Insert(0, "A margem mudou: as peças movidas à mão voltaram para a grade.");
            bool cabe = _modoPoster ? _folhasPoster.Count > 0 : _layout.PorFolha > 0;
            if (!cabe) r.Avisos.Insert(0, "Este tamanho não cabe na folha com a margem desta impressora.");
            return r with { PodeImprimir = cabe };
        }

        using var confirmar = new ConfirmarImpressaoForm(Resumo, AbrirPreferenciasDriver, RestaurarDriverPadrao, () => DevmodeAtual() != null,
            [.. _cmbImpressora.Items.Cast<string>()], () => ImpressoraSelecionada, Trocar, TotalFolhasParaEscolher);
        _confirmacao = confirmar;
        try
        {
            bool ok = confirmar.ShowDialog(this) == DialogResult.OK;
            _folhasEscolhidas = confirmar.Folhas;
            return ok;
        }
        finally { _confirmacao = null; }
    }

    private void Imprimir()
    {
        if (_itens.Count == 0)
        {
            MessageBox.Show(this, "Adicione imagens antes de imprimir.", "FotoPrint", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (_modoPoster ? _folhasPoster.Count == 0 : _layout.PorFolha == 0)
        {
            MessageBox.Show(this, _modoPoster ? "Não foi possível montar o pôster com essas opções."
                : FaltaMedida ? TextoFaltaMedida : "Este tamanho não cabe na folha.",
                "FotoPrint", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        var impressora = ImpressoraSelecionada;
        if (impressora == null)
        {
            MessageBox.Show(this, "Nenhuma impressora encontrada.", "FotoPrint", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        // Confirmação: mostra o resumo e deixa abrir as preferências da impressora antes.
        if (!ConfirmarImpressao()) return;
        impressora = ImpressoraSelecionada!;

        _btnImprimir.Enabled = false;
        Cursor = Cursors.WaitCursor;
        try
        {
            var escolhidas = _folhasEscolhidas;
            if (_modoPoster)
                Impressao.ImprimirPoster(impressora, Papel.A4,
                    _folhasPoster.Where((_, i) => escolhidas == null || escolhidas.Contains(i)).ToList(), _swEmendas.Checked, DevmodeAtual());
            else
            {
                // Só as folhas escolhidas ("1-3, 5"); cada uma com as suas peças, ajustes e giros.
                var idx = PaginasDasFolhas(escolhidas);
                // Frente e verso: as folhas do verso saem deslocadas pela calibração desta impressora.
                var ajuste = _frenteVerso ? AjusteVersoAtual : null;
                Impressao.Imprimir(impressora, _layout.Papel, _presetEfetivo, idx.Select(i => _paginas[i]).ToList(),
                    j => CelulasDaPagina(idx[j]), _swLinhasBorda.Checked, DevmodeAtual(), j => GiroDasPecas(idx[j]),
                    ajuste is AjusteVerso a ? j => idx[j] % 2 == 1 ? (a.XMm, a.YMm) : (0, 0) : null);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Erro ao imprimir:\n\n" + ex.Message, "FotoPrint", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            Cursor = Cursors.Default;
            _btnImprimir.Enabled = true;
        }
    }

    private ResumoImpressao ResumoFrenteVerso()
    {
        string uniao = _uniao == UniaoMargem.Longa ? "margem longa" : "margem curta";
        var ajuste = AjusteVersoAtual;
        var linhas = new List<(string, string)>
        {
            ("Modo", $"Frente e verso manual  ·  união de {uniao}"),
            ("Tamanho", $"{_presetAtual.Nome}  ·  {_presetAtual.DescricaoTamanho}"),
            ("Cartões", $"{PecasFrente()}  ({_itens.Count / 2} modelo(s))"),
            ("Folhas", $"{_paginas.Count / 2} folha(s) = {_paginas.Count} páginas (frente e verso)"),
            ("Correção do verso", ajuste is AjusteVerso a ? $"X {a.XMm:+0.##;−0.##;0} mm · Y {a.YMm:+0.##;−0.##;0} mm" : "Sem calibração"),
        };
        var avisos = new List<string>
        {
            $"Nas Preferências, escolha \"Impressão frente e verso: Manual (União de {uniao})\". Quando o driver pedir, vire a folha para a direita e devolva à bandeja.",
        };
        if (ajuste == null) avisos.Add($"Esta impressora ainda não foi calibrada para {uniao}: o verso pode sair deslocado (Frente e verso → Calibrar).");
        if (_itens.Count % 2 == 1) avisos.Add("A última foto da lista está sem verso e fica de fora.");
        int baixas = _listaImagens.Controls.OfType<LinhaImagem>().Count(l => l.AlertaResolucao);
        if (baixas > 0) avisos.Add($"{baixas} foto(s) com resolução baixa: podem sair borradas.");
        int faltam = Fila.PecasFaltando(PecasFrente(), _layout.PorFolha);
        if (faltam > 0) avisos.Add($"A última folha não está cheia (cabem mais {faltam} cartões).");
        return new ResumoImpressao(linhas, avisos);
    }

    private ResumoImpressao ResumoPoster()
    {
        var planos = _folhasPoster.Select(f => f.Plano).Distinct().ToList();
        var primeiro = planos.FirstOrDefault();
        bool todosIguais = planos.All(p => primeiro != null
            && Math.Abs(p.AreaImagem.Largura - primeiro.AreaImagem.Largura) < 1
            && Math.Abs(p.AreaImagem.Altura - primeiro.AreaImagem.Altura) < 1 && p.Folhas.Count == primeiro.Folhas.Count);
        string tamanho = primeiro == null ? "-"
            : todosIguais ? Medidas.FormatarTamanhoCm(primeiro.AreaImagem.Largura, primeiro.AreaImagem.Altura)
            : "Varia conforme a foto";
        string grade = primeiro == null ? "-"
            : todosIguais ? $"{primeiro.Colunas} × {primeiro.Linhas} folhas {(primeiro.FolhaDeitada ? "deitadas" : "em pé")}"
            : "Varia conforme a foto";
        var linhas = new List<(string, string)>
        {
            ("Modo", $"Pôster  ·  {planos.Count} pôster(es)"),
            ("Tamanho final", tamanho),
            ("Grade", grade),
            ("Folhas", $"{_folhasPoster.Count} folha(s) A4"),
            ("Foto", _posterPorTamanho ? $"Largura de {_numLarguraFinal.Value:0.#} cm" : _swPosterCortar.Checked ? "Cortar para preencher" : "Imagem inteira (sem cortes)"),
            ("Emendas", _swEmendas.Checked ? "Com linhas de corte" : "Sem linhas"),
        };
        var avisos = new List<string>();
        int baixas = _listaImagens.Controls.OfType<LinhaImagem>().Count(l => l.AlertaResolucao);
        if (baixas > 0) avisos.Add($"{baixas} foto(s) com resolução baixa para esse tamanho: podem sair borradas.");
        if (_folhasPoster.Count > 20) avisos.Add($"São {_folhasPoster.Count} folhas: confira o tamanho antes de imprimir.");
        return new ResumoImpressao(linhas, avisos);
    }

    /// <summary>O que vai ser impresso, para a janela de confirmação (lida de novo depois das preferências).</summary>
    private ResumoImpressao ResumoImpressao()
    {
        if (_modoPoster) return ResumoPoster();
        if (_frenteVerso) return ResumoFrenteVerso();
        int pecas = _paginas.Sum(p => p.Count);
        int mult = (int)_multiplicador.Value;
        var papel = _layout.Papel;
        var linhas = new List<(string, string)>
        {
            ("Tamanho", ModoLivreElementos ? "Livre  ·  cada foto com a sua medida" : $"{_presetAtual.Nome}  ·  {_presetAtual.DescricaoTamanho}"),
            ("Papel", papel.Descricao),
            ("Folhas", _paginas.Count.ToString()),
            ("Peças", $"{pecas}  ({_itens.Count} foto(s){(mult > 1 ? $", multiplicado ×{mult}" : "")})"),
            ("Foto no quadro", _swCortar.Checked ? "Cortar para preencher" : "Imagem inteira (sem cortes)"),
            ("Espaço entre fotos", _swEspaco.Checked ? $"{_numEspaco.Value:0.0} cm" : "Sem espaço"),
            ("Margem de segurança", _swMargem.Checked ? $"{_numMargem.Value:0.0} cm" : "Desligada"),
            ("Linhas de corte", (_presetEfetivo.LinhaCorte, _swLinhasBorda.Checked) switch
            {
                (true, true) => "Em volta das fotos e até a borda da folha",
                (true, false) => "Em volta de cada foto",
                (false, true) => "Só até a borda da folha (sem contorno nas fotos)",
                _ => "Sem linhas",
            }),
        };

        var avisos = new List<string>();
        if (!_swMargem.Checked) avisos.Add("Margem de segurança desligada.");
        int baixas = _listaImagens.Controls.OfType<LinhaImagem>().Count(l => l.AlertaResolucao);
        if (baixas > 0) avisos.Add($"{baixas} foto(s) com resolução baixa: podem sair borradas.");
        int folhasAjustadas = _ajustes.Keys.Select(k => k.Pagina).Distinct().Count(p => p < _paginas.Count);
        if (folhasAjustadas > 0) avisos.Add($"{folhasAjustadas} folha(s) com peças movidas ou redimensionadas à mão.");
        int faltam = Fila.PecasFaltando(pecas, _layout.PorFolha);
        if (faltam > 0) avisos.Add($"A última folha não está cheia (cabem mais {faltam}).");
        return new ResumoImpressao(linhas, avisos);
    }

    // ---------------- Projeto (.fotoprint) e PDF ----------------

    /// <summary>Projeto aberto/salvo (null = trabalho avulso, sem arquivo).</summary>
    private string? _arquivoProjeto;
    /// <summary>Como estava a tela da última vez que o projeto foi salvo/aberto (para saber se mudou).</summary>
    private EstadoTela? _estadoSalvo;
    /// <summary>A tela "zerada" logo depois de abrir o programa (o "Novo" volta para ela).</summary>
    private EstadoTela? _estadoInicial;

    private ContextMenuStrip MontarMenuArquivo()
    {
        var menu = new ContextMenuStrip { ShowImageMargin = false, Font = Tema.Fonte(10) };
        void Item(string texto, string atalho, Action acao)
        {
            var mi = new ToolStripMenuItem(texto) { ShortcutKeyDisplayString = atalho };
            mi.Click += (_, _) => acao();
            menu.Items.Add(mi);
        }
        Item("🗗  Nova janela (outro trabalho)", "Ctrl+Shift+N", () => Janelas.Atual?.NovaJanela(null, this));
        menu.Items.Add(new ToolStripSeparator());
        Item("🗋  Novo", "Ctrl+N", NovoProjeto);
        Item("📂  Abrir projeto…", "Ctrl+O", AbrirProjetoDialogo);
        menu.Items.Add(new ToolStripSeparator());
        Item("💾  Salvar projeto", "Ctrl+S", () => SalvarProjeto(comoNovo: false));
        Item("💾  Salvar projeto como…", "Ctrl+Shift+S", () => SalvarProjeto(comoNovo: true));
        menu.Items.Add(new ToolStripSeparator());
        Item("📄  Exportar PDF (qualidade máxima)…", "Ctrl+E", ExportarPdfDialogo);
        Item("🖼  Exportar PNG (fundo transparente)…", "Ctrl+Shift+E", () => ExportarImagemDialogo(jpeg: false));
        Item("🖼  Exportar JPEG (alta qualidade)…", "Ctrl+Shift+J", () => ExportarImagemDialogo(jpeg: true));
        menu.Opening += (_, _) =>
        {
            var p = Tema.Atual;
            menu.BackColor = p.Superficie;
            foreach (ToolStripItem i in menu.Items) { i.BackColor = p.Superficie; i.ForeColor = p.Texto; }
        };
        return menu;
    }

    private bool ProjetoAlterado => _arquivoProjeto != null && _estadoSalvo != null && !Iguais(_estadoSalvo, CapturarEstado());

    private void AtualizarTitulo()
    {
        Text = _arquivoProjeto != null
            ? $"{Path.GetFileNameWithoutExtension(_arquivoProjeto)}{(ProjetoAlterado ? " •" : "")} — FotoPrint"
            : _numeroJanela > 1 ? $"FotoPrint — janela {_numeroJanela}"
            : "FotoPrint — MC Serviços";
    }

    /// <summary>Se há um projeto aberto com mudanças, pergunta se salva. False = o usuário cancelou.</summary>
    private bool ConfirmarDescartarProjeto()
    {
        if (!ProjetoAlterado) return true;
        var r = MessageBox.Show(this, $"Salvar as alterações em \"{Path.GetFileName(_arquivoProjeto)}\"?", "FotoPrint",
            MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
        if (r == DialogResult.Cancel) return false;
        return r == DialogResult.No || SalvarProjeto(comoNovo: false);
    }

    /// <summary>Começa do zero (folha inteira, lista vazia) e esquece o projeto aberto.</summary>
    private void NovoProjeto()
    {
        if (!ConfirmarDescartarProjeto() || _estadoInicial == null) return;
        Restaurar(_estadoInicial with { Itens = [] });
        _arquivoProjeto = null;
        _estadoSalvo = null;
        ZerarHistorico();
        AtualizarTitulo();
    }

    private void ZerarHistorico()
    {
        _historico.Clear();
        _posHistorico = -1;
        RegistrarEstado();
        AtualizarBarraEdicao();
    }

    /// <returns>True se salvou.</returns>
    private bool SalvarProjeto(bool comoNovo)
    {
        var arquivo = _arquivoProjeto;
        if (arquivo == null || comoNovo)
        {
            using var dlg = new SaveFileDialog
            {
                Title = "Salvar projeto",
                Filter = Projeto.Filtro,
                FileName = arquivo != null ? Path.GetFileName(arquivo) : $"Projeto {DateTime.Now:dd-MM-yyyy HHmm}{Projeto.Extensao}",
                AddExtension = true,
                DefaultExt = Projeto.Extensao,
            };
            if (dlg.ShowDialog(this) != DialogResult.OK) return false;
            arquivo = dlg.FileName;
        }
        Cursor = Cursors.WaitCursor;
        try
        {
            Projeto.Salvar(arquivo, DadosDoProjeto(), _itens);
            _arquivoProjeto = arquivo;
            _estadoSalvo = CapturarEstado();
            AtualizarTitulo();
            return true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Não foi possível salvar o projeto:\n\n" + ex.Message, "FotoPrint", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return false;
        }
        finally { Cursor = Cursors.Default; }
    }

    private ProjetoDados DadosDoProjeto() => new()
    {
        Preset = _presetAtual,
        PresetDeFabrica = _presetAtual.Protegido,
        Cortar = _swCortar.Checked,
        Contorno = _swContorno.Checked,
        Espaco = _swEspaco.Checked,
        EspacoCm = _numEspaco.Value,
        LinhasBorda = _swLinhasBorda.Checked,
        Margem = _swMargem.Checked,
        MargemCm = _numMargem.Value,
        Multiplicador = _multiplicador.Value,
        Ajustes = _ajustes.Select(kv => new AjusteProjeto
        {
            Pagina = kv.Key.Pagina,
            Celula = kv.Key.Celula,
            X = kv.Value.X,
            Y = kv.Value.Y,
            Largura = kv.Value.Largura,
            Altura = kv.Value.Altura,
            Giro = _girosPeca.TryGetValue(kv.Key, out var g) ? g : 0,
        }).ToList(),
        ModoPoster = _modoPoster,
        Colunas = _numColunas.Value,
        Linhas = _numLinhas.Value,
        PorTamanho = _posterPorTamanho,
        LarguraFinal = _numLarguraFinal.Value,
        PosterCortar = _swPosterCortar.Checked,
        Emendas = _swEmendas.Checked,
        LivreModo = _modoTamanho,
        LivreLargura = _medidaL,
        LivreAltura = _medidaA,
        LivreTravada = _medidaTravada,
        LivreJuntar = _swJuntar.Checked,
        FolhasEmBranco = _folhasEmBranco.Count > 0 ? [.. _folhasEmBranco.Order()] : null,
        LivreQuantidade = _numLivreQtd.Value,
        LivreRedondo = _segFormatoLivre.Selecionado == 1,
        FrenteVerso = _frenteVerso,
        MargemCurta = _uniao == UniaoMargem.Curta,
        Verso180 = _verso180Manual,
    };

    private void AbrirProjetoDialogo()
    {
        using var dlg = new OpenFileDialog { Title = "Abrir projeto", Filter = Projeto.Filtro };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        // Com trabalho nesta janela, o projeto abre numa janela nova (nada se perde, nada se mistura).
        if (!Vazia && Janelas.Atual != null) Janelas.Atual.NovaJanela([dlg.FileName], this);
        else _ = AbrirProjeto(dlg.FileName);
    }

    /// <summary>Roda na janela (a tela só pode ser mexida por ela), venha de onde vier a chamada.</summary>
    private void NaTela(Action acao)
    {
        if (IsDisposed) return;
        if (InvokeRequired) Invoke(acao); else acao();
    }

    /// <summary>Parte pesada de abrir um projeto (sem mexer na tela): tira as fotos do pacote e carrega cada uma.</summary>
    private static (ProjetoDados Dados, List<FotoNaLista> Itens)
        CarregarProjeto(string arquivo)
    {
        var (dados, pasta) = Projeto.Abrir(arquivo);
        // Cada arquivo do pacote é carregado uma vez; as outras entradas usam a mesma foto.
        var carregadas = new Dictionary<string, ItemImagem>(StringComparer.OrdinalIgnoreCase);
        var itens = new List<FotoNaLista>();
        foreach (var f in dados.Fotos)
        {
            ItemImagem item;
            if (carregadas.TryGetValue(f.Arquivo, out var primeira)) item = primeira.CriarCopia();
            else
            {
                var caminho = Path.Combine(pasta, f.Arquivo.Replace('/', Path.DirectorySeparatorChar));
                if (!File.Exists(caminho)) continue;
                item = ItemImagem.Carregar(caminho);
                carregadas[f.Arquivo] = item;
            }
            item.NomeOriginal = f.NomeOriginal;
            if (f.DpiMedida > 0) item.DpiDaMedida = f.DpiMedida;
            item.PaginaPdf = f.PaginaPdf;
            Retangulo? recorte = f.Recorte is [var x, var y, var l, var a] ? new Retangulo(x, y, l, a) : null;
            var moldura = f.Moldura is [var mx, var my, var ml, var ma] ? new Retangulo(mx, my, ml, ma) : default;
            int folha = f.Folha is int n && n >= 0 && f.Moldura != null ? n : -1;
            itens.Add(new FotoNaLista(item, Math.Max(1, f.Copias), f.DeslocX, f.DeslocY, EncaixeImagem.Normalizar(f.Rotacao),
                f.LarguraMm, f.AlturaMm, f.Travada, recorte, folha, moldura, folha >= 0 ? f.Giro : 0, f.EspelharH, f.EspelharV,
                f.ProntaLarguraMm, f.ProntaAlturaMm, f.Encaixe));
        }
        return (dados, itens);
    }

    private async Task AbrirProjeto(string arquivo)
    {
        if (!ConfirmarDescartarProjeto()) return;
        Cursor = Cursors.WaitCursor;
        try
        {
            var (dados, itens) = await Task.Run(() => CarregarProjeto(arquivo));
            NaTela(() => AplicarProjeto(arquivo, dados, itens));
        }
        catch (Exception ex)
        {
            Registro.Erro("Abrir projeto", ex);
            NaTela(() => MessageBox.Show(this, "Não foi possível abrir o projeto:\n\n" + ex.Message, "FotoPrint",
                MessageBoxButtons.OK, MessageBoxIcon.Error));
        }
        finally { NaTela(() => Cursor = Cursors.Default); }
    }

    /// <summary>Parte de abrir o projeto que mexe na tela (sempre na janela).</summary>
    private void AplicarProjeto(string arquivo, ProjetoDados dados,
        List<FotoNaLista> itens)
    {
        {
            // Tamanho: o de fábrica pelo nome; um personalizado igual, se existir aqui; senão o que veio no projeto.
            var salvo = dados.Preset ?? _presetAtual;
            var preset = _presets.FirstOrDefault(p => p.Protegido == dados.PresetDeFabrica && Catalogo.MesmoNome(p.Nome, salvo.Nome)
                             && (p.UsarAreaUtil || (Math.Abs(p.LarguraMm - salvo.LarguraMm) < 0.01 && Math.Abs(p.AlturaMm - salvo.AlturaMm) < 0.01)))
                         ?? salvo;

            var ajustes = dados.Ajustes.ToDictionary(a => (a.Pagina, a.Celula), a => new Retangulo(a.X, a.Y, a.Largura, a.Altura));
            var giros = dados.Ajustes.Where(a => a.Giro != 0).ToDictionary(a => (a.Pagina, a.Celula), a => a.Giro);
            var estado = new EstadoTela(itens, preset,
                dados.Cortar, dados.Contorno, dados.Espaco, Limitar(_numEspaco, dados.EspacoCm), dados.LinhasBorda,
                dados.Margem, Limitar(_numMargem, dados.MargemCm), Limitar(_multiplicador, dados.Multiplicador),
                ajustes, giros, "",
                dados.ModoPoster, Limitar(_numColunas, dados.Colunas), Limitar(_numLinhas, dados.Linhas), dados.PorTamanho,
                Limitar(_numLarguraFinal, dados.LarguraFinal), dados.PosterCortar, dados.Emendas,
                new ConfigLivre(Math.Clamp(dados.LivreModo, 0, 3), dados.LivreLargura, dados.LivreAltura, dados.LivreQuantidade, dados.LivreRedondo, dados.LivreTravada, dados.LivreJuntar),
                dados.FrenteVerso, dados.MargemCurta, dados.Verso180, dados.FolhasEmBranco);
            Restaurar(estado);
            // O Restaurar recalcula a grade (pode ter apagado os ajustes): devolve as peças para onde estavam.
            foreach (var (chave, r) in ajustes) _ajustes[chave] = r;
            foreach (var (chave, g) in giros) _girosPeca[chave] = g;
            AtualizarCelulasPreview();
            _preview.Invalidate();

            _arquivoProjeto = arquivo;
            ZerarHistorico();
            _estadoSalvo = CapturarEstado();
            AtualizarTitulo();
        }
    }

    private static decimal Limitar(NumericUpDown n, decimal v) => Math.Clamp(v, n.Minimum, n.Maximum);

    private void ExportarPdfDialogo()
    {
        if (_itens.Count == 0)
        {
            MessageBox.Show(this, "Adicione imagens antes de exportar.", "FotoPrint", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (_modoPoster ? _folhasPoster.Count == 0 : _layout.PorFolha == 0) return;
        if (!EscolherFolhas("Exportar PDF", out var escolhidas)) return;
        var nomeBase = _arquivoProjeto != null ? Path.GetFileNameWithoutExtension(_arquivoProjeto) : $"FotoPrint {DateTime.Now:dd-MM-yyyy HHmm}";
        using var dlg = new SaveFileDialog
        {
            Title = "Exportar PDF",
            Filter = "PDF (*.pdf)|*.pdf",
            FileName = nomeBase + ".pdf",
            AddExtension = true,
            DefaultExt = ".pdf",
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        Cursor = Cursors.WaitCursor;
        int paginas;
        try
        {
            if (_modoPoster)
            {
                var folhas = _folhasPoster.Where((_, i) => escolhidas == null || escolhidas.Contains(i)).ToList();
                ExportarPdf.Poster(dlg.FileName, folhas, _swEmendas.Checked);
                paginas = folhas.Count;
            }
            else
            {
                var idx = PaginasDasFolhas(escolhidas);
                ExportarPdf.Fotos(dlg.FileName, _layout.Papel, _presetEfetivo, idx.Select(i => _paginas[i]).ToList(),
                    j => CelulasDaPagina(idx[j]), j => GiroDasPecas(idx[j]), _swLinhasBorda.Checked);
                paginas = idx.Count;
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Não foi possível criar o PDF:\n\n" + ex.Message, "FotoPrint", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        finally { Cursor = Cursors.Default; }

        if (MessageBox.Show(this, $"PDF salvo com {paginas} página(s), em qualidade máxima:\n{dlg.FileName}\n\nAbrir agora?",
                "FotoPrint", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
        {
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(dlg.FileName) { UseShellExecute = true }); }
            catch { /* sem leitor de PDF instalado */ }
        }
    }

    /// <summary>
    /// Pergunta quais folhas (como no Canva: todas, ou "1-3, 5"). Com uma folha só, nem pergunta.
    /// False = cancelou. <paramref name="folhas"/> null = todas (números da tela, a partir de 0).
    /// </summary>
    private bool EscolherFolhas(string titulo, out List<int>? folhas)
    {
        folhas = null;
        int total = TotalFolhasParaEscolher;
        if (total <= 1) return true;
        using var f = new Form
        {
            Text = titulo + " — FotoPrint",
            Font = Tema.Fonte(10),
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterParent,
            ShowInTaskbar = false,
            MinimizeBox = false,
            MaximizeBox = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
        };
        var raiz = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(22, 18, 22, 16) };
        raiz.Controls.Add(new Label { Text = titulo, AutoSize = true, Font = Tema.Fonte(14, FontStyle.Bold), Margin = new Padding(0, 0, 0, 10) });
        raiz.Controls.Add(new Label { Text = "Quais folhas? Deixe vazio para todas, ou digite, por exemplo, 1-3, 5, 8.", AutoSize = true, Tag = "secundario", Margin = new Padding(0, 0, 0, 4) });
        var seletor = new SeletorFolhas(300) { Total = total };
        raiz.Controls.Add(seletor);
        var botoes = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, Width = 420, Margin = new Padding(0, 10, 0, 0) };
        var ok = new Botao { Text = "Continuar", Width = 150, Height = 44, Estilo = EstiloBotao.Primario, DialogResult = DialogResult.OK };
        var cancelar = new Botao { Text = "Cancelar", Width = 116, Height = 44, DialogResult = DialogResult.Cancel, Margin = new Padding(0, 0, 8, 0) };
        botoes.Controls.AddRange([ok, cancelar]);
        raiz.Controls.Add(botoes);
        f.Controls.Add(raiz);
        f.AcceptButton = ok;
        f.CancelButton = cancelar;
        seletor.Mudou += (_, _) => ok.Enabled = seletor.Valido;
        f.Shown += (_, _) => seletor.Focar();
        Tema.Escalar(f);
        Tema.Aplicar(f);
        if (f.ShowDialog(this) != DialogResult.OK || !seletor.Valido) return false;
        folhas = seletor.Todas ? null : seletor.Folhas;
        return true;
    }

    /// <summary>
    /// Cada folha vira uma imagem a 600 DPI no tamanho exato do papel: PNG com fundo transparente, ou JPEG em alta
    /// qualidade (qualidade 100, papel branco).
    /// </summary>
    private async void ExportarImagemDialogo(bool jpeg)
    {
        if (_itens.Count == 0)
        {
            MessageBox.Show(this, "Adicione imagens antes de exportar.", "FotoPrint", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (_modoPoster ? _folhasPoster.Count == 0 : _layout.PorFolha == 0) return;
        string formato = jpeg ? "JPEG" : "PNG", ext = jpeg ? ".jpg" : ".png";
        if (!EscolherFolhas("Exportar " + formato, out var escolhidas)) return;
        // Números das folhas (a partir de 0) como aparecem na tela: o arquivo leva o número dela ("folha 03").
        var numeros = escolhidas ?? Enumerable.Range(0, TotalFolhasParaEscolher).ToList();
        int folhas = _modoPoster ? numeros.Count : PaginasDasFolhas(escolhidas).Count;
        var nomeBase = _arquivoProjeto != null ? Path.GetFileNameWithoutExtension(_arquivoProjeto) : $"FotoPrint {DateTime.Now:dd-MM-yyyy HHmm}";
        using var dlg = new SaveFileDialog
        {
            Title = folhas > 1 ? $"Exportar {formato} ({folhas} folhas: um arquivo por folha)" : "Exportar " + formato,
            Filter = jpeg ? "Imagem JPEG (*.jpg)|*.jpg;*.jpeg" : "Imagem PNG (*.png)|*.png",
            FileName = nomeBase + ext,
            AddExtension = true,
            DefaultExt = ext,
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        // Tudo que a exportação precisa é copiado aqui; o desenho roda fora da tela (folhas grandes demoram).
        var arquivo = dlg.FileName;
        bool emendas = _swEmendas.Checked, linhasBorda = _swLinhasBorda.Checked;
        var folhasPoster = _folhasPoster.Where((_, i) => numeros.Contains(i)).ToList();
        var papel = _layout.Papel;
        var preset = _presetEfetivo;
        var idx = _modoPoster ? [] : PaginasDasFolhas(escolhidas);
        var paginas = idx.Select(i => _paginas[i].ToList()).ToList();
        var celulas = idx.Select(CelulasDaPagina).ToList();
        var giros = idx.Select(GiroDasPecas).ToList();
        bool poster = _modoPoster;
        // Nome de cada arquivo com o número da folha na tela (no frente e verso, a página: frente 1 = 1, verso 1 = 2...).
        var numerosArquivo = poster ? numeros : idx;
        int totalNumeros = poster ? _folhasPoster.Count : _paginas.Count;

        Cursor = Cursors.WaitCursor;
        _resumoLista.Text = $"Exportando {folhas} folha(s) em {formato}...";
        List<string> criados;
        try
        {
            criados = await Task.Run(() => poster
                ? ExportarPng.Poster(arquivo, folhasPoster, emendas, jpeg, numerosArquivo, totalNumeros)
                : ExportarPng.Fotos(arquivo, papel, preset, paginas, celulas, giros, linhasBorda, jpeg, numerosArquivo, totalNumeros));
        }
        catch (Exception ex)
        {
            Registro.Erro("Exportar " + formato, ex);
            MessageBox.Show(this, $"Não foi possível criar o {formato}:\n\n" + ex.Message, "FotoPrint", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        finally
        {
            Cursor = Cursors.Default;
            AtualizarResumo();
        }

        string onde = criados.Count == 1 ? criados[0] : $"{criados.Count} arquivos em {Path.GetDirectoryName(arquivo)}\n({Path.GetFileName(criados[0])}, ...)";
        string descricao = jpeg ? $"JPEG em alta qualidade ({ExportarPng.Dpi} DPI)" : $"PNG com fundo transparente ({ExportarPng.Dpi} DPI)";
        if (MessageBox.Show(this, $"{descricao} salvo:\n{onde}\n\nAbrir a pasta?",
                "FotoPrint", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
        {
            try { System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{criados[0]}\""); }
            catch { /* sem Explorer: ignora */ }
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!ConfirmarDescartarProjeto()) e.Cancel = true;
        base.OnFormClosing(e);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        foreach (var item in _todasAsFotos) item.Dispose();
        foreach (var copia in _versosGirados.Values) copia.Dispose();
        base.OnFormClosed(e);
    }
}
