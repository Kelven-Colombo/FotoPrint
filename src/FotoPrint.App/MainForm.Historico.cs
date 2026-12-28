using FotoPrint.Core;

namespace FotoPrint.App;

sealed partial class MainForm
{
    /// <summary>
    /// Retrato de tudo que muda a impressão (para Ctrl+Z / Ctrl+Y): fotos (ordem, cópias, enquadramento),
    /// tamanho escolhido, opções, ajustes à mão e pôster. Impressora e tema não entram.
    /// </summary>
    private sealed record EstadoTela(
        List<FotoNaLista> Itens,
        Preset Preset,
        bool Cortar, bool Contorno, bool Espaco, decimal EspacoCm, bool LinhasBorda, bool Margem, decimal MargemCm, decimal Multiplicador,
        Dictionary<(int Pagina, int Celula), Retangulo> Ajustes, Dictionary<(int Pagina, int Celula), double> Giros, string ChaveLayout,
        bool ModoPoster, decimal Colunas, decimal Linhas, bool PorTamanho, decimal LarguraFinal, bool PosterCortar, bool Emendas,
        ConfigLivre Livre, bool FrenteVersoLigado, bool MargemCurta, bool Verso180, int[]? Brancas = null,
        List<FotoNaLista>? Fora = null, QuadroPoster? Montagem = null);

    private const int LimiteHistorico = 80;
    private readonly List<EstadoTela> _historico = [];
    private int _posHistorico = -1;
    private bool _restaurando;
    /// <summary>Maior que zero = não registrar no histórico (ex.: enquanto adiciona várias fotos).</summary>
    private int _historicoSuspenso;
    /// <summary>Todas as fotos que já passaram pela lista (removidas podem voltar com Ctrl+Z).</summary>
    private readonly HashSet<ItemImagem> _todasAsFotos = [];
    private readonly Label _rotuloZoom;

    // ---------------- Desfazer / refazer ----------------

    private EstadoTela CapturarEstado() => new(
        _itens.Select(FotoNaLista.De).ToList(),
        _presetAtual,
        _swCortar.Checked, _swContorno.Checked, _swEspaco.Checked, _numEspaco.Value, _swLinhasBorda.Checked, _swMargem.Checked, _numMargem.Value,
        _multiplicador.Value,
        new Dictionary<(int, int), Retangulo>(_ajustes), new Dictionary<(int, int), double>(_girosPeca), _chaveLayout,
        AbaPoster, _numColunas.Value, _numLinhas.Value, _posterPorTamanho, _numLarguraFinal.Value,
        _swPosterCortar.Checked, _swEmendas.Checked, LivreAtual(), _frenteVerso, _uniao == UniaoMargem.Curta, _verso180Manual,
        [.. _folhasEmBranco.Order()], _foraDasFolhas.Select(FotoNaLista.De).ToList(),
        _montandoPoster ? _quadro : null);

    private static bool Iguais(EstadoTela a, EstadoTela b) =>
        a.Itens.SequenceEqual(b.Itens)
        && (a.Brancas ?? []).SequenceEqual(b.Brancas ?? [])
        && (a.Fora ?? []).SequenceEqual(b.Fora ?? [])
        // Tamanho livre: o preset é refeito a cada mudança; vale comparar as opções dele.
        && a.Livre == b.Livre
        && a.Montagem == b.Montagem
        && (a.FrenteVersoLigado, a.MargemCurta, a.Verso180) == (b.FrenteVersoLigado, b.MargemCurta, b.Verso180)
        && (a.Livre.Modo != 0 || ReferenceEquals(a.Preset, b.Preset))
        && (a.Cortar, a.Contorno, a.Espaco, a.EspacoCm, a.LinhasBorda, a.Margem, a.MargemCm, a.Multiplicador)
           == (b.Cortar, b.Contorno, b.Espaco, b.EspacoCm, b.LinhasBorda, b.Margem, b.MargemCm, b.Multiplicador)
        && a.Ajustes.Count == b.Ajustes.Count
        && a.Ajustes.All(kv => b.Ajustes.TryGetValue(kv.Key, out var r) && r == kv.Value)
        && a.Giros.Count == b.Giros.Count
        && a.Giros.All(kv => b.Giros.TryGetValue(kv.Key, out var gb) && gb == kv.Value)
        && (a.ModoPoster, a.Colunas, a.Linhas, a.PorTamanho, a.LarguraFinal, a.PosterCortar, a.Emendas)
           == (b.ModoPoster, b.Colunas, b.Linhas, b.PorTamanho, b.LarguraFinal, b.PosterCortar, b.Emendas);

