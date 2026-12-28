using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using FotoPrint.Core;

namespace FotoPrint.App;

/// <summary>Uma imagem da lista. Guarda só versões reduzidas; a original é lida de novo na impressão.</summary>
sealed class ItemImagem : IDisposable
{
    public const int LadoPreview = 1400;
    public const int LadoMiniatura = 56;

    public required string Caminho { get; init; }
    /// <summary>Nome do arquivo original (fotos abertas de um projeto ficam numa pasta temporária com outro nome).</summary>
    public string? NomeOriginal { get; set; }
    public string Nome => NomeOriginal ?? Path.GetFileName(Caminho);

    /// <summary>Orientação EXIF do arquivo (1 = normal). Lê só os metadados.</summary>
    public static int OrientacaoExif(string caminho)
    {
        try
        {
            using var fs = File.OpenRead(caminho);
            using var img = Image.FromStream(fs, useEmbeddedColorManagement: false, validateImageData: false);
            return LerOrientacaoExif(img);
        }
        catch { return 1; }
    }
    /// <summary>Tamanho em pixels da imagem original inteira, já com a orientação EXIF aplicada.</summary>
    public required int LarguraTotalPx { get; init; }
    public required int AlturaTotalPx { get; init; }
    /// <summary>Tamanho em pixels do que entra na folha (a foto já recortada).</summary>
    public int LarguraPx => RecortePx.Largura;
    public int AlturaPx => RecortePx.Altura;
    /// <summary>Versões reduzidas da foto INTEIRA (sem o recorte).</summary>
    public required Bitmap Preview { get; init; }
    public required Bitmap Miniatura { get; init; }

    private Retangulo? _recorte;
    /// <summary>
    /// Recorte (como no Word), em fração da foto sem a rotação escolhida; null = foto inteira.
    /// Vale para todas as cópias. Tudo (prévia, impressão, PDF, PNG, pôster) usa a foto já recortada.
    /// </summary>
    public Retangulo? Recorte
    {
        get => _recorte;
        set
        {
            var novo = value is Retangulo r && !Core.Recorte.EhInteira(r) ? Core.Recorte.Limitar(r) : (Retangulo?)null;
            if (novo == _recorte) return;
            _recorte = novo;
            LimparVersoes();
        }
    }

    private bool _espelharH, _espelharV;
    /// <summary>
    /// Foto espelhada (como no Canva): vale para a foto ANTES do recorte e do giro escolhido, como se o arquivo fosse
    /// assim. Por isso o recorte é espelhado junto (continua mostrando o mesmo pedaço). Vale para todas as cópias.
    /// </summary>
    public bool EspelharH
    {
        get => _espelharH;
        set
        {
            if (value == _espelharH) return;
            _espelharH = value;
            if (_recorte is Retangulo r) _recorte = r with { X = 1 - r.X - r.Largura };
            LimparVersoes();
            LimparInteiras();
        }
    }

    public bool EspelharV
    {
        get => _espelharV;
        set
        {
            if (value == _espelharV) return;
            _espelharV = value;
            if (_recorte is Retangulo r) _recorte = r with { Y = 1 - r.Y - r.Altura };
            LimparVersoes();
            LimparInteiras();
        }
    }

    public bool Espelhada => _espelharH || _espelharV;

    private RotateFlipType TipoEspelho => (_espelharH, _espelharV) switch
    {
        (true, true) => RotateFlipType.RotateNoneFlipXY,
        (true, false) => RotateFlipType.RotateNoneFlipX,
        (false, true) => RotateFlipType.RotateNoneFlipY,
        _ => RotateFlipType.RotateNoneFlipNone,
    };

    private Bitmap? _previewEspelhada, _miniaturaEspelhada;
    /// <summary>A foto inteira reduzida, já espelhada (a <see cref="Preview"/> é a do arquivo e é dividida entre as cópias).</summary>
    private Bitmap PreviewBase => !Espelhada ? Preview : _previewEspelhada ??= Espelhar(Preview);
    private Bitmap MiniaturaBase => !Espelhada ? Miniatura : _miniaturaEspelhada ??= Espelhar(Miniatura);

