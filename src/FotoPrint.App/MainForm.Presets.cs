using FotoPrint.Core;

namespace FotoPrint.App;

sealed partial class MainForm
{
    // ---------------- Catálogo e presets ----------------

    private void CarregarCatalogo()
    {
        _presets.Clear();
        _presets.AddRange(PresetsFabrica.Criar());
        _presets.AddRange(_arm.CarregarPresets());
        // Ordem escolhida pelo usuário (botão direito no card). Os que não estão na lista ficam no fim, na ordem normal.
        if (_config.OrdemPresets.Count > 0)
        {
            var posicao = _config.OrdemPresets.Select((nome, i) => (nome, i))
                .GroupBy(x => x.nome, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First().i, StringComparer.OrdinalIgnoreCase);
            var ordenados = _presets.Select((p, i) => (p, i))
                .OrderBy(x => posicao.TryGetValue(x.p.Nome, out var k) ? k : int.MaxValue).ThenBy(x => x.i)
                .Select(x => x.p).ToList();
            _presets.Clear();
            _presets.AddRange(ordenados);
        }
        _papeis.Clear();
        _papeis.Add(Papel.A4);
        _papeis.AddRange(_arm.CarregarPapeis());
    }

    // ---------------- Ordem dos presets (botão direito no card) ----------------

    private ContextMenuStrip MenuOrdemPreset(Preset preset)
    {
        var menu = new ContextMenuStrip { ShowImageMargin = false, Font = Tema.Fonte(10) };
        void Item(string texto, Action acao) { var mi = new ToolStripMenuItem(texto); mi.Click += (_, _) => acao(); menu.Items.Add(mi); }
        Item("⇈  Primeiro da categoria", () => MoverPreset(preset, int.MinValue));
        Item("↑  Para cima", () => MoverPreset(preset, -1));
        Item("↓  Para baixo", () => MoverPreset(preset, +1));
        Item("⇊  Último da categoria", () => MoverPreset(preset, int.MaxValue));
        menu.Items.Add(new ToolStripSeparator());
        Item($"↑  Subir a categoria \"{preset.Categoria}\"", () => MoverCategoria(preset, -1));
        Item($"↓  Descer a categoria \"{preset.Categoria}\"", () => MoverCategoria(preset, +1));
        menu.Opening += (_, _) =>
        {
            var p = Tema.Atual;
            menu.BackColor = p.Superficie;
            foreach (ToolStripItem i in menu.Items) { i.BackColor = p.Superficie; i.ForeColor = p.Texto; }
        };
        return menu;
    }

    // Arrastar um card para outro lugar da MESMA categoria muda a ordem (com barra azul mostrando onde entra).
    private Point? _inicioArrasteCard;
    private bool _ignorarCliqueCard;

    private void PrepararArraste(CardPreset card)
    {
        card.AllowDrop = true;
        card.MouseDown += (_, e) =>
        {
            _ignorarCliqueCard = false;
            if (e.Button == MouseButtons.Left) _inicioArrasteCard = e.Location;
        };
        card.MouseUp += (_, _) => _inicioArrasteCard = null;
        card.MouseMove += (_, e) =>
        {
            if (_inicioArrasteCard is not Point ini || e.Button != MouseButtons.Left) return;
            var lim = SystemInformation.DragSize;
            if (Math.Abs(e.X - ini.X) < lim.Width && Math.Abs(e.Y - ini.Y) < lim.Height) return;
            _inicioArrasteCard = null;
            _ignorarCliqueCard = true; // o "soltar" não pode virar clique (selecionar o tamanho)
            card.DoDragDrop(new DataObject(typeof(CardPreset).FullName!, card), DragDropEffects.Move);
            foreach (var c in _cards) c.MarcaArraste = 0;
        };
        card.DragOver += (_, e) =>
        {
            var origem = e.Data?.GetData(typeof(CardPreset).FullName!) as CardPreset;
            bool pode = origem != null && origem != card && Catalogo.MesmoNome(origem.Preset.Categoria, card.Preset.Categoria);
            e.Effect = pode ? DragDropEffects.Move : DragDropEffects.None;
            foreach (var c in _cards) if (c != card) c.MarcaArraste = 0;
            card.MarcaArraste = pode ? (card.PointToClient(new Point(e.X, e.Y)).X < card.Width / 2 ? -1 : 1) : 0;
        };
        card.DragLeave += (_, _) => card.MarcaArraste = 0;
        card.DragDrop += (_, e) =>
        {
            var origem = e.Data?.GetData(typeof(CardPreset).FullName!) as CardPreset;
            int lado = card.MarcaArraste;
            card.MarcaArraste = 0;
            if (origem == null || origem == card || lado == 0) return;
            var grupos = GruposDePresets();
            var grupo = grupos.First(g => g.Contains(card.Preset));
            if (!grupo.Contains(origem.Preset)) return;
            grupo.Remove(origem.Preset);
            int i = grupo.IndexOf(card.Preset) + (lado > 0 ? 1 : 0);
            grupo.Insert(i, origem.Preset);
            BeginInvoke(() => AplicarOrdem(grupos)); // depois que o arraste terminar (os cards são refeitos)
        };
    }

