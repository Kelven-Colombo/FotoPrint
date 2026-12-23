using System.Drawing.Drawing2D;
using FotoPrint.Core;

namespace FotoPrint.App;

/// <summary>O que mostrar no modo pôster: a folha atual ou o pôster inteiro com a grade.</summary>
sealed record VisaoPoster(PlanoPoster Plano, FolhaPoster Folha, ItemImagem Item, bool VisaoGeral, bool Emendas)
{
    /// <summary>"Folhas separadas": desenha cada folha (origem no canto do papel; o número é a escala em px/mm). Null = as outras visões.</summary>
    public Action<Graphics, FolhaPoster, float>? Separadas { get; init; }
}

enum ModoEdicao
{
    /// <summary>Só olhar.</summary>
    Nenhum,
    /// <summary>Arrastar uma foto muda o enquadramento dela dentro do quadro.</summary>
    MoverFoto,
    /// <summary>Selecionar peças (uma ou várias), mover e redimensionar na página.</summary>
    Layout,
}

/// <summary>
/// Mostra as folhas uma embaixo da outra (rolagem contínua, como no Canva), desenhadas pelo mesmo código da impressão.
/// Uma delas é a ATIVA (a que se edita); clicar noutra folha a torna ativa.
/// Mouse como nos editores (Canva): Ctrl + rodinha = zoom; rodinha = rolar as folhas;
/// Shift + rodinha = rolar para o lado; botão do meio = arrastar a visão.
/// No pôster mostra uma folha por vez (a rodinha troca de folha).
/// No modo Layout: clique seleciona, Ctrl + clique soma/tira da seleção, arrastar no fundo faz um laço,
/// alças nos cantos redimensionam, setas empurram. As peças nunca se sobrepõem nem saem da área útil.
/// </summary>
sealed partial class PreviewPagina : Control
{
    private const float ZoomMaximo = 8f;
    private const int TamanhoAlca = 9;
    /// <summary>Distância (na tela) em que a peça "gruda" numa guia.</summary>
    // Alcance dos imãs na tela (17/12/2026: eram 5 px e pareciam fracos). A margem de segurança puxa de mais longe.
    private const float LimiarGuiaPx = 10f;
    private const float LimiarMargemPx = 18f;
    private static readonly Color CorGuia = Color.FromArgb(236, 72, 153);
    private List<Guia> _guias = [];
    /// <summary>Espaços iguais enquanto move (setinhas rosa com a medida, como no Canva).</summary>
    private List<Espaco> _espacos = [];
    /// <summary>Onde está o mouse (na tela): a etiqueta de medida/ângulo/posição anda junto com ele.</summary>
    private Point _mouseAgora;

    public LayoutPagina? LayoutFolha { get; set; }
    /// <summary>Margem do Print &amp; Cut do Silhouette (aba Recorte): zonas das marcas, desenhadas hachuradas, com as marcas.</summary>
    public (IReadOnlyList<Retangulo> Zonas, double InsetMm, double ComprimentoMm)? MarcasSilhouette { get; set; }
    public Preset? Preset { get; set; }
    public IReadOnlyList<ItemImagem> Pecas { get; set; } = [];
    /// <summary>Posição das peças nesta folha (com ajustes à mão). Null = as do layout.</summary>
    public IReadOnlyList<Retangulo>? Celulas { get; set; }
    public bool LinhasAteBorda { get; set; }
    /// <summary>Giro de cada peça na folha, em graus (qualquer ângulo). Null = nenhuma girada.</summary>
    public IReadOnlyList<double>? GiroDasPecas { get; set; }
    /// <summary>Girou uma peça pela alça ↻: índice, novo ângulo e a moldura (pode ter diminuído para caber).</summary>
    public event Action<int, double, Retangulo>? GiroAlterado;
    /// <summary>Modo pôster (quando não é null, mostra isto em vez da folha de fotos).</summary>
    public VisaoPoster? Poster { get; set; }
    /// <summary>Montando um pôster: a folha da tela é o pôster inteiro, com as divisas das folhas A4 por cima. Null = folha comum.</summary>
    public PlanoPoster? GradeMontagem { get; set; }
    private string NomeDaFolha(int pagina) => $"{(GradeMontagem != null ? "Pôster" : "Folha")} {pagina + 1}";
    /// <summary>Texto no lugar da folha (ex.: pôster sem fotos).</summary>
    public string? MensagemVazia { get; set; }
    /// <summary>Texto no lugar de "não cabe" quando falta escolher a medida (null = o aviso normal, em vermelho).</summary>
    public string? TextoNaoCabe { get; set; }