    private Bitmap Espelhar(Bitmap origem)
    {
        var bmp = (Bitmap)origem.Clone();
        bmp.RotateFlip(TipoEspelho);
        return bmp;
    }

    private void LimparInteiras()
    {
        foreach (var b in _previewsInteiras.Values) b.Dispose();
        _previewsInteiras.Clear();
        _previewEspelhada?.Dispose();
        _miniaturaEspelhada?.Dispose();
        _previewEspelhada = _miniaturaEspelhada = null;
    }

    /// <summary>O recorte em pixels da foto original.</summary>
    public (int X, int Y, int Largura, int Altura) RecortePx =>
        Core.Recorte.EmPixels(_recorte ?? Core.Recorte.Inteira, LarguraTotalPx, AlturaTotalPx);

    /// <summary>Resolução em que a medida "natural" é calculada (300 nas fotos; nas páginas de PDF, a da leitura).</summary>
    public double DpiDaMedida { get; set; } = DpiNatural;
    public int Copias { get; set; } = 1;
    /// <summary>Página de um PDF: no modo livre fica numa folha só dela (a não ser com "Juntar tudo na mesma folha").</summary>
    public bool PaginaPdf { get; set; }
    /// <summary>
    /// Modo livre com folhas "manuais" (depois de levar uma peça para outra folha, como no Canva): folha onde a 1ª cópia
    /// fica, com a moldura e o giro dela. -1 = arrumada sozinha pelo <see cref="Core.MotorLivre"/>.
    /// </summary>
    public int FolhaFixa { get; set; } = -1;
    public Retangulo MolduraFixa { get; set; }
    public double GiroFixo { get; set; }
    public bool Fixa => FolhaFixa >= 0;
    /// <summary>
    /// Grupo da peça (Ctrl+G, como no Canva): peças da mesma folha com o mesmo número se selecionam e se mexem juntas.
    /// 0 = sem grupo. Só vale em folha manual (<see cref="Fixa"/>); cópias novas não herdam.
    /// </summary>
    public int Grupo { get; set; }
    /// <summary>Grupo que vale agora (fora de folha manual não há grupo).</summary>
    public int GrupoNaFolha => Fixa ? Grupo : 0;
    /// <summary>
    /// Peça travada (🔒, como no Canva): não sai do lugar, não muda de tamanho nem gira, e não é excluída sem destravar.
    /// Só vale em folha manual (<see cref="Fixa"/>, é lá que a posição fica guardada); cópias novas não herdam.
    /// </summary>
    public bool Bloqueada { get; set; }
    public bool BloqueadaNaFolha => Fixa && Bloqueada;

    /// <summary>Enquadramento da foto dentro do quadro (-1 a 1; 0 = centro). Vale para todas as cópias.</summary>
    public double DeslocX { get; set; }
    public double DeslocY { get; set; }

    /// <summary>Rotação escolhida no botão ⟳ (0, 90, 180, 270 graus, horário). Vale para todas as cópias.</summary>
    public int Rotacao { get; set; }

    // ---- Modo livre (sem preset): cada foto é um elemento com a sua medida, como no Canva ----

    /// <summary>Medida do elemento na folha, em mm (0 = ainda não definida: usa <see cref="MedidaNatural"/>).</summary>
    public double LarguraMm { get; set; }
    public double AlturaMm { get; set; }
    /// <summary>Cadeado: mudar a largura muda a altura na proporção (e vice-versa).</summary>
    public bool ProporcaoTravada { get; set; } = true;

    /// <summary>
    /// Tamanho pronto (10×15, 3×4...): medida própria desta foto, digitada na lista (0 = a do tamanho escolhido).
    /// Separada da medida do modo livre para uma não mexer na outra.
    /// </summary>
    public double ProntaLarguraMm { get; set; }
    public double ProntaAlturaMm { get; set; }
    public bool TemMedidaPronta => ProntaLarguraMm > 0 && ProntaAlturaMm > 0;