    private List<List<Preset>> GruposDePresets() =>
        _presets.GroupBy(p => p.Categoria, StringComparer.OrdinalIgnoreCase).Select(g => g.ToList()).ToList();

    /// <summary>Move dentro da categoria: −1/+1 = um lugar; int.MinValue/MaxValue = primeiro/último.</summary>
    private void MoverPreset(Preset preset, int passo)
    {
        var grupos = GruposDePresets();
        var grupo = grupos.First(g => g.Contains(preset));
        int i = grupo.IndexOf(preset);
        int novo = passo == int.MinValue ? 0 : passo == int.MaxValue ? grupo.Count - 1 : Math.Clamp(i + passo, 0, grupo.Count - 1);
        if (novo == i) return;
        grupo.RemoveAt(i);
        grupo.Insert(novo, preset);
        AplicarOrdem(grupos);
    }

    private void MoverCategoria(Preset preset, int passo)
    {
        var grupos = GruposDePresets();
        int i = grupos.FindIndex(g => g.Contains(preset));
        int novo = Math.Clamp(i + passo, 0, grupos.Count - 1);
        if (novo == i) return;
        var grupo = grupos[i];
        grupos.RemoveAt(i);
        grupos.Insert(novo, grupo);
        AplicarOrdem(grupos);
    }

    private void AplicarOrdem(List<List<Preset>> grupos)
    {
        _presets.Clear();
        _presets.AddRange(grupos.SelectMany(g => g));
        _config.OrdemPresets = _presets.Select(p => p.Nome).ToList();
        SalvarConfig();
        MontarCardsPresets();
        Recalcular(); // os cards novos precisam do desenho da folha
        MostrarModoTamanho();
    }

    private void MontarCardsPresets()
    {
        // Refazer os cards não pode jogar a lateral de volta para o topo: a rolagem fica onde estava.
        var coluna = (_conteudoFotos as RolagemFina)?.Conteudo;
        var rolagem = coluna?.AutoScrollPosition ?? Point.Empty;
        _painelPresets.SuspendLayout();
        foreach (var c in _painelPresets.Controls.Cast<Control>().ToList()) c.Dispose();
        _painelPresets.Controls.Clear();
        _cards.Clear();

        bool curta = !_todosTamanhos && _buscaTamanho.Text.Trim().Length == 0;
        if (curta) foreach (var preset in TamanhosDaVez()) _painelPresets.Controls.Add(NovoCard(preset, ordenavel: false));
        else
        {
            var achados = _presets.Where(p => BuscaDeAcoes.Pontuar(_buscaTamanho.Text, p.Nome, $"{p.Categoria} {p.DescricaoTamanho}") > 0).ToList();
            foreach (var grupo in achados.GroupBy(p => p.Categoria, StringComparer.OrdinalIgnoreCase))
            {
                // Título da categoria na largura toda: os cards do grupo começam numa linha nova.
                _painelPresets.Controls.Add(TituloDeCards(grupo.Key));
                foreach (var preset in grupo) _painelPresets.Controls.Add(NovoCard(preset, ordenavel: true));
            }
            if (achados.Count == 0) _painelPresets.Controls.Add(TituloDeCards("Nenhum tamanho com esse nome. Use \"Por medida\"."));
        }
        _btnTodosTamanhos.Text = curta ? $"Ver todos os tamanhos ({_presets.Count})" : "Mostrar menos";
        _painelPresets.ResumeLayout();
        AjustarLarguraCards();
        Tema.Aplicar(_painelPresets);
        if (coluna != null) { coluna.AutoScrollPosition = new Point(-rolagem.X, -rolagem.Y); coluna.Parent?.Invalidate(true); }
    }

    private const int CardsNaVez = 6;

    /// <summary>Os cartões à vista sem abrir a lista toda: o atual, os últimos usados e os primeiros do catálogo.</summary>
    private List<Preset> TamanhosDaVez()
    {
        var usados = _config.TamanhosUsados.Select(n => _presets.FirstOrDefault(p => Catalogo.MesmoNome(p.Nome, n))).OfType<Preset>();
        var lista = usados.Concat(_presets).Distinct().Take(CardsNaVez).ToList();
        if (_modoTamanho == 0 && _presets.Contains(_presetAtual) && !lista.Contains(_presetAtual)) { lista.Insert(0, _presetAtual); lista.RemoveAt(lista.Count - 1); }
        return lista;
    }

