using FotoPrint.Core;

namespace FotoPrint.App;

/// <summary>
/// Os trabalhos abertos (projetos independentes), num processo só, mostrados como ABAS de uma janela, como no navegador.
/// Cada aba é uma MainForm; só a ativa fica visível, as outras ficam escondidas no mesmo lugar e tamanho
/// (<see cref="MostrarAba"/>). A faixa de abas (BarraAbas) fica no alto de cada MainForm. O programa fecha quando a
/// última aba fecha; o X da janela fecha todas. Fotos vindas do Windows (botão direito, Enviar para, duplo clique)
/// chegam aqui: se a aba da frente já tem trabalho, pergunta se abre em aba nova ou junta.
/// </summary>
sealed class Janelas : ApplicationContext
{
    public static Janelas Atual { get; private set; } = null!;

    /// <summary>Configuração única para todas as janelas (senão uma janela apagaria o que a outra gravou).</summary>
    public static ConfigApp Config { get; private set; } = null!;
    public static Armazenamento Arquivos { get; } = new(Armazenamento.PastaPadrao);

    private readonly List<MainForm> _janelas = [];
    private MainForm? _ultimaAtiva; // a aba visível
    private Rectangle _limitesAoFechar;
    private FormWindowState _estadoAoFechar = FormWindowState.Maximized;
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

    /// <summary>Abre uma ABA nova (vazia, ou já com estes arquivos), logo depois da aba de onde veio, e vai para ela.</summary>
    public MainForm NovaJanela(string[]? arquivos = null, MainForm? deOnde = null)
    {
        var janela = new MainForm(arquivos ?? [], _proximoNumero++);
        int depois = deOnde != null ? _janelas.IndexOf(deOnde) : _ultimaAtiva != null ? _janelas.IndexOf(_ultimaAtiva) : -1;
        if (depois >= 0) _janelas.Insert(depois + 1, janela); else _janelas.Add(janela);
        janela.TextChanged += (_, _) => AbasMudaram();
        janela.FormClosing += (_, e) =>
        {
            if (e.Cancel || janela != _ultimaAtiva) return;
            _estadoAoFechar = janela.WindowState == FormWindowState.Minimized ? FormWindowState.Maximized : janela.WindowState;
            _limitesAoFechar = janela.WindowState == FormWindowState.Normal ? janela.Bounds : janela.RestoreBounds;
        };
        janela.FormClosed += (_, _) =>
        {
            int i = _janelas.IndexOf(janela);
            _janelas.Remove(janela);
            _numeros.Remove(janela);
            if (_janelas.Count == 0) { ExitThread(); return; }
            if (_ultimaAtiva == janela)
            {
                // A aba fechada era a da frente: vai para a vizinha (a da direita; senão a da esquerda), no mesmo lugar.
                _ultimaAtiva = null;
                var vizinha = _janelas[Math.Clamp(i, 0, _janelas.Count - 1)];
                Posicionar(vizinha, _limitesAoFechar, _estadoAoFechar);
                vizinha.Show();
                vizinha.TrazerParaFrente();
                _ultimaAtiva = vizinha;
            }
            AbasMudaram();
        };
        if (_janelas.Count > 1) MostrarAba(janela);
        else _ultimaAtiva = janela;
        AbasMudaram();
        return janela;
    }

    private readonly Dictionary<MainForm, (string Chave, int Numero)> _numeros = [];

    /// <summary>
    /// Número da aba entre as que têm o mesmo nome: o menor livre, guardado enquanto o nome não mudar (fechar a 1ª não
    /// renumera as outras).
    /// </summary>
    public int NumeroDaAba(MainForm aba, string chave)
    {
        if (_numeros.TryGetValue(aba, out var r) && r.Chave == chave) return r.Numero;
        var usados = _numeros.Where(kv => kv.Key != aba && kv.Value.Chave == chave && _janelas.Contains(kv.Key) && !kv.Key.IsDisposed)
                             .Select(kv => kv.Value.Numero).ToHashSet();
        int n = 1;
        while (usados.Contains(n)) n++;
        _numeros[aba] = (chave, n);
        return n;
    }

    /// <summary>Aba nova com a página inicial (o ＋ da faixa, Ctrl+T).</summary>
    public MainForm NovaAba() => NovaJanela(null, _ultimaAtiva);

    /// <summary>Página inicial a partir de uma aba com trabalho: vai para uma aba vazia que já exista, ou abre uma.</summary>
    public void IrParaInicio(MainForm deOnde)
    {
        var vazia = _janelas.FirstOrDefault(j => j != deOnde && !j.IsDisposed && j.AbaVazia);
        if (vazia == null) { NovaJanela(null, deOnde); return; }
        MostrarAba(vazia);
        vazia.MostrarInicioDaAba();
    }

    private static void Posicionar(MainForm janela, Rectangle limites, FormWindowState estado)
    {
        if (limites.Width <= 0) return;
        janela.StartPosition = FormStartPosition.Manual;
        if (janela.WindowState != FormWindowState.Normal) janela.WindowState = FormWindowState.Normal;
        janela.Bounds = limites;
        janela.WindowState = estado;
    }

    /// <summary>Vai para a aba: ela aparece no mesmo lugar e tamanho da que estava na frente, que se esconde.</summary>
    public void MostrarAba(MainForm alvo)
    {
        if (alvo.IsDisposed) return;
        var antes = _ultimaAtiva;
        if (antes == alvo) { if (!alvo.Visible) alvo.Show(); alvo.TrazerParaFrente(); return; }
        if (antes != null && !antes.IsDisposed && antes.Visible)
        {
            antes.SairDaTelaCheia();
            var estado = antes.WindowState == FormWindowState.Minimized ? FormWindowState.Maximized : antes.WindowState;
            Posicionar(alvo, antes.WindowState == FormWindowState.Normal ? antes.Bounds : antes.RestoreBounds, estado);
        }
        _ultimaAtiva = alvo;
        alvo.Show();
        alvo.TrazerParaFrente();
        if (antes != null && !antes.IsDisposed && antes != alvo) antes.Hide();
        if (MainForm != alvo && !alvo.IsDisposed) MainForm = alvo;
        AbasMudaram();
    }

