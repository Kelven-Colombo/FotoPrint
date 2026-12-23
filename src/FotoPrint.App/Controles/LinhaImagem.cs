using System.Drawing.Drawing2D;
using FotoPrint.Core;

namespace FotoPrint.App;

/// <summary>
/// Linha da lista de fotos: miniatura, nome, medida (clicar nela abre os campos ali), cópias e "⋯". O resto da foto (medida, enquadrar,
/// girar...) mora na aba Foto do painel; função nova da foto vai para lá, não para esta linha.
/// </summary>
sealed class LinhaImagem : UserControl
{
    public ItemImagem Item { get; }
    public event EventHandler? CopiasAlteradas;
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
        _dicaAlerta.SetToolTip(_copias, verso ? "No frente e verso, a quantidade é a das cópias da frente." : "Cópias desta foto");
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

    /// <summary>Medida da foto na folha, para conferir; null = não mostra (pôster automático, frente e verso).</summary>
    public void MostrarMedida(double? larguraMm, double alturaMm = 0)
    {
        string texto = larguraMm is double l ? Medidas.FormatarTamanhoCm(l, alturaMm) : "";
        _medidaEditavel = texto.Length > 0;
        _textoMedida = texto;
        AcomodarMedida();
    }

    private readonly Label _medida;
    private bool _medidaEditavel;
    private string _textoMedida = "";

    /// <summary>A medida fica sempre numa linha só: se não couber ao lado das cópias, sai o "cm".</summary>
    private void AcomodarMedida()
    {
        string texto = _textoMedida.Replace(' ', '\u00A0'); // espaço que não quebra linha
        if (_medidaEditavel && texto.EndsWith("\u00A0cm") && TextRenderer.MeasureText(texto, _medida.Font).Width + Tema.E(6) > _medida.Width) texto = texto[..^3];
        if (_medida.Text != texto) _medida.Text = texto;
    }

