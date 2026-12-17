using FotoPrint.Core;

namespace FotoPrint.App;

sealed partial class MainForm
{
    // ---------------- Menu da peça (botão direito na folha) ----------------

    /// <summary>
    /// Fotos por trás das peças clicadas e quantas CÓPIAS isso representa (com multiplicador ×N,
    /// cada cópia vira N peças: arredonda para cima).
    /// </summary>
    private List<(ItemImagem Item, int Copias)> PecasPorFoto(IReadOnlyList<int> indices)
    {
        int mult = (int)_multiplicador.Value;
        var pecas = _preview.Pecas;
        return indices.Where(i => i >= 0 && i < pecas.Count)
            .GroupBy(i => pecas[i])
            .Select(g => (g.Key, Math.Min(g.Key.Copias, (g.Count() + mult - 1) / mult)))
            .ToList();
    }

    private void MostrarMenuPeca(IReadOnlyList<int> indices, Point ponto) =>
        MostrarMenu(MontarMenuPeca(indices), _preview, ponto);

    /// <summary>
    /// Menu da peça, organizado como o do Canva: editar (copiar, colar, duplicar, excluir) · organizar (camada,
    /// alinhar à página, agrupar, posição) · a foto (girar, espelhar, recortar, encaixe) · folha.
    /// Também usado no botão direito das linhas da lista e no ⋯ da barra flutuante.
    /// </summary>
    private ContextMenuStrip MontarMenuPeca(IReadOnlyList<int> indices)
    {
        var alvo = PecasPorFoto(indices);
        var m = new MenuCanva();
        if (alvo.Count == 0) return m.Pronto();
        int pecas = indices.Count;
        bool temOutrasCopias = alvo.Any(a => a.Item.Copias > a.Copias);
        string qual = pecas == 1 ? "esta foto" : $"estas {pecas} peças";
        string mais = pecas == 1 ? "" : $" {pecas} peças";
        bool entreFolhas = !_modoPoster && PodeMexerEntreFolhas(avisar: false);

        // Editar
        m.Item("⎘", "Copiar" + mais, () => CopiarPecas(alvo, indices), "Ctrl+C");
        m.Item("⇄", "Recortar" + mais, () => RecortarPecas(indices), "Ctrl+X", dica: "Tira da folha para colar em outra (Ctrl+V)");
        m.Item("📋", "Colar", () => Colar(), "Ctrl+V", PodeColar());
        m.Item("⧉", "Duplicar" + mais, () => DuplicarSelecao(indices), "Ctrl+D");
        bool naMoldura = indices.Any(i => i >= 0 && i < _preview.Pecas.Count && _preview.Pecas[i].NaMoldura);
        m.Item("🗑", naMoldura ? (pecas == 1 ? "Tirar a foto da moldura" : "Excluir (as molduras ficam vazias)") : "Excluir" + mais,
            () => RemoverSelecao(indices), "Delete",
            dica: naMoldura ? "A moldura fica vazia no lugar. Delete de novo exclui a moldura." : null);
        if (naMoldura && pecas == 1 && !_modoPoster)
            m.Item("◫", "Desanexar a foto da moldura", () => DesanexarDaMoldura(indices[0]),
                dica: "A foto vira uma peça solta por cima e a moldura fica vazia embaixo");
        if (!_modoPoster && TemMolduraVaziaNaFolha() && indices.Any(i => i >= 0 && i < _preview.Pecas.Count && !_preview.Pecas[i].Vazia))
        {
            int fotosSel = FotosParaDistribuir(indices).Count;
            m.Item("▦", fotosSel == 1 ? "Distribuir esta foto nas molduras" : $"Distribuir as {fotosSel} fotos nas molduras",
                () => DistribuirNasMolduras(indices),
                dica: fotosSel == 1 ? "Copia esta foto para todas as molduras vazias desta folha"
                    : "Uma foto em cada moldura vazia desta folha, na ordem de leitura (de cima para baixo, da esquerda para a direita)");
        }
        m.Item("⭳", "Baixar" + (pecas == 1 ? " esta foto" : mais) + "…", ExportarSelecaoDialogo, "Ctrl+Alt+E",
            dica: "Salva só o que está selecionado, em PNG, JPEG ou PDF, no tamanho das peças");
        m.Item("🖌", "Copiar estilo", () => CopiarEstilo(indices), "Ctrl+Alt+C",
            dica: "Guarda a moldura, os cantos e o jeito da foto no quadro para colar em outras fotos");
        m.Item("🖌", "Colar estilo" + mais, () => ColarEstilo(indices), "Ctrl+Alt+V", _estiloCopiado != null);
        m.Linha();

        // Organizar
        if (entreFolhas && _preview.Pecas.Count > 1)
        {
            var camada = m.Sub("🗂", "Camada");
            m.Item("⇈", "Trazer para a frente", () => MudarCamada(indices, 2), "Ctrl+Shift+PgUp", em: camada);
            m.Item("↑", "Avançar uma camada", () => MudarCamada(indices, 1), "Ctrl+PgUp", em: camada);
            m.Item("↓", "Recuar uma camada", () => MudarCamada(indices, -1), "Ctrl+PgDn", em: camada);
            m.Item("⇊", "Enviar para o fundo", () => MudarCamada(indices, -2), "Ctrl+Shift+PgDn", em: camada);
        }
        if (EditandoPagina)
        {
            // Como no Canva: uma peça (ou um grupo) alinha à folha; várias soltas, entre si.
            var alinhar = m.Sub("⊟", _preview.AlinharEntreSi ? "Alinhar entre si" : "Alinhar à página");
            void Alinhar(string ic, string texto, Alinhamento modo) => m.Item(ic, texto, () => AlinharSelecao(modo), em: alinhar);
            Alinhar("↔", "Ao centro", Alinhamento.CentroHorizontal);
            Alinhar("↕", "No meio", Alinhamento.Meio);
            m.Linha(alinhar);
            Alinhar("⤒", "Em cima", Alinhamento.Topo);
            Alinhar("⤓", "Embaixo", Alinhamento.Base);
            m.Linha(alinhar);
            Alinhar("⇤", "À esquerda", Alinhamento.Esquerda);
            Alinhar("⇥", "À direita", Alinhamento.Direita);
            if (PodeAlinhar(Alinhamento.Equidistante))
            {
                m.Linha(alinhar);
                if (PodeAlinhar(Alinhamento.DistribuirVertical))
                {
                    Alinhar("⋮", "Espaçar igual na vertical", Alinhamento.DistribuirVertical);
                    Alinhar("⋯", "Espaçar igual na horizontal", Alinhamento.DistribuirHorizontal);
                }
                Alinhar("▦", "Espaçar igual (fileiras e colunas)", Alinhamento.Equidistante);
            }
        }
        if (entreFolhas && pecas >= 2) m.Item("▣", "Agrupar", () => AgruparSelecao(indices), "Ctrl+G");
        if (TemGrupo(indices)) m.Item("◫", "Desagrupar", () => DesagruparSelecao(indices), "Ctrl+Shift+G");
        if (TemTravada(indices) || PodeTravar)
        {
            bool travada = TemTravada(indices);
            m.Item(travada ? "🔓" : "🔒", travada ? "Destravar" : "Travar", () => AlternarTrava(indices), "Alt+Shift+L",
                dica: travada ? null : "A peça não sai do lugar, não muda de tamanho nem gira sem querer");
        }
        if (EditandoPagina) m.Item("📐", "Organizar e camadas…", () => AbrirPainelPosicao(), dica: "Medidas, posição, giro e a ordem das camadas");
        m.Linha();

        // A foto
        m.Item("↻", pecas == 1 ? "Girar a peça 90°" : "Girar as peças 90°", () => GirarPecasNaFolha(indices), "Ctrl+R");
        m.Item("⟳", temOutrasCopias ? $"Girar a foto no quadro (só {qual})" : "Girar a foto no quadro", () =>
        {
            if (indices.Count == 1 && temOutrasCopias && _multiplicador.Value == 1) GirarUmaPeca(indices[0]);
            else GirarPecas(alvo, todasAsCopias: false);
        });
        if (temOutrasCopias) m.Item("⟳", "Girar a foto no quadro (todas as cópias)", () => GirarPecas(alvo, todasAsCopias: true));
        var espelhar = m.Sub("⇋", "Espelhar");
        m.Item("⇋", "Na horizontal", () => EspelharPecas(indices, horizontal: true), em: espelhar);
        m.Item("⇅", "Na vertical", () => EspelharPecas(indices, horizontal: false), em: espelhar);
        if (pecas == 1)
        {
            m.Item("⬚", "Recortar / ajustar a foto", () => _preview.IniciarAjusteNaMoldura(indices[0]), "Duplo clique",
                dica: "Arraste a foto e puxe os cantos para aumentar (Shift estica). \"Recortar\" na barra corta as bordas com proporções prontas.");
            if (alvo[0].Item.Recorte != null) m.Item("↺", "Tirar o recorte", () => TirarRecorte(alvo[0].Item));
        }
        // Como a foto ocupa a peça: cortar para preencher (só destas fotos) ou esticar (deformar).
        var quadro = m.Sub("🖼", "Foto no quadro");
        var geral = _swCortar.Checked ? Encaixe.Preencher : Encaixe.Ajustar;
        bool cortadas = alvo.All(a => a.Item.EncaixeCom(geral) == Encaixe.Preencher);
        bool esticadas = indices.Where(i => i < _preview.Pecas.Count).All(i => _preview.Pecas[i].EncaixeProprio == Encaixe.Esticar);
        m.Item("✂", "Cortar para preencher", () => DefinirCorteDasFotos(alvo.Select(a => a.Item), true), marcado: cortadas, em: quadro);
        m.Item("◯", "Foto inteira (sem cortes)", () => DefinirCorteDasFotos(alvo.Select(a => a.Item), false),
            marcado: !cortadas && !esticadas, em: quadro);
        if (esticadas || _preview.PermitirEsticar)
            m.Item("⤢", "Esticar (deformar)", () => { if (!esticadas) EsticarPecas(indices); }, marcado: esticadas, em: quadro,
                dica: "Puxe as alças dos lados (ou Shift + canto) para esticar à vontade.");
        // Linha de corte em volta só destas fotos (a chave dos Ajustes vale para todas).
        {
            var fotosLinha = alvo.Select(a => a.Item).Distinct().ToList();
            bool comLinha = fotosLinha.All(i => i.ContornoCom(_swContorno.Checked));
            m.Item("⌗", "Contorno da peça (impresso)", () => DefinirContornoDasPecas(indices, !comLinha), marcado: comLinha,
                dica: "Liga ou desliga a linha impressa (para cortar à mão) só nesta(s) peça(s)");
        }
        // Cantos arredondados, como no Canva: um deslizador com o valor (até ficar totalmente redondo).
        if (_presetEfetivo?.Formato != Formato.Circulo)
        {
            var fotos = alvo.Select(a => a.Item).ToList();
            double atual = fotos.Count > 0 ? fotos[0].Arredondar : 0;
            m.Item("▢", "Arredondar os cantos…", () => MostrarPopupCantos(fotos), atual > 0 ? $"{atual * 100:0}" : null,
                dica: "Deslizador de 0 (retos) a 100 (totalmente redondo)");
        }
        {
            var fotos = alvo.Select(a => a.Item).ToList();
            string? nomeMoldura = fotos.Count > 0 ? fotos[0].MolduraEstilo is { } mol ? (mol.Nome.Length > 0 ? mol.Nome : "Personalizada") : null : null;
            m.Item("✂", "Traçado da figura (Silhouette)…", () => MostrarPopupTracado(fotos, null),
                fotos.Any(f => f.TracadoMm != null) ? "ligado" : null);
            m.Item("◙", "Moldura…", () => MostrarPopupMolduras(fotos), nomeMoldura,
                dica: "Polaroid, bordas, coração, estrela... e as suas (como no Canva)");
        }
        m.Linha();

        // Folha
        if (entreFolhas && (_paginas.Count > 1 || _soltas))
        {
            var enviar = m.Sub("➜", pecas == 1 ? "Enviar para a folha" : $"Enviar {pecas} peças para a folha");
            for (int f = 0; f < _paginas.Count; f++)
            {
                if (f == _paginaAtual) continue;
                int destino = f;
                m.Item("📄", $"Folha {f + 1}", () => EnviarParaFolha(indices, destino), em: enviar);
            }
            if (_soltas) m.Item("+", "Nova folha (no fim)", () => EnviarParaFolha(indices, _paginas.Count), em: enviar);
            if (enviar.DropDownItems.Count == 0) m.Menu.Items.Remove(enviar);
        }
        return m.Pronto();
    }

