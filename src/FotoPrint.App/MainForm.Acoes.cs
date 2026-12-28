using FotoPrint.Core;

namespace FotoPrint.App;

/// <summary>
/// Catálogo único das ferramentas do programa (<see cref="Acao"/>). Exportar, "⋯" e Procurar (Ctrl+K) leem daqui.
/// Função nova: acrescentar em <see cref="Catalogar"/> com as palavras que a pessoa usaria para achar.
/// </summary>
sealed partial class MainForm
{
    private List<Acao>? _acoes;
    private List<Acao> Acoes => _acoes ??= Catalogar();

    private List<Acao> Catalogar()
    {
        string? SemFotos() => _itens.Count == 0 ? "Adicione uma foto primeiro." : null;
        string? SemFoto() => SemFotos() ?? (AlvoDoPainel().Count == 0 ? "Clique antes na foto que quer mudar." : null);
        string? NaFolha() => _modoPoster ? "Não vale no pôster de uma foto só." : SemFoto();
        string? Livre() => NaFolha() ?? (_frenteVerso ? "Não vale no Frente e verso." : null);
        string? SemPoster() => AbaPoster ? "Não vale no Pôster." : null;

        // Só mostra onde fica: abre o painel na seção e pisca o título.
        Action Ver(Func<SecaoPainel> secao) => () => IrParaSecao(secao());
        var lista = new List<Acao>
        {
            new("adicionar", "+", "Adicionar fotos", "Camadas", "abrir imagem pdf arquivo inserir colocar", () => _ = EscolherArquivos()),
            new("imprimir", "🖨", "Imprimir", "Painel da direita", "impressora impressao", Imprimir, "Ctrl+P", SemFotos),
            new("impressoras", "⟳", "Atualizar a lista de impressoras", "Resumo da impressão", "impressora nova instalada nao aparece procurar trocar epson", () => Avisar(TextoImpressorasNovas(AtualizarImpressoras()))),

            // Folha
            new("tamanho", "📐", "Layout da folha (tamanho das fotos)", "Folha › Layout da folha", "medida preset pronto cm centimetros foto 10x15 3x4 modelo", Ver(() => _secTamanho), null, SemPoster),
            new("medida-todas", "📐", "Mesma medida para todas", "Folha › Layout da folha", "medida em cm largura altura tamanho personalizado", () => { EscolherModoTamanho(1); IrParaSecao(_secTamanho); }, null, SemPoster),
            new("por-folha", "▦", "Quantas fotos por folha", "Folha › Layout da folha", "quantidade linhas colunas grade", () => { EscolherModoTamanho(2); IrParaSecao(_secTamanho); }, null, SemPoster),
            new("margem", "▢", "Margem da folha", "Folha › Margem e espaço", "margem de seguranca borda branca sem margem sangria", Ver(() => _secMargem), null, SemPoster),
            new("espaco", "▢", "Espaço entre as fotos", "Folha › Margem e espaço", "espacamento coladas colado distancia separar", Ver(() => _secMargem), null, SemPoster),
            new("quadro", "🖼", "Preencher o quadro ou foto inteira (todas)", "Folha › Foto no quadro", "cortar encaixe sobra branca encher ajustar", Ver(() => _secQuadro), null, SemPoster),
            new("linhas", "⌗", "Contorno e linhas para cortar à mão", "Folha › Contorno e linhas de corte", "contorno guia tesoura refiladora corte linha espessura cor", Ver(() => _secLinhas), null, SemPoster),
            new("juntar", "⊟", "Juntar tudo na mesma folha", "Folha › Layout da folha", "economizar papel aproximar reunir folhas aproveitar", JuntarTudo, null,
                () => SemPoster() ?? SemFotos() ?? (ModoLivreElementos ? null : "Só no modo Livre: nos outros, as fotos já saem juntas.")),
            new("arrumar", "↺", "Arrumar tudo de novo", "Folha › Layout da folha", "restaurar padrao original automatico resetar", RestaurarModoAtual, null, () => SemPoster() ?? SemFotos()),
            new("repetir", "⧉", "Repetir fotos (completar a folha, multiplicar)", "Camadas", "copias quantidade encher folha completar multiplicador vezes", () =>
            {
                AbrirPainelCamadas();
                _config.RepetirAberto = true;
                AtualizarRepetir();
            }, null, () => _montandoPoster ? "Não vale no pôster montado à mão." : null),

            // Foto
            new("medida", "📐", "Mudar a medida desta foto", "Foto › Medida", "tamanho largura altura cm aumentar diminuir", () => IrParaSecao(_secMedida), null, SemFoto),
            new("recortar", "⬚", "Recortar / ajustar a foto", "Foto › Enquadrar", "cortar bordas crop enquadrar posicao dentro", RecortarNoPainel, "Duplo clique", Livre),
            new("editar", "✎", "Editar foto (no Fotos do Windows)", "Foto", "editor cor brilho contraste luz filtro remover fundo apagar mancha retocar melhorar photoshop paint", EditarNoWindows, null, SemFoto),
            new("esticar", "⤢", "Preencher, foto inteira ou esticar", "Foto › Enquadrar", "deformar encaixe cortar sobra", Ver(() => _secEnquadrar), null, NaFolha),
            new("girar", "↻", "Girar a peça", "Foto › Girar e espelhar", "rotacionar virar deitar em pe 90", () => GirarPecasNaFolha(IndicesDoPainel()), "Ctrl+R", Livre),
            new("inclinar", "⟳", "Inclinar a peça", "Foto › Girar e espelhar", "girar angulo graus torto", Ver(() => _secGirar), null, Livre),
            new("espelhar", "⇋", "Espelhar a foto", "Foto › Girar e espelhar", "inverter transfer sublimacao virar", Ver(() => _secGirar), null, NaFolha),
            new("moldura", "◙", "Moldura da foto", "Foto › Moldura e cantos", "polaroid borda coracao estrela enfeite quadro", Ver(() => _secMoldura), null, NaFolha),
            new("cantos", "▢", "Arredondar os cantos", "Foto › Moldura e cantos", "redondo circulo bolinha arredondado", Ver(() => _secMoldura), null, NaFolha),
            new("alinhar", "⊟", "Alinhar na folha", "Camadas › Posição", "centralizar centro meio esquerda direita topo base espacar", AbrirPainelPosicao, null, Livre),
            new("camadas", "🗂", "Camadas: quem fica por cima", "Camadas › Posição", "frente tras ordem sobrepor fundo", AbrirPainelPosicao, null, Livre),
            new("travar", "🔒", "Travar no lugar", "Camadas › Posição", "bloquear prender cadeado", AbrirPainelPosicao, "Alt+Shift+L", Livre),
            new("silhueta", "✂", "Corte da Silhouette nesta foto", "Foto › Contorno", "adesivo contorno tracado studio recorte figura", Ver(() => _secLinhasFoto), null, NaFolha),

            // Folhas
            new("nova-folha", "+", "Nova folha em branco", "Embaixo da folha", "pagina adicionar", NovaFolhaEmBranco, "Ctrl+Enter", () => SemPoster() ?? (ModoLivreElementos || ProntoSimples ? null : "Não vale neste tamanho.")),
            new("duplicar-folha", "⧉", "Duplicar esta folha", "Embaixo da folha › ⋯", "copiar pagina", DuplicarFolha, "Ctrl+Shift+D", () => SemPoster() ?? SemFotos()),
            new("moldura-vazia", "◙", "Moldura vazia na folha", "Embaixo da folha › ⋯", "molde espaco reservado colocar foto depois", () => MostrarMenuDaFolha(_btnMenuFolha, null), null, SemPoster),
            new("miniaturas", "▦", "Miniaturas das folhas", "Embaixo da folha › ⋯", "paginas todas visao", AlternarMiniaturas),

            // Trabalhos
            new("outro-projeto", "➜", "Levar para outro projeto", "Botão direito na foto", "copiar mover transferir arrastar passar aba trabalho fotos", MostrarMenuOutroProjeto, null, SemFoto),
            new("fotos", "📷", "Trabalho: Fotos", "Tipos de trabalho", "imprimir fotos comum", () => IrParaTrabalho(0)),
            new("frente-verso", "⇋", "Trabalho: Frente e verso", "Tipos de trabalho", "cartao visita dois lados duplex", () => IrParaTrabalho(1)),
            new("poster", "▦", "Trabalho: Pôster em várias folhas", "Tipos de trabalho", "banner cartaz grande emendar gigante", () => IrParaTrabalho(2)),
            new("silhouette", "✂", "Trabalho: Silhouette", "Tipos de trabalho", "adesivo maquina corte recorte marcas registro studio", () => IrParaTrabalho(3)),
            new("poster-tamanho", "⤢", "Tamanho do pôster", "Pôster › Tamanho do pôster", "folhas largura altura banner", () => { IrParaTrabalho(2); if (AbaPoster) IrParaSecao(_secTamanhoPoster); }),
            new("emendas", "⌗", "Linhas de emenda do pôster", "Pôster › Emendas", "corte colar juntar", () => { IrParaTrabalho(2); if (AbaPoster) IrParaSecao(_secEmendas); }),

            // Exportar
            new("pdf", "📄", "Exportar PDF", "Exportar", "salvar baixar arquivo", ExportarPdfDialogo, "Ctrl+E", SemFotos),
            new("png", "🖼", "Exportar PNG", "Exportar", "salvar baixar imagem transparente", () => ExportarImagemDialogo(jpeg: false), "Ctrl+Shift+E", SemFotos),
            new("jpeg", "🖼", "Exportar JPEG", "Exportar", "salvar baixar imagem jpg", () => ExportarImagemDialogo(jpeg: true), "Ctrl+Shift+J", SemFotos),
            new("selecao", "⭳", "Baixar só o que está selecionado", "Exportar", "salvar peca foto png", ExportarSelecaoDialogo, "Ctrl+Alt+E",
                () => SemPoster() ?? (_preview.Selecionadas.Count == 0 ? "Clique antes na foto que quer baixar." : null)),
            new("studio", "✂", "Silhouette Studio", "Exportar", "silhouette corte adesivo maquina", () => ExportarImagemDialogo(jpeg: false, studio: true), null, () => SemPoster() ?? SemFotos()),
            new("dxf", "✂", "Linhas de corte em DXF", "Exportar", "silhouette corte vetor", () => ExportarImagemDialogo(jpeg: false, dxf: true), null, () => SemPoster() ?? SemFotos()),
            new("svg", "✂", "Imagem com linhas de corte em SVG", "Exportar", "silhouette corte vetor", () => ExportarImagemDialogo(jpeg: false, svg: true), null, () => SemPoster() ?? SemFotos()),

            // Programa
            new("gerenciar", "☰", "Gerenciar tamanhos", "⋯ do programa", "preset criar editar apagar importar exportar", AbrirEditor),
            new("config", "⚙", "Configurações", "⋯ do programa", "opcoes ajustes menu windows atualizacao", () => { using var f = new ConfiguracoesForm(_config, SalvarConfig); f.ShowDialog(this); }),
            new("atalhos", "⌨", "Atalhos do teclado", "⋯ do programa", "teclas ajuda", MostrarAtalhos, "F1"),
            new("tela-cheia", "⛶", "Tela cheia", "Barra de cima", "maximizar f11", AlternarTelaCheia, "F11"),
            new("laterais", "◫", "Esconder ou mostrar a lista e o painel", "⋯ do programa", "lateral recolher espaco folha maior", AlternarLaterais, "F9"),
            new("tema", "◐", "Tema claro ou escuro", "⋯ do programa", "cor noite dia aparencia", AlternarTema),
            new("novo", "🗋", "Novo trabalho", "Arquivo", "limpar zerar comecar", NovoProjeto, "Ctrl+N"),
            new("abrir", "📂", "Abrir projeto", "Arquivo", "fotoprint arquivo salvo", AbrirProjetoDialogo, "Ctrl+O"),
            new("salvar", "💾", "Salvar projeto", "Arquivo", "guardar gravar", () => SalvarProjeto(comoNovo: false), "Ctrl+S"),
            new("salvar-modelo", "✦", "Salvar como modelo", "Arquivo", "guardar reutilizar template", SalvarComoModelo),
        };
        return lista;
    }

