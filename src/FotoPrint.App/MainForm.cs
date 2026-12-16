using FotoPrint.Core;

namespace FotoPrint.App;

sealed partial class MainForm : Form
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
    private readonly Botao _btnAcaoEdicao, _btnDesfazer, _btnRefazer;
    private readonly ContextMenuStrip _menuAlinhar;

    public MainForm(string[] arquivosIniciais) : this(arquivosIniciais, 1) { }

    public MainForm(string[] arquivosIniciais, int numeroJanela)
    {
        Deactivate += (_, _) => FecharMenuAberto();
        _numeroJanela = numeroJanela;
        // Todas as janelas usam a MESMA configuração (senão uma apagaria o que a outra gravou).
        _config = Janelas.Config ?? _arm.CarregarConfig();
        EstiloCorte.Carregar(_config);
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
        _btnInicio = new Botao { Text = "🏠", Width = 42, Height = 40, Estilo = EstiloBotao.Fantasma, Margin = new Padding(0, 0, 4, 0), Font = Tema.Fonte(12) };
        dicas.SetToolTip(_btnInicio, "Página inicial: modelos, recentes e tamanhos");
        _btnInicio.Click += (_, _) => AlternarInicio();
        marca.Controls.AddRange([_btnInicio, btnArquivo, _btnDesfazer, _btnRefazer]);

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
        var btnAtalhos = new Botao { Text = "?", Width = 42, Height = 40, Estilo = EstiloBotao.Fantasma, Font = Tema.Fonte(12, FontStyle.Bold), Margin = Padding.Empty };
        dicas.SetToolTip(btnAtalhos, "Atalhos do teclado (F1)");
        btnAtalhos.Click += (_, _) => MostrarAtalhos();
        // Versão nova no GitHub (Atualizacao.cs): aparece só quando existe.
        _btnAtualizar = new Botao { Text = "⭳  Atualizar", Width = 150, Height = 40, Estilo = EstiloBotao.Ligado, Margin = new Padding(0, 0, 8, 0), Visible = false };
        _btnAtualizar.Click += async (_, _) => { if (_novaVersao != null) await Atualizacao.Iniciar(this, _novaVersao); };
        _dicaAtualizar = dicas;
        acoes.Controls.AddRange([_btnImprimirTopo, _btnTema, btnAtalhos, btnTelaCheia, btnConfig, btnPresets, _btnAtualizar]);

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
        // O "Alinhar" virou um ícone com menu dentro da barra de ferramentas (11/12/2026: o botão com texto ficava repetido).
        _menuAlinhar = MontarMenuAlinhar();
        // Só no modo pôster: ver o pôster inteiro ou folha por folha.
        _segVisao = new Segmentado { Opcoes = ["Pôster inteiro", "Folha a folha"], Width = 236, Height = 40, Visible = false, Margin = Padding.Empty };
        _segVisao.Escolheu += (_, _) => { _visaoGeral = _segVisao.Selecionado == 0; IrParaPagina(_paginaAtual); };
        _barraSelecao = MontarBarraSelecao(dicas);
        // "Mover foto" e "Editar página" saíram da tela (12/12/2026): a edição está sempre ligada e mexer na foto dentro
        // do quadro é o "Ajustar a foto na moldura" (duplo clique). As chaves seguem no código, sempre no mesmo estado.
        barraEdicao.Controls.AddRange([_barraSelecao, _btnAcaoEdicao, _segVisao]);
        barraEdicao.Resize += (_, _) => AtualizarBarraSelecao();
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
            int meio = Med(6 * 38 + 3 * 54 + 2 * 15 + 36 + 36 + 6 + 8 + 16);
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
        _btnAtualizar.VisibleChanged += (_, _) => ConferirCabecalho();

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
        // Posição e camadas (como o painel do Canva) ganhou botão próprio, bem à vista, logo abaixo do Adicionar.
        _btnPosicao = new Botao { Text = "🗂", Dock = DockStyle.Right, Width = 48, Estilo = EstiloBotao.Ligado };
        dicas.SetToolTip(_btnPosicao, "Organizar: as camadas de todas as folhas (arraste para mudar qual fica por cima), alinhar, medidas e cantos arredondados");
        _btnPosicao.Click += (_, _) => AbrirPainelPosicao(camadas: true);
        // "Adicionar imagens" e, ao lado, só o ícone do Organizar (camadas).
        var linhaAdicionar = new Panel { Dock = DockStyle.Top, Height = 48 };
        btnAdicionar.Dock = DockStyle.Fill;
        linhaAdicionar.Controls.Add(btnAdicionar);
        linhaAdicionar.Controls.Add(new Panel { Dock = DockStyle.Right, Width = 8 });
        linhaAdicionar.Controls.Add(_btnPosicao);
        esquerda.Controls.Add(linhaAdicionar);
        var tituloImagens = Titulo("Imagens");
        tituloImagens.Height = 34;
        esquerda.Controls.Add(tituloImagens);
        MontarPainelPosicao(dicas);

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
        // Miniaturas das folhas (como no Canva): abre/fecha uma faixa embaixo da prévia.
        _btnMiniaturas = new Botao { Text = "▦", Width = 36, Height = 36, Estilo = EstiloBotao.Fantasma, Margin = new Padding(6, 0, 0, 0) };
        dicas.SetToolTip(_btnMiniaturas, "Miniaturas das folhas: clique para ir, arraste para mudar a ordem");
        _btnMiniaturas.Click += (_, _) => AlternarMiniaturas();
        barraPaginas.Controls.AddRange([_btnAnterior, _rotuloPagina, _btnProxima, _btnNovaFolha, _btnDuplicarFolha, _btnMiniaturas]);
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
                if (IsHandleCreated) BeginInvoke(() => { if (_modoPoster) IrParaPagina(_paginaAtual); else AtualizarRotuloPagina(); });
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
        _miniaturas = new MiniaturasFolhas { Dock = DockStyle.Bottom, Height = 132, Visible = _config.MiniaturasAbertas };
        MontarMiniaturas();
        centro.Controls.Add(_miniaturas);

        // ---------- Direita: Fotos | Frente/verso | Pôster, e o cartão de impressão fixo no pé ----------
        var direita = _painelDireito = new Panel { Dock = DockStyle.Fill, Margin = new Padding(6, 12, 10, 10) };
        _segModo = new Segmentado { Opcoes = ["📷 Fotos", "Frente/verso", "🖼 Pôster", "✂ Recorte"], Dock = DockStyle.Top, Height = 46 };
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
            RecalcularMantendoPecas(); // outra impressora pode ter outra margem: não mexe no que foi arrumado
        };
        // Chaves que o programa lembra (a margem de segurança não: sempre começa ligada).
        _swEspaco.Checked = _config.UsarEspacamento;
        _numEspaco.Value = Math.Clamp((decimal)Math.Round(_config.EspacamentoCm, 1), _numEspaco.Minimum, _numEspaco.Maximum);
        _numEspaco.Enabled = _swEspaco.Checked;
        _swCortar.CheckedChanged += (_, _) => { if (!_carregando && !_restaurando) LimparCortePorFoto(); OpcoesAlteradas(); };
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
            PedirAtualizarPosicao();
            // A medida na lista acompanha enquanto arrasta a alça (como o L × A do Canva).
            if (_soltas && novos.Count == 1)
                foreach (var (indice, r) in novos)
                    if (indice < _preview.Pecas.Count
                        && _listaImagens.Controls.OfType<LinhaImagem>().FirstOrDefault(l => l.Item == _preview.Pecas[indice]) is { } linha)
                        linha.MostrarMedida(r.Largura, r.Altura);
        };
        // "Traçar": contorno calculado em segundo plano ficou pronto → repinta.
        void TracadoPronto() { if (IsHandleCreated && !IsDisposed) BeginInvoke(() => { _preview.Invalidate(); PedirMiniaturas(); }); }
        TracadoPecas.Atualizou += TracadoPronto;
        FormClosed += (_, _) => TracadoPecas.Atualizou -= TracadoPronto;
        _preview.SoltouNaMoldura += (origem, vazia) =>
        {
            if (origem < _preview.Pecas.Count && vazia < _preview.Pecas.Count)
                PreencherMoldura(_preview.Pecas[vazia], _preview.Pecas[origem], tirarOrigem: true);
        };
        _preview.Esticou += (esticadas, cortou) =>
        {
            _esticadas = (_paginaAtual, esticadas, cortou);
            _corteSeco = cortou ? _preview.CorteSeco : null;
        };
        // Barra flutuante em cima da seleção, como a do Canva: o mais usado à mão; o resto no ⋯ (o menu da peça).
        _preview.BotoesDaBarra = () =>
        {
            var sel = _preview.Selecionadas;
            var b = new List<PreviewPagina.BotaoBarra>
            {
                new("⧉", "duplicar", "Duplicar (Ctrl+D)"),
                new("🗑", "excluir", "Excluir (Delete)"),
            };
            if (TemTravada(sel)) return [new("🔓", "travar", "Destravar (Alt+Shift+L)"), new("…", "mais", "Mais opções")];
            if (TemGrupo(sel)) b.Add(new("◫", "desagrupar", "Desagrupar (Ctrl+Shift+G)"));
            else if (sel.Count >= 2 && PodeMexerEntreFolhas(avisar: false)) b.Add(new("▣", "agrupar", "Agrupar (Ctrl+G)"));
            if (PodeTravar) b.Add(new("🔒", "travar", "Travar: não sai do lugar (Alt+Shift+L)"));
            b.Add(new("📐", "posicao", "Organizar: alinhar, medidas e camadas"));
            b.Add(new("…", "mais", "Mais opções"));
            return b;
        };
        _preview.BarraClicada += (id, ponto) =>
        {
            var sel = _preview.Selecionadas;
            switch (id)
            {
                case "duplicar": DuplicarSelecao(sel); break;
                case "excluir": RemoverSelecao(sel); break;
                case "agrupar": AgruparSelecao(sel); break;
                case "desagrupar": DesagruparSelecao(sel); break;
                case "travar": AlternarTrava(sel); break;
                case "posicao": AbrirPainelPosicao(); break;
                case "mais": MostrarMenu(MontarMenuPeca(sel), _preview, ponto); break;
            }
        };
        _preview.TravasValem = () => ModoLivreElementos;
        _preview.EdicaoConcluida += AoConcluirEdicao;
        _preview.SelecaoMudou += () => { AtualizarBlocoRecorte(); AtualizarBarraSelecao(); MarcarLinhasSelecionadas(); MostrarLinhaSelecionada(); PedirAtualizarPosicao(); };
        _preview.RolarPagina += direcao => IrParaPagina(_paginaAtual + direcao);
        // Folhas uma embaixo da outra (como no Canva): clicar numa folha a torna a ativa; o rótulo segue a do meio da tela.
        _preview.DadosDaPagina = p => p >= 0 && p < _paginas.Count ? (_paginas[p], CelulasDaPagina(p), GiroDasPecas(p)) : ([], [], null);
        _preview.PaginaAtivada += p => IrParaPagina(p);
        _preview.PaginaVisivelMudou += _ => AtualizarRotuloPagina();
        _preview.MoverParaFolha += MoverEntreFolhas;
        _preview.SairamDaFolha += TirarDaFolha;
        _preview.MenuPeca += (indices, ponto) => MostrarMenuPeca(indices, ponto);
        _preview.MenuFolha += MostrarMenuFolha;
        _preview.GiroAlterado += (indice, giro, moldura) =>
        {
            DefinirGiro(_paginaAtual, indice, giro, moldura);
            AtualizarCelulasPreview();
            _preview.Invalidate();
            PedirAtualizarPosicao();
        };
        _preview.ZoomMudou += AtualizarZoom;
        _preview.RecorteAplicado += AplicarRecorte;
        _preview.ProporcaoRecortePedida += MostrarProporcoesRecorte;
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
        AtualizarTitulo();

        AtualizarTextoTema();
        Tema.Escalar(this);
        _escalada = true;
        AplicarLaterais();
        Tema.Aplicar(this);
        MontarAbas();
        _abas.Height = Tema.E(38);
        MontarInicio(); // depois da escala: a página inicial já nasce na escala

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
            else if (!_pularInicio && !_config.SemPaginaInicial && _itens.Count == 0 && _arquivoProjeto == null)
                MostrarInicio();
            _ = ProcurarAtualizacao();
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
}
