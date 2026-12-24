using FotoPrint.Core;

namespace FotoPrint.App;

sealed partial class MainForm
{
    // ---------------- Pôster ----------------
    private bool _modoPoster;
    private bool _visaoGeral = true;
    private readonly Control _conteudoFotos, _conteudoPoster;
    private FlowLayoutPanel _painelPresetsPoster = null!;
    private readonly List<CardPoster> _cardsPoster = [];
    private NumericUpDown _numColunas = null!, _numLinhas = null!, _numLarguraFinal = null!;
    private Interruptor _swPosterCortar = null!, _swEmendas = null!;
    private Segmentado _segTipoPoster = null!;
    private Label _dicaTipoPoster = null!;
    private Botao _btnMexerPoster = null!, _btnMaisFotosPoster = null!, _btnVirarFolhas = null!, _btnArrumarPoster = null!;
    private Label _infoPoster = null!, _dicaAlturaPoster = null!, _dicaCortarPoster = null!;
    private Control _grupoPorFolhas = null!, _grupoPorTamanho = null!;
    /// <summary>False = o usuário escolhe quantas folhas; true = escolhe a largura da foto em cm.</summary>
    private bool _posterPorTamanho;
    private readonly List<(ItemImagem Item, PlanoPoster Plano, FolhaPoster Folha)> _folhasPoster = [];
    // Seções da aba Folha (e da aba Pôster). Seção nova: criar aqui, dar um resumo e pôr na lista de ColunaRolavel.
    private SecaoPainel _secTamanho = null!, _secQuadro = null!, _secMargem = null!, _secLinhas = null!, _secMarcas = null!;
    private SecaoPainel _secMontar = null!, _secTamanhoPoster = null!, _secEmendas = null!;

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
    /// Aba Folha: o que vale para todas as fotos. O tamanho (cartões com busca ou "do seu jeito"), a foto no quadro, a
    /// margem e as linhas para cortar à mão. Frente e verso e Silhouette ganham as seções deles em cima.
    /// </summary>
    private Control MontarPainelFotos()
    {
        var dicas = new ToolTip();
        // Chaves sem texto: o nome fica à esquerda da linha e a chave alinhada à direita (como nas configurações do celular).
        _swCortar = new Interruptor { Checked = true, Width = 44 };
        _swContorno = new Interruptor { Checked = false, Width = 44 };
        _swLinhasBorda = new Interruptor { Width = 44 };
        _swEspaco = new Interruptor { Width = 44 };
        _swMargem = new Interruptor { Checked = true, Width = 44 };
        _swJuntar = new Interruptor(); // fora da tela: só para projetos antigos que foram salvos com ele ligado
        _numEspaco = Numero(0.1m, 5m, EspacoPadraoCm, 0.1m, 1, 62);
        _numEspaco.Enabled = false;
        _numMargem = Numero(0.1m, 5m, 0.3m, 0.1m, 1, 62);
        _dicaCortar = Dica();
        _infoMargem = Dica();
        var linhaCortar = LinhaOpcao("Preencher a peça (corta as sobras)", _swCortar, null, dicas,
            "Ligado: a foto ocupa a peça toda e o que passar é cortado.\nDesligado: a foto sai inteira, sem cortes.");
        var linhaContorno = LinhaOpcao("Contorno da peça", _swContorno, null, dicas,
            "Linha impressa em volta do quadro de cada foto (retângulo, redondo, moldura), para cortar à mão.\nPara mudar só numa foto: aba Foto, Contorno.\n" +
            "O corte da Silhouette (vermelho, não imprime) é outra ferramenta, no trabalho Silhouette.");
        var linhaBorda = LinhaOpcao("Guias até a borda (refiladora)", _swLinhasBorda, null, dicas,
            "Prolonga as linhas de corte até a borda da folha, alinhadas com as peças,\npara cortar na refiladora. As linhas nunca passam por cima das fotos.");
        var linhaEspaco = LinhaOpcao("Espaço entre as fotos", _swEspaco, _numEspaco, dicas, "Espaço em branco entre uma foto e outra.");
        var linhaMargem = LinhaOpcao("Margem de segurança", _swMargem, _numMargem, dicas,
            "Distância mínima das peças até a borda da folha.\nCada tamanho tem a sua (ex.: 3×4 usa 0,6 cm para o alicate de corte).");
        var linhaJuntar = new Botao { Text = "⊟  Juntar tudo na mesma folha", Height = 38, Margin = new Padding(0, 0, 0, 8) };
        dicas.SetToolTip(linhaJuntar, "Traz as fotos de todas as folhas (e as páginas de PDF) para uma folha só.\nSe não couber, pergunta se pode diminuir. Ctrl+Z desfaz.");
        linhaJuntar.Click += (_, _) => JuntarTudo();
        _avisoMargem = new Label
        {
            Text = "⚠ Margem de segurança desligada",
            AutoSize = true,
            Tag = "aviso",
            Padding = new Padding(6, 3, 6, 3),
            Margin = new Padding(0, 4, 0, 0),
            Visible = false,
        };
        _linhaJuntar = linhaJuntar;
        _secMargem = new SecaoPainel("▢", "Margem e espaço", aberta: false, linhaMargem, _infoMargem, _avisoMargem, linhaEspaco);
        _secQuadro = new SecaoPainel("🖼", "Foto no quadro", aberta: false, linhaCortar, _dicaCortar);
        _secLinhas = new SecaoPainel("⌗", "Contorno e linhas de corte", aberta: false,
            [linhaContorno, .. ControlesDoTraco(contorno: true), linhaBorda, .. ControlesDoTraco(contorno: false)]);

        // --- Layout da folha: em cima, Livre / Por medida / Por Quantidade; embaixo, os tamanhos prontos com busca ---
        _buscaTamanho = new TextBox { Dock = DockStyle.Fill, PlaceholderText = "Procurar tamanho: 3x4, polaroid, 10x15…", AccessibleName = "Procurar tamanho", Margin = new Padding(3, 3, 3, 8) };
        // Tabela: a moldura do campo é desenhada pelo pai, em volta dele.
        var linhaBusca = new TableLayoutPanel { ColumnCount = 1, RowCount = 1, Height = 46, Margin = Padding.Empty };
        linhaBusca.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        linhaBusca.Controls.Add(_buscaTamanho, 0, 0);
        _buscaTamanho.TextChanged += (_, _) => { MontarCardsPresets(); AtualizarCards(); };
        _btnTodosTamanhos = new Botao { Text = "Ver todos os tamanhos", Estilo = EstiloBotao.Fantasma, Height = 36, Margin = new Padding(0, 0, 0, 10) };
        _btnTodosTamanhos.Click += (_, _) => { _todosTamanhos = !_todosTamanhos; _buscaTamanho.Clear(); MontarCardsPresets(); AtualizarCards(); };
        var rotuloPronto = new Label { Text = "Ou um tamanho pronto", AutoSize = true, Font = Tema.Fonte(9.5f, FontStyle.Bold), Margin = new Padding(0, 6, 0, 6) };
        _segTamanho = new Segmentado { Opcoes = ["Livre", "Por medida", "Por Quantidade"], Margin = new Padding(0, 0, 0, 8), Font = Tema.Fonte(9.5f) };
        dicas.SetToolTip(_segTamanho, "Livre: cada foto com a sua medida (clique na foto para mudar).\n" +
            "Por medida: digite a medida que vale para todas.\nPor Quantidade: diga quantas fotos quer em cada folha.");
        _segTamanho.Escolheu += (_, _) => EscolherModoTamanho(ModoDoSeg(_segTamanho.Selecionado));
        var btnRestaurar = new Botao { Text = "↺  Arrumar tudo de novo", Estilo = EstiloBotao.Fantasma, Height = 36, Margin = Padding.Empty };
        dicas.SetToolTip(btnRestaurar, "Volta ao padrão deste tamanho: as fotos se arrumam sozinhas de novo\n" +
            "(tira posições, tamanhos e giros mudados à mão, grupos, travas e folhas em branco). Ctrl+Z desfaz.");
        btnRestaurar.Click += (_, _) => RestaurarModoAtual();
        _dicaElementos = DicaBloco();
        _dicaElementos.Text = "Cada foto com a sua medida: clique nela para mudar.";
        _dicaElementos.Margin = new Padding(2, 0, 0, 8);

        _painelPresets = GradeCards();
        _painelLivre = MontarPainelLivre();
        _painelLivre.Visible = false;
        _blocoFrenteVerso = MontarBlocoFrenteVerso();
        _blocoRecorte = MontarBlocoRecorte();

        _secMarcas = new SecaoPainel("⌖", "Marcas de registro", aberta: false) { Visible = false };
        _secTamanho = new SecaoPainel("📐", "Layout da folha", aberta: true,
            _segTamanho, _dicaElementos, _painelLivre, linhaJuntar, rotuloPronto, linhaBusca, _painelPresets, _btnTodosTamanhos, btnRestaurar);

        SecaoPainel[] secoes = [_blocoFrenteVerso, _blocoRecorte, _secMarcas, _secTamanho, _secQuadro, _secMargem, _secLinhas];
        var larguras = LargurasDasSecoes(secoes);
        return ColunaRolavel(largura =>
        {
            larguras(largura);
            _larguraCards = _secTamanho.Dentro(largura);
            AjustarLarguraCards();
        }, secoes);
    }

