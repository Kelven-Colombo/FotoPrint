using System.Drawing.Drawing2D;
using FotoPrint.Core;

namespace FotoPrint.App;

sealed partial class PreviewPagina
{
    // ---------------- Zoom e conversão tela ↔ mm ----------------

    /// <summary>Altura de uma folha + o espaço até a próxima (mm).</summary>
    private double PassoFolhaMm => (TamanhoExibido?.A ?? 297) + EspacoEntreFolhas;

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
        var (baseEsc, folga, topo, base_, cobreZoom, reservaZoom) = EscalaBase();
        float esc = Math.Max(0.01f, baseEsc * _zoom);
        float lp = (float)(l * esc), ap = (float)(a * esc);
        float oy = topo + (Height - topo - base_ - ap) / 2;
        if (cobreZoom && _zoom <= 1.001f) oy = Math.Max(TemControlesDeFolha ? topo : folga / 2f, Math.Min(oy, Height - reservaZoom - ap));
        return (esc, (Width - lp) / 2 + _pan.X, oy + _pan.Y);
    }

    /// <summary>Escala da folha inteira na tela (zoom 1) e as folgas em volta dela.</summary>
    private (float Escala, int Folga, int Topo, int Base, bool CobreZoom, int ReservaZoom) EscalaBase()
    {
        var (l, a) = TamanhoExibido ?? (210, 297);
        int folga = Tema.E(24);
        // Em cima, o número da folha e os botões dela; embaixo da última, "Adicionar página".
        int topo = TemControlesDeFolha ? Tema.E(40) : folga, base_ = TemControlesDeFolha ? Tema.E(50) : folga;
        // Espaço embaixo para a barrinha de zoom (fica no canto inferior direito).
        int reservaZoom = Tema.E(72);
        int larguraZoom = LarguraFlutuantes > 0 ? LarguraFlutuantes : Tema.E(206);
        // As barrinhas de baixo cobririam o "Adicionar página"? Ele fica acima delas.
        if (TemControlesDeFolha && (Width - Tema.E(210)) / 2 < larguraZoom) base_ = reservaZoom = Tema.E(114);
        float baseEsc = (float)Math.Min((Width - 2 * folga) / l, (Height - topo - base_) / a);
        // A folha chegaria no canto da barrinha de zoom (folha deitada, pôster)? Então deixa a faixa de baixo livre.
        bool cobreZoom = (Width - l * baseEsc) / 2 < larguraZoom;
        if (cobreZoom) baseEsc = Math.Min(baseEsc, (float)((Height - topo - reservaZoom) / a));
        return (Math.Max(0.01f, baseEsc), folga, topo, base_, cobreZoom, reservaZoom);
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
}
