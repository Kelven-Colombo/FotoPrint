using System.Drawing.Drawing2D;
using FotoPrint.Core;

namespace FotoPrint.App;

/// <summary>Linha da lista de imagens: miniatura, nome, cópias e remover.</summary>
sealed class LinhaImagem : UserControl
{
    public ItemImagem Item { get; }
    public event EventHandler? CopiasAlteradas;
    public event EventHandler? RemoverClicado;
    public event EventHandler? GirarClicado;
    private readonly PictureBox _foto;

    private Label _nome = null!;
    private string? _papel;

    /// <summary>Frente e verso: "FRENTE 1", "VERSO 1"... antes do nome (null tira).</summary>
    public void DefinirPapel(string? papel)
    {
        if (_papel == papel) return;
        _papel = papel;
        _nome.Text = papel == null ? Item.Nome : $"{papel} · {Item.Nome}";
        bool verso = papel?.StartsWith("VERSO") == true;
        _nome.ForeColor = papel == null ? Tema.Atual.Texto : verso ? Tema.Atual.Perigo : Tema.Atual.TextoDestaque;
        // A quantidade de cartões é a das cópias da FRENTE: no verso o campo não vale.
        _copias.Enabled = !verso;
        _dicaAlerta.SetToolTip(_copias, verso ? "No frente e verso, a quantidade é a das cópias da frente." : "");
    }

    private bool _sincronizando;

    /// <summary>
    /// A linha continua a mesma e só lê o item de novo (cópias, miniatura, nome). Assim a lista não é refeita a cada
    /// mudança e a rolagem fica onde estava.
    /// </summary>
    public void Sincronizar()
    {
        _sincronizando = true;
        try
        {
            int copias = Math.Clamp(Item.Copias, (int)_copias.Minimum, (int)_copias.Maximum);
            if (_copias.Value != copias) _copias.Value = copias;
        }
        finally { _sincronizando = false; }
        var mini = Item.ObterMiniatura();
        if (!ReferenceEquals(_foto.Image, mini)) _foto.Image = mini;
        if (_papel == null && _nome.Text != Item.Nome) _nome.Text = Item.Nome;
    }

    /// <summary>Atualiza a miniatura depois de girar a foto.</summary>
    public void AtualizarMiniatura() => _foto.Image = Item.ObterMiniatura();

    // ---- Medida do elemento (modo livre): Largura × Altura cm + cadeado da proporção ----

    /// <summary>A pessoa mudou a medida ou o cadeado (o item já foi atualizado).</summary>
    public event EventHandler? MedidaAlterada;
    private FlowLayoutPanel _linhaMedida = null!;
    private NumericUpDown _numL = null!, _numA = null!;
    private Botao _cadeado = null!;
    private Botao _voltarMedida = null!;
    private bool _mostrandoMedida;
    /// <summary>Tamanho pronto: a medida digitada vira a medida própria da foto (<see cref="ItemImagem.ProntaLarguraMm"/>).</summary>
    private bool _pronto;
    /// <summary>Medida que está nos campos (base do cadeado no tamanho pronto).</summary>
    private (double L, double A) _mostrada;
    public static int AlturaNormal => Tema.E(96);
    public static int AlturaComMedida => Tema.E(146);
    protected override bool ScaleChildren => false; // já nasce na escala da tela
    protected override void ScaleControl(SizeF factor, BoundsSpecified specified) { }