    /// <summary>
    /// "Arredondamento dos cantos", como no Canva: janelinha com o deslizador e o valor, ao lado do mouse. Muda ao vivo;
    /// ao fechar, vira um passo do Ctrl+Z.
    /// </summary>
    private void MostrarPopupCantos(IReadOnlyList<ItemImagem> fotos)
    {
        if (fotos.Count == 0) return;
        var painel = new Panel { Size = new Size(Tema.E(330), Tema.E(92)), Padding = new Padding(Tema.E(16), Tema.E(12), Tema.E(14), Tema.E(10)), Tag = "superficie" };
        var controle = new ControleCantos { Dock = DockStyle.Fill };
        painel.Controls.Add(controle);
        var antes = fotos.Select(f => f.Arredondar).ToList();
        controle.Valor = fotos[0].Arredondar;
        var host = new ToolStripControlHost(painel) { AutoSize = false, Size = painel.Size, Margin = Padding.Empty, Padding = Padding.Empty };
        var popup = new ToolStripDropDown { Padding = new Padding(1), Renderer = new RenderizadorMenu(), BackColor = Tema.Atual.Superficie };
        popup.Items.Add(host);
        Tema.Aplicar(painel);
        painel.BackColor = Tema.Atual.Superficie;
        var sel = _preview.Selecionadas;
        controle.Mudou += v =>
        {
            foreach (var f in fotos) f.Arredondar = v;
            _preview.Invalidate();
        };
        controle.CampoNumero.KeyDown += (_, e) => { if (e.KeyCode is Keys.Enter or Keys.Escape) popup.Close(); };
        popup.Closed += (_, _) =>
        {
            if (fotos.Select(f => f.Arredondar).SequenceEqual(antes)) { BeginInvoke(popup.Dispose); return; }
            BeginInvoke(() =>
            {
                popup.Dispose();
                Recalcular();
                _preview.Selecionar(sel);
                AtualizarPainelPosicao();
            });
        };
        FecharMenuAberto();
        MostrarPopupNoMouse(popup);
        controle.CampoDeslizador.Focus();
    }

