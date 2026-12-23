using FotoPrint.Core;

namespace FotoPrint.App;

/// <summary>Ferramentas da foto na barra de cima (como no Canva): sempre à vista, valem para o que está selecionado.</summary>
sealed partial class MainForm
{
    private ContextMenuStrip _menuAlinhar = null!;

    private FlowLayoutPanel _barraSelecao = null!;
    private readonly Dictionary<string, Botao> _botoesSelecao = [];

    /// <summary>
    /// Barra de ferramentas da faixa de cima (como no Canva), em seções separadas por um traço:
    /// a foto (editar, recortar, espelhar, cantos) | organizar (alinhar ▾, travar, Organizar) | linhas de corte ▾.
    /// Sempre à vista; o que depende de peça selecionada fica apagado sem seleção. Em tela estreita, os de menos
    /// uso saem primeiro (Organizar, cantos, espelhar).
    /// </summary>
    private FlowLayoutPanel MontarBarraSelecao(ToolTip dicas)
    {
        var barra = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Anchor = AnchorStyles.None, Margin = Padding.Empty };
        void Botao(string id, string icone, string dica, Action<Botao> aoClicar, int largura = 36)
        {
            var b = new Botao { Text = icone, Width = largura, Height = 40, Estilo = EstiloBotao.Fantasma, Margin = new Padding(0, 0, 2, 0), Enabled = false };
            dicas.SetToolTip(b, dica);
            b.Click += (_, _) => aoClicar(b);
            _botoesSelecao[id] = b;
            barra.Controls.Add(b);
        }
        void Traco(string id)
        {
            var t = new Divisoria { Anchor = AnchorStyles.None, Margin = new Padding(7, 0, 9, 0) };
            _divisorias[id] = t;
            barra.Controls.Add(t);
        }
        // A foto
        Botao("editar", "✎", "Editar foto no app Fotos do Windows: cor, luz, manchas, fundo...\nAo salvar lá, a foto muda aqui", _ => EditarNoWindows());
        // Uma ferramenta só (12/12/2026): abre o "ajustar na moldura"; a barra embaixo da foto troca para o recorte
        // com proporções prontas (e volta).
        Botao("moldura", "⬚", "Recortar / ajustar a foto (duplo clique): arraste a foto, cantos aumentam, Shift estica.\n" +
            "Na barra embaixo da foto, \"Recortar\" corta as bordas com proporções prontas (3 × 4, 10 × 15...).", _ =>
        {
            if (_preview.Selecionadas.Count == 1) RecortarNoPainel();
        });
        Botao("espelhar", "⇋  ▾", "Espelhar", b =>
        {
            var sel = _preview.Selecionadas.ToList();
            var m = new MenuCanva();
            m.Item("⇋", "Na horizontal", () => EspelharPecas(sel, horizontal: true));
            m.Item("⇅", "Na vertical", () => EspelharPecas(sel, horizontal: false));
            MostrarMenu(m.Pronto(), b, new Point(0, b.Height + 2));
        }, 52);
        Botao("cantos", "▢", "Arredondar os cantos", _ =>
        {
            var fotos = AlvoDoPainel();
            if (fotos.Count > 0) MostrarPopupCantos(fotos);
        });
        Botao("tracar", "✂", "Traçado da figura (Silhouette): o corte da máquina acompanha o PNG sem fundo.\nNão imprime e não mexe no contorno da peça (⌗)", b =>
        {
            var fotos = AlvoDoPainel();
            if (fotos.Count > 0) MostrarPopupTracado(fotos, b);
        });
        Botao("molduras", "◙", "Molduras (como no Canva): com foto selecionada, Polaroid, bordas, coração, estrela... e as suas;\nsem seleção, adiciona uma moldura vazia para arrastar uma foto da lista para dentro", b =>
        {
            var fotos = AlvoDoPainel();
            if (_preview.Selecionadas.Count + _escolhidas.Count > 0 && fotos.Count > 0) { MostrarPopupMolduras(fotos, b); return; }
            var m = new MenuCanva();
            foreach (var (nome, estilo, l, a) in ModelosVazios)
                m.Item("◙", nome, () => AdicionarMolduraVazia(estilo, l, a, null));
            MostrarMenu(m.Pronto(), b, new Point(0, b.Height + 2));
        });
        Traco("organizar");
        // Organizar
        Botao("alinhar", "⊟  ▾", "Alinhar: 1 peça (ou um grupo) em relação à folha; várias, entre si", b =>
            _menuAlinhar.Show(b, 0, b.Height + 2), 52);
        Botao("travar", "🔒", "Travar: a peça não sai do lugar (Alt+Shift+L). Só no modo livre.", _ => AlternarTrava(_preview.Selecionadas));
        Botao("organizar", "🗂", "Posição: alinhar, medida, lugar na folha e quem fica por cima", _ => AbrirPainelPosicao());
        Traco("corte");
        // Linhas de corte (vale para a folha toda, com ou sem seleção)
        Botao("corte", "⌗  ▾", "Linhas impressas (para cortar à mão): contorno das fotos e guias até a borda (refiladora), espessura e cor.\nO corte da Silhouette é a tesoura ao lado", b => MostrarPopupCorte(b), 52);
        return barra;
    }

    private readonly Dictionary<string, Divisoria> _divisorias = [];

    private void AtualizarBarraSelecao()
    {
        if (_barraSelecao == null || _preview == null) return; // ainda montando a janela
        var sel = _preview.Selecionadas;
        _barraSelecao.Visible = !_modoPoster;
        if (_modoPoster) return;
        bool editando = EditandoPagina && !_preview.Recortando;
        bool ativa = editando && sel.Count > 0;
        bool travada = ativa && TemTravada(sel);
        _botoesSelecao["travar"].Text = travada ? "🔓" : "🔒";
        var acesa = new Dictionary<string, bool>
        {
            ["editar"] = ativa && sel.Any(i => i < _preview.Pecas.Count && !_preview.Pecas[i].Vazia),
            ["moldura"] = ativa && sel.Count == 1 && !travada,
            ["espelhar"] = ativa,
            ["cantos"] = ativa && _presetEfetivo?.Formato != Formato.Circulo,
            ["molduras"] = editando,
            ["tracar"] = ativa && sel.Count >= 1,
            ["alinhar"] = editando, // o menu também tem "peças por cima", "voltar a folha" e "arrumar sozinho"
            ["travar"] = ativa && (travada || PodeTravar),
            ["organizar"] = editando,
            ["corte"] = !_preview.Recortando,
        };
        // Telas estreitas: os de menos uso saem primeiro (todos continuam no menu da peça / painel Organizar).
        // (Visible de um filho de controle escondido sempre lê false: por isso a conta usa as larguras.)
        var pai = _barraSelecao.Parent;
        int ocupado = pai == null ? 0 : pai.Controls.Cast<Control>().Where(c => c.Visible && c != _barraSelecao)
            .Sum(c => c.Width + c.Margin.Horizontal) + pai.Padding.Horizontal;
        int livre = (pai?.ClientSize.Width ?? 0) - ocupado - _barraSelecao.Margin.Horizontal;
        int Larg(Control c) => c.Width + c.Margin.Horizontal;
        var mostrar = _botoesSelecao.Keys.ToHashSet();
        int total = _botoesSelecao.Values.Sum(Larg) + _divisorias.Values.Sum(Larg);
        foreach (var id in new[] { "organizar", "cantos", "espelhar", "tracar", "molduras", "moldura", "editar" })
        {
            if (total <= livre) break;
            mostrar.Remove(id);
            total -= Larg(_botoesSelecao[id]);
        }
        foreach (var (id, b) in _botoesSelecao)
        {
            b.Visible = mostrar.Contains(id);
            b.Enabled = acesa[id];
        }
        // Traço só entre seções com botões dos dois lados.
        _divisorias["organizar"].Visible = mostrar.Overlaps(["editar", "moldura", "espelhar", "cantos", "molduras", "tracar"]);
        _divisorias["corte"].Visible = true;
    }

    private ContextMenuStrip MontarMenuAlinhar()
    {
        var menu = new ContextMenuStrip { ShowImageMargin = false, ShowCheckMargin = true, Font = Tema.Fonte(10) };
        var aviso = new ToolStripMenuItem("Selecione uma ou mais peças") { Enabled = false };
        var itens = new List<(ToolStripMenuItem Item, Alinhamento Modo)>
        {
            // Do centro para fora, em pares (pedido de 11/12/2026): centros, depois cima/baixo, por último os lados.
            (new("↔  Centralizar na horizontal"), Alinhamento.CentroHorizontal),
            (new("↕  Centralizar na vertical"), Alinhamento.Meio),
            (new("⤒  Alinhar no topo"), Alinhamento.Topo),
            (new("⤓  Alinhar na base"), Alinhamento.Base),
            (new("⇤  Alinhar à esquerda"), Alinhamento.Esquerda),
            (new("⇥  Alinhar à direita"), Alinhamento.Direita),
            (new("⋯  Distribuir na horizontal"), Alinhamento.DistribuirHorizontal),
            (new("⋮  Distribuir na vertical"), Alinhamento.DistribuirVertical),
            (new("▦  Espaçar igual (fileiras e colunas)"), Alinhamento.Equidistante),
        };
        var sobrepor = new ToolStripMenuItem("Peças podem ficar uma por cima da outra") { CheckOnClick = true };
        sobrepor.CheckedChanged += (_, _) =>
        {
            if (_preview.PermitirSobrepor == sobrepor.Checked) return;
            _preview.PermitirSobrepor = _config.PermitirSobrepor = sobrepor.Checked;
            SalvarConfig();
        };
        var desfazerFolha = new ToolStripMenuItem("↺  Voltar a folha ao original");
        desfazerFolha.Click += (_, _) => DesfazerEdicao();
        var soltarTudo = new ToolStripMenuItem("⟲  Arrumar todas as folhas sozinho");
        soltarTudo.Click += (_, _) => SoltarFolhasManuais();

        menu.Items.Add(aviso);
        // Como no Canva: 1 peça (ou um grupo) = em relação à folha; 2 ou mais soltas = entre si.
        var comoAlinha = new ToolStripMenuItem("") { Enabled = false };
        menu.Items.Add(comoAlinha);
        menu.Items.Add(new ToolStripSeparator());
        for (int i = 0; i < itens.Count; i++)
        {
            if (i is 2 or 4 or 6) menu.Items.Add(new ToolStripSeparator());
            var (item, modo) = itens[i];
            item.Click += (_, _) => AlinharSelecao(modo);
            menu.Items.Add(item);
        }
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(sobrepor);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(desfazerFolha);
        menu.Items.Add(soltarTudo);
        menu.Items.Add(new ToolStripSeparator());
        var painelPosicao = new ToolStripMenuItem("🗂  Abrir a Posição…");
        painelPosicao.Click += (_, _) => AbrirPainelPosicao();
        menu.Items.Add(painelPosicao);

        menu.Opening += (_, _) =>
        {
            int n = _preview.QuantidadeSelecionada;
            aviso.Visible = n == 0;
            bool entre = _preview.AlinharEntreSi;
            comoAlinha.Visible = n > 0;
            comoAlinha.Text = entre ? "Alinhando as peças entre si" : n > 1 ? "Alinhando o grupo à folha" : "Alinhando à folha";
            sobrepor.Checked = _preview.PermitirSobrepor;
            foreach (var (item, modo) in itens)
                item.Enabled = PodeAlinhar(modo);
            desfazerFolha.Enabled = PaginaTemAjustes(_paginaAtual);
            desfazerFolha.Visible = !PaginaManual(_paginaAtual);
            // Folhas manuais (peças levadas de uma folha para outra): voltar a arrumar tudo automaticamente.
            soltarTudo.Visible = _soltas && _itens.Any(i => i.Fixa);
            // Cores do tema (o menu padrão do Windows é sempre claro).
            var p = Tema.Atual;
            menu.BackColor = p.Superficie;
            foreach (ToolStripItem i in menu.Items) { i.BackColor = p.Superficie; i.ForeColor = p.Texto; }
        };
        return menu;
    }
}