    /// <summary>
    /// Liga a linha da medida (a linha fica mais alta). <paramref name="pronto"/>: num tamanho pronto, a medida
    /// digitada vale só para esta foto (↺ volta ao tamanho escolhido).
    /// </summary>
    public void DefinirModoLivre(bool mostrar, bool pronto = false)
    {
        if (_pronto != pronto)
        {
            _pronto = pronto;
            _dicaAlerta.SetToolTip(_numL, pronto ? "Largura desta foto na folha (cm). Só esta foto muda; as outras seguem o tamanho escolhido." : "Largura da foto na folha (cm)");
            _dicaAlerta.SetToolTip(_numA, pronto ? "Altura desta foto na folha (cm). Só esta foto muda; as outras seguem o tamanho escolhido." : "Altura da foto na folha (cm)");
        }
        _voltarMedida.Visible = pronto && Item.TemMedidaPronta;
        if (_linhaMedida.Visible == mostrar && Height == (mostrar ? AlturaComMedida : AlturaNormal)) return;
        _linhaMedida.Visible = mostrar;
        // A linha da medida nunca encosta na borda de baixo (o contorno de "selecionada" fica inteiro).
        Height = mostrar ? AlturaComMedida : AlturaNormal;
    }

    /// <summary>Mostra a medida atual do elemento (sem disparar <see cref="MedidaAlterada"/>).</summary>
    public void MostrarMedida(double larguraMm, double alturaMm)
    {
        if (_numL.Focused || _numA.Focused) return; // não atrapalha quem está digitando
        _mostrandoMedida = true;
        _mostrada = (larguraMm, alturaMm);
        _numL.Value = Math.Clamp((decimal)Math.Round(larguraMm / 10, 2), _numL.Minimum, _numL.Maximum);
        _numA.Value = Math.Clamp((decimal)Math.Round(alturaMm / 10, 2), _numA.Minimum, _numA.Maximum);
        AtualizarCadeado();
        _voltarMedida.Visible = _pronto && Item.TemMedidaPronta;
        _mostrandoMedida = false;
    }

    private void AtualizarCadeado()
    {
        _cadeado.Text = Item.ProporcaoTravada ? "🔒" : "🔓";
        _cadeado.Estilo = EstiloBotao.Secundario; // mesma caixa travado ou não: só o ícone muda
        _dicaAlerta.SetToolTip(_cadeado, Item.ProporcaoTravada
            ? "Proporção travada: mudar a largura muda a altura junto (e vice-versa). Clique para destravar."
            : "Proporção destravada: largura e altura livres (a foto é cortada ou sobra branco, conforme \"Cortar\"). Clique para travar.");
    }

    /// <param name="digitado">Valor ainda sendo digitado (cm) no campo que mudou: vale na hora, sem esperar o Enter.</param>
    private void MedidaDigitada(bool mudouLargura, decimal? digitado = null)
    {
        if (_mostrandoMedida) return;
        double l = (double)(mudouLargura && digitado is decimal dl ? dl : _numL.Value) * 10;
        double a = (double)(!mudouLargura && digitado is decimal da ? da : _numA.Value) * 10;
        // Base do cadeado: a medida atual (no pronto, a própria da foto ou a do tamanho escolhido).
        var (bl, ba) = _pronto ? _mostrada : (Item.LarguraMm, Item.AlturaMm);
        if (Item.ProporcaoTravada && bl > 0 && ba > 0)
        {
            double proporcao = ba / bl;
            if (mudouLargura) a = l * proporcao; else l = a / proporcao;
            _mostrandoMedida = true;
            // O campo em que se está digitando não é reescrito (o cursor não pula); só o outro acompanha.
            if (digitado == null || !mudouLargura) _numL.Value = Math.Clamp((decimal)Math.Round(l / 10, 2), _numL.Minimum, _numL.Maximum);
            if (digitado == null || mudouLargura) _numA.Value = Math.Clamp((decimal)Math.Round(a / 10, 2), _numA.Minimum, _numA.Maximum);
            _mostrandoMedida = false;
        }
        // Nada mudou (ex.: o Enter depois de já ter valido digitando): não recalcula de novo.
        if (Math.Abs(l - _mostrada.L) < 0.001 && Math.Abs(a - _mostrada.A) < 0.001) return;
        _mostrada = (l, a);
        if (_pronto)
        {
            Item.ProntaLarguraMm = l;
            Item.ProntaAlturaMm = a;
            _voltarMedida.Visible = true;
        }
        else
        {
            Item.LarguraMm = l;
            Item.AlturaMm = a;
        }
        MedidaAlterada?.Invoke(this, EventArgs.Empty);
    }