    /// <summary>Ctrl+K: digita o que quer fazer; o programa faz ou mostra onde fica.</summary>
    private void Procurar()
    {
        if (InicioAberto) AlternarInicio();
        _preview.CancelarRecorte();
        var tudo = Acoes.Concat(_presets.Select(p => new Acao("tamanho:" + p.Nome, "📐", p.Nome, $"Tamanho pronto · {p.Categoria}", p.DescricaoTamanho, () =>
        {
            if (AbaPoster) IrParaTrabalho(0);
            if (AbaPoster) return; // a pessoa cancelou a troca
            SelecionarPreset(p);
            IrParaSecao(_secTamanho);
        }))).ToList();
        using var janela = new ProcurarForm(tudo);
        var topo = _cabecalho.PointToScreen(new Point((_cabecalho.Width - janela.Width) / 2, _cabecalho.Height - Tema.E(6)));
        janela.Location = topo;
        janela.ShowDialog(this);
        if (janela.Escolhida is not { } a) return;
        if (a.Falta?.Invoke() is { } falta) { Avisar(falta); return; }
        a.Fazer();
    }

    /// <summary>Abre o painel certo nesta seção, rola até ela e pisca o título.</summary>
    private void IrParaSecao(SecaoPainel secao, Control? dentro = null)
    {
        bool daFoto = secao == _secMedida || secao == _secEnquadrar || secao == _secGirar || secao == _secMoldura || secao == _secLinhasFoto;
        if (_telaCheia) AlternarTelaCheia();
        if (!_lateralAberta) MostrarLaterais(_listaAberta, true);
        MostrarPainel(daFoto ? AbaDaFoto : AbaFolha);
        secao.Aberta = true;
        var painel = daFoto ? _painelDaFoto : AbaPoster ? _conteudoPoster : _conteudoFotos;
        if (painel is RolagemFina r)
        {
            r.Conteudo.PerformLayout();
            r.Conteudo.ScrollControlIntoView(dentro ?? secao);
        }
        secao.Destacar();
    }

