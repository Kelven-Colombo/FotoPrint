using System.Drawing.Drawing2D;
using FotoPrint.Core;

namespace FotoPrint.App;

/// <summary>
/// Página inicial (hub), como a do Canva/Word: aparece ao abrir uma janela vazia. Atalhos para começar (adicionar fotos,
/// folha em branco, abrir projeto, pôster, recorte), modelos (de fábrica e da pessoa), projetos recentes e os tamanhos
/// prontos. Tudo desenhado aqui (um controle só, com rolagem própria), nas cores do <see cref="Tema"/>.
/// </summary>
sealed class PaginaInicial : Control
{
    // ---------- O que a janela faz em cada clique ----------
    public event Action? AdicionarFotos, FolhaEmBranco, AbrirProjeto, FrenteVerso, Poster, Recorte, NovoModelo;
    public event Action<Modelo>? AbrirModelo, ExcluirModelo;
    public event Action<string>? AbrirRecente, TirarRecente;
    public event Action<Preset>? EscolherPreset;
    public event Action<string[]>? Soltou;
    public event Action<bool>? MostrarAoAbrirMudou;

    /// <summary>Quantas peças cabem por folha em cada tamanho (miniatura do chip).</summary>
    public Func<Preset, LayoutPagina?>? LayoutDoPreset { get; set; }
    public string Versao { get; set; } = "";
    public bool MostrarAoAbrir { get; set; } = true;

    private List<Modelo> _modelos = [];
    private List<Preset> _presets = [];
    private List<string> _recentes = [];

    private enum Tipo { Acao, Modelo, NovoModelo, Recente, Preset, Chave }
    private sealed record Alvo(Tipo Tipo, RectangleF R, object? Dado, string? Dica);
    private sealed record Titulo(string Icone, string Texto, string? Sub, float Y);
    private sealed record Acao(string Icone, string Texto, string Sub, int Cor, Action Fazer);

    private readonly List<Alvo> _alvos = [];
    private readonly List<Titulo> _titulos = [];
    private readonly List<(string Texto, float Y)> _categorias = [];
    private float _altura, _x0, _largura;
    private int _rolagem;
    private Alvo? _sobre;
    private readonly Transicao _entrada, _realce, _descida; // cartões chegando; cartão sob o mouse; rolagem
    private Alvo? _realcado;
    private TelaPronta? _luz, _pronta;
    private (Size, Color) _luzDe;
    private bool _soltando;
    private RectangleF _rodape;
    private readonly ToolTip _dica = new() { InitialDelay = 500 };

    // Figurinhas (lidas em segundo plano: o projeto pode estar num drive lento).
    private readonly Dictionary<string, Bitmap?> _figurinhas = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _lendo = new(StringComparer.OrdinalIgnoreCase);

    // Barra de rolagem (fina, arrastável).
    private bool _arrastandoBarra;
    private int _barraY0, _rolagem0;

    public PaginaInicial()
    {
        _entrada = new Transicao(this, 1, () => { if (_entrada!.Valor >= 1) SoltarPronta(); Invalidate(); }) { Constante = true };
        _realce = new Transicao(this, 0, () => { if (_realcado != null) RedesenharAlvo(_realcado); });
        _descida = new Transicao(this, 0, () => { _rolagem = Math.Clamp((int)_descida!.Valor, 0, MaxRolagem); Invalidate(); });
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
               | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        AllowDrop = true;
        TabStop = true;
    }

    public void Atualizar(IEnumerable<Modelo> modelos, IEnumerable<Preset> presets, IEnumerable<string> recentes)
    {
        _modelos = [.. modelos];
        _presets = [.. presets];
        _recentes = [.. recentes.Where(File.Exists).Take(8)];
        // Figurinhas de arquivos que mudaram são lidas de novo.
        foreach (var k in _figurinhas.Keys.ToList()) { _figurinhas[k]?.Dispose(); _figurinhas.Remove(k); }
        Montar();
        Invalidate();
    }

    // ---------------- Montagem (posições em coordenadas do conteúdo) ----------------

    private static float E(float px) => Tema.E(px);

    private Acao[] Acoes() =>
    [
        new("🖼", "Adicionar fotos", "Fotos, PDFs ou uma pasta", 0, () => AdicionarFotos?.Invoke()),
        new("🗋", "Folha em branco", "Monte a folha do seu jeito", 0, () => FolhaEmBranco?.Invoke()),
        new("⇋", "Frente e verso", "Cartões com verso", 1, () => FrenteVerso?.Invoke()),
        new("⊞", "Pôster", "Uma foto em várias folhas", 2, () => Poster?.Invoke()),
        new("✂", "Recorte", "Adesivos para a Silhouette", 3, () => Recorte?.Invoke()),
        new("📂", "Abrir projeto", "Um trabalho salvo", -1, () => AbrirProjeto?.Invoke()),
    ];

