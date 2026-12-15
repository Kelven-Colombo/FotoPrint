using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Win32;

namespace FotoPrint.App;

/// <summary>Versão nova publicada no GitHub (o instalador dela).</summary>
sealed record NovaVersao(Version Versao, string Url, long Tamanho, string Notas)
{
    public string Texto => $"{Versao.Major}.{Versao.Minor}.{Versao.Build}";
}

/// <summary>
/// Atualização com um clique: ao abrir, confere a última versão publicada no GitHub (o repositório é público, sem login);
/// havendo uma mais nova, aparece "Atualizar" no cabeçalho. Clicar baixa o FotoPrint-Instalar.exe para %TEMP%, fecha as
/// janelas e roda o instalador com --atualizar (Instalador.cs), que espera o programa fechar, troca o exe NO MESMO LUGAR
/// (instalado ou solto) e abre de novo.
/// </summary>
static class Atualizacao
{
    private const string Api = "https://api.github.com/repos/Kelven-Colombo/FotoPrint/releases/latest";
    private const string NomeInstalador = "FotoPrint-Instalar.exe";
    public static string PastaDownload => Path.Combine(Path.GetTempPath(), "FotoPrint", "atualizacao");

    public static Version VersaoAtual =>
        Environment.GetEnvironmentVariable("FOTOPRINT_VERSAO_TESTE") is { } t && Version.TryParse(t, out var v) ? v
        : typeof(Atualizacao).Assembly.GetName().Version ?? new Version(0, 0);