    /// <summary>Clicou na medida: a janela abre os campos ali mesmo (ver <see cref="AreaDaMedida"/>).</summary>
    public event Action<LinhaImagem>? EditarMedida;
    /// <summary>Onde os campos da medida entram na linha (por cima da medida, das cópias e do "…").</summary>
    public Rectangle AreaDaMedida => new(Tema.E(78), Tema.E(29), ClientSize.Width - Tema.E(84), Tema.E(40));
    public static int AlturaNormal => Tema.E(74);
    protected override bool ScaleChildren => false; // já nasce na escala da tela
    protected override void ScaleControl(SizeF factor, BoundsSpecified specified) { }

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
            Size = new Size(Tema.E(50), Tema.E(54)),
            Location = new Point(Tema.E(22), Tema.E(10)),
        };
        var nome = _nome = new Label
        {
            Text = item.Nome,
            AutoEllipsis = true,
            Location = new Point(Tema.E(80), Tema.E(7)),
            Height = Tema.E(22),
            Font = new Font(Font.FontFamily, 9.75f, FontStyle.Bold),
        };
        var medida = _medida = new Label
        {
            AutoEllipsis = true, Location = new Point(Tema.E(80), Tema.E(30)), Height = Tema.E(36), TextAlign = ContentAlignment.MiddleLeft,
            Tag = "secundario", Font = Tema.Fonte(9), Padding = new Padding(Tema.E(5), 0, 0, 0),
        };
        // Caixinha em volta: mostra que dá para clicar e digitar.
        medida.Paint += (_, e) =>
        {
            if (!_medidaEditavel) return;
            int w = Math.Min(medida.Width - 1, TextRenderer.MeasureText(medida.Text, medida.Font).Width + Tema.E(10));
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var pen = new Pen(Tema.Atual.Borda);
            using var caixa = Tema.Arredondado(new RectangleF(0.5f, Tema.E(5f), w - 1, medida.Height - Tema.E(10f)), Tema.E(6f));
            e.Graphics.DrawPath(pen, caixa);
        };
        _dicaAlerta.SetToolTip(medida, "Clique para mudar a medida desta foto");
        var copias = _copias = new NumericUpDown
        {
            Minimum = 1,
            Maximum = 999,
            Value = item.Copias,
            Width = Tema.E(50),
            AccessibleName = "Cópias",
        };
        _dicaAlerta.SetToolTip(copias, "Cópias desta foto");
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
            Location = new Point(Tema.E(20), Tema.E(44)), // selo no canto da miniatura
            Tag = "aviso",
            Padding = new Padding(3, 1, 3, 1),
            Font = new Font(Font.FontFamily, 8.5f, FontStyle.Bold),
            Visible = false,
        };
        Controls.Add(_alerta);
        _alerta.BringToFront();
        var mais = new Botao { Text = "…", Width = Tema.E(32), Height = Tema.E(36), Estilo = EstiloBotao.Fantasma, AccessibleName = "Opções da foto" };
        _dicaAlerta.SetToolTip(mais, "Opções desta foto (o mesmo do botão direito)");
        mais.Click += (_, _) => MenuPedido?.Invoke(this, new Point(mais.Left, mais.Bottom + 2));

        Controls.AddRange([foto, nome, medida, copias, mais]);
        AcompanharMouse(this);
        Resize += (_, _) =>
        {
            mais.Location = new Point(ClientSize.Width - mais.Width - Tema.E(2), Tema.E(31));
            copias.Location = new Point(mais.Left - copias.Width - Tema.E(6), Tema.E(33));
            nome.Width = ClientSize.Width - nome.Left - Tema.E(12);
            medida.Width = Math.Max(0, copias.Left - medida.Left - Tema.E(6));
            AcomodarMedida();
        };

        // Segurar e arrastar (pela foto, pelo nome ou pelo fundo) muda a ordem na lista.
        var dica = new ToolTip();
        foreach (var c in new Control[] { this, foto, nome, medida })
        {
            c.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) (_inicioArraste, _teclas) = (c.PointToScreen(e.Location), ModifierKeys); };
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
                if (_inicioArraste != null && e.Button == MouseButtons.Left)
                {
                    Clicada?.Invoke(_teclas);
                    if (c == medida && _medidaEditavel && _teclas == Keys.None) EditarMedida?.Invoke(this);
                }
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
            if (c == medida) c.Cursor = Cursors.Hand;
            else if (c != this) { c.Cursor = Cursors.Hand; dica.SetToolTip(c, "Clique para selecionar na folha · arraste (ou pela alça ⠿) para mudar a ordem das fotos nas folhas"); }
        }
    }

    private Point? _inicioArraste;
    private Keys _teclas;
    private bool _arrastando;

    /// <summary>Começou a arrastar a linha (ponto na tela): a janela mostra o arraste animado.</summary>
    public event Action<LinhaImagem, Point>? ArrasteComecou;
    /// <summary>O mouse andou durante o arraste (ponto na tela).</summary>
    public event Action<Point>? ArrasteMoveu;
    /// <summary>Soltou (ou perdeu o mouse).</summary>
    public event Action<LinhaImagem>? ArrasteTerminou;

    /// <summary>Clicou na linha (sem arrastar).</summary>
    /// <remarks>Leva as teclas (Ctrl, Shift) de quando o botão desceu: soltar a tecla um instante antes não muda o clique.</remarks>
    public event Action<Keys>? Clicada;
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
            float cx = Tema.E(12f), cy = Tema.E(37f), d = Tema.E(2.4f), esp = Tema.E(5f);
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
        // Com Ctrl/Shift a pessoa está escolhendo, não arrastando; e a mão tremer um pouco no clique não é arrastar.
        if (_teclas != Keys.None || Math.Abs(agora.X - inicio.X) < Tema.E(10) && Math.Abs(agora.Y - inicio.Y) < Tema.E(10)) return;
        _inicioArraste = null;
        _arrastando = true;
        ArrasteComecou?.Invoke(this, inicio);
        ArrasteMoveu?.Invoke(agora);
    }
}
