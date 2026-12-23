using System.Globalization;
using FotoPrint.Core;

namespace FotoPrint.App;

/// <summary>
/// Painel da esquerda, "Camadas" (23/12/2026): aba <b>Camadas</b> (a lista de fotos; no pé, as que saíram das folhas) e aba
/// <b>Posição</b>, como o "Organizar" do Canva: ordem (frente/trás), alinhar, medida, X e Y, girar e travar.
/// </summary>
sealed partial class MainForm
{
    private Segmentado _segCamadas = null!;
    private Label _tituloCamadas = null!, _dicaOrdem = null!;
    private Panel _abaDaLista = null!, _painelPosicao = null!, _painelFora = null!;
    private ListaFora _listaFora = null!;
    private bool _posicaoAberta;
    private Label _posVazio = null!, _posRotuloAlinhar = null!;
    private Control _posCamadaGrade = null!, _posAlinharGrade = null!, _posEspacarGrade = null!, _rotuloEspacar = null!;
    private MedidaFoto _posMedida = null!;
    private DeslizadorComNumero _posGiro = null!;
    private (Botao Botao, Alinhamento Modo)[] _posEspacarBotoes = [];
    private NumericUpDown _posX = null!, _posY = null!;
    private ControleCantos _posCantos = null!;
    /// <summary>Fotos arrastadas para fora da folha: ficam apagadas no painel Camadas para poder voltar.</summary>
    private readonly List<ItemImagem> _foraDasFolhas = [];
    private Botao _posTrava = null!;
    private bool _carregandoPosicao, _posPedido;
    private readonly System.Windows.Forms.Timer _timerPosicao = new() { Interval = 600 };

    private Panel MontarPainelPosicao(ToolTip dicas)
    {
        _posVazio = new Label { AutoSize = false, Height = 44, Tag = "secundario", Font = Tema.Fonte(9), TextAlign = ContentAlignment.MiddleLeft, Margin = new Padding(2, 4, 0, 0) };

        var camada = GradePainel(2, 2);
        camada.Controls.Add(BotaoPos("↑  Para frente", "Avançar uma camada (Ctrl+PgUp)", () => MudarCamada(_preview.Selecionadas, 1)));
        camada.Controls.Add(BotaoPos("↓  Para trás", "Recuar uma camada (Ctrl+PgDn)", () => MudarCamada(_preview.Selecionadas, -1)));
        camada.Controls.Add(BotaoPos("⇈  Para o topo", "Trazer para a frente de todas (Ctrl+Shift+PgUp)", () => MudarCamada(_preview.Selecionadas, 2)));
        camada.Controls.Add(BotaoPos("⇊  Para o fundo", "Enviar para trás de todas (Ctrl+Shift+PgDn)", () => MudarCamada(_preview.Selecionadas, -2)));
        _posCamadaGrade = camada;

        // Na ordem do Canva: na coluna da esquerda, cima/meio/baixo; na da direita, esquerda/centro/direita.
        var alinhar = GradePainel(2, 3);
        void Alinhar(string texto, Alinhamento modo) =>
            alinhar.Controls.Add(BotaoPos(texto, "Uma peça (ou um grupo): em relação à folha. Várias: entre si.", () => AlinharSelecao(modo)));
        Alinhar("⤒  Em cima", Alinhamento.Topo);
        Alinhar("⇤  À esquerda", Alinhamento.Esquerda);
        Alinhar("↕  No meio", Alinhamento.Meio);
        Alinhar("↔  Ao centro", Alinhamento.CentroHorizontal);
        Alinhar("⤓  Embaixo", Alinhamento.Base);
        Alinhar("⇥  À direita", Alinhamento.Direita);
        _posAlinharGrade = alinhar;

        // Como no Canva: "Espaçamento equilibrado" (entre as peças selecionadas). Só aparece com 2 ou mais.
        var espacar = GradePainel(2, 2);
        _posEspacarBotoes =
        [
            (BotaoPos("⋮  Vertical", "Mesmo espaço entre as peças, de cima para baixo (3 ou mais)", () => AlinharSelecao(Alinhamento.DistribuirVertical)), Alinhamento.DistribuirVertical),
            (BotaoPos("⋯  Horizontal", "Mesmo espaço entre as peças, da esquerda para a direita (3 ou mais)", () => AlinharSelecao(Alinhamento.DistribuirHorizontal)), Alinhamento.DistribuirHorizontal),
            (BotaoPos("▦  Tudo", "Arruma as peças em fileiras e colunas com o mesmo espaço entre todas (2 ou mais)", () => AlinharSelecao(Alinhamento.Equidistante)), Alinhamento.Equidistante),
        ];
        foreach (var (b, _) in _posEspacarBotoes) espacar.Controls.Add(b);
        _posEspacarGrade = espacar;

        _posMedida = new MedidaFoto();
        _posMedida.Mudou += MedidaNoPainel;
        _posMedida.CadeadoClicado += (_, _) => { if (AlvoDoPainel() is [var item]) AlternarCadeado(item); };
        _posMedida.VoltarClicado += (_, _) => { if (AlvoDoPainel() is [var item]) VoltarMedida(item); };

        var av = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, RowCount = 2, Margin = Padding.Empty };
        av.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        av.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        _posX = CampoPos();
        _posY = CampoPos();
        av.Controls.Add(RotuloCampo("Da esquerda (cm)"), 0, 0);
        av.Controls.Add(RotuloCampo("De cima (cm)"), 1, 0);
        av.Controls.Add(_posX, 0, 1);
        av.Controls.Add(_posY, 1, 1);
        dicas.SetToolTip(_posX, "Distância da borda esquerda do papel até a foto");
        dicas.SetToolTip(_posY, "Distância da borda de cima do papel até a foto");