    /// <summary>Cores do tema no menu e descarte ao fechar.</summary>
    private static void MostrarMenu(ContextMenuStrip menu, Control onde, Point ponto)
    {
        var p = Tema.Atual;
        menu.BackColor = p.Superficie;
        foreach (ToolStripItem i in menu.Items) { i.BackColor = p.Superficie; i.ForeColor = p.Texto; }
        foreach (var sub in menu.Items.OfType<ToolStripMenuItem>().SelectMany(m => m.DropDownItems.Cast<ToolStripItem>()))
        {
            sub.BackColor = p.Superficie;
            sub.ForeColor = p.Texto;
        }
        // Um menu só por vez: abrir outro (ou trocar de janela) fecha o anterior. Antes, ao voltar de outra janela,
        // o menu antigo podia ficar congelado na tela e o botão direito abria um segundo por cima.
        FecharMenuAberto();
        _menuAberto = menu;
        menu.Closed += (_, _) =>
        {
            if (_menuAberto == menu) _menuAberto = null;
            onde.BeginInvoke(() => { menu.Dispose(); onde.Invalidate(); });
        };
        menu.Show(onde, ponto);
    }

    private static ContextMenuStrip? _menuAberto;

    /// <summary>Fecha o menu de botão direito que estiver aberto (ao trocar de janela ou abrir outro).</summary>
    private static void FecharMenuAberto()
    {
        if (_menuAberto is { IsDisposed: false } aberto && aberto.Visible) aberto.Close(ToolStripDropDownCloseReason.AppFocusChange);
        _menuAberto = null;
    }