    private Label TituloDeCards(string texto) => new()
    {
        Text = texto,
        AutoSize = false,
        Height = Tema.E(26),
        Width = Math.Max(100, _larguraCards - 4),
        TextAlign = ContentAlignment.BottomLeft,
        Tag = "secundario",
        Font = Tema.Fonte(9, FontStyle.Bold),
        Margin = Tema.E(new Padding(2, _painelPresets.Controls.Count == 0 ? 0 : 8, 0, 6)),
    };

    private CardPreset NovoCard(Preset preset, bool ordenavel)
    {
        var card = new CardPreset(preset) { Selecionado = _modoTamanho == 0 && preset == _presetAtual };
        card.Click += (_, _) =>
        {
            if (_ignorarCliqueCard) { _ignorarCliqueCard = false; return; }
            // Clicar no tamanho que já está ativo desliga o molde: volta cada foto para a sua medida.
            if (_modoTamanho == 0 && preset == _presetAtual && !_frenteVerso) EscolherModoTamanho(ModoElementos);
            else SelecionarPreset(preset);
        };
        // A ordem é a do catálogo inteiro: só se muda com a lista toda aberta.
        if (ordenavel) { card.ContextMenuStrip = MenuOrdemPreset(preset); PrepararArraste(card); }
        CardPreset.Dicas.SetToolTip(card, $"{preset.Nome}  ·  {preset.DescricaoTamanho}" + (ordenavel ? "\nArraste para mudar a ordem (ou botão direito)." : ""));
        _cards.Add(card);
        return card;
    }

    private void LembrarTamanho(Preset preset)
    {
        if (_config.TamanhosUsados.FirstOrDefault() == preset.Nome) return;
        _config.TamanhosUsados.RemoveAll(n => Catalogo.MesmoNome(n, preset.Nome));
        _config.TamanhosUsados.Insert(0, preset.Nome);
        if (_config.TamanhosUsados.Count > 12) _config.TamanhosUsados.RemoveRange(12, _config.TamanhosUsados.Count - 12);
        SalvarConfig();
    }

    private int _larguraCards = 300;

    private void AjustarLarguraCards()
    {
        // Duas colunas de cards (cada card tem 6 px de margem à direita).
        int w = Math.Max(120, _larguraCards / 2 - Tema.E(8));
        foreach (var card in _cards) card.Width = w;
        foreach (var titulo in _painelPresets.Controls.OfType<Label>()) titulo.Width = Math.Max(100, _larguraCards - 4);
    }

    /// <summary>
    /// Seleciona o preset e carrega o que é dele: "Cortar" (foto no quadro) e a margem de segurança.
    /// Ex.: "Folha A4 inteira" vem com a foto inteira; "3×4" vem cortando e com 0,6 cm de margem.
    /// "Espaço entre fotos" e "Linhas até a borda" valem para todos e não mudam.
    /// </summary>
    /// <remarks>Escolher um tamanho arruma todas as fotos de novo nele (22/12/2026): antes voltavam as posições guardadas do tamanho anterior, uma foto por folha.</remarks>
    private void SelecionarPreset(Preset preset)
    {
        if (ModoLivreElementos) FixarCortesDoLivre();
        if (!_carregando && (_modoTamanho != 0 || preset != _presetAtual)) ReagruparNoMolde();
        _presetAtual = _presetPronto = preset;
        bool antes = _carregando;
        _carregando = true;
        _modoTamanho = 0;
        _segTamanho.Selecionado = SegDoModo(0);
        MostrarModoTamanho();
        _swCortar.Checked = preset.Encaixe == Encaixe.Preencher;
        _swContorno.Checked = preset.LinhaCorte;
        _numMargem.Value = Math.Clamp((decimal)Math.Round(Medidas.MmParaCm(preset.MargemSegurancaEfetivaMm), 1),
            _numMargem.Minimum, _numMargem.Maximum);
        _carregando = antes;

        if (!_carregando) LembrarTamanho(preset);
        // Escolhido por fora dos cartões (Procurar, página inicial): ele aparece entre os da vez.
        if (_cards.All(c => c.Preset != preset)) MontarCardsPresets();
        foreach (var card in _cards) card.Selecionado = card.Preset == preset;
        _paginaAtual = 0;
        if (!_carregando) Recalcular();
    }

