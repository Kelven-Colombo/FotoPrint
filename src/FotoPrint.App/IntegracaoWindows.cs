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
    /// <summary>O mesmo item no botão direito dos PDFs (cada página vira uma imagem).</summary>
    private const string ChaveMenuPdf = @"Software\Classes\SystemFileAssociations\.pdf\shell\FotoPrint2";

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
        InstalarItem(ChaveMenu);
        InstalarItem(ChaveMenuPdf);
    }

    private static void InstalarItem(string chave)
    {
        using var k = Registry.CurrentUser.CreateSubKey(chave);
        k.SetValue("", "Imprimir com FotoPrint");
        k.SetValue("Icon", $"\"{CaminhoExe}\",0");
        // "Player": o item aparece com qualquer quantidade de arquivos selecionados
        // (sem isso, o Windows esconde o item com mais de 15 arquivos).
        k.SetValue("MultiSelectModel", "Player");
        using var comando = k.CreateSubKey("command");
        comando.SetValue("", $"\"{CaminhoExe}\" \"%1\"");
    }

    public static void RemoverMenu()
    {
        Registry.CurrentUser.DeleteSubKeyTree(ChaveMenu, throwOnMissingSubKey: false);
        Registry.CurrentUser.DeleteSubKeyTree(ChaveMenuPdf, throwOnMissingSubKey: false);
    }

    private static string? ComandoDoMenu(string chave = ChaveMenu)
    {
        using var k = Registry.CurrentUser.OpenSubKey(chave + @"\command");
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

    // ---------------- Versões antigas ----------------

    private const string ChaveItensImagem = @"Software\Classes\SystemFileAssociations\image\shell";

    /// <summary>Nome de item/atalho/tipo que é do FotoPrint ("FotoPrint", "FotoPrint2", "FotoPrint 2", "FotoPrint.Projeto"...).</summary>
    private static bool EhDoFotoPrint(string nome) => nome.StartsWith("FotoPrint", StringComparison.OrdinalIgnoreCase);

    /// <summary>Comando que abre um FotoPrint.exe (de qualquer pasta, de qualquer versão).</summary>
    private static bool AbreFotoPrint(string? comando)
    {
        int fim = comando?.IndexOf(".exe", StringComparison.OrdinalIgnoreCase) ?? -1;
        if (fim < 0) return false;
        var caminho = comando![..fim].TrimStart('"', ' ');
        return EhDoFotoPrint(caminho[(caminho.LastIndexOfAny(['\\', '/']) + 1)..]);
    }

    /// <summary>
    /// Tira o que versões antigas deixaram no Windows (o "Imprimir com FotoPrint" repetido no botão direito,
    /// atalhos antigos no "Enviar para", o tipo de projeto antigo). Se a pessoa tinha um deles, fica o desta versão
    /// no lugar: quem usava o botão direito continua com ele, uma vez só.
    /// </summary>
    private static void LimparVersoesAntigas()
    {
        bool mudou = false;

        // Botão direito: outras chaves "FotoPrint*" ou que abrem um FotoPrint.exe.
        bool tinhaMenu = false;
        string atual = ChaveMenu[(ChaveMenu.LastIndexOf('\\') + 1)..];
        using (var itens = Registry.CurrentUser.OpenSubKey(ChaveItensImagem))
        {
            foreach (var nome in itens?.GetSubKeyNames() ?? [])
            {
                if (nome.Equals(atual, StringComparison.OrdinalIgnoreCase)) continue;
                string? comando;
                using (var k = itens!.OpenSubKey(nome + @"\command")) comando = k?.GetValue("") as string;
                if (!EhDoFotoPrint(nome) && !AbreFotoPrint(comando)) continue;
                Registry.CurrentUser.DeleteSubKeyTree(ChaveItensImagem + "\\" + nome, throwOnMissingSubKey: false);
                tinhaMenu = mudou = true;
            }
        }
        if (tinhaMenu && !MenuInstalado()) InstalarMenu();

        // "Enviar para": atalhos antigos ("FotoPrint.lnk"...) ou que abrem um FotoPrint.exe.
        bool tinhaEnviar = false;
        var pastaEnviar = Path.GetDirectoryName(AtalhoEnviarPara)!;
        if (Directory.Exists(pastaEnviar))
            foreach (var lnk in Directory.GetFiles(pastaEnviar, "*.lnk"))
            {
                if (string.Equals(lnk, AtalhoEnviarPara, StringComparison.OrdinalIgnoreCase)) continue;
                if (!EhDoFotoPrint(Path.GetFileName(lnk)) && !AbreFotoPrint(DestinoDoAtalho(lnk))) continue;
                File.Delete(lnk);
                tinhaEnviar = true;
            }
        if (tinhaEnviar && !EnviarParaInstalado()) InstalarEnviarPara();

        // Duplo clique no .fotoprint apontando para o tipo de uma versão antiga.
        string? tipoDaExtensao;
        using (var ext = Registry.CurrentUser.OpenSubKey(ChaveExtensao)) tipoDaExtensao = ext?.GetValue("") as string;
        bool tinhaProjeto = false;
        using (var classes = Registry.CurrentUser.OpenSubKey(@"Software\Classes"))
            foreach (var nome in classes?.GetSubKeyNames().Where(n => EhDoFotoPrint(n) && n.EndsWith(".Projeto", StringComparison.OrdinalIgnoreCase)
                                                                 && !n.Equals(TipoProjeto, StringComparison.OrdinalIgnoreCase)) ?? [])
            {
                Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\" + nome, throwOnMissingSubKey: false);
                if (string.Equals(tipoDaExtensao, nome, StringComparison.OrdinalIgnoreCase)) tinhaProjeto = true;
                mudou = true;
            }
        if (tinhaProjeto && !ProjetoAssociado()) AssociarProjeto();

        if (mudou) AvisarExplorer();
    }

    private static string? DestinoDoAtalho(string lnk)
    {
        string? destino = null;
        try
        {
            ComShell(shell =>
            {
                dynamic atalho = shell.CreateShortcut(lnk);
                try { destino = (string)atalho.TargetPath; }
                finally { Marshal.FinalReleaseComObject(atalho); }
            });
        }
        catch { /* atalho estragado: fica como está */ }
        return destino;
    }

    /// <summary>
    /// Ao abrir: tira o que versões antigas deixaram e, se o programa mudou de pasta (ex.: versão nova em outro lugar),
    /// corrige o caminho do menu, do "Enviar para" e do duplo clique. Não instala nada que a pessoa não tinha.
    /// </summary>
    public static void AtualizarCaminhoSeMudou()
    {
        try { LimparVersoesAntigas(); }
        catch (Exception ex) { Registro.Erro("Limpar versões antigas do menu do Windows", ex); }
        try
        {
            var esperado = $"\"{CaminhoExe}\" \"%1\"";
            // Também põe o item nos PDFs para quem já tinha o das imagens (versões antes do PDF).
            if (MenuInstalado() && (!string.Equals(ComandoDoMenu(), esperado, StringComparison.OrdinalIgnoreCase)
                                    || !string.Equals(ComandoDoMenu(ChaveMenuPdf), esperado, StringComparison.OrdinalIgnoreCase)))
                InstalarMenu();
            if (EnviarParaInstalado() && !string.Equals(DestinoDoEnviarPara(), CaminhoExe, StringComparison.OrdinalIgnoreCase))
                InstalarEnviarPara();
            if (ProjetoAssociado() && !string.Equals(ComandoDoProjeto(), esperado, StringComparison.OrdinalIgnoreCase))
                AssociarProjeto();
        }
        catch { /* não impede o programa de abrir */ }
    }
}