    /// <summary>Guarda o estado atual no histórico, se mudou desde o último (chamado depois de cada mudança).</summary>
    private void RegistrarEstado()
    {
        RepintarAbas(); // título / • de não salvo da aba
        if (_restaurando || _carregando || _historicoSuspenso > 0 || _presetAtual == null) return;
        var agora = CapturarEstado();
        if (_posHistorico >= 0 && Iguais(_historico[_posHistorico], agora)) return;
        // Mudou depois de um Ctrl+Z: o que estava "à frente" deixa de valer.
        if (_posHistorico < _historico.Count - 1)
            _historico.RemoveRange(_posHistorico + 1, _historico.Count - _posHistorico - 1);
        _historico.Add(agora);
        if (_historico.Count > LimiteHistorico) _historico.RemoveAt(0);
        _posHistorico = _historico.Count - 1;
        AtualizarBarraEdicao();
        AtualizarTitulo(); // "•" no título quando o projeto aberto tem mudanças
    }

    private void Desfazer()
    {
        if (_posHistorico <= 0) return;
        _posHistorico--;
        Restaurar(_historico[_posHistorico]);
    }

    private void Refazer()
    {
        if (_posHistorico >= _historico.Count - 1) return;
        _posHistorico++;
        Restaurar(_historico[_posHistorico]);
    }

    private void Restaurar(EstadoTela e)
    {
        _restaurando = true;
        bool antes = _carregando;
        _carregando = true;
        try
        {
            // Fotos: refaz a lista na ordem guardada, com cópias e enquadramento.
            _itens.Clear();
            foreach (var f in e.Itens)
            {
                f.AplicarNoItem();
                _itens.Add(f.Item);
            }
            RecriarLinhas();

            _presetAtual = e.Preset;
            if (e.Livre.Modo == 0) _presetPronto = e.Preset;
            AplicarLivre(e.Livre);
            _swCortar.Checked = e.Cortar;
            _swContorno.Checked = e.Contorno;
            _swEspaco.Checked = e.Espaco;
            _numEspaco.Value = e.EspacoCm;
            _numEspaco.Enabled = e.Espaco;
            _swLinhasBorda.Checked = e.LinhasBorda;
            _swMargem.Checked = e.Margem;
            _numMargem.Value = e.MargemCm;
            _numMargem.Enabled = e.Margem;
            _multiplicador.Value = e.Multiplicador;
            _folhasEmBranco = [.. e.Brancas ?? []];
            _foraDasFolhas.Clear();
            foreach (var f in e.Fora ?? [])
            {
                f.AplicarNoItem();
                _foraDasFolhas.Add(f.Item);
            }

            _ajustes.Clear();
            foreach (var (chave, r) in e.Ajustes) _ajustes[chave] = r;
            _girosPeca.Clear();
            foreach (var (chave, giro) in e.Giros) _girosPeca[chave] = giro;
            _chaveLayout = e.ChaveLayout; // para o Recalcular não apagar os ajustes restaurados

            _numColunas.Value = e.Colunas;
            _numLinhas.Value = e.Linhas;
            _numLarguraFinal.Value = e.LarguraFinal;
            _swPosterCortar.Checked = e.PosterCortar;
            _swEmendas.Checked = e.Emendas;
            DefinirPosterPorTamanho(e.PorTamanho);
            _uniao = e.MargemCurta ? UniaoMargem.Curta : UniaoMargem.Longa;
            _segUniao.Selecionado = e.MargemCurta ? 1 : 0;
            _verso180Manual = e.Verso180;
            _swVerso180.Checked = e.Verso180;
            if (e.ModoPoster) _posterMontagem = e.Montagem != null;
            if (e.Montagem != null) (_quadro, _opcoesDoQuadro) = (e.Montagem, OpcoesDoPoster);
            AplicarModo(e.ModoPoster ? 2 : e.FrenteVersoLigado ? 1 : _modoRecorte ? 3 : 0); // a aba Recorte é só um jeito de ver
        }
        finally
        {
            _carregando = antes;
        }
        _modoDasFixas = ChaveFixas; // as folhas manuais restauradas são desta aba
        _fixasPorModo.Remove(_modoDasFixas);
        Recalcular();
        _preview.LimparSelecao();
        _restaurando = false;
        AtualizarBarraEdicao();
    }

