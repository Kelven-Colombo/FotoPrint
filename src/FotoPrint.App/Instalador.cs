using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace FotoPrint.App;

/// <summary>
/// Instalador sem programa de fora: o próprio FotoPrint.exe, copiado com o nome "FotoPrint-Instalar.exe" (ou aberto com
/// --instalar), mostra a tela de instalação. Instala só para o usuário (sem administrador) em
/// %LOCALAPPDATA%\Programs\FotoPrint, cria os atalhos, registra no "Aplicativos instalados" do Windows e liga a integração
/// escolhida (rodando o exe instalado com --integrar, para os caminhos ficarem certos). O exe instalado desinstala com
/// --desinstalar. Teste: a variável FOTOPRINT_INSTALAR_TESTE = pasta troca a pasta, os atalhos e a chave do registro.
/// </summary>
static class Instalador
{
    private static string? PastaTeste => Environment.GetEnvironmentVariable("FOTOPRINT_INSTALAR_TESTE") is { Length: > 0 } p ? p : null;

    public static string Pasta => PastaTeste is { } t ? Path.Combine(t, "programa")
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "FotoPrint");
    public static string ExeInstalado => Path.Combine(Pasta, "FotoPrint.exe");
    private static string PastaMenuIniciar => PastaTeste is { } t ? Path.Combine(t, "menu")
        : Environment.GetFolderPath(Environment.SpecialFolder.Programs);
    private static string PastaAreaDeTrabalho => PastaTeste is { } t ? Path.Combine(t, "area")
        : Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
    public static string AtalhoMenu => Path.Combine(PastaMenuIniciar, "FotoPrint.lnk");
    public static string AtalhoAreaDeTrabalho => Path.Combine(PastaAreaDeTrabalho, "FotoPrint.lnk");
    private static string ChaveDesinstalar => @"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + (PastaTeste != null ? "FotoPrint2-Teste" : "FotoPrint2");

    public static string Versao
    {
        get
        {
            var v = typeof(Instalador).Assembly.GetName().Version;
            return v == null ? "" : $"{v.Major}.{v.Minor}.{v.Build}";
        }
    }

    /// <summary>Versão do FotoPrint já instalado (null = não instalado).</summary>
    public static string? VersaoInstalada()
    {
        if (!File.Exists(ExeInstalado)) return null;
        try
        {
            var info = FileVersionInfo.GetVersionInfo(ExeInstalado);
            return $"{info.FileMajorPart}.{info.FileMinorPart}.{info.FileBuildPart}";
        }
        catch { return "?"; }
    }

    /// <summary>Trata os modos do instalador. True = era um deles (o programa normal não abre).</summary>
    public static bool Tratar(string[] args)
    {
        string primeiro = args.Length > 0 ? args[0].ToLowerInvariant() : "";
        string nome = Path.GetFileNameWithoutExtension(Environment.ProcessPath ?? "").ToLowerInvariant();
        bool instalar = primeiro == "--instalar" || (args.Length == 0 && (nome.Contains("instalar") || nome.Contains("setup")));
        if (primeiro == "--integrar") { Integrar(args.Length > 1 ? args[1] : ""); return true; }
        if (primeiro == "--atualizar" && args.Length >= 3)
        {
            // Atualização com um clique (Atualizacao.cs): este é o instalador NOVO, baixado pelo FotoPrint antigo.
            ApplicationConfiguration.Initialize();
            Tema.Definir(Tema.WindowsEstaEscuro());
            Atualizacao.Aplicar(args[1], int.TryParse(args[2], out var pid) ? pid : 0, abrir: !args.Contains("--nao-abrir"));
            return true;
        }
        if (!instalar && primeiro != "--desinstalar") return false;
        if (instalar && args.Contains("--silencioso")) { InstalarSilencioso(); return true; }

        ApplicationConfiguration.Initialize();
        Tema.Definir(Tema.WindowsEstaEscuro());
        if (instalar) Application.Run(new InstaladorForm());
        else Desinstalar(silencioso: args.Contains("--silencioso"));
        return true;
    }

    /// <summary>
    /// --instalar --silencioso (usado pelo MC Launcher): instala sem tela. Na primeira vez liga o que a tela liga por padrão
    /// (botão direito e duplo clique no projeto); depois só troca o programa e mantém a integração como a pessoa deixou.
    /// Não mexe no atalho da área de trabalho. Código de saída 0 = instalado; 1 = erro (vai para o erros.log).
    /// </summary>
    private static void InstalarSilencioso()
    {
        try
        {
            bool primeiraVez = VersaoInstalada() == null;
            Instalar(areaDeTrabalho: null, menu: primeiraVez, projeto: primeiraVez, enviarPara: false, _ => { });
            Environment.ExitCode = 0;
        }
        catch (Exception ex) { Registro.Erro("Instalar sem tela", ex); Environment.ExitCode = 1; }
    }

    /// <summary>Roda no exe INSTALADO: liga a integração com o caminho dele.</summary>
    private static void Integrar(string lista)
    {
        foreach (var parte in lista.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            try
            {
                switch (parte)
                {
                    case "menu": IntegracaoWindows.InstalarMenu(); break;
                    case "projeto": IntegracaoWindows.AssociarProjeto(); break;
                    case "enviar": IntegracaoWindows.InstalarEnviarPara(); break;
                }
            }
            catch (Exception ex) { Registro.Erro("Integrar " + parte, ex); }
        }
        try { IntegracaoWindows.AtualizarCaminhoSeMudou(); } catch { }
    }

    /// <summary>FotoPrint aberto a partir da pasta instalada (não dá para trocar o arquivo com ele aberto).</summary>
    public static bool InstaladoAberto()
    {
        int eu = Environment.ProcessId;
        foreach (var p in Process.GetProcessesByName("FotoPrint"))
        {
            try
            {
                if (p.Id != eu && string.Equals(p.MainModule?.FileName, ExeInstalado, StringComparison.OrdinalIgnoreCase)) return true;
            }
            catch { /* processo de outro usuário: não é este */ }
            finally { p.Dispose(); }
        }
        return false;
    }

    /// <param name="areaDeTrabalho">null = não mexe no atalho da área de trabalho.</param>
    /// <param name="progresso">Texto de cada etapa (para a tela).</param>
    public static void Instalar(bool? areaDeTrabalho, bool menu, bool projeto, bool enviarPara, Action<string> progresso)
    {
        progresso("Copiando o programa…");
        Directory.CreateDirectory(Pasta);
        var origem = Environment.ProcessPath ?? throw new InvalidOperationException("Não achei o instalador.");
        var temporario = ExeInstalado + ".novo";
        File.Copy(origem, temporario, overwrite: true);
        File.Move(temporario, ExeInstalado, overwrite: true);

        progresso("Criando os atalhos…");
        Directory.CreateDirectory(PastaMenuIniciar);
        CriarAtalho(AtalhoMenu);
        if (areaDeTrabalho == true) { Directory.CreateDirectory(PastaAreaDeTrabalho); CriarAtalho(AtalhoAreaDeTrabalho); }
        else if (areaDeTrabalho == false && File.Exists(AtalhoAreaDeTrabalho)) File.Delete(AtalhoAreaDeTrabalho);

        progresso("Registrando no Windows…");
        using (var k = Registry.CurrentUser.CreateSubKey(ChaveDesinstalar))
        {
            k.SetValue("DisplayName", "FotoPrint");
            k.SetValue("DisplayVersion", Versao);
            k.SetValue("Publisher", "MC Serviços");
            k.SetValue("DisplayIcon", ExeInstalado + ",0");
            k.SetValue("InstallLocation", Pasta);
            k.SetValue("UninstallString", $"\"{ExeInstalado}\" --desinstalar");
            k.SetValue("QuietUninstallString", $"\"{ExeInstalado}\" --desinstalar --silencioso");
            k.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"));
            k.SetValue("EstimatedSize", (int)(new FileInfo(ExeInstalado).Length / 1024), RegistryValueKind.DWord);
            k.SetValue("NoModify", 1, RegistryValueKind.DWord);
            k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        }

        var integrar = new List<string>();
        if (menu) integrar.Add("menu");
        if (projeto) integrar.Add("projeto");
        if (enviarPara) integrar.Add("enviar");
        if (PastaTeste == null)
        {
            progresso("Ligando o botão direito e o duplo clique…");
            using var p = Process.Start(new ProcessStartInfo(ExeInstalado, $"--integrar {string.Join(',', integrar.DefaultIfEmpty("nada"))}") { UseShellExecute = false });
            p?.WaitForExit(30000);
        }
    }

    /// <summary>Depois de atualizar: se o exe trocado é o instalado, a versão em "Aplicativos instalados" acompanha.</summary>
    public static void AtualizarRegistro(string exeTrocado)
    {
        if (!string.Equals(Path.GetFullPath(exeTrocado), Path.GetFullPath(ExeInstalado), StringComparison.OrdinalIgnoreCase)) return;
        using var k = Registry.CurrentUser.OpenSubKey(ChaveDesinstalar, writable: true);
        if (k == null) return;
        k.SetValue("DisplayVersion", Versao);
        k.SetValue("EstimatedSize", (int)(new FileInfo(ExeInstalado).Length / 1024), RegistryValueKind.DWord);
    }

    private static void CriarAtalho(string arquivo)
    {
        var tipo = Type.GetTypeFromProgID("WScript.Shell") ?? throw new InvalidOperationException("O Windows Script Host não está disponível neste PC.");
        dynamic shell = Activator.CreateInstance(tipo)!;
        try
        {
            dynamic atalho = shell.CreateShortcut(arquivo);
            try
            {
                atalho.TargetPath = ExeInstalado;
                atalho.WorkingDirectory = Pasta;
                atalho.Description = "FotoPrint: impressão de fotos em layouts";
                atalho.IconLocation = ExeInstalado + ",0";
                atalho.Save();
            }
            finally { Marshal.FinalReleaseComObject(atalho); }
        }
        finally { Marshal.FinalReleaseComObject(shell); }
    }

    /// <summary>Roda no exe instalado (Aplicativos instalados → Desinstalar).</summary>
    private static void Desinstalar(bool silencioso)
    {
        bool apagarDados = false;
        if (!silencioso)
        {
            var sim = new TaskDialogButton("Desinstalar");
            var apagar = new TaskDialogVerificationCheckBox("Apagar também as configurações, os tamanhos criados e os modelos");
            var pagina = new TaskDialogPage
            {
                Caption = "FotoPrint",
                Heading = "Desinstalar o FotoPrint?",
                Text = "Tira o programa, os atalhos e o \"Imprimir com FotoPrint\" do botão direito.\n" +
                       "Os projetos .fotoprint que você salvou não são apagados.",
                Icon = TaskDialogIcon.Warning,
                Buttons = { sim, TaskDialogButton.Cancel },
                DefaultButton = TaskDialogButton.Cancel,
                Verification = apagar,
            };
            if (TaskDialog.ShowDialog(pagina) != sim) return;
            apagarDados = apagar.Checked;
            while (InstaladoAberto())
            {
                var tentar = new TaskDialogButton("Tentar de novo");
                var r = TaskDialog.ShowDialog(new TaskDialogPage
                {
                    Caption = "FotoPrint",
                    Heading = "Feche o FotoPrint primeiro",
                    Text = "O FotoPrint está aberto. Feche todas as janelas dele e clique em \"Tentar de novo\".",
                    Icon = TaskDialogIcon.Information,
                    Buttons = { tentar, TaskDialogButton.Cancel },
                });
                if (r != tentar) return;
            }
        }

        void Tentar(string oque, Action a) { try { a(); } catch (Exception ex) { Registro.Erro("Desinstalar: " + oque, ex); } }
        if (PastaTeste == null)
        {
            Tentar("menu", IntegracaoWindows.RemoverMenu);
            Tentar("projeto", IntegracaoWindows.DesassociarProjeto);
            Tentar("programa padrão", IntegracaoWindows.RemoverProgramaPadrao);
            Tentar("enviar para", IntegracaoWindows.RemoverEnviarPara);
        }
        Tentar("atalho do menu", () => { if (File.Exists(AtalhoMenu)) File.Delete(AtalhoMenu); });
        Tentar("atalho da área de trabalho", () => { if (File.Exists(AtalhoAreaDeTrabalho)) File.Delete(AtalhoAreaDeTrabalho); });
        Tentar("registro", () => Registry.CurrentUser.DeleteSubKeyTree(ChaveDesinstalar, throwOnMissingSubKey: false));
        if (apagarDados && PastaTeste == null)
            Tentar("dados", () => { if (Directory.Exists(FotoPrint.Core.Armazenamento.PastaPadrao)) Directory.Delete(FotoPrint.Core.Armazenamento.PastaPadrao, true); });

        // O exe que está rodando é o da pasta: quem apaga a pasta é o cmd, depois que este processo fecha.
        Tentar("pasta", () => Process.Start(new ProcessStartInfo("cmd.exe",
            $"/c ping -n 3 127.0.0.1 >nul & rmdir /s /q \"{Pasta}\"")
        { CreateNoWindow = true, UseShellExecute = false, WindowStyle = ProcessWindowStyle.Hidden }));

        if (!silencioso)
            TaskDialog.ShowDialog(new TaskDialogPage
            {
                Caption = "FotoPrint",
                Heading = "O FotoPrint foi desinstalado",
                Text = apagarDados ? "Programa e configurações apagados." : "As configurações, os tamanhos e os modelos ficaram guardados para quando instalar de novo.",
                Icon = TaskDialogIcon.ShieldSuccessGreenBar,
            });
    }
}