    private TextBox _buscaTamanho = null!;
    private Botao _btnTodosTamanhos = null!;
    private bool _todosTamanhos;

    /// <summary>Tamanho livre: pela medida (cm) ou pela quantidade por folha (o programa calcula a medida).</summary>
    private FlowLayoutPanel MontarPainelLivre()
    {
        var bloco = Bloco(Padding.Empty);
        bloco.Tag = null;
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
        _numLivreQtd.ValueChanged += (_, _) => { if (!_carregando && _modoTamanho == 2) ReagruparNoMolde(2); Mudou(); };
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
        // As fotos do pôster: automático (um por foto) ou montar à mão, com as ferramentas do Livre.
        var dicas = new ToolTip();
        _segTipoPoster = new Segmentado { Opcoes = ["Um por foto", "Montar"], Width = 316, Margin = new Padding(0, 4, 0, 6) };
        dicas.SetToolTip(_segTipoPoster, "Um por foto: cada foto da lista vira um pôster, sozinho.\nMontar: as fotos ficam soltas no pôster, para mover, cortar, esticar e juntar mais.");
        _dicaTipoPoster = DicaBloco();
        Botao BotaoPoster(string texto, string dica, Action acao)
        {
            var b = new Botao { Text = texto, Width = 316, Height = 40, Margin = new Padding(0, 6, 0, 0) };
            dicas.SetToolTip(b, dica);
            b.Click += (_, _) => acao();
            return b;
        }
        _btnMexerPoster = BotaoPoster("✎  Mexer nas fotos", "Os mesmos pôsteres, um por foto, agora com as ferramentas de mover, cortar e esticar.", MontarOsPosteresDaTela);
        _btnMaisFotosPoster = BotaoPoster("+  Adicionar fotos a este pôster", "Entram no pôster que está na tela, por cima das outras.", () => _ = EscolherArquivos());
        _btnVirarFolhas = BotaoPoster("⟳  Virar as folhas (em pé ↔ deitadas)", "As mesmas folhas, na outra posição. As fotos acompanham.", VirarFolhasDaMontagem);
        _btnArrumarPoster = BotaoPoster("↺  Arrumar as fotos de novo", "Todas as fotos juntas no primeiro pôster, arrumadas pelo programa. Ctrl+Z desfaz.", ArrumarMontagemDeNovo);
        _btnVirarFolhas.Estilo = _btnArrumarPoster.Estilo = EstiloBotao.Fantasma;
        _secMontar = new SecaoPainel("🖼", "Como montar", aberta: true,
            _segTipoPoster, _dicaTipoPoster, _btnMexerPoster, _btnMaisFotosPoster, _btnVirarFolhas, _btnArrumarPoster);
        _segTipoPoster.Escolheu += (_, _) => TrocarTipoDePoster(montar: _segTipoPoster.Selecionado == 1);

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
        _secTamanhoPoster = new SecaoPainel("⤢", "Tamanho do pôster", aberta: true, _segPoster, _grupoPorFolhas, _grupoPorTamanho,
            _swPosterCortar, _dicaCortarPoster, _infoPoster,
            new Label { Text = "Atalhos", AutoSize = true, Font = Tema.Fonte(9.5f, FontStyle.Bold), Margin = new Padding(0, 14, 0, 6) }, _painelPresetsPoster);
        _secEmendas = new SecaoPainel("⌗", "Emendas", aberta: false, _swEmendas, dicaEmendas);

        void Mudou() { if (!_carregando) { _paginaAtual = 0; Recalcular(); } }
        _numColunas.ValueChanged += (_, _) => Mudou();
        _numLinhas.ValueChanged += (_, _) => Mudou();
        _numLarguraFinal.ValueChanged += (_, _) => Mudou();
        _swPosterCortar.CheckedChanged += (_, _) => Mudou();
        _segPoster.Escolheu += (_, _) => { DefinirPosterPorTamanho(_segPoster.Selecionado == 1); Mudou(); };
        _swEmendas.CheckedChanged += (_, _) => { AtualizarResumoOpcoes(); IrParaPagina(_paginaAtual); RegistrarEstado(); };
        DefinirPosterPorTamanho(false);

        SecaoPainel[] secoes = [_secMontar, _secTamanhoPoster, _secEmendas];
        var larguras = LargurasDasSecoes(secoes);
        return ColunaRolavel(largura =>
        {
            larguras(largura);
            int w = Math.Max(120, _secTamanhoPoster.Dentro(largura) / 2 - Tema.E(8));
            foreach (var c in _cardsPoster) c.Width = w;
        }, secoes);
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

    /// <summary>Modo da lateral: 0 = Fotos, 1 = Frente e verso, 2 = Pôster, 3 = Recorte (traçado e Silhouette).</summary>
    private int ModoAtual => AbaPoster ? 2 : _frenteVerso ? 1 : _modoRecorte ? 3 : 0;

    /// <summary>
    /// "Editar página" valendo de verdade. A chave só muda quando a PESSOA mexe nela (pedido de 11/12/2026: trocar de
    /// modo desligava a chave e a folha parecia travada); no frente e verso e no pôster ela fica escondida e sem efeito.
    /// Montando um pôster, sempre vale.
    /// </summary>
    private bool EditandoPagina => (_montandoPoster && !_folhasSeparadas) || (_swEditar.Checked && !AbaPoster && !_frenteVerso);

    private void AplicarModo(int modo)
    {
        _modoPoster = modo == 2 && !_posterMontagem;
        _montandoPoster = modo == 2 && _posterMontagem;
        if (!AbaPoster) _folhasSeparadas = false;
        _frenteVerso = modo == 1;
        _modoRecorte = modo == 3;
        _segModo.Selecionado = modo;
        _blocoRecorte.Visible = _secMarcas.Visible = _modoRecorte;
        if (_modoRecorte) { EntrarNoRecorte(); PreencherBlocoRecorte(); AtualizarBlocoRecorte(); }
        else SairDoRecorte();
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
        // Frente e verso e pôster: peças sempre na grade (a chave continua como a pessoa deixou; ver EditandoPagina).
        if (AbaPoster) _swMoverFoto.Checked = false;
        AtualizarRepetir();
        AtualizarBotoesVisao();
        AtualizarModo();
        MostrarPainel(_abaPainel);
        PintarArea();
    }

    private void AlternarModo(int modo)
    {
        if (ModoAtual == modo) return;
        _escolhidas.Clear();
        if (modo == 2 && !EscolherTipoDePoster()) { _segModo.Selecionado = ModoAtual; return; } // cancelou
        TrocarTrabalho(modo);
    }

    private void TrocarTrabalho(int modo)
    {
        bool saindoDaMontagem = _montandoPoster;
        AplicarModo(modo);
        MostrarPainel(AbaFolha); // trabalho novo começa pela folha
        _preview.DefinirZoom(1f);
        _paginaAtual = 0;
        Recalcular();
        AtualizarBarraEdicao();
        _folhaParaPoster = null;
        if (saindoDaMontagem) _folhaDepoisDoPoster = _frenteVerso ? null : AssinaturaDaFolha();
    }

    /// <summary>Cada seção fechada mostra o que está valendo: dá para conferir sem abrir.</summary>
    private void AtualizarResumoOpcoes()
    {
        _secMargem.ResumoAlerta = !_swMargem.Checked;
        _secMargem.Resumo = (MarcasAtivas ? "margem das marcas" : _swMargem.Checked ? $"margem {_numMargem.Value:0.0} cm" : "⚠ SEM margem")
            + (_swEspaco.Checked ? $" · espaço {_numEspaco.Value:0.0} cm" : " · fotos coladas");
        _secQuadro.Resumo = _swCortar.Checked ? "preenche o quadro (corta as sobras)" : "foto inteira, sem cortes";
        _secLinhas.Resumo = (_swContorno.Checked, _swLinhasBorda.Checked) switch
        {
            (true, true) => "contorno e guias até a borda",
            (true, false) => "contorno das fotos",
            (false, true) => "guias até a borda",
            _ => "sem linhas",
        };
        _secTamanho.Resumo = _modoTamanho switch
        {
            0 => _presetAtual?.Nome ?? "",
            1 => MedidaDefinida ? $"medida {_presetAtual?.Nome}" : "medida ainda vazia",
            2 => $"{_numLivreQtd.Value} por folha",
            _ => "livre: cada foto com a sua medida",
        };
        _secMarcas.Resumo = _config.RecorteMargemNormal ? "sem marcas, margem normal" : $"marcas do Studio a {Medidas.FormatarCm(SilhInsetMm)} cm da borda";
        _blocoFrenteVerso.Resumo = _uniao == UniaoMargem.Curta ? "margem curta" : "margem longa";
        _secEmendas.Resumo = _swEmendas.Checked ? "com linhas de corte" : "sem linhas";
        _secMontar.Resumo = _posterMontagem ? "montar à mão" : "um pôster por foto";
        _secTamanhoPoster.Resumo = _posterPorTamanho ? $"{_numLarguraFinal.Value:0.#} cm de largura" : $"{_numColunas.Value} × {_numLinhas.Value} folhas";
    }
}
