using Windows.Graphics.Imaging;
using Windows.Storage;
using Windows.Storage.Streams;

namespace FotoPrint.App;

/// <summary>
/// WebP (15/12/2026): o System.Drawing não lê WebP. A foto é convertida para PNG (sem perda, com a transparência e já
/// com a orientação EXIF) em %TEMP%\FotoPrint\webp e entra na lista como qualquer PNG, com o nome original.
/// Usa o leitor de imagens do Windows ("Extensões de Imagem da Web", que vem no Windows 10/11).
/// </summary>
static class ImagemWebp
{
    public static bool EhWebp(string caminho) => Path.GetExtension(caminho).Equals(".webp", StringComparison.OrdinalIgnoreCase);

    /// <summary>Converte para PNG e devolve o caminho do PNG (roda fora da tela).</summary>
    public static string ParaPng(string webp)
    {
        try { return Converter(webp).GetAwaiter().GetResult(); }
        catch (Exception ex)
        {
            throw new InvalidOperationException(
                "Não foi possível ler o WebP. Se o Windows não abre WebP, instale \"Extensões de Imagem da Web\" na Microsoft Store.", ex);
        }
    }

    private static async Task<string> Converter(string webp)
    {
        var pasta = Path.Combine(Path.GetTempPath(), "FotoPrint", "webp", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(pasta);
        var destino = Path.Combine(pasta, Path.GetFileNameWithoutExtension(webp) + ".png");
        var arquivo = await StorageFile.GetFileFromPathAsync(Path.GetFullPath(webp));
        using var entrada = await arquivo.OpenReadAsync();
        var leitor = await BitmapDecoder.CreateAsync(entrada);
        using var bitmap = await leitor.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Straight,
            new BitmapTransform(), ExifOrientationMode.RespectExifOrientation, ColorManagementMode.DoNotColorManage);
        using (var memoria = new InMemoryRandomAccessStream())
        {
            var gravador = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, memoria);
            gravador.SetSoftwareBitmap(bitmap);
            gravador.BitmapTransform.InterpolationMode = BitmapInterpolationMode.Fant;
            await gravador.FlushAsync();
            memoria.Seek(0);
            using var leitura = memoria.AsStreamForRead();
            using var saida = File.Create(destino);
            await leitura.CopyToAsync(saida);
        }
        return destino;
    }
}
