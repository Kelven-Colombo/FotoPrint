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
/// Mostra a folha atual, desenhada pelo mesmo código da impressão.
/// Mouse como nos editores (Canva): Ctrl + rodinha = zoom; rodinha = rolar (sem zoom, troca de folha);
/// Shift + rodinha = rolar para o lado; botão do meio = arrastar a visão.
/// No modo Layout: clique seleciona, Ctrl + clique soma/tira da seleção, arrastar no fundo faz um laço,
/// alças nos cantos redimensionam, setas empurram. As peças nunca se sobrepõem nem saem da área útil.
/// </summary>
sealed class PreviewPagina : Control
{
    private const float ZoomMaximo = 8f;
    private const int TamanhoAlca = 9;
    /// <summary>Distância (na tela) em que a peça "gruda" numa guia.</summary>
    private const float LimiarGuiaPx = 5f;
    private static readonly Color CorGuia = Color.FromArgb(236, 72, 153);
    private List<Guia> _guias = [];

    public LayoutPagina? LayoutFolha { get; set; }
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

    /// <summary>Peças selecionadas no modo "Editar a página" (índices nesta folha).</summary>
    public IReadOnlyList<int> Selecionadas => [.. _selecao];
    public event Action? ZoomMudou;

    private ModoEdicao _modo;
    private float _zoom = 1f;
    private PointF _pan;
    private readonly SortedSet<int> _selecao = [];

    // Arraste em andamento
    private enum Acao { Nenhuma, Pan, Foto, Mover, Redimensionar, Laco, Girar, RecorteAlca, RecorteMover }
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

    public PreviewPagina()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
               | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        TabStop = true;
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

    public void LimparSelecao()
    {
        _selecao.Clear();
        Invalidate();
    }

    public int QuantidadeSelecionada => _selecao.Count;

    /// <summary>Alinha/distribui as peças selecionadas. False se ficariam sobrepostas (nada muda).</summary>
    public bool AlinharSelecao(Alinhamento modo)
    {
        if (_modo != ModoEdicao.Layout || LayoutFolha == null || _selecao.Count == 0) return true;
        IniciarGrupo(Acao.Nenhuma);
        var resultado = EdicaoPagina.Alinhar(_grupoInicial, modo, LayoutFolha.AreaUtil, LayoutFolha.Papel, _fixos);
        if (resultado != null) AplicarGrupo(resultado);
        EdicaoConcluida?.Invoke();
        Focus();
        return resultado != null;
    }

    private IReadOnlyList<Retangulo> CelulasAtuais => Celulas ?? LayoutFolha?.Celulas ?? [];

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

    // ---------------- Zoom e conversão tela ↔ mm ----------------