    /// <summary>"Cortar para preencher" só desta foto (null = segue a chave geral da tela).</summary>
    public Encaixe? EncaixeProprio { get; set; }

    /// <summary>Linha de corte em volta só desta foto (null = segue a chave geral "Em volta das fotos").</summary>
    public bool? ContornoProprio { get; set; }

    /// <summary>
    /// "Traçar" como no Silhouette: o contorno segue a forma da figura (pela transparência do PNG), afastado tantos mm
    /// (null = desligado; 0 = rente). Vale para todas as cópias. Ver <see cref="TracadoPecas"/>.
    /// </summary>
    public double? TracadoMm { get; set; }
    /// <summary>Com o traçado: preencher de branco entre a figura e o contorno (borda branca de adesivo).</summary>
    public bool TracadoBranco { get; set; }
    public bool ContornoCom(bool geral) => ContornoProprio ?? geral;

    /// <summary>
    /// Cantos arredondados, como no Canva: 0 = retos, 1 = totalmente redondos (raio = metade do lado menor; peça
    /// quadrada vira círculo, retangular vira "pílula"). Vale para todas as cópias desta foto.
    /// </summary>
    public double Arredondar { get; set; }
    /// <summary>Moldura (forma, borda, paspatur), como no Canva. Null = sem moldura. Vale para todas as cópias.</summary>
    public EstiloMoldura? MolduraEstilo { get; set; }
    /// <summary>
    /// Moldura vazia (como no Canva): a peça só segura o lugar, a forma e a moldura até receber uma foto (arrastada da
    /// lista). Na tela aparece cinza com um desenho de foto; na impressão e nas exportações a foto não sai.
    /// </summary>
    public bool Vazia { get; set; }
    /// <summary>
    /// Foto que entrou numa moldura vazia (arrastada para dentro dela). Excluir tira só a foto (a moldura volta a ficar
    /// vazia) e "Desanexar" solta a foto da moldura, como no Canva.
    /// </summary>
    public bool NaMoldura { get; set; }
    /// <summary>Encaixe desta foto: o dela, ou o geral.</summary>
    public Encaixe EncaixeCom(Encaixe geral) => EncaixeProprio ?? geral;

    /// <summary>Resolução usada para a medida "natural" da foto (o tamanho em que ela sai com boa qualidade).</summary>
    public const double DpiNatural = 300;

    /// <summary>Medida natural: a foto a 300 DPI, já girada, sem passar da área útil (mantém a proporção).</summary>
    public (double Largura, double Altura) MedidaNatural(Retangulo area)
    {
        double l = LarguraGirada / DpiDaMedida * Medidas.MmPorPolegada;
        double a = AlturaGirada / DpiDaMedida * Medidas.MmPorPolegada;
        return MotorLivre.CaberNaArea(l, a, area);
    }

    /// <summary>Medida do elemento (a definida, ou a natural se ainda não tiver).</summary>
    public (double Largura, double Altura) Medida(Retangulo area) =>
        LarguraMm > 0 && AlturaMm > 0 ? (LarguraMm, AlturaMm) : MedidaNatural(area);

    /// <summary>Largura × altura da foto já com a rotação escolhida (o pôster usa estas).</summary>
    public int LarguraGirada => Rotacao % 180 == 0 ? LarguraPx : AlturaPx;
    public int AlturaGirada => Rotacao % 180 == 0 ? AlturaPx : LarguraPx;

    private readonly Dictionary<int, Bitmap> _previewsGiradas = [];
    private readonly Dictionary<int, Bitmap> _miniaturasGiradas = [];

    /// <summary>Preview para desenhar na tela (já recortada), girada <paramref name="rotacao"/> graus (horário).</summary>
    public Bitmap ObterPreview(int rotacao) => Girada(PreviewRecortada, rotacao, _previewsGiradas);

