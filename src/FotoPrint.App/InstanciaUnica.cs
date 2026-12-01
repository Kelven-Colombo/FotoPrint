using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;

namespace FotoPrint.App;

/// <summary>
/// O Explorer abre um processo por arquivo. O primeiro vira o "principal" (Mutex) e escuta num Named Pipe;
/// os outros mandam os caminhos para ele e fecham. Assim tudo cai numa janela só.
/// </summary>
static class InstanciaUnica
{
    private static readonly string Nome = "FotoPrint2-MC-" + string.Concat(Environment.UserName.Where(char.IsLetterOrDigit));
    private static bool _escutando;

    /// <summary>Devolve o Mutex se este processo for o principal; null se já houver outro aberto.</summary>
    public static Mutex? TentarSerPrincipal()
    {
        var mutex = new Mutex(initiallyOwned: true, @"Local\" + Nome, out bool criado);
        if (criado) return mutex;
        mutex.Dispose();
        return null;
    }

    /// <summary>Manda os arquivos para a janela já aberta. False se não conseguiu falar com ela.</summary>
    public static bool EnviarParaPrincipal(string[] arquivos)
    {
        // Este processo foi aberto pelo usuário (Explorer), então pode liberar a outra janela para vir à frente.
        AllowSetForegroundWindow(-1 /* ASFW_ANY */);
        var caminhos = arquivos.Select(a => { try { return Path.GetFullPath(a); } catch { return a; } }).ToList();

        for (int tentativa = 0; tentativa < 60; tentativa++)
        {
            try
            {
                using var cliente = new NamedPipeClientStream(".", Nome, PipeDirection.Out, PipeOptions.CurrentUserOnly);
                cliente.Connect(250);
                using var escritor = new StreamWriter(cliente, new UTF8Encoding(false));
                foreach (var c in caminhos) escritor.WriteLine(c);
                escritor.Flush();
                return true;
            }
            catch (TimeoutException) { }
            catch (IOException) { Thread.Sleep(100); }
            catch (UnauthorizedAccessException) { return false; }
        }
        return false;
    }

    /// <summary>Começa a receber arquivos de outras instâncias (em segundo plano). Só liga uma vez.</summary>
    public static void Escutar(Action<string[]> aoReceber, CancellationToken cancelar)
    {
        if (_escutando) return;
        _escutando = true;
        Task.Run(async () =>
        {
            while (!cancelar.IsCancellationRequested)
            {
                try
                {
                    using var servidor = new NamedPipeServerStream(Nome, PipeDirection.In,
                        NamedPipeServerStream.MaxAllowedServerInstances, PipeTransmissionMode.Byte,
                        PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                    await servidor.WaitForConnectionAsync(cancelar);
                    using var leitor = new StreamReader(servidor, Encoding.UTF8);
                    var lista = new List<string>();
                    while (await leitor.ReadLineAsync(cancelar) is string linha)
                        if (linha.Length > 0) lista.Add(linha);
                    aoReceber([.. lista]);
                }
                catch (OperationCanceledException) { break; }
                catch (IOException) { /* cliente desistiu no meio: espera o próximo */ }
                catch (ObjectDisposedException) { break; }
            }
        });
    }

    [DllImport("user32.dll")]
    private static extern bool AllowSetForegroundWindow(int dwProcessId);
}