    /// <summary>Largura × altura (mm) do que está na tela: folha de fotos, folha do pôster ou pôster inteiro.</summary>
    private (double L, double A)? TamanhoExibido => Poster switch
    {
        { Separadas: not null } vp => RenderizadorPoster.TamanhoSeparadas(vp.Plano),
        { VisaoGeral: true } vp => (vp.Plano.LarguraMm, vp.Plano.AlturaMm),
        { } vp => (vp.Plano.PapelFolha.LarguraMm, vp.Plano.PapelFolha.AlturaMm),
        _ => LayoutFolha is { } l ? (l.Papel.LarguraMm, l.Papel.AlturaMm) : null,
    };

    /// <summary>Peças movidas ou redimensionadas (índice da célula → novo retângulo em mm).</summary>
    public event Action<IReadOnlyDictionary<int, Retangulo>>? CelulasAlteradas;
    /// <summary>Antes de uma alteração (para o "desfazer" guardar como estava).</summary>
    public event Action? EdicaoIniciada;
    /// <summary>Depois de uma alteração (soltou o mouse / terminou a tecla).</summary>
    public event Action? EdicaoConcluida;
    /// <summary>Rodinha sem zoom: +1 = próxima folha, -1 = anterior.</summary>
    public event Action<int>? RolarPagina;
    /// <summary>Botão direito numa foto: índices das peças (nesta folha) e onde abrir o menu.</summary>
    public event Action<IReadOnlyList<int>, Point>? MenuPeca;
    /// <summary>Botão direito no papel, fora das peças (colar, nova folha, duplicar...).</summary>
    public event Action<Point>? MenuFolha;

    /// <summary>Quantas folhas há (todas na tira, uma embaixo da outra) e qual é a ativa (a que se edita).</summary>
    public int TotalPaginas
    {
        get => _totalPaginas;
        set { _totalPaginas = Math.Max(1, value); LimitarPan(); AtualizarPaginaVisivel(ativar: false); }
    }
    private int _totalPaginas = 1;
    public int PaginaAtiva { get; set; }
    /// <summary>Peças, molduras e giros das outras folhas (para desenhar a tira inteira).</summary>
    public Func<int, (IReadOnlyList<ItemImagem> Pecas, IReadOnlyList<Retangulo> Celulas, IReadOnlyList<double>? Giros)>? DadosDaPagina { get; set; }
    /// <summary>Clicou noutra folha (ou a ativa saiu da tela ao rolar): quem usa troca a folha ativa na hora.</summary>
    public event Action<int>? PaginaAtivada;
    /// <summary>A folha que está no meio da tela mudou (para o "Página X de Y").</summary>
    public event Action<int>? PaginaVisivelMudou;
    public int PaginaVisivel { get; private set; }
    /// <summary>
    /// Peças da folha ativa arrastadas e soltas noutra folha: índices, folha de destino e as molduras lá (mm, retas).
    /// </summary>
    public event Action<IReadOnlyList<int>, int, IReadOnlyList<Retangulo>>? MoverParaFolha;

    /// <summary>Espaço entre uma folha e outra na tira (mm, cresce com o zoom).</summary>
    private const double EspacoFolhasMm = 14;
    private int N => Poster == null && LayoutFolha != null ? _totalPaginas : 1;

    /// <summary>Peças selecionadas no modo "Editar a página" (índices nesta folha).</summary>
    public IReadOnlyList<int> Selecionadas => [.. _selecao];
    public event Action? ZoomMudou;

    private ModoEdicao _modo;
    private float _zoom = 1f;
    private PointF _pan;
    private readonly SortedSet<int> _selecao = [];

    // Arraste em andamento
    private enum Acao { Nenhuma, Pan, Foto, Mover, Redimensionar, Esticar, Laco, Girar, RecorteAlca, RecorteMover, RecorteGirar }
    // Esticar (deformar) pelas alças dos lados, ou Shift num canto
    private Bordas _bordas;
    /// <summary>Peças sendo esticadas → giro da foto ao começar (a foto aparece esticada enquanto arrasta).</summary>
    private readonly Dictionary<int, int> _esticando = [];