/// <summary>A tela do instalador, nas cores do FotoPrint.</summary>
sealed class InstaladorForm : Form
{
    private readonly Interruptor _swArea, _swMenu, _swProjeto, _swEnviar, _swAbrir;
    private readonly Botao _btnInstalar, _btnCancelar;
    private readonly Label _status, _titulo, _texto;
    private readonly Panel _opcoes;
    private bool _pronto;
    private Control[] _escondidosNoFim = [];

    public InstaladorForm()
    {
        string? instalada = Instalador.VersaoInstalada();
        Text = "Instalar o FotoPrint";
        Icon = Tema.Icone;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        Font = Tema.Fonte(10);
        ClientSize = new Size(600, 560);

        var cabeca = new Panel { Dock = DockStyle.Top, Height = 160 };
        cabeca.Paint += (_, e) => PintarCabeca(e.Graphics, cabeca);
        _titulo = new Label { AutoSize = false, Bounds = new Rectangle(128, 40, 440, 40), Font = Tema.Fonte(20, FontStyle.Bold), BackColor = Color.Transparent };
        _texto = new Label { AutoSize = false, Bounds = new Rectangle(130, 82, 450, 70), Tag = "secundario", BackColor = Color.Transparent };
        _titulo.Text = instalada == null ? "Instalar o FotoPrint" : "Atualizar o FotoPrint";
        _texto.Text = instalada == null
            ? $"Versão {Instalador.Versao} · MC Serviços\nInstala só para o seu usuário, sem pedir senha de administrador."
            : $"Instalada: {instalada}  →  nova: {Instalador.Versao}\nSuas configurações, tamanhos e modelos continuam.";
        cabeca.Controls.AddRange([_titulo, _texto]);

        _opcoes = new Panel { Dock = DockStyle.Fill, Padding = new Padding(28, 6, 28, 0) };
        var lista = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        Interruptor Opcao(string texto, bool ligado)
        {
            var sw = new Interruptor { Text = texto, Checked = ligado, Margin = new Padding(0, 0, 0, 10) };
            lista.Controls.Add(sw);
            return sw;
        }
        var rotuloOpcoes = new Label { Text = "Opções", AutoSize = true, Font = Tema.Fonte(11, FontStyle.Bold), Margin = new Padding(0, 0, 0, 12) };
        lista.Controls.Add(rotuloOpcoes);
        _swArea = Opcao("Atalho na área de trabalho", true);
        _swMenu = Opcao("Botão direito nas fotos e PDFs → \"Imprimir com FotoPrint\"", true);
        _swProjeto = Opcao("Abrir projetos .fotoprint com duplo clique", true);
        _swEnviar = Opcao("Item \"FotoPrint\" no \"Enviar para\"", false);
        var rotuloPasta = new Label
        {
            Text = $"Pasta: {Instalador.Pasta}\nTambém aparece no menu Iniciar e em \"Aplicativos instalados\" (para desinstalar).",
            AutoSize = true, MaximumSize = new Size(540, 0), Tag = "secundario", Font = Tema.Fonte(8.5f), Margin = new Padding(0, 8, 0, 0),
        };
        lista.Controls.Add(rotuloPasta);
        _escondidosNoFim = [rotuloOpcoes, rotuloPasta];
        _swAbrir = new Interruptor { Text = "Abrir o FotoPrint agora", Checked = true, Visible = false, Margin = new Padding(0, 4, 0, 0) };
        lista.Controls.Add(_swAbrir);
        _opcoes.Controls.Add(lista);

        var rodape = new Panel { Dock = DockStyle.Bottom, Height = 84, Padding = new Padding(28, 14, 28, 22) };
        _status = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Tag = "secundario" };
        _btnInstalar = new Botao { Text = instalada == null ? "⭳  Instalar" : "⭳  Atualizar", Width = 150, Height = 46, Dock = DockStyle.Right, Estilo = EstiloBotao.Primario };
        _btnCancelar = new Botao { Text = "Cancelar", Width = 110, Height = 46, Dock = DockStyle.Right };
        var vao = new Panel { Width = 10, Dock = DockStyle.Right };
        rodape.Controls.AddRange([_status, _btnCancelar, vao, _btnInstalar]);
        _btnCancelar.Click += (_, _) => Close();
        _btnInstalar.Click += async (_, _) => await Clicou();

