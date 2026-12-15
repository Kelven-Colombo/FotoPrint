using FotoPrint.Core;

namespace FotoPrint.App;

/// <summary>
/// Várias janelas do FotoPrint, cada uma com o seu trabalho (projetos independentes), num processo só.
/// O programa fecha quando a última janela fecha. Fotos vindas do Windows (botão direito, Enviar para,
/// duplo clique) chegam aqui: se a janela da frente já tem trabalho, pergunta se abre em janela nova ou junta.
/// </summary>
sealed class Janelas : ApplicationContext
{
    public static Janelas Atual { get; private set; } = null!;

    /// <summary>Configuração única para todas as janelas (senão uma janela apagaria o que a outra gravou).</summary>
    public static ConfigApp Config { get; private set; } = null!;
    public static Armazenamento Arquivos { get; } = new(Armazenamento.PastaPadrao);

    private readonly List<MainForm> _janelas = [];
    private MainForm? _ultimaAtiva;
    private int _proximoNumero = 1;
    private SynchronizationContext? _tela;

    // Explorer abre um processo por arquivo: junta os que chegam em sequência (~400 ms) num lote só.
    private readonly List<string> _pendentes = [];
    private readonly System.Windows.Forms.Timer _timerChegada = new() { Interval = 400 };

    public Janelas(string[] arquivosIniciais)
    {
        Atual = this;
        Config = Arquivos.CarregarConfig();
        // Calibrações antigas das L3250 dão lugar ao padrão medido na loja (uma vez só).
        if (Config.AplicarPadraoL3250())
            try { Arquivos.SalvarConfig(Config); } catch (Exception ex) { Registro.Erro("Padrão da L3250", ex); }
        _timerChegada.Tick += (_, _) =>
        {
            _timerChegada.Stop();
            var lote = _pendentes.ToList();
            _pendentes.Clear();
            if (lote.Count > 0) Distribuir(lote);
        };
        var primeira = NovaJanela(arquivosIniciais);
        _tela = SynchronizationContext.Current;
        MainForm = primeira;
    }

    public IReadOnlyList<MainForm> Todas => _janelas;

    /// <summary>Abre uma janela nova (vazia, ou já com estes arquivos).</summary>
    public MainForm NovaJanela(string[]? arquivos = null, MainForm? deOnde = null)
    {
        var janela = new MainForm(arquivos ?? [], _proximoNumero++);
        _janelas.Add(janela);
        janela.Activated += (_, _) => _ultimaAtiva = janela;
        janela.FormClosed += (_, _) =>
        {
            _janelas.Remove(janela);
            if (_ultimaAtiva == janela) _ultimaAtiva = _janelas.LastOrDefault();
            if (_janelas.Count == 0) ExitThread();
        };
        // Janela nova abre um pouco deslocada da que pediu (se não estiver maximizada), para dar para ver as duas.
        if (deOnde != null && deOnde.WindowState == FormWindowState.Normal)
        {
            janela.WindowState = FormWindowState.Normal;
            janela.StartPosition = FormStartPosition.Manual;
            janela.Bounds = new Rectangle(deOnde.Left + 32, deOnde.Top + 32, deOnde.Width, deOnde.Height);
        }
        _ultimaAtiva = janela;
        if (_janelas.Count > 1) janela.Show();
        return janela;
    }

    /// <summary>Arquivos vindos de outra instância (qualquer thread). Junta os que chegam juntos.</summary>
    public void Receber(string[] arquivos)
    {
        if (_tela == null) return;
        _tela.Post(_ =>
        {
            // Abriu o FotoPrint de novo (atalho, menu Iniciar) sem arquivos: janela nova, como no Word.
            if (arquivos.Length == 0) { NovaJanela().TrazerParaFrente(); return; }
            var alvo = _ultimaAtiva ?? _janelas.FirstOrDefault();
            alvo?.TrazerParaFrente();
            _pendentes.AddRange(arquivos);
            _timerChegada.Stop();
            _timerChegada.Start();
        }, null);
    }

    /// <summary>Decide em que janela o lote entra.</summary>
    private void Distribuir(List<string> lote)
    {
        var alvo = _ultimaAtiva ?? _janelas.FirstOrDefault();
        if (alvo == null || alvo.IsDisposed) { NovaJanela([.. lote]); return; }

        // Janela vazia: entra nela, sem perguntar.
        if (alvo.Vazia) { _ = alvo.ReceberDeFora(lote); return; }

        // Projeto .fotoprint numa janela com trabalho: sempre abre em janela nova (é outro trabalho).
        bool soProjeto = lote.All(Projeto.EhProjeto);
        string escolha = soProjeto ? "nova" : Config.ArquivosDeFora ?? Perguntar(alvo, lote.Count);
        if (escolha == "nova") NovaJanela([.. lote], alvo);
        else if (escolha == "juntar") _ = alvo.ReceberDeFora(lote);
    }

    /// <summary>Pergunta onde abrir. Devolve "nova", "juntar" ou "" (cancelou).</summary>
    private string Perguntar(MainForm dono, int quantidade)
    {
        string chegou = quantidade == 1 ? "Chegou 1 arquivo" : $"Chegaram {quantidade} arquivos";
        var nova = new TaskDialogButton("Abrir em janela nova") { };
        var juntar = new TaskDialogButton("Juntar a este trabalho");
        var lembrar = new TaskDialogVerificationCheckBox("Lembrar a escolha (dá para mudar em Configurações)");
        var pagina = new TaskDialogPage
        {
            Caption = "FotoPrint",
            Heading = $"{chegou} pelo Windows",
            Text = "Esta janela já tem um trabalho. Abrir numa janela nova (trabalho separado) ou juntar com o que está aberto?",
            Icon = TaskDialogIcon.Information,
            Buttons = { nova, juntar, TaskDialogButton.Cancel },
            DefaultButton = nova,
            Verification = lembrar,
        };
        var r = TaskDialog.ShowDialog(dono, pagina, TaskDialogStartupLocation.CenterOwner);
        string escolha = r == nova ? "nova" : r == juntar ? "juntar" : "";
        if (escolha != "" && lembrar.Checked)
        {
            Config.ArquivosDeFora = escolha;
            SalvarConfig();
        }
        return escolha;
    }

    /// <summary>Fechar a primeira janela não fecha o programa: só fecha quando não sobra nenhuma.</summary>
    protected override void OnMainFormClosed(object? sender, EventArgs e)
    {
        var outra = _janelas.FirstOrDefault(j => !j.IsDisposed);
        if (outra == null) base.OnMainFormClosed(sender, e);
        else MainForm = outra;
    }

    /// <summary>Antes de atualizar: cada janela com trabalho não salvo pergunta se salva. False = alguém cancelou.</summary>
    public bool PodemFecharTodas() => _janelas.Where(j => !j.IsDisposed).ToList().All(j => j.PodeFecharParaAtualizar());

    /// <summary>Fecha todas sem perguntar de novo (já perguntou em <see cref="PodemFecharTodas"/>); o programa termina.</summary>
    public void FecharTodasParaAtualizar()
    {
        foreach (var j in _janelas.ToList()) j.FecharSemPerguntar();
    }

    public static void SalvarConfig()
    {
        try { Arquivos.SalvarConfig(Config); }
        catch (Exception) { /* não atrapalha o uso se não conseguir gravar */ }
    }

    /// <summary>Tema mudou numa janela: aplica em todas.</summary>
    public void AplicarTemaEmTodas()
    {
        foreach (var j in _janelas) j.ReaplicarTema();
    }
}