    private void IrParaTrabalho(int modo)
    {
        if (ModoAtual == modo) return;
        _segModo.Selecionado = modo;
        AlternarModo(modo);
    }

    // ---------------- Menus que saem do catálogo ----------------

    private void ItemDoCatalogo(MenuCanva m, string id, string? nome = null)
    {
        var a = Acoes.First(x => x.Id == id);
        string? falta = a.Falta?.Invoke();
        m.Item(a.Icone, nome ?? a.Nome, a.Fazer, a.Atalho, ativo: falta == null, dica: falta);
    }

    private void MostrarMenuExportar(Control ancora)
    {
        var m = new MenuCanva();
        ItemDoCatalogo(m, "pdf", "PDF");
        ItemDoCatalogo(m, "png", "PNG");
        ItemDoCatalogo(m, "jpeg", "JPEG");
        m.Linha();
        ItemDoCatalogo(m, "selecao");
        m.Linha();
        foreach (var id in new[] { "studio", "dxf", "svg" }) ItemDoCatalogo(m, id);
        MostrarMenu(m.Pronto(), ancora, new Point(0, ancora.Height + 4));
    }

    private void MostrarMenuPrograma(Control ancora)
    {
        var m = new MenuCanva();
        m.Item("🔍", "Procurar uma ferramenta…", Procurar, "Ctrl+K");
        m.Linha();
        ItemDoCatalogo(m, "gerenciar");
        ItemDoCatalogo(m, "config");
        m.Linha();
        ItemDoCatalogo(m, "laterais", _listaAberta || _lateralAberta ? "Esconder a lista e o painel" : "Mostrar a lista e o painel");
        ItemDoCatalogo(m, "tela-cheia");
        ItemDoCatalogo(m, "tema", Tema.Atual.Escuro ? "Tema claro" : "Tema escuro");
        m.Linha();
        ItemDoCatalogo(m, "atalhos");
        MostrarMenu(m.Pronto(), ancora, new Point(0, ancora.Height + 4));
    }