    /// <summary>Atalhos da janela: desfazer/refazer e zoom (fora de campos de texto/número).</summary>
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        Control? foco = ActiveControl;
        while (foco is ContainerControl cc && cc.ActiveControl != null) foco = cc.ActiveControl;
        bool digitando = foco is TextBoxBase or NumericUpDown or ComboBox;

        // Fotos na mão, a caminho de outra aba.
        if (keyData == Keys.Escape && _cargaNaMao != null) { CancelarCarga(); return true; }
        if (keyData == Keys.Escape && _abaAlvo >= 0) { LargarNaAba(); return true; }

        // Página inicial: Esc vai para a folha; os atalhos de arquivo (Ctrl+O, Ctrl+N...) continuam valendo,
        // os de mexer na folha esperam.
        if (InicioAberto && !digitando)
        {
            if (keyData == Keys.Escape) { EsconderInicio(); return true; }
            if (keyData is Keys.Delete or Keys.Back or Keys.Left or Keys.Right or Keys.Up or Keys.Down
                || keyData == (Keys.Control | Keys.A) || keyData == (Keys.Control | Keys.D)) return base.ProcessCmdKey(ref msg, keyData);
        }

        // Modo de recorte: Enter aplica, Esc cancela; o resto espera o recorte terminar.
        if (_preview.Recortando && !digitando)
        {
            switch (keyData)
            {
                case Keys.Enter: _preview.AplicarRecorte(); return true;
                case Keys.Escape:
                case Keys.Control | Keys.Z: _preview.CancelarRecorte(); return true;
            }
        }

        // Fotos escolhidas na lista, em mais de uma folha.
        if (!digitando && !_modoPoster && !_preview.Recortando && _escolhidas.Count > 0)
        {
            if (keyData is Keys.Delete or Keys.Back && EscolhidasForaDaFolha) { RemoverEscolhidas(); return true; }
            if (keyData is (Keys.Control | Keys.C) or (Keys.Control | Keys.X) && EscolhidasForaDaFolha) { CopiarEscolhidas(recortar: keyData == (Keys.Control | Keys.X)); return true; }
            if (keyData == Keys.Escape && !_telaCheia) { _escolhidas.Clear(); _preview.LimparSelecao(); MarcarLinhasSelecionadas(); PedirAtualizarPosicao(); return true; }
        }