    /// <summary>Ctrl+Tab / Ctrl+Shift+Tab.</summary>
    public void ProximaAba(int passo)
    {
        if (_janelas.Count < 2 || _ultimaAtiva == null) return;
        int i = _janelas.IndexOf(_ultimaAtiva);
        MostrarAba(_janelas[((i + passo) % _janelas.Count + _janelas.Count) % _janelas.Count]);
    }

    /// <summary>Ctrl+1 … Ctrl+9 (Ctrl+9 = a última).</summary>
    public void IrParaAba(int numero)
    {
        if (_janelas.Count == 0) return;
        MostrarAba(_janelas[numero >= 9 ? _janelas.Count - 1 : Math.Min(numero, _janelas.Count) - 1]);
    }

    /// <summary>Arrastar a aba na faixa muda a ordem.</summary>
    public void MoverAba(MainForm aba, int lugar)
    {
        if (!_janelas.Remove(aba)) return;
        _janelas.Insert(Math.Clamp(lugar, 0, _janelas.Count), aba);
        AbasMudaram();
    }

    /// <summary>✕ da aba, botão do meio, Ctrl+W: pergunta se salva (indo para ela antes) e fecha só ela.</summary>
    public void FecharAba(MainForm aba)
    {
        if (aba.IsDisposed) return;
        if (aba.PrecisaPerguntarAoFechar && aba != _ultimaAtiva) MostrarAba(aba);
        if (!aba.PodeFecharAba()) return;
        aba.FecharSemPerguntar();
    }

    /// <summary>
    /// X da janela com várias abas: confirma uma vez (dizendo quantas têm trabalho sem salvar), pergunta em cada projeto
    /// salvo com mudanças e fecha todas.
    /// </summary>
    public void FecharTodas(MainForm deOnde)
    {
        var abas = _janelas.Where(j => !j.IsDisposed).ToList();
        int semSalvar = abas.Count(j => j.AbaNaoSalva && !j.AbaComProjeto);
        if (abas.Count > 1)
        {
            var fechar = new TaskDialogButton("Fechar todas");
            var r = TaskDialog.ShowDialog(deOnde, new TaskDialogPage
            {
                Caption = "FotoPrint",
                Heading = $"Fechar as {abas.Count} abas do FotoPrint?",
                Text = semSalvar == 0 ? "Os projetos com mudanças perguntam se quer salvar."
                    : $"{semSalvar} {(semSalvar == 1 ? "aba tem um trabalho que nunca foi salvo e se perde" : "abas têm trabalhos que nunca foram salvos e se perdem")}. " +
                      "Para guardar, cancele e use Arquivo → Salvar (Ctrl+S) na aba.",
                Icon = semSalvar > 0 ? TaskDialogIcon.Warning : TaskDialogIcon.Information,
                Buttons = { fechar, TaskDialogButton.Cancel },
                DefaultButton = fechar,
            }, TaskDialogStartupLocation.CenterOwner);
            if (r != fechar) return;
        }
        foreach (var aba in abas.Where(a => a.AbaComProjeto && a.AbaNaoSalva))
        {
            MostrarAba(aba);
            if (!aba.PodeFecharAba()) return;
        }
        foreach (var aba in abas) aba.FecharSemPerguntar();
    }

    /// <summary>Repinta a faixa de abas de todas as abas (título, • de não salvo, ordem).</summary>
    public void AbasMudaram()
    {
        foreach (var j in _janelas) if (!j.IsDisposed) j.RepintarAbas();
    }

    /// <summary>Arquivos vindos de outra instância (qualquer thread). Junta os que chegam juntos.</summary>
    public void Receber(string[] arquivos)
    {
        if (_tela == null) return;
        _tela.Post(_ =>
        {
            // Abriu o FotoPrint de novo (atalho, menu Iniciar) sem arquivos: aba nova, como no navegador.
            if (arquivos.Length == 0) { NovaJanela(null, _ultimaAtiva).TrazerParaFrente(); return; }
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

        // Projeto .fotoprint numa aba com trabalho: sempre abre em aba nova (é outro trabalho).
        bool soProjeto = lote.All(Projeto.EhProjeto);
        string escolha = soProjeto ? "nova" : Config.ArquivosDeFora ?? Perguntar(alvo, lote.Count);
        if (escolha == "nova") NovaJanela([.. lote], alvo);
        else if (escolha == "juntar") _ = alvo.ReceberDeFora(lote);
    }

    /// <summary>Pergunta onde abrir. Devolve "nova", "juntar" ou "" (cancelou).</summary>
    private string Perguntar(MainForm dono, int quantidade)
    {
        string chegou = quantidade == 1 ? "Chegou 1 arquivo" : $"Chegaram {quantidade} arquivos";
        var nova = new TaskDialogButton("Abrir em aba nova") { };
        var juntar = new TaskDialogButton("Juntar a este trabalho");
        var lembrar = new TaskDialogVerificationCheckBox("Lembrar a escolha (dá para mudar em Configurações)");
        var pagina = new TaskDialogPage
        {
            Caption = "FotoPrint",
            Heading = $"{chegou} pelo Windows",
            Text = "Esta aba já tem um trabalho. Abrir numa aba nova (trabalho separado) ou juntar com o que está aberto?",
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