        _posGiro = new DeslizadorComNumero(-180, 180, 1, 1, "°") { Margin = Padding.Empty };
        _posGiro.Mudou += v => { if (_painelPosicao.Visible) GirarPeloPainel(v); };
        _posGiro.Concluiu += (_, _) => ConcluirEdicaoPosicao();
        _posTrava = new Botao { Text = "🔒  Travar no lugar", Height = 38, Margin = new Padding(0, 10, 0, 10) };
        dicas.SetToolTip(_posTrava, "Travada, a peça não sai do lugar, não muda de tamanho nem gira (Alt+Shift+L). Só no modo Livre.");
        _posTrava.Click += (_, _) => AlternarTrava(IndicesDoPainel());

        foreach (var n in new[] { _posX, _posY })
        {
            n.ValueChanged += (_, _) => AplicarCampoPosicao(n, n.Value);
            // Vale a cada tecla, sem esperar o Enter.
            n.TextChanged += (_, _) =>
            {
                if (decimal.TryParse(n.Text, NumberStyles.Number, CultureInfo.CurrentCulture, out var v) && v >= n.Minimum && v <= n.Maximum)
                    AplicarCampoPosicao(n, v);
            };
            n.Leave += (_, _) => ConcluirEdicaoPosicao();
        }
        // O que se digita vira UM passo do Ctrl+Z quando a pessoa para de digitar (ou sai do campo).
        _timerPosicao.Tick += (_, _) => ConcluirEdicaoPosicao();

        return ColunaRolavel(_ => { }, _posVazio, camada, _posRotuloAlinhar = Rotulo("Alinhar à página"), alinhar,
            _rotuloEspacar = Rotulo("Espaço igual entre as peças"), espacar, Rotulo("Medida e lugar"), _posMedida, av, RotuloCampo("Girar"), _posGiro, _posTrava);

