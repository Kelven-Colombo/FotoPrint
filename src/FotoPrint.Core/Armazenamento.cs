using System.Text.Json;
using System.Text.Json.Serialization;

namespace FotoPrint.Core;

/// <summary>Preferências lembradas entre uma abertura e outra do programa.</summary>
public sealed class ConfigApp
{
    public string? UltimoPreset { get; set; }
    public string? UltimaImpressora { get; set; }
    /// <summary>null = seguir o tema do Windows.</summary>
    public bool? TemaEscuro { get; set; }
    /// <summary>Chave "Cortar para preencher a peça" (false = imagem inteira, proporção original).</summary>
    public bool CortarParaPreencher { get; set; } = true;
    /// <summary>Chave "Espaço entre fotos".</summary>
    public bool UsarEspacamento { get; set; }
    public double EspacamentoCm { get; set; } = 0.2;
    /// <summary>Chave "Linhas de corte até a borda" (para a refiladora).</summary>
    public bool LinhasAteBorda { get; set; }
    /// <summary>Preferências do driver (DEVMODE em base64) escolhidas para cada impressora.</summary>
    public Dictionary<string, string> DriverPorImpressora { get; set; } = [];
    /// <summary>
    /// Margens físicas já lidas do driver (impressora|papel|preferências → mm). Ler do driver leva ~1 s por
    /// impressora; com isto o programa abre na hora e confere em segundo plano.
    /// </summary>
    public Dictionary<string, Margens> MargensSalvas { get; set; } = [];
    /// <summary>Seção "Opções da impressão" aberta (true) ou recolhida na lateral.</summary>
    public bool OpcoesAbertas { get; set; } // não é mais usada (a seção sempre abre recolhida); fica pelo JSON antigo
    /// <summary>Laterais recolhidas (botões « » em cima da prévia), para a prévia ficar maior.</summary>
    public bool ListaRecolhida { get; set; }
    /// <summary>Faixa de miniaturas das folhas embaixo da prévia aberta.</summary>
    public bool MiniaturasAbertas { get; set; }
    /// <summary>Linhas de corte em volta das fotos: cor (ARGB) e espessura em mm. 0 = padrão (cinza claro, 0,1 mm).</summary>
    public int CorteContornoCor { get; set; }
    public double CorteContornoMm { get; set; }
    /// <summary>Linhas de corte até a borda (refiladora): cor (ARGB) e espessura em mm. 0 = padrão.</summary>
    public int CorteBordaCor { get; set; }
    public double CorteBordaMm { get; set; }
    /// <summary>Linha impressa em volta da borda branca do adesivo (traçado da figura): desligada, cor (ARGB) e mm; 0 = padrão.</summary>
    /// <summary>Projetos abertos/salvos por último (página inicial), o mais novo primeiro.</summary>
    public List<string> Recentes { get; set; } = [];
    /// <summary>Não mostrar a página inicial ao abrir uma janela vazia.</summary>
    public bool SemPaginaInicial { get; set; }
    /// <summary>Não procurar versão nova no GitHub ao abrir (Configurações).</summary>
    public bool SemProcurarAtualizacao { get; set; }
    public bool AdesivoSemLinha { get; set; }
    public int AdesivoCor { get; set; }
    public double AdesivoMm { get; set; }
    /// <summary>Aba Recorte com a margem normal (retângulo) em vez da margem das marcas do Silhouette (padrão).</summary>
    public bool RecorteMargemNormal { get; set; }
    /// <summary>Marcas do Silhouette: "Inserir" e "Comprimento" do Studio, em mm (0 = padrão 10 e 20).</summary>
    public double SilhInsetMm { get; set; }
    public double SilhComprimentoMm { get; set; }
    public bool LateralRecolhida { get; set; }
    /// <summary>Largura (px a 100%) da lista de fotos e da lateral de tamanhos, puxadas com o mouse; 0 = padrão.</summary>
    public int LarguraLista { get; set; }
    public int LarguraLateral { get; set; }
    /// <summary>"Editar a página": peças podem ficar uma por cima da outra (padrão, como no Canva).</summary>
    public bool PermitirSobrepor { get; set; } = true;
    /// <summary>
    /// Fotos que chegam pelo Windows (botão direito, Enviar para, duplo clique) quando a janela já tem um trabalho:
    /// null = perguntar, "nova" = abrir em janela nova, "juntar" = juntar ao trabalho aberto.
    /// </summary>
    public string? ArquivosDeFora { get; set; }
    /// <summary>
    /// Correção do verso medida na folha de calibração, por impressora e modo: chave "impressora|Longa" / "impressora|Curta".
    /// </summary>
    public Dictionary<string, AjusteVerso> AjustesVerso { get; set; } = [];
    /// <summary>Versão do padrão da L3250 já aplicada (calibrações antigas das L3250 são trocadas pelo padrão uma vez).</summary>
    public int PadraoL3250Aplicado { get; set; }
    /// <summary>Molduras salvas pela pessoa ("Minhas molduras").</summary>
    public List<EstiloMoldura> MinhasMolduras { get; set; } = [];
    /// <summary>Ordem dos presets na lateral (nomes). Os que não estão na lista vão para o fim, na ordem de sempre.</summary>
    public List<string> OrdemPresets { get; set; } = [];
    /// <summary>Últimos tamanhos prontos usados (nomes), o mais novo primeiro: aparecem no painel sem abrir a lista toda.</summary>
    public List<string> TamanhosUsados { get; set; } = [];
    /// <summary>"Repetir fotos" (completar folha e multiplicar) aberto, embaixo da lista.</summary>
    public bool RepetirAberto { get; set; }

