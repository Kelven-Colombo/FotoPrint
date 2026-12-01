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
    /// <summary>Tamanho em pixels da imagem original, já com a orientação EXIF aplicada.</summary>
    public required int LarguraPx { get; init; }
    public required int AlturaPx { get; init; }
    public required Bitmap Preview { get; init; }
    public required Bitmap Miniatura { get; init; }
    public int Copias { get; set; } = 1;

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

    /// <summary>Resolução usada para a medida "natural" da foto (o tamanho em que ela sai com boa qualidade).</summary>
    public const double DpiNatural = 300;

    /// <summary>Medida natural: a foto a 300 DPI, já girada, sem passar da área útil (mantém a proporção).</summary>
    public (double Largura, double Altura) MedidaNatural(Retangulo area)
    {
        double l = LarguraGirada / DpiNatural * Medidas.MmPorPolegada;
        double a = AlturaGirada / DpiNatural * Medidas.MmPorPolegada;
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

    /// <summary>Preview para desenhar na tela, girada <paramref name="rotacao"/> graus (horário).</summary>
    public Bitmap ObterPreview(int rotacao) => Girada(Preview, rotacao, _previewsGiradas);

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
    public Bitmap ObterMiniatura() => Girada(Miniatura, Rotacao, _miniaturasGiradas);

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

    public static readonly string[] Extensoes = [".jpg", ".jpeg", ".png", ".bmp", ".gif", ".tif", ".tiff"];

    public static bool Suportado(string caminho) =>
        Extensoes.Contains(Path.GetExtension(caminho).ToLowerInvariant());

    /// <summary>Carrega a imagem (pode rodar fora da thread da tela).</summary>
    public static ItemImagem Carregar(string caminho)
    {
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
            LarguraPx = trocaLados ? original.Height : original.Width,
            AlturaPx = trocaLados ? original.Width : original.Height,
            Preview = preview,
            Miniatura = Reduzir(preview, LadoMiniatura),
        };
    }

    /// <summary>
    /// Outra entrada da lista com a mesma foto (ex.: "girar só esta cópia"). Usa as mesmas miniaturas,
    /// sem carregar o arquivo de novo; quem descarta as imagens é a entrada original.
    /// </summary>
    public ItemImagem CriarCopia() => new()
    {
        Caminho = Caminho,
        LarguraPx = LarguraPx,
        AlturaPx = AlturaPx,
        Preview = Preview,
        Miniatura = Miniatura,
        Rotacao = Rotacao,
        NomeOriginal = NomeOriginal,
        DeslocX = DeslocX,
        DeslocY = DeslocY,
        LarguraMm = LarguraMm,
        AlturaMm = AlturaMm,
        ProporcaoTravada = ProporcaoTravada,
        _compartilhada = true,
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
        foreach (var b in _previewsGiradas.Values) b.Dispose();
        foreach (var b in _miniaturasGiradas.Values) b.Dispose();
        foreach (var b in _reduzidas.Values) b.Dispose();
    }
}

/// <summary>Como uma foto estava na lista (para o Ctrl+Z e para abrir projetos).</summary>
sealed record FotoNaLista(ItemImagem Item, int Copias, double DX, double DY, int Rotacao, double LarguraMm, double AlturaMm, bool Travada)
{
    public static FotoNaLista De(ItemImagem i) =>
        new(i, i.Copias, i.DeslocX, i.DeslocY, i.Rotacao, i.LarguraMm, i.AlturaMm, i.ProporcaoTravada);

    public void AplicarNoItem()
    {
        Item.Copias = Copias;
        Item.DeslocX = DX;
        Item.DeslocY = DY;
        Item.Rotacao = Rotacao;
        Item.LarguraMm = LarguraMm;
        Item.AlturaMm = AlturaMm;
        Item.ProporcaoTravada = Travada;
    }
}
