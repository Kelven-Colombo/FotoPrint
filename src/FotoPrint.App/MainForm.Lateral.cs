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

    /// <summary>Cartão de um assunto dos Ajustes: título com ícone e as opções embaixo.</summary>
    private static FlowLayoutPanel CartaoAjuste(string icone, string titulo, params Control[] itens)
    {
        var cartao = Bloco(new Padding(14, 10, 12, 10));
        cartao.Margin = new Padding(0, 0, 0, 8);
        cartao.Controls.Add(new RotuloIcone { Icone = icone, Text = titulo, Font = Tema.Fonte(10.5f, FontStyle.Bold), Margin = new Padding(0, 0, 0, 4), Tag = "titulo" });
        cartao.Controls.AddRange(itens);
        return cartao;
    }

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
        // "Ajustes" (antes "Opções da impressão", 11/12/2026): cada assunto num cartão próprio, mais fácil de achar.
        _secaoOpcoes = new CabecalhoSecao { Text = "Ajustes da folha", Tag = "superficie", Margin = new Padding(0, 0, 0, 8) };
        _opcoesFotos = new FlowLayoutPanel
        {
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, FlowDirection = FlowDirection.TopDown,
            WrapContents = false, Padding = Padding.Empty, Margin = new Padding(0, 0, 0, 10),
        };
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
        var linhaCortar = LinhaOpcao("Preencher a peça (corta as sobras)", _swCortar, null, dicas,
            "Ligado: a foto ocupa a peça toda e o que passar é cortado.\nDesligado: a foto sai inteira, sem cortes.");
        var linhaContorno = LinhaOpcao("Contorno da peça", _swContorno, null, dicas,
            "Linha impressa em volta do quadro de cada foto (retângulo, redondo, moldura), para cortar à mão.\nCom peças selecionadas, mude só nelas pelo ⌗ da barra de cima.\n" +
            "O traçado da figura (Silhouette: vermelho, não imprime) é outra ferramenta, na aba Recorte.");
        var linhaBorda = LinhaOpcao("Guias até a borda (refiladora)", _swLinhasBorda, null, dicas,
            "Prolonga as linhas de corte até a borda da folha, alinhadas com as peças,\npara cortar na refiladora. As linhas nunca passam por cima das fotos.");
        var linhaEspaco = LinhaOpcao("Espaço entre as fotos", _swEspaco, _numEspaco, dicas, "Espaço em branco entre uma foto e outra.");
        var linhaMargem = LinhaOpcao("Margem de segurança", _swMargem, _numMargem, dicas,
            "Distância mínima das peças até a borda da folha.\nCada tamanho tem a sua (ex.: 3×4 usa 0,6 cm para o alicate de corte).");
        var linhaJuntar = LinhaOpcao("Juntar tudo na mesma folha", _swJuntar, null, dicas,
            "Só no modo livre.\nDesligado: cada página de PDF fica numa folha só dela (as fotos continuam juntas).\n" +
            "Ligado: as páginas de PDF também dividem a folha com o que couber.");
        var btnEstiloCorte = new Botao { Text = "⌗  Espessura e cor das linhas…", Estilo = EstiloBotao.Fantasma, Height = 36, Width = 260, Margin = new Padding(0, 2, 0, 0) };
        dicas.SetToolTip(btnEstiloCorte, "Escolher a espessura e a cor das linhas de corte (também no ⌗ da barra de cima).");
        btnEstiloCorte.Click += (_, _) => MostrarPopupCorte(btnEstiloCorte);
        _avisoMargem = new Label
        {
            Text = "⚠ Margem de segurança desligada",
            AutoSize = true,
            Tag = "aviso",
            Padding = new Padding(6, 3, 6, 3),
            Margin = new Padding(0, 4, 0, 0),
            Visible = false,
        };
        var cartoes = new List<FlowLayoutPanel>
        {
            // Reorganizado em 14/12/2026 ("meio misturadão"): a folha, a foto, e as linhas impressas.
            CartaoAjuste("📄", "Folha", linhaMargem, _infoMargem, _avisoMargem, linhaEspaco, linhaJuntar),
            CartaoAjuste("🖼", "Foto na peça", linhaCortar, _dicaCortar),
            CartaoAjuste("⌗", "Linhas impressas (cortar à mão)", linhaContorno, linhaBorda, btnEstiloCorte),
        };
        _grupoFolhas = _linhaJuntar = linhaJuntar;
        _opcoesFotos.Controls.AddRange([.. cartoes]);
        // Cartões na largura toda; dentro, as linhas também (o nome à esquerda, a chave encostada à direita).
        void Larguras()
        {
            int w = _opcoesFotos.MaximumSize.Width; // a coluna dá a largura (ColunaRolavel)
            if (w < 120) return;
            foreach (var cartao in cartoes)
            {
                cartao.MinimumSize = cartao.MaximumSize = new Size(w - cartao.Margin.Horizontal, 0);
                int dentro = w - cartao.Margin.Horizontal - cartao.Padding.Horizontal;
                foreach (Control c in cartao.Controls)
                {
                    if (c is TableLayoutPanel || c is Botao) c.Width = dentro;
                    else if (c is Label { AutoSize: true } l && l.Tag as string != null && l.Tag as string != "titulo") l.MaximumSize = new Size(dentro, 0);
                }
            }
        }
        _opcoesFotos.SizeChanged += (_, _) => Larguras();
        _opcoesFotos.VisibleChanged += (_, _) => Larguras();

        // Sempre abre recolhida (pedido de 08/12/2026): o resumo mostra as opções; clicar abre.
        _secaoOpcoes.Aberta = false;
        _opcoesFotos.Visible = false;
        _secaoOpcoes.Alternou += (_, _) => _opcoesFotos.Visible = _secaoOpcoes.Aberta;

        // --- Tamanho: Prontos | Medida | Quantidade ---
        var rotuloTamanho = new Label { Text = "Tamanho", AutoSize = true, Font = Tema.Fonte(11, FontStyle.Bold), Anchor = AnchorStyles.Left, Margin = new Padding(2, 0, 0, 0) };
        var btnRestaurar = new Botao { Text = "↺  Restaurar", Estilo = EstiloBotao.Fantasma, Width = 118, Height = 34, Anchor = AnchorStyles.Right, Margin = Padding.Empty };
        dicas.SetToolTip(btnRestaurar, "Volta esta aba ao padrão: as fotos se arrumam sozinhas de novo\n" +
            "(tira posições, tamanhos e giros mudados à mão, grupos, travas e folhas em branco). Ctrl+Z desfaz.");
        btnRestaurar.Click += (_, _) => RestaurarModoAtual();
        var tituloTamanho = new TableLayoutPanel { ColumnCount = 2, RowCount = 1, Height = 44, Width = 330, Margin = new Padding(0, 4, 0, 6) };
        tituloTamanho.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        tituloTamanho.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        tituloTamanho.Controls.Add(rotuloTamanho, 0, 0);
        tituloTamanho.Controls.Add(btnRestaurar, 1, 0);
        _segTamanho = new Segmentado { Opcoes = ["Livre", "Prontos", "Medida", "Por Quantidade"], Margin = new Padding(0, 0, 0, 12), Font = Tema.Fonte(9.5f) };
        dicas.SetToolTip(_segTamanho, "Livre: cada foto com a sua medida (ajuste na lista, com o cadeado da proporção).\n" +
            "Prontos: as fotos entram no molde do tamanho escolhido.\nMedida: digite a medida do molde em cm.\nPor Quantidade: diga quantas fotos quer em cada folha.");
        _segTamanho.Escolheu += (_, _) => EscolherModoTamanho(ModoDoSeg(_segTamanho.Selecionado));
        _dicaElementos = DicaBloco();
        _dicaElementos.Text = "Cada foto com a sua medida: mude na lista (o cadeado trava a proporção). " +
                              "Para encaixar todas num molde, clique num tamanho abaixo.";
        _dicaElementos.Margin = new Padding(2, 0, 0, 8);

        _painelPresets = GradeCards();
        _painelLivre = MontarPainelLivre();
        _painelLivre.Visible = false;
        _blocoFrenteVerso = MontarBlocoFrenteVerso();
        _blocoRecorte = MontarBlocoRecorte();

        return ColunaRolavel(largura =>
        {
            _larguraCards = largura;
            AjustarLarguraCards();
        }, _blocoFrenteVerso, _blocoRecorte, _secaoOpcoes, _opcoesFotos, tituloTamanho, _segTamanho, _dicaElementos, _painelPresets, _painelLivre);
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

    /// <summary>Modo da lateral: 0 = Fotos, 1 = Frente e verso, 2 = Pôster, 3 = Recorte (traçado e Silhouette).</summary>
    private int ModoAtual => _modoPoster ? 2 : _frenteVerso ? 1 : _modoRecorte ? 3 : 0;

    /// <summary>
    /// "Editar página" valendo de verdade. A chave só muda quando a PESSOA mexe nela (pedido de 11/12/2026: trocar de
    /// modo desligava a chave e a folha parecia travada); no frente e verso e no pôster ela fica escondida e sem efeito.
    /// </summary>
    private bool EditandoPagina => _swEditar.Checked && !_modoPoster && !_frenteVerso;

    private void AplicarModo(int modo)
    {
        _modoPoster = modo == 2;
        _frenteVerso = modo == 1;
        _modoRecorte = modo == 3;
        _segModo.Selecionado = modo;
        _blocoRecorte.Visible = _modoRecorte;
        if (_modoRecorte) { EntrarNoRecorte(); PreencherBlocoRecorte(); AtualizarBlocoRecorte(); }
        else SairDoRecorte();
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
        // Frente e verso e pôster: peças sempre na grade (a chave continua como a pessoa deixou; ver EditandoPagina).
        if (_modoPoster) _swMoverFoto.Checked = false;
        _swEditar.Visible = modo == 0;
        _swMoverFoto.Visible = !_modoPoster;
        _btnCompletar.Visible = !_modoPoster;
        _btnPosicao.Enabled = !_modoPoster;
        AtualizarBotoesVisao();
        AtualizarModo();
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


    /// <summary>Resumo das opções que aparece com a seção "Opções da impressão" fechada.</summary>
    private void AtualizarResumoOpcoes()
    {
        var partes = new List<string> { _swMargem.Checked ? $"margem {_numMargem.Value:0.0} cm" : "⚠ SEM margem" };
        if (_swEspaco.Checked) partes.Add($"espaço {_numEspaco.Value:0.0}");
        partes.Add(_swCortar.Checked ? "preenche" : "foto inteira");
        if (_swContorno.Checked) partes.Add("contorno");
        if (_swLinhasBorda.Checked) partes.Add("guias até a borda");
        _secaoOpcoes.ResumoAlerta = !_swMargem.Checked;
        _secaoOpcoes.Resumo = string.Join(" · ", partes);
    }
}
