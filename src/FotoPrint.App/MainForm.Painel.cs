using FotoPrint.Core;

namespace FotoPrint.App;

/// <summary>
/// Painel da direita (22/12/2026): aba <b>Folha</b> (o que vale para todas: MainForm.Lateral.cs e o pôster), aba
/// <b>Foto</b> (o que vale só para a foto clicada: aqui). Posição fica no painel da esquerda (MainForm.Posicao.cs). Cada assunto é uma
/// <see cref="SecaoPainel"/>. Clicar numa foto abre Foto; clicar no vazio da folha volta para Folha.
/// </summary>
sealed partial class MainForm
{
    private int _abaPainel;
    private Panel _painelDaFoto = null!;
    /// <summary>Última foto clicada: o painel continua nela quando a seleção some (frente e verso, pôster um por foto).</summary>
    private ItemImagem? _itemDoPainel;

    private Botao _btnEditarFoto = null!;
    private SecaoPainel _secMedida = null!, _secEnquadrar = null!, _secGirar = null!, _secMoldura = null!, _secLinhasFoto = null!;
    private Label _fotoNome = null!, _fotoDica = null!, _medidaVarias = null!, _medidaResolucao = null!;
    private MedidaFoto _medidaFoto = null!;
    private Interruptor _swTodasCopias = null!, _swContornoFoto = null!;
    private TableLayoutPanel _linhaTodasCopias = null!;
    private Segmentado _segEnquadrar = null!;
    private Botao _btnAjustarFoto = null!, _btnTirarRecorte = null!, _btnGirarPeca = null!, _btnEspelharH = null!, _btnEspelharV = null!;
    private Label _rotuloGiro = null!;
    private DeslizadorComNumero _giroFoto = null!;

    private const int AbaFolha = 0, AbaDaFoto = 1;

    /// <summary>Posição só existe onde dá para mexer nas peças (não no frente e verso nem no pôster de uma foto só).</summary>
    private bool TemAbaPosicao => !_modoPoster && !_frenteVerso;

    private void MostrarPainel(int aba)
    {
        if (aba != _abaPainel) ConcluirEdicaoPosicao();
        _abaPainel = aba;
        string folha = AbaPoster ? "Pôster" : "Folha";
        _segPainel.Opcoes = [folha, "Foto"];
        _segPainel.Selecionado = aba;
        _conteudoFotos.Visible = aba == AbaFolha && !AbaPoster;
        _conteudoPoster.Visible = aba == AbaFolha && AbaPoster;
        _painelDaFoto.Visible = aba == AbaDaFoto;
        MostrarAbaCamadas(_posicaoAberta); // o trabalho pode ter mudado: em alguns não há Posição
    }

    /// <summary>A pessoa clicou nesta foto (na folha, na lista ou nas camadas).</summary>
    private void AbrirFotoNoPainel(ItemImagem item)
    {
        _itemDoPainel = item;
        if (_abaPainel == AbaFolha) MostrarPainel(AbaDaFoto); else PedirAtualizarPosicao();
    }

    private void PainelSegueSelecao()
    {
        if (FotosSelecionadas() is [var primeira, ..]) _itemDoPainel = primeira;
    }

    /// <summary>As fotos em que o painel mexe: as selecionadas na folha ou, sem seleção, a última clicada.</summary>
    private List<ItemImagem> AlvoDoPainel()
    {
        ConferirEscolha();
        if (_escolhidas.Count > 0) return _itens.Where(_escolhidas.Contains).ToList(); // da lista, de qualquer folha
        var sel = EditandoPagina ? FotosSelecionadas() : [];
        if (sel.Count > 0) return sel;
        return _itemDoPainel is { } item && _itens.Contains(item) ? [item] : [];
    }

    /// <summary>As peças do alvo na folha (seleciona a foto se ela não estiver selecionada).</summary>
    private IReadOnlyList<int> IndicesDoPainel()
    {
        if (_modoPoster || AlvoDoPainel() is not [var item, ..]) return [];
        if (EditandoPagina)
        {
            if (_preview.Selecionadas.Count == 0) SelecionarItensNaFolha([item]);
            return _preview.Selecionadas.ToList();
        }
        int pagina = _paginas.FindIndex(p => p.Contains(item));
        if (pagina < 0) return [];
        if (!_preview.Pecas.Contains(item)) IrParaPagina(pagina, rolar: true);
        return _preview.Pecas.Select((p, i) => (p, i)).Where(t => t.p == item).Select(t => t.i).ToList();
    }

