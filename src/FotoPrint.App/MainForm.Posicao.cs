using System.Globalization;
using FotoPrint.Core;

namespace FotoPrint.App;

/// <summary>
/// Painel "Posição", como o do Canva: abre por cima da lista de imagens (botão 📐 da barra da peça, menu da peça ou
/// menu Alinhar) e tem duas abas.
/// Organizar: camadas (frente/trás), alinhar à página e as medidas digitadas (largura, altura, cadeado, X, Y, giro).
/// Camadas: as peças da folha ativa da frente para o fundo, com alça para arrastar e mudar a ordem.
/// </summary>
sealed partial class MainForm
{
    private Panel _painelPosicao = null!, _posOrganizar = null!, _posCamadas = null!;
    private Segmentado _segPosicao = null!;
    private ListaCamadas _listaCamadas = null!;
    private Label _posVazio = null!, _posCamadasVazio = null!;
    private Control _posCamadaGrade = null!, _posAlinharGrade = null!, _posAvancados = null!;
    private (Botao Botao, Alinhamento Modo)[] _posEspacarBotoes = [];
    private NumericUpDown _posLargura = null!, _posAltura = null!, _posX = null!, _posY = null!, _posGiro = null!;
    private ControleCantos _posCantos = null!;
    /// <summary>Fotos arrastadas para fora da folha: ficam apagadas no painel Camadas para poder voltar.</summary>
    private readonly List<ItemImagem> _foraDasFolhas = [];
    private Botao _posTrava = null!, _btnPosicao = null!;
    private bool _posTravada = true, _carregandoPosicao, _posPedido;
    private readonly System.Windows.Forms.Timer _timerPosicao = new() { Interval = 600 };

