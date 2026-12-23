using System.IO.Compression;
using System.Text.Json;
using FotoPrint.Core;

namespace FotoPrint.App;

/// <summary>Uma foto do projeto: qual arquivo (dentro do pacote) e como ela está na lista.</summary>
sealed class FotoProjeto
{
    public string Arquivo { get; set; } = "";
    public string NomeOriginal { get; set; } = "";
    public int Copias { get; set; } = 1;
    public double DeslocX { get; set; }
    public double DeslocY { get; set; }
    public int Rotacao { get; set; }
    /// <summary>Medida da foto como elemento livre (0 = automática) e se a proporção está travada.</summary>
    public double LarguraMm { get; set; }
    public double AlturaMm { get; set; }
    public bool Travada { get; set; } = true;
    /// <summary>Recorte em fração da foto (sem o giro escolhido); null = foto inteira.</summary>
    public double[]? Recorte { get; set; }
    /// <summary>Resolução da medida natural (0 = a padrão das fotos; páginas de PDF usam a da leitura).</summary>
    public double DpiMedida { get; set; }
    /// <summary>Página de PDF (no modo livre fica numa folha só dela).</summary>
    public bool PaginaPdf { get; set; }
    /// <summary>Folha manual do modo livre (null = arrumada sozinha), moldura [x, y, l, a] e giro da peça.</summary>
    public int? Folha { get; set; }
    public double[]? Moldura { get; set; }
    public double Giro { get; set; }
    /// <summary>Foto espelhada (antes do recorte).</summary>
    public bool EspelharH { get; set; }
    public bool EspelharV { get; set; }
    /// <summary>Medida própria da foto num tamanho pronto (0 = a do tamanho escolhido).</summary>
    public double ProntaLarguraMm { get; set; }
    public double ProntaAlturaMm { get; set; }
    /// <summary>"Cortar para preencher" só desta foto (null = segue o geral).</summary>
    public Encaixe? Encaixe { get; set; }
    /// <summary>Grupo da peça (Ctrl+G); 0 = sem grupo.</summary>
    public int Grupo { get; set; }
    /// <summary>Peça travada (🔒) na folha manual.</summary>
    public bool Bloqueada { get; set; }
    /// <summary>Cantos arredondados (0 = retos, 1 = totalmente redondos).</summary>
    public double Arredondar { get; set; }
    /// <summary>Moldura da foto (null = sem).</summary>
    public EstiloMoldura? MolduraEstilo { get; set; }
    /// <summary>Moldura vazia (sem foto ainda).</summary>
    public bool Vazia { get; set; }
    /// <summary>Linha em volta só desta foto (null = segue a chave geral).</summary>
    public bool? Contorno { get; set; }
    /// <summary>Traçado pela forma da figura (mm de afastamento; null = desligado) e borda branca.</summary>
    public double? Tracado { get; set; }
    public bool TracadoBranco { get; set; }
    /// <summary>Foto dentro de uma moldura (excluir deixa a moldura vazia).</summary>
    public bool NaMoldura { get; set; }
}

