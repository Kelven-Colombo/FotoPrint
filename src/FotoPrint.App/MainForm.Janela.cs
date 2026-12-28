using FotoPrint.Core;

namespace FotoPrint.App;

sealed partial class MainForm
{
    // ---------------- Laterais recolhidas e tela cheia ----------------

    private TableLayoutPanel _raiz = null!;
    private Panel _painelEsquerdo = null!, _painelDireito = null!;
    /// <summary>Na beirada da folha, trazem de volta a lateral escondida.</summary>
    private Botao _btnLista = null!, _btnLateral = null!;
    private Control _abaLista = null!, _abaLateral = null!;
    /// <summary>Encolhe os textos da barra de cima quando falta espaço.</summary>
    private Action? _conferirCabecalho;
    private const int LarguraLista = 304, LarguraLateral = 384, AlturaCabecalho = 62, LarguraTrilho = 86;
    /// <summary>Larguras (a 100%) das laterais, puxadas com o mouse na divisa com a prévia; lembradas no config.</summary>
    private int _larguraLista = LarguraLista, _larguraLateral = LarguraLateral;
    private const int ListaMin = 240, ListaMax = 560, LateralMin = 330, LateralMax = 640;

    /// <summary>
    /// Puxar a divisa entre a prévia e uma lateral (o vão entre as colunas) muda a largura dela, como num divisor.
    /// Duplo clique na divisa volta à largura padrão.
    /// </summary>
    private void PrepararDivisorasLaterais()
    {
        int arrastando = -1, inicioX = 0, inicioLargura = 0;
        int Divisa(Point p)
        {
            var colunas = _raiz.GetColumnWidths();
            int folga = Tema.E(10);
            if (_listaAberta && Math.Abs(p.X - colunas[0]) <= folga) return 0;
            if (_lateralAberta && Math.Abs(p.X - (colunas[0] + colunas[1])) <= folga) return 2;
            return -1;
        }
        void Aplicar(int coluna, int largura100)
        {
            if (coluna == 0) _larguraLista = Math.Clamp(largura100, ListaMin, ListaMax);
            else _larguraLateral = Math.Clamp(largura100, LateralMin, LateralMax);
            AplicarLaterais();
        }
        _raiz.MouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Left || (arrastando = Divisa(e.Location)) < 0) return;
            inicioX = e.X;
            inicioLargura = arrastando == 0 ? _larguraLista : _larguraLateral;
            _raiz.Capture = true;
        };
        _raiz.MouseMove += (_, e) =>
        {
            if (arrastando < 0)
            {
                _raiz.Cursor = Divisa(e.Location) >= 0 ? Cursors.VSplit : Cursors.Default;
                return;
            }
            int dx = (int)Math.Round((e.X - inicioX) / Tema.Esc);
            Aplicar(arrastando, arrastando == 0 ? inicioLargura + dx : inicioLargura - dx);
        };
        _raiz.MouseUp += (_, _) =>
        {
            if (arrastando < 0) return;
            arrastando = -1;
            _raiz.Capture = false;
            _config.LarguraLista = _larguraLista == LarguraLista ? 0 : _larguraLista;
            _config.LarguraLateral = _larguraLateral == LarguraLateral ? 0 : _larguraLateral;
            SalvarConfig();
        };
        _raiz.MouseLeave += (_, _) => { if (arrastando < 0) _raiz.Cursor = Cursors.Default; };
        _raiz.MouseDoubleClick += (_, e) =>
        {
            int coluna = Divisa(e.Location);
            if (coluna < 0) return;
            Aplicar(coluna, coluna == 0 ? LarguraLista : LarguraLateral);
            _config.LarguraLista = coluna == 0 ? 0 : _config.LarguraLista;
            _config.LarguraLateral = coluna == 2 ? 0 : _config.LarguraLateral;
            SalvarConfig();
        };
    }
    private bool _escalada;
    private bool _paginaCurta;
    /// <summary>Antes de a janela ir para a escala da tela, as medidas ainda são as de 100%.</summary>
    private int Med(int px) => _escalada ? Tema.E(px) : px;
    /// <summary>Cada janela tem o seu; o config só guarda como a próxima janela começa.</summary>
    private bool _listaAberta = true, _lateralAberta = true;

    /// <summary>Mostra/esconde as colunas da esquerda (imagens) e da direita (tamanhos e opções).</summary>
    private void AplicarLaterais()
    {
        bool lista = _listaAberta, lateral = _lateralAberta;
        _raiz.SuspendLayout();
        _raiz.ColumnStyles[0].Width = lista ? Med(_larguraLista) : 0;
        _raiz.ColumnStyles[2].Width = lateral ? Med(_larguraLateral) : 0;
        _painelEsquerdo.Visible = lista;
        _painelDireito.Visible = lateral;
        _raiz.ResumeLayout();
        _abaLista.Visible = !lista && !_telaCheia;
        _abaLateral.Visible = !lateral && !_telaCheia;
        _conferirCabecalho?.Invoke();
        PedirAtualizarPosicao();
    }

    private void MostrarLaterais(bool lista, bool painel)
    {
        (_listaAberta, _lateralAberta) = (lista, painel);
        (_config.ListaRecolhida, _config.LateralRecolhida) = (!lista, !painel);
        AplicarLaterais();
        SalvarConfig();
    }

    /// <summary>F9: esconde a lista e o painel (folha maior) ou traz os dois de volta.</summary>
    private void AlternarLaterais()
    {
        if (_telaCheia) return;
        bool mostrar = !_listaAberta && !_lateralAberta;
        MostrarLaterais(mostrar, mostrar);
    }

    /// <summary>"Repetir fotos", embaixo da lista: abre e fecha Completar folha e a multiplicação da lista.</summary>
    private void AtualizarRepetir()
    {
        if (_btnRepetir == null || _btnCompletar == null) return; // ainda montando a tela
        bool multiplicar = !_montandoPoster, completar = !AbaPoster && !_soltas;
        _linhaMultiplicador.Visible = multiplicar;
        _btnCompletar.Visible = completar;
        _btnRepetir.Visible = multiplicar || completar;
        bool aberto = _config.RepetirAberto;
        _painelRepetir.Height = !aberto ? 0 : (multiplicar ? _linhaMultiplicador.Height : 0) + (completar ? _btnCompletar.Height : 0);
        _btnRepetir.Estilo = aberto || Multiplicador > 1 ? EstiloBotao.Ligado : EstiloBotao.Fantasma;
        _btnRepetir.Text = Multiplicador > 1 ? $"⧉  Repetir fotos: ×{Multiplicador}  ▾" : "⧉  Repetir fotos  ▾";
    }

    private bool _telaCheia;
    private FormWindowState _estadoAntesTelaCheia;
    private Rectangle _limitesAntesTelaCheia;
    private Panel _cabecalho = null!, _centro = null!, _barraCentro = null!;
    private Control _barraZoom = null!, _barraPaginas = null!, _barraSairCheia = null!;
    private Label? _avisoTelaCheia;
    private System.Windows.Forms.Timer? _timerAviso;

    /// <summary>
    /// F11: tela cheia só com a folha (sem cabeçalho, rodapé, laterais e barras; por cima da barra de tarefas).
    /// F11 ou Esc volta. A rodinha continua trocando de folha e Ctrl + rodinha dá zoom.
    /// </summary>
    private void AlternarTelaCheia()
    {
        _telaCheia = !_telaCheia;
        SuspendLayout();
        _raiz.SuspendLayout();
        if (_telaCheia)
        {
            _estadoAntesTelaCheia = WindowState;
            _limitesAntesTelaCheia = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
            // Precisa sair do maximizado antes de tirar a borda, senão a barra de tarefas continua por cima.
            WindowState = FormWindowState.Normal;
            FormBorderStyle = FormBorderStyle.None;
            WindowState = FormWindowState.Maximized;
        }
        else
        {
            FormBorderStyle = FormBorderStyle.Sizable;
            if (_estadoAntesTelaCheia == FormWindowState.Normal)
            {
                WindowState = FormWindowState.Normal;
                Bounds = _limitesAntesTelaCheia; // volta exatamente para onde estava
            }
            else WindowState = FormWindowState.Maximized;
        }
        bool menus = !_telaCheia;
        _barraSairCheia.Visible = _telaCheia;
        _cabecalho.Visible = _segModo.Visible = _barraZoom.Visible = _barraPaginas.Visible = _abas.Visible = menus;
        _miniaturas.Visible = menus && _config.MiniaturasAbertas;
        _centro.Margin = menus ? Tema.E(new Padding(6, 10, 6, 10)) : Padding.Empty;
        if (menus) AplicarLaterais();
        else
        {
            _raiz.ColumnStyles[0].Width = _raiz.ColumnStyles[2].Width = 0;
            _painelEsquerdo.Visible = _painelDireito.Visible = _abaLista.Visible = _abaLateral.Visible = false;
        }
        _faixaVisao.Visible = menus && AbaPoster;
        _raiz.ResumeLayout();
        ResumeLayout();
        _preview.DefinirZoom(1f);
        if (_telaCheia) { _preview.Focus(); MostrarAvisoTelaCheia(); }
        else if (_avisoTelaCheia != null) _avisoTelaCheia.Visible = false;
    }

    private AvisoRapido? _avisoRapido;

    /// <summary>
    /// Aviso rápido embaixo da folha (toast, como no Canva), no lugar de janelas de mensagem. Com
    /// <paramref name="desfazer"/>, mostra o botão "Desfazer" (o mesmo do Ctrl+Z).
    /// </summary>
    private void Avisar(string texto, bool desfazer = false, int ms = 4000)
    {
        if (_avisoRapido == null)
        {
            _avisoRapido = new AvisoRapido();
            _preview.Controls.Add(_avisoRapido);
            _preview.Resize += (_, _) => _avisoRapido.Reposicionar();
        }
        _avisoRapido.Mostrar(texto, desfazer ? "Desfazer" : null, desfazer ? Desfazer : null, ms);
    }

    /// <summary>Avisinho "F11 ou Esc para sair" (ou outro texto) por alguns segundos no topo da folha.</summary>
    private void MostrarAvisoTelaCheia(string? texto = null, int ms = 2500)
    {
        if (_avisoTelaCheia == null)
        {
            _avisoTelaCheia = new Label
            {
                Text = "Tela cheia  ·  F11 ou Esc para sair",
                AutoSize = true,
                Padding = Tema.E(new Padding(14, 8, 14, 8)),
                Font = Tema.Fonte(10.5f),
                BackColor = Tema.FaixaEscura,
                ForeColor = Color.White,
            };
            _preview.Controls.Add(_avisoTelaCheia);
            _timerAviso = new System.Windows.Forms.Timer { Interval = 2500 };
            _timerAviso.Tick += (_, _) => { _timerAviso.Stop(); _avisoTelaCheia.Visible = false; };
        }
        _avisoTelaCheia.Text = texto ?? "Tela cheia  ·  F11 ou Esc para sair";
        _timerAviso!.Interval = ms;
        _avisoTelaCheia.Location = new Point((_preview.Width - _avisoTelaCheia.PreferredSize.Width) / 2, 16);
        _avisoTelaCheia.Visible = true;
        _avisoTelaCheia.BringToFront();
        _timerAviso!.Stop();
        _timerAviso.Start();
    }

    /// <summary>Janela sem trabalho nenhum (sem fotos e sem projeto aberto): fotos de fora entram nela sem perguntar.</summary>
    public bool Vazia => _itens.Count == 0 && _arquivoProjeto == null && _folhasEmBranco.Count == 0 && _foraDasFolhas.Count == 0;

    /// <summary>Arquivos mandados pelo Windows para ESTA janela (o gerenciador de janelas já decidiu).</summary>
    public async Task ReceberDeFora(List<string> arquivos)
    {
        TrazerParaFrente();
        await AdicionarArquivos(arquivos);
    }

    /// <summary>Pinta a janela com a cor do trabalho aberto (azul-noite na página inicial).</summary>
    private void PintarArea()
    {
        if (!IsHandleCreated || !Visible) return;
        int? area = InicioAberto ? null : ModoAtual;
        if (Tema.Area == area && _areaPintada == area) return;
        _areaPintada = area;
        Tema.DefinirArea(area);
        ReaplicarTema();
    }
    private int? _areaPintada = -1; // -1 = ainda não pintou
    protected override void OnActivated(EventArgs e) { base.OnActivated(e); PintarArea(); }
    protected override void OnVisibleChanged(EventArgs e) { base.OnVisibleChanged(e); PintarArea(); }

    public void ReaplicarTema()
    {
        Tema.Aplicar(this);
    }

    public void TrazerParaFrente()
    {
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Maximized;
        Activate();
        BringToFront();
    }

    private void AoArrastarPorCima(DragEventArgs e)
    {
        if (e.Data?.GetDataPresent(DataFormats.FileDrop) == true)
        {
            e.Effect = DragDropEffects.Copy;
            // Em cima de uma moldura vazia: destaca (soltando, a foto entra nela).
            if (!_modoPoster && _preview.Visible && _preview.PontoNaFolha(_preview.PointToClient(new Point(e.X, e.Y))) is var (folha, mm))
                DestacarVaziaEm(folha, mm);
            else _preview.MostrarMolduraAlvo(-1, null);
        }
        else e.Effect = DragDropEffects.None;
    }

    private async void AoSoltar(DragEventArgs e)
    {
        if (e.Data?.GetData(DataFormats.FileDrop) is string[] arquivos)
        {
            Activate();
            // Soltas em cima de uma folha: entram NELA, no ponto onde o mouse estava (como no Canva).
            _preview.MostrarMolduraAlvo(-1, null);
            if (!_modoPoster && _preview.Visible && _preview.PontoNaFolha(_preview.PointToClient(new Point(e.X, e.Y))) is var (folha, mm))
            {
                if (await SoltarArquivoNaMoldura(arquivos, folha, mm)) return;
                _paginaAtual = folha;
                _pontoColar = mm;
                try { await AdicionarNaFolhaAtiva(arquivos.ToList()); }
                finally { _pontoColar = null; }
            }
            else await AdicionarArquivos(arquivos);
        }
    }

    private ArrasteLista? _arrasteLista;

    /// <summary>
    /// A ordem da lista é a ordem das fotos no trabalho. Nas folhas automáticas o motor já segue a lista; nas folhas
    /// arrumadas à mão (fixas) os LUGARES ficam onde estão e as fotos trocam de lugar seguindo a ordem nova: a
    /// k-ésima foto fixa vai para o lugar que era da k-ésima antes (mesmo centro, com a medida e o giro dela).
    /// </summary>
    private static void TrocarLugaresPelaOrdem(List<ItemImagem> antes, List<ItemImagem> depois)
    {
        // Peças travadas (🔒) ficam onde estão: só as outras trocam de lugar.
        var lugares = antes.Where(i => i.Fixa && !i.Bloqueada).Select(i => (i.FolhaFixa, Cx: i.MolduraFixa.X + i.MolduraFixa.Largura / 2,
            Cy: i.MolduraFixa.Y + i.MolduraFixa.Altura / 2)).ToList();
        var fixas = depois.Where(i => i.Fixa && !i.Bloqueada).ToList();
        for (int k = 0; k < fixas.Count && k < lugares.Count; k++)
        {
            var (folha, cx, cy) = lugares[k];
            var m = fixas[k].MolduraFixa;
            fixas[k].FolhaFixa = folha;
            fixas[k].MolduraFixa = m with { X = cx - m.Largura / 2, Y = cy - m.Altura / 2 };
            fixas[k].Grupo = 0;
        }
    }

    /// <summary>
    /// Começou a arrastar uma linha da lista: um controle por cima da lista mostra o arraste animado (a linha
    /// levantada segue o mouse e as outras abrem espaço). Ao soltar, a ordem nova vale para a lista e para a folha.
    /// </summary>
    private void ComecarArrasteLinha(LinhaImagem linha, Point tela)
    {
        if (_arrasteLista != null) return;
        var linhas = _listaImagens.Controls.OfType<LinhaImagem>().Where(l => l.Visible).ToList<Control>();
        int k = linhas.IndexOf(linha);
        if (k < 0 || linhas.Count < 2) return;
        var arraste = _arrasteLista = new ArrasteLista(_listaImagens, linhas, k, tela) { Bounds = _rolagemLista.Bounds };
        _rolagemLista.Parent!.Controls.Add(arraste);
        arraste.BringToFront();
        arraste.Terminou += (ordem, rolagem) =>
        {
            _arrasteLista = null;
            if (ordem != null)
            {
                var antes = linhas.Select(l => ((LinhaImagem)l).Item).ToList();
                var itens = ordem.Select(j => antes[j]).ToList();
                // No Livre a lista são as camadas: muda só quem fica por cima. Nos tamanhos prontos, as fotos trocam de lugar.
                if (!ModoLivreElementos) TrocarLugaresPelaOrdem(antes, itens);
                _itens.Clear();
                _itens.AddRange(itens);
                RecriarLinhas();
                _listaImagens.AutoScrollPosition = new Point(0, rolagem);
                Recalcular();
            }
            arraste.Parent?.Controls.Remove(arraste);
            BeginInvoke(arraste.Dispose);
        };
    }

    /// <summary>Onde a foto arrastada da lista cairia, se for solta agora (em cima de uma folha); null = na lista.</summary>
    private (int Folha, PointF Mm)? _fotoParaFolha;

    /// <summary>
    /// Arrastando uma linha: dentro da lista, muda a ordem; em cima de uma folha (como levar uma foto do painel
    /// do Canva para a página), mostra onde ela vai cair.
    /// </summary>
    private void MoverArrasteLinha(LinhaImagem linha, Point tela)
    {
        _arrasteLista?.Mover(tela);
        _fotoParaFolha = null;
        // Em cima da aba de outro projeto: a foto vai para lá.
        if (SobreAsAbas(tela, linha.Item))
        {
            _preview.MostrarFotoChegando(-1, null);
            _preview.MostrarMolduraAlvo(-1, null);
            return;
        }
        if (!_modoPoster && _preview.Visible && _preview.ClientRectangle.Contains(_preview.PointToClient(tela))
            && _preview.PontoNaFolha(_preview.PointToClient(tela)) is var (folha, mm))
        {
            _fotoParaFolha = (folha, mm);
            if (!linha.Item.Vazia && DestacarVaziaEm(folha, mm)) { _preview.MostrarFotoChegando(-1, null); return; }
            var (l, a) = MotorLivre.CaberNaArea(TamanhoNaFolha(linha.Item).Largura, TamanhoNaFolha(linha.Item).Altura, _layout.AreaUtil);
            _preview.MostrarFotoChegando(folha, new Retangulo(mm.X - l / 2, mm.Y - a / 2, l, a));
        }
        else _preview.MostrarFotoChegando(-1, null);
        if (_fotoParaFolha == null) _preview.MostrarMolduraAlvo(-1, null);
    }

    private void SoltarArrasteLinha(LinhaImagem linha)
    {
        _preview.MostrarFotoChegando(-1, null);
        _preview.MostrarMolduraAlvo(-1, null);
        // (Perdeu o mouse no meio, com o botão ainda apertado: não é soltar.)
        if (_abaAlvo >= 0 && (MouseButtons & MouseButtons.Left) == 0)
        {
            _arrasteLista?.Cancelar();
            SoltarNaAba();
            return;
        }
        SairDasAbas();
        if (_fotoParaFolha is not var (folha, mm)) { _arrasteLista?.Soltar(); return; }
        _fotoParaFolha = null;
        _arrasteLista?.Cancelar();
        BeginInvoke(() => SoltarFotoNaFolha(linha.Item, folha, mm));
    }

    /// <summary>Uma cópia da foto entra na folha, centrada no ponto onde foi solta (as cópias copiadas não mudam).</summary>
    private void SoltarFotoNaFolha(ItemImagem item, int folha, PointF mm)
    {
        // Em cima de uma moldura vazia: a foto entra NELA (como no Canva).
        if (!item.Vazia && MolduraVaziaEm(folha, mm) is { } vazia) { PreencherMoldura(vazia, item); return; }
        if (!PodeMexerEntreFolhas(avisar: true)) return;
        var (copiadas, posicoes) = (_copiadas, _posicoesCopiadas);
        try
        {
            _copiadas = [(item, 1)];
            _posicoesCopiadas = [];
            _paginaAtual = folha;
            _pontoColar = mm;
            if (!EditandoPagina) _swEditar.Checked = true;
            ColarNaFolhaAtiva();
        }
        finally
        {
            (_copiadas, _posicoesCopiadas) = (copiadas, posicoes);
            _pontoColar = null;
        }
    }

    private static Label Rotulo(string texto) => new()
    {
        Text = texto,
        AutoSize = true,
        Margin = new Padding(0, 4, 6, 0),
    };

    private static Label Titulo(string texto) => new()
    {
        Text = texto,
        Dock = DockStyle.Top,
        Height = 30,
        Font = Tema.Fonte(11, FontStyle.Bold),
        TextAlign = ContentAlignment.MiddleLeft,
    };

    private static Label Dica() => new()
    {
        AutoSize = true,
        MaximumSize = new Size(330, 0),
        Tag = "secundario",
        Font = Tema.Fonte(8.75f),
        Margin = new Padding(0, 0, 0, 4),
    };

    /// <summary>Título de um grupo de opções (com uma linha fina em cima, menos no primeiro).</summary>
    private static Control GrupoOpcoes(string titulo, bool primeiro = false) => new Label
    {
        Text = titulo.ToUpperInvariant(),
        AutoSize = true,
        Tag = "secundario",
        Font = Tema.Fonte(8, FontStyle.Bold),
        Margin = new Padding(0, primeiro ? 6 : 14, 0, 2),
    };

    /// <summary>Uma opção numa linha: nome à esquerda; valor em cm (se houver) e a chave à direita.</summary>
    private static TableLayoutPanel LinhaOpcao(string nome, Interruptor chave, NumericUpDown? numero, ToolTip dicas, string dica)
    {
        var linha = new TableLayoutPanel { ColumnCount = 4, RowCount = 1, Height = 46, Width = 280, Margin = Padding.Empty, Padding = Padding.Empty };
        linha.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        linha.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        linha.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        linha.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var rotulo = new Label { Text = nome, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Margin = Padding.Empty, Cursor = Cursors.Hand };
        rotulo.Click += (_, _) => { if (chave.Enabled) chave.Checked = !chave.Checked; };
        dicas.SetToolTip(rotulo, dica);
        dicas.SetToolTip(chave, dica);
        linha.Controls.Add(rotulo, 0, 0);
        if (numero != null)
        {
            numero.Margin = new Padding(0, 4, 4, 0);
            dicas.SetToolTip(numero, dica);
            linha.Controls.Add(numero, 1, 0);
            linha.Controls.Add(new Label { Text = "cm", AutoSize = true, Tag = "secundario", Margin = new Padding(0, 12, 12, 0) }, 2, 0);
        }
        chave.Margin = new Padding(0, 6, 0, 0);
        linha.Controls.Add(chave, 3, 0);
        return linha;
    }
}