    private void MontarPainelPosicao(ToolTip dicas)
    {
        var painel = _painelPosicao = new Panel { Visible = false, Padding = new Padding(0, 0, 0, 8) };

        var topo = new Panel { Dock = DockStyle.Top, Height = 40 };
        var titulo = new Label { Text = "Organizar", Dock = DockStyle.Fill, Font = Tema.Fonte(12, FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft };
        var fechar = new Botao { Text = "✕", Dock = DockStyle.Right, Width = 40, Estilo = EstiloBotao.Fantasma, Margin = Padding.Empty };
        dicas.SetToolTip(fechar, "Fechar e voltar para a lista de imagens");
        fechar.Click += (_, _) => FecharPainelPosicao();
        topo.Controls.Add(titulo);
        topo.Controls.Add(fechar);

        _segPosicao = new Segmentado { Dock = DockStyle.Top, Height = 40, Opcoes = ["Alinhar", "Camadas"] };
        _segPosicao.Escolheu += (_, _) => MostrarAbaPosicao();
        var vao = new Panel { Dock = DockStyle.Top, Height = 8 };

        // ---------- Organizar ----------
        _posOrganizar = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        var col = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1, Padding = new Padding(0, 0, 4, 0) };
        col.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        _posVazio = new Label
        {
            Text = "Clique numa foto da folha para mexer na posição dela.",
            Dock = DockStyle.Fill, Height = 44, Tag = "secundario", TextAlign = ContentAlignment.MiddleLeft, Margin = new Padding(0, 0, 0, 4),
        };
        col.Controls.Add(_posVazio);

        col.Controls.Add(Rotulo("Camada"));
        var camada = Grade(2, 2);
        camada.Controls.Add(BotaoPos("↑  Para frente", "Avançar uma camada (Ctrl+PgUp)", () => MudarCamada(_preview.Selecionadas, 1)));
        camada.Controls.Add(BotaoPos("↓  Para trás", "Recuar uma camada (Ctrl+PgDn)", () => MudarCamada(_preview.Selecionadas, -1)));
        camada.Controls.Add(BotaoPos("⇈  Para o topo", "Trazer para a frente de todas (Ctrl+Shift+PgUp)", () => MudarCamada(_preview.Selecionadas, 2)));
        camada.Controls.Add(BotaoPos("⇊  Para o fundo", "Enviar para o fundo (Ctrl+Shift+PgDn)", () => MudarCamada(_preview.Selecionadas, -2)));
        _posCamadaGrade = camada;
        col.Controls.Add(camada);

        col.Controls.Add(Rotulo("Alinhar"));
        var alinhar = Grade(2, 3);
        void Alinhar(string texto, Alinhamento modo) => alinhar.Controls.Add(BotaoPos(texto, null, () => AlinharSelecao(modo)));
        // Do centro para fora, em pares: centros, cima/baixo, lados.
        Alinhar("↔  Ao centro", Alinhamento.CentroHorizontal);
        Alinhar("↕  No meio", Alinhamento.Meio);
        Alinhar("⤒  Em cima", Alinhamento.Topo);
        Alinhar("⤓  Embaixo", Alinhamento.Base);
        Alinhar("⇤  À esquerda", Alinhamento.Esquerda);
        Alinhar("⇥  À direita", Alinhamento.Direita);
        _posAlinharGrade = alinhar;
        col.Controls.Add(alinhar);

        // Como no Canva: "Espaçamento equilibrado" (entre as peças selecionadas).
        col.Controls.Add(Rotulo("Espaçamento equilibrado"));
        var espacar = Grade(2, 2);
        _posEspacarBotoes =
        [
            (BotaoPos("⋮  Vertical", "Mesmo espaço entre as peças, de cima para baixo (3 ou mais)", () => AlinharSelecao(Alinhamento.DistribuirVertical)), Alinhamento.DistribuirVertical),
            (BotaoPos("⋯  Horizontal", "Mesmo espaço entre as peças, da esquerda para a direita (3 ou mais)", () => AlinharSelecao(Alinhamento.DistribuirHorizontal)), Alinhamento.DistribuirHorizontal),
            (BotaoPos("▦  Equidistante", "Arruma as peças em fileiras e colunas com o mesmo espaço entre todas (2 ou mais)", () => AlinharSelecao(Alinhamento.Equidistante)), Alinhamento.Equidistante),
        ];
        foreach (var (b, _) in _posEspacarBotoes) espacar.Controls.Add(b);
        col.Controls.Add(espacar);

        col.Controls.Add(Rotulo("Avançados"));
        var av = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 3, RowCount = 6, Margin = Padding.Empty };
        av.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        av.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        av.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 48));
        _posLargura = CampoPos(0.5m, 300, 2, 0.1m);
        _posAltura = CampoPos(0.5m, 300, 2, 0.1m);
        _posX = CampoPos(-300, 300, 2, 0.1m);
        _posY = CampoPos(-300, 300, 2, 0.1m);
        _posGiro = CampoPos(-360, 720, 1, 1);
        _posCantos = new ControleCantos(comTitulo: false) { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 8, 6) };
        dicas.SetToolTip(_posCantos.CampoDeslizador, "Arredondar os cantos: 0 = retos, 100 = totalmente redondos (vale para todas as cópias da foto)");
        dicas.SetToolTip(_posCantos.CampoNumero, "Arredondar os cantos: 0 = retos, 100 = totalmente redondos (vale para todas as cópias da foto)");
        _posTrava = new Botao { Text = "🔒", Width = 40, Height = 36, Estilo = EstiloBotao.Fantasma, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 0, 6) };
        dicas.SetToolTip(_posTrava, "Travado: mudar a largura muda a altura na mesma proporção (e vice-versa)");
        _posTrava.Click += (_, _) =>
        {
            _posTravada = !_posTravada;
            _posTrava.Text = _posTravada ? "🔒" : "🔓";
            dicas.SetToolTip(_posTrava, _posTravada ? "Travado: mudar a largura muda a altura na mesma proporção (e vice-versa)"
                                                    : "Solto: largura e altura mudam cada uma sozinha (a foto é cortada ou sobra branco)");
        };
        av.Controls.Add(RotuloCampo("Largura (cm)"), 0, 0);
        av.Controls.Add(RotuloCampo("Altura (cm)"), 1, 0);
        av.Controls.Add(_posLargura, 0, 1);
        av.Controls.Add(_posAltura, 1, 1);
        av.Controls.Add(_posTrava, 2, 1);
        av.Controls.Add(RotuloCampo("X (cm)"), 0, 2);
        av.Controls.Add(RotuloCampo("Y (cm)"), 1, 2);
        av.Controls.Add(_posX, 0, 3);
        av.Controls.Add(_posY, 1, 3);
        av.Controls.Add(RotuloCampo("Girar (°)"), 0, 4);
        av.Controls.Add(_posGiro, 0, 5);
        dicas.SetToolTip(_posX, "Distância da borda esquerda do papel até a foto");
        dicas.SetToolTip(_posY, "Distância da borda de cima do papel até a foto");
        _posAvancados = av;
        col.Controls.Add(av);
        col.Controls.Add(Rotulo("Arredondamento dos cantos"));
        col.Controls.Add(_posCantos);
        _posCantos.Mudou += v =>
        {
            if (_carregandoPosicao || !_painelPosicao.Visible) return;
            var fotos = FotosSelecionadas();
            if (fotos.Count == 0 || fotos.All(f => Math.Abs(f.Arredondar - v) < 0.001)) return;
            foreach (var f in fotos) f.Arredondar = v;
            _preview.Invalidate();
            _timerPosicao.Stop();
            _timerPosicao.Start();
        };
        _posCantos.Concluiu += (_, _) => ConcluirEdicaoPosicao();
        _posOrganizar.Controls.Add(col);
        _posOrganizar.HorizontalScroll.Maximum = 0;

        // ---------- Camadas ----------
        _posCamadas = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Visible = false };
        _listaCamadas = new ListaCamadas { Dock = DockStyle.Top };
        _posCamadasVazio = new Label { Text = "Nenhuma foto nesta folha.", Dock = DockStyle.Top, Height = 44, Tag = "secundario", TextAlign = ContentAlignment.MiddleLeft, Visible = false };
        var dicaCamadas = new Label
        {
            Text = "Todas as folhas. Em cada uma, a de cima fica por cima. Arraste para mudar a ordem.",
            Dock = DockStyle.Top, Height = 40, Tag = "secundario", Font = Tema.Fonte(8.5f), TextAlign = ContentAlignment.TopLeft,
        };
        _posCamadas.Controls.Add(_listaCamadas);
        _posCamadas.Controls.Add(_posCamadasVazio);
        _posCamadas.Controls.Add(dicaCamadas);
        _posCamadas.Resize += (_, _) => _listaCamadas.Width = _posCamadas.ClientSize.Width;
        _listaCamadas.Clicou += ClicouNaCamada;
        _listaCamadas.MenuPedido += (folha, indice, ponto) =>
        {
            if (folha != FolhaAtivaValida || !_preview.Selecionadas.Contains(indice)) ClicouNaCamada(folha, indice, false);
            var sel = _preview.Selecionadas;
            if (sel.Count > 0) MostrarMenu(MontarMenuPeca(sel), _listaCamadas, ponto);
        };
        _listaCamadas.Reordenou += (folha, indice, posicao) =>
        {
            if (folha != FolhaAtivaValida) IrParaPagina(folha, rolar: true);
            MoverCamadaPara(indice, posicao);
        };
        _listaCamadas.ClicouFolha += folha => IrParaPagina(folha, rolar: true);
        _listaCamadas.Repor += ReporNaFolha;
        _listaCamadas.MenuFora += (item, ponto) =>
        {
            var m = new MenuCanva();
            m.Item("↩", $"Repor na folha {FolhaAtivaValida + 1}", () => ReporNaFolha(item));
            m.Item("🗑", "Excluir de vez", () => { _foraDasFolhas.Remove(item); RegistrarEstado(); AtualizarPainelPosicao(); },
                dica: "Ctrl+Z traz de volta");
            MostrarMenu(m.Pronto(), _listaCamadas, ponto);
        };

        painel.Controls.Add(_posOrganizar);
        painel.Controls.Add(_posCamadas);
        painel.Controls.Add(vao);
        painel.Controls.Add(_segPosicao);
        painel.Controls.Add(topo);
        _painelEsquerdo.Controls.Add(painel);
        _painelEsquerdo.Resize += (_, _) => { if (painel.Visible) painel.Bounds = _painelEsquerdo.ClientRectangle; };

        foreach (var n in new[] { _posLargura, _posAltura, _posX, _posY, _posGiro })
        {
            n.ValueChanged += (_, _) => AplicarCampoPosicao(n, n.Value);
            // Vale a cada tecla, sem esperar o Enter (como a medida na lista).
            n.TextChanged += (_, _) =>
            {
                if (decimal.TryParse(n.Text, NumberStyles.Number, CultureInfo.CurrentCulture, out var v) && v >= n.Minimum && v <= n.Maximum)
                    AplicarCampoPosicao(n, v);
            };
            n.Leave += (_, _) => ConcluirEdicaoPosicao();
        }
        // O que se digita vira UM passo do Ctrl+Z quando a pessoa para de digitar (ou sai do campo).
        _timerPosicao.Tick += (_, _) => ConcluirEdicaoPosicao();

        static Label Rotulo(string texto) => new()
        {
            Text = texto, Dock = DockStyle.Fill, Height = 32, Font = Tema.Fonte(9.5f, FontStyle.Bold),
            TextAlign = ContentAlignment.BottomLeft, Margin = new Padding(0, 6, 0, 6),
        };
        static Label RotuloCampo(string texto) => new()
        {
            Text = texto, Dock = DockStyle.Fill, Height = 22, Tag = "secundario", Font = Tema.Fonte(8.5f),
            TextAlign = ContentAlignment.BottomLeft, Margin = new Padding(0, 0, 8, 2),
        };
        static TableLayoutPanel Grade(int colunas, int linhas)
        {
            var g = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = colunas, RowCount = linhas, Margin = Padding.Empty };
            for (int c = 0; c < colunas; c++) g.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / colunas));
            return g;
        }
        Botao BotaoPos(string texto, string? dica, Action acao)
        {
            var b = new Botao { Text = texto, Dock = DockStyle.Fill, Height = 40, Margin = new Padding(0, 0, 6, 6) };
            b.Click += (_, _) => acao();
            if (dica != null) dicas.SetToolTip(b, dica);
            return b;
        }
        static NumericUpDown CampoPos(decimal min, decimal max, int casas, decimal passo) => new()
        {
            Minimum = min, Maximum = max, DecimalPlaces = casas, Increment = passo,
            Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = new Padding(0, 0, 8, 6), TextAlign = HorizontalAlignment.Right,
        };
    }

    /// <summary>Abre o painel "Posição" por cima da lista de imagens (na aba Camadas, se pedido).</summary>
    private void AbrirPainelPosicao(bool camadas = false)
    {
        if (_modoPoster) return;
        if (!_listaAberta) { _listaAberta = true; AplicarLaterais(); }
        if (camadas) _segPosicao.Selecionado = 1;
        _painelPosicao.Bounds = _painelEsquerdo.ClientRectangle;
        _painelPosicao.Visible = true;
        _painelPosicao.BringToFront();
        MostrarAbaPosicao();
    }

    private void FecharPainelPosicao()
    {
        ConcluirEdicaoPosicao();
        _painelPosicao.Visible = false;
    }

    private void MostrarAbaPosicao()
    {
        bool camadas = _segPosicao.Selecionado == 1;
        _posCamadas.Visible = camadas;
        _posOrganizar.Visible = !camadas;
        AtualizarPainelPosicao();
    }

    /// <summary>Atualiza o painel depois (uma vez só, mesmo com vários pedidos seguidos, ex.: arrastando).</summary>
    private void PedirAtualizarPosicao()
    {
        if (_painelPosicao is not { Visible: true } || _posPedido || !IsHandleCreated) return;
        _posPedido = true;
        BeginInvoke(() => { _posPedido = false; AtualizarPainelPosicao(); });
    }

    private void AtualizarPainelPosicao()
    {
        if (!_painelPosicao.Visible) return;
        if (_modoPoster) { FecharPainelPosicao(); return; }
        _carregandoPosicao = true;
        try
        {
            bool editando = EditandoPagina && _paginas.Count > 0;
            var caixa = editando ? _preview.CaixaDaSelecao : null;
            var sozinha = editando ? _preview.PecaSozinha : null;
            _posVazio.Visible = caixa == null;
            _posVazio.Text = _paginas.Count == 0 ? "Adicione fotos para montar a folha."
                : "Clique numa foto da folha para mexer na posição dela (Ctrl + clique pega mais de uma).";
            bool camadasOk = caixa != null && PodeMexerEntreFolhas(avisar: false) && _paginas[FolhaAtivaValida].Count > 1;
            _posCamadaGrade.Enabled = camadasOk;
            _posAlinharGrade.Enabled = caixa != null;
            foreach (var (b, modo) in _posEspacarBotoes) b.Enabled = caixa != null && PodeAlinhar(modo);
            _posAvancados.Enabled = caixa != null;
            _posLargura.Enabled = _posAltura.Enabled = _posGiro.Enabled = _posTrava.Enabled = sozinha != null;
            if (sozinha is { } p)
            {
                Mostrar(_posLargura, Medidas.MmParaCm(p.Moldura.Largura));
                Mostrar(_posAltura, Medidas.MmParaCm(p.Moldura.Altura));
                Mostrar(_posGiro, Math.Round(p.Giro, 1));
            }
            bool redondo = _presetEfetivo?.Formato == Formato.Circulo;
            _posCantos.Enabled = caixa != null && !redondo;
            if (FotosSelecionadas() is [var primeira, ..]) _posCantos.Valor = primeira.Arredondar;
            if (caixa is { } c)
            {
                Mostrar(_posX, Medidas.MmParaCm(c.X));
                Mostrar(_posY, Medidas.MmParaCm(c.Y));
            }
            if (_segPosicao.Selecionado == 1) AtualizarCamadas();
        }
        finally { _carregandoPosicao = false; }

        // O campo onde a pessoa está digitando não é reescrito (senão o cursor pula).
        static void Mostrar(NumericUpDown n, double valor)
        {
            if (n.ContainsFocus) return;
            n.Value = Math.Clamp((decimal)Math.Round(valor, n.DecimalPlaces), n.Minimum, n.Maximum);
        }
    }

    private void AtualizarCamadas()
    {
        if (_listaCamadas.Arrastando) return;
        // Todas as folhas, cada uma com as peças da frente para o fundo.
        var folhas = new List<ListaCamadas.Folha>();
        for (int p = 0; p < _paginas.Count; p++)
        {
            var pecas = _paginas[p];
            var celulas = CelulasDaPagina(p);
            var linhas = new List<ListaCamadas.Linha>();
            for (int i = Math.Min(pecas.Count, celulas.Count) - 1; i >= 0; i--)
                linhas.Add(new(i, pecas[i], $"{Medidas.FormatarCm(celulas[i].Largura)} × {Medidas.FormatarCm(celulas[i].Altura)} cm",
                    pecas[i].GrupoNaFolha != 0));
            folhas.Add(new(p, linhas));
        }
        var fora = _foraDasFolhas.Select(f => new ListaCamadas.Fora(f,
            f.Fixa ? $"{Medidas.FormatarCm(f.MolduraFixa.Largura)} × {Medidas.FormatarCm(f.MolduraFixa.Altura)} cm" : "fora da folha")).ToList();
        _listaCamadas.Width = _posCamadas.ClientSize.Width;
        int ativa = _paginas.Count > 0 ? FolhaAtivaValida : -1;
        _listaCamadas.Definir(folhas, ativa, _preview.Selecionadas, fora);
        _posCamadasVazio.Visible = folhas.Count == 0 && fora.Count == 0;
        // A peça selecionada (ou o título da folha ativa) fica à vista.
        var sel = _preview.Selecionadas;
        var alvo = sel.Count > 0 ? _listaCamadas.RetanguloDa(ativa, sel[0]) : null;
        if (alvo is { } r && _ultimaCamadaVista != (ativa, sel[0]))
        {
            _ultimaCamadaVista = (ativa, sel[0]);
            _posCamadas.ScrollControlIntoView(_listaCamadas);
            int topo = -_posCamadas.AutoScrollPosition.Y, alt = _posCamadas.ClientSize.Height;
            int y = r.Y + _listaCamadas.Top + topo;
            if (y < topo || y + r.Height > topo + alt)
                _posCamadas.AutoScrollPosition = new Point(0, Math.Max(0, y - alt / 3));
        }
    }

    private (int, int) _ultimaCamadaVista = (-1, -1);

    /// <summary>Clique numa linha das camadas: seleciona a peça na folha (Ctrl/Shift soma ou tira).</summary>
    private void ClicouNaCamada(int folha, int indice, bool somar)
    {
        if (!EditandoPagina) _swEditar.Checked = true;
        if (folha != FolhaAtivaValida)
        {
            IrParaPagina(folha, rolar: true);
            somar = false;
        }
        var sel = _preview.Selecionadas.ToHashSet();
        var grupo = _preview.ComGrupo(indice).ToList();
        if (!somar) sel = [.. grupo];
        else if (sel.Contains(indice)) sel.ExceptWith(grupo);
        else sel.UnionWith(grupo);
        _preview.Selecionar(sel);
        MarcarLinhasSelecionadas();
        AtualizarPainelPosicao();
    }

    private void AplicarCampoPosicao(NumericUpDown n, decimal valor)
    {
        if (_carregandoPosicao || !_painelPosicao.Visible) return;
        double mm = Medidas.CmParaMm((double)valor);
        if (n == _posLargura || n == _posAltura)
        {
            if (_preview.PecaSozinha is not { } p) return;
            double l = p.Moldura.Largura, a = p.Moldura.Altura;
            if (n == _posLargura)
            {
                if (Math.Abs(mm - l) < 0.01) return;
                if (_posTravada) a = a * mm / l;
                l = mm;
            }
            else
            {
                if (Math.Abs(mm - a) < 0.01) return;
                if (_posTravada) l = l * mm / a;
                a = mm;
            }
            _preview.MedirSelecao(l, a);
        }
        else if (n == _posX || n == _posY)
        {
            if (_preview.CaixaDaSelecao is not { } c) return;
            double x = n == _posX ? mm : c.X, y = n == _posY ? mm : c.Y;
            if (Math.Abs(x - c.X) < 0.01 && Math.Abs(y - c.Y) < 0.01) return;
            _preview.PosicionarSelecao(x, y);
        }
        else if (n == _posGiro)
        {
            if (_preview.PecaSozinha is not { } p || Math.Abs((double)valor - p.Giro) < 0.05) return;
            _preview.GirarSelecao((double)valor);
        }
        _timerPosicao.Stop();
        _timerPosicao.Start();
        AtualizarPainelPosicao();
    }

    /// <summary>Fotos das peças selecionadas na folha (sem repetir).</summary>
    private List<ItemImagem> FotosSelecionadas() =>
        _preview.Selecionadas.Where(i => i < _preview.Pecas.Count).Select(i => _preview.Pecas[i]).Distinct().ToList();

    /// <summary>Fecha a edição digitada no painel: vira um passo do Ctrl+Z.</summary>
    private void ConcluirEdicaoPosicao()
    {
        if (!_timerPosicao.Enabled) return;
        _timerPosicao.Stop();
        _preview.ConcluirEdicao();
    }

    // ---------------- Fora da folha (arrastou para fora, como no Canva) ----------------

    /// <summary>
    /// Peças arrastadas inteiras para fora do papel: saem da folha (não são impressas) e ficam apagadas no painel
    /// Camadas, em "Fora das folhas", para poder repor. Guardam o lugar de antes do arraste. Um passo do Ctrl+Z.
    /// </summary>
    private void TirarDaFolha(IReadOnlyList<(int Indice, Retangulo Moldura, double Giro)> pecas)
    {
        if (_modoPoster || pecas.Count == 0) return;
        if (!PodeMexerEntreFolhas(avisar: false))
        {
            // Com multiplicador ou frente e verso não dá para tirar só uma peça: ela fica onde foi solta.
            AoConcluirEdicao();
            return;
        }
        _preview.CancelarRecorte();
        int p = FolhaAtivaValida;
        _historicoSuspenso++;
        int tiradas = 0;
        try
        {
            var mapa = FixarTodasAsFolhas();
            foreach (var (i, moldura, giro) in pecas)
            {
                if (!mapa.TryGetValue((p, i), out var item)) continue;
                item.FolhaFixa = p;
                item.MolduraFixa = moldura;
                item.GiroFixo = giro;
                item.Grupo = 0;
                _itens.Remove(item);
                if (!_foraDasFolhas.Contains(item)) _foraDasFolhas.Add(item);
                tiradas++;
            }
            if (!_itens.Any(i => i.Fixa && i.FolhaFixa == p)) _folhasEmBranco.Add(p);
        }
        finally { _historicoSuspenso--; }
        _preview.LimparSelecao();
        RecriarLinhas();
        Recalcular();
        if (tiradas > 0)
            Avisar((tiradas == 1 ? "Foto tirada da folha" : $"{tiradas} fotos tiradas da folha")
                + "  ·  ficam em Organizar → Camadas", desfazer: true, ms: 5000);
    }

    /// <summary>Volta para a folha ativa uma foto que estava fora (no lugar de antes, por cima das outras).</summary>
    private void ReporNaFolha(ItemImagem item)
    {
        if (!_foraDasFolhas.Contains(item) || _modoPoster || !PodeMexerEntreFolhas(avisar: true)) return;
        _preview.CancelarRecorte();
        int p = _paginas.Count > 0 ? FolhaAtivaValida : 0;
        _historicoSuspenso++;
        try
        {
            FixarTodasAsFolhas();
            _foraDasFolhas.Remove(item);
            item.FolhaFixa = p;
            item.Copias = 1;
            // Se o lugar guardado não cai no papel (o papel mudou), vai para o meio da área útil.
            var papel = new Retangulo(0, 0, _layout.Papel.LarguraMm, _layout.Papel.AlturaMm);
            var caixa = EdicaoPagina.EnvolventeGirado(item.MolduraFixa, item.GiroFixo);
            if (item.MolduraFixa.Largura <= 0 || !EdicaoPagina.Sobrepoe(caixa, papel))
            {
                var area = _layout.AreaUtil;
                var m = item.MolduraFixa.Largura > 0 ? item.MolduraFixa : new Retangulo(0, 0, Math.Min(100, area.Largura), Math.Min(100, area.Altura));
                item.MolduraFixa = m with { X = area.X + (area.Largura - m.Largura) / 2, Y = area.Y + (area.Altura - m.Altura) / 2 };
            }
            _itens.Add(item); // a última da lista fica por cima
            _folhasEmBranco.Remove(p);
        }
        finally { _historicoSuspenso--; }
        RecriarLinhas();
        Recalcular();
        SelecionarItensNaFolha([item]);
        AtualizarPainelPosicao();
    }
}