    /// <summary>Alças nos lados (e Shift nos cantos) esticam a peça e deformam a foto, como no Word.</summary>
    public bool PermitirEsticar { get; set; }
    /// <summary>Terminou de esticar: peça → giro da foto (a MainForm marca a foto como esticada).</summary>
    /// <summary>Terminou de puxar a alça do lado: peças (→ giro) e se CORTOU (sem Shift) ou deformou (com Shift).</summary>
    public event Action<IReadOnlyDictionary<int, int>, bool>? Esticou;
    /// <summary>Alça do lado sem Shift: corta a foto (como no Canva); com Shift, deforma.</summary>
    private bool _esticarCorta;

    /// <summary>Esticar vale para a seleção: todas as peças retas (0/90/180/270).</summary>
    private bool PodeEsticar => PermitirEsticar && _selecao.Count > 0 && Preset?.Formato != Formato.Circulo
        && _selecao.Where(i => i < CelulasAtuais.Count).All(i => EdicaoPagina.Reta(Giro(i)));
    private Acao _acao;
    private Point _ultimoPx;
    private PointF _inicioMm, _ultimoMm;
    private Canto _canto;
    private int _indiceFoto = -1;
    private List<int> _grupo = [];
    /// <summary>Mover/redimensionar trabalham sobre a CAIXA de cada peça (o espaço que ela ocupa girada).</summary>
    private List<Retangulo> _grupoInicial = [], _grupoUltimo = [], _fixos = [];
    /// <summary>Molduras (retas) das peças do grupo no começo do arraste.</summary>
    private List<Retangulo> _moldurasIniciais = [];
    private bool _lacoSoma;
    // Giro pela alça ↻
    private int _indiceGiro = -1;
    private Retangulo _molduraGiro;
    private double _giroInicial, _anguloInicial, _giroAtual;
    private const int DistanciaAlcaGiro = 26;
    // Arrastando peças para outra folha
    private int _destinoFolha = -1;
    private List<Retangulo> _fantasmas = [];