/// <summary>Peça movida/redimensionada/girada à mão.</summary>
sealed class AjusteProjeto
{
    public int Pagina { get; set; }
    public int Celula { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    public double Largura { get; set; }
    public double Altura { get; set; }
    public double Giro { get; set; }
}

/// <summary>Tudo o que está na tela, para guardar num arquivo .fotoprint.</summary>
sealed class ProjetoDados
{
    public int Versao { get; set; } = 1;
    public List<FotoProjeto> Fotos { get; set; } = [];
    /// <summary>O preset vai junto (o tamanho pode não existir no outro PC).</summary>
    public Preset? Preset { get; set; }
    public bool PresetDeFabrica { get; set; }
    public bool Cortar { get; set; }
    public bool Contorno { get; set; }
    public bool Espaco { get; set; }
    public decimal EspacoCm { get; set; }
    public bool LinhasBorda { get; set; }
    public bool Margem { get; set; }
    public decimal MargemCm { get; set; }
    public decimal Multiplicador { get; set; } = 1;
    public List<AjusteProjeto> Ajustes { get; set; } = [];
    public bool ModoPoster { get; set; }
    public decimal Colunas { get; set; } = 2;
    public decimal Linhas { get; set; } = 2;
    public bool PorTamanho { get; set; }
    public decimal LarguraFinal { get; set; } = 60;
    public bool PosterCortar { get; set; }
    public bool Emendas { get; set; } = true;
    /// <summary>Pôster montado à mão: o quadro em que as fotos estão (null = automático, como nos projetos antigos).</summary>
    public QuadroPoster? Montagem { get; set; }
    /// <summary>Tamanho livre da aba Fotos: 0 = pronto, 1 = pela medida, 2 = pela quantidade por folha.</summary>
    public int LivreModo { get; set; }
    public decimal LivreLargura { get; set; } = 10;
    public decimal LivreAltura { get; set; } = 15;
    public decimal LivreQuantidade { get; set; } = 6;
    public bool LivreRedondo { get; set; }
    public bool LivreTravada { get; set; } = true;
    /// <summary>Modo livre: juntar as páginas de PDF com as fotos na mesma folha.</summary>
    public bool LivreJuntar { get; set; }
    /// <summary>Modo livre: folhas em branco (adicionadas com "Nova folha"), pelo número da folha manual.</summary>
    public int[]? FolhasEmBranco { get; set; }
    /// <summary>Aba Frente e verso (pares frente/verso na lista) e como a folha vira.</summary>
    public bool FrenteVerso { get; set; }
    public bool MargemCurta { get; set; }
    public bool Verso180 { get; set; }
}

/// <summary>
/// Arquivo de projeto .fotoprint: um pacote (zip) com "projeto.json" e as FOTOS dentro (pasta "imagens"),
/// para abrir igual em outro PC, mesmo sem os arquivos originais.
/// </summary>
static class Projeto
{
    public const string Extensao = ".fotoprint";
    public const string Filtro = "Projeto do FotoPrint (*.fotoprint)|*.fotoprint";
    private const string ArquivoDados = "projeto.json";
    private const string ArquivoMiniatura = "miniatura.png";

    /// <summary>Figurinha da 1ª folha guardada no projeto (null = projeto antigo ou sem).</summary>
    public static Bitmap? LerMiniatura(string arquivo)
    {
        try
        {
            using var zip = ZipFile.OpenRead(arquivo);
            var e = zip.GetEntry(ArquivoMiniatura);
            if (e == null) return null;
            using var leitura = e.Open();
            using var ms = new MemoryStream();
            leitura.CopyTo(ms);
            ms.Position = 0;
            using var img = Image.FromStream(ms);
            return new Bitmap(img);
        }
        catch { return null; }
    }

    /// <summary>Só os dados (sem tirar as fotos do pacote): para desenhar a figurinha de um modelo sem miniatura.</summary>
    public static ProjetoDados? LerDados(string arquivo) => LerDados(() => File.OpenRead(arquivo));

    public static ProjetoDados? LerDados(Func<Stream> abrir)
    {
        try
        {
            using var fluxo = abrir();
            using var zip = new ZipArchive(fluxo, ZipArchiveMode.Read);
            var json = zip.GetEntry(ArquivoDados);
            if (json == null) return null;
            using var leitura = json.Open();
            return JsonSerializer.Deserialize<ProjetoDados>(leitura, Armazenamento.Json);
        }
        catch { return null; }
    }

    public static bool EhProjeto(string caminho) =>
        string.Equals(Path.GetExtension(caminho), Extensao, StringComparison.OrdinalIgnoreCase);