    /// <summary>
    /// Tira o "cortar / foto inteira" escolhido só para algumas fotos (o ✂ da linha, ou a alça do lado da peça no modo
    /// livre, que marca a foto como cortada), para a chave "Preencher a peça" valer para todas. Foto esticada continua.
    /// Chamado ao mexer na chave e ao sair do livre para um tamanho pronto (antes a marca do livre continuava cortando
    /// no pronto, com a chave desligada e sem efeito: bug relatado em 16/12/2026).
    /// </summary>
    /// <summary>
    /// Saindo do Livre para um tamanho pronto: o que foi cortado no Livre (por qualquer meio: alça do lado, medida com o
    /// cadeado solto e "Preencher", ajustar na moldura) vira a versão da foto no trabalho. O pedaço que aparece em cada
    /// peça é gravado como recorte (`ItemImagem.Recorte`), e o tamanho pronto trabalha em cima dele (pedido do usuário,
    /// 16/12/2026). Depois as marcas de corte por foto saem, para a chave "Preencher a peça" valer.
    /// </summary>
    private void FixarCortesDoLivre()
    {
        var feitas = new HashSet<ItemImagem>();
        for (int p = 0; p < _paginas.Count; p++)
        {
            var celulas = CelulasDaPagina(p);
            for (int i = 0; i < _paginas[p].Count && i < celulas.Count; i++)
            {
                var item = _paginas[p][i];
                if (item.Vazia || !feitas.Add(item)) continue;
                if (item.EncaixeCom(_presetEfetivo.Encaixe) != Encaixe.Preencher) continue;
                var area = Molduras.AreaDaFoto(Renderizador.MolduraDe(item), celulas[i]);
                var (pos, rot) = EncaixeImagem.CalcularComRotacao(item.LarguraPx, item.AlturaPx, area, Encaixe.Preencher,
                    _presetEfetivo.GirarImagemAuto, item.Rotacao, item.DeslocX, item.DeslocY);
                if (Core.Recorte.DoQueAparece(pos.Origem, item.LarguraPx, item.AlturaPx, rot, item.Recorte) is not { } novo) continue;
                item.Recorte = novo;
                item.DeslocX = item.DeslocY = 0;
            }
        }
        LimparCortePorFoto();
    }

    private void LimparCortePorFoto()
    {
        foreach (var item in _itens)
            if (item.EncaixeProprio is Encaixe.Preencher or Encaixe.Ajustar) item.EncaixeProprio = null;
    }

    private void OpcoesAlteradas()
    {
        if (_carregando) return;
        _config.UsarEspacamento = _swEspaco.Checked;
        _config.EspacamentoCm = (double)_numEspaco.Value;
        SalvarConfig();
        Recalcular();
    }

    private Preset PresetEfetivo()
    {
        var p = _presetAtual.Clonar();
        p.Encaixe = _swCortar.Checked ? Encaixe.Preencher : Encaixe.Ajustar;
        p.LinhaCorte = _swContorno.Checked;
        p.EspacamentoMm = _swEspaco.Checked ? Medidas.CmParaMm((double)_numEspaco.Value) : 0;
        p.MargemSegurancaMm = Medidas.CmParaMm((double)_numMargem.Value);
        return ComMarcas(p);
    }

    // ---- Aba Recorte: margem no formato do Print & Cut do Silhouette (pedido de 18/12/2026) ----
    private bool MarcasAtivas => _modoRecorte && !_config.RecorteMargemNormal;
    private double SilhInsetMm => _config.SilhInsetMm > 0 ? _config.SilhInsetMm : MarcasSilhouette.InsetPadraoMm;
    private double SilhComprimentoMm => _config.SilhComprimentoMm > 0 ? _config.SilhComprimentoMm : MarcasSilhouette.ComprimentoPadraoMm;
    private IReadOnlyList<Retangulo>? ZonasMarcas(Papel papel) => MarcasAtivas ? MarcasSilhouette.Zonas(papel, SilhInsetMm, SilhComprimentoMm) : null;

    /// <summary>Com as marcas do Silhouette, a margem da folha é o "Inserir" do Studio (no lugar da margem de segurança).</summary>
    private Preset ComMarcas(Preset p)
    {
        if (!MarcasAtivas) return p;
        var c = p.Clonar();
        c.MargemSegurancaMm = SilhInsetMm;
        return c;
    }

    private void AbrirEditor()
    {
        using var editor = new EditorPresetsForm(_presets, _papeis, _arm, MargensPara);
        editor.ShowDialog(this);
        if (!editor.Alterado) return;
        var selecionar = _presets.Contains(_presetAtual) ? _presetAtual : _presets[0];
        MontarCardsPresets();
        SelecionarPreset(selecionar);
    }
}