    public static string ChaveVerso(string impressora, UniaoMargem uniao) => $"{impressora}|{uniao}";

    /// <summary>
    /// Correção do verso medida na loja para a EPSON L3250 (11/12/2026): vale para toda L3250 que ainda não foi
    /// calibrada (a calibração feita na própria impressora tem prioridade).
    /// </summary>
    /// <summary>Muda a cada correção do padrão: ao subir, as calibrações salvas das L3250 dão lugar ao padrão novo.</summary>
    public const int VersaoPadraoL3250 = 1;

    /// <summary>
    /// Uma vez por versão do padrão: apaga as calibrações salvas das L3250 (antigas, feitas antes do padrão) para valer
    /// o padrão medido na loja. Calibrar e salvar depois disso continua tendo prioridade. True = mudou algo.
    /// </summary>
    public bool AplicarPadraoL3250()
    {
        if (PadraoL3250Aplicado >= VersaoPadraoL3250) return false;
        foreach (var chave in AjustesVerso.Keys.Where(k => k.Contains("L3250", StringComparison.OrdinalIgnoreCase)).ToList())
            AjustesVerso.Remove(chave);
        PadraoL3250Aplicado = VersaoPadraoL3250;
        return true;
    }

    public static AjusteVerso? VersoPadrao(string impressora, UniaoMargem uniao) =>
        impressora.Contains("L3250", StringComparison.OrdinalIgnoreCase)
            ? uniao == UniaoMargem.Longa ? new AjusteVerso(-0.5, -0.25) : new AjusteVerso(0, -0.5)
            : null;

    /// <summary>Correção do verso desta impressora e modo: a calibrada aqui ou, se não houver, a padrão do modelo.</summary>
    public AjusteVerso? VersoDe(string impressora, UniaoMargem uniao) =>
        AjustesVerso.TryGetValue(ChaveVerso(impressora, uniao), out var a) ? a : VersoPadrao(impressora, uniao);
}

/// <summary>Conteúdo do arquivo de exportação/importação de presets.</summary>
public sealed class PacotePresets
{
    public int Versao { get; set; } = 1;
    public List<Preset> Presets { get; set; } = [];
    public List<Papel> Papeis { get; set; } = [];
}

/// <summary>Lê e grava presets.json, papeis.json e config.json numa pasta (padrão: %AppData%\FotoPrint).</summary>
public sealed class Armazenamento
{
    public const string ArquivoPresets = "presets.json";
    public const string ArquivoPapeis = "papeis.json";
    public const string ArquivoConfig = "config.json";