    /// <summary>Botão direito no papel (fora das peças): colar e mexer na folha (nova, duplicar, excluir).</summary>
    /// <summary>
    /// Proporções do recorte (botão "Proporção ▾" da barra do recorte), como a "Taxa de proporção" do Fotos do
    /// Windows: forma livre, a da foto, a da peça (nos tamanhos prontos) e tamanhos de foto/documento.
    /// </summary>
    private void MostrarProporcoesRecorte(Point ponto)
    {
        if (!_preview.Recortando) return;
        var atual = _preview.ProporcaoDoRecorte;
        bool deitada = _preview.RecorteDeitado;
        var m = new MenuCanva();
        m.Item("⬚", ProporcaoRecorte.Livre.Nome, () => _preview.DefinirProporcaoRecorte(ProporcaoRecorte.Livre),
            marcado: atual == ProporcaoRecorte.Livre, dica: "Arraste as alças à vontade (Shift num canto mantém a proporção)");
        m.Item("🖼", ProporcaoRecorte.Original.Nome, () => _preview.DefinirProporcaoRecorte(ProporcaoRecorte.Original),
            marcado: atual == ProporcaoRecorte.Original, dica: "A proporção da foto inteira");
        var (pl, pa) = _preview.PecaNoRecorte;
        if (!ModoLivreElementos && pl > 0 && pa > 0)
        {
            var peca = new ProporcaoRecorte("Do tamanho da peça", pl, pa, Medidas.FormatarTamanhoCm(pl, pa));
            m.Item("▭", $"Do tamanho da peça ({Medidas.FormatarTamanhoCm(pl, pa)})",
                () => _preview.DefinirProporcaoRecorte(peca, pl > pa), marcado: atual.Nome == peca.Nome,
                dica: "O recorte fica com a forma da peça, então nada da foto é cortado de novo ao encaixar");
        }
        m.Linha();
        foreach (var p in ProporcaoRecorte.Prontas)
        {
            var pr = p;
            string? detalhe = p.Detalhe;
            m.Item(pr.Largura == pr.Altura ? "▢" : "▭", pr.NomeNa(deitada), () => _preview.DefinirProporcaoRecorte(pr),
                marcado: atual == pr, dica: detalhe);
        }
        m.Linha();
        m.Item("⇄", deitada ? "Deixar em pé" : "Deixar deitado", () => _preview.InverterProporcaoRecorte());
        MostrarMenu(m.Pronto(), _preview, ponto);
    }