    private readonly Dictionary<int, Bitmap> _previewsInteiras = [];
    /// <summary>Preview da foto INTEIRA (sem o recorte), girada: o modo de recorte mostra o que ficou de fora.</summary>
    public Bitmap ObterPreviewInteira(int rotacao) => Girada(PreviewBase, rotacao, _previewsInteiras);

    private Bitmap? _previewRecortada, _miniaturaRecortada;
    private Bitmap PreviewRecortada => _recorte == null ? PreviewBase : _previewRecortada ??= PreviewDoRecorte();

    /// <summary>
    /// Prévia do recorte. Recorte pequeno tirado da prévia da foto inteira ficaria com poucos pixels (borrado no zoom):
    /// nesse caso lê o arquivo de novo e reduz só o pedaço recortado.
    /// </summary>
    private Bitmap PreviewDoRecorte()
    {
        var doPreview = Recortar(PreviewBase);
        var (_, _, l, a) = RecortePx;
        if (Math.Max(doPreview.Width, doPreview.Height) >= LadoPreview * 0.9 || Math.Max(l, a) <= Math.Max(doPreview.Width, doPreview.Height) * 1.2)
            return doPreview;
        try
        {
            using var completa = CarregarParaImprimir();
            var nova = Redimensionar(completa, Math.Min(1.0, (double)LadoPreview / Math.Max(completa.Width, completa.Height)), fundoBranco: true);
            doPreview.Dispose();
            return nova;
        }
        catch { return doPreview; } // arquivo sumiu: fica com a do preview
    }
    private Bitmap MiniaturaRecortada => _recorte == null ? MiniaturaBase : _miniaturaRecortada ??= Reduzir(PreviewRecortada, LadoMiniatura);

    /// <summary>Recorta uma versão reduzida da foto inteira (a fração é a mesma).</summary>
    private Bitmap Recortar(Bitmap inteira)
    {
        var (x, y, l, a) = Core.Recorte.EmPixels(_recorte ?? Core.Recorte.Inteira, inteira.Width, inteira.Height);
        return inteira.Clone(new Rectangle(x, y, l, a), inteira.PixelFormat);
    }

    /// <summary>Descarta as versões feitas a partir do recorte antigo.</summary>
    private void LimparVersoes()
    {
        foreach (var b in _previewsGiradas.Values) b.Dispose();
        foreach (var b in _miniaturasGiradas.Values) b.Dispose();
        foreach (var b in _reduzidas.Values) b.Dispose();
        _previewsGiradas.Clear();
        _miniaturasGiradas.Clear();
        _reduzidas.Clear();
        _previewRecortada?.Dispose();
        _miniaturaRecortada?.Dispose();
        _previewRecortada = _miniaturaRecortada = null;
    }

    private readonly Dictionary<(int Rotacao, int Lado), Bitmap> _reduzidas = [];

    /// <summary>
    /// Preview já do tamanho certo para a tela: a menor versão (1400, 700, 350 ou 175 px) que ainda tem
    /// pelo menos <paramref name="larguraNaTelaPx"/> de largura. Desenhar uma foto de 1400 px num quadrinho
    /// de 40 px a cada pintura deixava a prévia lenta com muitas peças (ex.: 36 fotos 3×4).
    /// </summary>
    public Bitmap ObterPreview(int rotacao, double larguraNaTelaPx)
    {
        var grande = ObterPreview(rotacao);
        int lado = Math.Max(grande.Width, grande.Height);
        double escalaNecessaria = larguraNaTelaPx / grande.Width;
        int alvo = lado;
        while (alvo / 2 >= 120 && (double)(alvo / 2) / lado >= escalaNecessaria * 1.1) alvo /= 2;
        if (alvo >= lado) return grande;
        if (!_reduzidas.TryGetValue((rotacao, alvo), out var bmp))
            _reduzidas[(rotacao, alvo)] = bmp = Reduzir(grande, alvo);
        return bmp;
    }