    /// <summary>Faz a mudança e devolve a seleção que o recálculo da folha tira (senão o painel perderia a foto).</summary>
    private void ComSelecao(Action mudar)
    {
        var sel = _preview.Selecionadas.ToList();
        var itens = FotosSelecionadas();
        bool naTela = PaginaNaTela == _paginaAtual;
        mudar();
        if (!EditandoPagina || itens.Count == 0 || _preview.Selecionadas.Count > 0) return;
        var mesmas = sel.Where(i => i < _preview.Pecas.Count && itens.Contains(_preview.Pecas[i])).ToList();
        if (mesmas.Count > 0) _preview.Selecionar(mesmas);
        else SelecionarItensNaFolha(itens.Where(_itens.Contains).ToList());
        // Com a medida nova a foto pode ter ido para outra folha: a tela vai junto.
        if (naTela && PaginaNaTela != _paginaAtual) IrParaPagina(_paginaAtual, rolar: true);
    }

    private void RecalcularComSelecao() => ComSelecao(Recalcular);

    // ---------------- Montagem da aba Foto ----------------

    private Panel MontarPainelFoto(ToolTip dicas)
    {
        _fotoNome = new Label { AutoSize = false, Height = 26, AutoEllipsis = true, Font = Tema.Fonte(11, FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft, Margin = new Padding(2, 0, 0, 0) };
        _fotoDica = new Label { AutoSize = true, Tag = "secundario", Font = Tema.Fonte(9), Margin = new Padding(2, 0, 0, 10) };

        // Fora das seções, sempre à vista (pedido de 23/12/2026).
        _btnEditarFoto = BotaoPainel("✎  Editar foto", "Abre no editor do app Fotos do Windows: cor, luz, manchas, fundo...\nAo salvar lá, a foto muda aqui. O arquivo original não é alterado.", EditarNoWindows);
        _btnEditarFoto.Height = 44;
        _btnEditarFoto.Margin = new Padding(0, 0, 0, 12);

        // --- Medida ---
        _medidaFoto = new MedidaFoto();
        _medidaFoto.Mudou += MedidaNoPainel;
        _medidaFoto.CadeadoClicado += (_, _) =>
        {
            if (AlvoDoPainel() is [var item]) AlternarCadeado(item);
        };
        _medidaFoto.VoltarClicado += (_, _) =>
        {
            if (AlvoDoPainel() is [var item]) VoltarMedida(item);
        };
        _swTodasCopias = new Interruptor { Checked = true, Width = 44 };
        _linhaTodasCopias = LinhaOpcao("Mudar todas as cópias", _swTodasCopias, null, dicas,
            "Ligado: a medida vale para todas as cópias desta foto.\nDesligado: muda só a peça clicada na folha.");
        _medidaVarias = Dica();
        _medidaVarias.Text = "Clique numa foto só para mudar a medida dela.";
        _medidaResolucao = new Label
        {
            Text = "⚠ Resolução baixa para este tamanho: pode sair borrada", AutoSize = true, Tag = "aviso", Font = Tema.Fonte(9),
            Padding = new Padding(6, 3, 6, 3), Margin = new Padding(0, 4, 0, 0), Visible = false,
        };
        _secMedida = new SecaoPainel("📐", "Medida", aberta: true, _medidaFoto, _linhaTodasCopias, _medidaVarias, _medidaResolucao);

        // --- Enquadrar ---
        _segEnquadrar = new Segmentado { Opcoes = ["Inteira", "Preencher", "Esticar"], Height = 40, Margin = new Padding(0, 0, 0, 8) };
        dicas.SetToolTip(_segEnquadrar, "Inteira: aparece toda, sem cortes.\nPreencher: ocupa o quadro todo e corta o que sobra.\nEsticar: deforma até ocupar o quadro.");
        _segEnquadrar.Escolheu += (_, _) => EnquadrarNoPainel(_segEnquadrar.Selecionado);
        _btnAjustarFoto = BotaoPainel("⬚  Recortar / ajustar a foto", "Arrastar a foto dentro do quadro ou cortar as bordas (duplo clique na foto)", RecortarNoPainel);
        _btnTirarRecorte = BotaoPainel("↺  Tirar o recorte", "A foto volta a aparecer inteira, como no arquivo", () =>
        {
            if (AlvoDoPainel() is [var item]) ComSelecao(() => TirarRecorte(item));
        });
        _btnTirarRecorte.Estilo = EstiloBotao.Fantasma;
        _secEnquadrar = new SecaoPainel("🖼", "Enquadrar", aberta: true, _segEnquadrar, _btnAjustarFoto, _btnTirarRecorte);

        // --- Girar e espelhar ---
        _btnGirarPeca = BotaoPainel("↻  Girar a peça", "Gira a peça 90° na folha, com a foto junto (Ctrl+R)", () => GirarPecasNaFolha(IndicesDoPainel()));
        var btnGirarFoto = BotaoPainel("⟳  Girar a foto", "Gira a foto 90° (todas as cópias)", () => { foreach (var item in AlvoDoPainel()) GirarFoto(item); });
        _btnEspelharH = BotaoPainel("⇋  Espelhar", "Inverte da esquerda para a direita", () => { var sel = IndicesDoPainel(); ComSelecao(() => EspelharPecas(sel, horizontal: true)); });
        _btnEspelharV = BotaoPainel("⇅  Virar", "Inverte de cima para baixo", () => { var sel = IndicesDoPainel(); ComSelecao(() => EspelharPecas(sel, horizontal: false)); });
        var gradeGirar = GradePainel(2, 2);
        gradeGirar.Controls.AddRange([_btnGirarPeca, btnGirarFoto, _btnEspelharH, _btnEspelharV]);
        _rotuloGiro = new Label { Text = "Inclinação da peça", AutoSize = true, Tag = "secundario", Font = Tema.Fonte(9), Margin = new Padding(0, 6, 0, 2) };
        _giroFoto = new DeslizadorComNumero(-180, 180, 1, 1, "°") { Width = 300, Margin = Padding.Empty };
        _giroFoto.Mudou += v =>
        {
            if (_painelDaFoto.Visible) GirarPeloPainel(v);
        };
        _giroFoto.Concluiu += (_, _) => ConcluirEdicaoPosicao();
        _secGirar = new SecaoPainel("⟳", "Girar e espelhar", aberta: false, gradeGirar, _rotuloGiro, _giroFoto);

        // --- Moldura e cantos ---
        Botao btnMoldura = null!;
        btnMoldura = BotaoPainel("◙  Escolher moldura…", "Polaroid, bordas, coração, estrela... e as suas", () =>
        {
            if (AlvoDoPainel() is { Count: > 0 } fotos) MostrarPopupMolduras(fotos, btnMoldura);
        });
        _posCantos = new ControleCantos(comTitulo: false) { Margin = Padding.Empty };
        dicas.SetToolTip(_posCantos.CampoDeslizador, "Arredondar os cantos: 0 = retos, 100 = totalmente redondos (vale para todas as cópias da foto)");
        dicas.SetToolTip(_posCantos.CampoNumero, "Arredondar os cantos: 0 = retos, 100 = totalmente redondos (vale para todas as cópias da foto)");
        _posCantos.Mudou += v =>
        {
            if (_carregandoPosicao || !_painelDaFoto.Visible) return;
            var fotos = AlvoDoPainel();
            if (fotos.Count == 0 || fotos.All(f => Math.Abs(f.Arredondar - v) < 0.001)) return;
            foreach (var f in fotos) f.Arredondar = v;
            _preview.Invalidate();
            _timerPosicao.Stop();
            _timerPosicao.Start();
        };
        _posCantos.Concluiu += (_, _) => ConcluirEdicaoPosicao();
        _secMoldura = new SecaoPainel("◙", "Moldura e cantos", aberta: false, btnMoldura,
            new Label { Text = "Arredondar os cantos", AutoSize = true, Tag = "secundario", Font = Tema.Fonte(9), Margin = new Padding(0, 8, 0, 4) }, _posCantos);

        // --- Contorno desta foto ---
        _swContornoFoto = new Interruptor { Width = 44 };
        var linhaContorno = LinhaOpcao("Contorno impresso", _swContornoFoto, null, dicas,
            "Linha impressa em volta, para cortar à mão, só nesta foto.\nPara todas: aba Folha, Contorno e linhas de corte.");
        _swContornoFoto.CheckedChanged += (_, _) =>
        {
            if (_carregandoPosicao) return;
            var sel = IndicesDoPainel();
            if (sel.Count > 0) DefinirContornoDasPecas(sel, _swContornoFoto.Checked);
        };
        Botao btnTracado = null!;
        btnTracado = BotaoPainel("✂  Corte da Silhouette…", "O corte da máquina acompanha a figura do PNG sem fundo. Não sai na impressão.", () =>
        {
            if (AlvoDoPainel() is { Count: > 0 } fotos) MostrarPopupTracado(fotos, btnTracado);
        });
        var notaTraco = Dica();
        notaTraco.Text = "A cor e a espessura valem para todos os contornos.";
        _secLinhasFoto = new SecaoPainel("⌗", "Contorno", aberta: false, [linhaContorno, .. ControlesDoTraco(contorno: true), notaTraco, btnTracado]);

        return ColunaRolavel(LargurasDasSecoes([_secMedida, _secEnquadrar, _secGirar, _secMoldura, _secLinhasFoto]),
            _fotoNome, _fotoDica, _btnEditarFoto, _secMedida, _secEnquadrar, _secGirar, _secMoldura, _secLinhasFoto);

        Botao BotaoPainel(string texto, string dica, Action acao)
        {
            var b = new Botao { Text = texto, Height = 40, Width = 300, Margin = new Padding(0, 0, 6, 6) };
            dicas.SetToolTip(b, dica);
            b.Click += (_, _) => acao();
            return b;
        }
    }

    /// <summary>Botões lado a lado, na largura da seção.</summary>
    private static TableLayoutPanel GradePainel(int colunas, int linhas)
    {
        var g = new GradeDeBotoes { AutoSize = true, ColumnCount = colunas, RowCount = linhas, Margin = Padding.Empty };
        for (int c = 0; c < colunas; c++) g.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / colunas));
        return g;
    }

    /// <summary>Tabela em que cada botão ocupa a célula toda.</summary>
    private sealed class GradeDeBotoes : TableLayoutPanel
    {
        protected override void OnControlAdded(ControlEventArgs e) { e.Control!.Dock = DockStyle.Fill; base.OnControlAdded(e); }
    }

    private static Action<int> LargurasDasSecoes(IReadOnlyList<SecaoPainel> secoes) =>
        largura => { foreach (var s in secoes) s.Ajustar(largura); };

    // ---------------- O que o painel muda ----------------

    /// <summary>Medida digitada: vale para a foto (todas as cópias) ou, com a chave desligada, só para a peça clicada.</summary>
    private void MedidaNoPainel(double l, double a)
    {
        if (!_carregandoPosicao && AlvoDoPainel() is [var item]) MudarMedida(item, l, a);
    }

    private void MudarMedida(ItemImagem item, double l, double a)
    {
        if (PodeMedirSoAPeca(item) && !_swTodasCopias.Checked)
        {
            _preview.MedirSelecao(l, a);
            _timerPosicao.Stop();
            _timerPosicao.Start();
            return;
        }
        if (ModoLivreElementos)
        {
            (item.LarguraMm, item.AlturaMm) = (l, a);
            // Peça fixa numa folha manual: muda a moldura dela (o canto de cima fica no lugar).
            if (item.Fixa) item.MolduraFixa = item.MolduraFixa with { Largura = l, Altura = a };
        }
        else (item.ProntaLarguraMm, item.ProntaAlturaMm) = (l, a);
        RecalcularComSelecao();
    }

    private (double L, double A) MedidaDaFoto(ItemImagem item) =>
        // Peça já mexida na folha (esticada, ou puxada pela alça agora): a medida dela.
        _preview.PecaSozinha is { } s && s.Indice < _preview.Pecas.Count && _preview.Pecas[s.Indice] == item
            && _ajustes.TryGetValue((_paginaAtual, s.Indice), out var r) ? (r.Largura, r.Altura) : TamanhoNaFolha(item);

    private void MostrarMedidaEm(MedidaFoto campos, ItemImagem item)
    {
        var (l, a) = MedidaDaFoto(item);
        campos.Mostrar(l, a, item.ProporcaoTravada, !ModoLivreElementos && item.TemMedidaPronta, _montandoPoster ? 500 : 100);
    }

    private void AlternarCadeado(ItemImagem item)
    {
        item.ProporcaoTravada = !item.ProporcaoTravada;
        RecalcularComSelecao();
    }

    private void VoltarMedida(ItemImagem item)
    {
        item.ProntaLarguraMm = item.ProntaAlturaMm = 0;
        RecalcularComSelecao();
    }

    // ---------------- Medida direto na lista ----------------

    /// <summary>Campos da medida abertos em cima de uma linha; um de cada vez.</summary>
    private (MedidaFoto Campos, ItemImagem Item)? _medidaNaLista;
    private readonly List<Control> _tapadosPelaMedida = [];

    private void EditarMedidaNaLista(Control pai, Rectangle onde, ItemImagem item)
    {
        FecharMedidaNaLista();
        if (_layout == null || !(ModoLivreElementos || ProntoSimples)) return;
        var campos = new MedidaFoto(compacta: true) { Bounds = onde };
        _medidaNaLista = (campos, item);
        campos.Mudou += (l, a) => { MudarMedida(item, l, a); MostrarMedidaEm(campos, item); };
        campos.CadeadoClicado += (_, _) => { AlternarCadeado(item); MostrarMedidaEm(campos, item); };
        campos.VoltarClicado += (_, _) => { VoltarMedida(item); FecharMedidaNaLista(); };
        campos.Terminou += () => { if (_medidaNaLista?.Campos == campos) FecharMedidaNaLista(); };
        // O que fica embaixo dos campos (medida, cópias e "…" da linha) some enquanto edita.
        _tapadosPelaMedida.AddRange(pai.Controls.Cast<Control>().Where(c => c.Visible && c.Left >= onde.Left && c.Bounds.IntersectsWith(onde) && c.Bottom > onde.Top + Tema.E(4)));
        foreach (var c in _tapadosPelaMedida) c.Visible = false;
        pai.Controls.Add(campos);
        Tema.Aplicar(campos);
        campos.BringToFront();
        MostrarMedidaEm(campos, item);
        campos.Comecar();
    }

    private void FecharMedidaNaLista()
    {
        if (_medidaNaLista is not { } aberta) return;
        _medidaNaLista = null;
        ConcluirEdicaoPosicao();
        aberta.Campos.Visible = false;
        foreach (var c in _tapadosPelaMedida) c.Visible = true;
        _tapadosPelaMedida.Clear();
        // Fecha depois: o aviso pode ter vindo de um dos campos dela.
        BeginInvoke(() => { aberta.Campos.Parent?.Controls.Remove(aberta.Campos); aberta.Campos.Dispose(); });
    }

    private bool PodeMedirSoAPeca(ItemImagem item) =>
        item.Copias > 1 && EditandoPagina && _preview.PecaSozinha is { } p && _preview.Pecas[p.Indice] == item && PodeMexerEntreFolhas(avisar: false);

    private void RecortarNoPainel()
    {
        var sel = IndicesDoPainel();
        if (sel.Count > 0 && !ImpedidoPelaTrava(sel)) _preview.IniciarAjusteNaMoldura(sel[0]);
    }

    private void EnquadrarNoPainel(int jeito)
    {
        var fotos = AlvoDoPainel();
        if (jeito == 2)
        {
            if (_preview.PermitirEsticar && IndicesDoPainel() is { Count: > 0 } sel) EsticarPecas(sel);
            else Avisar("Esticar não vale aqui: use uma folha de Fotos, sem multiplicar a lista.");
        }
        else ComSelecao(() => DefinirCorteDasFotos(fotos, cortar: jeito == 1));
        AtualizarPainelPosicao();
    }

    // ---------------- Mostrar a foto no painel ----------------

    private void AtualizarSecoesDaFoto()
    {
        var alvo = AlvoDoPainel();
        bool tem = alvo.Count > 0;
        var item = tem ? alvo[0] : null;
        _fotoNome.Text = !tem ? "Nenhuma foto escolhida" : alvo.Count == 1 ? item!.Nome : $"{alvo.Count} fotos escolhidas";
        _fotoDica.Text = _itens.Count == 0 ? "Adicione fotos e clique numa delas."
            : !tem ? "Clique numa foto, na folha ou na lista." : "O que mudar aqui vale só para " + (alvo.Count == 1 ? "esta foto." : "estas fotos.");
        bool medida = tem && (ModoLivreElementos || ProntoSimples);
        _secMedida.Visible = medida;
        _secEnquadrar.Visible = _secMoldura.Visible = _secLinhasFoto.Visible = tem && !_modoPoster;
        _secGirar.Visible = tem;
        _btnEditarFoto.Visible = tem && alvo.Any(f => !f.Vazia);
        if (item == null) return;

        // Medida
        _medidaFoto.Visible = alvo.Count == 1;
        _medidaVarias.Visible = alvo.Count > 1;
        _linhaTodasCopias.Visible = alvo.Count == 1 && PodeMedirSoAPeca(item);
        if (medida && _layout != null)
        {
            var (l, a) = MedidaDaFoto(item);
            MostrarMedidaEm(_medidaFoto, item);
            _secMedida.Resumo = alvo.Count == 1 ? Medidas.FormatarTamanhoCm(l, a) : "várias fotos";
        }
        _medidaResolucao.Visible = alvo.Count == 1 && (_listaImagens.Controls.OfType<LinhaImagem>().FirstOrDefault(x => x.Item == item)?.AlertaResolucao ?? false);

        // Enquadrar
        var geral = _swCortar.Checked ? Encaixe.Preencher : Encaixe.Ajustar;
        var jeitos = alvo.Select(f => f.EncaixeCom(geral)).Distinct().ToList();
        _segEnquadrar.Selecionado = jeitos.Count > 1 ? -1 : jeitos[0] switch { Encaixe.Esticar => 2, Encaixe.Preencher => 1, _ => 0 };
        _btnTirarRecorte.Visible = alvo.Count == 1 && item.Recorte != null;
        _btnAjustarFoto.Enabled = alvo.Count == 1 && EditandoPagina;
        _secEnquadrar.Resumo = (_segEnquadrar.Selecionado switch { 0 => "inteira", 1 => "preenche o quadro", 2 => "esticada", _ => "cada uma de um jeito" })
            + (item.Recorte != null ? " · recortada" : "");

        // Girar
        _btnGirarPeca.Enabled = EditandoPagina;
        _btnEspelharH.Enabled = _btnEspelharV.Enabled = !_modoPoster;
        var sozinha = EditandoPagina ? _preview.PecaSozinha : null;
        _rotuloGiro.Visible = _giroFoto.Visible = EditandoPagina;
        _giroFoto.Enabled = sozinha != null;
        double giro = sozinha is { } p ? (p.Giro > 180 ? p.Giro - 360 : p.Giro) : 0;
        if (!_giroFoto.ContainsFocus) _giroFoto.Valor = Math.Round(giro, 1);
        _secGirar.Resumo = string.Join(" · ", new[]
        {
            Math.Abs(giro) > 0.05 ? $"peça {giro:0.#}°" : "", item.Rotacao != 0 ? $"foto {item.Rotacao}°" : "",
            item.EspelharH || item.EspelharV ? "espelhada" : "",
        }.Where(t => t.Length > 0));

        // Moldura e cantos
        _posCantos.Enabled = _presetEfetivo?.Formato != Formato.Circulo;
        _posCantos.Valor = item.Arredondar;
        string moldura = item.MolduraEstilo is { } m ? (m.Nome.Length > 0 ? m.Nome : "personalizada") : "sem moldura";
        _secMoldura.Resumo = moldura + (item.Arredondar > 0 ? $" · cantos {item.Arredondar * 100:0}" : "");

        // Linhas
        _swContornoFoto.Checked = alvo.All(f => f.ContornoCom(_swContorno.Checked));
        _secLinhasFoto.Resumo = string.Join(" · ", new[]
        {
            _swContornoFoto.Checked ? "contorno impresso" : "", alvo.Any(f => f.TracadoMm != null) ? "corte da Silhouette" : "",
        }.Where(t => t.Length > 0));
    }
}
