using FotoPrint.Core;

namespace FotoPrint.App;

sealed partial class MainForm
{
    /// <summary>Distribuir precisa de 3 ou mais peças soltas; os outros, de alguma peça selecionada.</summary>
    private bool PodeAlinhar(Alinhamento modo)
    {
        int n = _preview.QuantidadeSelecionada;
        if (!EditandoPagina || n == 0) return false;
        return modo switch
        {
            Alinhamento.DistribuirHorizontal or Alinhamento.DistribuirVertical => n >= 3 && _preview.AlinharEntreSi,
            Alinhamento.Equidistante => n >= 2 && _preview.AlinharEntreSi,
            _ => true,
        };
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
        if (EmVariasFolhas(indices, GirarPecasNaFolha)) return;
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
        // Fora da edição (frente e verso), arrastar uma foto escolhe a parte que aparece no quadro.
        _preview.Modo = EditandoPagina ? ModoEdicao.Layout
                      : !_modoPoster ? ModoEdicao.MoverFoto
                      : ModoEdicao.Nenhum;
        AtualizarBarraEdicao();
    }

    /// <summary>Cada par de controles (espessura e cor) aberto nos painéis: relê o que está valendo.</summary>
    private readonly List<Action> _releemTraco = [];

    /// <summary>Mudou a cor ou a espessura das linhas de corte, em qualquer lugar da tela.</summary>
    private void TracoMudou(bool gravar)
    {
        EstiloCorte.Guardar(_config);
        if (gravar) SalvarConfig();
        foreach (var reler in _releemTraco) reler();
        _preview.Invalidate();
        PedirMiniaturas();
    }

    /// <summary>Espessura (deslizador + número) e cor do contorno das fotos ou das guias até a borda, para os painéis.</summary>
    private Control[] ControlesDoTraco(bool contorno)
    {
        static Label Rotulo(string t) => new() { Text = t, AutoSize = true, Tag = "secundario", Font = Tema.Fonte(9), Margin = new Padding(0, 4, 0, 2) };
        var espessura = new DeslizadorComNumero(0.05, 3, 0.05, 2, "mm") { Width = 300, Margin = Padding.Empty };
        var cores = new EscolhaCor { Margin = new Padding(0, 0, 0, 6) };
        bool relendo = false;
        void Reler()
        {
            relendo = true;
            if (!espessura.ContainsFocus) espessura.Valor = contorno ? EstiloCorte.ContornoMm : EstiloCorte.BordaMm;
            cores.Cor = contorno ? EstiloCorte.ContornoCor : EstiloCorte.BordaCor;
            relendo = false;
        }
        Reler();
        _releemTraco.Add(Reler);
        espessura.Mudou += v =>
        {
            if (relendo) return;
            if (contorno) EstiloCorte.ContornoMm = v; else EstiloCorte.BordaMm = v;
            TracoMudou(gravar: false);
        };
        espessura.Concluiu += (_, _) => TracoMudou(gravar: true);
        cores.Escolheu += c =>
        {
            if (contorno) EstiloCorte.ContornoCor = c; else EstiloCorte.BordaCor = c;
            TracoMudou(gravar: true);
        };
        return [Rotulo("Espessura"), espessura, Rotulo("Cor"), cores];
    }

