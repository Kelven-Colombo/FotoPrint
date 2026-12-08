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

    private void MostrarMenuPeca(IReadOnlyList<int> indices, Point ponto)
    {
        var alvo = PecasPorFoto(indices);
        if (alvo.Count == 0) return;
        int pecas = indices.Count;
        bool temOutrasCopias = alvo.Any(a => a.Item.Copias > a.Copias);
        string qual = pecas == 1 ? "esta foto" : $"estas {pecas} peças";

        var menu = new ContextMenuStrip { ShowImageMargin = false, Font = Tema.Fonte(10) };
        void Item(string texto, Action acao, string? atalho = null)
        {
            var mi = new ToolStripMenuItem(texto) { ShortcutKeyDisplayString = atalho };
            mi.Click += (_, _) => acao();
            menu.Items.Add(mi);
        }
        // Girar a peça inteira na folha (moldura + foto) — diferente de girar a foto dentro do quadro.
        Item(pecas == 1 ? "↻  Girar a peça na folha" : $"↻  Girar {pecas} peças na folha", () => GirarPecasNaFolha(indices), "Ctrl+R");
        Item(temOutrasCopias ? $"⟳  Girar a foto no quadro (só {qual})" : "⟳  Girar a foto no quadro", () =>
        {
            if (indices.Count == 1 && temOutrasCopias && _multiplicador.Value == 1) GirarUmaPeca(indices[0]);
            else GirarPecas(alvo, todasAsCopias: false);
        });
        if (temOutrasCopias) Item("⟳  Girar a foto no quadro (todas as cópias)", () => GirarPecas(alvo, todasAsCopias: true));
        Item("⇋  Espelhar na horizontal", () => EspelharPecas(indices, horizontal: true));
        Item("⇅  Espelhar na vertical", () => EspelharPecas(indices, horizontal: false));
        // Cortar para preencher só destas fotos (a chave geral continua valendo para as outras).
        var geral = _swCortar.Checked ? Encaixe.Preencher : Encaixe.Ajustar;
        bool cortadas = alvo.All(a => a.Item.EncaixeCom(geral) == Encaixe.Preencher);
        var miCortar = new ToolStripMenuItem("✂  Cortar para preencher (só " + (alvo.Count == 1 ? "esta foto)" : "estas fotos)"))
            { Checked = cortadas, CheckOnClick = false };
        miCortar.Click += (_, _) => DefinirCorteDasFotos(alvo.Select(a => a.Item), !cortadas);
        menu.Items.Add(miCortar);
        // Esticar (deformar) a foto até a peça, como puxar o lado de uma imagem no Word. Desmarcar = volta a cortar.
        bool esticadas = indices.Where(i => i < _preview.Pecas.Count).All(i => _preview.Pecas[i].EncaixeProprio == Encaixe.Esticar);
        if (esticadas || _preview.PermitirEsticar)
        {
            var miEsticar = new ToolStripMenuItem("⤢  Esticar a foto na peça (deformar)") { Checked = esticadas };
            miEsticar.ToolTipText = "Puxe as alças dos lados (ou Shift + canto) para esticar à vontade.";
            miEsticar.Click += (_, _) =>
            {
                if (esticadas) DefinirCorteDasFotos(alvo.Select(a => a.Item), cortar: true);
                else EsticarPecas(indices);
            };
            menu.Items.Add(miEsticar);
        }
        // Camadas: qual peça fica por cima quando uma passa por cima da outra.
        if (!_modoPoster && PodeMexerEntreFolhas(avisar: false) && _preview.Pecas.Count > 1)
        {
            var camadas = new ToolStripMenuItem("☰  Camadas (ordem na folha)");
            void Camada(string texto, int modo, string atalho)
            {
                var mi = new ToolStripMenuItem(texto) { ShortcutKeyDisplayString = atalho };
                mi.Click += (_, _) => MudarCamada(indices, modo);
                camadas.DropDownItems.Add(mi);
            }
            Camada("⇈  Trazer para a frente de todas", 2, "Ctrl+Shift+PgUp");
            Camada("↑  Trazer uma para a frente", 1, "Ctrl+PgUp");
            Camada("↓  Enviar uma para trás", -1, "Ctrl+PgDn");
            Camada("⇊  Enviar para o fundo (atrás de todas)", -2, "Ctrl+Shift+PgDn");
            menu.Items.Add(camadas);
        }
        if (pecas == 1)
        {
            menu.Items.Add(new ToolStripSeparator());
            Item("✂  Recortar a foto", () => _preview.IniciarRecorte(indices[0]), "Duplo clique");
            if (alvo[0].Item.Recorte != null) Item("Tirar o recorte", () => TirarRecorte(alvo[0].Item));
        }
        menu.Items.Add(new ToolStripSeparator());
        Item(pecas == 1 ? "⧉  Duplicar" : $"⧉  Duplicar {pecas} peças", () => DuplicarSelecao(indices), "Ctrl+D");
        menu.Items.Add(new ToolStripSeparator());
        Item(pecas == 1 ? "⎘  Copiar" : $"⎘  Copiar {pecas} peças", () => CopiarPecas(alvo, indices), "Ctrl+C");
        Item(pecas == 1 ? "⇄  Recortar (para colar em outra folha)" : $"⇄  Recortar {pecas} peças", () => RecortarPecas(indices), "Ctrl+X");
        if (PodeColar()) Item("📋  Colar", () => Colar(), "Ctrl+V");
        // Enviar para outra folha (sem arrastar): folhas que existem e, no modo livre, uma folha nova no fim.
        if (!_modoPoster && PodeMexerEntreFolhas(avisar: false) && (_paginas.Count > 1 || _soltas))
        {
            var enviar = new ToolStripMenuItem(pecas == 1 ? "➜  Enviar para a folha" : $"➜  Enviar {pecas} peças para a folha");
            for (int f = 0; f < _paginas.Count; f++)
            {
                if (f == _paginaAtual) continue;
                int destino = f;
                var sub = new ToolStripMenuItem($"Folha {f + 1}");
                sub.Click += (_, _) => EnviarParaFolha(indices, destino);
                enviar.DropDownItems.Add(sub);
            }
            if (_soltas)
            {
                var nova = new ToolStripMenuItem("Nova folha (no fim)");
                nova.Click += (_, _) => EnviarParaFolha(indices, _paginas.Count);
                enviar.DropDownItems.Add(nova);
            }
            if (enviar.DropDownItems.Count > 0) menu.Items.Add(enviar);
        }
        menu.Items.Add(new ToolStripSeparator());
        Item(pecas == 1 ? "✕  Remover da folha" : $"✕  Remover {pecas} peças", () => RemoverSelecao(indices), "Delete");
        MostrarMenu(menu, _preview, ponto);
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
        menu.Closed += (_, _) => onde.BeginInvoke(menu.Dispose);
        menu.Show(onde, ponto);
    }

    /// <summary>Botão direito no papel (fora das peças): colar e mexer na folha (nova, duplicar, excluir).</summary>
    private void MostrarMenuFolha(Point ponto)
    {
        if (_modoPoster) return;
        var menu = new ContextMenuStrip { ShowImageMargin = false, Font = Tema.Fonte(10) };
        void Item(string texto, Action acao, string? atalho = null, bool ativo = true)
        {
            var mi = new ToolStripMenuItem(texto) { ShortcutKeyDisplayString = atalho, Enabled = ativo };
            mi.Click += (_, _) => acao();
            menu.Items.Add(mi);
        }
        Item("📋  Colar aqui", () => Colar(ponto), "Ctrl+V", PodeColar());
        menu.Items.Add(new ToolStripSeparator());
        Item("＋  Nova folha em branco abaixo", NovaFolhaEmBranco, "Ctrl+Enter", ModoLivreElementos || ProntoSimples);
        Item("⧉  Duplicar esta folha", DuplicarFolha, "Ctrl+Shift+D", _paginas.Count > 0);
        Item("🗑  Excluir esta folha", ExcluirFolha, null, _paginas.Count > 0);
        if (_swEditar.Checked && _preview.Pecas.Count > 0)
        {
            menu.Items.Add(new ToolStripSeparator());
            Item("Selecionar tudo", () => _preview.SelecionarTudo(), "Ctrl+A");
        }
        MostrarMenu(menu, _preview, ponto);
    }
}