    private void MostrarMenuFolha(Point ponto)
    {
        if (_modoPoster) return;
        var m = new MenuCanva();
        m.Item("📋", "Colar aqui", () => Colar(ponto), "Ctrl+V", PodeColar());
        if (EditandoPagina && _preview.Pecas.Count > 0) m.Item("⛶", "Selecionar tudo", () => _preview.SelecionarTudo(), "Ctrl+A");
        m.Linha();
        m.Item("+", "Nova folha em branco abaixo", NovaFolhaEmBranco, "Ctrl+Enter", ModoLivreElementos || ProntoSimples);
        m.Item("⧉", "Duplicar esta folha", DuplicarFolha, "Ctrl+Shift+D", _paginas.Count > 0);
        m.Item("🗑", "Excluir esta folha", ExcluirFolha, null, _paginas.Count > 0);
        m.Linha();
        var vazias = m.Sub("◙", "Adicionar moldura vazia aqui");
        foreach (var (nome, estilo, l, a) in ModelosVazios)
            m.Item("◙", nome, () => AdicionarMolduraVazia(estilo, l, a, ponto), em: vazias);
        if (_paginas.Count > 0 && !_modoPoster) m.Item("🗂", "Camadas desta folha…", () => AbrirPainelPosicao(camadas: true));
        MostrarMenu(m.Pronto(), _preview, ponto);
    }
}
