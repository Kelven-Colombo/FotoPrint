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
        int mult = Multiplicador;
        var pecas = _preview.Pecas;
        return indices.Where(i => i >= 0 && i < pecas.Count)
            .GroupBy(i => pecas[i])
            .Select(g => (g.Key, Math.Min(g.Key.Copias, (g.Count() + mult - 1) / mult)))
            .ToList();
    }

    private void MostrarMenuPeca(IReadOnlyList<int> indices, Point ponto) =>
        MostrarMenu(MontarMenuPeca(indices), _preview, ponto);

    /// <summary>
    /// Menu da peça: o de todo dia na frente (ajustar, girar, duplicar, excluir, copiar e colar) e o resto em "Mais".
    /// Tudo daqui também está na aba Foto do painel. Usado no botão direito, no "⋯" da barra flutuante, na lista e nas camadas.
    /// </summary>
    private ContextMenuStrip MontarMenuPeca(IReadOnlyList<int> indices) => MontarMenuPeca(indices, daLista: false).Pronto();

    private MenuCanva MontarMenuPeca(IReadOnlyList<int> indices, bool daLista)
    {
        var alvo = PecasPorFoto(indices);
        var m = new MenuCanva();
        if (alvo.Count == 0) return m;
        int pecas = indices.Count;
        var fotos = alvo.Select(a => a.Item).ToList();
        bool temOutrasCopias = alvo.Any(a => a.Item.Copias > a.Copias);
        string qual = pecas == 1 ? "esta foto" : $"estas {pecas} peças";
        string quantas = pecas == 1 ? "" : $" {pecas} peças";
        bool entreFolhas = !_modoPoster && PodeMexerEntreFolhas(avisar: false);
        bool naMoldura = indices.Any(i => i >= 0 && i < _preview.Pecas.Count && _preview.Pecas[i].NaMoldura);

        // O de todo dia
        if (pecas == 1)
            m.Item("⬚", "Recortar / ajustar a foto", () => _preview.IniciarAjusteNaMoldura(indices[0]), "Duplo clique",
                dica: "Arraste a foto e puxe os cantos para aumentar (Shift estica). \"Recortar\" na barra corta as bordas com proporções prontas.");
        if (fotos.Any(f => !f.Vazia))
            m.Item("✎", "Editar foto", EditarNoWindows, dica: "No app Fotos do Windows: cor, luz, apagar manchas, fundo... Ao salvar lá, a foto muda aqui. O arquivo original não é alterado.");
        m.Item("↻", pecas == 1 ? "Girar a peça 90°" : "Girar as peças 90°", () => GirarPecasNaFolha(indices), "Ctrl+R");
        m.Item("⧉", "Duplicar" + quantas, () => DuplicarSelecao(indices), "Ctrl+D");
        m.Item("🗑", naMoldura ? (pecas == 1 ? "Tirar a foto da moldura" : "Excluir (as molduras ficam vazias)") : "Excluir" + quantas + (daLista ? " da folha" : ""),
            () => RemoverSelecao(indices), "Delete",
            dica: naMoldura ? "A moldura fica vazia no lugar. Delete de novo exclui a moldura." : null);
        m.Linha();
        m.Item("⎘", "Copiar" + quantas, () => CopiarPecas(alvo, indices), "Ctrl+C");
        m.Item("⇄", "Recortar" + quantas, () => RecortarPecas(indices), "Ctrl+X", dica: "Tira da folha para colar em outra (Ctrl+V)");
        m.Item("📋", "Colar", () => Colar(), "Ctrl+V", PodeColar());
        m.Linha();

        // Só quando faz sentido: molduras vazias por perto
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

        // A foto no quadro e a moldura
        var quadro = m.Sub("🖼", "Foto no quadro");
        var geral = _swCortar.Checked ? Encaixe.Preencher : Encaixe.Ajustar;
        bool cortadas = alvo.All(a => a.Item.EncaixeCom(geral) == Encaixe.Preencher);
        bool esticadas = indices.Where(i => i < _preview.Pecas.Count).All(i => _preview.Pecas[i].EncaixeProprio == Encaixe.Esticar);
        m.Item("◯", "Foto inteira (sem cortes)", () => DefinirCorteDasFotos(fotos, false), marcado: !cortadas && !esticadas, em: quadro);
        m.Item("✂", "Preencher o quadro (corta as sobras)", () => DefinirCorteDasFotos(fotos, true), marcado: cortadas, em: quadro);
        if (esticadas || _preview.PermitirEsticar)
            m.Item("⤢", "Esticar (deformar)", () => { if (!esticadas) EsticarPecas(indices); }, marcado: esticadas, em: quadro,
                dica: "Puxe as alças dos lados (ou Shift + canto) para esticar à vontade.");
        if (pecas == 1 && fotos[0].Recorte != null) m.Item("↺", "Tirar o recorte", () => TirarRecorte(fotos[0]), em: quadro);
        string? nomeMoldura = fotos[0].MolduraEstilo is { } mol ? (mol.Nome.Length > 0 ? mol.Nome : "Personalizada") : null;
        m.Item("◙", "Moldura…", () => MostrarPopupMolduras(fotos), nomeMoldura, dica: "Polaroid, bordas, coração, estrela... e as suas");
        m.Linha();

        // Na folha
        if (entreFolhas && _preview.Pecas.Count > 1)
        {
            var camada = m.Sub("🗂", "Camada");
            m.Item("⇈", "Trazer para a frente", () => MudarCamada(indices, 2), "Ctrl+Shift+PgUp", em: camada);
            m.Item("↑", "Avançar uma camada", () => MudarCamada(indices, 1), "Ctrl+PgUp", em: camada);
            m.Item("↓", "Recuar uma camada", () => MudarCamada(indices, -1), "Ctrl+PgDn", em: camada);
            m.Item("⇊", "Enviar para o fundo", () => MudarCamada(indices, -2), "Ctrl+Shift+PgDn", em: camada);
        }
        if (entreFolhas && pecas >= 2) m.Item("▣", "Agrupar", () => AgruparSelecao(indices), "Ctrl+G");
        if (TemGrupo(indices)) m.Item("◫", "Desagrupar", () => DesagruparSelecao(indices), "Ctrl+Shift+G");
        if (TemTravada(indices) || PodeTravar)
        {
            bool travada = TemTravada(indices);
            m.Item(travada ? "🔓" : "🔒", travada ? "Destravar" : "Travar", () => AlternarTrava(indices), "Alt+Shift+L",
                dica: travada ? null : "A peça não sai do lugar, não muda de tamanho nem gira sem querer");
        }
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
        if (!daLista) MenuOutroProjeto(m);

        // O resto
        var mais = m.Sub("…", "Mais");
        if (EditandoPagina)
        {
            // Como no Canva: uma peça (ou um grupo) alinha à folha; várias soltas, entre si.
            var alinhar = m.Sub("⊟", _preview.AlinharEntreSi ? "Alinhar entre si" : "Alinhar à página", em: mais);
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
        m.Item("⟳", temOutrasCopias ? $"Girar a foto no quadro (só {qual})" : "Girar a foto no quadro", () =>
        {
            if (indices.Count == 1 && temOutrasCopias && Multiplicador == 1) GirarUmaPeca(indices[0]);
            else GirarPecas(alvo, todasAsCopias: false);
        }, em: mais);
        if (temOutrasCopias) m.Item("⟳", "Girar a foto no quadro (todas as cópias)", () => GirarPecas(alvo, todasAsCopias: true), em: mais);
        m.Item("⇋", "Espelhar na horizontal", () => EspelharPecas(indices, horizontal: true), em: mais);
        m.Item("⇅", "Espelhar na vertical", () => EspelharPecas(indices, horizontal: false), em: mais);
        m.Linha(mais);
        // Cantos arredondados, como no Canva: um deslizador com o valor (até ficar totalmente redondo).
        if (_presetEfetivo?.Formato != Formato.Circulo)
            m.Item("▢", "Arredondar os cantos…", () => MostrarPopupCantos(fotos), fotos[0].Arredondar > 0 ? $"{fotos[0].Arredondar * 100:0}" : null,
                em: mais, dica: "Deslizador de 0 (retos) a 100 (totalmente redondo)");
        bool comLinha = fotos.All(i => i.ContornoCom(_swContorno.Checked));
        m.Item("⌗", "Contorno da peça (impresso)", () => DefinirContornoDasPecas(indices, !comLinha), marcado: comLinha, em: mais,
            dica: "Liga ou desliga a linha impressa (para cortar à mão) só nesta(s) peça(s)");
        m.Item("✂", "Traçado da figura (Silhouette)…", () => MostrarPopupTracado(fotos, null), fotos.Any(f => f.TracadoMm != null) ? "ligado" : null, em: mais);
        m.Linha(mais);
        m.Item("🖌", "Copiar estilo", () => CopiarEstilo(indices), "Ctrl+Alt+C", em: mais,
            dica: "Guarda a moldura, os cantos e o jeito da foto no quadro para colar em outras fotos");
        m.Item("🖌", "Colar estilo" + quantas, () => ColarEstilo(indices), "Ctrl+Alt+V", _estiloCopiado != null, em: mais);
        m.Item("⭳", "Baixar" + (pecas == 1 ? " esta foto" : quantas) + "…", ExportarSelecaoDialogo, "Ctrl+Alt+E", em: mais,
            dica: "Salva só o que está selecionado, em PNG, JPEG ou PDF, no tamanho das peças");
        return m;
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
        void Pintar(ToolStripItemCollection itens)
        {
            foreach (ToolStripItem i in itens)
            {
                (i.BackColor, i.ForeColor) = (p.Superficie, p.Texto);
                if (i is ToolStripMenuItem { HasDropDownItems: true } sub) Pintar(sub.DropDownItems);
            }
        }
        Pintar(menu.Items);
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

    /// <summary>Botão direito no papel (fora das peças): colar e mexer na folha.</summary>
    private void MostrarMenuFolha(Point ponto)
    {
        if (_modoPoster) return;
        MostrarMenuDaFolha(_preview, ponto);
    }
}