    private void MontarLinhaMedida()
    {
        NumericUpDown Num() => new() { Minimum = 0.5m, Maximum = 100m, DecimalPlaces = 2, Increment = 0.5m, Width = Tema.E(64), Margin = Padding.Empty };
        _numL = Num();
        _numA = Num();
        _cadeado = new Botao { Width = Tema.E(34), Height = Tema.E(36), Margin = Tema.E(new Padding(6, 0, 0, 0)) };
        _numL.ValueChanged += (_, _) => MedidaDigitada(true);
        _numA.ValueChanged += (_, _) => MedidaDigitada(false);
        // Vale enquanto digita (sem esperar Enter ou sair do campo), como no Canva.
        void AoDigitar(NumericUpDown n, bool largura)
        {
            if (_mostrandoMedida || !n.ContainsFocus) return;
            if (decimal.TryParse(n.Text.Replace('.', ','), System.Globalization.NumberStyles.Number,
                    System.Globalization.CultureInfo.GetCultureInfo("pt-BR"), out var v) && v >= n.Minimum && v <= n.Maximum)
                MedidaDigitada(largura, v);
        }
        _numL.TextChanged += (_, _) => AoDigitar(_numL, true);
        _numA.TextChanged += (_, _) => AoDigitar(_numA, false);
        _cadeado.Click += (_, _) =>
        {
            Item.ProporcaoTravada = !Item.ProporcaoTravada;
            AtualizarCadeado();
            MedidaAlterada?.Invoke(this, EventArgs.Empty);
        };
        _voltarMedida = new Botao { Text = "↺", Estilo = EstiloBotao.Fantasma, Width = Tema.E(30), Height = Tema.E(36), Margin = Tema.E(new Padding(2, 0, 0, 0)), Visible = false };
        _voltarMedida.Click += (_, _) =>
        {
            Item.ProntaLarguraMm = Item.ProntaAlturaMm = 0;
            _voltarMedida.Visible = false;
            MedidaAlterada?.Invoke(this, EventArgs.Empty);
        };
        _dicaAlerta.SetToolTip(_voltarMedida, "Voltar ao tamanho escolhido (como as outras fotos)");
        _dicaAlerta.SetToolTip(_numL, "Largura da foto na folha (cm)");
        _dicaAlerta.SetToolTip(_numA, "Altura da foto na folha (cm)");
        _linhaMedida = new FlowLayoutPanel
        {
            // Altura fixa: com AutoSize ela crescia (moldura dos campos) e a linha ficava alta demais.
            AutoSize = false, WrapContents = false, Location = new Point(Tema.E(24), Tema.E(90)),
            Size = new Size(Tema.E(280), Tema.E(48)), Visible = false, Margin = Padding.Empty,
        };
        _linhaMedida.Controls.AddRange([
            _numL,
            new Label { Text = "×", AutoSize = true, Margin = Tema.E(new Padding(3, 8, 3, 0)) },
            _numA,
            new Label { Text = "cm", AutoSize = true, Tag = "secundario", Margin = Tema.E(new Padding(3, 8, 0, 0)) },
            _cadeado,
            _voltarMedida,
        ]);
        Controls.Add(_linhaMedida);
    }