    public static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        // Grava "×" e acentos como texto normal (arquivo legível); só lemos arquivos locais.
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() },
    };

    public static string PastaPadrao =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FotoPrint2");

    /// <summary>
    /// FotoPrint 2 (versão de teste, separada): na primeira vez, traz presets, papéis e configurações
    /// (calibração do frente e verso, impressoras...) do FotoPrint atual. Depois cada um segue o seu.
    /// </summary>
    public static void ImportarDoFotoPrintAtual()
    {
        try
        {
            var antiga = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FotoPrint");
            if (Directory.Exists(PastaPadrao) || !Directory.Exists(antiga)) return;
            Directory.CreateDirectory(PastaPadrao);
            foreach (var nome in new[] { ArquivoPresets, ArquivoPapeis, ArquivoConfig })
            {
                var origem = Path.Combine(antiga, nome);
                if (File.Exists(origem)) File.Copy(origem, Path.Combine(PastaPadrao, nome));
            }
        }
        catch { /* sem importar: começa do zero */ }
    }

    public string Pasta { get; }

    /// <summary>Problemas encontrados ao ler os arquivos (para avisar o usuário).</summary>
    public List<string> Avisos { get; } = [];

    public Armazenamento(string pasta) => Pasta = pasta;

    /// <summary>Somente os presets personalizados (os de fábrica ficam no código).</summary>
    public List<Preset> CarregarPresets()
    {
        var lista = new List<Preset>();
        foreach (var p in Ler<List<Preset>>(ArquivoPresets) ?? [])
        {
            if (p == null || string.IsNullOrWhiteSpace(p.Nome)) continue;
            p.Protegido = false;
            p.Categoria = string.IsNullOrWhiteSpace(p.Categoria) ? Catalogo.CategoriaPadrao : p.Categoria;
            p.Papel = string.IsNullOrWhiteSpace(p.Papel) ? Papel.A4.Nome : p.Papel;
            lista.Add(p);
        }
        return lista;
    }

    public void SalvarPresets(IEnumerable<Preset> presets) =>
        Gravar(ArquivoPresets, presets.Where(p => !p.Protegido).ToList());

    /// <summary>Somente os papéis personalizados (o A4 é fixo).</summary>
    public List<Papel> CarregarPapeis() =>
        (Ler<List<Papel>>(ArquivoPapeis) ?? [])
            .Where(p => p != null && !string.IsNullOrWhiteSpace(p.Nome) && p.LarguraMm > 0 && p.AlturaMm > 0)
            .Where(p => !Catalogo.EhPapelFixo(p))
            .Select(Catalogo.EmRetrato)
            .ToList();

    public void SalvarPapeis(IEnumerable<Papel> papeis) =>
        Gravar(ArquivoPapeis, papeis.Where(p => !Catalogo.EhPapelFixo(p)).ToList());

    public ConfigApp CarregarConfig() => Ler<ConfigApp>(ArquivoConfig) ?? new ConfigApp();

    public void SalvarConfig(ConfigApp config) => Gravar(ArquivoConfig, config);

    public static void Exportar(string arquivo, PacotePresets pacote) =>
        File.WriteAllText(arquivo, JsonSerializer.Serialize(pacote, Json));

    /// <exception cref="InvalidDataException">Arquivo vazio ou que não é de presets.</exception>
    public static PacotePresets Importar(string arquivo)
    {
        try
        {
            return JsonSerializer.Deserialize<PacotePresets>(File.ReadAllText(arquivo), Json)
                   ?? throw new InvalidDataException("O arquivo está vazio.");
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("O arquivo não é uma exportação de presets do FotoPrint.", ex);
        }
    }

    private T? Ler<T>(string nome) where T : class
    {
        var caminho = Path.Combine(Pasta, nome);
        if (!File.Exists(caminho)) return null;
        try
        {
            return JsonSerializer.Deserialize<T>(File.ReadAllText(caminho), Json);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            // Não perde o arquivo: guarda uma cópia e segue sem ele.
            var copia = caminho + ".corrompido";
            try { File.Copy(caminho, copia, overwrite: true); } catch (IOException) { }
            Avisos.Add($"O arquivo {nome} estava com problema e foi ignorado. Uma cópia foi guardada em {copia}.");
            return null;
        }
    }

    private void Gravar<T>(string nome, T conteudo)
    {
        Directory.CreateDirectory(Pasta);
        var caminho = Path.Combine(Pasta, nome);
        var temporario = caminho + ".tmp";
        // Grava num arquivo temporário e troca: se faltar luz no meio, o arquivo antigo continua inteiro.
        File.WriteAllText(temporario, JsonSerializer.Serialize(conteudo, Json));
        File.Move(temporario, caminho, overwrite: true);
    }
}
