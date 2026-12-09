using FotoPrint.Core;

namespace FotoPrint.App;

sealed partial class MainForm
{
    private ContextMenuStrip MontarMenuAlinhar()
    {
        var menu = new ContextMenuStrip { ShowImageMargin = false, ShowCheckMargin = true, Font = Tema.Fonte(10) };
        var aviso = new ToolStripMenuItem("Selecione uma ou mais peças") { Enabled = false };
        var itens = new List<(ToolStripMenuItem Item, Alinhamento Modo)>
        {
            (new("⇤  Alinhar à esquerda"), Alinhamento.Esquerda),
            (new("↔  Centralizar na horizontal"), Alinhamento.CentroHorizontal),
            (new("⇥  Alinhar à direita"), Alinhamento.Direita),
            (new("⤒  Alinhar no topo"), Alinhamento.Topo),
            (new("↕  Centralizar na vertical"), Alinhamento.Meio),
            (new("⤓  Alinhar na base"), Alinhamento.Base),
            (new("⋯  Distribuir na horizontal"), Alinhamento.DistribuirHorizontal),
            (new("⋮  Distribuir na vertical"), Alinhamento.DistribuirVertical),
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
            if (i is 3 or 6) menu.Items.Add(new ToolStripSeparator());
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
        var painelPosicao = new ToolStripMenuItem("📐  Organizar e camadas…");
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

    /// <summary>Distribuir precisa de 3 ou mais peças soltas; os outros, de alguma peça selecionada.</summary>
    private bool PodeAlinhar(Alinhamento modo)
    {
        int n = _preview.QuantidadeSelecionada;
        if (!_swEditar.Checked || n == 0) return false;
        return modo is Alinhamento.DistribuirHorizontal or Alinhamento.DistribuirVertical ? n >= 3 && _preview.AlinharEntreSi : true;
    }

    private void AlinharSelecao(Alinhamento modo)
    {
        bool entre = _preview.AlinharEntreSi;
        if (!PodeAlinhar(modo) || ImpedidoPelaTrava(_preview.Selecionadas)) return;
        if (!_preview.AlinharSelecao(modo, entre))
            Avisar("Não dá para alinhar assim: as peças ficariam umas por cima das outras (afaste ou diminua alguma).", ms: 6000);
    }

    /// <summary>Peças movidas/redimensionadas à mão: (folha, célula) → nova posição.</summary>
    private readonly Dictionary<(int Pagina, int Celula), Retangulo> _ajustes = [];
    /// <summary>
    /// Peças giradas na folha: (folha, célula) → ângulo em graus (qualquer um). A moldura em _ajustes continua
    /// "reta" (tamanho original); o desenho gira a peça em volta do centro.
    /// </summary>
    private readonly Dictionary<(int Pagina, int Celula), double> _girosPeca = [];

    private void AtualizarCelulasPreview()
    {
        _preview.Celulas = CelulasDaPagina(_paginaAtual);
        _preview.GiroDasPecas = GiroDasPecas(_paginaAtual);
    }

    private IReadOnlyList<double>? GiroDasPecas(int pagina)
    {
        if (_layout == null || _frenteVerso) return null;
        if (PaginaManual(pagina))
        {
            var pecas = _paginas[pagina];
            return pecas.Any(i => i.GiroFixo != 0) ? pecas.Select(i => i.GiroFixo).ToList() : null;
        }
        if (_girosPeca.Count == 0) return null;
        var lista = new double[CelulasDaPagina(pagina).Count];
        foreach (var ((p, c), g) in _girosPeca)
            if (p == pagina && c < lista.Length) lista[c] = g;
        return lista;
    }

    private void DefinirGiro(int pagina, int celula, double giro, Retangulo moldura)
    {
        giro = ((giro % 360) + 360) % 360;
        if (PaginaManual(pagina))
        {
            if (celula >= _paginas[pagina].Count) return;
            var item = _paginas[pagina][celula];
            GravarMolduraFixa(item, moldura);
            item.GiroFixo = giro < 0.01 || giro > 359.99 ? 0 : giro;
            AtualizarMoldurasManuais(pagina);
            return;
        }
        _ajustes[(pagina, celula)] = moldura;
        if (giro < 0.01 || giro > 359.99) _girosPeca.Remove((pagina, celula));
        else _girosPeca[(pagina, celula)] = giro;
    }

    /// <summary>
    /// Gira as peças +90° na folha (moldura + foto), cada uma em volta do próprio centro.
    /// Nunca recusa: se girada não couber, diminui só o necessário e fica dentro da margem.
    /// </summary>
    private void GirarPecasNaFolha(IReadOnlyList<int> indices)
    {
        if (ImpedidoPelaTrava(indices)) return;
        var celulas = CelulasDaPagina(_paginaAtual);
        int ocupadas = Math.Min(_preview.Pecas.Count, celulas.Count);
        foreach (var i in indices.Where(i => i >= 0 && i < ocupadas))
        {
            _girosPeca.TryGetValue((_paginaAtual, i), out var giro);
            giro += 90;
            DefinirGiro(_paginaAtual, i, giro, EdicaoPagina.CaberGirado(celulas[i], giro, EdicaoPagina.SemLimite));
        }
        AtualizarCelulasPreview();
        _preview.Invalidate();
        RegistrarEstado();
    }
    private string _chaveLayout = "";

    /// <summary>Número da janela (1, 2, 3...): aparece no título quando há mais de uma.</summary>
    private readonly int _numeroJanela;

    // ---------------- Edição da página, zoom ----------------

    /// <summary>Posição das peças na folha, com os ajustes feitos à mão (se houver).</summary>
    private IReadOnlyList<Retangulo> CelulasDaPagina(int pagina)
    {
        // Frente e verso: peças sempre na grade; no verso, cada peça fica exatamente atrás da sua frente.
        if (_frenteVerso)
            return pagina % 2 == 0 ? _layout.Celulas : _layout.Celulas.Select(c => FrenteVerso.NoVerso(c, _layout.Papel, _uniao)).ToList();
        IReadOnlyList<Retangulo> base_ = _soltas
            ? (pagina >= 0 && pagina < _moldurasLivres.Count ? _moldurasLivres[pagina] : [])
            : _layout.Celulas;
        if (_ajustes.Count == 0) return base_;
        var lista = base_.ToList();
        for (int i = 0; i < lista.Count; i++)
            if (_ajustes.TryGetValue((pagina, i), out var r)) lista[i] = r;
        return lista;
    }

    private bool PaginaTemAjustes(int pagina) => _ajustes.Keys.Any(k => k.Pagina == pagina);

    /// <summary>Folha manual: refaz as molduras dela a partir das peças (depois de mover/girar na tela).</summary>
    private void AtualizarMoldurasManuais(int pagina)
    {
        if (pagina >= 0 && pagina < _moldurasLivres.Count)
            _moldurasLivres[pagina] = _paginas[pagina].Select(i => i.MolduraFixa).ToList();
    }

    /// <summary>Volta tudo para o arrumado automático (desfaz as folhas manuais).</summary>
    private void SoltarFolhasManuais()
    {
        foreach (var item in _itens) { item.FolhaFixa = -1; item.Grupo = 0; item.Bloqueada = false; }
        _preview.LimparSelecao();
        RecriarLinhas();
        Recalcular();
    }

    private void AtualizarModo()
    {
        _preview.Modo = _swMoverFoto.Checked ? ModoEdicao.MoverFoto
                      : _swEditar.Checked ? ModoEdicao.Layout
                      : ModoEdicao.Nenhum;
        AtualizarBarraEdicao();
    }

    // ---------------- Barra de cima conforme a seleção (como no Canva) ----------------

    private FlowLayoutPanel _barraSelecao = null!;
    private readonly Dictionary<string, Botao> _botoesSelecao = [];

    /// <summary>
    /// Barra de ferramentas da faixa de cima (como no Canva): recortar a foto, espelhar, cantos, travar, Organizar e os
    /// alinhamentos (distribuir fica no menu Alinhar). Sempre à vista; acesa quando há peça selecionada, apagada sem seleção. Em tela estreita, os
    /// alinhamentos somem juntos (continuam no menu Alinhar) e depois os de trás.
    /// </summary>
    private FlowLayoutPanel MontarBarraSelecao(ToolTip dicas)
    {
        var barra = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(4, 0, 0, 0) };
        void Botao(string id, string icone, string dica, Action<Botao> aoClicar, int antes = 0)
        {
            var b = new Botao { Text = icone, Width = 36, Height = 40, Estilo = EstiloBotao.Fantasma, Margin = new Padding(antes, 0, 2, 0), Enabled = false };
            dicas.SetToolTip(b, dica);
            b.Click += (_, _) => aoClicar(b);
            _botoesSelecao[id] = b;
            barra.Controls.Add(b);
        }
        Botao("recortar", "⬚", "Recortar a foto (duplo clique)", _ =>
        {
            var sel = _preview.Selecionadas;
            if (sel.Count == 1 && !ImpedidoPelaTrava(sel)) _preview.IniciarRecorte(sel[0]);
        });
        Botao("espelhar", "⇋", "Espelhar", b =>
        {
            var sel = _preview.Selecionadas.ToList();
            var m = new MenuCanva();
            m.Item("⇋", "Na horizontal", () => EspelharPecas(sel, horizontal: true));
            m.Item("⇅", "Na vertical", () => EspelharPecas(sel, horizontal: false));
            MostrarMenu(m.Pronto(), b, new Point(0, b.Height + 2));
        });
        Botao("cantos", "▢", "Arredondar os cantos", _ =>
        {
            var fotos = PecasPorFoto(_preview.Selecionadas).Select(a => a.Item).ToList();
            if (fotos.Count > 0) MostrarPopupCantos(fotos);
        });
        Botao("travar", "🔒", "Travar: a peça não sai do lugar (Alt+Shift+L). Só no modo livre.", _ => AlternarTrava(_preview.Selecionadas));
        Botao("organizar", "🗂", "Organizar: alinhar, medidas e camadas", _ => AbrirPainelPosicao());
        // Alinhar: 1 peça (ou um grupo) = em relação à folha; várias = entre si (como no Canva).
        foreach (var (id, ic, nome, modo) in new[]
        {
            ("al-esq", "⇤", "Alinhar à esquerda", Alinhamento.Esquerda),
            ("al-ch", "↔", "Centralizar na horizontal", Alinhamento.CentroHorizontal),
            ("al-dir", "⇥", "Alinhar à direita", Alinhamento.Direita),
            ("al-topo", "⤒", "Alinhar no topo", Alinhamento.Topo),
            ("al-meio", "↕", "Centralizar na vertical", Alinhamento.Meio),
            ("al-base", "⤓", "Alinhar na base", Alinhamento.Base),
        })
        {
            var m = modo;
            Botao(id, ic, nome + " (1 peça ou grupo: em relação à folha; várias: entre si)", _ => AlinharSelecao(m),
                antes: id == "al-esq" ? 8 : 0);
        }
        return barra;
    }

    private static readonly Dictionary<string, Alinhamento> _botoesAlinhar = new()
    {
        ["al-esq"] = Alinhamento.Esquerda, ["al-ch"] = Alinhamento.CentroHorizontal, ["al-dir"] = Alinhamento.Direita,
        ["al-topo"] = Alinhamento.Topo, ["al-meio"] = Alinhamento.Meio, ["al-base"] = Alinhamento.Base,
    };

    private void AtualizarBarraSelecao()
    {
        if (_barraSelecao == null || _preview == null) return; // ainda montando a janela
        var sel = _preview.Selecionadas;
        _barraSelecao.Visible = !_modoPoster;
        if (_modoPoster) return;
        bool ativa = _swEditar.Checked && sel.Count > 0 && !_preview.Recortando;
        bool travada = ativa && TemTravada(sel);
        _botoesSelecao["travar"].Text = travada ? "🔓" : "🔒";
        var acesa = new Dictionary<string, bool>
        {
            ["recortar"] = ativa && sel.Count == 1 && !travada,
            ["espelhar"] = ativa,
            ["cantos"] = ativa && _presetEfetivo?.Formato != Formato.Circulo,
            ["travar"] = ativa && (travada || PodeTravar),
            ["organizar"] = _swEditar.Checked && !_preview.Recortando,
        };
        foreach (var (id, modo) in _botoesAlinhar) acesa[id] = ativa && !travada && PodeAlinhar(modo);
        // Telas estreitas: os alinhamentos saem juntos primeiro (estão no menu Alinhar), depois os de trás.
        // (Visible de um filho de controle escondido sempre lê false: por isso a conta usa as larguras.)
        var pai = _barraSelecao.Parent;
        int ocupado = pai == null ? 0 : pai.Controls.Cast<Control>().Where(c => c.Visible && c != _barraSelecao)
            .Sum(c => c.Width + c.Margin.Horizontal) + pai.Padding.Horizontal;
        int livre = (pai?.ClientSize.Width ?? 0) - ocupado - _barraSelecao.Margin.Horizontal;
        int Larg(Botao b) => b.Width + b.Margin.Horizontal;
        int basicos = _botoesSelecao.Where(kv => !_botoesAlinhar.ContainsKey(kv.Key)).Sum(kv => Larg(kv.Value));
        int alinhar = _botoesSelecao.Where(kv => _botoesAlinhar.ContainsKey(kv.Key)).Sum(kv => Larg(kv.Value));
        bool verAlinhar = basicos + alinhar <= livre;
        int usado = 0;
        foreach (var (id, b) in _botoesSelecao)
        {
            bool ehAlinhar = _botoesAlinhar.ContainsKey(id);
            b.Visible = ehAlinhar ? verAlinhar : (usado += Larg(b)) <= livre;
            b.Enabled = acesa[id];
        }
    }
}
