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
    private NumericUpDown _posLargura = null!, _posAltura = null!, _posX = null!, _posY = null!, _posGiro = null!, _posCantos = null!;
    private Botao _posTrava = null!;
    private bool _posTravada = true, _carregandoPosicao, _posPedido;
    private readonly System.Windows.Forms.Timer _timerPosicao = new() { Interval = 600 };

    private void MontarPainelPosicao(ToolTip dicas)
    {
        var painel = _painelPosicao = new Panel { Visible = false, Padding = new Padding(0, 0, 0, 8) };

        var topo = new Panel { Dock = DockStyle.Top, Height = 40 };
        var titulo = new Label { Text = "Posição", Dock = DockStyle.Fill, Font = Tema.Fonte(12, FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft };
        var fechar = new Botao { Text = "✕", Dock = DockStyle.Right, Width = 40, Estilo = EstiloBotao.Fantasma, Margin = Padding.Empty };
        dicas.SetToolTip(fechar, "Fechar e voltar para a lista de imagens");
        fechar.Click += (_, _) => FecharPainelPosicao();
        topo.Controls.Add(titulo);
        topo.Controls.Add(fechar);

        _segPosicao = new Segmentado { Dock = DockStyle.Top, Height = 40, Opcoes = ["Organizar", "Camadas"] };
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

        col.Controls.Add(Rotulo("Alinhar à página"));
        var alinhar = Grade(2, 3);
        void Alinhar(string texto, Alinhamento modo) => alinhar.Controls.Add(BotaoPos(texto, null, () =>
        {
            if (!_preview.AlinharSelecao(modo, entreSi: false)) AlinharSelecao(modo); // mostra o aviso
        }));
        Alinhar("⤒  Em cima", Alinhamento.Topo);
        Alinhar("⇤  À esquerda", Alinhamento.Esquerda);
        Alinhar("↕  No meio", Alinhamento.Meio);
        Alinhar("↔  Ao centro", Alinhamento.CentroHorizontal);
        Alinhar("⤓  Embaixo", Alinhamento.Base);
        Alinhar("⇥  À direita", Alinhamento.Direita);
        _posAlinharGrade = alinhar;
        col.Controls.Add(alinhar);

        col.Controls.Add(Rotulo("Avançados"));
        var av = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 3, RowCount = 6, Margin = Padding.Empty };
        av.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        av.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        av.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 48));
        _posLargura = CampoPos(0.5m, 300, 2, 0.1m);
        _posAltura = CampoPos(0.5m, 300, 2, 0.1m);
        _posX = CampoPos(-50, 300, 2, 0.1m);
        _posY = CampoPos(-50, 300, 2, 0.1m);
        _posGiro = CampoPos(-360, 720, 1, 1);
        _posCantos = CampoPos(0, 100, 0, 5);
        dicas.SetToolTip(_posCantos, "Arredondar os cantos: 0 = retos, 100 = totalmente redondos (vale para todas as cópias da foto)");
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
        av.Controls.Add(RotuloCampo("Cantos (%)"), 1, 4);
        av.Controls.Add(_posGiro, 0, 5);
        av.Controls.Add(_posCantos, 1, 5);
        dicas.SetToolTip(_posX, "Distância da borda esquerda do papel até a foto");
        dicas.SetToolTip(_posY, "Distância da borda de cima do papel até a foto");
        _posAvancados = av;
        col.Controls.Add(av);
        _posOrganizar.Controls.Add(col);
        _posOrganizar.HorizontalScroll.Maximum = 0;

        // ---------- Camadas ----------
        _posCamadas = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Visible = false };
        _listaCamadas = new ListaCamadas { Dock = DockStyle.Top };
        _posCamadasVazio = new Label { Text = "Nenhuma foto nesta folha.", Dock = DockStyle.Top, Height = 44, Tag = "secundario", TextAlign = ContentAlignment.MiddleLeft, Visible = false };
        var dicaCamadas = new Label
        {
            Text = "A de cima fica por cima na folha. Arraste pela alça ⠿ para mudar a ordem.",
            Dock = DockStyle.Top, Height = 40, Tag = "secundario", Font = Tema.Fonte(8.5f), TextAlign = ContentAlignment.TopLeft,
        };
        _posCamadas.Controls.Add(_listaCamadas);
        _posCamadas.Controls.Add(_posCamadasVazio);
        _posCamadas.Controls.Add(dicaCamadas);
        _posCamadas.Resize += (_, _) => _listaCamadas.Width = _posCamadas.ClientSize.Width;
        _listaCamadas.Clicou += ClicouNaCamada;
        _listaCamadas.MenuPedido += (indice, ponto) =>
        {
            if (!_preview.Selecionadas.Contains(indice)) ClicouNaCamada(indice, false);
            var sel = _preview.Selecionadas;
            if (sel.Count > 0) MostrarMenu(MontarMenuPeca(sel), _listaCamadas, ponto);
        };
        _listaCamadas.Reordenou += (indice, posicao) => MoverCamadaPara(indice, posicao);

        painel.Controls.Add(_posOrganizar);
        painel.Controls.Add(_posCamadas);
        painel.Controls.Add(vao);
        painel.Controls.Add(_segPosicao);
        painel.Controls.Add(topo);
        _painelEsquerdo.Controls.Add(painel);
        _painelEsquerdo.Resize += (_, _) => { if (painel.Visible) painel.Bounds = _painelEsquerdo.ClientRectangle; };

        foreach (var n in new[] { _posLargura, _posAltura, _posX, _posY, _posGiro, _posCantos })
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
            bool editando = _swEditar.Checked && _paginas.Count > 0;
            var caixa = editando ? _preview.CaixaDaSelecao : null;
            var sozinha = editando ? _preview.PecaSozinha : null;
            _posVazio.Visible = caixa == null;
            _posVazio.Text = _paginas.Count == 0 ? "Adicione fotos para montar a folha."
                : "Clique numa foto da folha para mexer na posição dela (Ctrl + clique pega mais de uma).";
            bool camadasOk = caixa != null && PodeMexerEntreFolhas(avisar: false) && _paginas[FolhaAtivaValida].Count > 1;
            _posCamadaGrade.Enabled = camadasOk;
            _posAlinharGrade.Enabled = caixa != null;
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
            if (FotosSelecionadas() is [var primeira, ..]) Mostrar(_posCantos, primeira.Arredondar * 100);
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
        var linhas = new List<ListaCamadas.Linha>();
        if (_paginas.Count > 0)
        {
            int p = FolhaAtivaValida;
            var pecas = _paginas[p];
            var celulas = CelulasDaPagina(p);
            for (int i = Math.Min(pecas.Count, celulas.Count) - 1; i >= 0; i--)
                linhas.Add(new(i, pecas[i], $"{Medidas.FormatarCm(celulas[i].Largura)} × {Medidas.FormatarCm(celulas[i].Altura)} cm",
                    pecas[i].GrupoNaFolha != 0));
        }
        _listaCamadas.Width = _posCamadas.ClientSize.Width;
        _listaCamadas.Definir(linhas, _preview.Selecionadas);
        _posCamadasVazio.Visible = linhas.Count == 0;
    }

    /// <summary>Clique numa linha das camadas: seleciona a peça na folha (Ctrl/Shift soma ou tira).</summary>
    private void ClicouNaCamada(int indice, bool somar)
    {
        if (!_swEditar.Checked) _swEditar.Checked = true;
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
        else if (n == _posCantos)
        {
            var fotos = FotosSelecionadas();
            double v = Math.Clamp((double)valor / 100, 0, 1);
            if (fotos.Count == 0 || fotos.All(f => Math.Abs(f.Arredondar - v) < 0.001)) return;
            foreach (var f in fotos) f.Arredondar = v;
            _preview.Invalidate();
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
}
