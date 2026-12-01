using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace FotoPrint.App;

/// <summary>
/// "Imprimir com FotoPrint" no menu do botão direito das imagens e no "Enviar para".
/// Tudo no usuário atual (HKCU / pasta SendTo): não precisa de administrador.
/// </summary>
static class IntegracaoWindows
{
    // "image" = todos os tipos de imagem que o Windows conhece (jpg, png, bmp, gif, tif...).
    private const string ChaveMenu = @"Software\Classes\SystemFileAssociations\image\shell\FotoPrint2";

    public static string CaminhoExe => Environment.ProcessPath ?? Application.ExecutablePath;

    private static string AtalhoEnviarPara =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.SendTo), "FotoPrint 2.lnk");

    // ---------------- Menu do botão direito ----------------

    public static bool MenuInstalado()
    {
        using var k = Registry.CurrentUser.OpenSubKey(ChaveMenu);
        return k != null;
    }

    public static void InstalarMenu()
    {
        using var k = Registry.CurrentUser.CreateSubKey(ChaveMenu);
        k.SetValue("", "Imprimir com FotoPrint");
        k.SetValue("Icon", $"\"{CaminhoExe}\",0");
        // "Player": o item aparece com qualquer quantidade de arquivos selecionados
        // (sem isso, o Windows esconde o item com mais de 15 arquivos).
        k.SetValue("MultiSelectModel", "Player");
        using var comando = k.CreateSubKey("command");
        comando.SetValue("", $"\"{CaminhoExe}\" \"%1\"");
    }

    public static void RemoverMenu() => Registry.CurrentUser.DeleteSubKeyTree(ChaveMenu, throwOnMissingSubKey: false);

    private static string? ComandoDoMenu()
    {
        using var k = Registry.CurrentUser.OpenSubKey(ChaveMenu + @"\command");
        return k?.GetValue("") as string;
    }

    // ---------------- Abrir projetos .fotoprint com duplo clique ----------------

    private const string ChaveExtensao = @"Software\Classes\.fotoprint";
    private const string TipoProjeto = "FotoPrint2.Projeto";
    private const string ChaveTipo = @"Software\Classes\" + TipoProjeto;

    public static bool ProjetoAssociado()
    {
        using var k = Registry.CurrentUser.OpenSubKey(ChaveTipo + @"\shell\open\command");
        return k != null;
    }

    public static void AssociarProjeto()
    {
        using (var ext = Registry.CurrentUser.CreateSubKey(ChaveExtensao))
            ext.SetValue("", TipoProjeto);
        using (var tipo = Registry.CurrentUser.CreateSubKey(ChaveTipo))
        {
            tipo.SetValue("", "Projeto do FotoPrint");
            using (var icone = tipo.CreateSubKey("DefaultIcon")) icone.SetValue("", $"\"{CaminhoExe}\",0");
            using var comando = tipo.CreateSubKey(@"shell\open\command");
            comando.SetValue("", $"\"{CaminhoExe}\" \"%1\"");
        }
        AvisarExplorer();
    }

    public static void DesassociarProjeto()
    {
        Registry.CurrentUser.DeleteSubKeyTree(ChaveTipo, throwOnMissingSubKey: false);
        using (var ext = Registry.CurrentUser.OpenSubKey(ChaveExtensao))
        {
            // Só apaga a extensão se ela ainda aponta para o FotoPrint.
            if (ext?.GetValue("") as string != TipoProjeto) { AvisarExplorer(); return; }
        }
        Registry.CurrentUser.DeleteSubKeyTree(ChaveExtensao, throwOnMissingSubKey: false);
        AvisarExplorer();
    }

    private static string? ComandoDoProjeto()
    {
        using var k = Registry.CurrentUser.OpenSubKey(ChaveTipo + @"\shell\open\command");
        return k?.GetValue("") as string;
    }

    /// <summary>Faz o Explorer atualizar os ícones e a associação na hora.</summary>
    private static void AvisarExplorer() => SHChangeNotify(0x08000000 /* SHCNE_ASSOCCHANGED */, 0, IntPtr.Zero, IntPtr.Zero);

    [DllImport("shell32.dll")]
    private static extern void SHChangeNotify(int eventId, uint flags, IntPtr item1, IntPtr item2);

    // ---------------- Enviar para ----------------

    public static bool EnviarParaInstalado() => File.Exists(AtalhoEnviarPara);

    public static void InstalarEnviarPara()
    {
        ComShell(shell =>
        {
            dynamic atalho = shell.CreateShortcut(AtalhoEnviarPara);
            try
            {
                atalho.TargetPath = CaminhoExe;
                atalho.WorkingDirectory = Path.GetDirectoryName(CaminhoExe);
                atalho.Description = "Imprimir com FotoPrint";
                atalho.IconLocation = CaminhoExe + ",0";
                atalho.Save();
            }
            finally { Marshal.FinalReleaseComObject(atalho); }
        });
    }

    public static void RemoverEnviarPara()
    {
        if (File.Exists(AtalhoEnviarPara)) File.Delete(AtalhoEnviarPara);
    }

    private static string? DestinoDoEnviarPara()
    {
        string? destino = null;
        ComShell(shell =>
        {
            dynamic atalho = shell.CreateShortcut(AtalhoEnviarPara);
            try { destino = (string)atalho.TargetPath; }
            finally { Marshal.FinalReleaseComObject(atalho); }
        });
        return destino;
    }

    private static void ComShell(Action<dynamic> acao)
    {
        var tipo = Type.GetTypeFromProgID("WScript.Shell")
                   ?? throw new InvalidOperationException("O Windows Script Host não está disponível neste PC.");
        dynamic shell = Activator.CreateInstance(tipo)!;
        try { acao(shell); }
        finally { Marshal.FinalReleaseComObject(shell); }
    }

    /// <summary>
    /// Se o programa mudou de pasta (ex.: versão nova instalada em outro lugar), corrige o caminho
    /// do menu e do "Enviar para" que já estavam instalados. Não instala nada que não estava.
    /// </summary>
    public static void AtualizarCaminhoSeMudou()
    {
        try
        {
            var esperado = $"\"{CaminhoExe}\" \"%1\"";
            if (MenuInstalado() && !string.Equals(ComandoDoMenu(), esperado, StringComparison.OrdinalIgnoreCase))
                InstalarMenu();
            if (EnviarParaInstalado() && !string.Equals(DestinoDoEnviarPara(), CaminhoExe, StringComparison.OrdinalIgnoreCase))
                InstalarEnviarPara();
            if (ProjetoAssociado() && !string.Equals(ComandoDoProjeto(), esperado, StringComparison.OrdinalIgnoreCase))
                AssociarProjeto();
        }
        catch { /* não impede o programa de abrir */ }
    }
}
