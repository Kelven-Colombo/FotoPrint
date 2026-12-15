namespace FotoPrint.App;

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        // "FotoPrint-Instalar.exe" (ou --instalar), --desinstalar e --integrar: o instalador (Instalador.cs).
        if (Instalador.Tratar(args)) return;

        // Já tem o FotoPrint aberto? Manda os arquivos para ele (ele decide a janela) e fecha.
        using var mutex = InstanciaUnica.TentarSerPrincipal();
        if (mutex == null && InstanciaUnica.EnviarParaPrincipal(args))
            return;

        ApplicationConfiguration.Initialize();
        FotoPrint.Core.Armazenamento.ImportarDoFotoPrintAtual();
        // Conferir o menu do botão direito/"Enviar para" é lento (COM): roda fora da tela, sem atrasar a abertura.
        _ = Task.Run(IntegracaoWindows.AtualizarCaminhoSeMudou);
        // Páginas de PDF lidas em outros dias (só a 1ª instância: nenhuma janela está usando).
        if (mutex != null) _ = Task.Run(PaginasPdf.LimparAntigas);

        // Várias janelas (trabalhos independentes) no mesmo processo.
        var janelas = new Janelas(args);
        using var cancelar = new CancellationTokenSource();
        if (mutex != null)
            InstanciaUnica.Escutar(janelas.Receber, cancelar.Token);

        Application.Run(janelas);
        cancelar.Cancel();
    }
}