    private (float Escala, float Ox, float Oy) Transformacao()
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
        var mm = ParaMm(pt);
        _zoom = zoom;
        if (_zoom <= 1.001f)
        {
            _zoom = 1f;
            _pan = PointF.Empty;
        }
        else
        {
            _pan = PointF.Empty;
            var (e, ox, oy) = Transformacao();
            _pan = new PointF(pt.X - (ox + mm.X * e), pt.Y - (oy + mm.Y * e));
            LimitarPan();
        }
        Invalidate();
        ZoomMudou?.Invoke();
    }

    private void LimitarPan()
    {
        if (TamanhoExibido is not var (l, a)) return;
        var (e, _, _) = Transformacao();
        float lp = (float)(l * e), ap = (float)(a * e);
        float maxX = Math.Max(0, (lp - Width) / 2 + 60), maxY = Math.Max(0, (ap - Height) / 2 + 60);
        _pan = new PointF(Math.Clamp(_pan.X, -maxX, maxX), Math.Clamp(_pan.Y, -maxY, maxY));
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
        if (_zoom > 1f)
        {
            float passo = e.Delta * 0.6f;
            _pan = ModifierKeys.HasFlag(Keys.Shift) ? new PointF(_pan.X + passo, _pan.Y) : new PointF(_pan.X, _pan.Y + passo);
            LimitarPan();
            Invalidate();
            return;
        }
        RolarPagina?.Invoke(e.Delta < 0 ? 1 : -1);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        if (LayoutFolha == null || Preset == null) return;
        _ultimoPx = e.Location;
        var mm = ParaMm(e.Location);
        _inicioMm = _ultimoMm = mm;

        if (e.Button == MouseButtons.Middle) { _acao = Acao.Pan; return; }
        if (Recortando)
        {
            if (e.Button != MouseButtons.Left) return;
            _recLados = AlcaRecorteEm(e.Location);
            _recSelInicial = _recSel;
            if (_recLados != LadosRecorte.Nenhum) _acao = Acao.RecorteAlca;
            else if (Dentro(_recSel, mm)) _acao = Acao.RecorteMover;
            else if (!Dentro(_recFoto, mm)) AplicarRecorte(); // clicou fora da foto: termina, como no Word
            return;
        }
        if (e.Button == MouseButtons.Right)
        {
            // Botão direito numa foto: menu Girar / Duplicar / Remover (em qualquer modo, menos no pôster).
            int i = Poster == null ? CelulaEm(mm, soComFoto: true) : -1;
            if (i < 0) return;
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
            // Alça ↻ (uma peça selecionada): girar livremente, como no Word/Canva.
            if (_selecao.Count == 1 && !ctrl && NaAlcaGiro(e.Location))
            {
                _indiceGiro = _selecao.Min;
                _molduraGiro = CelulasAtuais[_indiceGiro];
                _giroInicial = _giroAtual = Giro(_indiceGiro);
                _anguloInicial = AnguloAte(_molduraGiro, mm);
                _acao = Acao.Girar;
                EdicaoIniciada?.Invoke();
                return;
            }
            if (_selecao.Count > 0 && !ctrl && AlcaEm(e.Location) is Canto canto)
            {
                _canto = canto;
                IniciarGrupo(Acao.Redimensionar);
                return;
            }
            int i = CelulaEm(mm, soComFoto: false);
            if (i >= 0)
            {
                if (ctrl)
                {
                    if (!_selecao.Remove(i)) _selecao.Add(i);
                    Invalidate();
                    if (!_selecao.Contains(i)) return; // tirou da seleção: não arrasta
                }
                else if (!_selecao.Contains(i))
                {
                    _selecao.Clear();
                    _selecao.Add(i);
                }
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
        if (_zoom > 1f) _acao = Acao.Pan;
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
        if (LayoutFolha == null || Preset == null) return;
        var mm = ParaMm(e.Location);

        switch (_acao)
        {
            case Acao.Pan:
                _pan = new PointF(_pan.X + e.X - _ultimoPx.X, _pan.Y + e.Y - _ultimoPx.Y);
                LimitarPan();
                Invalidate();
                break;

            case Acao.Foto when _indiceFoto < Pecas.Count:
                var item = Pecas[_indiceFoto];
                // Peça girada na folha: o arraste vira o movimento "dentro" da peça (gira o arraste ao contrário).
                double rad = Giro(_indiceFoto) * Math.PI / 180;
                double mx = mm.X - _ultimoMm.X, my = mm.Y - _ultimoMm.Y;
                double ax = mx * Math.Cos(rad) + my * Math.Sin(rad);
                double ay = -mx * Math.Sin(rad) + my * Math.Cos(rad);
                (item.DeslocX, item.DeslocY) = EncaixeImagem.DeslocarComRotacao(item.LarguraPx, item.AlturaPx,
                    CelulasAtuais[_indiceFoto], Preset.Encaixe, Preset.GirarImagemAuto, item.Rotacao,
                    item.DeslocX, item.DeslocY, ax, ay);
                Invalidate();
                break;

            case Acao.Mover:
            {
                double dx = mm.X - _inicioMm.X, dy = mm.Y - _inicioMm.Y;
                var area = LayoutFolha.AreaUtil;
                // Guias "imã" (como no Canva). Segurando Alt, move livre.
                if (!ModifierKeys.HasFlag(Keys.Alt))
                {
                    var (escala, _, _) = Transformacao();
                    var envolvente = EdicaoPagina.Mover(EdicaoPagina.Envolvente(_grupoInicial), dx, dy, area);
                    var (gx, gy, _) = Guias.Alinhar(envolvente, _fixos, area, LayoutFolha.Papel, LimiarGuiaPx / escala);
                    dx = envolvente.X + gx - EdicaoPagina.Envolvente(_grupoInicial).X;
                    dy = envolvente.Y + gy - EdicaoPagina.Envolvente(_grupoInicial).Y;
                }
                var novos = EdicaoPagina.MoverGrupoSemSobrepor(_grupoInicial, _grupoUltimo, dx, dy, area, _fixos);
                // Guias que valem na posição final (depois de encostar em outra peça, pode ter mudado).
                _guias = ModifierKeys.HasFlag(Keys.Alt) ? []
                    : Guias.Alinhar(EdicaoPagina.Envolvente(novos), _fixos, area, LayoutFolha.Papel, 0.02).Linhas;
                AplicarGrupo(novos);
                break;
            }

            case Acao.Redimensionar:
                var desejado = EdicaoPagina.RedimensionarGrupo(_grupoInicial, _canto, mm.X, mm.Y, LayoutFolha.AreaUtil);
                AplicarGrupo(EdicaoPagina.SemSobrepor(_grupoUltimo, desejado, _fixos));
                break;

            case Acao.Laco:
                Invalidate();
                break;

            case Acao.RecorteAlca:
            {
                // Shift num canto: mantém a proporção do recorte.
                double prop = ModifierKeys.HasFlag(Keys.Shift) ? _recSelInicial.Largura / _recSelInicial.Altura : 0;
                _recSel = Core.Recorte.ArrastarAlca(_recSelInicial, _recFoto, _recLados,
                    mm.X - _inicioMm.X, mm.Y - _inicioMm.Y, minimo: 2, prop);
                Invalidate();
                break;
            }

            case Acao.RecorteMover:
                _recSel = Core.Recorte.Mover(_recSelInicial, _recFoto, mm.X - _inicioMm.X, mm.Y - _inicioMm.Y);
                Invalidate();
                break;

            case Acao.Girar:
            {
                double giro = _giroInicial + AnguloAte(_molduraGiro, mm) - _anguloInicial;
                giro = ((giro % 360) + 360) % 360;
                if (ModifierKeys.HasFlag(Keys.Shift)) giro = Math.Round(giro / 15) * 15;      // Shift: de 15 em 15°
                else
                {
                    double perto45 = Math.Round(giro / 45) * 45;                              // "imã" em 0, 45, 90...
                    if (Math.Abs(giro - perto45) < 3) giro = perto45;
                }
                giro %= 360;
                _giroAtual = giro;
                // Nunca recusa: se girada não couber, diminui só o necessário e fica dentro da margem.
                var moldura = EdicaoPagina.CaberGirado(_molduraGiro, giro, LayoutFolha.AreaUtil);
                GiroAlterado?.Invoke(_indiceGiro, giro, moldura);
                break;
            }

            default:
                AtualizarCursor(e.Location, mm);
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
    private static double AnguloAte(Retangulo moldura, PointF mm)
    {
        double cx = moldura.X + moldura.Largura / 2, cy = moldura.Y + moldura.Altura / 2;
        return Math.Atan2(mm.Y - cy, mm.X - cx) * 180 / Math.PI;
    }

    /// <summary>Onde fica a alça ↻ na tela (embaixo da peça selecionada), ou null.</summary>
    private PointF? PosicaoAlcaGiro()
    {
        if (_modo != ModoEdicao.Layout || _selecao.Count != 1 || _selecao.Min >= Ocupadas) return null;
        var caixa = ParaTela(Caixa(_selecao.Min));
        return new PointF(caixa.X + caixa.Width / 2, caixa.Bottom + DistanciaAlcaGiro);
    }

    private bool NaAlcaGiro(Point px) =>
        PosicaoAlcaGiro() is PointF p && Math.Abs(px.X - p.X) <= 12 && Math.Abs(px.Y - p.Y) <= 12;

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        switch (_acao)
        {
            case Acao.Laco:
                var laco = RetanguloLaco();
                if (laco.Largura > 0.5 || laco.Altura > 0.5)
                {
                    for (int i = 0; i < Ocupadas; i++)
                        if (EdicaoPagina.Sobrepoe(laco, Caixa(i))) _selecao.Add(i);
                }
                Invalidate();
                break;
            case Acao.Foto:
            case Acao.Mover:
            case Acao.Redimensionar:
            case Acao.Girar:
                EdicaoConcluida?.Invoke();
                break;
        }
        _acao = Acao.Nenhuma;
        _indiceFoto = -1;
        if (_guias.Count > 0) { _guias = []; Invalidate(); }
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

        // Setas: empurrinho de 0,5 mm (com Shift, 5 mm) nas peças selecionadas.
        double passo = e.Shift ? 5 : 0.5;
        (double dx, double dy) = e.KeyCode switch
        {
            Keys.Left => (-passo, 0d),
            Keys.Right => (passo, 0d),
            Keys.Up => (0d, -passo),
            Keys.Down => (0d, passo),
            _ => (0d, 0d),
        };
        if ((dx == 0 && dy == 0) || _selecao.Count == 0) return;
        IniciarGrupo(Acao.Nenhuma);
        AplicarGrupo(EdicaoPagina.MoverGrupoSemSobrepor(_grupoInicial, _grupoInicial, dx, dy, LayoutFolha.AreaUtil, _fixos));
        EdicaoConcluida?.Invoke();
        e.Handled = true;
    }

    // ---------------- Ajudantes ----------------

    private void AtualizarCursor(Point px, PointF mm)
    {
        if (Recortando)
        {
            Cursor = AlcaRecorteEm(px) switch
            {
                LadosRecorte.Esquerda or LadosRecorte.Direita => Cursors.SizeWE,
                LadosRecorte.Topo or LadosRecorte.Base => Cursors.SizeNS,
                LadosRecorte.Esquerda | LadosRecorte.Topo or LadosRecorte.Direita | LadosRecorte.Base => Cursors.SizeNWSE,
                LadosRecorte.Nenhum => Dentro(_recSel, mm) ? Cursors.SizeAll : Cursors.Default,
                _ => Cursors.SizeNESW,
            };
            return;
        }
        Cursor = _modo switch
        {
            ModoEdicao.Layout when NaAlcaGiro(px) => Cursors.Hand,
            ModoEdicao.Layout when _selecao.Count > 0 && AlcaEm(px) is Canto c =>
                c is Canto.SuperiorEsquerdo or Canto.InferiorDireito ? Cursors.SizeNWSE : Cursors.SizeNESW,
            ModoEdicao.Layout when CelulaEm(mm, false) >= 0 => Cursors.SizeAll,
            ModoEdicao.Layout => Cursors.Cross,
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

    /// <summary>Retângulo (em mm) que envolve a seleção (peças já giradas): é nele que ficam as alças.</summary>
    private Retangulo? EnvolventeSelecao()
    {
        var sel = _selecao.Where(i => i < CelulasAtuais.Count).Select(Caixa).ToList();
        return sel.Count == 0 ? null : EdicaoPagina.Envolvente(sel);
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
    /// <summary>A foto INTEIRA na folha (mm), do jeito que aparece (já girada): o que fica de fora aparece apagado.</summary>
    private Retangulo _recFoto;
    /// <summary>O recorte na folha (mm).</summary>
    private Retangulo _recSel, _recSelInicial;
    private int _recRotacao;
    private LadosRecorte _recLados;

    /// <summary>Modo de recorte ligado numa peça (duplo clique ou "Recortar" no menu).</summary>
    public bool Recortando => _recIndice >= 0;

    /// <summary>
    /// Recorte confirmado: índice da peça, recorte (fração da foto sem o giro escolhido), retângulo do recorte na
    /// folha (mm) e o giro escolhido que mantém a foto como estava na tela.
    /// </summary>
    public event Action<int, Retangulo, Retangulo, int>? RecorteAplicado;

    private static bool Dentro(Retangulo r, PointF mm) => mm.X >= r.X && mm.X <= r.Direita && mm.Y >= r.Y && mm.Y <= r.Inferior;

    public void IniciarRecorte(int i)
    {
        if (Poster != null || Preset == null || i < 0 || i >= Ocupadas) return;
        var item = Pecas[i];
        var (pos, rot) = EncaixeImagem.CalcularComRotacao(item.LarguraPx, item.AlturaPx, CelulasAtuais[i], Preset.Encaixe,
            Preset.GirarImagemAuto, item.Rotacao, item.DeslocX, item.DeslocY);
        if (pos.Origem.Largura <= 0 || pos.Destino.Largura <= 0) return;
        double s = pos.Destino.Largura / pos.Origem.Largura; // mm por pixel da foto
        var (lt, at) = EncaixeImagem.Girado(item.LarguraTotalPx, item.AlturaTotalPx, rot);
        var rc = Core.Recorte.Girar(item.Recorte ?? Core.Recorte.Inteira, rot);
        // Canto da foto já recortada na folha; daí, onde ficaria a foto inteira.
        double x0 = pos.Destino.X - pos.Origem.X * s, y0 = pos.Destino.Y - pos.Origem.Y * s;
        _recFoto = new Retangulo(x0 - rc.X * lt * s, y0 - rc.Y * at * s, lt * s, at * s);
        _recSel = pos.Destino; // o que aparece hoje na peça
        _recRotacao = rot;
        _recIndice = i;
        _acao = Acao.Nenhuma;
        _selecao.Clear();
        Focus();
        Invalidate();
    }

    public void CancelarRecorte()
    {
        if (_recIndice < 0) return;
        _recIndice = -1;
        if (_acao is Acao.RecorteAlca or Acao.RecorteMover) _acao = Acao.Nenhuma;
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
        // Recortar pode trocar o "deitada/em pé" da foto, e o giro automático mudaria: compensa no giro escolhido
        // para a foto continuar como estava na tela.
        var (_, _, pl, pa) = Core.Recorte.EmPixels(recorte, item.LarguraTotalPx, item.AlturaTotalPx);
        int auto = EncaixeImagem.RotacaoTotal(pl, pa, CelulasAtuais[i], Preset.GirarImagemAuto, 0);
        int rotUsuario = EncaixeImagem.Normalizar(_recRotacao - auto);
        RecorteAplicado?.Invoke(i, recorte, _recSel, rotUsuario);
    }

    /// <summary>Alça do recorte sob o ponto (na tela): canto = dois lados.</summary>
    private LadosRecorte AlcaRecorteEm(Point px)
    {
        if (!Recortando) return LadosRecorte.Nenhum;
        foreach (var (lados, p) in AlcasRecorte(ParaTela(_recSel)))
            if (Math.Abs(px.X - p.X) <= 9 && Math.Abs(px.Y - p.Y) <= 9) return lados;
        return LadosRecorte.Nenhum;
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
        var estado = g.Save();
        g.InterpolationMode = InterpolationMode.HighQualityBilinear;
        // Tira a peça como está (fundo de papel) e mostra a foto inteira apagada, com o recorte aceso por cima.
        g.FillRectangle(Brushes.White, RectangleF.Union(foto, ParaTela(CelulasAtuais[_recIndice])));
        using (var apagada = new System.Drawing.Imaging.ImageAttributes())
        {
            apagada.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix { Matrix33 = 0.35f });
            g.DrawImage(img, Rectangle.Round(foto), 0, 0, img.Width, img.Height, GraphicsUnit.Pixel, apagada);
        }
        g.SetClip(sel);
        g.DrawImage(img, foto);
        g.Restore(estado);

        using (var bordaFoto = new Pen(Color.FromArgb(140, 0, 0, 0), 1))
            g.DrawRectangle(bordaFoto, foto.X, foto.Y, foto.Width, foto.Height);
        using (var linha = new Pen(tema.Destaque, 1.5f))
            g.DrawRectangle(linha, sel.X, sel.Y, sel.Width, sel.Height);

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

        // Etiqueta: medida do recorte e como terminar.
        string texto = $"{Medidas.FormatarTamanhoCm(_recSel.Largura, _recSel.Altura)}  ·  Enter aplica, Esc cancela";
        var tam = TextRenderer.MeasureText(texto, Font);
        var etiqueta = new Rectangle((int)(sel.X + sel.Width / 2 - tam.Width / 2 - 6), (int)Math.Min(sel.Top, foto.Top) - tam.Height - 14,
            tam.Width + 12, tam.Height + 6);
        if (etiqueta.Top < 4) etiqueta.Y = (int)Math.Max(sel.Bottom, foto.Bottom) + 10;
        etiqueta.X = Math.Clamp(etiqueta.X, 4, Math.Max(4, Width - etiqueta.Width - 4));
        using (var fundo = new SolidBrush(tema.Destaque))
        using (var path = Tema.Arredondado(etiqueta, 6))
            g.FillPath(fundo, path);
        TextRenderer.DrawText(g, texto, Font, etiqueta, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        if (e.Button != MouseButtons.Left || LayoutFolha == null || Preset == null || Poster != null) return;
        if (Recortando) { AplicarRecorte(); return; }
        int i = CelulaEm(ParaMm(e.Location), soComFoto: true);
        if (i < 0) return;
        _acao = Acao.Nenhuma;
        IniciarRecorte(i);
    }

    // ---------------- Desenho ----------------

    /// <summary>Mostrar "Este tamanho não cabe" quando a grade não tem casas (desligado no modo livre).</summary>
    public bool AvisoNaoCabe { get; set; } = true;

    protected override void OnPaint(PaintEventArgs e)
    {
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
        var (escala, ox, oy) = Transformacao();
        float lp = (float)(papel.LarguraMm * escala), ap = (float)(papel.AlturaMm * escala);

        using (var clipFundo = Tema.Arredondado(new RectangleF(0, 0, Width - 1, Height - 1), 20))
            g.SetClip(clipFundo);

        using (var sombra = new SolidBrush(Color.FromArgb(tema.Escuro ? 120 : 45, 0, 0, 0)))
            g.FillRectangle(sombra, ox + 3, oy + 4, lp, ap);
        g.FillRectangle(Brushes.White, ox, oy, lp, ap); // o papel é branco nos dois temas

        var estado = g.Save();
        g.TranslateTransform(ox, oy);
        g.ScaleTransform(escala, escala);

        // Faixa da borda onde nada é impresso (margem da impressora / margem de segurança).
        var area = LayoutFolha.AreaUtil;
        using (var faixa = new Region(new RectangleF(0, 0, (float)papel.LarguraMm, (float)papel.AlturaMm)))
        using (var hachura = new HatchBrush(HatchStyle.BackwardDiagonal, Color.FromArgb(90, 150, 150, 160), Color.FromArgb(18, 150, 150, 160)))
        {
            faixa.Exclude(new RectangleF((float)area.X, (float)area.Y, (float)area.Largura, (float)area.Altura));
            g.FillRegion(hachura, faixa);
        }

        g.InterpolationMode = _zoom > 1.5f ? InterpolationMode.HighQualityBicubic : InterpolationMode.HighQualityBilinear;
        Renderizador.DesenharPagina(g, papel, CelulasAtuais, Preset, Pecas,
            (item, rotacao, pos) =>
            {
                // Largura que a foto INTEIRA teria na tela: escolhe a versão reduzida certa (pinta bem mais rápido).
                double larguraFoto = EncaixeImagem.Girado(item.LarguraPx, item.AlturaPx, rotacao).Largura;
                double naTela = pos.Destino.Largura * escala * larguraFoto / Math.Max(1e-9, pos.Origem.Largura);
                return item.ObterPreview(rotacao, naTela);
            },
            larguraLinhaCorteMm: 1f / escala, linhasAteBorda: LinhasAteBorda, mostrarCelulasVazias: true,
            giros: GiroDasPecas);
        g.Restore(estado);

        if (Recortando && _recIndice >= Ocupadas) CancelarRecorte();
        if (Recortando) DesenharRecorte(g, tema);
        else DesenharEdicao(g, tema);

        if (LayoutFolha.PorFolha == 0 && AvisoNaoCabe)
        {
            TextRenderer.DrawText(g, TextoNaoCabe ?? "Este tamanho não cabe na folha.", Font,
                new Rectangle((int)ox, (int)oy, (int)lp, (int)ap), TextoNaoCabe != null ? Color.FromArgb(71, 85, 105) : Color.FromArgb(185, 28, 28),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
        }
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

        using (var contorno = new Pen(Color.FromArgb(150, tema.Destaque), 1) { DashStyle = DashStyle.Dash })
        using (var selecionada = new Pen(tema.Destaque, 2))
            for (int i = 0; i < Ocupadas; i++)
                g.DrawPolygon(_selecao.Contains(i) ? selecionada : contorno, CantosNaTela(i)); // contorno girado junto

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
            using (var grupo = new Pen(tema.Destaque, 1) { DashStyle = DashStyle.Dot })
                g.DrawRectangle(grupo, sel.X - 3, sel.Y - 3, sel.Width + 6, sel.Height + 6);

        // Alça ↻ para girar (uma peça selecionada)
        if (PosicaoAlcaGiro() is PointF ag)
        {
            using (var haste = new Pen(tema.Destaque, 1.5f))
                g.DrawLine(haste, ag.X, sel.Bottom, ag.X, ag.Y - 10);
            var circulo = new RectangleF(ag.X - 10, ag.Y - 10, 20, 20);
            using (var fundoAlca = new SolidBrush(Color.White)) g.FillEllipse(fundoAlca, circulo);
            using (var bordaAlca = new Pen(tema.Destaque, 1.5f)) g.DrawEllipse(bordaAlca, circulo);
            using var fonteAlca = new Font(Font.FontFamily, 10f, FontStyle.Bold);
            TextRenderer.DrawText(g, "↻", fonteAlca, Rectangle.Round(circulo), tema.Destaque,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        using (var preenchimento = new SolidBrush(Color.White))
        using (var borda = new Pen(tema.Destaque, 1.5f))
            foreach (var (_, p) in Cantos(sel))
            {
                var alca = new RectangleF(p.X - TamanhoAlca / 2f, p.Y - TamanhoAlca / 2f, TamanhoAlca, TamanhoAlca);
                g.FillRectangle(preenchimento, alca);
                g.DrawRectangle(borda, alca.X, alca.Y, alca.Width, alca.Height);
            }

        // Etiqueta: tamanho em cm (uma peça) ou quantas estão selecionadas.
        string texto;
        if (_selecao.Count == 1)
        {
            var c = celulas[_selecao.Min];
            double giroSel = _acao == Acao.Girar ? _giroAtual : Giro(_selecao.Min);
            texto = Medidas.FormatarTamanhoCm(c.Largura, c.Altura) + (giroSel != 0 ? $"  ·  {giroSel:0}°" : "");
        }
        else texto = $"{_selecao.Count} peças  ·  {Medidas.FormatarTamanhoCm(env.Largura, env.Altura)}";
        var tam = TextRenderer.MeasureText(texto, Font);
        // Etiqueta em cima da peça (embaixo fica a alça ↻); se não couber em cima, vai para baixo da alça.
        var etiqueta = new Rectangle((int)(sel.X + sel.Width / 2 - tam.Width / 2 - 6), (int)sel.Top - tam.Height - 14, tam.Width + 12, tam.Height + 6);
        if (etiqueta.Top < 4) etiqueta.Y = (int)sel.Bottom + DistanciaAlcaGiro + 16;
        using (var fundo = new SolidBrush(tema.Destaque))
        using (var path = Tema.Arredondado(etiqueta, 6))
            g.FillPath(fundo, path);
        TextRenderer.DrawText(g, texto, Font, etiqueta, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }
}
