using Windows.Data.Pdf;
using Windows.Storage;
using Windows.Storage.Streams;

namespace FotoPrint.App;

/// <summary>
/// Abre PDFs: cada página vira uma imagem PNG (em %TEMP%\FotoPrint\pdf) e entra na lista como uma foto.
/// Usa o leitor de PDF que vem no Windows 10/11 (nada a instalar).
/// </summary>
static class PaginasPdf
{
    /// <summary>
    /// Resolução da leitura. 400 DPI: texto e linhas nítidos na impressora, sem pesar na memória
    /// (uma página A4 vira 3307 × 4677 px). A medida natural da página usa este valor: o PDF sai no tamanho real.
    /// </summary>
    public const double Dpi = 400;

    /// <summary>Maior lado de uma página, em pixels (página gigante, ex.: planta, é lida com menos DPI).</summary>
    private const double LadoMaximo = 9000;

    public static bool EhPdf(string caminho) => Path.GetExtension(caminho).Equals(".pdf", StringComparison.OrdinalIgnoreCase);

    /// <summary>Uma página lida: o PNG, o nome para a lista e a resolução em que foi lida.</summary>
    public sealed record Pagina(string Arquivo, string Nome, double Dpi);

    /// <summary>Lê todas as páginas (roda fora da tela). <paramref name="progresso"/> recebe (página, total).</summary>
    public static async Task<List<Pagina>> Converter(string pdf, Action<int, int>? progresso = null)
    {
        var arquivo = await StorageFile.GetFileFromPathAsync(Path.GetFullPath(pdf));
        var documento = await PdfDocument.LoadFromFileAsync(arquivo);
        int total = (int)documento.PageCount;
        var pasta = Path.Combine(Path.GetTempPath(), "FotoPrint", "pdf", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(pasta);
        var nomePdf = Path.GetFileNameWithoutExtension(pdf);
        var paginas = new List<Pagina>(total);
        for (uint i = 0; i < total; i++)
        {
            progresso?.Invoke((int)i + 1, total);
            using var pagina = documento.GetPage(i);
            // Tamanho da página em polegadas, já com o giro que o PDF pede (o Windows informa em 1/96 pol.).
            double lPol = pagina.Size.Width / 96, aPol = pagina.Size.Height / 96;
            double dpi = Math.Min(Dpi, LadoMaximo / Math.Max(lPol, aPol));
            var opcoes = new PdfPageRenderOptions
            {
                DestinationWidth = (uint)Math.Max(1, Math.Round(lPol * dpi)),
                DestinationHeight = (uint)Math.Max(1, Math.Round(aPol * dpi)),
                BackgroundColor = Windows.UI.Color.FromArgb(255, 255, 255, 255), // papel branco
                BitmapEncoderId = Windows.Graphics.Imaging.BitmapEncoder.PngEncoderId,
            };
            var destino = Path.Combine(pasta, $"{Limpar(nomePdf)} - pagina {i + 1:000}.png");
            using (var memoria = new InMemoryRandomAccessStream())
            {
                await pagina.RenderToStreamAsync(memoria, opcoes);
                memoria.Seek(0);
                using var leitura = memoria.AsStreamForRead();
                using var saida = File.Create(destino);
                await leitura.CopyToAsync(saida);
            }
            string nome = total == 1 ? $"{nomePdf}.pdf" : $"{nomePdf}.pdf · pág. {i + 1}";
            paginas.Add(new Pagina(destino, nome, dpi));
        }
        return paginas;
    }

    /// <summary>Apaga as páginas lidas e as fotos editadas há mais de um dia (a pasta temporária não cresce para sempre).</summary>
    public static void LimparAntigas()
    {
        try
        {
            foreach (var sub in new[] { "pdf", "webp", "editar" })
            {
                var raiz = new DirectoryInfo(Path.Combine(Path.GetTempPath(), "FotoPrint", sub));
                if (!raiz.Exists) continue;
                foreach (var d in raiz.EnumerateDirectories().Where(d => d.LastWriteTime < DateTime.Now.AddDays(-1)))
                    try { d.Delete(recursive: true); } catch { /* em uso: fica para a próxima */ }
            }
        }
        catch { /* não impede o programa de abrir */ }
    }

    private static string Limpar(string nome)
    {
        foreach (var c in Path.GetInvalidFileNameChars()) nome = nome.Replace(c, '_');
        return nome.Length > 60 ? nome[..60] : nome;
    }
}