    /// <summary>Menu da folha: o "⋯" ao lado do número da folha e o botão direito no papel (<paramref name="ponto"/>).</summary>
    private void MostrarMenuDaFolha(Control ancora, Point? ponto)
    {
        var m = new MenuCanva();
        if (ponto is { } onde)
        {
            m.Item("📋", "Colar aqui", () => Colar(onde), "Ctrl+V", PodeColar());
            if (EditandoPagina && _preview.Pecas.Count > 0) m.Item("⛶", "Selecionar tudo", () => _preview.SelecionarTudo(), "Ctrl+A");
            m.Linha();
        }
        if (!AbaPoster && !_frenteVerso)
        {
            m.Item("+", "Nova folha em branco abaixo", NovaFolhaEmBranco, "Ctrl+Enter", ModoLivreElementos || ProntoSimples);
            m.Item("⧉", "Duplicar esta folha", DuplicarFolha, "Ctrl+Shift+D", _paginas.Count > 0);
            m.Item("🗑", "Excluir esta folha", ExcluirFolha, null, _paginas.Count > 0);
            var vazias = m.Sub("◙", "Adicionar moldura vazia");
            foreach (var (nome, estilo, l, a) in ModelosVazios)
                m.Item("◙", nome, () => AdicionarMolduraVazia(estilo, l, a, ponto), em: vazias);
            m.Linha();
        }
        if (_montandoPoster)
        {
            m.Item("⟳", "Virar as folhas (em pé ↔ deitadas)", VirarFolhasDaMontagem);
            m.Item("↺", "Arrumar as fotos de novo", ArrumarMontagemDeNovo, null, _itens.Count > 0);
            m.Linha();
        }
        if (EditandoPagina)
        {
            m.Item("↺", "Voltar a folha ao original", DesfazerEdicao, null, PaginaTemAjustes(_paginaAtual) || _girosPeca.Keys.Any(k => k.Pagina == _paginaAtual));
            if (!_montandoPoster) m.Item("⟲", "Arrumar todas as folhas sozinho", SoltarFolhasManuais, null, _itens.Any(i => i.Fixa));
            m.Item("🗂", "Peças podem ficar uma por cima da outra", () =>
            {
                _preview.PermitirSobrepor = _config.PermitirSobrepor = !_preview.PermitirSobrepor;
                SalvarConfig();
            }, marcado: _preview.PermitirSobrepor);
            if (_paginas.Count > 0) m.Item("🗂", "Camadas…", AbrirPainelCamadas);
            m.Linha();
        }
        m.Item("▦", "Miniaturas das folhas", AlternarMiniaturas, marcado: _miniaturas.Visible);
        MostrarMenu(m.Pronto(), ancora, ponto ?? new Point(0, ancora.Height + 4));
    }

    /// <summary>"⋯" e botão direito numa linha da lista: o menu da peça na folha, mais o que vale para a foto toda.</summary>
    private void MostrarMenuDaLinha(ItemImagem item, Control linha, Point ponto)
    {
        ConferirEscolha();
        if (!_escolhidas.Contains(item)) CliqueNaLinha(item); // com várias escolhidas, o menu vale para todas
        var indices = EditandoPagina ? _preview.Selecionadas : IndicesDoPainel();
        var m = MontarMenuPeca(indices, daLista: true);
        if (indices.Count == 0) m.Item("⟳", "Girar a foto", () => GirarFoto(item));
        m.Linha();
        MenuOutroProjeto(m, item);
        if (_escolhidas.Count > 1) m.Item("🗑", $"Tirar as {_escolhidas.Count} fotos da lista", RemoverEscolhidas);
        else m.Item("🗑", "Tirar da lista" + (item.Copias > 1 ? $" (as {item.Copias} cópias)" : ""), () => RemoverDaLista(item));
        MostrarMenu(m.Pronto(), linha, ponto);
    }
}
