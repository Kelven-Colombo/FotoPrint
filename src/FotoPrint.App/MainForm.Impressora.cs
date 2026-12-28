using FotoPrint.Core;

namespace FotoPrint.App;

sealed partial class MainForm
{
    // ---------------- Tema ----------------

    private void AlternarTema()
    {
        Tema.Definir(!Tema.Atual.Escuro);
        _config.TemaEscuro = Tema.Atual.Escuro;
        SalvarConfig();
        if (Janelas.Atual != null) Janelas.Atual.AplicarTemaEmTodas();
        else ReaplicarTema();
    }

    private void SalvarConfig()
    {
        try { _arm.SalvarConfig(_config); }
        catch (Exception) { /* não atrapalha o uso se não conseguir gravar */ }
    }

    // ---------------- Impressora ----------------

    private void CarregarImpressoras()
    {
        var lista = Impressao.ListarImpressoras();
        _cmbImpressora.Items.AddRange([.. lista]);
        int i = _config.UltimaImpressora == null ? -1 : lista.IndexOf(_config.UltimaImpressora);
        if (i < 0)
        {
            var padrao = Impressao.ImpressoraPadrao();
            i = padrao == null ? -1 : lista.IndexOf(padrao);
        }
        if (i < 0 && lista.Count > 0) i = 0;
        _cmbImpressora.SelectedIndex = i;
    }

    /// <summary>
    /// Lê de novo as impressoras do Windows (instalou ou tirou uma com o programa aberto) e devolve as novas. A escolhida
    /// continua a mesma; se ela saiu do Windows, vale a padrão. Sem resposta do Windows, a lista fica como estava.
    /// </summary>
    private List<string> AtualizarImpressoras() => TrocarListaDeImpressoras(Impressao.ListarImpressoras());

    private List<string> TrocarListaDeImpressoras(List<string> lista)
    {
        if (lista.Count == 0) return [];
        var antes = _cmbImpressora.Items.Cast<string>().ToList();
        var novas = lista.Except(antes).ToList();
        var sairam = antes.Except(lista).ToList();
        if (novas.Count + sairam.Count == 0) return [];
        _cmbImpressora.Items.AddRange([.. novas]);
        if (ImpressoraSelecionada is not { } atual || sairam.Contains(atual))
            _cmbImpressora.SelectedItem = Impressao.ImpressoraPadrao() is { } padrao && lista.Contains(padrao) ? padrao : lista[0];
        foreach (var nome in sairam) _cmbImpressora.Items.Remove(nome);
        if (novas.Count > 0) LerMargensDasOutrasImpressoras();
        return novas;
    }

    private static string TextoImpressorasNovas(List<string> novas) => novas.Count switch
    {
        0 => "Lista atualizada: nenhuma impressora nova no Windows",
        1 => $"Impressora nova: {novas[0]}",
        _ => $"{novas.Count} impressoras novas",
    };

    private string? ImpressoraSelecionada => _cmbImpressora.SelectedItem as string;

    /// <summary>Margens físicas da impressora atual para o papel (lidas do driver uma vez e guardadas).</summary>
    private Margens MargensPara(Papel papel)
    {
        var impressora = ImpressoraSelecionada ?? "";
        _config.DriverPorImpressora.TryGetValue(impressora, out var devmodeTexto);
        var chave = (impressora, papel.LarguraMm, papel.AlturaMm, devmodeTexto);
        if (_cacheMargens.TryGetValue(chave, out var m)) return m;

        // Ler do driver leva ~1 s (mais em impressora de rede). Já lida antes: usa na hora e confere depois.
        var chaveSalva = ChaveMargens(impressora, papel, devmodeTexto);
        if (_config.MargensSalvas.TryGetValue(chaveSalva, out m))
        {
            _cacheMargens[chave] = m;
            ConferirMargensDepois(impressora, papel, devmodeTexto);
            return m;
        }
        Cursor = Cursors.WaitCursor;
        try { m = Impressao.LerMargensFisicas(ImpressoraSelecionada, papel, DevmodeAtual()); }
        finally { Cursor = Cursors.Default; }
        _cacheMargens[chave] = m;
        _config.MargensSalvas[chaveSalva] = m;
        SalvarConfig();
        return m;
    }