    public LinhaImagem(ItemImagem item)
    {
        Item = item;
        Height = AlturaNormal;
        Margin = Tema.E(new Padding(0, 0, 0, 8));
        Tag = "superficie";
        DoubleBuffered = true;

        var foto = _foto = new PictureBox
        {
            Image = item.ObterMiniatura(),
            SizeMode = PictureBoxSizeMode.Zoom,
            Size = new Size(Tema.E(56), Tema.E(64)),
            Location = new Point(Tema.E(24), Tema.E(16)),
        };
        var nome = _nome = new Label
        {
            Text = item.Nome,
            AutoEllipsis = true,
            Location = new Point(Tema.E(92), Tema.E(12)),
            Height = Tema.E(24),
            Font = new Font(Font.FontFamily, 9.75f, FontStyle.Bold),
        };
        var rotulo = new Label { Text = "Cópias", AutoSize = true, Location = new Point(Tema.E(92), Tema.E(53)), Tag = "secundario", Font = Tema.Fonte(9) };
        var copias = _copias = new NumericUpDown
        {
            Minimum = 1,
            Maximum = 999,
            Value = item.Copias,
            Width = Tema.E(50),
            Location = new Point(Tema.E(140), Tema.E(44)),
        };
        copias.ValueChanged += (_, _) =>
        {
            if (_sincronizando) return;
            Item.Copias = (int)copias.Value;
            CopiasAlteradas?.Invoke(this, EventArgs.Empty);
        };
        _alerta = new Label
        {
            Text = "⚠",
            AutoSize = true,
            Location = new Point(Tema.E(22), Tema.E(60)), // selo no canto da miniatura
            Tag = "aviso",
            Padding = new Padding(3, 1, 3, 1),
            Font = new Font(Font.FontFamily, 8.5f, FontStyle.Bold),
            Visible = false,
        };
        Controls.Add(_alerta);
        _alerta.BringToFront();
        var remover = new Botao
        {
            Text = "✕",
            Width = Tema.E(30),
            Height = Tema.E(36),
            Estilo = EstiloBotao.Fantasma,
            CorTexto = p => p.Perigo,
        };
        new ToolTip().SetToolTip(remover, "Remover da lista");
        remover.Click += (_, _) => RemoverClicado?.Invoke(this, EventArgs.Empty);
        var girar = new Botao
        {
            Text = "⟳",
            Width = Tema.E(30),
            Height = Tema.E(36),
            Estilo = EstiloBotao.Fantasma,
            Font = new Font(Font.FontFamily, 12f),
        };
        new ToolTip().SetToolTip(girar, "Girar a foto 90° dentro do quadro (todas as cópias)");
        girar.Click += (_, _) => GirarClicado?.Invoke(this, EventArgs.Empty);
        var cortar = _cortar = new Botao { Text = "✂", Width = Tema.E(30), Height = Tema.E(36), Estilo = EstiloBotao.Fantasma };
        cortar.Click += (_, _) =>
        {
            // Inverte só esta foto; se ficar igual ao geral, volta a seguir o geral.
            var nova = Item.EncaixeCom(_encaixeGeral) == Encaixe.Preencher ? Encaixe.Ajustar : Encaixe.Preencher;
            Item.EncaixeProprio = nova == _encaixeGeral ? null : nova;
            MostrarCorte(_encaixeGeral);
            CorteAlterado?.Invoke(this, EventArgs.Empty);
        };

        Controls.AddRange([foto, nome, rotulo, copias, cortar, girar, remover]);
        MontarLinhaMedida();
        AcompanharMouse(this);
        Resize += (_, _) =>
        {
            remover.Location = new Point(ClientSize.Width - remover.Width - Tema.E(6), Tema.E(44));
            girar.Location = new Point(remover.Left - girar.Width - Tema.E(2), Tema.E(44));
            cortar.Location = new Point(girar.Left - cortar.Width - Tema.E(2), Tema.E(44));
            nome.Width = ClientSize.Width - nome.Left - Tema.E(12);
            _linhaMedida.Width = Math.Max(Tema.E(100), ClientSize.Width - _linhaMedida.Left - Tema.E(6));
        };

        // Segurar e arrastar (pela foto, pelo nome ou pelo fundo) muda a ordem na lista.
        var dica = new ToolTip();
        foreach (var c in new Control[] { this, foto, nome, rotulo })
        {
            c.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) _inicioArraste = c.PointToScreen(e.Location); };
            c.MouseUp += (_, e) =>
            {
                if (_arrastando)
                {
                    _arrastando = false;
                    _inicioArraste = null;
                    ArrasteTerminou?.Invoke(this);
                    return;
                }
                // Clique sem arrastar: seleciona as peças desta foto na folha (como clicar numa camada no Canva).
                if (_inicioArraste != null && e.Button == MouseButtons.Left) Clicada?.Invoke(this, EventArgs.Empty);
                // Botão direito: o mesmo menu da peça na folha (como no painel de camadas do Canva).
                if (e.Button == MouseButtons.Right) MenuPedido?.Invoke(this, PointToClient(c.PointToScreen(e.Location)));
                _inicioArraste = null;
            };
            c.MouseMove += (_, e) =>
            {
                if (_arrastando) ArrasteMoveu?.Invoke(c.PointToScreen(e.Location));
                else IniciarArrasteSePreciso(c, e);
            };
            // Perdeu o mouse no meio do arraste (outra janela por cima): termina onde está.
            c.MouseCaptureChanged += (_, _) =>
            {
                if (_arrastando && !c.Capture) { _arrastando = false; ArrasteTerminou?.Invoke(this); }
            };
            if (c == this)
                MouseMove += (_, e) => { if (_inicioArraste == null) Cursor = NaAlca(e.Location) ? Cursors.SizeAll : Cursors.Default; };
            if (c != this) { c.Cursor = Cursors.Hand; dica.SetToolTip(c, "Clique para selecionar na folha · arraste (ou pela alça ⠿) para mudar a ordem das fotos nas folhas"); }
        }
    }

    private Point? _inicioArraste;
    private bool _arrastando;
    private readonly Botao _cortar;

    /// <summary>Começou a arrastar a linha (ponto na tela): a janela mostra o arraste animado.</summary>
    public event Action<LinhaImagem, Point>? ArrasteComecou;
    /// <summary>O mouse andou durante o arraste (ponto na tela).</summary>
    public event Action<Point>? ArrasteMoveu;
    /// <summary>Soltou (ou perdeu o mouse).</summary>
    public event Action<LinhaImagem>? ArrasteTerminou;

    /// <summary>Clicou na linha (sem arrastar).</summary>
    public event EventHandler? Clicada;
    /// <summary>Botão direito na linha: ponto (na linha) onde abrir o menu.</summary>
    public event Action<LinhaImagem, Point>? MenuPedido;

    private bool _selecionada;
    /// <summary>Alguma peça desta foto está selecionada na folha: a linha ganha o contorno de "escolhido".</summary>
    public bool Selecionada
    {
        get => _selecionada;
        set { if (_selecionada == value) return; _selecionada = value; Invalidate(); }
    }

    private bool _sobre;
    /// <summary>
    /// Mouse em cima da linha (ou de qualquer coisa dentro dela): contorno de destaque, como no Canva. Os controles de
    /// dentro cobrem a linha, então todos avisam; sair de um para o outro não conta como sair da linha.
    /// </summary>
    private void AcompanharMouse(Control c)
    {
        c.MouseEnter += (_, _) => { if (!_sobre) { _sobre = true; Invalidate(); } };
        c.MouseLeave += (_, _) =>
        {
            bool dentro = !IsDisposed && ClientRectangle.Contains(PointToClient(Cursor.Position));
            if (_sobre != dentro) { _sobre = dentro; Invalidate(); }
        };
        foreach (Control k in c.Controls) AcompanharMouse(k);
        c.ControlAdded += (_, e) => { if (e.Control != null) AcompanharMouse(e.Control); };
    }

    /// <summary>Alça ⠿ na ponta esquerda: segurar e arrastar muda a ordem (e a camada na folha).</summary>
    private bool NaAlca(Point p) => p.X < Tema.E(22);

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        {
            var aa = g.SmoothingMode;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            float cx = Tema.E(12f), cy = Tema.E(48f), d = Tema.E(2.4f), esp = Tema.E(5f);
            using var ponto = new SolidBrush(Tema.Atual.Desligado);
            for (int c = 0; c < 2; c++)
                for (int l = -1; l <= 1; l++)
                    g.FillEllipse(ponto, cx + (c - 0.5f) * esp - d / 2, cy + l * esp - d / 2, d, d);
            g.SmoothingMode = aa;
        }
        if (!_selecionada && !_sobre) return;
        var antes = g.SmoothingMode;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using var path = Tema.Arredondado(new RectangleF(1, 1, Width - 3, Height - 3), Tema.RaioCartao);
        using var pen = new Pen(_selecionada ? Tema.Atual.Foco : Tema.Atual.ContornoHover, _selecionada ? 2 : 1.5f);
        g.DrawPath(pen, path);
        g.SmoothingMode = antes;
    }
    private Encaixe _encaixeGeral = Encaixe.Preencher;

    /// <summary>A pessoa ligou/desligou o "Cortar para preencher" só desta foto (o item já foi atualizado).</summary>
    public event EventHandler? CorteAlterado;

    /// <summary>Mostra o ✂ aceso se esta foto é cortada para preencher (a dela, ou o geral da tela).</summary>
    public void MostrarCorte(Encaixe geral)
    {
        _encaixeGeral = geral;
        bool corta = Item.EncaixeCom(geral) == Encaixe.Preencher;
        bool propria = Item.EncaixeProprio != null;
        _cortar.Estilo = corta ? EstiloBotao.Ligado : EstiloBotao.Fantasma;
        if (Item.EncaixeProprio == Encaixe.Esticar)
        {
            _dicaAlerta.SetToolTip(_cortar, "Esta foto está esticada (deformada) para ocupar a peça. " +
                "Clique para voltar a cortar para preencher.");
            _cortar.Invalidate();
            return;
        }
        _dicaAlerta.SetToolTip(_cortar, (corta ? "Esta foto é cortada para preencher a peça." : "Esta foto sai inteira, sem cortes.")
            + (propria && Item.EncaixeProprio != geral ? "\nSó esta foto (a chave geral diz o contrário)." : "\nIgual à chave geral \"Cortar para preencher\".")
            + "\nClique para trocar só nesta foto.");
        _cortar.Invalidate();
    }
    private readonly NumericUpDown _copias;
    private readonly Label _alerta;
    private readonly ToolTip _dicaAlerta = new();

    /// <summary>Muda as cópias pela tela (dispara <see cref="CopiasAlteradas"/>).</summary>
    public void DefinirCopias(int copias) => _copias.Value = Math.Clamp(copias, (int)_copias.Minimum, (int)_copias.Maximum);

    /// <summary>Mostra o alerta de resolução baixa (dpi = null esconde).</summary>
    public bool AlertaResolucao => _alerta.Visible;

    public void MostrarAlertaResolucao(double? dpi)
    {
        _alerta.Visible = dpi != null;
        if (dpi != null) _alerta.BringToFront();
        if (dpi is double d)
            _dicaAlerta.SetToolTip(_alerta,
                $"Resolução baixa para este tamanho: cerca de {d:0} DPI.\n" +
                $"A foto pode sair borrada (o ideal é {EncaixeImagem.DpiMinimoRecomendado:0} DPI ou mais).\n" +
                "Dá para imprimir mesmo assim.");
    }

    private void IniciarArrasteSePreciso(Control origem, MouseEventArgs e)
    {
        if (_inicioArraste is not Point inicio || e.Button != MouseButtons.Left) return;
        var agora = origem.PointToScreen(e.Location);
        var limite = SystemInformation.DragSize;
        if (Math.Abs(agora.X - inicio.X) < limite.Width && Math.Abs(agora.Y - inicio.Y) < limite.Height) return;
        _inicioArraste = null;
        _arrastando = true;
        ArrasteComecou?.Invoke(this, inicio);
        ArrasteMoveu?.Invoke(agora);
    }
}