        // Peças selecionadas na prévia ("Editar a página"): como no Canva, os atalhos valem para o que está selecionado,
        // esteja o foco onde estiver (menos digitando num campo). Delete/Backspace remove, Ctrl+D duplica.
        if (!digitando && !_modoPoster && !_preview.Recortando && _preview.Selecionadas.Count > 0)
        {
            if (keyData is Keys.Delete or Keys.Back) { RemoverSelecao(_preview.Selecionadas); return true; }
            if (keyData == (Keys.Control | Keys.D)) { DuplicarSelecao(_preview.Selecionadas); return true; }
            if (keyData == (Keys.Control | Keys.G)) { AgruparSelecao(_preview.Selecionadas); return true; }
            if (keyData == (Keys.Control | Keys.Shift | Keys.G)) { DesagruparSelecao(_preview.Selecionadas); return true; }
            if (keyData == (Keys.Alt | Keys.Shift | Keys.L)) { AlternarTrava(_preview.Selecionadas); return true; }
            if (foco != _preview && (keyData & ~Keys.Shift) is Keys.Left or Keys.Right or Keys.Up or Keys.Down
                && _preview.Empurrar(keyData & ~Keys.Shift, keyData.HasFlag(Keys.Shift))) return true;
            if (keyData == Keys.Escape && !_telaCheia) { _preview.LimparSelecao(); return true; }
            if (keyData == (Keys.Control | Keys.C)) { CopiarPecas(PecasPorFoto(_preview.Selecionadas), _preview.Selecionadas); return true; }
            if (keyData == (Keys.Control | Keys.X)) { RecortarPecas(_preview.Selecionadas); return true; }
            if (keyData == (Keys.Control | Keys.Alt | Keys.C)) { CopiarEstilo(_preview.Selecionadas); return true; }
            if (keyData == (Keys.Control | Keys.Alt | Keys.V)) { ColarEstilo(_preview.Selecionadas); return true; }
            if (keyData == (Keys.Control | Keys.R)) { GirarPecasNaFolha(_preview.Selecionadas); return true; }
            // Camadas (como no Canva/PowerPoint): Ctrl+PageUp/PageDown uma camada; com Shift, até a frente/o fundo.
            // Ctrl+] / Ctrl+[ também (teclado americano).
            switch (keyData)
            {
                case Keys.Control | Keys.PageUp: case Keys.Control | Keys.OemCloseBrackets: MudarCamada(_preview.Selecionadas, 1); return true;
                case Keys.Control | Keys.PageDown: case Keys.Control | Keys.OemOpenBrackets: MudarCamada(_preview.Selecionadas, -1); return true;
                case Keys.Control | Keys.Shift | Keys.PageUp: case Keys.Control | Keys.Alt | Keys.OemCloseBrackets: MudarCamada(_preview.Selecionadas, 2); return true;
                case Keys.Control | Keys.Shift | Keys.PageDown: case Keys.Control | Keys.Alt | Keys.OemOpenBrackets: MudarCamada(_preview.Selecionadas, -2); return true;
            }
        }
        // Colar vale na janela toda (menos digitando num campo): peças copiadas, arquivos ou imagem.
        if (!digitando && keyData == (Keys.Control | Keys.V)) { Colar(); return true; }
        // Ctrl+A seleciona todas as peças da folha ativa (em qualquer lugar da janela, menos digitando).
        if (!digitando && !_modoPoster && keyData == (Keys.Control | Keys.A) && EditandoPagina) { _preview.SelecionarTudo(); return true; }
        // Folhas (como no Canva): Ctrl+Enter = nova folha em branco abaixo; Ctrl+Shift+D = duplicar a folha.
        if (!digitando && !_modoPoster && keyData == (Keys.Control | Keys.Enter)) { NovaFolhaEmBranco(); return true; }
        if (!digitando && !_modoPoster && keyData == (Keys.Control | Keys.Shift | Keys.D)) { DuplicarFolha(); return true; }

        // Arquivo
        switch (keyData)
        {
            case Keys.F11: AlternarTelaCheia(); return true;
            case Keys.F9: AlternarLaterais(); return true;
            case Keys.Control | Keys.K: Procurar(); return true;
            // Ctrl+/: tecla "/" do teclado americano (OemQuestion), do ABNT2 (0xC1, ao lado do Shift direito) ou do numérico.
            case Keys.F1: case Keys.Control | Keys.OemQuestion: case Keys.Control | (Keys)0xC1: case Keys.Control | Keys.Divide: MostrarAtalhos(); return true;
            case Keys.Escape when _telaCheia: AlternarTelaCheia(); return true;
            case Keys.Control | Keys.N: NovoProjeto(); return true;
            case Keys.Control | Keys.Shift | Keys.N:
            case Keys.Control | Keys.T: Janelas.Atual?.NovaAba(); return true;
            case Keys.Control | Keys.W: Janelas.Atual?.FecharAba(this); return true;
            case Keys.Control | Keys.Tab: Janelas.Atual?.ProximaAba(1); return true;
            case Keys.Control | Keys.Shift | Keys.Tab: Janelas.Atual?.ProximaAba(-1); return true;
            case Keys.Control | Keys.D1: case Keys.Control | Keys.D2: case Keys.Control | Keys.D3:
            case Keys.Control | Keys.D4: case Keys.Control | Keys.D5: case Keys.Control | Keys.D6:
            case Keys.Control | Keys.D7: case Keys.Control | Keys.D8: case Keys.Control | Keys.D9:
                Janelas.Atual?.IrParaAba((int)(keyData & Keys.KeyCode) - (int)Keys.D0); return true;
            case Keys.Control | Keys.O: AbrirProjetoDialogo(); return true;
            case Keys.Control | Keys.S: SalvarProjeto(comoNovo: false); return true;
            case Keys.Control | Keys.Shift | Keys.S: SalvarProjeto(comoNovo: true); return true;
            case Keys.Control | Keys.E: ExportarPdfDialogo(); return true;
            case Keys.Control | Keys.P:
                // Número digitado e ainda não confirmado (sem Enter/Tab) vale na impressão.
                for (var c = foco; c != null; c = c.Parent) if (c is NumericUpDown n) _ = n.Value;
                if (_btnImprimir.Enabled) Imprimir();
                return true;
            case Keys.Control | Keys.Shift | Keys.E: ExportarImagemDialogo(jpeg: false); return true;
            case Keys.Control | Keys.Shift | Keys.J: ExportarImagemDialogo(jpeg: true); return true;
            case Keys.Control | Keys.Alt | Keys.E: ExportarSelecaoDialogo(); return true;
        }

