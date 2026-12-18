using System.Drawing.Drawing2D;
using FotoPrint.Core;

namespace FotoPrint.App;

/// <summary>O que mostrar no modo pôster: a folha atual ou o pôster inteiro com a grade.</summary>
sealed record VisaoPoster(PlanoPoster Plano, FolhaPoster Folha, ItemImagem Item, bool VisaoGeral, bool Emendas);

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
sealed class PreviewPagina : Control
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
    /// <summary>Texto no lugar da folha (ex.: pôster sem fotos).</summary>
    public string? MensagemVazia { get; set; }
    /// <summary>Texto no lugar de "não cabe" quando falta escolher a medida (null = o aviso normal, em vermelho).</summary>
    public string? TextoNaoCabe { get; set; }

    /// <summary>Largura × altura (mm) do que está na tela: folha de fotos, folha do pôster ou pôster inteiro.</summary>
    private (double L, double A)? TamanhoExibido => Poster switch
    {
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

    // ---------------- Painel "Posição" (medidas digitadas) ----------------

    private List<int> SelecaoValida => _selecao.Where(i => i < Ocupadas).Order().ToList();

    /// <summary>Espaço que a seleção ocupa na folha (as peças já giradas), em mm; null sem seleção.</summary>
    public Retangulo? CaixaDaSelecao => SelecaoValida is { Count: > 0 } s ? EdicaoPagina.Envolvente(s.Select(Caixa).ToList()) : null;

    /// <summary>A peça selecionada (moldura reta e giro), quando só uma está selecionada.</summary>
    public (int Indice, Retangulo Moldura, double Giro)? PecaSozinha =>
        SelecaoValida is [var i] ? (i, CelulasAtuais[i], Giro(i)) : null;

    /// <summary>Leva a seleção (como um bloco) até o canto x, y (mm), sem sair da área útil.</summary>
    public void PosicionarSelecao(double x, double y)
    {
        if (_modo != ModoEdicao.Layout || LayoutFolha == null || SelecaoBloqueada || CaixaDaSelecao is not { } caixa) return;
        IniciarGrupo(Acao.Nenhuma);
        double dx = x - caixa.X, dy = y - caixa.Y;
        AplicarGrupo(PermitirSobrepor ? EdicaoPagina.MoverGrupo(_grupoInicial, dx, dy, Livre)
            : EdicaoPagina.MoverGrupoSemSobrepor(_grupoInicial, _grupoInicial, dx, dy, Livre, _fixos));
        _acao = Acao.Nenhuma;
        Invalidate();
    }

    /// <summary>Nova largura × altura (mm) da peça selecionada, no mesmo centro; nunca sai da área útil.</summary>
    public void MedirSelecao(double largura, double altura)
    {
        if (_modo != ModoEdicao.Layout || LayoutFolha == null || SelecaoBloqueada || PecaSozinha is not { } p) return;
        largura = Math.Max(5, largura);
        altura = Math.Max(5, altura);
        double cx = p.Moldura.X + p.Moldura.Largura / 2, cy = p.Moldura.Y + p.Moldura.Altura / 2;
        var nova = EdicaoPagina.CaberGirado(new Retangulo(cx - largura / 2, cy - altura / 2, largura, altura), p.Giro, Livre);
        EdicaoIniciada?.Invoke();
        CelulasAlteradas?.Invoke(new Dictionary<int, Retangulo> { [p.Indice] = nova });
        Invalidate();
    }

    /// <summary>Giro (graus) da peça selecionada; se girada não couber, diminui só o necessário.</summary>
    public void GirarSelecao(double giro)
    {
        if (_modo != ModoEdicao.Layout || LayoutFolha == null || SelecaoBloqueada || PecaSozinha is not { } p) return;
        giro = ((giro % 360) + 360) % 360;
        EdicaoIniciada?.Invoke();
        GiroAlterado?.Invoke(p.Indice, giro, EdicaoPagina.CaberGirado(p.Moldura, giro, Livre));
        Invalidate();
    }

    /// <summary>Fecha uma edição feita por fora (painel Posição): entra no Ctrl+Z.</summary>
    public void ConcluirEdicao() => EdicaoConcluida?.Invoke();

    /// <summary>
    /// Só as casas com foto são peças de verdade: as vazias (tracejadas) não se selecionam,
    /// não bloqueiam o caminho e não servem de guia.
    /// </summary>
    private int Ocupadas => Math.Min(Pecas.Count, CelulasAtuais.Count);

    private double Giro(int i) => Renderizador.GiroDaPeca(GiroDasPecas, i);

    /// <summary>Espaço (reto) que a peça ocupa na folha, já girada.</summary>
    private Retangulo Caixa(int i) => EdicaoPagina.EnvolventeGirado(CelulasAtuais[i], Giro(i));

    private PointF PontoTela(double xMm, double yMm)
    {
        var (e, ox, oy) = Transformacao();
        return new PointF(ox + (float)xMm * e, oy + (float)yMm * e);
    }

    /// <summary>Os 4 cantos da peça girada, na tela (para desenhar o contorno de seleção).</summary>
    private PointF[] CantosNaTela(int i)
    {
        var m = CelulasAtuais[i];
        double cx = m.X + m.Largura / 2, cy = m.Y + m.Altura / 2, rad = Giro(i) * Math.PI / 180;
        double cos = Math.Cos(rad), sin = Math.Sin(rad);
        PointF P(double x, double y)
        {
            double dx = x - cx, dy = y - cy;
            return PontoTela(cx + dx * cos - dy * sin, cy + dx * sin + dy * cos);
        }
        return [P(m.X, m.Y), P(m.Direita, m.Y), P(m.Direita, m.Inferior), P(m.X, m.Inferior)];
    }

    /// <summary>
    /// Contorno da peça na tela seguindo a FORMA dela (cantos arredondados, oval, coração...), girado junto. É o
    /// contorno fino de referência, o de "sob o mouse" e o de selecionada.
    /// </summary>
    private GraphicsPath ContornoNaTela(int i)
    {
        var m = CelulasAtuais[i];
        var item = i < Pecas.Count ? Pecas[i] : null;
        var forma = Molduras.FormaDaPeca(item != null ? Renderizador.MolduraDe(item) : null, Preset?.Formato ?? Formato.Retangulo);
        double raio = forma == FormaMoldura.Retangulo && item != null ? Renderizador.RaioDosCantos(item, m, Formato.Retangulo) : 0;
        var path = Renderizador.CaminhoForma(forma, m, raio);
        var (e, ox, oy) = Transformacao();
        using var matriz = new Matrix();
        matriz.Translate(ox, oy);
        matriz.Scale(e, e);
        double giro = Giro(i);
        if (giro != 0) matriz.RotateAt((float)giro, new PointF((float)(m.X + m.Largura / 2), (float)(m.Y + m.Altura / 2)));
        path.Transform(matriz);
        return path;
    }

    // ---------------- Zoom e conversão tela ↔ mm ----------------

    /// <summary>Altura de uma folha + o espaço até a próxima (mm).</summary>
    private double PassoFolhaMm => (TamanhoExibido?.A ?? 297) + EspacoFolhasMm;

    /// <summary>Transformação da folha ATIVA (é nela que se edita).</summary>
    private (float Escala, float Ox, float Oy) Transformacao() => TransformacaoDaFolha(N > 1 ? PaginaAtiva : 0);

    private (float Escala, float Ox, float Oy) TransformacaoDaFolha(int pagina)
    {
        var (e, ox, oy) = TransformacaoDoc();
        return (e, ox, oy + (float)(pagina * PassoFolhaMm) * e);
    }

    /// <summary>Transformação da tira inteira: (0, 0) é o canto da 1ª folha.</summary>
    private (float Escala, float Ox, float Oy) TransformacaoDoc()
    {
        var (l, a) = TamanhoExibido ?? (210, 297);
        int folga = Tema.E(24);
        // Espaço embaixo para a barrinha de zoom (fica no canto inferior direito).
        int reservaZoom = Tema.E(72);
        int larguraZoom = LarguraFlutuantes > 0 ? LarguraFlutuantes : Tema.E(206);
        float baseEsc = (float)Math.Min((Width - 2 * folga) / l, (Height - 2 * folga) / a);
        // A folha chegaria no canto da barrinha de zoom (folha deitada, pôster)? Então deixa a faixa de baixo livre.
        bool cobreZoom = (Width - l * baseEsc) / 2 < larguraZoom;
        if (cobreZoom) baseEsc = Math.Min(baseEsc, (float)((Height - folga - reservaZoom) / a));
        float esc = Math.Max(0.01f, baseEsc * _zoom);
        float lp = (float)(l * esc), ap = (float)(a * esc);
        float oy = (Height - ap) / 2;
        if (cobreZoom && _zoom <= 1.001f) oy = Math.Max(folga / 2f, Math.Min(oy, Height - reservaZoom - ap));
        return (esc, (Width - lp) / 2 + _pan.X, oy + _pan.Y);
    }

    private PointF ParaMm(Point p)
    {
        var (e, ox, oy) = Transformacao();
        return new PointF((p.X - ox) / e, (p.Y - oy) / e);
    }

    private PointF ParaDoc(Point p)
    {
        var (e, ox, oy) = TransformacaoDoc();
        return new PointF((p.X - ox) / e, (p.Y - oy) / e);
    }

    /// <summary>Folha sob o ponto da tela (na altura dela; fora da largura também conta), ou -1 no espaço entre folhas.</summary>
    private int FolhaEm(Point p)
    {
        if (N <= 1) return 0;
        double y = ParaDoc(p).Y, passo = PassoFolhaMm;
        int k = (int)Math.Floor(y / passo);
        if (k < 0 || k >= N || y - k * passo > (TamanhoExibido?.A ?? 297)) return -1;
        return k;
    }

    /// <summary>Folha e ponto (mm, no papel dela) sob um ponto da tela; null fora das folhas (soltar fotos lá).</summary>
    /// <summary>
    /// Foto da lista sendo arrastada para cima de uma folha: mostra onde ela vai cair ("Soltar na folha N").
    /// <paramref name="moldura"/> null apaga.
    /// </summary>
    /// <summary>Moldura vazia sob o que está sendo arrastado (destaque "Soltar na moldura"); null = nenhuma.</summary>
    private (int Folha, Retangulo Moldura, double Giro, FormaMoldura Forma)? _alvoMoldura;
    /// <summary>Peça da folha ativa levada para cima de uma moldura vazia (índice da vazia); -1 = nenhuma.</summary>
    private int _vaziaSobMouse = -1;
    /// <summary>Soltou uma peça (origem) em cima de uma moldura vazia (vazia), na folha ativa: a foto entra nela.</summary>
    public event Action<int, int>? SoltouNaMoldura;

    /// <summary>Destaca a moldura vazia onde a foto vai entrar se for solta agora (null apaga).</summary>
    public void MostrarMolduraAlvo(int folha, Retangulo? moldura, double giro = 0, FormaMoldura forma = FormaMoldura.Retangulo)
    {
        var novo = moldura is Retangulo r ? (folha, r, giro, forma) : ((int, Retangulo, double, FormaMoldura)?)null;
        if (Nullable.Equals(novo, _alvoMoldura)) return;
        _alvoMoldura = novo;
        Invalidate();
    }

    private FormaMoldura FormaDaPeca(int i) =>
        Molduras.FormaDaPeca(i < Pecas.Count ? Renderizador.MolduraDe(Pecas[i]) : null, Preset?.Formato ?? Formato.Retangulo);

    private void DesenharMolduraAlvo(Graphics g, Paleta tema)
    {
        if (_alvoMoldura is not var (folha, r, giro, forma)) return;
        var (e, ox, oy) = TransformacaoDaFolha(N > 1 ? folha : 0);
        using var path = Renderizador.CaminhoForma(forma, r);
        using (var m = new Matrix())
        {
            m.Translate(ox, oy);
            m.Scale(e, e);
            if (giro != 0) m.RotateAt((float)giro, new PointF((float)(r.X + r.Largura / 2), (float)(r.Y + r.Altura / 2)));
            path.Transform(m);
        }
        using (var fundo = new SolidBrush(Color.FromArgb(70, tema.Destaque))) g.FillPath(fundo, path);
        using (var borda = new Pen(tema.Destaque, 3) { LineJoin = LineJoin.Round }) g.DrawPath(borda, path);
        var caixa = path.GetBounds();
        const string texto = "Soltar na moldura";
        var tam = TextRenderer.MeasureText(texto, Font);
        var etiqueta = new Rectangle((int)(caixa.X + caixa.Width / 2 - tam.Width / 2f - 6), (int)caixa.Y - tam.Height - 12, tam.Width + 12, tam.Height + 6);
        using (var f = new SolidBrush(tema.Destaque))
        using (var p = Tema.Arredondado(etiqueta, 6)) g.FillPath(f, p);
        TextRenderer.DrawText(g, texto, Font, etiqueta, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }

    public void MostrarFotoChegando(int folha, Retangulo? moldura)
    {
        if (_acao != Acao.Nenhuma) return;
        bool tinha = _destinoFolha >= 0;
        if (moldura is Retangulo r) { _destinoFolha = folha; _fantasmas = [r]; }
        else { _destinoFolha = -1; _fantasmas = []; if (!tinha) return; }
        Invalidate();
    }

    public (int Folha, PointF Mm)? PontoNaFolha(Point cliente)
    {
        if (LayoutFolha == null || Poster != null) return null;
        int folha = FolhaEm(cliente);
        if (folha < 0) return null;
        var (e, ox, oy) = TransformacaoDaFolha(N > 1 ? folha : 0);
        return (folha, new PointF((cliente.X - ox) / e, (cliente.Y - oy) / e));
    }

    /// <summary>Rola até a folha ficar no meio da tela.</summary>
    public void RolarAte(int pagina)
    {
        if (N <= 1) return;
        var (e, _, _) = TransformacaoDoc();
        _pan = new PointF(_pan.X, -(float)(Math.Clamp(pagina, 0, N - 1) * PassoFolhaMm) * e);
        LimitarPan();
        Invalidate();
        AtualizarPaginaVisivel(ativar: false);
    }

    private void AtualizarPaginaVisivel(bool ativar)
    {
        if (N <= 1) { PaginaVisivel = 0; return; }
        var (e, _, oy) = TransformacaoDoc();
        double meio = (Height / 2f - oy) / e, a = TamanhoExibido?.A ?? 297;
        int k = Math.Clamp((int)Math.Round((meio - a / 2) / PassoFolhaMm), 0, N - 1);
        if (k != PaginaVisivel)
        {
            PaginaVisivel = k;
            PaginaVisivelMudou?.Invoke(k);
        }
        // A folha ativa saiu da tela: a do meio passa a ser a ativa (colar, teclas e menus valem para o que se vê).
        if (ativar && k != PaginaAtiva && _acao == Acao.Nenhuma && !Recortando)
        {
            var (_, _, oyA) = Transformacao();
            float alturaA = (float)(a * e);
            if (oyA + alturaA < 0 || oyA > Height) PaginaAtivada?.Invoke(k);
        }
    }

    private RectangleF ParaTela(Retangulo r)
    {
        var (e, ox, oy) = Transformacao();
        return new RectangleF(ox + (float)r.X * e, oy + (float)r.Y * e, (float)r.Largura * e, (float)r.Altura * e);
    }

    /// <summary>Muda o zoom mantendo parado o ponto sob <paramref name="ancora"/> (padrão: centro).</summary>
    public void DefinirZoom(float zoom, Point? ancora = null)
    {
        zoom = Math.Clamp(zoom, 1f, ZoomMaximo);
        if (TamanhoExibido == null || Width <= 0) { _zoom = zoom; return; }
        var pt = ancora ?? new Point(Width / 2, Height / 2);
        var doc = ParaDoc(pt);
        _zoom = zoom <= 1.001f ? 1f : zoom;
        // O ponto da tira sob o mouse continua sob o mouse.
        var (e, ox, oy) = TransformacaoDoc();
        _pan = new PointF(_pan.X + pt.X - (ox + doc.X * e), _pan.Y + pt.Y - (oy + doc.Y * e));
        if (_zoom <= 1f && N <= 1) _pan = PointF.Empty;
        LimitarPan();
        Invalidate();
        AtualizarPaginaVisivel(ativar: true);
        ZoomMudou?.Invoke();
    }

    private void LimitarPan()
    {
        if (TamanhoExibido is not var (l, a)) return;
        var (e, _, _) = TransformacaoDoc();
        float lp = (float)(l * e), ap = (float)(a * e);
        float maxX = _zoom <= 1f ? 0 : Math.Max(0, (lp - Width) / 2 + 60), folgaY = _zoom <= 1f ? 0 : Math.Max(0, (ap - Height) / 2 + 60);
        // Na tira, dá para rolar da 1ª até a última folha.
        float minY = -(float)((N - 1) * PassoFolhaMm) * e - folgaY;
        _pan = new PointF(Math.Clamp(_pan.X, -maxX, maxX), Math.Clamp(_pan.Y, minY, folgaY));
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        LimitarPan();
    }

    // ---------------- Mouse ----------------

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (ModifierKeys.HasFlag(Keys.Control))
        {
            DefinirZoom(e.Delta > 0 ? _zoom * 1.2f : _zoom / 1.2f, e.Location);
            return;
        }
        // Pôster sem zoom: a rodinha troca de folha. Fotos: a tira de folhas rola (como no Canva).
        if (_zoom > 1f || N > 1 || Poster == null)
        {
            if (_zoom <= 1f && N <= 1) { RolarPagina?.Invoke(e.Delta < 0 ? 1 : -1); return; }
            float passo = e.Delta * 0.6f;
            _pan = ModifierKeys.HasFlag(Keys.Shift) ? new PointF(_pan.X + passo, _pan.Y) : new PointF(_pan.X, _pan.Y + passo);
            LimitarPan();
            Invalidate();
            AtualizarPaginaVisivel(ativar: true);
            return;
        }
        RolarPagina?.Invoke(e.Delta < 0 ? 1 : -1);
    }

    /// <summary>Peça sob o mouse (contorno de "passar o mouse", como no Canva); -1 = nenhuma.</summary>
    private int _sobMouse = -1;

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_sobMouse >= 0) { _sobMouse = -1; Invalidate(); }
        if (_botaoSob >= 0) { _botaoSob = -1; _dicaBarra.Hide(this); Invalidate(); }
    }

    /// <summary>A seleção mudou (clique, laço, Ctrl+A, Esc...). Avisado depois de pintar.</summary>
    public event Action? SelecaoMudou;
    private string _ultimaSelecao = "";

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        if (LayoutFolha == null || Preset == null) return;
        if (N > 1 && !Recortando && e.Button != MouseButtons.Middle && FolhaEm(e.Location) is int folha && folha >= 0 && folha != PaginaAtiva)
            PaginaAtivada?.Invoke(folha); // troca as peças/molduras para as desta folha antes de tratar o clique
        _ultimoPx = e.Location;
        var mm = ParaMm(e.Location);
        _inicioMm = _ultimoMm = mm;

        if (e.Button == MouseButtons.Middle) { _acao = Acao.Pan; return; }
        if (Recortando)
        {
            if (e.Button != MouseButtons.Left) return;
            // O recorte trabalha "dentro" da peça: com a peça girada na folha, o mouse é girado ao contrário.
            if (BotaoRecorteEm(e.Location) is { } br)
            {
                ClicouBarraRecorte(br.Id, new Point((int)br.R.Left, (int)br.R.Bottom + 6));
                return;
            }
            var local = Local(mm);
            _recInicioLocal = local;
            _recSelInicial = _recSel;
            _recFotoInicial = _recFoto;
            if (NaAlcaGiroRecorte(e.Location))
            {
                _recAnguloInicio = _recAngulo;
                _recAnguloMouse = AnguloAte(_recCentro, mm);
                _acao = Acao.RecorteGirar;
                return;
            }
            _recLados = AlcaRecorteEm(e.Location);
            if (_recLados != LadosRecorte.Nenhum) _acao = Acao.RecorteAlca;
            else if (Dentro(_recNaMoldura ? _recFoto : _recSel, local)) _acao = Acao.RecorteMover;
            else if (!Dentro(_recFoto, local)) AplicarRecorte(); // clicou fora da foto: termina, como no Word
            return;
        }
        if (e.Button == MouseButtons.Right)
        {
            // Botão direito numa foto: menu Girar / Duplicar / Remover (em qualquer modo, menos no pôster).
            int i = Poster == null ? CelulaEm(mm, soComFoto: true) : -1;
            if (i < 0)
            {
                // Papel (fora das peças): colar e mexer na folha.
                if (Poster == null && FolhaEm(e.Location) >= 0) MenuFolha?.Invoke(e.Location);
                return;
            }
            List<int> alvo;
            if (_modo == ModoEdicao.Layout && _selecao.Contains(i)) alvo = [.. _selecao];
            else
            {
                alvo = [i];
                if (_modo == ModoEdicao.Layout) { _selecao.Clear(); _selecao.Add(i); Invalidate(); }
            }
            MenuPeca?.Invoke(alvo, e.Location);
            return;
        }
        if (e.Button != MouseButtons.Left) return;
        bool ctrl = ModifierKeys.HasFlag(Keys.Control);
        // Como no Canva: Shift + clique também soma/tira da seleção (só ao clicar numa peça; nas alças o Shift é outra coisa).
        bool somar = ctrl || ModifierKeys.HasFlag(Keys.Shift);

        if (_modo == ModoEdicao.MoverFoto)
        {
            int i = CelulaEm(mm, soComFoto: true);
            if (i >= 0)
            {
                _acao = Acao.Foto;
                _indiceFoto = i;
                EdicaoIniciada?.Invoke();
                return;
            }
        }
        else if (_modo == ModoEdicao.Layout)
        {
            // Barra flutuante em cima da seleção (Duplicar, Excluir, Posição, ⋯).
            if (e.Button == MouseButtons.Left && BotaoBarraEm(e.Location) is { } achado)
            {
                BarraClicada?.Invoke(achado.B.Id, new Point((int)achado.R.Left, (int)achado.R.Bottom + 6));
                return;
            }
            // Alça ↻ (uma peça selecionada): girar livremente, como no Word/Canva.
            if (_selecao.Count == 1 && !ctrl && !SelecaoBloqueada && NaAlcaGiro(e.Location))
            {
                _indiceGiro = _selecao.Min;
                _molduraGiro = CelulasAtuais[_indiceGiro];
                _giroInicial = _giroAtual = Giro(_indiceGiro);
                _anguloInicial = AnguloAte(_molduraGiro, mm);
                _acao = Acao.Girar;
                EdicaoIniciada?.Invoke();
                return;
            }
            if (PodeEsticar && !SelecaoBloqueada && AlcaLadoEm(e.Location) is var lado && lado != Bordas.Nenhuma)
            {
                // Como no Canva: a alça do lado corta a foto; com Shift, deforma (estica). Ctrl (pode já vir apertado):
                // o lado oposto anda junto.
                IniciarEsticar(lado, cortar: !ModifierKeys.HasFlag(Keys.Shift));
                return;
            }
            if (_selecao.Count > 0 && !ctrl && !SelecaoBloqueada && AlcaEm(e.Location) is Canto canto)
            {
                // Shift num canto: estica sem manter a proporção (deforma), como no Word.
                if (ModifierKeys.HasFlag(Keys.Shift) && PodeEsticar) { IniciarEsticar(BordasDoCanto(canto), cortar: false); return; }
                _canto = canto;
                IniciarGrupo(Acao.Redimensionar);
                return;
            }
            int i = CelulaEm(mm, soComFoto: false);
            if (i >= 0)
            {
                var membros = ComGrupo(i).ToList();
                if (somar)
                {
                    if (_selecao.Contains(i)) _selecao.ExceptWith(membros); else _selecao.UnionWith(membros);
                    Invalidate();
                    if (!_selecao.Contains(i)) return; // tirou da seleção: não arrasta
                }
                else if (!_selecao.Contains(i))
                {
                    _selecao.Clear();
                    _selecao.UnionWith(membros);
                }
                if (SelecaoBloqueada) { Invalidate(); return; } // travada: só seleciona
                IniciarGrupo(Acao.Mover);
                return;
            }
            // Fundo: laço de seleção (com Ctrl, soma à seleção atual).
            if (!ctrl) _selecao.Clear();
            _lacoSoma = ctrl;
            _acao = Acao.Laco;
            Invalidate();
            return;
        }
        if (_zoom > 1f || N > 1) _acao = Acao.Pan;
    }

    private void IniciarGrupo(Acao acao)
    {
        var celulas = CelulasAtuais;
        _grupo = _selecao.Where(i => i < celulas.Count).ToList();
        if (_grupo.Count == 0) return;
        _moldurasIniciais = _grupo.Select(i => celulas[i]).ToList();
        _grupoInicial = _grupo.Select(Caixa).ToList();
        _grupoUltimo = [.. _grupoInicial];
        _fixos = Enumerable.Range(0, Ocupadas).Where(i => !_selecao.Contains(i)).Select(Caixa).ToList();
        _acao = acao;
        Invalidate();
        EdicaoIniciada?.Invoke();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        _mouseAgora = e.Location;
        if (LayoutFolha == null || Preset == null) return;
        var mm = ParaMm(e.Location);
        if (_acao is Acao.Mover or Acao.Laco && N > 1)
        {
            _mouseArraste = e.Location;
            if (!_rolagemAuto.Enabled) _rolagemAuto.Start();
        }

        switch (_acao)
        {
            case Acao.Pan:
                _pan = new PointF(_pan.X + e.X - _ultimoPx.X, _pan.Y + e.Y - _ultimoPx.Y);
                LimitarPan();
                Invalidate();
                AtualizarPaginaVisivel(ativar: true);
                break;

            case Acao.Foto when _indiceFoto < Pecas.Count:
                var item = Pecas[_indiceFoto];
                // Peça girada na folha: o arraste vira o movimento "dentro" da peça (gira o arraste ao contrário).
                double rad = Giro(_indiceFoto) * Math.PI / 180;
                double mx = mm.X - _ultimoMm.X, my = mm.Y - _ultimoMm.Y;
                double ax = mx * Math.Cos(rad) + my * Math.Sin(rad);
                double ay = -mx * Math.Sin(rad) + my * Math.Cos(rad);
                (item.DeslocX, item.DeslocY) = EncaixeImagem.DeslocarComRotacao(item.LarguraPx, item.AlturaPx,
                    CelulasAtuais[_indiceFoto], item.EncaixeCom(Preset.Encaixe), Preset.GirarImagemAuto, item.Rotacao,
                    item.DeslocX, item.DeslocY, ax, ay);
                Invalidate();
                break;

            case Acao.Mover when N > 1 && FolhaEm(e.Location) is int outra && outra >= 0 && outra != PaginaAtiva:
            {
                // Arrastando para outra folha: as peças voltam ao lugar e um "fantasma" mostra onde vão cair.
                if (_destinoFolha < 0) AplicarGrupo(_grupoInicial);
                _destinoFolha = outra;
                _guias = [];
                _espacos = [];
                double dx = mm.X - _inicioMm.X, dy = mm.Y - _inicioMm.Y - (outra - PaginaAtiva) * PassoFolhaMm;
                var caixas = EdicaoPagina.MoverGrupo(_grupoInicial, dx, dy, Livre);
                _fantasmas = caixas;
                Invalidate();
                break;
            }

            case Acao.Mover:
            {
                if (_destinoFolha >= 0) { _destinoFolha = -1; _fantasmas = []; Invalidate(); }
                // Uma foto levada para cima de uma moldura vazia: destaca a moldura (soltando, a foto entra nela).
                _vaziaSobMouse = -1;
                if (_grupo.Count == 1 && _grupo[0] < Pecas.Count && !Pecas[_grupo[0]].Vazia)
                    for (int j = Ocupadas - 1; j >= 0; j--)
                    {
                        if (j == _grupo[0] || !EdicaoPagina.PontoDentroGirado(CelulasAtuais[j], Giro(j), mm.X, mm.Y)) continue;
                        if (Pecas[j].Vazia) _vaziaSobMouse = j;
                        break;
                    }
                MostrarMolduraAlvo(PaginaAtiva, _vaziaSobMouse >= 0 ? CelulasAtuais[_vaziaSobMouse] : null,
                    _vaziaSobMouse >= 0 ? Giro(_vaziaSobMouse) : 0, _vaziaSobMouse >= 0 ? FormaDaPeca(_vaziaSobMouse) : FormaMoldura.Retangulo);
                double dx = mm.X - _inicioMm.X, dy = mm.Y - _inicioMm.Y;
                var area = LayoutFolha.AreaUtil;
                // Guias "imã" (como no Canva). Segurando Alt, move livre.
                if (!ModifierKeys.HasFlag(Keys.Alt))
                {
                    var (escala, _, _) = Transformacao();
                    var envolvente = EdicaoPagina.Mover(EdicaoPagina.Envolvente(_grupoInicial), dx, dy, Livre);
                    var (gx, gy, _) = Guias.Alinhar(envolvente, _fixos, area, LayoutFolha.Papel, LimiarGuiaPx / escala, LimiarMargemPx / escala);
                    // Onde a guia de borda/centro não pegou, gruda no espaço igual (fileiras com o mesmo espaço).
                    var guiado = envolvente with { X = envolvente.X + gx, Y = envolvente.Y + gy };
                    var (ex, ey, _) = Espacos.Igualar(guiado, _fixos, LimiarGuiaPx / escala, Math.Abs(gx) < 1e-9, Math.Abs(gy) < 1e-9);
                    dx = guiado.X + ex - EdicaoPagina.Envolvente(_grupoInicial).X;
                    dy = guiado.Y + ey - EdicaoPagina.Envolvente(_grupoInicial).Y;
                }
                // Como no Canva, a peça vai para onde o mouse levar, até para fora do papel (a margem só "puxa" pelo imã).
                var novos = PermitirSobrepor ? EdicaoPagina.MoverGrupo(_grupoInicial, dx, dy, Livre)
                    : EdicaoPagina.MoverGrupoSemSobrepor(_grupoInicial, _grupoUltimo, dx, dy, Livre, _fixos);
                // Guias que valem na posição final (depois de encostar em outra peça, pode ter mudado).
                _guias = ModifierKeys.HasFlag(Keys.Alt) ? []
                    : Guias.Alinhar(EdicaoPagina.Envolvente(novos), _fixos, area, LayoutFolha.Papel, 0.02).Linhas;
                _espacos = ModifierKeys.HasFlag(Keys.Alt) ? [] : Espacos.Igualar(EdicaoPagina.Envolvente(novos), _fixos, 0).Marcas;
                AplicarGrupo(novos);
                break;
            }

            case Acao.Redimensionar:
                // Imã também ao redimensionar (como no Canva): o canto puxado gruda nas bordas das outras peças e na margem.
                if (!ModifierKeys.HasFlag(Keys.Alt))
                {
                    var (escalaR, _, _) = Transformacao();
                    var (cx, cy) = Guias.GrudarCanto(mm.X, mm.Y, _fixos, LayoutFolha.AreaUtil, LayoutFolha.Papel,
                        LimiarGuiaPx / escalaR, LimiarMargemPx / escalaR);
                    mm = new PointF((float)cx, (float)cy);
                }
                var desejado = EdicaoPagina.RedimensionarGrupo(_grupoInicial, _canto, mm.X, mm.Y, Livre);
                var redimensionados = PermitirSobrepor ? desejado.ToList() : EdicaoPagina.SemSobrepor(_grupoUltimo, desejado, _fixos);
                _guias = ModifierKeys.HasFlag(Keys.Alt) ? []
                    : Guias.Alinhar(EdicaoPagina.Envolvente(redimensionados), _fixos, LayoutFolha.AreaUtil, LayoutFolha.Papel, 0.02).Linhas;
                AplicarGrupo(redimensionados);
                break;

            case Acao.Esticar:
            {
                var (ex, ey) = _secoIndice >= 0 ? LimitarCorteSeco(mm.X, mm.Y) : (mm.X, mm.Y);
                // Ctrl no corte seco: o lado oposto anda junto (o centro fica), sem passar da foto dos dois lados.
                var esticado = _secoIndice >= 0 && ModifierKeys.HasFlag(Keys.Control)
                    ? [EdicaoPagina.EsticarSimetrico(_secoCaixa0, _bordas, mm.X, mm.Y, LimiteCorteSeco())]
                    : EdicaoPagina.EsticarGrupo(_grupoInicial, _bordas, ex, ey, Livre);
                var novos = PermitirSobrepor ? esticado : EdicaoPagina.SemSobrepor(_grupoUltimo, esticado, _fixos);
                _grupoUltimo = novos;
                var mudancas = new Dictionary<int, Retangulo>();
                for (int k = 0; k < _grupo.Count; k++)
                    mudancas[_grupo[k]] = EdicaoPagina.MolduraPelaCaixaEsticada(_moldurasIniciais[k], Giro(_grupo[k]), _grupoInicial[k], novos[k]);
                CelulasAlteradas?.Invoke(mudancas);
                break;
            }

            case Acao.Laco:
                Invalidate();
                break;

            case Acao.RecorteAlca:
            {
                var local = Local(mm);
                double travada = RazaoRecorte();
                if (_recNaMoldura)
                    _recFoto = Core.Recorte.EscalarFoto(_recFotoInicial, _recSel, _recLados,
                        local.X - _recInicioLocal.X, local.Y - _recInicioLocal.Y, esticar: ModifierKeys.HasFlag(Keys.Shift));
                else if (travada > 0)
                    // Proporção pronta escolhida: qualquer alça mantém a proporção.
                    _recSel = Core.Recorte.ArrastarAlcaTravada(_recSelInicial, _recFoto, _recLados,
                        local.X - _recInicioLocal.X, local.Y - _recInicioLocal.Y, minimo: 2, travada);
                else
                {
                    // Shift num canto: mantém a proporção do recorte.
                    double prop = ModifierKeys.HasFlag(Keys.Shift) ? _recSelInicial.Largura / _recSelInicial.Altura : 0;
                    _recSel = Core.Recorte.ArrastarAlca(_recSelInicial, _recFoto, _recLados,
                        local.X - _recInicioLocal.X, local.Y - _recInicioLocal.Y, minimo: 2, prop);
                }
                Invalidate();
                break;
            }

            case Acao.RecorteMover:
            {
                var local = Local(mm);
                if (_recNaMoldura)
                    _recFoto = Core.Recorte.MoverFoto(_recFotoInicial, _recSel, local.X - _recInicioLocal.X, local.Y - _recInicioLocal.Y);
                else
                    _recSel = Core.Recorte.Mover(_recSelInicial, _recFoto, local.X - _recInicioLocal.X, local.Y - _recInicioLocal.Y);
                Invalidate();
                break;
            }

            case Acao.RecorteGirar:
                _recAngulo = AjustarGiro(_recAnguloInicio + AnguloAte(_recCentro, mm) - _recAnguloMouse);
                Invalidate();
                break;

            case Acao.Girar:
            {
                double giro = AjustarGiro(_giroInicial + AnguloAte(_molduraGiro, mm) - _anguloInicial);
                _giroAtual = giro;
                // Gira no lugar (pode passar da margem, como no Canva).
                var moldura = EdicaoPagina.CaberGirado(_molduraGiro, giro, Livre);
                GiroAlterado?.Invoke(_indiceGiro, giro, moldura);
                break;
            }

            default:
                AtualizarCursor(e.Location, mm);
                if (AtualizarBotaoSob(e.Location)) { Cursor = Cursors.Hand; break; }
                if (AtualizarBotaoRecorteSob(e.Location)) { Cursor = Cursors.Hand; break; }
                // Como no Canva: a peça sob o mouse ganha um contorno.
                int sob = _modo == ModoEdicao.Layout && !Recortando && Poster == null ? CelulaEm(mm, soComFoto: true) : -1;
                if (sob != _sobMouse) { _sobMouse = sob; Invalidate(); }
                break;
        }
        _ultimoPx = e.Location;
        _ultimoMm = mm;
    }

    /// <summary>Recebe as novas CAIXAS do grupo e devolve as molduras correspondentes (mesmo giro).</summary>
    private void AplicarGrupo(List<Retangulo> novos)
    {
        _grupoUltimo = novos;
        var mudancas = new Dictionary<int, Retangulo>();
        for (int k = 0; k < _grupo.Count; k++)
            mudancas[_grupo[k]] = EdicaoPagina.MolduraPelaCaixa(_moldurasIniciais[k], _grupoInicial[k], novos[k]);
        CelulasAlteradas?.Invoke(mudancas);
    }

    /// <summary>Ângulo (graus) do centro da moldura até o ponto.</summary>
    /// <summary>Como o Print &amp; Cut do Studio: cantos das marcas hachurados e as marcas (só na tela; o Studio imprime as dele).</summary>
    private static void DesenharMarcasSilhouette(Graphics g, Papel papel,
        (IReadOnlyList<Retangulo> Zonas, double InsetMm, double ComprimentoMm) m, float escala)
    {
        using (var hachura = new HatchBrush(HatchStyle.DiagonalCross, Color.FromArgb(110, 150, 150, 160), Color.FromArgb(30, 220, 120, 120)))
            foreach (var z in m.Zonas)
                g.FillRectangle(hachura, (float)z.X, (float)z.Y, (float)z.Largura, (float)z.Altura);
        var (quadrado, linhas) = FotoPrint.Core.MarcasSilhouette.Desenho(papel, m.InsetMm, m.ComprimentoMm);
        using var tinta = new SolidBrush(Color.FromArgb(200, 30, 30, 30));
        g.FillRectangle(tinta, (float)quadrado.X, (float)quadrado.Y, (float)quadrado.Largura, (float)quadrado.Altura);
        using var caneta = new Pen(Color.FromArgb(200, 30, 30, 30), Math.Max(0.5f, 2f / escala));
        foreach (var (x1, y1, x2, y2) in linhas) g.DrawLine(caneta, (float)x1, (float)y1, (float)x2, (float)y2);
    }

    private static double AnguloAte(Retangulo moldura, PointF mm) =>
        AnguloAte(new PointF((float)(moldura.X + moldura.Largura / 2), (float)(moldura.Y + moldura.Altura / 2)), mm);

    private static double AnguloAte(PointF centro, PointF mm) => Math.Atan2(mm.Y - centro.Y, mm.X - centro.X) * 180 / Math.PI;

    /// <summary>Giro arrastado na alça ↻: de 0 a 360, "imã" de 3° em 0/45/90... e, com Shift, de 15 em 15°.</summary>
    private static double AjustarGiro(double giro)
    {
        giro = ((giro % 360) + 360) % 360;
        if (ModifierKeys.HasFlag(Keys.Shift)) giro = Math.Round(giro / 15) * 15;
        else
        {
            double perto45 = Math.Round(giro / 45) * 45;
            if (Math.Abs(giro - perto45) < 3) giro = perto45;
        }
        return giro % 360;
    }

    /// <summary>Onde fica a alça ↻ na tela (embaixo da peça selecionada), ou null.</summary>
    private PointF? PosicaoAlcaGiro()
    {
        if (_modo != ModoEdicao.Layout || _selecao.Count != 1 || _selecao.Min >= Ocupadas || SelecaoBloqueada) return null;
        var caixa = ParaTela(Caixa(_selecao.Min));
        return new PointF(caixa.X + caixa.Width / 2, caixa.Bottom + DistanciaAlcaGiro);
    }

    private bool NaAlcaGiro(Point px) =>
        PosicaoAlcaGiro() is PointF p && Math.Abs(px.X - p.X) <= 12 && Math.Abs(px.Y - p.Y) <= 12;

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        _rolagemAuto.Stop();
        if (_acao == Acao.Mover && _vaziaSobMouse >= 0 && _grupo.Count == 1)
        {
            // Soltou a foto em cima de uma moldura vazia: a peça volta ao lugar e a foto entra na moldura.
            int origem = _grupo[0], vazia = _vaziaSobMouse;
            AplicarGrupo(_grupoInicial);
            _vaziaSobMouse = -1;
            _alvoMoldura = null;
            _acao = Acao.Nenhuma;
            _guias = [];
            _espacos = [];
            Invalidate();
            SoltouNaMoldura?.Invoke(origem, vazia);
            return;
        }
        _vaziaSobMouse = -1;
        if (_alvoMoldura != null) { _alvoMoldura = null; Invalidate(); }
        if (_acao == Acao.Mover && _destinoFolha >= 0)
        {
            int destino = _destinoFolha;
            var grupo = _grupo.ToList();
            var molduras = _fantasmas.Select((c, k) => EdicaoPagina.MolduraPelaCaixa(_moldurasIniciais[k], _grupoInicial[k], c)).ToList();
            _destinoFolha = -1;
            _fantasmas = [];
            _acao = Acao.Nenhuma;
            _selecao.Clear();
            Invalidate();
            MoverParaFolha?.Invoke(grupo, destino, molduras);
            return;
        }
        switch (_acao)
        {
            case Acao.Laco:
                var laco = RetanguloLaco();
                if (laco.Largura > 0.5 || laco.Altura > 0.5)
                {
                    for (int i = 0; i < Ocupadas; i++)
                        if (!Bloqueada(i) && EdicaoPagina.Sobrepoe(laco, Caixa(i))) _selecao.UnionWith(ComGrupo(i));
                }
                Invalidate();
                break;
            case Acao.Esticar:
                _acao = Acao.Nenhuma;
                var esticadas = new Dictionary<int, int>(_esticando);
                CorteSeco = _secoIndice >= 0 ? CalcularCorteSeco() : null;
                _secoIndice = -1;
                _esticando.Clear();
                Esticou?.Invoke(esticadas, _esticarCorta);
                EdicaoConcluida?.Invoke();
                break;
            case Acao.Mover when ForaDoPapel() is { Count: > 0 } fora:
            {
                // Soltou fora do papel: essas saem da folha (as outras do grupo ficam onde foram soltas).
                var saem = fora.Select(i => (i, _moldurasIniciais[_grupo.IndexOf(i)], Giro(i))).ToList();
                _acao = Acao.Nenhuma;
                _selecao.ExceptWith(fora);
                Invalidate();
                SairamDaFolha?.Invoke(saem);
                break;
            }
            case Acao.Foto:
            case Acao.Mover:
            case Acao.Redimensionar:
            case Acao.Girar:
                EdicaoConcluida?.Invoke();
                break;
        }
        _acao = Acao.Nenhuma;
        _indiceFoto = -1;
        if (_guias.Count > 0 || _espacos.Count > 0) { _guias = []; _espacos = []; Invalidate(); }
    }

    private Retangulo RetanguloLaco()
    {
        double x = Math.Min(_inicioMm.X, _ultimoMm.X), y = Math.Min(_inicioMm.Y, _ultimoMm.Y);
        return new Retangulo(x, y, Math.Abs(_ultimoMm.X - _inicioMm.X), Math.Abs(_ultimoMm.Y - _inicioMm.Y));
    }

    // ---------------- Teclado ----------------

    protected override bool IsInputKey(Keys keyData) =>
        (keyData & Keys.KeyCode) is Keys.Left or Keys.Right or Keys.Up or Keys.Down || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (_modo != ModoEdicao.Layout || LayoutFolha == null) return;

        if (e.Control && e.KeyCode == Keys.A)
        {
            for (int i = 0; i < Ocupadas; i++) _selecao.Add(i);
            Invalidate();
            e.Handled = true;
            return;
        }
        if (e.KeyCode == Keys.Escape)
        {
            LimparSelecao();
            e.Handled = true;
            return;
        }

        if (Empurrar(e.KeyCode, e.Shift)) e.Handled = true;
    }

    /// <summary>
    /// Setas: empurrinho de 0,5 mm (com Shift, 5 mm) nas peças selecionadas. Público para a janela usar as setas
    /// mesmo com o foco em outro lugar (como no Canva, vale para o que está selecionado).
    /// </summary>
    public bool Empurrar(Keys tecla, bool grande)
    {
        if (_modo != ModoEdicao.Layout || LayoutFolha == null || Recortando) return false;
        if (SelecaoBloqueada) return true; // travada: as setas não mexem
        double passo = grande ? 5 : 0.5;
        (double dx, double dy) = tecla switch
        {
            Keys.Left => (-passo, 0d),
            Keys.Right => (passo, 0d),
            Keys.Up => (0d, -passo),
            Keys.Down => (0d, passo),
            _ => (0d, 0d),
        };
        if ((dx == 0 && dy == 0) || _selecao.Count == 0) return false;
        IniciarGrupo(Acao.Nenhuma);
        AplicarGrupo(PermitirSobrepor ? EdicaoPagina.MoverGrupo(_grupoInicial, dx, dy, Livre)
            : EdicaoPagina.MoverGrupoSemSobrepor(_grupoInicial, _grupoInicial, dx, dy, Livre, _fixos));
        _acao = Acao.Nenhuma;
        EdicaoConcluida?.Invoke();
        return true;
    }

    // ---------------- Ajudantes ----------------

    private void AtualizarCursor(Point px, PointF mm)
    {
        if (Recortando)
        {
            if (NaAlcaGiroRecorte(px)) { Cursor = Cursors.Hand; return; }
            mm = Local(mm);
            Cursor = AlcaRecorteEm(px) switch
            {
                LadosRecorte.Esquerda or LadosRecorte.Direita => Cursors.SizeWE,
                LadosRecorte.Topo or LadosRecorte.Base => Cursors.SizeNS,
                LadosRecorte.Esquerda | LadosRecorte.Topo or LadosRecorte.Direita | LadosRecorte.Base => Cursors.SizeNWSE,
                LadosRecorte.Nenhum => Dentro(_recNaMoldura ? _recFoto : _recSel, mm) ? Cursors.SizeAll : Cursors.Default,
                _ => Cursors.SizeNESW,
            };
            return;
        }
        Cursor = _modo switch
        {
            ModoEdicao.Layout when NaAlcaGiro(px) => Cursors.Hand,
            ModoEdicao.Layout when PodeEsticar && AlcaLadoEm(px) is var b && b != Bordas.Nenhuma =>
                b is Bordas.Esquerda or Bordas.Direita ? Cursors.SizeWE : Cursors.SizeNS,
            ModoEdicao.Layout when _selecao.Count > 0 && AlcaEm(px) is Canto c =>
                c is Canto.SuperiorEsquerdo or Canto.InferiorDireito ? Cursors.SizeNWSE : Cursors.SizeNESW,
            ModoEdicao.Layout when CelulaEm(mm, false) >= 0 => Cursors.SizeAll,
            ModoEdicao.Layout => Cursors.Default, // seta normal (como no Canva), não a cruz
            ModoEdicao.MoverFoto when CelulaEm(mm, true) >= 0 => Cursors.SizeAll,
            _ => _zoom > 1f ? Cursors.Hand : Cursors.Default,
        };
    }

    /// <summary>Índice da célula sob o ponto (a de cima, se houver sobreposição), ou -1.</summary>
    private int CelulaEm(PointF mm, bool soComFoto)
    {
        _ = soComFoto; // casas vazias nunca contam (ver Ocupadas)
        var celulas = CelulasAtuais;
        for (int i = Ocupadas - 1; i >= 0; i--)
            if (EdicaoPagina.PontoDentroGirado(celulas[i], Giro(i), mm.X, mm.Y)) return i;
        return -1;
    }

    /// <summary>Alça branca com sombra suave e contorno cinza fino (como no Canva): se vê sobre qualquer foto.</summary>
    private static void DesenharAlcaBranca(Graphics g, GraphicsPath forma)
    {
        var antes = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var sombra = (GraphicsPath)forma.Clone())
        {
            using var m = new Matrix();
            m.Translate(0, 1.5f);
            sombra.Transform(m);
            using var pen = new Pen(Color.FromArgb(60, 0, 0, 0), 3f) { LineJoin = LineJoin.Round };
            g.DrawPath(pen, sombra);
        }
        g.FillPath(Brushes.White, forma);
        using (var borda = new Pen(Color.FromArgb(150, 120, 128, 140), 1f)) g.DrawPath(borda, forma);
        g.SmoothingMode = antes;
    }

    /// <summary>Retângulo (em mm) que envolve a seleção (peças já giradas): é nele que ficam as alças.</summary>
    private Retangulo? EnvolventeSelecao()
    {
        var sel = _selecao.Where(i => i < CelulasAtuais.Count).Select(Caixa).ToList();
        return sel.Count == 0 ? null : EdicaoPagina.Envolvente(sel);
    }

    /// <summary>Alça do meio de um lado (esticar), ou Nenhuma.</summary>
    private Bordas AlcaLadoEm(Point px)
    {
        if (EnvolventeSelecao() is not Retangulo env) return Bordas.Nenhuma;
        foreach (var (lado, p) in Lados(ParaTela(env)))
            if (Math.Abs(px.X - p.X) <= TamanhoAlca && Math.Abs(px.Y - p.Y) <= TamanhoAlca) return lado;
        return Bordas.Nenhuma;
    }

    private static IEnumerable<(Bordas, PointF)> Lados(RectangleF r)
    {
        float cx = r.Left + r.Width / 2, cy = r.Top + r.Height / 2;
        // Peça muito pequena na tela: as alças dos lados ficariam em cima das dos cantos.
        if (r.Width >= 3 * TamanhoAlca + 6)
        {
            yield return (Bordas.Cima, new PointF(cx, r.Top));
            yield return (Bordas.Baixo, new PointF(cx, r.Bottom));
        }
        if (r.Height >= 3 * TamanhoAlca + 6)
        {
            yield return (Bordas.Esquerda, new PointF(r.Left, cy));
            yield return (Bordas.Direita, new PointF(r.Right, cy));
        }
    }

    private static Bordas BordasDoCanto(Canto c) => c switch
    {
        Canto.SuperiorEsquerdo => Bordas.Esquerda | Bordas.Cima,
        Canto.SuperiorDireito => Bordas.Direita | Bordas.Cima,
        Canto.InferiorEsquerdo => Bordas.Esquerda | Bordas.Baixo,
        _ => Bordas.Direita | Bordas.Baixo,
    };

    private void IniciarEsticar(Bordas bordas, bool cortar)
    {
        _bordas = bordas;
        _esticarCorta = cortar;
        _esticando.Clear();
        foreach (int i in _selecao.Where(i => i < Ocupadas && i < CelulasAtuais.Count))
        {
            var item = Pecas[i];
            var (_, rot) = EncaixeImagem.CalcularComRotacao(item.LarguraPx, item.AlturaPx, CelulasAtuais[i],
                item.EncaixeCom(Preset!.Encaixe), Preset.GirarImagemAuto, item.Rotacao);
            _esticando[i] = rot;
        }
        IniciarGrupo(Acao.Esticar);
        PrepararCorteSeco();
    }

    // ---------- Corte seco (alça do meio do lado, como no Canva): a foto fica parada, só a borda da peça anda ----------

    private int _secoIndice = -1;
    /// <summary>A foto INTEIRA na folha (mm, já girada como aparece), a área da foto e a caixa da peça ao começar.</summary>
    private Retangulo _secoFotoVis, _secoAreaVis0, _secoCaixa0;
    private int _secoRot, _secoGiro;

    /// <summary>
    /// Resultado do último corte seco: peça, recorte (fração da foto sem o giro escolhido) e o giro escolhido que deixa
    /// a foto como estava. Null se a última esticada não foi um corte seco.
    /// </summary>
    public (int Indice, Retangulo Recorte, int Rotacao)? CorteSeco { get; private set; }

    private void PrepararCorteSeco()
    {
        _secoIndice = -1;
        if (!_esticarCorta || _grupo.Count != 1 || Preset == null) return;
        int i = _grupo[0];
        if (i >= Ocupadas || i >= CelulasAtuais.Count) return;
        var item = Pecas[i];
        var celula = CelulasAtuais[i];
        var area = Molduras.AreaDaFoto(Renderizador.MolduraDe(item), celula);
        var (pos, rot) = EncaixeImagem.CalcularComRotacao(item.LarguraPx, item.AlturaPx, area, item.EncaixeCom(Preset.Encaixe),
            Preset.GirarImagemAuto, item.Rotacao, item.DeslocX, item.DeslocY);
        if (pos.Origem.Largura <= 0 || pos.Origem.Altura <= 0 || pos.Destino.Largura <= 0) return;
        // Onde está a foto INTEIRA (sem o recorte que já tinha) na folha: o corte pode voltar a mostrar o que estava escondido.
        double sx = pos.Destino.Largura / pos.Origem.Largura, sy = pos.Destino.Altura / pos.Origem.Altura;
        var (lt, at) = EncaixeImagem.Girado(item.LarguraTotalPx, item.AlturaTotalPx, rot);
        var rc = Core.Recorte.Girar(item.Recorte ?? Core.Recorte.Inteira, rot);
        double x0 = pos.Destino.X - pos.Origem.X * sx, y0 = pos.Destino.Y - pos.Origem.Y * sy;
        var foto = new Retangulo(x0 - rc.X * lt * sx, y0 - rc.Y * at * sy, lt * sx, at * sy);
        double cx = celula.X + celula.Largura / 2, cy = celula.Y + celula.Altura / 2;
        _secoGiro = EncaixeImagem.Normalizar((int)Math.Round(Giro(i)));
        _secoFotoVis = EdicaoPagina.GirarRetangulo(foto, cx, cy, _secoGiro);
        _secoAreaVis0 = EdicaoPagina.GirarRetangulo(area, cx, cy, _secoGiro);
        _secoCaixa0 = _grupoInicial[0];
        _secoRot = rot;
        _secoIndice = i;
    }

    /// <summary>Até onde a caixa da peça pode ir em cada lado no corte seco (a foto; se a peça já passava, onde ela está).</summary>
    private Retangulo LimiteCorteSeco()
    {
        var c = _secoCaixa0;
        var a = _secoAreaVis0;
        var f = _secoFotoVis;
        double x0 = Math.Min(f.X - (a.X - c.X), c.X), x1 = Math.Max(f.Direita + (c.Direita - a.Direita), c.Direita);
        double y0 = Math.Min(f.Y - (a.Y - c.Y), c.Y), y1 = Math.Max(f.Inferior + (c.Inferior - a.Inferior), c.Inferior);
        return new Retangulo(x0, y0, x1 - x0, y1 - y0);
    }

    /// <summary>A borda puxada não passa da foto (se a peça já passava, não cresce mais para aquele lado).</summary>
    private (double X, double Y) LimitarCorteSeco(double x, double y)
    {
        var c = _secoCaixa0;
        var a = _secoAreaVis0;
        var f = _secoFotoVis;
        if (_bordas.HasFlag(Bordas.Esquerda)) x = Math.Max(x, Math.Min(f.X - (a.X - c.X), c.X));
        if (_bordas.HasFlag(Bordas.Direita)) x = Math.Min(x, Math.Max(f.Direita + (c.Direita - a.Direita), c.Direita));
        if (_bordas.HasFlag(Bordas.Cima)) y = Math.Max(y, Math.Min(f.Y - (a.Y - c.Y), c.Y));
        if (_bordas.HasFlag(Bordas.Baixo)) y = Math.Min(y, Math.Max(f.Inferior + (c.Inferior - a.Inferior), c.Inferior));
        return (x, y);
    }

    /// <summary>A foto inteira na moldura (reta) de agora: no mesmo lugar e na mesma escala de quando começou.</summary>
    private Retangulo FotoNaMolduraSeco(Retangulo moldura) => EdicaoPagina.GirarRetangulo(_secoFotoVis,
        moldura.X + moldura.Largura / 2, moldura.Y + moldura.Altura / 2, EncaixeImagem.Normalizar(360 - _secoGiro));

    private (Bitmap Imagem, Retangulo Destino)? FotoFixaDoCorteSeco(int i, Retangulo moldura) =>
        i == _secoIndice && i < Ocupadas ? (Pecas[i].ObterPreviewInteira(_secoRot), FotoNaMolduraSeco(moldura)) : null;

    private (int, Retangulo, int)? CalcularCorteSeco()
    {
        int i = _secoIndice;
        if (i < 0 || i >= Ocupadas || Preset == null || _grupoUltimo.Count == 0) return null;
        var item = Pecas[i];
        var moldura = EdicaoPagina.MolduraPelaCaixaEsticada(_moldurasIniciais[0], Giro(i), _grupoInicial[0], _grupoUltimo[0]);
        var area = Molduras.AreaDaFoto(Renderizador.MolduraDe(item), moldura);
        var foto = FotoNaMolduraSeco(moldura);
        double ix0 = Math.Max(area.X, foto.X), iy0 = Math.Max(area.Y, foto.Y);
        double ix1 = Math.Min(area.Direita, foto.Direita), iy1 = Math.Min(area.Inferior, foto.Inferior);
        if (ix1 - ix0 < 0.5 || iy1 - iy0 < 0.5) return null;
        var visivel = new Retangulo(ix0, iy0, ix1 - ix0, iy1 - iy0);
        var recorte = Core.Recorte.Desgirar(Core.Recorte.Limitar(Core.Recorte.EmFracao(visivel, foto)), _secoRot);
        var (_, _, pl, pa) = Core.Recorte.EmPixels(recorte, item.LarguraTotalPx, item.AlturaTotalPx);
        bool esticada = item.EncaixeCom(Preset.Encaixe) == Encaixe.Esticar;
        int auto = EncaixeImagem.RotacaoTotal(pl, pa, area, Preset.GirarImagemAuto && !esticada, 0);
        return (i, recorte, EncaixeImagem.Normalizar(_secoRot - auto));
    }

    private Canto? AlcaEm(Point px)
    {
        if (EnvolventeSelecao() is not Retangulo env) return null;
        foreach (var (canto, p) in Cantos(ParaTela(env)))
            if (Math.Abs(px.X - p.X) <= TamanhoAlca && Math.Abs(px.Y - p.Y) <= TamanhoAlca) return canto;
        return null;
    }

    private static IEnumerable<(Canto, PointF)> Cantos(RectangleF r)
    {
        yield return (Canto.SuperiorEsquerdo, new PointF(r.Left, r.Top));
        yield return (Canto.SuperiorDireito, new PointF(r.Right, r.Top));
        yield return (Canto.InferiorEsquerdo, new PointF(r.Left, r.Bottom));
        yield return (Canto.InferiorDireito, new PointF(r.Right, r.Bottom));
    }

    // ---------------- Recorte (como no Word) ----------------

    private int _recIndice = -1;
    /// <summary>
    /// A foto INTEIRA (mm), do jeito que aparece (já girada no quadro): o que fica de fora aparece apagado.
    /// Recorte e foto ficam no sistema da peça "reta": com a peça girada na folha, tudo gira em volta de
    /// <see cref="_recCentro"/> pelo ângulo <see cref="_recAngulo"/> (antes a foto voltava a ficar reta ao recortar).
    /// </summary>
    private Retangulo _recFoto;
    /// <summary>O recorte (mm, no sistema da peça reta).</summary>
    private Retangulo _recSel, _recSelInicial;
    private int _recRotacao;
    private LadosRecorte _recLados;
    private PointF _recCentro, _recInicioLocal;
    private double _recAngulo, _recAnguloInicio, _recAnguloMouse;

    /// <summary>
    /// Variante do recorte, como no Canva: a MOLDURA fica parada e a FOTO anda e cresce/diminui atrás dela (alças nos
    /// cantos da foto; Shift estica). No fim vira o mesmo recorte (a parte da foto que aparece na moldura).
    /// </summary>
    private bool _recNaMoldura;
    private Retangulo _recFotoInicial;
    /// <summary>Largura/altura da foto em pixels (já girada): para saber se a foto ficou esticada.</summary>
    private double _recAspectoPx = 1;
    public bool AjustandoNaMoldura => Recortando && _recNaMoldura;
    /// <summary>O último recorte aplicado deixou a foto esticada (Shift no "Ajustar na moldura").</summary>
    public bool RecorteEsticou { get; private set; }

    /// <summary>"Ajustar a foto na moldura" (como o duplo clique do Canva): a peça não muda; a foto, sim.</summary>
    public void IniciarAjusteNaMoldura(int i)
    {
        IniciarRecorte(i);
        if (!Recortando) return;
        _recNaMoldura = true;
        _recSel = CelulasAtuais[i]; // a moldura inteira (com "foto inteira", a foto passa a cobrir a moldura)
        _recFoto = Core.Recorte.CobrirMoldura(_recFoto, _recSel);
        Invalidate();
    }

    /// <summary>Modo de recorte ligado numa peça (duplo clique ou "Recortar" no menu).</summary>
    public bool Recortando => _recIndice >= 0;

    /// <summary>
    /// Recorte confirmado: índice da peça, recorte (fração da foto sem o giro escolhido), moldura reta da peça
    /// recortada na folha (mm, centrada no lugar), o giro escolhido que mantém a foto como estava na tela e o
    /// ângulo da peça na folha (a alça ↻ do recorte pode ter mudado).
    /// </summary>
    public event Action<int, Retangulo, Retangulo, int, double>? RecorteAplicado;

    private static bool Dentro(Retangulo r, PointF mm) => mm.X >= r.X && mm.X <= r.Direita && mm.Y >= r.Y && mm.Y <= r.Inferior;

    /// <summary>Ponto da folha → sistema da peça reta (gira ao contrário em volta do centro da peça).</summary>
    private PointF Local(PointF mm) => GirarEmVolta(mm, _recCentro, -_recAngulo);

    private PointF DoLocal(PointF local) => GirarEmVolta(local, _recCentro, _recAngulo);

    private static PointF GirarEmVolta(PointF p, PointF centro, double graus)
    {
        double rad = graus * Math.PI / 180, cos = Math.Cos(rad), sin = Math.Sin(rad);
        double dx = p.X - centro.X, dy = p.Y - centro.Y;
        return new PointF((float)(centro.X + dx * cos - dy * sin), (float)(centro.Y + dx * sin + dy * cos));
    }

    public void IniciarRecorte(int i)
    {
        if (Poster != null || Preset == null || i < 0 || i >= Ocupadas) return;
        var item = Pecas[i];
        var celula = CelulasAtuais[i];
        var (pos, rot) = EncaixeImagem.CalcularComRotacao(item.LarguraPx, item.AlturaPx, celula, item.EncaixeCom(Preset.Encaixe),
            Preset.GirarImagemAuto, item.Rotacao, item.DeslocX, item.DeslocY);
        if (pos.Origem.Largura <= 0 || pos.Destino.Largura <= 0) return;
        // mm por pixel da foto em cada eixo (diferentes se a foto está esticada)
        double sx = pos.Destino.Largura / pos.Origem.Largura, sy = pos.Destino.Altura / pos.Origem.Altura;
        var (lt, at) = EncaixeImagem.Girado(item.LarguraTotalPx, item.AlturaTotalPx, rot);
        var rc = Core.Recorte.Girar(item.Recorte ?? Core.Recorte.Inteira, rot);
        // Canto da foto já recortada na folha; daí, onde ficaria a foto inteira.
        double x0 = pos.Destino.X - pos.Origem.X * sx, y0 = pos.Destino.Y - pos.Origem.Y * sy;
        _recFoto = new Retangulo(x0 - rc.X * lt * sx, y0 - rc.Y * at * sy, lt * sx, at * sy);
        _recAspectoPx = at > 0 ? (double)lt / at : 1;
        _recNaMoldura = false;
        _recSel = pos.Destino; // o que aparece hoje na peça
        _recRotacao = rot;
        _recCentro = new PointF((float)(celula.X + celula.Largura / 2), (float)(celula.Y + celula.Altura / 2));
        _recAngulo = Giro(i);
        _recIndice = i;
        _recProporcao = ProporcaoRecorte.Livre;
        _recDeitada = _recSel.Largura > _recSel.Altura;
        _recBotaoSob = -1;
        _acao = Acao.Nenhuma;
        _selecao.Clear();
        Focus();
        Invalidate();
    }

    public void CancelarRecorte()
    {
        if (_recIndice < 0) return;
        _recIndice = -1;
        _recNaMoldura = false;
        if (_acao is Acao.RecorteAlca or Acao.RecorteMover or Acao.RecorteGirar) _acao = Acao.Nenhuma;
        Invalidate();
    }

    public void AplicarRecorte()
    {
        if (_recIndice < 0 || Preset == null) return;
        int i = _recIndice;
        _recIndice = -1;
        _acao = Acao.Nenhuma;
        Invalidate();
        if (i >= Ocupadas) return;
        var item = Pecas[i];
        var naTela = Core.Recorte.Limitar(Core.Recorte.EmFracao(_recSel, _recFoto));
        var recorte = Core.Recorte.Desgirar(naTela, _recRotacao);
        // Ajustar na moldura com Shift: a foto ficou com outra proporção → a peça mostra a foto esticada.
        bool esticou = _recNaMoldura && Math.Abs(_recFoto.Largura / _recFoto.Altura / _recAspectoPx - 1) > 0.002;
        RecorteEsticou = esticou;
        _recNaMoldura = false;
        // Recortar pode trocar o "deitada/em pé" da foto, e o giro automático mudaria: compensa no giro escolhido
        // para a foto continuar como estava na tela.
        var (_, _, pl, pa) = Core.Recorte.EmPixels(recorte, item.LarguraTotalPx, item.AlturaTotalPx);
        int auto = EncaixeImagem.RotacaoTotal(pl, pa, CelulasAtuais[i],
            Preset.GirarImagemAuto && !esticou && item.EncaixeCom(Preset.Encaixe) != Encaixe.Esticar, 0);
        int rotUsuario = EncaixeImagem.Normalizar(_recRotacao - auto);
        // Moldura reta da peça recortada, centrada onde o recorte está na folha (com a peça girada, o centro gira junto).
        var centro = DoLocal(new PointF((float)(_recSel.X + _recSel.Largura / 2), (float)(_recSel.Y + _recSel.Altura / 2)));
        var naFolha = new Retangulo(centro.X - _recSel.Largura / 2, centro.Y - _recSel.Altura / 2, _recSel.Largura, _recSel.Altura);
        RecorteAplicado?.Invoke(i, recorte, naFolha, rotUsuario, _recAngulo);
    }

    /// <summary>Alça do recorte sob o ponto (na tela): canto = dois lados.</summary>
    private LadosRecorte AlcaRecorteEm(Point px)
    {
        if (!Recortando) return LadosRecorte.Nenhum;
        var local = Local(ParaMm(px));
        var p0 = PontoTela(local.X, local.Y); // o ponto como se a peça estivesse reta
        // Na moldura (Canva): só os 4 cantos da FOTO.
        foreach (var (lados, p) in _recNaMoldura ? AlcasRecorte(ParaTela(_recFoto)).Take(4) : AlcasRecorte(ParaTela(_recSel)))
            if (Math.Abs(p0.X - p.X) <= (_recNaMoldura ? 11 : 9) && Math.Abs(p0.Y - p.Y) <= (_recNaMoldura ? 11 : 9)) return lados;
        return LadosRecorte.Nenhum;
    }

    /// <summary>Onde fica a alça ↻ do recorte na tela (embaixo do recorte, girando com a peça).</summary>
    private PointF PosicaoAlcaGiroRecorte()
    {
        var (e, _, _) = Transformacao();
        var local = new PointF((float)(_recSel.X + _recSel.Largura / 2), (float)(_recSel.Inferior + DistanciaAlcaGiro / e));
        var mm = DoLocal(local);
        return PontoTela(mm.X, mm.Y);
    }

    private bool NaAlcaGiroRecorte(Point px)
    {
        if (!Recortando || _recNaMoldura) return false;
        var p = PosicaoAlcaGiroRecorte();
        return Math.Abs(px.X - p.X) <= 12 && Math.Abs(px.Y - p.Y) <= 12;
    }

    private static IEnumerable<(LadosRecorte, PointF)> AlcasRecorte(RectangleF r)
    {
        float cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2;
        yield return (LadosRecorte.Esquerda | LadosRecorte.Topo, new PointF(r.Left, r.Top));
        yield return (LadosRecorte.Direita | LadosRecorte.Topo, new PointF(r.Right, r.Top));
        yield return (LadosRecorte.Esquerda | LadosRecorte.Base, new PointF(r.Left, r.Bottom));
        yield return (LadosRecorte.Direita | LadosRecorte.Base, new PointF(r.Right, r.Bottom));
        yield return (LadosRecorte.Topo, new PointF(cx, r.Top));
        yield return (LadosRecorte.Base, new PointF(cx, r.Bottom));
        yield return (LadosRecorte.Esquerda, new PointF(r.Left, cy));
        yield return (LadosRecorte.Direita, new PointF(r.Right, cy));
    }

    private void DesenharRecorte(Graphics g, Paleta tema)
    {
        var item = Pecas[_recIndice];
        var foto = ParaTela(_recFoto);
        var sel = ParaTela(_recSel);
        var img = item.ObterPreviewInteira(_recRotacao);
        var centroTela = PontoTela(_recCentro.X, _recCentro.Y);
        // Tira a peça como está na folha (fundo de papel, no ângulo de antes de abrir o recorte).
        var cantosPeca = CantosNaTela(_recIndice);
        g.FillPolygon(Brushes.White, cantosPeca);
        using (var cobre = new Pen(Color.White, 3)) g.DrawPolygon(cobre, cantosPeca); // a borda suavizada da peça também

        // Daqui em diante, no sistema da peça: a tela gira em volta do centro da peça (peça girada na folha).
        var giroAntes = g.Save();
        g.TranslateTransform(centroTela.X, centroTela.Y);
        g.RotateTransform((float)_recAngulo);
        g.TranslateTransform(-centroTela.X, -centroTela.Y);
        // Foto inteira apagada, com o recorte aceso por cima.
        var estado = g.Save();
        g.InterpolationMode = InterpolationMode.HighQualityBilinear;
        g.FillRectangle(Brushes.White, foto);
        using (var apagada = new System.Drawing.Imaging.ImageAttributes())
        {
            apagada.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix { Matrix33 = 0.35f });
            g.DrawImage(img, Rectangle.Round(foto), 0, 0, img.Width, img.Height, GraphicsUnit.Pixel, apagada);
        }
        g.SetClip(sel, CombineMode.Intersect);
        g.DrawImage(img, foto);
        g.Restore(estado);

        using (var bordaFoto = new Pen(Color.FromArgb(140, 0, 0, 0), 1))
            g.DrawRectangle(bordaFoto, foto.X, foto.Y, foto.Width, foto.Height);
        using (var linha = new Pen(tema.Destaque, _recNaMoldura ? 2.5f : 1.5f))
            g.DrawRectangle(linha, sel.X, sel.Y, sel.Width, sel.Height);
        if (_recNaMoldura)
        {
            // Como no Canva: bolinhas brancas nos cantos da FOTO (a moldura fica parada).
            foreach (var (_, p) in AlcasRecorte(foto).Take(4))
            {
                using var bolinha = new GraphicsPath();
                bolinha.AddEllipse(p.X - 7, p.Y - 7, 14, 14);
                DesenharAlcaBranca(g, bolinha);
            }
            g.Restore(giroAntes);
            DesenharEtiquetaRecorte(g, tema, "Arraste a foto · cantos aumentam · Shift estica");
            DesenharBarraRecorte(g, tema);
            return;
        }

        // Alças como no Word: cantos em "L" e traços no meio dos lados (pretos com contorno branco).
        const float c = 12, grossura = 4;
        using var preta = new Pen(Color.Black, grossura) { StartCap = LineCap.Square, EndCap = LineCap.Square };
        using var branca = new Pen(Color.White, grossura + 2.5f) { StartCap = LineCap.Square, EndCap = LineCap.Square };
        float meioC = Math.Min(c, sel.Width / 3), meioA = Math.Min(c, sel.Height / 3);
        var tracos = new List<(PointF, PointF)>
        {
            (new(sel.Left, sel.Top + meioA), new(sel.Left, sel.Top)), (new(sel.Left, sel.Top), new(sel.Left + meioC, sel.Top)),
            (new(sel.Right - meioC, sel.Top), new(sel.Right, sel.Top)), (new(sel.Right, sel.Top), new(sel.Right, sel.Top + meioA)),
            (new(sel.Left, sel.Bottom - meioA), new(sel.Left, sel.Bottom)), (new(sel.Left, sel.Bottom), new(sel.Left + meioC, sel.Bottom)),
            (new(sel.Right - meioC, sel.Bottom), new(sel.Right, sel.Bottom)), (new(sel.Right, sel.Bottom), new(sel.Right, sel.Bottom - meioA)),
        };
        float cx = sel.X + sel.Width / 2, cy = sel.Y + sel.Height / 2;
        tracos.Add((new(cx - meioC / 2, sel.Top), new(cx + meioC / 2, sel.Top)));
        tracos.Add((new(cx - meioC / 2, sel.Bottom), new(cx + meioC / 2, sel.Bottom)));
        tracos.Add((new(sel.Left, cy - meioA / 2), new(sel.Left, cy + meioA / 2)));
        tracos.Add((new(sel.Right, cy - meioA / 2), new(sel.Right, cy + meioA / 2)));
        foreach (var (a, b) in tracos) g.DrawLine(branca, a, b);
        foreach (var (a, b) in tracos) g.DrawLine(preta, a, b);
        // Haste da alça ↻ (a bolinha é desenhada sem giro, para o símbolo ficar de pé).
        using (var haste = new Pen(tema.Destaque, 1.5f))
            g.DrawLine(haste, cx, sel.Bottom, cx, sel.Bottom + DistanciaAlcaGiro - 10);
        g.Restore(giroAntes);

        var ag = PosicaoAlcaGiroRecorte();
        var circulo = new RectangleF(ag.X - 10, ag.Y - 10, 20, 20);
        g.FillEllipse(Brushes.White, circulo);
        using (var bordaAlca = new Pen(tema.Destaque, 1.5f)) g.DrawEllipse(bordaAlca, circulo);
        using (var fonteAlca = new Font(Font.FontFamily, 10f, FontStyle.Bold))
            TextRenderer.DrawText(g, "↻", fonteAlca, Rectangle.Round(circulo), tema.Destaque,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

        // Etiqueta: medida do recorte (e o ângulo, se girada) e como terminar. Fica em cima do que está na tela.
        var cantos = new[] { new PointF((float)_recFoto.X, (float)_recFoto.Y), new PointF((float)_recFoto.Direita, (float)_recFoto.Y),
            new PointF((float)_recFoto.X, (float)_recFoto.Inferior), new PointF((float)_recFoto.Direita, (float)_recFoto.Inferior) }
            .Select(p => { var m = DoLocal(p); return PontoTela(m.X, m.Y); }).ToList();
        string angulo = _recAngulo > 0.05 && _recAngulo < 359.95 ? $"  ·  {_recAngulo:0.#}°" : "";
        DesenharEtiquetaRecorte(g, tema, $"{Medidas.FormatarTamanhoCm(_recSel.Largura, _recSel.Altura)}{angulo}", cantos, ag);
        DesenharBarraRecorte(g, tema);
    }

    private void DesenharEtiquetaRecorte(Graphics g, Paleta tema, string texto, List<PointF>? cantos = null, PointF? alca = null)
    {
        cantos ??= new[] { new PointF((float)_recSel.X, (float)_recSel.Y), new PointF((float)_recSel.Direita, (float)_recSel.Inferior) }
            .Select(p => { var m = DoLocal(p); return PontoTela(m.X, m.Y); }).ToList();
        float topo = cantos.Min(p => p.Y), baixo = Math.Max(cantos.Max(p => p.Y), (alca?.Y ?? 0) + 12), meioX = cantos.Average(p => p.X);
        var tam = TextRenderer.MeasureText(texto, Font);
        var etiqueta = NaTela(new Rectangle((int)(meioX - tam.Width / 2 - 6), (int)topo - tam.Height - 14, tam.Width + 12, tam.Height + 6));
        if (etiqueta.Top < 4) etiqueta.Y = (int)baixo + 10;
        etiqueta.X = Math.Clamp(etiqueta.X, 4, Math.Max(4, Width - etiqueta.Width - 4));
        using (var fundo = new SolidBrush(tema.Destaque))
        using (var path = Tema.Arredondado(etiqueta, 6))
            g.FillPath(fundo, path);
        TextRenderer.DrawText(g, texto, Font, etiqueta, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }

    // ---------------- Barra do recorte: proporções prontas (como no Fotos do Windows) ----------------

    private ProporcaoRecorte _recProporcao = ProporcaoRecorte.Livre;
    /// <summary>Proporção pronta deitada (true) ou em pé.</summary>
    private bool _recDeitada;
    private int _recBotaoSob = -1;

    /// <summary>A proporção escolhida no recorte (Forma livre, Original ou uma pronta).</summary>
    public ProporcaoRecorte ProporcaoDoRecorte => _recProporcao;
    public bool RecorteDeitado => _recDeitada;
    /// <summary>Largura/altura da foto como aparece no recorte (para "Original").</summary>
    public double ProporcaoDaFotoNoRecorte => _recFoto.Altura > 0 ? _recFoto.Largura / _recFoto.Altura : 1;

    /// <summary>Medida (mm) da peça que está sendo recortada, como está na folha.</summary>
    public (double Largura, double Altura) PecaNoRecorte =>
        Recortando && _recIndice < CelulasAtuais.Count ? (CelulasAtuais[_recIndice].Largura, CelulasAtuais[_recIndice].Altura) : (0, 0);

    /// <summary>Pediu a lista de proporções (botão "Proporção ▾"): ponto logo abaixo do botão.</summary>
    public event Action<Point>? ProporcaoRecortePedida;

    /// <summary>Largura/altura travada agora (0 = forma livre).</summary>
    private double RazaoRecorte()
    {
        if (_recProporcao == ProporcaoRecorte.Livre) return 0;
        if (_recProporcao == ProporcaoRecorte.Original)
        {
            double r = ProporcaoDaFotoNoRecorte;
            return (r >= 1) == _recDeitada || Math.Abs(r - 1) < 1e-9 ? r : 1 / r;
        }
        return _recProporcao.Na(_recDeitada);
    }

    /// <summary>Escolhe uma proporção: o recorte vira o maior que cabe nela, no mesmo lugar.</summary>
    /// <param name="deitada">Orientação (null = a da foto em "Original", a do recorte atual nas outras).</param>
    public void DefinirProporcaoRecorte(ProporcaoRecorte p, bool? deitada = null)
    {
        if (!Recortando) return;
        _recProporcao = p;
        if (deitada != null) _recDeitada = deitada.Value;
        else if (p == ProporcaoRecorte.Original) _recDeitada = ProporcaoDaFotoNoRecorte >= 1;
        double r = RazaoRecorte();
        if (r > 0) _recSel = Core.Recorte.NaProporcao(_recSel, _recFoto, r);
        Invalidate();
    }

    /// <summary>⇄: troca em pé ↔ deitada (na forma livre, troca largura e altura do recorte).</summary>
    public void InverterProporcaoRecorte()
    {
        if (!Recortando) return;
        _recDeitada = !_recDeitada;
        double r = RazaoRecorte();
        if (r <= 0) r = _recSel.Altura / _recSel.Largura; // forma livre: o recorte deita/levanta
        _recSel = Core.Recorte.NaProporcao(_recSel, _recFoto, r);
        Invalidate();
    }

    private void ClicouBarraRecorte(string id, Point abaixo)
    {
        switch (id)
        {
            case "proporcao": ProporcaoRecortePedida?.Invoke(abaixo); break;
            case "inverter": InverterProporcaoRecorte(); break;
            case "aplicar": AplicarRecorte(); break;
            case "cancelar": CancelarRecorte(); break;
            case "trocar":
            {
                // Ajustar na moldura ⇄ recortar a foto (a mesma ferramenta, dois jeitos).
                int i = _recIndice;
                bool paraMoldura = !_recNaMoldura;
                CancelarRecorte();
                if (paraMoldura) IniciarAjusteNaMoldura(i); else IniciarRecorte(i);
                break;
            }
        }
    }

    private (RectangleF Barra, List<(RectangleF R, string Id, string Icone, string? Texto, string Dica)> Botoes)? LayoutBarraRecorte()
    {
        if (!Recortando || _acao is Acao.RecorteAlca or Acao.RecorteMover or Acao.RecorteGirar) return null;
        var fonte = Tema.Fonte(9.5f, FontStyle.Bold);
        string nome = _recProporcao == ProporcaoRecorte.Livre || _recProporcao == ProporcaoRecorte.Original
            ? _recProporcao.Nome : _recProporcao.NomeNa(_recDeitada);
        var defs = new List<(string Id, string Icone, string? Texto, string Dica)>
        {
            _recNaMoldura
                ? ("trocar", "⬚", "Recortar", "Recortar as bordas da foto, com proporções prontas (3 × 4, 10 × 15...)")
                : ("trocar", "🖼", "Ajustar", "Voltar a ajustar a foto dentro da moldura (arrastar e aumentar)"),
            ("proporcao", "▭", nome + "  ▾", "Proporção do recorte: forma livre, a da foto ou um tamanho pronto (3 × 4, 10 × 15...)"),
            ("inverter", "⇄", null, _recDeitada ? "Deixar em pé" : "Deixar deitado"),
            ("aplicar", "✔", "Aplicar", "Aplicar o recorte (Enter)"),
            ("cancelar", "✕", null, "Cancelar (Esc)"),
        };
        if (_recNaMoldura) defs.RemoveAll(d => d.Id is "proporcao" or "inverter");
        float lado = Tema.E(34), folga = Tema.E(5), icone = Tema.E(16);
        var larguras = defs.Select(d => d.Texto == null ? lado
            : icone + Tema.E(8) + TextRenderer.MeasureText(d.Texto, fonte).Width + Tema.E(22)).ToList();
        float w = larguras.Sum() + 2 * folga + Tema.E(6), h = lado + 2 * folga;
        // Embaixo de tudo (foto, alça ↻); sem espaço, em cima da etiqueta da medida.
        var cantos = new[] { new PointF((float)_recFoto.X, (float)_recFoto.Y), new PointF((float)_recFoto.Direita, (float)_recFoto.Y),
            new PointF((float)_recFoto.X, (float)_recFoto.Inferior), new PointF((float)_recFoto.Direita, (float)_recFoto.Inferior) }
            .Select(p => { var m = DoLocal(p); return PontoTela(m.X, m.Y); }).ToList();
        var ag = PosicaoAlcaGiroRecorte();
        float baixo = Math.Max(cantos.Max(p => p.Y), ag.Y + 12), topoFoto = cantos.Min(p => p.Y), meioX = cantos.Average(p => p.X);
        float limite = Height - h - Tema.E(64); // as pílulas de página e zoom ficam embaixo
        float x = Math.Clamp(meioX - w / 2, 4, Math.Max(4, Width - w - 4));
        // Onde a barra pode ficar, na ordem de preferência: embaixo da foto, em cima dela (acima da etiqueta da medida),
        // no alto da tela, no pé da tela. Fica na primeira que não cobre o recorte nem as alças dele (11/12/2026:
        // com a foto ocupando a tela, a barra tampava a parte de baixo e não dava para puxar a alça de baixo).
        var area = _recNaMoldura ? _recFoto : _recSel; // na moldura, as alças ficam nos cantos da foto
        var sel = new[] { new PointF((float)area.X, (float)area.Y), new PointF((float)area.Direita, (float)area.Y),
            new PointF((float)area.X, (float)area.Inferior), new PointF((float)area.Direita, (float)area.Inferior) }
            .Select(p => { var m = DoLocal(p); return PontoTela(m.X, m.Y); }).ToList();
        float folgaAlca = Tema.E(16);
        var zona = RectangleF.FromLTRB(sel.Min(p => p.X) - folgaAlca, sel.Min(p => p.Y) - folgaAlca,
            sel.Max(p => p.X) + folgaAlca, Math.Max(sel.Max(p => p.Y), ag.Y) + folgaAlca);
        var candidatos = new[] { baixo + Tema.E(12), topoFoto - h - Tema.E(48), Tema.E(8), limite }
            .Where(c => c >= 4 && c <= Math.Max(4, limite)).ToList();
        if (candidatos.Count == 0) candidatos.Add(Math.Max(4, limite));
        float Cobre(float yy) { var r = RectangleF.Intersect(new RectangleF(x, yy, w, h), zona); return r.IsEmpty ? 0 : r.Width * r.Height; }
        float y = candidatos.FirstOrDefault(c => Cobre(c) == 0, candidatos.OrderBy(Cobre).First());
        var lista = new List<(RectangleF, string, string, string?, string)>();
        float cx = x + folga;
        for (int k = 0; k < defs.Count; k++)
        {
            if (defs[k].Id == "aplicar" && k > 0) cx += Tema.E(6); // separa "aplicar/cancelar"
            lista.Add((new RectangleF(cx, y + folga, larguras[k], lado), defs[k].Id, defs[k].Icone, defs[k].Texto, defs[k].Dica));
            cx += larguras[k];
        }
        return (new RectangleF(x, y, w, h), lista);
    }

    private (RectangleF R, string Id)? BotaoRecorteEm(Point px)
    {
        if (LayoutBarraRecorte() is not { } lb) return null;
        foreach (var b in lb.Botoes) if (b.R.Contains(px)) return (b.R, b.Id);
        return null;
    }

    private bool AtualizarBotaoRecorteSob(Point px)
    {
        int sob = -1;
        string? dica = null;
        if (LayoutBarraRecorte() is { } lb)
            for (int k = 0; k < lb.Botoes.Count; k++)
                if (lb.Botoes[k].R.Contains(px)) { sob = k; dica = lb.Botoes[k].Dica; }
        if (sob != _recBotaoSob)
        {
            _recBotaoSob = sob;
            Invalidate();
            if (dica != null) _dicaBarra.Show(dica, this, px.X + 12, px.Y + 22, 2500); else _dicaBarra.Hide(this);
        }
        return sob >= 0;
    }

    private void DesenharBarraRecorte(Graphics g, Paleta tema)
    {
        if (LayoutBarraRecorte() is not { } lb) return;
        var (barra, botoes) = lb;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float raio = Tema.E(10);
        using (var sombra = new SolidBrush(Color.FromArgb(tema.Escuro ? 110 : 40, 0, 0, 0)))
        using (var formaSombra = Tema.Arredondado(new RectangleF(barra.X + 1, barra.Y + 3, barra.Width, barra.Height), raio))
            g.FillPath(sombra, formaSombra);
        using (var fundo = new SolidBrush(tema.Superficie))
        using (var borda = new Pen(tema.Borda))
        using (var forma = Tema.Arredondado(barra, raio))
        {
            g.FillPath(fundo, forma);
            g.DrawPath(borda, forma);
        }
        var fonte = Tema.Fonte(9.5f, FontStyle.Bold);
        float icone = Tema.E(16);
        for (int k = 0; k < botoes.Count; k++)
        {
            var (r, id, ic, texto, _) = botoes[k];
            var dentro = RectangleF.Inflate(r, -2, -2);
            bool aplicar = id == "aplicar";
            if (aplicar)
                using (var principal = new SolidBrush(k == _recBotaoSob ? ControlPaint.Light(tema.Principal, 0.15f) : tema.Principal))
                using (var forma = Tema.Arredondado(dentro, Tema.E(8)))
                    g.FillPath(principal, forma);
            else if (k == _recBotaoSob || (id == "proporcao" && _recProporcao != ProporcaoRecorte.Livre))
                using (var hover = new SolidBrush(id == "proporcao" && _recProporcao != ProporcaoRecorte.Livre && k != _recBotaoSob
                    ? tema.LigadoFundo : tema.SuperficieHover))
                using (var forma = Tema.Arredondado(dentro, Tema.E(8)))
                    g.FillPath(hover, forma);
            var cor = aplicar ? Color.White : id == "proporcao" && _recProporcao != ProporcaoRecorte.Livre ? tema.TextoDestaque : tema.Texto;
            if (texto == null)
            {
                Icones.Desenhar(g, ic, new RectangleF(r.X + (r.Width - icone) / 2, r.Y + (r.Height - icone) / 2, icone, icone), cor);
                continue;
            }
            float ix = r.X + Tema.E(11);
            Icones.Desenhar(g, ic, new RectangleF(ix, r.Y + (r.Height - icone) / 2, icone, icone), cor);
            var rt = Rectangle.Round(new RectangleF(ix + icone + Tema.E(6), r.Y, r.Right - ix - icone - Tema.E(6), r.Height));
            TextRenderer.DrawText(g, texto, fonte, rt, cor, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        if (e.Button != MouseButtons.Left || LayoutFolha == null || Preset == null || Poster != null) return;
        if (Recortando)
        {
            if (BotaoRecorteEm(e.Location) == null) AplicarRecorte(); // clique duplo nos botões da barra não aplica
            return;
        }
        int i = CelulaEm(ParaMm(e.Location), soComFoto: true);
        if (i < 0) return;
        _acao = Acao.Nenhuma;
        // Como no Canva: duplo clique ajusta a foto na moldura (o recorte do Word fica no ⬚ e no menu da peça).
        IniciarAjusteNaMoldura(i);
    }

    // ---------------- Desenho ----------------

    /// <summary>Mostrar "Este tamanho não cabe" quando a grade não tem casas (desligado no modo livre).</summary>
    public bool AvisoNaoCabe { get; set; } = true;

    protected override void OnPaint(PaintEventArgs e)
    {
        // Avisa a janela quando a seleção mudou (a lista acende as fotos selecionadas).
        string sel = PaginaAtiva + ":" + string.Join(",", _selecao);
        if (sel != _ultimaSelecao)
        {
            _ultimaSelecao = sel;
            if (SelecaoMudou != null) BeginInvoke(() => SelecaoMudou?.Invoke());
        }
        var tema = Tema.Atual;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? tema.Fundo);
        using (var fundo = new SolidBrush(tema.FundoPreview))
        using (var path = Tema.Arredondado(new RectangleF(0, 0, Width - 1, Height - 1), 20))
            g.FillPath(fundo, path);
        if (Width < 50 || Height < 50) return;
        if (MensagemVazia != null)
        {
            TextRenderer.DrawText(g, MensagemVazia, Font, ClientRectangle, tema.TextoSecundario,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
            return;
        }
        if (Poster != null) { DesenharPoster(g, tema, Poster); return; }
        if (LayoutFolha == null || Preset == null) return;

        var papel = LayoutFolha.Papel;
        using (var clipFundo = Tema.Arredondado(new RectangleF(0, 0, Width - 1, Height - 1), 20))
            g.SetClip(clipFundo);

        // Todas as folhas que aparecem na tela (a tira rola); a ativa usa as peças "ao vivo" (edição).
        for (int p = 0; p < N; p++)
        {
            var (ep, oxp, oyp) = TransformacaoDaFolha(p);
            float alt = (float)(papel.AlturaMm * ep);
            if (oyp > Height || oyp + alt < 0) continue;
            bool ativa = p == (N > 1 ? PaginaAtiva : 0);
            var dados = ativa || DadosDaPagina == null ? (Pecas, CelulasAtuais, GiroDasPecas) : DadosDaPagina(p);
            DesenharFolha(g, tema, papel, ep, oxp, oyp, dados.Item1, dados.Item2, dados.Item3,
                ativa && _acao == Acao.Esticar ? _esticando : null, esticarCorta: _esticarCorta);
            if (N > 1)
            {
                // Número da folha no espaço de cima e a ativa contornada (como no Canva).
                float espaco = (float)(EspacoFolhasMm * ep);
                if (espaco >= 16)
                    TextRenderer.DrawText(g, $"Folha {p + 1}", Font, new Point((int)oxp, (int)(oyp - espaco / 2 - Font.Height / 2f)),
                        ativa ? tema.TextoDestaque : tema.TextoSecundario);
                if (ativa)
                    using (var borda = new Pen(Color.FromArgb(160, tema.Destaque), 2))
                        g.DrawRectangle(borda, oxp - 3, oyp - 3, (float)(papel.LarguraMm * ep) + 6, alt + 6);
            }
        }
        var (escala, ox, oy) = Transformacao();
        float lp = (float)(papel.LarguraMm * escala), ap = (float)(papel.AlturaMm * escala);

        if (Recortando && _recIndice >= Ocupadas) CancelarRecorte();
        if (!Recortando && _modo == ModoEdicao.Layout && _destinoFolha < 0) DesenharForaDoPapel(g, tema, papel);
        if (Recortando) DesenharRecorte(g, tema);
        else DesenharEdicao(g, tema);
        DesenharMolduraAlvo(g, tema);

        if (LayoutFolha.PorFolha == 0 && AvisoNaoCabe)
        {
            TextRenderer.DrawText(g, TextoNaoCabe ?? "Este tamanho não cabe na folha.", Font,
                new Rectangle((int)ox, (int)oy, (int)lp, (int)ap), TextoNaoCabe != null ? Color.FromArgb(71, 85, 105) : Color.FromArgb(185, 28, 28),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
        }
    }

    private void DesenharFolha(Graphics g, Paleta tema, Papel papel, float escala, float ox, float oy,
        IReadOnlyList<ItemImagem> pecas, IReadOnlyList<Retangulo> celulas, IReadOnlyList<double>? giros,
        IReadOnlyDictionary<int, int>? esticando = null, bool soPecas = false, bool esticarCorta = false)
    {
        float lp = (float)(papel.LarguraMm * escala), ap = (float)(papel.AlturaMm * escala);
        if (!soPecas)
        {
            using (var sombra = new SolidBrush(Color.FromArgb(tema.Escuro ? 120 : 45, 0, 0, 0)))
                g.FillRectangle(sombra, ox + 3, oy + 4, lp, ap);
            g.FillRectangle(Brushes.White, ox, oy, lp, ap); // o papel é branco nos dois temas
        }

        var estado = g.Save();
        g.TranslateTransform(ox, oy);
        g.ScaleTransform(escala, escala);
        // O que passa do papel não aparece (nem sai na impressão); a parte de fora da peça selecionada é
        // desenhada apagada depois (DesenharForaDoPapel).
        if (!soPecas) g.IntersectClip(new RectangleF(0, 0, (float)papel.LarguraMm, (float)papel.AlturaMm));

        // Faixa da borda onde nada é impresso (margem da impressora / margem de segurança).
        var area = LayoutFolha!.AreaUtil;
        if (!soPecas)
        using (var faixa = new Region(new RectangleF(0, 0, (float)papel.LarguraMm, (float)papel.AlturaMm)))
        using (var hachura = new HatchBrush(HatchStyle.BackwardDiagonal, Color.FromArgb(90, 150, 150, 160), Color.FromArgb(18, 150, 150, 160)))
        {
            faixa.Exclude(new RectangleF((float)area.X, (float)area.Y, (float)area.Largura, (float)area.Altura));
            g.FillRegion(hachura, faixa);
        }
        if (!soPecas && MarcasSilhouette is { } marcas) DesenharMarcasSilhouette(g, papel, marcas, escala);

        g.InterpolationMode = _zoom > 1.5f ? InterpolationMode.HighQualityBicubic : InterpolationMode.HighQualityBilinear;
        Renderizador.DesenharPagina(g, papel, celulas, Preset!, pecas,
            (item, rotacao, pos) =>
            {
                // Largura que a foto INTEIRA teria na tela: escolhe a versão reduzida certa (pinta bem mais rápido).
                double larguraFoto = EncaixeImagem.Girado(item.LarguraPx, item.AlturaPx, rotacao).Largura;
                double naTela = pos.Destino.Largura * escala * larguraFoto / Math.Max(1e-9, pos.Origem.Largura);
                return item.ObterPreview(rotacao, naTela);
            },
            larguraLinhaCorteMm: 1f / escala, linhasAteBorda: LinhasAteBorda, mostrarCelulasVazias: true,
            giros: giros, esticando: esticando, esticandoCorta: esticarCorta,
            fotoFixa: esticando != null && _secoIndice >= 0 ? FotoFixaDoCorteSeco : null);
        g.Restore(estado);
    }

    /// <summary>Etiqueta sempre inteira dentro da prévia (a peça pode estar saindo pela beirada).</summary>
    private Rectangle NaTela(Rectangle r)
    {
        int x = Math.Clamp(r.X, 6, Math.Max(6, Width - r.Width - 6));
        int y = Math.Clamp(r.Y, 6, Math.Max(6, Height - r.Height - 6));
        return r with { X = x, Y = y };
    }

    /// <summary>
    /// Como no Canva: a parte da peça selecionada (ou sendo levada) que passa do papel aparece apagada por cima do
    /// fundo, para a pessoa ver onde a peça está; o resto do que passa do papel não aparece.
    /// </summary>
    private void DesenharForaDoPapel(Graphics g, Paleta tema, Papel papel)
    {
        var indices = (_acao is Acao.Mover or Acao.Redimensionar or Acao.Girar or Acao.Esticar ? _grupo : [.. _selecao])
            .Where(i => i < Ocupadas).ToList();
        if (indices.Count == 0) return;
        var (e, ox, oy) = Transformacao();
        var folhaTela = new RectangleF(ox, oy, (float)(papel.LarguraMm * e), (float)(papel.AlturaMm * e));
        using var regiao = new Region();
        regiao.MakeEmpty();
        foreach (int i in indices)
        {
            using var path = new GraphicsPath();
            path.AddPolygon(CantosNaTela(i));
            regiao.Union(path);
        }
        regiao.Exclude(folhaTela);
        if (regiao.IsEmpty(g)) return;
        var estado = g.Save();
        g.SetClip(regiao, CombineMode.Intersect);
        DesenharFolha(g, tema, papel, e, ox, oy, Pecas, CelulasAtuais, GiroDasPecas,
            _acao == Acao.Esticar ? _esticando : null, soPecas: true, esticarCorta: _esticarCorta);
        using (var veu = new SolidBrush(Color.FromArgb(tema.Escuro ? 150 : 140, tema.FundoPreview)))
            g.FillRegion(veu, regiao);
        g.Restore(estado);
    }

    private void DesenharPoster(Graphics g, Paleta tema, VisaoPoster vp)
    {
        var (escala, ox, oy) = Transformacao();
        var (l, a) = TamanhoExibido!.Value;
        float lp = (float)(l * escala), ap = (float)(a * escala);
        using (var clipFundo = Tema.Arredondado(new RectangleF(0, 0, Width - 1, Height - 1), 20))
            g.SetClip(clipFundo);
        using (var sombra = new SolidBrush(Color.FromArgb(tema.Escuro ? 120 : 45, 0, 0, 0)))
            g.FillRectangle(sombra, ox + 3, oy + 4, lp, ap);
        g.FillRectangle(Brushes.White, ox, oy, lp, ap);

        var estado = g.Save();
        g.TranslateTransform(ox, oy);
        g.ScaleTransform(escala, escala);
        g.InterpolationMode = _zoom > 1.5f ? InterpolationMode.HighQualityBicubic : InterpolationMode.HighQualityBilinear;
        var img = vp.Item.ObterPreview(vp.Item.Rotacao);
        if (vp.VisaoGeral)
        {
            RenderizadorPoster.DesenharVisaoGeral(g, vp.Plano, vp.Folha, img, vp.Item.LarguraGirada, 1f / escala, tema.Destaque);
        }
        else
        {
            // Faixa onde a impressora não imprime (vai ser cortada ou ficar por baixo da vizinha).
            var area = vp.Plano.AreaImpressao;
            using (var faixa = new Region(new RectangleF(0, 0, (float)l, (float)a)))
            using (var hachura = new HatchBrush(HatchStyle.BackwardDiagonal, Color.FromArgb(90, 150, 150, 160), Color.FromArgb(18, 150, 150, 160)))
            {
                faixa.Exclude(new RectangleF((float)area.X, (float)area.Y, (float)area.Largura, (float)area.Altura));
                g.FillRegion(hachura, faixa);
            }
            // Na tela a linha fica um pouco mais grossa (1,5 px) para dar para ver; na impressão é 0,1 mm.
            RenderizadorPoster.DesenharFolha(g, vp.Plano, vp.Folha, img, vp.Item.LarguraGirada, 1.5f / escala, vp.Emendas);
        }
        g.Restore(estado);
    }

    private void DesenharEdicao(Graphics g, Paleta tema)
    {
        if (_modo != ModoEdicao.Layout) return;
        var celulas = CelulasAtuais;

        // Peças sendo levadas para outra folha: onde vão cair.
        if (_destinoFolha >= 0 && _fantasmas.Count > 0)
        {
            var (e, ox, oy) = TransformacaoDaFolha(_destinoFolha);
            using var preenche = new SolidBrush(Color.FromArgb(70, tema.Destaque));
            using var borda = new Pen(tema.Destaque, 2) { DashStyle = DashStyle.Dash };
            foreach (var c in _fantasmas)
            {
                var r = new RectangleF(ox + (float)c.X * e, oy + (float)c.Y * e, (float)c.Largura * e, (float)c.Altura * e);
                g.FillRectangle(preenche, r);
                g.DrawRectangle(borda, r.X, r.Y, r.Width, r.Height);
            }
            var envF = EdicaoPagina.Envolvente(_fantasmas);
            string textoF = $"Soltar na folha {_destinoFolha + 1}";
            var tamF = TextRenderer.MeasureText(textoF, Font);
            var etiquetaF = new Rectangle((int)(ox + (envF.X + envF.Largura / 2) * e - tamF.Width / 2f - 6), (int)(oy + envF.Y * e) - tamF.Height - 12,
                tamF.Width + 12, tamF.Height + 6);
            using (var fundo = new SolidBrush(tema.Destaque))
            using (var path = Tema.Arredondado(etiquetaF, 6))
                g.FillPath(fundo, path);
            TextRenderer.DrawText(g, textoF, Font, etiquetaF, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }

        using (var contorno = new Pen(Color.FromArgb(90, tema.Destaque), 1) { DashStyle = DashStyle.Dash })
        // Como no Canva: contorno grosso e bem visível na peça sob o mouse e mais ainda na selecionada.
        using (var sobMouse = new Pen(tema.Destaque, 2.5f) { LineJoin = LineJoin.Round })
        using (var selecionada = new Pen(tema.Destaque, 3) { LineJoin = LineJoin.Round })
        {
            var sobGrupo = _sobMouse >= 0 && _acao == Acao.Nenhuma ? ComGrupo(_sobMouse).ToHashSet() : [];
            for (int i = 0; i < Ocupadas; i++)
            {
                using var forma = ContornoNaTela(i); // segue cantos arredondados/forma e o giro
                g.DrawPath(_selecao.Contains(i) ? selecionada : sobGrupo.Contains(i) ? sobMouse : contorno, forma);
            }
        }

        // Levando para fora do papel: avisa que, soltando ali, a foto sai da folha.
        if (_acao == Acao.Mover && ForaDoPapel() is { Count: > 0 } fora)
        {
            var envFora = ParaTela(EdicaoPagina.Envolvente(fora.Select(Caixa).ToList()));
            string textoFora = fora.Count == _grupo.Count(i => i < Ocupadas)
                ? (fora.Count == 1 ? "Soltar aqui tira a foto da folha" : "Soltar aqui tira as fotos da folha")
                : $"{fora.Count} vão sair da folha";
            var tamFora = TextRenderer.MeasureText(textoFora, Font);
            var etiquetaFora = NaTela(new Rectangle((int)(envFora.X + envFora.Width / 2 - tamFora.Width / 2f - 8), (int)envFora.Y - tamFora.Height - 14, tamFora.Width + 16, tamFora.Height + 8));
            using (var fundo = new SolidBrush(tema.Perigo))
            using (var path = Tema.Arredondado(etiquetaFora, 6))
                g.FillPath(fundo, path);
            TextRenderer.DrawText(g, textoFora, Font, etiquetaFora, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        // Guias de alinhamento (só enquanto arrasta)
        if (_guias.Count > 0 && LayoutFolha != null)
        {
            var folha = ParaTela(new Retangulo(0, 0, LayoutFolha.Papel.LarguraMm, LayoutFolha.Papel.AlturaMm));
            var (e, ox, oy) = Transformacao();
            using var caneta = new Pen(CorGuia, 1.5f);
            foreach (var gu in _guias)
            {
                if (gu.Vertical)
                {
                    float x = ox + (float)gu.Posicao * e;
                    g.DrawLine(caneta, x, folha.Top, x, folha.Bottom);
                }
                else
                {
                    float y = oy + (float)gu.Posicao * e;
                    g.DrawLine(caneta, folha.Left, y, folha.Right, y);
                }
            }
        }

        // Espaços iguais (setinhas rosa com a medida no meio)
        if (_espacos.Count > 0)
        {
            var (e, ox, oy) = Transformacao();
            using var caneta = new Pen(CorGuia, 1.5f);
            foreach (var esp in _espacos)
            {
                PointF a, b;
                if (esp.Horizontal) { a = new PointF(ox + (float)esp.Inicio * e, oy + (float)esp.Linha * e); b = new PointF(ox + (float)esp.Fim * e, a.Y); }
                else { a = new PointF(ox + (float)esp.Linha * e, oy + (float)esp.Inicio * e); b = new PointF(a.X, oy + (float)esp.Fim * e); }
                g.DrawLine(caneta, a, b);
                // Tracinhos nas pontas.
                if (esp.Horizontal) { g.DrawLine(caneta, a.X, a.Y - 5, a.X, a.Y + 5); g.DrawLine(caneta, b.X, b.Y - 5, b.X, b.Y + 5); }
                else { g.DrawLine(caneta, a.X - 5, a.Y, a.X + 5, a.Y); g.DrawLine(caneta, b.X - 5, b.Y, b.X + 5, b.Y); }
                string txt = Medidas.FormatarCm(esp.Tamanho) + " cm";
                var tamTxt = TextRenderer.MeasureText(txt, Font);
                var meio = new PointF((a.X + b.X) / 2, (a.Y + b.Y) / 2);
                var pilula = new Rectangle((int)(meio.X - tamTxt.Width / 2f - 6), (int)(meio.Y - tamTxt.Height / 2f - 2), tamTxt.Width + 12, tamTxt.Height + 4);
                using (var fundo = new SolidBrush(CorGuia))
                using (var path = Tema.Arredondado(pilula, pilula.Height / 2f))
                    g.FillPath(fundo, path);
                TextRenderer.DrawText(g, txt, Font, pilula, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        }

        // Laço de seleção
        if (_acao == Acao.Laco)
        {
            var l = ParaTela(RetanguloLaco());
            using var preenche = new SolidBrush(Color.FromArgb(40, tema.Destaque));
            using var borda = new Pen(tema.Destaque, 1) { DashStyle = DashStyle.Dash };
            g.FillRectangle(preenche, l);
            g.DrawRectangle(borda, l.X, l.Y, l.Width, l.Height);
        }

        if (EnvolventeSelecao() is not Retangulo env) return;
        var sel = ParaTela(env);
        bool girada = _selecao.Count == 1 && Giro(_selecao.Min) != 0;
        if (_selecao.Count > 1 || girada)
            using (var grupo = new Pen(tema.Destaque, 2))
                g.DrawRectangle(grupo, sel.X - 3, sel.Y - 3, sel.Width + 6, sel.Height + 6);

        // Alça ↻ para girar (uma peça selecionada): bolinha branca com sombra, como no Canva.
        if (PosicaoAlcaGiro() is PointF ag)
        {
            var circulo = new RectangleF(ag.X - 12, ag.Y - 12, 24, 24);
            using (var caminho = new GraphicsPath()) { caminho.AddEllipse(circulo); DesenharAlcaBranca(g, caminho); }
            Icones.Desenhar(g, "⟳", RectangleF.Inflate(circulo, -5, -5), Color.FromArgb(40, 44, 52), 2f);
        }

        // Travada: no lugar das alças, um cadeado no canto (como no Canva).
        if (SelecaoBloqueada)
        {
            var cadeado = new RectangleF(sel.Right - 12, sel.Top - 12, 24, 24);
            using (var caminho = new GraphicsPath()) { caminho.AddEllipse(cadeado); DesenharAlcaBranca(g, caminho); }
            Icones.Desenhar(g, "🔒", RectangleF.Inflate(cadeado, -5, -5), Color.FromArgb(40, 44, 52), 1.8f);
            DesenharBarra(g, tema);
            return;
        }

        // Alças: bolinhas brancas nos cantos e pílulas brancas nos lados, com sombra (aparecem em qualquer foto).
        foreach (var (_, p) in Cantos(sel))
            using (var caminho = new GraphicsPath())
            {
                caminho.AddEllipse(p.X - 7, p.Y - 7, 14, 14);
                DesenharAlcaBranca(g, caminho);
            }
        // Alças dos lados (esticar/deformar).
        if (PodeEsticar)
            foreach (var (lado, p) in Lados(sel))
            {
                bool deitada = lado is Bordas.Cima or Bordas.Baixo;
                float w = deitada ? 22 : 8, h = deitada ? 8 : 22;
                using var barra = Tema.Arredondado(new RectangleF(p.X - w / 2, p.Y - h / 2, w, h), 4);
                DesenharAlcaBranca(g, barra);
            }

        DesenharBarra(g, tema);
        // Etiqueta: tamanho em cm (uma peça) ou quantas estão selecionadas — só enquanto mexe (como no Canva);
        // parada, a barra flutuante fica no lugar dela e as medidas estão no painel Posição.
        if (_acao is not (Acao.Mover or Acao.Redimensionar or Acao.Esticar or Acao.Girar)) return;
        // Como no Canva, a etiqueta anda junto com o mouse: posição ao mover, medida ao redimensionar, ângulo ao girar.
        string texto;
        if (_acao == Acao.Girar) texto = $"{_giroAtual:0}°";
        else if (_acao == Acao.Mover)
            texto = $"X {Medidas.FormatarCm(env.X)}  ·  Y {Medidas.FormatarCm(env.Y)} cm";
        else if (_selecao.Count == 1)
        {
            var c = celulas[_selecao.Min];
            texto = Medidas.FormatarTamanhoCm(c.Largura, c.Altura);
        }
        else texto = $"{_selecao.Count} peças  ·  {Medidas.FormatarTamanhoCm(env.Largura, env.Altura)}";
        var tam = TextRenderer.MeasureText(texto, Font);
        var etiqueta = NaTela(new Rectangle(_mouseAgora.X + 18, _mouseAgora.Y + 20, tam.Width + 12, tam.Height + 6));
        using (var fundo = new SolidBrush(tema.Destaque))
        using (var path = Tema.Arredondado(etiqueta, 6))
            g.FillPath(fundo, path);
        TextRenderer.DrawText(g, texto, Font, etiqueta, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }

    // ---------------- Barra flutuante em cima da seleção (como no Canva) ----------------

    /// <summary>Botão da barra: ícone (ver <see cref="Icones"/>), identificador e dica.</summary>
    public sealed record BotaoBarra(string Icone, string Id, string Dica);

    /// <summary>Quais botões a barra mostra para a seleção atual (quem decide é a MainForm). Null = sem barra.</summary>
    public Func<IReadOnlyList<BotaoBarra>>? BotoesDaBarra { get; set; }
    /// <summary>Clicou num botão da barra: id e ponto (na prévia) logo abaixo dele, para abrir menus.</summary>
    public event Action<string, Point>? BarraClicada;

    private int _botaoSob = -1;
    private readonly ToolTip _dicaBarra = new();

    private (RectangleF Barra, List<(RectangleF R, BotaoBarra B)> Botoes)? LayoutBarra()
    {
        if (_modo != ModoEdicao.Layout || Recortando || Poster != null || _acao != Acao.Nenhuma || _selecao.Count == 0
            || BotoesDaBarra == null || EnvolventeSelecao() is not Retangulo env) return null;
        var botoes = BotoesDaBarra();
        if (botoes.Count == 0) return null;
        var sel = ParaTela(env);
        float lado = Tema.E(34), folga = Tema.E(5);
        float w = botoes.Count * lado + 2 * folga, h = lado + 2 * folga;
        float x = Math.Clamp(sel.X + sel.Width / 2 - w / 2, 4, Math.Max(4, Width - w - 4));
        float y = sel.Top - h - Tema.E(12);
        if (y < 4) y = sel.Bottom + DistanciaAlcaGiro + Tema.E(18); // sem espaço em cima: embaixo da alça ↻
        var lista = botoes.Select((b, k) => (new RectangleF(x + folga + k * lado, y + folga, lado, lado), b)).ToList();
        return (new RectangleF(x, y, w, h), lista);
    }

    private (RectangleF R, BotaoBarra B)? BotaoBarraEm(Point px)
    {
        if (LayoutBarra() is not { } lb) return null;
        foreach (var b in lb.Botoes) if (b.R.Contains(px)) return b;
        return null;
    }

    /// <summary>Atualiza o botão sob o mouse (realce e dica). True = o mouse está num botão da barra.</summary>
    private bool AtualizarBotaoSob(Point px)
    {
        int sob = -1;
        string? dica = null;
        if (LayoutBarra() is { } lb)
            for (int k = 0; k < lb.Botoes.Count; k++)
                if (lb.Botoes[k].R.Contains(px)) { sob = k; dica = lb.Botoes[k].B.Dica; }
        if (sob != _botaoSob)
        {
            _botaoSob = sob;
            Invalidate();
            if (dica != null) _dicaBarra.Show(dica, this, px.X + 12, px.Y + 22, 2500); else _dicaBarra.Hide(this);
        }
        return sob >= 0;
    }

    private void DesenharBarra(Graphics g, Paleta tema)
    {
        if (LayoutBarra() is not { } lb) return;
        var (barra, botoes) = lb;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float raio = Tema.E(10);
        using (var sombra = new SolidBrush(Color.FromArgb(tema.Escuro ? 110 : 40, 0, 0, 0)))
        using (var formaSombra = Tema.Arredondado(new RectangleF(barra.X + 1, barra.Y + 3, barra.Width, barra.Height), raio))
            g.FillPath(sombra, formaSombra);
        using (var fundo = new SolidBrush(tema.Superficie))
        using (var borda = new Pen(tema.Borda))
        using (var forma = Tema.Arredondado(barra, raio))
        {
            g.FillPath(fundo, forma);
            g.DrawPath(borda, forma);
        }
        for (int k = 0; k < botoes.Count; k++)
        {
            var (r, b) = botoes[k];
            if (k == _botaoSob)
                using (var hover = new SolidBrush(tema.SuperficieHover))
                using (var forma = Tema.Arredondado(RectangleF.Inflate(r, -2, -2), Tema.E(8)))
                    g.FillPath(hover, forma);
            float icone = Tema.E(18);
            Icones.Desenhar(g, b.Icone, new RectangleF(r.X + (r.Width - icone) / 2, r.Y + (r.Height - icone) / 2, icone, icone),
                b.Id == "excluir" && k == _botaoSob ? Color.FromArgb(220, 38, 38) : tema.Texto);
        }
    }
}