    private void Montar()
    {
        _alvos.Clear();
        _titulos.Clear();
        _categorias.Clear();
        _largura = Math.Min(Math.Max(E(320), Width - E(72)), E(1200));
        _x0 = (Width - _largura) / 2f;
        float y = E(34);
        y += E(26) + E(46) + E(22); // saudação + título

        // Ações: 6 numa linha (3 + 3 em tela estreita).
        var acoes = Acoes();
        int colunas = _largura >= E(1080) ? 6 : _largura >= E(560) ? 3 : 2;
        float gap = E(14), lt = (_largura - gap * (colunas - 1)) / colunas, at = E(132);
        for (int i = 0; i < acoes.Length; i++)
        {
            int c = i % colunas, l = i / colunas;
            _alvos.Add(new Alvo(Tipo.Acao, new RectangleF(_x0 + c * (lt + gap), y + l * (at + gap), lt, at), acoes[i], null));
        }
        y += ((acoes.Length + colunas - 1) / colunas) * (at + gap) - gap;
        y += E(16) + E(22) + E(34); // dica de soltar arquivos

        // Modelos.
        _titulos.Add(new Titulo("✦", "Modelos", "Folhas prontas: é só arrastar as fotos para as molduras", y));
        y += E(44);
        float lm = E(156), am = Altura(lm), gm = E(16);
        int porLinha = Math.Max(1, (int)((_largura + gm) / (lm + gm)));
        var cartoes = _modelos.Select(m => (Tipo.Modelo, (object?)m)).Append((Tipo.NovoModelo, null)).ToList();
        for (int i = 0; i < cartoes.Count; i++)
        {
            int c = i % porLinha, l = i / porLinha;
            var (tipo, dado) = cartoes[i];
            _alvos.Add(new Alvo(tipo, new RectangleF(_x0 + c * (lm + gm), y + l * (am + gm), lm, am), dado,
                tipo == Tipo.NovoModelo ? "Monte a folha (molduras vazias, fotos, tamanhos) e salve em Arquivo → Salvar como modelo"
                : dado is Modelo { DeFabrica: false } ? "Clique para usar. Botão direito: excluir." : "Clique para usar este modelo"));
        }
        y += ((cartoes.Count + porLinha - 1) / porLinha) * (am + gm) - gm + E(40);

        // Recentes.
        if (_recentes.Count > 0)
        {
            _titulos.Add(new Titulo("🕘", "Abertos recentemente", null, y));
            y += E(44);
            int cr = _largura >= E(1000) ? 3 : _largura >= E(640) ? 2 : 1;
            float gr = E(12), lr = (_largura - gr * (cr - 1)) / cr, ar = E(84);
            for (int i = 0; i < _recentes.Count; i++)
            {
                int c = i % cr, l = i / cr;
                _alvos.Add(new Alvo(Tipo.Recente, new RectangleF(_x0 + c * (lr + gr), y + l * (ar + gr), lr, ar), _recentes[i], _recentes[i]));
            }
            y += ((_recentes.Count + cr - 1) / cr) * (ar + gr) - gr + E(40);
        }

        // Tamanhos prontos, por categoria.
        if (_presets.Count > 0)
        {
            _titulos.Add(new Titulo("📐", "Tamanhos prontos", "Escolha o tamanho e depois adicione as fotos", y));
            y += E(44);
            float lc = E(196), ac = E(66), gc = E(10);
            int pl = Math.Max(1, (int)((_largura + gc) / (lc + gc)));
            lc = (_largura - gc * (pl - 1)) / pl;
            foreach (var grupo in _presets.GroupBy(p => p.Categoria))
            {
                _categorias.Add((grupo.Key, y));
                y += E(28);
                var lista = grupo.ToList();
                for (int i = 0; i < lista.Count; i++)
                {
                    int c = i % pl, l = i / pl;
                    _alvos.Add(new Alvo(Tipo.Preset, new RectangleF(_x0 + c * (lc + gc), y + l * (ac + gc), lc, ac), lista[i],
                        lista[i].UsarAreaUtil ? "Ocupa a folha toda" : $"{Medidas.FormatarCm(lista[i].LarguraMm)} × {Medidas.FormatarCm(lista[i].AlturaMm)} cm"));
                }
                y += ((lista.Count + pl - 1) / pl) * (ac + gc) - gc + E(18);
            }
            y += E(22);
        }

        // Rodapé: versão e a chave "mostrar ao abrir".
        _rodape = new RectangleF(_x0, y, _largura, E(44));
        var tam = TextRenderer.MeasureText("Mostrar esta página ao abrir", Tema.Fonte(9.5f));
        _alvos.Add(new Alvo(Tipo.Chave, new RectangleF(_x0 + _largura - tam.Width - E(52), y + E(10), tam.Width + E(52), E(26)), null,
            "Desligado: as janelas abrem direto na folha (o 🏠 do alto volta para cá)"));
        y += E(44) + E(24);
        _altura = y;
        _rolagem = Math.Clamp(_rolagem, 0, MaxRolagem);
    }