        if (!digitando)
        {
            switch (keyData)
            {
                case Keys.Control | Keys.Z: Desfazer(); return true;
                case Keys.Control | Keys.Y:
                case Keys.Control | Keys.Shift | Keys.Z: Refazer(); return true;
                case Keys.Control | Keys.Oemplus:
                case Keys.Control | Keys.Add: _preview.DefinirZoom(_preview.Zoom * 1.25f); return true;
                case Keys.Control | Keys.OemMinus:
                case Keys.Control | Keys.Subtract: _preview.DefinirZoom(_preview.Zoom / 1.25f); return true;
                case Keys.Control | Keys.D0:
                case Keys.Control | Keys.NumPad0: _preview.DefinirZoom(1f); return true;
            }
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private void AtualizarBarraEdicao()
    {
        AtualizarBarraSelecao();
        // Desfazer/refazer valem para qualquer mudança: sempre à vista.
        _btnDesfazer.Visible = _btnRefazer.Visible = true;
        _btnDesfazer.Enabled = _posHistorico > 0;
        _btnRefazer.Enabled = _posHistorico < _historico.Count - 1;

        if (EditandoPagina)
        {
            // "Voltar a folha ao original" fica no "⋯" da folha.
            _btnAcaoEdicao.Visible = false;
        }
        else if (_preview.Modo == ModoEdicao.MoverFoto)
        {
            _btnAcaoEdicao.Visible = _itens.Any(i => i.DeslocX != 0 || i.DeslocY != 0);
        }
        else _btnAcaoEdicao.Visible = false;
    }

    private void DesfazerEdicao()
    {
        if (EditandoPagina)
        {
            foreach (var chave in _ajustes.Keys.Where(k => k.Pagina == _paginaAtual).ToList())
                _ajustes.Remove(chave);
            foreach (var chave in _girosPeca.Keys.Where(k => k.Pagina == _paginaAtual).ToList())
                _girosPeca.Remove(chave);
        }
        else if (_preview.Modo == ModoEdicao.MoverFoto)
            foreach (var item in _itens) item.DeslocX = item.DeslocY = 0;

        AtualizarCelulasPreview();
        _preview.LimparSelecao();
        _preview.Invalidate();
        RegistrarEstado();
    }

    private void AtualizarZoom() => _rotuloZoom.Text = $"{_preview.Zoom * 100:0}%";

    /// <summary>
    /// Arquivos vindos do Explorer (menu do botão direito / Enviar para), de outra instância ou da linha de comando.
    /// Pode ser chamado de qualquer thread. Espera ~400 ms sem novos arquivos e adiciona tudo de uma vez.
    /// </summary>
    public void ReceberArquivos(string[] arquivos)
    {
        if (IsDisposed) return;
        if (InvokeRequired)
        {
            BeginInvoke(() => ReceberArquivos(arquivos));
            return;
        }
        TrazerParaFrente();
        if (arquivos.Length == 0) return;
        _pendentes.AddRange(arquivos);
        _timerChegada.Stop();
        _timerChegada.Start();
    }

    /// <summary>F1 / Ctrl+/ / botão "?": a lista de atalhos.</summary>
    private void MostrarAtalhos()
    {
        using var janela = new AtalhosForm();
        janela.ShowDialog(this);
    }
}