    /// <summary>Grava o projeto. Cada arquivo de foto entra uma vez só (cópias e "giradas só esta" apontam para ele).</summary>
    public static void Salvar(string arquivo, ProjetoDados dados, IReadOnlyList<ItemImagem> itens, Bitmap? miniatura = null)
    {
        var temporario = arquivo + ".tmp";
        using (var fluxo = File.Create(temporario))
        using (var zip = new ZipArchive(fluxo, ZipArchiveMode.Create))
        {
            var noPacote = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            dados.Fotos = [];
            foreach (var item in itens)
            {
                if (!noPacote.TryGetValue(item.Caminho, out var nome))
                {
                    nome = $"imagens/{noPacote.Count + 1:0000}{Path.GetExtension(item.Caminho).ToLowerInvariant()}";
                    // Fotos já são comprimidas: guardar sem recomprimir (mais rápido, mesma qualidade).
                    zip.CreateEntryFromFile(item.Caminho, nome, CompressionLevel.NoCompression);
                    noPacote[item.Caminho] = nome;
                }
                dados.Fotos.Add(new FotoProjeto
                {
                    Arquivo = nome,
                    NomeOriginal = item.Nome,
                    Copias = item.Copias,
                    DeslocX = item.DeslocX,
                    DeslocY = item.DeslocY,
                    Rotacao = item.Rotacao,
                    LarguraMm = item.LarguraMm,
                    AlturaMm = item.AlturaMm,
                    Travada = item.ProporcaoTravada,
                    Recorte = item.Recorte is { } r ? [r.X, r.Y, r.Largura, r.Altura] : null,
                    DpiMedida = item.DpiDaMedida == ItemImagem.DpiNatural ? 0 : item.DpiDaMedida,
                    PaginaPdf = item.PaginaPdf,
                    Folha = item.Fixa ? item.FolhaFixa : null,
                    Moldura = item.Fixa ? [item.MolduraFixa.X, item.MolduraFixa.Y, item.MolduraFixa.Largura, item.MolduraFixa.Altura] : null,
                    Giro = item.Fixa ? item.GiroFixo : 0,
                    EspelharH = item.EspelharH,
                    EspelharV = item.EspelharV,
                    ProntaLarguraMm = item.ProntaLarguraMm,
                    ProntaAlturaMm = item.ProntaAlturaMm,
                    Encaixe = item.EncaixeProprio,
                    Grupo = item.Fixa ? item.Grupo : 0,
                    Bloqueada = item.Fixa && item.Bloqueada,
                    Arredondar = item.Arredondar,
                    MolduraEstilo = item.MolduraEstilo,
                    Vazia = item.Vazia,
                    Contorno = item.ContornoProprio,
                    Tracado = item.TracadoMm,
                    TracadoBranco = item.TracadoBranco,
                    NaMoldura = item.NaMoldura,
                });
            }
            if (miniatura != null)
            {
                // Figurinha da 1ª folha para a página inicial (recentes e modelos).
                using var m = zip.CreateEntry(ArquivoMiniatura, CompressionLevel.NoCompression).Open();
                miniatura.Save(m, System.Drawing.Imaging.ImageFormat.Png);
            }
            var entrada = zip.CreateEntry(ArquivoDados, CompressionLevel.Optimal);
            using var escrita = entrada.Open();
            JsonSerializer.Serialize(escrita, dados, Armazenamento.Json);
        }
        // Só troca o arquivo no fim: se der erro no meio, o projeto antigo continua inteiro.
        File.Move(temporario, arquivo, overwrite: true);
    }

    /// <summary>Abre o projeto: devolve os dados e a pasta temporária onde as fotos foram tiradas do pacote.</summary>
    /// <exception cref="InvalidDataException">Arquivo que não é um projeto do FotoPrint.</exception>
    public static (ProjetoDados Dados, string Pasta) Abrir(string arquivo)
    {
        var pasta = Path.Combine(Path.GetTempPath(), "FotoPrint", "projetos", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(pasta);
        var raiz = Path.GetFullPath(pasta) + Path.DirectorySeparatorChar;
        ProjetoDados? dados;
        try
        {
            using var zip = ZipFile.OpenRead(arquivo);
            var json = zip.GetEntry(ArquivoDados) ?? throw new InvalidDataException("O arquivo não é um projeto do FotoPrint.");
            using (var leitura = json.Open())
                dados = JsonSerializer.Deserialize<ProjetoDados>(leitura, Armazenamento.Json);
            foreach (var entrada in zip.Entries.Where(e => e.FullName.StartsWith("imagens/", StringComparison.Ordinal) && e.Name.Length > 0))
            {
                var destino = Path.GetFullPath(Path.Combine(pasta, entrada.FullName));
                if (!destino.StartsWith(raiz, StringComparison.OrdinalIgnoreCase)) continue; // nome malicioso: ignora
                Directory.CreateDirectory(Path.GetDirectoryName(destino)!);
                entrada.ExtractToFile(destino, overwrite: true);
            }
        }
        catch (Exception ex) when (ex is JsonException or InvalidDataException)
        {
            throw new InvalidDataException("O arquivo não é um projeto do FotoPrint ou está danificado.", ex);
        }
        return (dados ?? throw new InvalidDataException("Projeto vazio."), pasta);
    }
}