    private static string ChaveMargens(string impressora, Papel papel, string? devmode)
    {
        string preferencias = devmode == null ? "padrao"
            : Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(System.Text.Encoding.ASCII.GetBytes(devmode)))[..12];
        return FormattableString.Invariant($"{impressora}|{papel.LarguraMm:0.##}x{papel.AlturaMm:0.##}|{preferencias}");
    }

    private readonly HashSet<string> _margensConferidas = [];

    /// <summary>
    /// Lê de novo as margens no driver, fora da tela (uma vez por sessão para cada impressora/papel).
    /// Se mudaram (ex.: driver atualizado), guarda e refaz a folha.
    /// </summary>
    private void ConferirMargensDepois(string impressora, Papel papel, string? devmodeTexto)
    {
        var chaveSalva = ChaveMargens(impressora, papel, devmodeTexto);
        if (!_margensConferidas.Add(chaveSalva)) return;
        byte[]? devmode = null;
        if (devmodeTexto != null) try { devmode = Convert.FromBase64String(devmodeTexto); } catch (FormatException) { }
        Task.Run(() =>
        {
            var lidas = Impressao.LerMargensFisicas(impressora, papel, devmode);
            if (IsDisposed || !IsHandleCreated) return;
            BeginInvoke(() =>
            {
                if (_config.MargensSalvas.TryGetValue(chaveSalva, out var antes) && antes == lidas) return;
                _config.MargensSalvas[chaveSalva] = lidas;
                _cacheMargens[(impressora, papel.LarguraMm, papel.AlturaMm, devmodeTexto)] = lidas;
                SalvarConfig();
                if (impressora != (ImpressoraSelecionada ?? "")) return;
                RecalcularMantendoPecas();
                _confirmacao?.Atualizar();
            });
        });
    }

    /// <summary>
    /// Depois que a janela aparece: lê em segundo plano as margens das outras impressoras que ainda não
    /// foram lidas, para trocar de impressora ser instantâneo.
    /// </summary>
    private void LerMargensDasOutrasImpressoras()
    {
        var pendentes = _cmbImpressora.Items.Cast<string>()
            .Where(i => !_config.MargensSalvas.ContainsKey(ChaveMargens(i, Papel.A4, ConfigDriverDe(i))))
            .Select(i => (Impressora: i, Devmode: ConfigDriverDe(i)))
            .ToList();
        if (pendentes.Count == 0) return;
        Task.Run(() =>
        {
            foreach (var (impressora, devmodeTexto) in pendentes)
            {
                byte[]? devmode = null;
                if (devmodeTexto != null) try { devmode = Convert.FromBase64String(devmodeTexto); } catch (FormatException) { }
                var m = Impressao.LerMargensFisicas(impressora, Papel.A4, devmode);
                if (IsDisposed || !IsHandleCreated) return;
                BeginInvoke(() =>
                {
                    var chaveSalva = ChaveMargens(impressora, Papel.A4, devmodeTexto);
                    if (_config.MargensSalvas.ContainsKey(chaveSalva)) return;
                    _config.MargensSalvas[chaveSalva] = m;
                    _margensConferidas.Add(chaveSalva);
                    SalvarConfig();
                });
            }
        });
    }

    /// <summary>Os ajustes à mão se perderam na última troca de margem da impressora (aviso na confirmação).</summary>
    private bool _ajustesPerdidosPelaMargem;

    /// <summary>
    /// Refaz a folha porque a MARGEM DA IMPRESSORA pode ter mudado (trocou a impressora, mexeu nas preferências do
    /// driver, a leitura em segundo plano trouxe outro valor). Isso nunca pode mexer no que a pessoa arrumou à mão:
    /// antes, as folhas com peças movidas/giradas ficam manuais (cada peça guarda o próprio lugar); onde não dá
    /// (frente e verso, ×N), os ajustes voltam se a nova grade tiver as mesmas casas.
    /// </summary>
    private void RecalcularMantendoPecas()
    {
        _ajustesPerdidosPelaMargem = false;
        var ajustes = _ajustes.ToList();
        var giros = _girosPeca.ToList();
        if (ajustes.Count + giros.Count == 0 || _modoPoster || _paginas.Count == 0)
        {
            Recalcular();
            return;
        }
        if ((ModoLivreElementos || ProntoSimples) && PodeMexerEntreFolhas(avisar: false))
        {
            var selecionadas = _preview.Selecionadas;
            int pagina = _paginaAtual;
            var mapa = FixarTodasAsFolhas();
            RecriarLinhas();
            Recalcular();
            SelecionarItensNaFolha(selecionadas.Where(i => mapa.ContainsKey((pagina, i))).Select(i => mapa[(pagina, i)]).ToList());
            return;
        }
        // Os ajustes guardam a moldura em mm a partir da borda do papel: valem na grade nova se as casas forem as mesmas.
        int porFolha = _layout.PorFolha, folhas = _paginas.Count;
        Recalcular();
        if (_ajustes.Count + _girosPeca.Count > 0) return; // a grade não mudou
        if (_layout.PorFolha != porFolha || _paginas.Count != folhas)
        {
            _ajustesPerdidosPelaMargem = true;
            return;
        }
        foreach (var (k, v) in ajustes) _ajustes[k] = v;
        foreach (var (k, v) in giros) _girosPeca[k] = v;
        AtualizarCelulasPreview();
        RegistrarEstado();
    }

    private string? ConfigDriverDe(string impressora) =>
        _config.DriverPorImpressora.TryGetValue(impressora, out var t) ? t : null;

    // ---------------- Driver da impressora ----------------

    /// <summary>Configurações escolhidas na tela do driver para a impressora atual (null = padrão).</summary>
    private byte[]? DevmodeAtual()
    {
        var impressora = ImpressoraSelecionada;
        if (impressora == null || !_config.DriverPorImpressora.TryGetValue(impressora, out var texto)) return null;
        try { return Convert.FromBase64String(texto); }
        catch (FormatException) { return null; }
    }

    /// <param name="dono">Janela por cima da qual a tela do driver abre (a de confirmação, se for o caso).</param>
    private void AbrirPreferenciasDriver(IWin32Window? dono = null)
    {
        dono ??= this;
        var impressora = ImpressoraSelecionada;
        if (impressora == null) return;
        byte[]? novo;
        try
        {
            novo = Driver.AbrirPreferencias(dono, impressora, DevmodeAtual());
        }
        catch (Exception ex)
        {
            Caixa.Erro(dono, "Não foi possível abrir as preferências da impressora", ex);
            return;
        }
        if (novo == null) return; // cancelou

        _config.DriverPorImpressora[impressora] = Convert.ToBase64String(novo);
        SalvarConfig();
        RecalcularMantendoPecas(); // margens podem mudar (ex.: "sem margens"), sem mexer no que foi arrumado

        // O tamanho do papel quem manda é o preset; avisa se o driver ficou com outro.
        var papel = AbaPoster ? Papel.A4 : _layout.Papel;
        if (Driver.PapelEscolhido(impressora, novo) is var (nome, l, a)
            && (Math.Abs(l - papel.LarguraMm) >= 1 || Math.Abs(a - papel.AlturaMm) >= 1))
        {
            Caixa.Avisar(dono, Tom.Info, $"A impressão vai sair em {papel.Descricao}",
                $"Nas preferências ficou o papel \"{nome}\", mas quem manda no papel é o tamanho escolhido no FotoPrint.\n" +
                "O resto que você escolheu (qualidade, tipo de papel...) continua valendo.");
        }
    }

    private void RestaurarDriverPadrao()
    {
        var impressora = ImpressoraSelecionada;
        if (impressora == null) return;
        _config.DriverPorImpressora.Remove(impressora);
        SalvarConfig();
        RecalcularMantendoPecas();
    }
}