    public PreviewPagina()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
               | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        TabStop = true;
        _rolagemAuto.Tick += (_, _) => RolarNaBorda();
    }

    // Arrastando perto da borda de cima/baixo: a tira rola sozinha (para levar uma peça a uma folha fora da tela).
    private readonly System.Windows.Forms.Timer _rolagemAuto = new() { Interval = 30 };
    private Point _mouseArraste;

    private void RolarNaBorda()
    {
        if (_acao is not (Acao.Mover or Acao.Laco) || N <= 1) { _rolagemAuto.Stop(); return; }
        int borda = Tema.E(56);
        int y = _mouseArraste.Y;
        float v = y < borda ? borda - y : y > Height - borda ? Height - borda - y : 0;
        if (v == 0) return;
        float antes = _pan.Y;
        _pan = new PointF(_pan.X, _pan.Y + Math.Clamp(v, -borda, borda) * 0.4f);
        LimitarPan();
        if (_pan.Y == antes) return;
        AtualizarPaginaVisivel(ativar: false);
        OnMouseMove(new MouseEventArgs(MouseButtons.Left, 0, _mouseArraste.X, _mouseArraste.Y, 0));
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _rolagemAuto.Dispose();
        base.Dispose(disposing);
    }

    public ModoEdicao Modo
    {
        get => _modo;
        set
        {
            _modo = value;
            CancelarRecorte();
            _selecao.Clear();
            _acao = Acao.Nenhuma;
            Invalidate();
        }
    }

    /// <summary>Largura (px) das barrinhas que flutuam nos cantos de baixo (páginas e zoom): a folha desvia delas.</summary>
    public int LarguraFlutuantes { get; set; }

    /// <summary>1 = folha inteira na tela.</summary>
    public float Zoom => _zoom;

    public void SelecionarTudo()
    {
        if (_modo != ModoEdicao.Layout) return;
        _selecao.Clear();
        for (int i = 0; i < Ocupadas; i++) if (!Bloqueada(i)) _selecao.Add(i); // travadas ficam de fora, como no Canva
        Invalidate();
    }

    /// <summary>Seleciona estas peças (ex.: depois de mudar a ordem delas, que muda os índices).</summary>
    public void Selecionar(IEnumerable<int> indices)
    {
        _selecao.Clear();
        if (_modo == ModoEdicao.Layout)
            foreach (var i in indices) if (i >= 0 && i < Ocupadas) _selecao.UnionWith(ComGrupo(i));
        Invalidate();
    }

    /// <summary>Peça travada (🔒): seleciona, mas não mexe.</summary>
    public bool Bloqueada(int i) => (TravasValem?.Invoke() ?? true) && i >= 0 && i < Pecas.Count && Pecas[i].BloqueadaNaFolha;
    /// <summary>Travar só vale no modo livre (a janela diz quando).</summary>
    public Func<bool>? TravasValem { get; set; }

    /// <summary>
    /// Como o alinhar funciona, igual ao Canva: uma peça (ou um grupo inteiro) alinha em relação à folha;
    /// duas ou mais soltas alinham entre si.
    /// </summary>
    public bool AlinharEntreSi
    {
        get
        {
            var sel = _selecao.Where(i => i < Ocupadas).ToList();
            if (sel.Count < 2) return false;
            int grupo = Pecas[sel[0]].GrupoNaFolha;
            bool umGrupo = grupo != 0 && sel.All(i => Pecas[i].GrupoNaFolha == grupo);
            return !umGrupo;
        }
    }
    /// <summary>Alguma peça da seleção está travada: nada de mover, redimensionar, esticar ou girar.</summary>
    public bool SelecaoBloqueada => _selecao.Any(Bloqueada);

    /// <summary>A peça e as outras do mesmo grupo nesta folha (Ctrl+G): clicar numa pega o grupo todo, como no Canva.</summary>
    public IEnumerable<int> ComGrupo(int i)
    {
        int grupo = i >= 0 && i < Pecas.Count ? Pecas[i].GrupoNaFolha : 0;
        if (grupo == 0) return [i];
        return Enumerable.Range(0, Math.Min(Ocupadas, Pecas.Count)).Where(k => Pecas[k].GrupoNaFolha == grupo);
    }

    public void LimparSelecao()
    {
        _selecao.Clear();
        Invalidate();
    }

    public int QuantidadeSelecionada => _selecao.Count;

    /// <summary>Alinha/distribui as peças selecionadas. False se ficariam sobrepostas (nada muda).</summary>
    /// <summary>
    /// Peças podem ficar uma por cima da outra (padrão, como no Canva). Desligado, a peça encosta e para.
    /// Nos dois casos o "imã" das guias gruda a borda de uma na borda da outra.
    /// </summary>
    public bool PermitirSobrepor { get; set; } = true;

    /// <summary>Sem limite para mexer: as peças podem passar da margem e até sair do papel (como no Canva).</summary>
    private static Retangulo Livre => EdicaoPagina.SemLimite;

    /// <summary>
    /// Peças arrastadas INTEIRAS para fora do papel (índice, moldura e giro de antes do arraste): a janela tira da
    /// folha. As que ficaram só um pouco para fora continuam (o que passa do papel não sai na impressão).
    /// </summary>
    public event Action<IReadOnlyList<(int Indice, Retangulo Moldura, double Giro)>>? SairamDaFolha;

    /// <summary>Retângulo do papel (mm).</summary>
    private Retangulo PapelMm => new(0, 0, LayoutFolha!.Papel.LarguraMm, LayoutFolha.Papel.AlturaMm);

    /// <summary>Peças do grupo que está sendo levado e já estão inteiras fora do papel.</summary>
    private List<int> ForaDoPapel() =>
        LayoutFolha == null ? [] : _grupo.Where(i => i < Ocupadas && !EdicaoPagina.Sobrepoe(Caixa(i), PapelMm)).ToList();

    /// <param name="entreSi">Alinhar as peças umas com as outras (várias selecionadas) em vez de em relação à folha.</param>
    public bool AlinharSelecao(Alinhamento modo, bool entreSi = false)
    {
        if (_modo != ModoEdicao.Layout || LayoutFolha == null || _selecao.Count == 0) return true;
        if (SelecaoBloqueada) return false; // quem chama avisa
        IniciarGrupo(Acao.Nenhuma);
        var resultado = entreSi && _grupoInicial.Count > 1
            ? EdicaoPagina.AlinharEntreSi(_grupoInicial, modo, LayoutFolha.AreaUtil, _fixos, PermitirSobrepor)
            : EdicaoPagina.Alinhar(_grupoInicial, modo, LayoutFolha.AreaUtil, LayoutFolha.Papel, _fixos, PermitirSobrepor);
        if (resultado != null) AplicarGrupo(resultado);
        EdicaoConcluida?.Invoke();
        Focus();
        return resultado != null;
    }

    private IReadOnlyList<Retangulo> CelulasAtuais => Celulas ?? LayoutFolha?.Celulas ?? [];
    public IReadOnlyList<Retangulo> CelulasNaTela => CelulasAtuais;
}