    /// <summary>Miniatura da lista, com a rotação escolhida.</summary>
    public Bitmap ObterMiniatura() => Girada(MiniaturaRecortada, Rotacao, _miniaturasGiradas);

    private static Bitmap Girada(Bitmap original, int rotacao, Dictionary<int, Bitmap> cache)
    {
        rotacao = ((rotacao % 360) + 360) % 360;
        if (rotacao == 0) return original;
        if (!cache.TryGetValue(rotacao, out var bmp))
        {
            bmp = (Bitmap)original.Clone();
            bmp.RotateFlip(TipoRotacao(rotacao));
            cache[rotacao] = bmp;
        }
        return bmp;
    }

    public static RotateFlipType TipoRotacao(int rotacao) => (((rotacao % 360) + 360) % 360) switch
    {
        90 => RotateFlipType.Rotate90FlipNone,
        180 => RotateFlipType.Rotate180FlipNone,
        270 => RotateFlipType.Rotate270FlipNone,
        _ => RotateFlipType.RotateNoneFlipNone,
    };

    public static readonly string[] Extensoes = [".jpg", ".jpeg", ".png", ".bmp", ".gif", ".tif", ".tiff", ".webp"];

    public static bool Suportado(string caminho) =>
        Extensoes.Contains(Path.GetExtension(caminho).ToLowerInvariant());

    /// <summary>Carrega a imagem (pode rodar fora da thread da tela).</summary>
    public static ItemImagem Carregar(string caminho)
    {
        // WebP: vira PNG antes (o System.Drawing não lê WebP); a lista mostra o nome original.
        string? nomeOriginal = null;
        if (ImagemWebp.EhWebp(caminho))
        {
            nomeOriginal = Path.GetFileName(caminho);
            caminho = ImagemWebp.ParaPng(caminho);
        }
        // Reduz direto do arquivo (sem montar uma cópia em tamanho real só para a tela) e gira já pequena.
        var bytes = File.ReadAllBytes(caminho);
        using var ms = new MemoryStream(bytes);
        using var original = Image.FromStream(ms, useEmbeddedColorManagement: true, validateImageData: true);
        int orientacao = LerOrientacaoExif(original);
        bool trocaLados = orientacao is 5 or 6 or 7 or 8;

        double escala = Math.Min(1.0, (double)LadoPreview / Math.Max(original.Width, original.Height));
        var preview = Redimensionar(original, escala, fundoBranco: true);
        AplicarOrientacao(preview, orientacao);
        return new ItemImagem
        {
            Caminho = caminho,
            NomeOriginal = nomeOriginal,
            LarguraTotalPx = trocaLados ? original.Height : original.Width,
            AlturaTotalPx = trocaLados ? original.Width : original.Height,
            Preview = preview,
            Miniatura = Reduzir(preview, LadoMiniatura),
        };
    }

    /// <summary>
    /// Outra entrada da lista com a mesma foto (ex.: "girar só esta cópia"). Usa as mesmas miniaturas,
    /// sem carregar o arquivo de novo; quem descarta as imagens é a entrada original.
    /// </summary>
    /// <param name="independente">Com imagens próprias: para outro projeto, que continua aberto quando o de origem fecha.</param>
    public ItemImagem CriarCopia(bool independente = false) => new()
    {
        Caminho = Caminho,
        LarguraTotalPx = LarguraTotalPx,
        AlturaTotalPx = AlturaTotalPx,
        Preview = independente ? (Bitmap)Preview.Clone() : Preview,
        Miniatura = independente ? (Bitmap)Miniatura.Clone() : Miniatura,
        _espelharH = EspelharH,
        _espelharV = EspelharV,
        Recorte = Recorte,
        DpiDaMedida = DpiDaMedida,
        PaginaPdf = PaginaPdf,
        Rotacao = Rotacao,
        NomeOriginal = NomeOriginal,
        DeslocX = DeslocX,
        DeslocY = DeslocY,
        LarguraMm = LarguraMm,
        AlturaMm = AlturaMm,
        ProporcaoTravada = ProporcaoTravada,
        ProntaLarguraMm = ProntaLarguraMm,
        ProntaAlturaMm = ProntaAlturaMm,
        EncaixeProprio = EncaixeProprio,
        ContornoProprio = ContornoProprio,
        TracadoMm = TracadoMm,
        TracadoBranco = TracadoBranco,
        Arredondar = Arredondar,
        MolduraEstilo = MolduraEstilo,
        Vazia = Vazia,
        NaMoldura = NaMoldura,
        _compartilhada = !independente,
    };

