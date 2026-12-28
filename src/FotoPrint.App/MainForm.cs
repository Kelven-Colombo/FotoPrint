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
    private readonly Botao _btnAnterior, _btnProxima, _btnImprimir;
    private Botao _btnNovaFolha = null!, _btnMenuFolha = null!, _btnRepetir = null!;
    private Panel _painelRepetir = null!, _faixaVisao = null!;
    private FlowLayoutPanel _painelPresets = null!;
    private readonly ComboBox _cmbImpressora;
    private Interruptor _swCortar = null!, _swEspaco = null!, _swMargem = null!, _swContorno = null!;
    private NumericUpDown _numEspaco = null!, _numMargem = null!;
    private Label _dicaCortar = null!, _infoMargem = null!, _avisoMargem = null!;
    private readonly NumericUpDown _multiplicador;
    private readonly TableLayoutPanel _linhaMultiplicador;

    // Lateral da aba Fotos: opções (abre e fecha) e tamanho (Prontos | Medida | Quantidade)
    private FlowLayoutPanel _painelLivre = null!;
    private Interruptor _swJuntar = null!;
    private Control _linhaJuntar = null!;
    private Trilho _segModo = null!;
    private Segmentado _segPainel = null!, _segTamanho = null!, _segFormatoLivre = null!, _segPoster = null!, _segVisao = null!;
    private Control _grupoMedida = null!, _grupoQuantidade = null!;
    private NumericUpDown _numLivreLargura = null!, _numLivreAltura = null!, _numLivreQtd = null!;
    private Label _infoLivre = null!, _dicaQtd = null!;
    private Botao _btnSalvarLivre = null!, _btnAlturaFoto = null!;

    // Zoom, edição da página e linhas até a borda
    private readonly Interruptor _swMoverFoto, _swEditar;
    private Interruptor _swLinhasBorda = null!;
    private readonly Botao _btnAcaoEdicao, _btnDesfazer, _btnRefazer;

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

        // Layout (22/12/2026, docs/interface-nova/PLANO.md): barra de cima curta, trilho com o tipo de trabalho, lista de
        // fotos, a folha no meio e, à direita, o painel (Folha | Foto). O Imprimir fica na barra de cima.
        var raiz = _raiz = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Margin = Padding.Empty };
        raiz.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, LarguraLista));
        raiz.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        raiz.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, LarguraLateral));
        raiz.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var dicas = new ToolTip();

        // ---------- Barra de cima: Início, Arquivo, desfazer/refazer | ferramentas da foto | Exportar, ⋯ ----------
        var cabecalho = _cabecalho = new Panel { Dock = DockStyle.Top, Height = AlturaCabecalho, Margin = Padding.Empty, Padding = new Padding(0, 0, 0, 2), Tag = "barra" };
        cabecalho.Paint += (_, e) => Tema.PintarFio(e.Graphics, new Rectangle(0, cabecalho.Height - Tema.E(2), cabecalho.Width, Tema.E(2)));
        var marca = new FlowLayoutPanel { Dock = DockStyle.Left, AutoSize = true, WrapContents = false, Padding = new Padding(12, 11, 0, 0) };
        var btnArquivo = new Botao { Text = "📁  Arquivo  ▾", Width = 120, Height = 40, Estilo = EstiloBotao.Fantasma, Margin = new Padding(0, 0, 8, 0) };
        var menuArquivo = MontarMenuArquivo();
        btnArquivo.Click += (_, _) => menuArquivo.Show(btnArquivo, 0, btnArquivo.Height + 2);
        dicas.SetToolTip(btnArquivo, "Novo, abrir e salvar projeto");
        _btnDesfazer = new Botao { Text = "↶", Width = 42, Height = 40, Estilo = EstiloBotao.Fantasma, Margin = Padding.Empty, Font = Tema.Fonte(13) };
        _btnRefazer = new Botao { Text = "↷", Width = 42, Height = 40, Estilo = EstiloBotao.Fantasma, Margin = Padding.Empty, Font = Tema.Fonte(13) };
        dicas.SetToolTip(_btnDesfazer, "Desfazer (Ctrl+Z)");
        dicas.SetToolTip(_btnRefazer, "Refazer (Ctrl+Y)");
        _btnInicio = new Botao { Text = "🏠", Width = 42, Height = 40, Estilo = EstiloBotao.Fantasma, Margin = new Padding(0, 0, 4, 0), Font = Tema.Fonte(12) };
        dicas.SetToolTip(_btnInicio, "Página inicial: modelos, recentes e tamanhos");
        _btnInicio.Click += (_, _) => AlternarInicio();
        marca.Controls.AddRange([_btnInicio, btnArquivo, _btnDesfazer, _btnRefazer]);

        var acoes = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, WrapContents = false, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(0, 11, 14, 0) };
        // Função nova não ganha botão aqui: entra no Exportar ou no "⋯" pelo catálogo (MainForm.Acoes.cs).
        var btnMais = new Botao { Text = "…", Width = 42, Height = 40, Estilo = EstiloBotao.Fantasma, Font = Tema.Fonte(12), Margin = Padding.Empty, AccessibleName = "Mais opções do programa" };
        dicas.SetToolTip(btnMais, "Tamanhos, configurações, atalhos e tema");
        btnMais.Click += (_, _) => MostrarMenuPrograma(btnMais);
        var btnTelaCheia = new Botao { Text = "⛶", Width = 42, Height = 40, Estilo = EstiloBotao.Fantasma, Margin = Padding.Empty, AccessibleName = "Tela cheia" };
        dicas.SetToolTip(btnTelaCheia, "Tela cheia (F11)");
        btnTelaCheia.Click += (_, _) => AlternarTelaCheia();
        var btnExportar = new Botao { Text = "⭳  Exportar  ▾", Width = 128, Height = 40, Estilo = EstiloBotao.Fantasma, Margin = new Padding(0, 0, 4, 0) };
        dicas.SetToolTip(btnExportar, "Salvar em PDF ou imagem, ou mandar para a Silhouette");
        btnExportar.Click += (_, _) => MostrarMenuExportar(btnExportar);
        // Sempre aqui em cima, com ou sem os painéis (pedido do dono, 23/12/2026). A impressora se escolhe na confirmação.
        _btnImprimir = new Botao { Text = "🖨  Imprimir", Width = 130, Height = 40, Estilo = EstiloBotao.Primario, Margin = new Padding(8, 0, 0, 0) };
        // Versão nova no GitHub (Atualizacao.cs): aparece só quando existe.
        _btnAtualizar = new Botao { Text = "⭳  Atualizar", Width = 150, Height = 40, Estilo = EstiloBotao.Ligado, Margin = new Padding(0, 0, 8, 0), Visible = false };
        _btnAtualizar.Click += async (_, _) => { if (_novaVersao != null) await Atualizacao.Iniciar(this, _novaVersao); };
        _dicaAtualizar = dicas;
        acoes.Controls.AddRange([_btnImprimir, btnMais, btnTelaCheia, btnExportar, _btnAtualizar]);

        // Meio da faixa: as ferramentas da foto (MainForm.Ferramentas.cs). Procurar fica no "…" e no Ctrl+K.
        var barra = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 1, Padding = new Padding(0, 1, 0, 0) };
        // Quem centraliza é a tabela (a barra tem Anchor.None): assim fica sempre na mesma linha dos outros botões.
        barra.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        barra.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _barraCentro = barra;
        _menuAlinhar = MontarMenuAlinhar();
        _barraSelecao = MontarBarraSelecao(dicas);
        barra.Controls.Add(_barraSelecao);
        cabecalho.Controls.Add(barra);
        cabecalho.Controls.Add(acoes);
        cabecalho.Controls.Add(marca);
        barra.BringToFront(); // o meio ocupa o que sobra entre a marca e as ações
        bool ajustando = false;
        void ConferirCabecalho()
        {
            if (!_escalada || ajustando) return;
            ajustando = true;
            AtualizarBarraSelecao(); // falta espaço (janela pequena): saem as ferramentas menos usadas
            ajustando = false;
        }
        barra.Resize += (_, _) => ConferirCabecalho();
        _conferirCabecalho = ConferirCabecalho;

        // Sempre ligadas (12/12/2026) e fora da tela: a edição está sempre valendo e mexer na foto dentro do quadro é o
        // "Recortar a foto" (duplo clique).
        _swMoverFoto = new Interruptor();
        _swEditar = new Interruptor();
        _btnAcaoEdicao = new Botao { Text = "⌖  Centralizar as fotos nos quadros", Estilo = EstiloBotao.Fantasma, Width = 316, Height = 40, Visible = false, Margin = new Padding(0, 6, 0, 0) };

        // Tipo de trabalho.
        _segModo = new Trilho
        {
            Dock = DockStyle.Left, Width = LarguraTrilho,
            Opcoes =
            [
                ("📷", "Fotos", "Imprimir fotos em qualquer tamanho"),
                ("⇋", "Frente e verso", "Cartões e outros trabalhos com verso"),
                ("▦", "Pôster", "Uma foto grande em várias folhas"),
                ("✂", "Silhouette", "Adesivos e recortes para a máquina de corte"),
            ],
        };
        _segModo.Escolheu += (_, _) => AlternarModo(_segModo.Selecionado);

        // F9 esconde a lista e o painel; estes botões, na beirada da folha, trazem de volta.
        _listaAberta = !_config.ListaRecolhida;
        _lateralAberta = !_config.LateralRecolhida;
        _btnLista = new Botao { Text = "»", Width = 30, Height = 60, Estilo = EstiloBotao.Fantasma, Font = Tema.Fonte(14, FontStyle.Bold), Margin = Padding.Empty, AccessibleName = "Mostrar as camadas" };
        _btnLateral = new Botao { Text = "«", Width = 30, Height = 60, Estilo = EstiloBotao.Fantasma, Font = Tema.Fonte(14, FontStyle.Bold), Margin = Padding.Empty, AccessibleName = "Mostrar o painel" };
        dicas.SetToolTip(_btnLista, "Mostrar as camadas (F9)");
        dicas.SetToolTip(_btnLateral, "Mostrar o painel (F9)");
        _btnLista.Click += (_, _) => MostrarLaterais(true, _lateralAberta);
        _btnLateral.Click += (_, _) => MostrarLaterais(_listaAberta, true);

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
        // Aba Camadas (a lista) e aba Posição (MainForm.Posicao.cs) no mesmo lugar.
        var lista = _abaDaLista = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
        lista.Controls.Add(_rolagemLista);
        _dicaOrdem = new Label
        {
            Text = "A foto de baixo da lista fica por cima.", Dock = DockStyle.Bottom, Height = 22, Tag = "secundario", Font = Tema.Fonte(8.5f),
            TextAlign = ContentAlignment.MiddleLeft, Visible = false,
        };
        lista.Controls.Add(_dicaOrdem);
        lista.Controls.Add(_painelFora = MontarPainelFora());
        // Com aviso ("⚠ ...") o resumo ocupa mais linhas.
        _resumoLista.TextChanged += (_, _) => _resumoLista.Height = Med(_resumoLista.Text.Contains((char)10) ? 70 : 46);
        lista.Controls.Add(_resumoLista);
        // "Repetir fotos": as duas formas de fazer mais do mesmo, guardadas num botão só.
        _multiplicador = new NumericUpDown { Minimum = 1, Maximum = 99, Value = 1, Width = 60, Anchor = AnchorStyles.Right, Margin = Padding.Empty };
        dicas.SetToolTip(_multiplicador, "Multiplica a lista inteira (ex.: ×2 = tudo em dobro).");
        // Tabela (e não Panel): a moldura do campo é desenhada pelo pai, em volta dele, e precisa da margem.
        var linhaMult = _linhaMultiplicador = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = 50, ColumnCount = 2, RowCount = 1, Padding = new Padding(0, 0, 2, 4) };
        linhaMult.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        linhaMult.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        linhaMult.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var rotuloMult = new Label { Text = "Tudo da lista ×", AutoSize = true, Anchor = AnchorStyles.Left, Margin = Padding.Empty };
        dicas.SetToolTip(rotuloMult, "Multiplica a lista inteira (ex.: ×2 = tudo em dobro).");
        linhaMult.Controls.Add(rotuloMult, 0, 0);
        linhaMult.Controls.Add(_multiplicador, 1, 0);
        _painelRepetir = new Panel { Dock = DockStyle.Bottom, Height = 0 };
        _painelRepetir.Controls.Add(linhaMult);
        _painelRepetir.Controls.Add(_btnCompletar);
        lista.Controls.Add(_painelRepetir);
        _btnRepetir = new Botao { Text = "⧉  Repetir fotos  ▾", Dock = DockStyle.Bottom, Height = 42, Estilo = EstiloBotao.Fantasma };
        dicas.SetToolTip(_btnRepetir, "Completar a folha com cópias ou multiplicar a lista inteira");
        _btnRepetir.Click += (_, _) => { _config.RepetirAberto = !_config.RepetirAberto; SalvarConfig(); AtualizarRepetir(); };
        lista.Controls.Add(_btnRepetir);
        btnAdicionar.Dock = DockStyle.Top;
        lista.Controls.Add(btnAdicionar);
        _painelPosicao = MontarPainelPosicao(dicas);
        _painelPosicao.Visible = false;
        _segCamadas = new Segmentado { Opcoes = ["Camadas", "Posição"], Dock = DockStyle.Top, Height = 46 };
        dicas.SetToolTip(_segCamadas, "Camadas: as fotos do trabalho; no Livre, a de baixo da lista fica por cima.\nPosição: ordem, alinhar, medida, lugar na folha e girar.");
        _segCamadas.Escolheu += (_, _) => MostrarAbaCamadas(_segCamadas.Selecionado == 1);
        _tituloCamadas = Titulo("Camadas");
        _tituloCamadas.Height = 46;
        _tituloCamadas.Visible = false;
        esquerda.Controls.Add(lista);
        esquerda.Controls.Add(_painelPosicao);
        esquerda.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 12 });
        esquerda.Controls.Add(_segCamadas);
        esquerda.Controls.Add(_tituloCamadas);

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
        dicas.SetToolTip(_btnNovaFolha, "Nova folha em branco abaixo desta (Ctrl+Enter), no modo Livre");
        _btnNovaFolha.Click += (_, _) => NovaFolhaEmBranco();
        _btnMenuFolha = new Botao { Text = "…", Width = 36, Height = 36, Estilo = EstiloBotao.Fantasma, Margin = Padding.Empty, AccessibleName = "Opções desta folha" };
        dicas.SetToolTip(_btnMenuFolha, "Desta folha: duplicar, excluir, miniaturas, moldura vazia, arrumar");
        _btnMenuFolha.Click += (_, _) => MostrarMenuDaFolha(_btnMenuFolha, null);
        barraPaginas.Controls.AddRange([_btnAnterior, _rotuloPagina, _btnProxima, _btnNovaFolha, _btnMenuFolha]);
        _preview.Controls.Add(barraPaginas);

        // Zoom: barrinha flutuando no canto da prévia (não gasta altura da tela).
        var barraZoom = _barraZoom = new BarraFlutuante();
        var btnMenos = new Botao { Text = "−", Width = 36, Height = 36, Estilo = EstiloBotao.Fantasma, Margin = Padding.Empty };
        _rotuloZoom = new Label { Width = 56, Height = 36, TextAlign = ContentAlignment.MiddleCenter, Tag = "secundario", Margin = Padding.Empty };
        var btnZoomMais = new Botao { Text = "+", Width = 36, Height = 36, Estilo = EstiloBotao.Fantasma, Margin = Padding.Empty };
        var btnAjustar = new Botao { Text = "⤢", Width = 36, Height = 36, Estilo = EstiloBotao.Fantasma, Margin = new Padding(2, 0, 0, 0) };
        dicas.SetToolTip(btnMenos, "Afastar (Ctrl + rodinha para trás, ou Ctrl −)");
        dicas.SetToolTip(btnZoomMais, "Aproximar (Ctrl + rodinha para frente, ou Ctrl +)");
        dicas.SetToolTip(btnAjustar, "Ver a folha inteira (Ctrl 0)");
        btnMenos.Click += (_, _) => _preview.DefinirZoom(_preview.Zoom / 1.25f);
        btnZoomMais.Click += (_, _) => _preview.DefinirZoom(_preview.Zoom * 1.25f);
        btnAjustar.Click += (_, _) => _preview.DefinirZoom(1f);
        barraZoom.Controls.AddRange([btnMenos, _rotuloZoom, btnZoomMais, btnAjustar]);
        _preview.Controls.Add(barraZoom);
        _abaLista = new BarraFlutuante { Visible = false };
        _abaLista.Controls.Add(_btnLista);
        _abaLateral = new BarraFlutuante { Visible = false };
        _abaLateral.Controls.Add(_btnLateral);
        _preview.Controls.Add(_abaLista);
        _preview.Controls.Add(_abaLateral);
        // Em tela cheia a barra de cima some: o botão continua à vista, no canto da folha, para sair.
        var btnSairCheia = new Botao { Text = "⛶", Width = 40, Height = 40, Estilo = EstiloBotao.Fantasma, Margin = Padding.Empty, AccessibleName = "Sair da tela cheia" };
        dicas.SetToolTip(btnSairCheia, "Sair da tela cheia (F11 ou Esc)");
        btnSairCheia.Click += (_, _) => AlternarTelaCheia();
        _barraSairCheia = new BarraFlutuante { Visible = false };
        _barraSairCheia.Controls.Add(btnSairCheia);
        _preview.Controls.Add(_barraSairCheia);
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
            // Mais apertado ainda (tela pequena com as laterais abertas): a barra das folhas fica inteira; o zoom cede o lugar.
            btnMenos.Visible = btnZoomMais.Visible = !_escalada || _preview.Width >= Tema.E(420);
            barraZoom.Visible = !_escalada || _preview.Width >= Tema.E(350);
            // Janela no menor tamanho: o "1 / 3" encolhe e, por último, as setas saem (a rodinha do mouse troca de folha).
            if (_escalada)
            {
                _rotuloPagina.MinimumSize = new Size(Tema.E(_preview.Width < Tema.E(285) ? 52 : 96), _rotuloPagina.MinimumSize.Height);
                _btnAnterior.Visible = _btnProxima.Visible = _preview.Width >= Tema.E(230);
            }
            // No meio do redimensionar, o Windows só acertaria o tamanho das barrinhas depois: acerta já, para posicionar certo.
            barraPaginas.Size = barraPaginas.PreferredSize;
            barraZoom.Size = barraZoom.PreferredSize;
            barraZoom.Location = new Point(_preview.Width - barraZoom.Width - folga, _preview.Height - barraZoom.Height - folga);
            // Sozinha e apertada, fica no meio; com espaço, no canto.
            barraPaginas.Location = new Point(Math.Max(0, Math.Min(folga, (_preview.Width - barraPaginas.Width) / 2)), _preview.Height - barraPaginas.Height - folga);
            _abaLista.Location = new Point(folga / 2, (_preview.Height - _abaLista.Height) / 2);
            _barraSairCheia.Location = new Point(_preview.Width - _barraSairCheia.Width - folga, folga);
            _abaLateral.Location = new Point(_preview.Width - _abaLateral.Width - folga / 2, (_preview.Height - _abaLateral.Height) / 2);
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
        // Só no pôster: como ver (inteiro, folhas separadas, folha a folha).
        _segVisao = new Segmentado { Width = 372, Height = 36 };
        dicas.SetToolTip(_segVisao, "Como ver o pôster. Folhas separadas: cada A4 como sai da impressora, com a margem em branco em volta.");
        _segVisao.Escolheu += (_, _) => MostrarVisaoPoster(inteiro: _segVisao.Selecionado != 2, separadas: _segVisao.Selecionado == 1);
        _faixaVisao = new Panel { Dock = DockStyle.Top, Height = 46, Visible = false };
        _faixaVisao.Controls.Add(_segVisao);
        _faixaVisao.Resize += (_, _) =>
        {
            _segVisao.Width = Math.Min(Med(400), _faixaVisao.Width - Med(8));
            _segVisao.Location = new Point((_faixaVisao.Width - _segVisao.Width) / 2, 0);
        };
        centro.Controls.Add(_faixaVisao);

        // ---------- Direita: painel Folha | Foto ----------
        var direita = _painelDireito = new Panel { Dock = DockStyle.Fill, Margin = new Padding(6, 12, 10, 10) };
        _segPainel = new Segmentado { Opcoes = ["Folha", "Foto"], Dock = DockStyle.Top, Height = 46 };
        dicas.SetToolTip(_segPainel, "Folha: o que vale para todas as fotos.\nFoto: o que vale só para a foto clicada.");
        _segPainel.Escolheu += (_, _) => MostrarPainel(_segPainel.Selecionado);
        var espaco = new Panel { Dock = DockStyle.Top, Height = 12 };

        _conteudoFotos = MontarPainelFotos();
        _conteudoPoster = MontarPainelPoster();
        _conteudoPoster.Visible = false;
        _painelDaFoto = MontarPainelFoto(dicas);
        _painelDaFoto.Visible = false;

        // Guarda a impressora escolhida; não aparece na tela (troca-se na confirmação da impressão).
        _cmbImpressora = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };

        direita.Controls.Add(_conteudoFotos);
        direita.Controls.Add(_conteudoPoster);
        direita.Controls.Add(_painelDaFoto);
        direita.Controls.Add(espaco);
        direita.Controls.Add(_segPainel);

        raiz.Controls.Add(esquerda, 0, 0);
        raiz.Controls.Add(centro, 1, 0);
        raiz.Controls.Add(direita, 2, 0);
        Controls.Add(raiz);
        Controls.Add(_segModo);
        Controls.Add(cabecalho);
        if (_config.LarguraLista > 0) _larguraLista = Math.Clamp(_config.LarguraLista, ListaMin, ListaMax);
        if (_config.LarguraLateral > 0) _larguraLateral = Math.Clamp(_config.LarguraLateral, LateralMin, LateralMax);
        PrepararDivisorasLaterais();
        AplicarLaterais();

        // ---------- Estado inicial ----------
        MontarCardsPresets();
        CarregarImpressoras();

        btnAdicionar.Click += async (_, _) => await EscolherArquivos();
        _btnImprimir.Click += (_, _) => Imprimir();
        void DicaImprimir() => dicas.SetToolTip(_btnImprimir, "Imprimir (Ctrl+P): mostra um resumo antes"
            + (ImpressoraSelecionada is { } nome ? $"\nImpressora: {nome} (dá para trocar no resumo)" : ""));
        DicaImprimir();
        _cmbImpressora.SelectedIndexChanged += (_, _) =>
        {
            _config.UltimaImpressora = ImpressoraSelecionada;
            DicaImprimir();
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
                        linha.MostrarMedida(r.Largura, r.Altura); // (o painel acompanha pelo PedirAtualizarPosicao)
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
            var b = new List<PreviewPagina.BotaoBarra>();
            if (TemTravada(sel)) return [new("🔓", "travar", "Destravar (Alt+Shift+L)"), new("…", "mais", "Mais opções")];
            if (TemGrupo(sel)) b.Add(new("◫", "desagrupar", "Desagrupar (Ctrl+Shift+G)"));
            else if (sel.Count >= 2 && PodeMexerEntreFolhas(avisar: false)) b.Add(new("▣", "agrupar", "Agrupar (Ctrl+G)"));
            else if (sel.Count == 1) b.Add(new("⬚", "recortar", "Recortar / ajustar a foto (duplo clique)"));
            b.Add(new("↻", "girar", "Girar a peça 90° (Ctrl+R)"));
            b.Add(new("⧉", "duplicar", "Duplicar (Ctrl+D)"));
            b.Add(new("🗑", "excluir", "Excluir (Delete)"));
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
                case "recortar": _preview.IniciarAjusteNaMoldura(sel[0]); break;
                case "girar": GirarPecasNaFolha(sel); break;
                case "mais": MostrarMenu(MontarMenuPeca(sel), _preview, ponto); break;
            }
        };
        _preview.ClicouNaPeca += i =>
        {
            // Clique no vazio: solta também as escolhidas na lista e volta para Folha.
            if (i < 0) { _escolhidas.Clear(); if (_abaPainel == AbaDaFoto) MostrarPainel(AbaFolha); }
            else if (i < _preview.Pecas.Count) AbrirFotoNoPainel(_preview.Pecas[i]);
        };
        _preview.TravasValem = () => ModoLivreElementos;
        _preview.EdicaoConcluida += AoConcluirEdicao;
        _preview.SelecaoMudou += () => { AtualizarBlocoRecorte(); MarcarLinhasSelecionadas(); PainelSegueSelecao(); AtualizarBarraSelecao(); MostrarLinhaSelecionada(); PedirAtualizarPosicao(); };
        _preview.RolarPagina += direcao => IrParaPagina(_paginaAtual + direcao);
        // Folhas uma embaixo da outra (como no Canva): clicar numa folha a torna a ativa; o rótulo segue a do meio da tela.
        _preview.DadosDaPagina = p => p >= 0 && p < _paginas.Count ? (_paginas[p], CelulasDaPagina(p), GiroDasPecas(p)) : ([], [], null);
        _preview.PaginaAtivada += p => IrParaPagina(p);
        _preview.EscolhidaNaLista = item => _escolhidas.Contains(item);
        _preview.ControlesDeFolha = () => ModoLivreElementos && !_montandoPoster || ProntoSimples && !_montandoPoster;
        _preview.AcaoNaFolha += AcaoDaFolha;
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

        Tema.Escalar(this);
        _escalada = true;
        AtualizarRepetir();
        AplicarLaterais();
        Tema.Aplicar(this);
        ConferirCabecalho();
        MontarAbas();
        LigarArrasteEntreAbas();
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
                   "e escolher \"Imprimir com FotoPrint\" (ative em ⋯ → Configurações).",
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
                Caixa.Avisar(this, Tom.Aviso, "Uma parte das configurações foi recuperada", "O FotoPrint continua funcionando, mas confira os seus tamanhos e opções.",
                    string.Join("\n\n", _arm.Avisos));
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
        int mult = Multiplicador;
        int extra = Fila.CopiasParaCompletar(total, _layout.PorFolha, mult);
        if (extra == 0)
        {
            if (Fila.PecasFaltando(total, _layout.PorFolha) > 0)
                Caixa.Avisar(this, Tom.Info, "Não dá para completar esta folha",
                    $"Com o multiplicador ×{mult}, cada cópia a mais vira {mult} peças e passaria para outra folha.\nVolte o multiplicador para ×1 ou ajuste as cópias à mão.");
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