        static Label Rotulo(string texto) => new()
        {
            Text = texto, AutoSize = true, Font = Tema.Fonte(9.5f, FontStyle.Bold), Margin = new Padding(0, 10, 0, 6),
        };
        static Label RotuloCampo(string texto) => new()
        {
            Text = texto, Dock = DockStyle.Fill, Height = 22, Tag = "secundario", Font = Tema.Fonte(8.5f),
            TextAlign = ContentAlignment.BottomLeft, Margin = new Padding(0, 0, 8, 2),
        };
        Botao BotaoPos(string texto, string dica, Action acao)
        {
            var b = new Botao { Text = texto, Height = 38, AEsquerda = true, Font = Tema.Fonte(9.5f), Margin = new Padding(0, 0, 6, 6) };
            b.Click += (_, _) => acao();
            dicas.SetToolTip(b, dica);
            return b;
        }
        static NumericUpDown CampoPos() => new()
        {
            Minimum = -300, Maximum = 300, DecimalPlaces = 2, Increment = 0.1m,
            Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = new Padding(0, 0, 8, 8), TextAlign = HorizontalAlignment.Right,
        };
    }

    /// <summary>No pé da aba Camadas: as fotos arrastadas para fora das folhas, para poder voltar. Só aparece quando há alguma.</summary>
    private Panel MontarPainelFora()
    {
        _listaFora = new ListaFora { Dock = DockStyle.Top };
        _listaFora.Repor += ReporNaFolha;
        _listaFora.MenuPedido += (item, ponto) =>
        {
            var m = new MenuCanva();
            m.Item("↩", $"Repor na folha {FolhaAtivaValida + 1}", () => ReporNaFolha(item));
            m.Item("🗑", "Excluir de vez", () => { _foraDasFolhas.Remove(item); RegistrarEstado(); AtualizarPainelPosicao(); },
                dica: "Ctrl+Z traz de volta");
            MostrarMenu(m.Pronto(), _listaFora, ponto);
        };
        var painel = new Panel { Dock = DockStyle.Bottom, AutoScroll = true, Visible = false };
        painel.Controls.Add(_listaFora);
        return painel;
    }

    /// <summary>Troca entre a lista e a Posição no painel da esquerda.</summary>
    private void MostrarAbaCamadas(bool posicao)
    {
        if (!posicao) ConcluirEdicaoPosicao();
        FecharMedidaNaLista();
        _posicaoAberta = posicao;
        bool aberta = PosicaoNaTela;
        // Sem mexer nas peças (frente e verso, pôster de uma foto só), é só a lista: o título fica no lugar das abas.
        _segCamadas.Visible = TemAbaPosicao;
        _tituloCamadas.Visible = !TemAbaPosicao;
        _segCamadas.Selecionado = aberta ? 1 : 0;
        _painelPosicao.Visible = aberta;
        _abaDaLista.Visible = !aberta;
        AtualizarPainelPosicao();
    }

    /// <summary>A aba Posição está escolhida e vale neste trabalho.</summary>
    private bool PosicaoNaTela => _posicaoAberta && TemAbaPosicao;

    /// <summary>Abre a aba Posição do painel Camadas.</summary>
    private void AbrirPainelPosicao()
    {
        if (!TemAbaPosicao) return;
        if (_telaCheia) AlternarTelaCheia();
        if (!_listaAberta) MostrarLaterais(true, _lateralAberta);
        MostrarAbaCamadas(posicao: true);
    }

    /// <summary>Abre a lista de fotos (camadas).</summary>
    private void AbrirPainelCamadas()
    {
        if (_telaCheia) AlternarTelaCheia();
        if (!_listaAberta) MostrarLaterais(true, _lateralAberta);
        MostrarAbaCamadas(posicao: false);
    }

    /// <summary>O giro digitado ou deslizado (aba Foto e aba Posição) na peça selecionada.</summary>
    private void GirarPeloPainel(double graus)
    {
        if (_carregandoPosicao || _preview.PecaSozinha is not { } p) return;
        if (Math.Abs(((graus - p.Giro) % 360 + 540) % 360 - 180) < 0.05) return;
        _preview.GirarSelecao(graus);
        _timerPosicao.Stop();
        _timerPosicao.Start();
    }

    /// <summary>Atualiza o painel depois (uma vez só, mesmo com vários pedidos seguidos, ex.: arrastando).</summary>
    private void PedirAtualizarPosicao()
    {
        if (_painelPosicao is null || _posPedido || !IsHandleCreated) return;
        _posPedido = true;
        BeginInvoke(() => { _posPedido = false; AtualizarPainelPosicao(); });
    }

    /// <summary>Põe em dia a aba Foto (à direita), as fotos fora das folhas e a aba Posição (à esquerda), as que estão à vista.</summary>
    private void AtualizarPainelPosicao()
    {
        if (!_escalada) return;
        _carregandoPosicao = true;
        try
        {
            if (_abaPainel == AbaDaFoto) AtualizarSecoesDaFoto();
            if (PosicaoNaTela) AtualizarPosicao(); else AtualizarFora();
        }
        finally { _carregandoPosicao = false; }
    }

    private void AtualizarPosicao()
    {
        bool editando = EditandoPagina && _paginas.Count > 0;
        var caixa = editando ? _preview.CaixaDaSelecao : null;
        var alvo = AlvoDoPainel();
        var sel = _preview.Selecionadas;
        _posVazio.Text = caixa != null ? alvo is [var uma] ? uma.Nome : $"{sel.Count} peças escolhidas nesta folha"
            : _paginas.Count == 0 ? "Adicione fotos para montar a folha."
            : "Clique numa foto da folha para mexer nela (Ctrl + clique pega mais de uma).";
        _posCamadaGrade.Enabled = caixa != null && PodeMexerEntreFolhas(avisar: false) && _paginas[FolhaAtivaValida].Count > 1;
        _posRotuloAlinhar.Text = caixa != null && _preview.AlinharEntreSi ? "Alinhar entre si" : "Alinhar à página";
        _posAlinharGrade.Enabled = caixa != null;
        foreach (var (b, modo) in _posEspacarBotoes) b.Enabled = caixa != null && PodeAlinhar(modo);
        _rotuloEspacar.Visible = _posEspacarGrade.Visible = caixa != null && PodeAlinhar(Alinhamento.Equidistante);
        bool medida = caixa != null && alvo.Count == 1 && _layout != null && (ModoLivreElementos || ProntoSimples);
        _posMedida.Ativa = medida;
        if (medida) MostrarMedidaEm(_posMedida, alvo[0]);
        _posX.Enabled = _posY.Enabled = caixa != null;
        var sozinha = editando ? _preview.PecaSozinha : null;
        _posGiro.Enabled = sozinha != null;
        double giro = sozinha is { } s ? (s.Giro > 180 ? s.Giro - 360 : s.Giro) : 0;
        if (!_posGiro.ContainsFocus) _posGiro.Valor = Math.Round(giro, 1);
        bool travada = caixa != null && TemTravada(sel);
        _posTrava.Text = travada ? "🔓  Destravar" : "🔒  Travar no lugar";
        _posTrava.Estilo = travada ? EstiloBotao.Ligado : EstiloBotao.Secundario;
        _posTrava.Enabled = caixa != null && (travada || PodeTravar);
        if (caixa is { } c)
        {
            Mostrar(_posX, Medidas.MmParaCm(c.X));
            Mostrar(_posY, Medidas.MmParaCm(c.Y));
        }

        // O campo onde a pessoa está digitando não é reescrito (senão o cursor pula).
        static void Mostrar(NumericUpDown n, double valor)
        {
            if (n.ContainsFocus) return;
            n.Value = Math.Clamp((decimal)Math.Round(valor, n.DecimalPlaces), n.Minimum, n.Maximum);
        }
    }

    private void AtualizarFora()
    {
        _dicaOrdem.Visible = ModoLivreElementos && _itens.Count > 1;
        _listaFora.Definir(_foraDasFolhas);
        // No máximo 3 à vista (o resto rola): a lista de cima não pode sumir.
        _painelFora.Height = Math.Min(_listaFora.Height, ListaFora.AlturaPara(3));
        _painelFora.Visible = _foraDasFolhas.Count > 0;
    }

    private void AplicarCampoPosicao(NumericUpDown n, decimal valor)
    {
        if (_carregandoPosicao || !_painelPosicao.Visible) return;
        double mm = Medidas.CmParaMm((double)valor);
        if (_preview.CaixaDaSelecao is not { } c) return;
        double x = n == _posX ? mm : c.X, y = n == _posY ? mm : c.Y;
        if (Math.Abs(x - c.X) < 0.01 && Math.Abs(y - c.Y) < 0.01) return;
        _preview.PosicionarSelecao(x, y);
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
                + (tiradas == 1 ? "  ·  fica" : "  ·  ficam") + " no pé do painel Camadas", desfazer: true, ms: 5000);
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