    private bool _compartilhada;

    /// <summary>Lê o arquivo em resolução total, com a orientação EXIF aplicada. Não trava o arquivo.</summary>
    /// <param name="transparente">True mantém a transparência da foto (PNG sem fundo); false põe sobre branco.</param>
    public static Bitmap CarregarCompleta(string caminho, bool transparente = false)
    {
        var bytes = File.ReadAllBytes(caminho);
        using var ms = new MemoryStream(bytes);
        using var original = Image.FromStream(ms, useEmbeddedColorManagement: true, validateImageData: true);
        int orientacao = LerOrientacaoExif(original);
        var bmp = new Bitmap(original.Width, original.Height, transparente ? PixelFormat.Format32bppArgb : PixelFormat.Format24bppRgb);
        bmp.SetResolution(96, 96);
        using (var g = Graphics.FromImage(bmp))
        {
            g.Clear(transparente ? Color.Transparent : Color.White); // na impressão, PNG/GIF transparente sai sobre branco
            g.DrawImage(original, 0, 0, original.Width, original.Height);
        }
        AplicarOrientacao(bmp, orientacao);
        return bmp;
    }

    /// <summary>A foto em resolução total, já espelhada e recortada (para imprimir e exportar).</summary>
    public Bitmap CarregarParaImprimir(bool transparente = false)
    {
        var completa = CarregarCompleta(Caminho, transparente);
        if (Espelhada) completa.RotateFlip(TipoEspelho);
        if (_recorte == null) return completa;
        try
        {
            // Usa a fração sobre o tamanho lido agora (vale mesmo se a foto no disco mudou).
            var (x, y, l, a) = Core.Recorte.EmPixels(_recorte.Value, completa.Width, completa.Height);
            return completa.Clone(new Rectangle(x, y, l, a), completa.PixelFormat);
        }
        finally { completa.Dispose(); }
    }

    /// <summary>Cópia reduzida para que o maior lado tenha no máximo <paramref name="maxLado"/> px.</summary>
    public static Bitmap Reduzir(Bitmap origem, int maxLado)
    {
        double escala = Math.Min(1.0, (double)maxLado / Math.Max(origem.Width, origem.Height));
        return Redimensionar(origem, escala);
    }

    public static Bitmap Redimensionar(Image origem, double escala, bool fundoBranco = false)
    {
        int w = Math.Max(1, (int)Math.Round(origem.Width * escala));
        int h = Math.Max(1, (int)Math.Round(origem.Height * escala));
        // Origem com transparência continua com transparência (exportar PNG sem fundo).
        bool alfa = !fundoBranco && Image.IsAlphaPixelFormat(origem.PixelFormat);
        var bmp = new Bitmap(w, h, alfa ? PixelFormat.Format32bppArgb : PixelFormat.Format24bppRgb);
        bmp.SetResolution(96, 96);
        using var g = Graphics.FromImage(bmp);
        if (fundoBranco) g.Clear(Color.White); // PNG/GIF transparente fica sobre branco
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.CompositingQuality = CompositingQuality.HighQuality;
        using var attrs = new ImageAttributes();
        attrs.SetWrapMode(WrapMode.TileFlipXY); // evita borda cinza
        g.DrawImage(origem, new Rectangle(0, 0, w, h), 0, 0, origem.Width, origem.Height, GraphicsUnit.Pixel, attrs);
        return bmp;
    }

    private const int TagOrientacao = 0x0112;