    /// <summary>
    /// Linhas de corte (⌗ da barra de cima; as mesmas opções estão nas abas Folha e Foto): ligar/desligar, espessura e
    /// cor, separado para o contorno das fotos e para as linhas até a borda (refiladora). Muda ao vivo.
    /// </summary>
    private void MostrarPopupCorte(Control ancora)
    {
        var dicas = new ToolTip();
        var col = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(Tema.E(16), Tema.E(12), Tema.E(16), Tema.E(12)), Tag = "superficie",
        };
        var popup = new ToolStripDropDown { Padding = new Padding(1), Renderer = new RenderizadorMenu(), BackColor = Tema.Atual.Superficie };
        void Mudou(bool gravar = true)
        {
            TracoMudou(gravar);
        }
        // Com fotos selecionadas, "Em volta das fotos" vale SÓ para elas (como no Canva); sem seleção, para todas.
        var selecionadas = EditandoPagina && _preview.Selecionadas.Count + _escolhidas.Count > 0 ? AlvoDoPainel() : [];
        bool geral = _swContorno.Checked;
        void Secao(string titulo, string dica, Interruptor original, Func<Color> cor, Action<Color> definirCor, Func<double> mm, Action<double> definirMm, bool primeira)
        {
            bool soSelecao = original == _swContorno && selecionadas.Count > 0;
            var chave = new Interruptor
            {
                Checked = soSelecao ? selecionadas.All(i => i.ContornoCom(geral)) : original.Checked, Width = Tema.E(44),
            };
            if (soSelecao)
            {
                titulo += selecionadas.Count == 1 ? " (só a selecionada)" : $" (só as {selecionadas.Count} selecionadas)";
                dica = "Liga ou desliga a linha só nas fotos selecionadas.\nSem nada selecionado, a chave vale para todas as fotos.";
                var indicesSel = _preview.Selecionadas.ToList();
                chave.CheckedChanged += (_, _) => DefinirContornoDasPecas(indicesSel, chave.Checked);
            }
            else if (original == _swContorno)
                chave.CheckedChanged += (_, _) => DefinirContorno(null, chave.Checked);
            else chave.CheckedChanged += (_, _) => original.Checked = chave.Checked;
            var linha = LinhaOpcao(titulo, chave, null, dicas, dica);
            linha.Width = Tema.E(330);
            linha.Height = Tema.E(42);
            linha.Margin = new Padding(0, primeira ? 0 : Tema.E(10), 0, 0);
            linha.Font = Tema.Fonte(10.5f, FontStyle.Bold);
            col.Controls.Add(linha);
            col.Controls.Add(new Label { Text = "Espessura", AutoSize = true, Tag = "secundario", Font = Tema.Fonte(9), Margin = new Padding(0, Tema.E(2), 0, Tema.E(4)) });
            // Como no Canva: deslizador + número (0,05 a 3 mm, de 0,05 em 0,05). Muda ao vivo; grava ao soltar.
            var espessura = new DeslizadorComNumero(0.05, 3, 0.05, 2, "mm") { Width = Tema.E(330), Margin = new Padding(0, 0, 0, Tema.E(8)) };
            espessura.Valor = mm();
            dicas.SetToolTip(espessura.CampoNumero, "Espessura da linha em mm. 0,1 mm (fininha) é o padrão; mais grossa aparece melhor para cortar à mão.");
            espessura.Mudou += v => { definirMm(v); Mudou(gravar: false); };
            espessura.Concluiu += (_, _) => Mudou();
            espessura.CampoNumero.KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) popup.Close(); };
            col.Controls.Add(espessura);
            col.Controls.Add(new Label { Text = "Cor", AutoSize = true, Tag = "secundario", Font = Tema.Fonte(9), Margin = new Padding(0, 0, 0, Tema.E(2)) });
            var cores = new EscolhaCor { Cor = cor(), Margin = new Padding(0, 0, 0, Tema.E(4)) };
            cores.Escolheu += c => { definirCor(c); Mudou(gravar: false); };
            cores.DialogoAberto += aberto => { popup.AutoClose = !aberto; if (_popupFiltro != null) _popupFiltro.Pausado = aberto; };
            col.Controls.Add(cores);
        }
        col.Controls.Add(new Label
        {
            Text = "Linhas impressas (para cortar à mão)", AutoSize = true, Font = Tema.Fonte(11f, FontStyle.Bold),
            Margin = new Padding(0, 0, 0, Tema.E(8)),
        });
        Secao("Contorno da peça", "Linha impressa em volta do quadro de cada foto (retângulo, redondo, moldura), para cortar à mão.\nÉ separada do traçado da figura (Silhouette), que fica no trabalho Silhouette e não imprime.", _swContorno,
            () => EstiloCorte.ContornoCor, c => EstiloCorte.ContornoCor = c, () => EstiloCorte.ContornoMm, v => EstiloCorte.ContornoMm = v, true);
        Secao("Guias até a borda (refiladora)", "Prolonga as linhas até a borda da folha, para a refiladora. Nunca passam por cima das fotos.", _swLinhasBorda,
            () => EstiloCorte.BordaCor, c => EstiloCorte.BordaCor = c, () => EstiloCorte.BordaMm, v => EstiloCorte.BordaMm = v, false);
        var padrao = new Botao { Text = "↺  Voltar ao padrão (cinza claro, 0,1 mm)", Estilo = EstiloBotao.Fantasma, Width = Tema.E(330), Height = Tema.E(36), Margin = new Padding(0, Tema.E(8), 0, 0) };
        padrao.Click += (_, _) =>
        {
            EstiloCorte.ContornoCor = EstiloCorte.BordaCor = EstiloCorte.CorPadrao;
            EstiloCorte.ContornoMm = EstiloCorte.BordaMm = EstiloCorte.EspessuraPadraoMm;
            Mudou();
            popup.Close();
        };
        col.Controls.Add(padrao);
        Tema.Aplicar(col);
        col.BackColor = Tema.Atual.Superficie;
        var host = new ToolStripControlHost(col) { AutoSize = false, Margin = Padding.Empty, Padding = Padding.Empty };
        col.PerformLayout();
        host.Size = col.PreferredSize;
        popup.Items.Add(host);
        popup.Closed += (_, _) => BeginInvoke(() => { SalvarConfig(); popup.Dispose(); dicas.Dispose(); });
        FecharMenuAberto();
        MostrarPopupProtegido(popup, ancora, new Point(0, ancora.Height + 2));
    }

    /// <summary>
    /// As fotos SÓ das peças indicadas (pedido de 14/12/2026: "só a selecionada" mudava todas as cópias da foto).
    /// Se as peças são só algumas das cópias de uma foto, cada peça vira uma entrada própria (folhas manuais, como no
    /// travar e nas camadas) e devolve as entradas delas. Com ×N ou no frente e verso não dá: vale para a foto toda.
    /// </summary>
    private List<ItemImagem> FotosSoDasPecas(IReadOnlyList<int> indices)
    {
        var pecas = _preview.Pecas;
        var validos = indices.Where(i => i >= 0 && i < pecas.Count).ToList();
        int mult = Multiplicador;
        bool parcial = validos.GroupBy(i => pecas[i]).Any(g => g.Count() < g.Key.Copias * mult);
        if (!parcial || _modoPoster || !PodeMexerEntreFolhas(avisar: false))
            return validos.Select(i => pecas[i]).Distinct().ToList();
        int p = FolhaAtivaValida;
        var mapa = FixarTodasAsFolhas();
        RecriarLinhas();
        return validos.Select(i => mapa.GetValueOrDefault((p, i))).OfType<ItemImagem>().Distinct().ToList();
    }

    /// <summary>Liga/desliga a linha impressa só nas peças indicadas (separa as cópias se preciso) e mantém a seleção.</summary>
    private void DefinirContornoDasPecas(IReadOnlyList<int> indices, bool ligar)
    {
        if (EscolhidasForaDaFolha) { DefinirContorno(AlvoDoPainel(), ligar); return; }
        var fotos = FotosSoDasPecas(indices);
        foreach (var item in fotos) item.ContornoProprio = ligar == _swContorno.Checked ? null : ligar;
        Recalcular();
        SelecionarItensNaFolha(fotos);
    }

    /// <summary>
    /// Contorno impresso: nas fotos dadas (só nelas, como no Canva) ou, com null, em todas (a chave geral, e
    /// cada foto volta a seguir a chave). Um passo do Ctrl+Z.
    /// </summary>
    private void DefinirContorno(IReadOnlyList<ItemImagem>? fotos, bool ligar)
    {
        if (fotos == null)
        {
            foreach (var item in _itens) item.ContornoProprio = null;
            if (_swContorno.Checked != ligar) { _swContorno.Checked = ligar; return; } // a chave recalcula
        }
        else
        {
            var selecao = _preview.Selecionadas.ToList();
            foreach (var item in fotos) item.ContornoProprio = ligar == _swContorno.Checked ? null : ligar;
            Recalcular();
            if (EditandoPagina) _preview.Selecionar(selecao);
            return;
        }
        Recalcular();
    }

    /// <summary>
    /// Abre um popup (ToolStripDropDown) que se fecha com certeza: clicar fora, Esc ou trocar de janela. O fechar
    /// sozinho do Windows se perde quando um diálogo (seletor de cores, conta-gotas) abre por cima, e o popup ficava
    /// preso na tela por cima de tudo. Enquanto um diálogo dele está aberto, ele espera.
    /// </summary>
    private void MostrarPopupProtegido(ToolStripDropDown popup, Control ancora, Point ponto) =>
        MostrarPopupProtegido(popup, () => popup.Show(ancora, ponto));

    /// <summary>Popup protegido aberto perto do mouse (menu do botão direito).</summary>
    private void MostrarPopupNoMouse(ToolStripDropDown popup)
    {
        var onde = Cursor.Position;
        MostrarPopupProtegido(popup, () => popup.Show(new Point(onde.X + Tema.E(8), onde.Y + Tema.E(8))));
    }

    private void MostrarPopupProtegido(ToolStripDropDown popup, Action mostrar)
    {
        var filtro = new FiltroPopup(popup);
        Application.AddMessageFilter(filtro);
        // Clicar num campo do popup (número, deslizador) também "desativa" a janela principal, porque o foco vai para a
        // janela do popup: isso fechava o popup no primeiro clique (bug de 14/12/2026). Só fecha se o foco foi para
        // OUTRO programa; dentro do FotoPrint quem fecha é o filtro (clique fora) ou o Esc.
        void Fora(object? s, EventArgs e)
        {
            if (filtro.Pausado || !popup.Visible) return;
            BeginInvoke(() =>
            {
                if (filtro.Pausado || popup.IsDisposed || !popup.Visible) return;
                if (!JanelaDesteProgramaNaFrente()) popup.Close();
            });
        }
        Deactivate += Fora;
        popup.Closed += (_, _) =>
        {
            Application.RemoveMessageFilter(filtro);
            Deactivate -= Fora;
        };
        _popupFiltro = filtro;
        mostrar();
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processo);

    /// <summary>A janela da frente é do FotoPrint (a principal, um popup, o seletor de cores...)?</summary>
    private static bool JanelaDesteProgramaNaFrente()
    {
        var frente = GetForegroundWindow();
        if (frente == IntPtr.Zero) return true; // trocando de janela: na dúvida, não fecha
        GetWindowThreadProcessId(frente, out uint processo);
        return processo == (uint)Environment.ProcessId;
    }

    /// <summary>O filtro do popup aberto (para os diálogos de cor o pausarem).</summary>
    private FiltroPopup? _popupFiltro;

    /// <summary>Fecha o popup ao clicar fora dele (em qualquer janela do programa) ou com Esc.</summary>
    internal sealed class FiltroPopup(ToolStripDropDown popup) : IMessageFilter
    {
        /// <summary>Um diálogo do popup está aberto (seletor de cores): não fecha.</summary>
        public bool Pausado { get; set; }

        public bool PreFilterMessage(ref Message m)
        {
            if (Pausado || popup.IsDisposed || !popup.Visible) return false;
            const int WM_LBUTTONDOWN = 0x201, WM_RBUTTONDOWN = 0x204, WM_MBUTTONDOWN = 0x207, WM_NCLBUTTONDOWN = 0xA1,
                WM_NCRBUTTONDOWN = 0xA4, WM_KEYDOWN = 0x100;
            if (m.Msg is WM_LBUTTONDOWN or WM_RBUTTONDOWN or WM_MBUTTONDOWN or WM_NCLBUTTONDOWN or WM_NCRBUTTONDOWN)
            {
                if (!popup.Bounds.Contains(Cursor.Position)) popup.BeginInvoke(popup.Close);
            }
            else if (m.Msg == WM_KEYDOWN && (Keys)(int)m.WParam == Keys.Escape)
            {
                popup.Close();
                return true;
            }
            return false;
        }
    }
}