    private static HttpClient NovoCliente(TimeSpan tempo)
    {
        var c = new HttpClient { Timeout = tempo };
        c.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("FotoPrint-Atualizador", "1.0"));
        c.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        return c;
    }

    /// <summary>A versão publicada, se for mais nova que esta. Null = já está em dia, sem internet ou erro.</summary>
    public static async Task<NovaVersao?> Procurar()
    {
        try
        {
            using var cliente = NovoCliente(TimeSpan.FromSeconds(12));
            using var json = JsonDocument.Parse(await cliente.GetStringAsync(Api));
            var raiz = json.RootElement;
            var tag = raiz.GetProperty("tag_name").GetString() ?? "";
            if (!Version.TryParse(tag.TrimStart('v', 'V'), out var versao)) return null;
            versao = new Version(versao.Major, versao.Minor, Math.Max(0, versao.Build));
            var atual = VersaoAtual;
            if (versao <= new Version(atual.Major, atual.Minor, Math.Max(0, atual.Build))) return null;
            foreach (var a in raiz.GetProperty("assets").EnumerateArray())
            {
                if (!string.Equals(a.GetProperty("name").GetString(), NomeInstalador, StringComparison.OrdinalIgnoreCase)) continue;
                return new NovaVersao(versao, a.GetProperty("browser_download_url").GetString() ?? "", a.GetProperty("size").GetInt64(),
                    raiz.TryGetProperty("body", out var b) ? b.GetString() ?? "" : "");
            }
            return null;
        }
        catch (Exception ex)
        {
            Registro.Erro("Procurar atualização", ex);
            return null;
        }
    }

    private static Task<NovaVersao?>? _procura;

    /// <summary>Uma consulta só por programa aberto (todas as janelas usam a mesma resposta).</summary>
    public static Task<NovaVersao?> ProcurarUmaVez() => _procura ??= Procurar();

    /// <summary>"Procurar agora" (Configurações): consulta de novo.</summary>
    public static Task<NovaVersao?> ProcurarDeNovo() => _procura = Procurar();

    /// <summary>Baixa o instalador novo. Confere o tamanho (download pela metade não é usado).</summary>
    public static async Task<string> Baixar(NovaVersao nova, IProgress<double> progresso, CancellationToken cancelar)
    {
        Directory.CreateDirectory(PastaDownload);
        var destino = Path.Combine(PastaDownload, $"FotoPrint-Instalar-{nova.Texto}.exe");
        if (File.Exists(destino) && new FileInfo(destino).Length == nova.Tamanho) { progresso.Report(1); return destino; }
        var parcial = destino + ".parcial";
        using (var cliente = NovoCliente(TimeSpan.FromMinutes(20)))
        using (var resposta = await cliente.GetAsync(nova.Url, HttpCompletionOption.ResponseHeadersRead, cancelar))
        {
            resposta.EnsureSuccessStatusCode();
            long total = resposta.Content.Headers.ContentLength ?? nova.Tamanho;
            await using var entrada = await resposta.Content.ReadAsStreamAsync(cancelar);
            await using var saida = File.Create(parcial);
            var buffer = new byte[1 << 16];
            long lidos = 0;
            int n;
            while ((n = await entrada.ReadAsync(buffer, cancelar)) > 0)
            {
                await saida.WriteAsync(buffer.AsMemory(0, n), cancelar);
                lidos += n;
                if (total > 0) progresso.Report((double)lidos / total);
            }
        }
        if (new FileInfo(parcial).Length != nova.Tamanho)
        {
            File.Delete(parcial);
            throw new IOException("O download veio incompleto. Tente de novo.");
        }
        File.Move(parcial, destino, overwrite: true);
        return destino;
    }

    /// <summary>Apaga instaladores baixados antes (o programa já está na versão nova).</summary>
    public static void LimparDownloads()
    {
        try { if (Directory.Exists(PastaDownload)) Directory.Delete(PastaDownload, true); } catch { /* em uso: fica para a próxima */ }
    }

    /// <summary>O clique em "Atualizar": confirma, baixa, fecha as janelas e chama o instalador.</summary>
    public static async Task Iniciar(IWin32Window dono, NovaVersao nova)
    {
        var agora = new TaskDialogButton("Atualizar agora");
        var depois = new TaskDialogButton("Depois");
        var resposta = TaskDialog.ShowDialog(dono, new TaskDialogPage
        {
            Caption = "FotoPrint",
            Heading = $"Atualizar para a versão {nova.Texto}?",
            Text = $"Você está na {VersaoAtual.Major}.{VersaoAtual.Minor}.{VersaoAtual.Build}. O FotoPrint baixa a versão nova ({nova.Tamanho / 1024 / 1024} MB), " +
                   "fecha e abre de novo já atualizado.\n\nSe alguma janela tiver trabalho sem salvar, ele pergunta antes de fechar.",
            Expander = string.IsNullOrWhiteSpace(nova.Notas) ? null : new TaskDialogExpander(nova.Notas.Replace("**", "").Replace("## ", ""))
            {
                CollapsedButtonText = "O que mudou",
                ExpandedButtonText = "Esconder o que mudou",
            },
            Icon = TaskDialogIcon.Information,
            Buttons = { agora, depois },
            DefaultButton = agora,
        }, TaskDialogStartupLocation.CenterOwner);
        if (resposta != agora) return;

        string instalador;
        using (var tela = new BaixandoForm(nova.Texto))
        {
            var cancelar = new CancellationTokenSource();
            tela.Cancelou += cancelar.Cancel;
            var tarefa = Baixar(nova, new Progress<double>(tela.Mostrar), cancelar.Token);
            tela.Show(dono);
            try { instalador = await tarefa; }
            catch (OperationCanceledException) { return; }
            catch (Exception ex)
            {
                Registro.Erro("Baixar atualização", ex);
                tela.Close();
                MessageBox.Show(dono, "Não foi possível baixar a atualização:\n\n" + ex.Message +
                    "\n\nConfira a internet e tente de novo (ou baixe em github.com/Kelven-Colombo/FotoPrint/releases).",
                    "FotoPrint", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
        }

        // Projetos com alterações: pergunta em cada janela antes de qualquer coisa fechar.
        if (Janelas.Atual is { } janelas && !janelas.PodemFecharTodas()) return;
        var exe = Environment.ProcessPath ?? Application.ExecutablePath;
        try
        {
            Process.Start(new ProcessStartInfo(instalador)
            {
                UseShellExecute = false,
                ArgumentList = { "--atualizar", exe, Environment.ProcessId.ToString() },
            });
        }
        catch (Exception ex)
        {
            Registro.Erro("Rodar atualização", ex);
            MessageBox.Show(dono, "Não foi possível iniciar a atualização:\n\n" + ex.Message, "FotoPrint", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        Janelas.Atual?.FecharTodasParaAtualizar();
    }

    // ---------------- Lado do instalador (--atualizar <destino> <pid>) ----------------

    /// <summary>Espera o FotoPrint antigo fechar, troca o exe e abre o novo.</summary>
    public static void Aplicar(string destino, int pid, bool abrir)
    {
        using var tela = new BaixandoForm(Instalador.Versao, atualizando: true);
        tela.Shown += async (_, _) =>
        {
            string? erro = null;
            await Task.Run(() =>
            {
                try
                {
                    try { using var antigo = Process.GetProcessById(pid); antigo.WaitForExit(90_000); }
                    catch (ArgumentException) { /* já fechou */ }
                    var origem = Environment.ProcessPath ?? throw new InvalidOperationException("Não achei o instalador.");
                    Exception? ultimo = null;
                    for (int i = 0; i < 40; i++) // o Windows pode demorar a soltar o arquivo
                    {
                        try
                        {
                            File.Copy(origem, destino + ".novo", overwrite: true);
                            File.Move(destino + ".novo", destino, overwrite: true);
                            ultimo = null;
                            break;
                        }
                        catch (IOException ex) { ultimo = ex; Thread.Sleep(500); }
                        catch (UnauthorizedAccessException ex) { ultimo = ex; Thread.Sleep(500); }
                    }
                    if (ultimo != null) throw ultimo;
                    Instalador.AtualizarRegistro(destino);
                }
                catch (Exception ex) { Registro.Erro("Aplicar atualização", ex); erro = ex.Message; }
            });
            if (erro != null)
                MessageBox.Show(tela, $"Não foi possível atualizar o FotoPrint em\n{destino}\n\n{erro}\n\n" +
                    "Feche o FotoPrint e rode este instalador de novo (ou baixe em github.com/Kelven-Colombo/FotoPrint/releases).",
                    "FotoPrint", MessageBoxButtons.OK, MessageBoxIcon.Error);
            else if (abrir)
                try { Process.Start(new ProcessStartInfo(destino) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(destino) }); }
                catch (Exception ex) { Registro.Erro("Abrir depois de atualizar", ex); }
            tela.Close();
        };
        Application.Run(tela);
    }
}

/// <summary>Janelinha de progresso (baixando / atualizando), nas cores do tema.</summary>
sealed class BaixandoForm : Form
{
    private double _fracao;
    private readonly bool _atualizando;
    private readonly Botao _cancelar;
    private readonly System.Windows.Forms.Timer _anima = new() { Interval = 30 };
    private float _fase;
    public event Action? Cancelou;

    public BaixandoForm(string versao, bool atualizando = false)
    {
        _atualizando = atualizando;
        Text = "FotoPrint";
        Icon = Tema.Icone;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = atualizando;
        StartPosition = atualizando ? FormStartPosition.CenterScreen : FormStartPosition.CenterParent;
        Font = Tema.Fonte(10);
        ClientSize = new Size(440, atualizando ? 130 : 170);
        DoubleBuffered = true;
        Tag = versao;
        _cancelar = new Botao { Text = "Cancelar", Width = 110, Height = 38, Location = new Point(310, 116), Visible = !atualizando };
        _cancelar.Click += (_, _) => { Cancelou?.Invoke(); Close(); };
        Controls.Add(_cancelar);
        _anima.Tick += (_, _) => { _fase = (_fase + 0.02f) % 1.4f; Invalidate(); };
        if (atualizando) _anima.Start();
        Tema.Escalar(this);
        Tema.Aplicar(this);
    }

    public void Mostrar(double fracao) { _fracao = Math.Clamp(fracao, 0, 1); Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        var p = Tema.Atual;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        string titulo = _atualizando ? "Atualizando o FotoPrint…" : $"Baixando a versão {Tag}…";
        string sub = _atualizando ? "Ele abre de novo sozinho em alguns segundos." : $"{_fracao * 100:0}%";
        TextRenderer.DrawText(g, titulo, Tema.Fonte(12, FontStyle.Bold), new Point(Tema.E(22), Tema.E(20)), p.Texto);
        TextRenderer.DrawText(g, sub, Tema.Fonte(9.5f), new Point(Tema.E(22), Tema.E(48)), p.TextoSecundario);
        var trilho = new RectangleF(Tema.E(22), Tema.E(80), ClientSize.Width - Tema.E(44), Tema.E(8));
        using (var path = Tema.Arredondado(trilho, trilho.Height / 2))
        using (var b = new SolidBrush(p.TrilhoDesligado))
            g.FillPath(b, path);
        RectangleF cheio = _atualizando
            ? new RectangleF(trilho.X + trilho.Width * (_fase - 0.4f), trilho.Y, trilho.Width * 0.4f, trilho.Height)
            : new RectangleF(trilho.X, trilho.Y, trilho.Width * (float)_fracao, trilho.Height);
        cheio.Intersect(trilho);
        if (cheio.Width > 1)
            using (var path = Tema.Arredondado(cheio, trilho.Height / 2))
            using (var b = new SolidBrush(p.ChaveLigada))
                g.FillPath(b, path);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _anima.Dispose();
        base.Dispose(disposing);
    }
}