    private static int LerOrientacaoExif(Image img)
    {
        try
        {
            if (!img.PropertyIdList.Contains(TagOrientacao)) return 1;
            var prop = img.GetPropertyItem(TagOrientacao);
            if (prop?.Value == null || prop.Value.Length < 2) return 1;
            return BitConverter.ToUInt16(prop.Value, 0);
        }
        catch
        {
            return 1;
        }
    }

    private static void AplicarOrientacao(Bitmap bmp, int orientacao)
    {
        var tipo = orientacao switch
        {
            2 => RotateFlipType.RotateNoneFlipX,
            3 => RotateFlipType.Rotate180FlipNone,
            4 => RotateFlipType.Rotate180FlipX,
            5 => RotateFlipType.Rotate90FlipX,
            6 => RotateFlipType.Rotate90FlipNone,
            7 => RotateFlipType.Rotate270FlipX,
            8 => RotateFlipType.Rotate270FlipNone,
            _ => RotateFlipType.RotateNoneFlipNone,
        };
        if (tipo != RotateFlipType.RotateNoneFlipNone)
            bmp.RotateFlip(tipo);
    }

    public void Dispose()
    {
        if (!_compartilhada)
        {
            Preview.Dispose();
            Miniatura.Dispose();
        }
        LimparVersoes();
        LimparInteiras();
    }
}

/// <summary>Como uma foto estava na lista (para o Ctrl+Z e para abrir projetos).</summary>
sealed record FotoNaLista(ItemImagem Item, int Copias, double DX, double DY, int Rotacao, double LarguraMm, double AlturaMm, bool Travada,
    Retangulo? Recorte, int FolhaFixa = -1, Retangulo MolduraFixa = default, double GiroFixo = 0, bool EspelharH = false, bool EspelharV = false,
    double ProntaL = 0, double ProntaA = 0, Encaixe? Encaixe = null, int Grupo = 0, double Arredondar = 0, bool Bloqueada = false,
    EstiloMoldura? MolduraEstilo = null, bool? Contorno = null, double? Tracado = null, bool TracadoBranco = false, bool NaMoldura = false)
{
    public static FotoNaLista De(ItemImagem i) =>
        new(i, i.Copias, i.DeslocX, i.DeslocY, i.Rotacao, i.LarguraMm, i.AlturaMm, i.ProporcaoTravada, i.Recorte,
            i.FolhaFixa, i.MolduraFixa, i.GiroFixo, i.EspelharH, i.EspelharV, i.ProntaLarguraMm, i.ProntaAlturaMm, i.EncaixeProprio, i.Grupo, i.Arredondar, i.Bloqueada, i.MolduraEstilo, i.ContornoProprio, i.TracadoMm, i.TracadoBranco, i.NaMoldura);

    public void AplicarNoItem()
    {
        Item.Copias = Copias;
        Item.DeslocX = DX;
        Item.DeslocY = DY;
        Item.Rotacao = Rotacao;
        Item.LarguraMm = LarguraMm;
        Item.AlturaMm = AlturaMm;
        Item.ProporcaoTravada = Travada;
        Item.ProntaLarguraMm = ProntaL;
        Item.ProntaAlturaMm = ProntaA;
        Item.EncaixeProprio = Encaixe;
        Item.Grupo = Grupo;
        Item.Bloqueada = Bloqueada;
        Item.Arredondar = Arredondar;
        Item.MolduraEstilo = MolduraEstilo;
        Item.ContornoProprio = Contorno;
        Item.TracadoMm = Tracado;
        Item.TracadoBranco = TracadoBranco;
        Item.NaMoldura = NaMoldura;
        Item.Recorte = null; // espelho antes do recorte: senão o recorte guardado seria espelhado de novo
        Item.EspelharH = EspelharH;
        Item.EspelharV = EspelharV;
        Item.Recorte = Recorte;
        Item.FolhaFixa = FolhaFixa;
        Item.MolduraFixa = MolduraFixa;
        Item.GiroFixo = GiroFixo;
    }
}
