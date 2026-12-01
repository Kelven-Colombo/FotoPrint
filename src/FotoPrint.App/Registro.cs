namespace FotoPrint.App;

/// <summary>Anota erros em %TEMP%\FotoPrint\erros.log (para investigar problemas que aconteceram na loja).</summary>
static class Registro
{
    public static string Arquivo => Path.Combine(Path.GetTempPath(), "FotoPrint", "erros.log");

    public static void Erro(string onde, Exception ex)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Arquivo)!);
            File.AppendAllText(Arquivo, $"[{DateTime.Now:dd/MM/yyyy HH:mm:ss}] {onde}: {ex}\r\n\r\n");
        }
        catch { /* registrar nunca pode derrubar o programa */ }
    }
}