        Controls.Add(_opcoes);
        Controls.Add(rodape);
        Controls.Add(cabeca);
        AcceptButton = _btnInstalar;
        Tema.Escalar(this);
        Tema.Aplicar(this);
        // Tema.Aplicar põe o fundo nos rótulos: na cabeça, quem pinta é o painel.
        _titulo.BackColor = _texto.BackColor = Color.Transparent;
    }

    private void PintarCabeca(Graphics g, Control c)
    {
        var p = Tema.Atual;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using (var fundo = new System.Drawing.Drawing2D.LinearGradientBrush(c.ClientRectangle,
                   Tema.Misturar(p.Fundo, p.Principal, p.Escuro ? 0.28f : 0.12f), p.Fundo, 90f))
            g.FillRectangle(fundo, c.ClientRectangle);
        // Ícone grande num cartão.
        var r = new RectangleF(Tema.E(30), Tema.E(34), Tema.E(80), Tema.E(80));
        Tema.DesenharBloco(g, r, Tema.E(20), p.Superficie, p.BordaCartao);
        if (Tema.Icone is { } icone)
        {
            using var grande = new Icon(icone, 64, 64);
            g.DrawIcon(grande, Rectangle.Round(RectangleF.Inflate(r, -Tema.E(8), -Tema.E(8))));
        }
        using var linha = new Pen(p.BordaCartao);
        g.DrawLine(linha, 0, c.Height - 1, c.Width, c.Height - 1);
    }

    private async Task Clicou()
    {
        if (_pronto)
        {
            if (_swAbrir.Checked)
                try { Process.Start(new ProcessStartInfo(Instalador.ExeInstalado) { UseShellExecute = true, WorkingDirectory = Instalador.Pasta }); }
                catch (Exception ex) { Registro.Erro("Abrir depois de instalar", ex); }
            Close();
            return;
        }
        if (Instalador.InstaladoAberto())
        {
            _status.Text = "Feche o FotoPrint (todas as janelas) e clique de novo.";
            _status.ForeColor = Tema.Atual.Perigo;
            return;
        }
        _btnInstalar.Enabled = _btnCancelar.Enabled = false;
        foreach (var sw in new[] { _swArea, _swMenu, _swProjeto, _swEnviar }) sw.Enabled = false;
        _status.ForeColor = Tema.Atual.TextoSecundario;
        bool area = _swArea.Checked, menu = _swMenu.Checked, projeto = _swProjeto.Checked, enviar = _swEnviar.Checked;
        try
        {
            await Task.Run(() => Instalador.Instalar(area, menu, projeto, enviar, t => BeginInvoke(() => _status.Text = t)));
        }
        catch (Exception ex)
        {
            Registro.Erro("Instalar", ex);
            _status.Text = "Não deu para instalar: " + ex.Message;
            _status.ForeColor = Tema.Atual.Perigo;
            _btnInstalar.Enabled = _btnCancelar.Enabled = true;
            foreach (var sw in new[] { _swArea, _swMenu, _swProjeto, _swEnviar }) sw.Enabled = true;
            return;
        }
        _pronto = true;
        _titulo.Text = "Pronto!";
        _texto.Text = "O FotoPrint está instalado. Abra pelo menu Iniciar" + (area ? " ou pelo atalho na área de trabalho." : ".")
                      + "\nEste instalador já pode ser apagado.";
        foreach (var sw in new[] { _swArea, _swMenu, _swProjeto, _swEnviar }) sw.Visible = false;
        foreach (var c in _escondidosNoFim) c.Visible = false;
        _swAbrir.Visible = true;
        _status.Text = "";
        _btnCancelar.Visible = false;
        _btnInstalar.Text = "✔  Concluir";
        _btnInstalar.Enabled = true;
        _btnInstalar.Focus();
    }
}