    private static float Altura(float largura) => E(12) + (largura - E(24)) * 297f / 210f + E(10) + E(20) + E(18) + E(14);
    private int MaxRolagem => (int)Math.Max(0, _altura - Height);

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (Width > 0) Montar();
    }

    // ---------------- Desenho ----------------

    protected override void OnPaint(PaintEventArgs e)
    {
        if (_entrada.Valor < 1) PintarEntrada(e.Graphics);
        else PintarPagina(e.Graphics, e.ClipRectangle);
    }

    private void PintarPagina(Graphics g, Rectangle onde)
    {
        var p = Tema.Atual;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        PintarFundo(g, p, onde);

        g.TranslateTransform(0, -_rolagem);
        float y = E(34);
        int hora = DateTime.Now.Hour;
        string ola = hora < 12 ? "Bom dia!" : hora < 18 ? "Boa tarde!" : "Boa noite!";
        Texto(g, ola, Tema.Fonte(11), p.TextoSecundario, new RectangleF(_x0, y, _largura, E(26)));
        y += E(26);
        Texto(g, "O que vamos imprimir hoje?", Tema.Fonte(22, FontStyle.Bold), p.Texto, new RectangleF(_x0 - E(2), y, _largura, E(46)));

        var visivel = new RectangleF(onde.X, _rolagem + onde.Y, onde.Width, onde.Height);
        foreach (var a in _alvos)
        {
            if (!RectangleF.Inflate(a.R, E(16), E(16)).IntersectsWith(visivel)) continue;
            bool sobre = a == _sobre;
            switch (a.Tipo)
            {
                case Tipo.Acao: PintarAcao(g, p, a, a == _realcado ? _realce.Valor : 0); break;
                case Tipo.Modelo: PintarModelo(g, p, a, sobre); break;
                case Tipo.NovoModelo: PintarNovoModelo(g, p, a, sobre); break;
                case Tipo.Recente: PintarRecente(g, p, a, sobre); break;
                case Tipo.Preset: PintarPreset(g, p, a, sobre); break;
                case Tipo.Chave: PintarChave(g, p, a, sobre); break;
            }
        }

        // Dica de soltar arquivos, logo abaixo das ações.
        var ultimaAcao = _alvos.Last(x => x.Tipo == Tipo.Acao).R;
        var rd = new RectangleF(_x0, ultimaAcao.Bottom + E(16), _largura, E(22));
        Icones.Desenhar(g, "⭳", new RectangleF(rd.X, rd.Y + E(2), E(18), E(18)), p.TextoSecundario, E(1.6f));
        Texto(g, "Dica: solte fotos, PDFs ou pastas em qualquer lugar desta tela para começar.", Tema.Fonte(9.5f), p.TextoSecundario,
            new RectangleF(rd.X + E(26), rd.Y, rd.Width - E(26), rd.Height));

        foreach (var t in _titulos)
        {
            Icones.Desenhar(g, t.Icone, new RectangleF(_x0, t.Y + E(5), E(22), E(22)), p.TextoDestaque, E(1.8f));
            var fonte = Tema.Fonte(14, FontStyle.Bold);
            var tam = TextRenderer.MeasureText(g, t.Texto, fonte);
            Texto(g, t.Texto, fonte, p.Texto, new RectangleF(_x0 + E(32), t.Y, tam.Width + E(4), E(32)));
            if (t.Sub != null)
                Texto(g, t.Sub, Tema.Fonte(9.5f), p.TextoSecundario, new RectangleF(_x0 + E(40) + tam.Width, t.Y + E(2), _largura - tam.Width - E(40), E(30)));
        }
        foreach (var (texto, cy) in _categorias)
            Texto(g, texto, Tema.Fonte(9.5f, FontStyle.Bold), p.TextoSecundario, new RectangleF(_x0 + E(2), cy, _largura, E(24)));

        Texto(g, $"FotoPrint {Versao} · MC Serviços", Tema.Fonte(9), p.Desligado, new RectangleF(_rodape.X, _rodape.Y + E(10), _largura / 2, E(26)));
        g.ResetTransform();

        PintarBarra(g, p);
        if (_soltando) PintarSoltar(g, p);
    }

    private const int TempoEntrada = 530;

    /// <summary>A página acabou de aparecer: os cartões chegam.</summary>
    public void Entrar() { SoltarPronta(); _entrada.Pular(0); _entrada.Ir(1, TempoEntrada); }

    private void RedesenharAlvo(Alvo a) =>
        Invalidate(Rectangle.Round(RectangleF.Inflate(new RectangleF(a.R.X, a.R.Y - _rolagem, a.R.Width, a.R.Height), E(16), E(16))));

    /// <summary>O fundo com a luz é pintado uma vez só e guardado: animar não custa refazer os degradês.</summary>
    private void PintarFundo(Graphics g, Paleta p, Rectangle onde)
    {
        if (_luz == null || _luzDe != (Size, p.Fundo))
        {
            _luz?.Dispose();
            _luz = new TelaPronta(g, Size);
            _luzDe = (Size, p.Fundo);
            var gl = _luz.Graphics;
            gl.SmoothingMode = SmoothingMode.AntiAlias;
            gl.Clear(p.Fundo);
            PintarLuz(gl, p);
        }
        _luz.Copiar(g, onde, onde.Location);
    }

    /// <summary>
    /// Os cartões chegam um atrás do outro. A página é desenhada uma vez só, numa imagem; cada quadro apenas move e
    /// clareia os pedaços dela (leve até em PC fraco).
    /// </summary>
    private void PintarEntrada(Graphics g)
    {
        if (_pronta == null || _pronta.Tamanho != Size)
        {
            SoltarPronta();
            _pronta = new TelaPronta(g, Size);
            PintarPagina(_pronta.Graphics, ClientRectangle);
        }
        _pronta.Copiar(g, ClientRectangle, Point.Empty);
        int ordem = 0;
        foreach (var a in _alvos.Where(a => a.Tipo is Tipo.Acao or Tipo.Modelo or Tipo.NovoModelo))
        {
            float chegou = Animacao.Suave((_entrada.Valor * TempoEntrada - Math.Min(ordem++, 9) * 30) / 260);
            if (chegou >= 1) continue;
            var r = Rectangle.Round(RectangleF.Inflate(new RectangleF(a.R.X, a.R.Y - _rolagem, a.R.Width, a.R.Height), E(6), E(6)));
            r.Intersect(ClientRectangle);
            if (r.IsEmpty) continue;
            _luz!.Copiar(g, r, r.Location);
            _pronta.Copiar(g, r, new Point(r.X, r.Y + (int)(E(18) * (1 - chegou))), chegou);
        }
    }

    private void SoltarPronta() { _pronta?.Dispose(); _pronta = null; }

    /// <summary>Escondida, não guarda o fundo na memória.</summary>
    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (!Visible) { _luz?.Dispose(); _luz = null; SoltarPronta(); }
    }

    private void PararDescida() { if (_descida.Alvo != _descida.Valor) _descida.Pular(_rolagem); }

    /// <summary>Luz de fundo do padrão visual: brilho suave da marca no alto à direita e ciano embaixo à esquerda.</summary>
    private void PintarLuz(Graphics g, Paleta p)
    {
        void Mancha(float cx, float cy, float rx, float ry, Color cor)
        {
            using var path = new GraphicsPath();
            path.AddEllipse(cx - rx, cy - ry, rx * 2, ry * 2);
            using var b = new PathGradientBrush(path) { CenterColor = cor, SurroundColors = [Color.FromArgb(0, cor)] };
            g.FillPath(b, path);
        }
        Mancha(Width * 0.86f, -E(120), E(820), E(460), Color.FromArgb(p.Escuro ? 62 : 40, 0x36, 0x68, 0xD6));
        Mancha(-E(80), Height + E(40), E(640), E(420), Color.FromArgb(p.Escuro ? 22 : 24, 0x4C, 0xC9, 0xF0));
    }

    private static void Sombra(Graphics g, Paleta p, RectangleF r, float raio, float forca)
    {
        for (int i = 1; i <= 4; i++)
        {
            var s = RectangleF.Inflate(r, i * 1.2f, i * 1.2f);
            s.Offset(0, E(3) + i);
            using var path = Tema.Arredondado(s, raio + i);
            using var b = new SolidBrush(Color.FromArgb((int)((p.Escuro ? 34 : 9) * forca / i), 10, 20, 50));
            g.FillPath(b, path);
        }
    }

    private void PintarAcao(Graphics g, Paleta p, Alvo a, float sobre)
    {
        var acao = (Acao)a.Dado!;
        var r = a.R;
        r.Offset(0, -E(4) * sobre);
        float raio = E(20);
        var cores = acao.Cor < 0 ? Tema.Neutra : Tema.Areas[acao.Cor];
        Sombra(g, p, r, raio, 1 + 1.2f * sobre);
        Tema.Cheio(g, r, raio, cores);
        if (sobre > 0)
            using (var pen = new Pen(Color.FromArgb((int)(120 * sobre), 255, 255, 255), E(1.5f)))
            using (var path = Tema.Arredondado(RectangleF.Inflate(r, -1, -1), raio))
                g.DrawPath(pen, path);

        // Ícone num círculo colorido.
        var circulo = new RectangleF(r.X + E(18), r.Y + E(18), E(46), E(46));
        using (var b = new SolidBrush(Color.FromArgb(48, 255, 255, 255))) g.FillEllipse(b, circulo);
        Icones.Desenhar(g, acao.Icone, RectangleF.Inflate(circulo, -E(12), -E(12)), Color.White, E(1.9f));
        // Seta discreta no canto (mais forte sob o mouse).
        var corSeta = Color.FromArgb((int)(150 + 105 * sobre), 255, 255, 255);
        Icones.Desenhar(g, "➜", new RectangleF(r.Right - E(36) + E(4) * sobre, r.Y + E(20), E(18), E(18)), corSeta, E(1.8f));

        Texto(g, acao.Texto, Tema.Fonte(12, FontStyle.Bold), Color.White, new RectangleF(r.X + E(18), r.Bottom - E(58), r.Width - E(26), E(26)));
        Texto(g, acao.Sub, Tema.Fonte(9.5f), Color.White, new RectangleF(r.X + E(18), r.Bottom - E(33), r.Width - E(26), E(22)));
    }

    private void PintarModelo(Graphics g, Paleta p, Alvo a, bool sobre)
    {
        var m = (Modelo)a.Dado!;
        var r = a.R;
        float raio = E(18);
        if (sobre) Sombra(g, p, r, raio, 1.6f);
        Tema.DesenharBloco(g, r, raio, sobre ? Tema.Misturar(p.Superficie, p.SuperficieHover, 0.35f) : p.Superficie, sobre ? p.ContornoHover : p.BordaCartao, sobre ? E(2) : 1);
        var folha = new RectangleF(r.X + E(12), r.Y + E(12), r.Width - E(24), (r.Width - E(24)) * 297f / 210f);
        PintarFolha(g, p, folha, Figurinha(m.Arquivo, (int)folha.Width));
        if (m.DeFabrica)
        {
            var etiqueta = "FotoPrint";
            var f = Tema.Fonte(7.5f, FontStyle.Bold);
            var tam = TextRenderer.MeasureText(etiqueta, f);
            var re = new RectangleF(folha.X + E(6), folha.Bottom - E(26), tam.Width + E(10), E(20));
            using (var path = Tema.Arredondado(re, re.Height / 2)) using (var b = new SolidBrush(p.Principal)) g.FillPath(b, path);
            Texto(g, etiqueta, f, Color.White, re, centro: true);
        }
        if (sobre)
        {
            // Como no Canva: botão "Usar" aparece por cima da figurinha.
            var rb = new RectangleF(folha.X + E(14), folha.Y + folha.Height / 2 - E(18), folha.Width - E(28), E(36));
            Sombra(g, p, rb, rb.Height / 2, 1.4f);
            Tema.DesenharBloco(g, rb, rb.Height / 2, p.Principal, Color.Empty, faceBase: p.PrincipalBase, luz: Color.FromArgb(46, 255, 255, 255));
            Texto(g, "Usar modelo", Tema.Fonte(10, FontStyle.Bold), Color.White, rb, centro: true);
        }
        Texto(g, m.Nome, Tema.Fonte(10.5f, FontStyle.Bold), p.Texto, new RectangleF(r.X + E(12), folha.Bottom + E(9), r.Width - E(20), E(22)));
        Texto(g, m.Descricao, Tema.Fonte(8.5f), p.TextoSecundario, new RectangleF(r.X + E(12), folha.Bottom + E(30), r.Width - E(20), E(20)));
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Bitmap, Bitmap> _reduzidas = [];

    private static void PintarFolha(Graphics g, Paleta p, RectangleF folha, Bitmap? fig)
    {
        Sombra(g, p, folha, E(3), 0.7f);
        g.FillRectangle(Brushes.White, folha);
        if (fig != null)
        {
            // Reduzir com qualidade é o que mais pesa nesta tela: faz uma vez e guarda junto da figurinha.
            var tam = Size.Round(folha.Size);
            if (!_reduzidas.TryGetValue(fig, out var pronta) || pronta.Size != tam)
            {
                pronta = new Bitmap(tam.Width, tam.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                using (var gr = Graphics.FromImage(pronta))
                {
                    gr.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    gr.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    gr.DrawImage(fig, 0, 0, tam.Width, tam.Height);
                }
                _reduzidas.AddOrUpdate(fig, pronta);
            }
            g.DrawImage(pronta, new Rectangle(Point.Round(folha.Location), tam));
        }
        using var pen = new Pen(p.Escuro ? Color.FromArgb(40, 0, 0, 0) : Color.FromArgb(0xDD, 0xE2, 0xEA));
        g.DrawRectangle(pen, folha.X, folha.Y, folha.Width, folha.Height);
    }

    private void PintarNovoModelo(Graphics g, Paleta p, Alvo a, bool sobre)
    {
        var r = RectangleF.Inflate(a.R, -1, -1);
        using (var path = Tema.Arredondado(r, E(18)))
        {
            if (sobre) using (var b = new SolidBrush(Color.FromArgb(p.Escuro ? 40 : 120, p.LigadoFundo))) g.FillPath(b, path);
            using var pen = new Pen(sobre ? p.Foco : p.Borda, E(1.5f)) { DashStyle = DashStyle.Dash };
            g.DrawPath(pen, path);
        }
        var c = new RectangleF(r.X + r.Width / 2 - E(26), r.Y + r.Height / 2 - E(54), E(52), E(52));
        using (var b = new SolidBrush(p.Escuro ? p.CartaoInterno : p.LigadoFundo)) g.FillEllipse(b, c);
        Icones.Desenhar(g, "+", RectangleF.Inflate(c, -E(14), -E(14)), p.TextoDestaque, E(2.2f));
        Texto(g, "Criar um modelo", Tema.Fonte(10.5f, FontStyle.Bold), p.Texto, new RectangleF(r.X + E(8), c.Bottom + E(12), r.Width - E(16), E(22)), centro: true);
        Texto(g, "Monte a folha e use\nArquivo → Salvar como modelo", Tema.Fonte(8.5f), p.TextoSecundario,
            new RectangleF(r.X + E(8), c.Bottom + E(36), r.Width - E(16), E(64)), centro: true, quebra: true);
    }

    private void PintarRecente(Graphics g, Paleta p, Alvo a, bool sobre)
    {
        var arquivo = (string)a.Dado!;
        var r = a.R;
        float raio = E(16);
        if (sobre) Sombra(g, p, r, raio, 1.3f);
        Tema.DesenharBloco(g, r, raio, sobre ? Tema.Misturar(p.Superficie, p.SuperficieHover, 0.35f) : p.Superficie, sobre ? p.ContornoHover : p.BordaCartao, sobre ? E(2) : 1);
        float af = r.Height - E(20), lf = af * 210f / 297f;
        var folha = new RectangleF(r.X + E(14), r.Y + E(10), lf, af);
        var fig = Figurinha(arquivo, (int)(lf * 2));
        PintarFolha(g, p, folha, fig);
        if (fig == null) Icones.Desenhar(g, "📄", RectangleF.Inflate(folha, -E(8), -E(14)), Color.FromArgb(0x98, 0xA1, 0xB0), E(1.4f));
        float tx = folha.Right + E(14), tl = r.Right - tx - E(12);
        Texto(g, Path.GetFileNameWithoutExtension(arquivo), Tema.Fonte(10.5f, FontStyle.Bold), p.Texto, new RectangleF(tx, r.Y + E(12), tl, E(22)));
        Texto(g, Path.GetDirectoryName(arquivo) ?? "", Tema.Fonte(8.5f), p.TextoSecundario, new RectangleF(tx, r.Y + E(34), tl, E(20)));
        string quando = "";
        try { quando = Quando(File.GetLastWriteTime(arquivo)); } catch { }
        Texto(g, quando, Tema.Fonte(8.5f), p.Desligado, new RectangleF(tx, r.Y + E(54), tl, E(20)));
    }

    private static string Quando(DateTime t)
    {
        var hoje = DateTime.Today;
        if (t.Date == hoje) return $"Hoje, {t:HH:mm}";
        if (t.Date == hoje.AddDays(-1)) return $"Ontem, {t:HH:mm}";
        if ((hoje - t.Date).TotalDays < 7) return $"Há {(int)(hoje - t.Date).TotalDays} dias";
        return t.ToString("dd/MM/yyyy");
    }

    private void PintarPreset(Graphics g, Paleta p, Alvo a, bool sobre)
    {
        var preset = (Preset)a.Dado!;
        var r = a.R;
        float raio = E(14);
        Tema.DesenharBloco(g, r, raio, sobre ? Tema.Misturar(p.Superficie, p.SuperficieHover, 0.5f) : p.Superficie, sobre ? p.ContornoHover : p.BordaCartao, sobre ? E(2) : 1);
        // Miniatura da folha com as peças que cabem.
        var layout = LayoutDoPreset?.Invoke(preset);
        float af = r.Height - E(18), lf = af * 210f / 297f;
        var folha = new RectangleF(r.X + E(12), r.Y + E(9), lf, af);
        if (layout != null && layout.Papel.LarguraMm > layout.Papel.AlturaMm) (folha.Width, folha.Height) = (af, lf);
        using (var b = new SolidBrush(p.Escuro ? Color.FromArgb(0xE8, 0xEB, 0xF0) : Color.White)) g.FillRectangle(b, folha);
        using (var pen = new Pen(p.Escuro ? Color.FromArgb(0x50, 0x5A, 0x6A) : Color.FromArgb(0xD5, 0xDA, 0xE2))) g.DrawRectangle(pen, folha.X, folha.Y, folha.Width, folha.Height);
        int n = 0;
        if (layout != null)
        {
            n = layout.PorFolha;
            float k = folha.Width / (float)layout.Papel.LarguraMm;
            using var b = new SolidBrush(sobre ? p.MiniPecaLigada : p.MiniPeca);
            foreach (var c in layout.Celulas)
            {
                var rc = new RectangleF(folha.X + (float)c.X * k, folha.Y + (float)c.Y * k, Math.Max(1, (float)c.Largura * k - 0.6f), Math.Max(1, (float)c.Altura * k - 0.6f));
                if (preset.Formato == Formato.Circulo) g.FillEllipse(b, rc); else g.FillRectangle(b, rc);
            }
        }
        float tx = folha.Right + E(14), tl = r.Right - tx - E(10);
        Texto(g, preset.Nome, Tema.Fonte(10.5f, FontStyle.Bold), p.Texto, new RectangleF(tx, r.Y + E(12), tl, E(22)));
        string sub = preset.UsarAreaUtil ? "folha inteira" : n == 1 ? "1 por folha" : n > 0 ? $"{n} por folha" : "não cabe";
        Texto(g, sub, Tema.Fonte(8.5f), p.TextoSecundario, new RectangleF(tx, r.Y + E(34), tl, E(20)));
    }

    private void PintarChave(Graphics g, Paleta p, Alvo a, bool sobre)
    {
        var r = a.R;
        var trilho = new RectangleF(r.X, r.Y + (r.Height - E(18)) / 2, E(34), E(18));
        using (var path = Tema.Arredondado(trilho, trilho.Height / 2))
        using (var b = new SolidBrush(MostrarAoAbrir ? p.ChaveLigada : p.TrilhoDesligado))
            g.FillPath(b, path);
        float d = trilho.Height - E(6);
        var bola = new RectangleF(MostrarAoAbrir ? trilho.Right - d - E(3) : trilho.X + E(3), trilho.Y + E(3), d, d);
        using (var b = new SolidBrush(MostrarAoAbrir ? p.ChaveBola : Color.White)) g.FillEllipse(b, bola);
        Texto(g, "Mostrar esta página ao abrir", Tema.Fonte(9.5f), sobre ? p.Texto : p.TextoSecundario,
            new RectangleF(trilho.Right + E(10), r.Y, r.Width - trilho.Width - E(10), r.Height));
    }

    private void PintarBarra(Graphics g, Paleta p)
    {
        if (MaxRolagem <= 0) return;
        var rb = RetanguloBarra();
        using var path = Tema.Arredondado(rb, rb.Width / 2);
        using var b = new SolidBrush(Color.FromArgb(_arrastandoBarra ? 160 : 90, p.TextoSecundario));
        g.FillPath(b, path);
    }

    private RectangleF RetanguloBarra()
    {
        float alturaBarra = Math.Max(E(40), Height * (float)Height / _altura);
        float y = (Height - alturaBarra) * _rolagem / Math.Max(1, MaxRolagem);
        return new RectangleF(Width - E(10), y + E(2), E(6), alturaBarra - E(4));
    }

    private void PintarSoltar(Graphics g, Paleta p)
    {
        var r = new RectangleF(E(16), E(16), Width - E(32), Height - E(32));
        using var path = Tema.Arredondado(r, E(24));
        using (var b = new SolidBrush(Color.FromArgb(p.Escuro ? 215 : 225, p.Fundo))) g.FillPath(b, path);
        using (var pen = new Pen(p.Foco, E(2.5f)) { DashStyle = DashStyle.Dash }) g.DrawPath(pen, path);
        var c = new RectangleF(Width / 2f - E(36), Height / 2f - E(70), E(72), E(72));
        using (var b = new SolidBrush(p.Escuro ? p.LigadoFundo : p.LigadoFundo)) g.FillEllipse(b, c);
        Icones.Desenhar(g, "⭳", RectangleF.Inflate(c, -E(18), -E(18)), p.TextoDestaque, E(2.2f));
        Texto(g, "Solte para começar", Tema.Fonte(16, FontStyle.Bold), p.Texto, new RectangleF(0, c.Bottom + E(16), Width, E(34)), centro: true);
        Texto(g, "Fotos e PDFs entram na lista; um projeto .fotoprint abre como está.", Tema.Fonte(10), p.TextoSecundario,
            new RectangleF(0, c.Bottom + E(52), Width, E(26)), centro: true);
    }

    private static void Texto(Graphics g, string texto, Font fonte, Color cor, RectangleF r, bool centro = false, bool quebra = false)
    {
        var flags = TextFormatFlags.NoPrefix | (quebra ? TextFormatFlags.WordBreak : TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter)
                    | (centro ? TextFormatFlags.HorizontalCenter : TextFormatFlags.Left);
        var t = g.Transform;
        var rr = Rectangle.Round(new RectangleF(r.X + t.OffsetX, r.Y + t.OffsetY, r.Width, r.Height));
        var estado = g.Save();
        g.ResetTransform();
        TextRenderer.DrawText(g, texto, fonte, rr, cor, flags);
        g.Restore(estado);
    }

    // ---------------- Figurinhas ----------------

    private Bitmap? Figurinha(string arquivo, int largura)
    {
        if (_figurinhas.TryGetValue(arquivo, out var bmp)) return bmp;
        if (_lendo.Add(arquivo))
        {
            Task.Run(() =>
            {
                Bitmap? fig = null;
                try { fig = Modelos.Figurinha(arquivo, Math.Max(120, largura)); } catch (Exception ex) { Registro.Erro("Figurinha " + arquivo, ex); }
                if (IsDisposed || !IsHandleCreated) { fig?.Dispose(); return; }
                try
                {
                    BeginInvoke(() =>
                    {
                        _lendo.Remove(arquivo);
                        if (_figurinhas.TryGetValue(arquivo, out var velho)) velho?.Dispose();
                        _figurinhas[arquivo] = fig;
                        // Chegou no meio da entrada: refaz só o cartão dela no desenho guardado.
                        if (_pronta != null)
                            foreach (var a in _alvos.Where(a => (a.Dado as Modelo)?.Arquivo == arquivo || a.Dado as string == arquivo))
                            {
                                var onde = Rectangle.Round(new RectangleF(a.R.X, a.R.Y - _rolagem, a.R.Width, a.R.Height));
                                onde.Intersect(ClientRectangle);
                                if (onde.IsEmpty) continue;
                                _pronta.Graphics.SetClip(onde);
                                PintarPagina(_pronta.Graphics, onde);
                                _pronta.Graphics.ResetClip();
                            }
                        Invalidate();
                    });
                }
                catch (InvalidOperationException) { fig?.Dispose(); }
            });
        }
        return null;
    }

    // ---------------- Mouse, rolagem e soltar arquivos ----------------

    private Alvo? AlvoEm(Point pt)
    {
        var mm = new PointF(pt.X, pt.Y + _rolagem);
        return _alvos.LastOrDefault(a => a.R.Contains(mm));
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_arrastandoBarra)
        {
            var rb = RetanguloBarra();
            float curso = Height - rb.Height - E(4);
            _rolagem = Math.Clamp(_rolagem0 + (int)((e.Y - _barraY0) * MaxRolagem / Math.Max(1, curso)), 0, MaxRolagem);
            Invalidate();
            return;
        }
        var a = AlvoEm(e.Location);
        if (a == _sobre) return;
        MarcarSobre(a);
        Cursor = a != null ? Cursors.Hand : Cursors.Default;
        _dica.SetToolTip(this, a?.Dica ?? "");
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_sobre == null) return;
        MarcarSobre(null);
        Invalidate();
    }

    private void MarcarSobre(Alvo? a)
    {
        _sobre = a;
        if (a is { Tipo: Tipo.Acao })
        {
            if (_realcado != a) { _realce.Pular(0); _realcado = a; }
            _realce.Ir(1, 150);
        }
        else _realce.Ir(0, 180);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        if (e.Button == MouseButtons.Left && MaxRolagem > 0 && RectangleF.Inflate(RetanguloBarra(), E(6), 0).Contains(e.Location))
        {
            _arrastandoBarra = true;
            _barraY0 = e.Y;
            PararDescida();
            _rolagem0 = _rolagem;
            Capture = true;
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (_arrastandoBarra) { _arrastandoBarra = false; Capture = false; Invalidate(); return; }
        var a = AlvoEm(e.Location);
        if (a == null) return;
        if (e.Button == MouseButtons.Right) { MenuDe(a, e.Location); return; }
        if (e.Button != MouseButtons.Left) return;
        switch (a.Tipo)
        {
            case Tipo.Acao: ((Acao)a.Dado!).Fazer(); break;
            case Tipo.Modelo: AbrirModelo?.Invoke((Modelo)a.Dado!); break;
            case Tipo.NovoModelo: NovoModelo?.Invoke(); break;
            case Tipo.Recente: AbrirRecente?.Invoke((string)a.Dado!); break;
            case Tipo.Preset: EscolherPreset?.Invoke((Preset)a.Dado!); break;
            case Tipo.Chave:
                MostrarAoAbrir = !MostrarAoAbrir;
                MostrarAoAbrirMudou?.Invoke(MostrarAoAbrir);
                Invalidate();
                break;
        }
    }

    private void MenuDe(Alvo a, Point pt)
    {
        var m = new MenuCanva();
        if (a.Dado is Modelo modelo)
        {
            m.Item("✔", "Usar este modelo", () => AbrirModelo?.Invoke(modelo));
            if (!modelo.DeFabrica)
            {
                m.Item("📂", "Mostrar na pasta", () => MostrarNaPasta(modelo.Arquivo));
                m.Linha();
                m.Item("🗑", "Excluir modelo", () => ExcluirModelo?.Invoke(modelo));
            }
        }
        else if (a.Tipo == Tipo.Recente && a.Dado is string arq)
        {
            m.Item("📂", "Abrir", () => AbrirRecente?.Invoke(arq));
            m.Item("📁", "Mostrar na pasta", () => MostrarNaPasta(arq));
            m.Linha();
            m.Item("✕", "Tirar da lista", () => TirarRecente?.Invoke(arq));
        }
        else return;
        var menu = m.Pronto();
        var p = Tema.Atual;
        menu.BackColor = p.Superficie;
        foreach (ToolStripItem i in menu.Items) { i.BackColor = p.Superficie; i.ForeColor = p.Texto; }
        menu.Closed += (_, _) => BeginInvoke(menu.Dispose);
        menu.Show(this, pt);
    }

    private static void MostrarNaPasta(string arquivo)
    {
        try { System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{arquivo}\""); }
        catch (Exception ex) { Registro.Erro("Mostrar na pasta", ex); }
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        // A rodinha desliza até o lugar (várias voltas seguidas somam).
        float partida = _descida.Alvo != _descida.Valor ? _descida.Alvo : _rolagem;
        float novo = Math.Clamp(partida - e.Delta * E(96) / 120, 0, MaxRolagem);
        if (novo == partida) return;
        if (_descida.Alvo == _descida.Valor) _descida.Pular(_rolagem);
        MarcarSobre(null);
        _descida.Ir(novo, 200);
    }

    protected override bool IsInputKey(Keys keyData) =>
        keyData is Keys.Up or Keys.Down or Keys.PageUp or Keys.PageDown or Keys.Home or Keys.End || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        int passo = e.KeyCode switch
        {
            Keys.Down => (int)E(60), Keys.Up => -(int)E(60),
            Keys.PageDown => Height - (int)E(60), Keys.PageUp => -(Height - (int)E(60)),
            Keys.Home => -int.MaxValue / 2, Keys.End => int.MaxValue / 2, _ => 0,
        };
        if (passo == 0) return;
        PararDescida();
        _rolagem = (int)Math.Clamp((long)_rolagem + passo, 0, MaxRolagem);
        Invalidate();
        e.Handled = true;
    }

    protected override void OnDragEnter(DragEventArgs e)
    {
        base.OnDragEnter(e);
        if (e.Data?.GetDataPresent(DataFormats.FileDrop) != true) return;
        e.Effect = DragDropEffects.Copy;
        _soltando = true;
        Invalidate();
    }

    protected override void OnDragOver(DragEventArgs e)
    {
        base.OnDragOver(e);
        if (e.Data?.GetDataPresent(DataFormats.FileDrop) == true) e.Effect = DragDropEffects.Copy;
    }

    protected override void OnDragLeave(EventArgs e)
    {
        base.OnDragLeave(e);
        _soltando = false;
        Invalidate();
    }

    protected override void OnDragDrop(DragEventArgs e)
    {
        base.OnDragDrop(e);
        _soltando = false;
        Invalidate();
        if (e.Data?.GetData(DataFormats.FileDrop) is string[] arquivos && arquivos.Length > 0) Soltou?.Invoke(arquivos);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            foreach (var b in _figurinhas.Values) b?.Dispose();
            _figurinhas.Clear();
            _dica.Dispose();
            _luz?.Dispose();
            SoltarPronta();
        }
        base.Dispose(disposing);
    }
}
