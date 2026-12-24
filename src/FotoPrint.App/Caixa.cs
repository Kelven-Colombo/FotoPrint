using System.Drawing.Drawing2D;
using System.Media;
using System.Runtime.InteropServices;

namespace FotoPrint.App;

enum Tom { Info, Pergunta, Ok, Aviso, Erro, Perigo }

/// <summary>
/// As caixas de diálogo do programa (23/12/2026, pedido da loja: as do Windows eram ignoradas). A janela de trás
/// escurece, o título diz o que está acontecendo e cada botão diz o que faz ("Não salvar" no lugar de "Não").
/// Não usar MessageBox nem TaskDialog no resto do programa.
/// </summary>
static class Caixa
{
    /// <summary>Só um recado, com "Entendi".</summary>
    public static void Avisar(IWin32Window? dono, Tom tom, string titulo, string? texto = null, string? detalhe = null) =>
        Mostrar(dono, tom, titulo, texto, ["Entendi"], cancelar: null, detalhe: detalhe);

    public static void Erro(IWin32Window? dono, string titulo, Exception ex, string? conselho = null) => Erro(dono, titulo, ex.Message, conselho);

    public static void Erro(IWin32Window? dono, string titulo, string motivo, string? conselho = null) =>
        Avisar(dono, Tom.Erro, titulo, conselho ?? "Tente de novo. Se continuar, mostre esta tela para quem cuida do sistema.", motivo);

    /// <summary>Uma ação ou desistir. <paramref name="perigo"/>: apaga algo (botão vermelho, e o Enter não confirma sozinho).</summary>
    public static bool Confirmar(IWin32Window? dono, string titulo, string? texto, string acao, bool perigo = false, string cancelar = "Cancelar") =>
        Mostrar(dono, perigo ? Tom.Perigo : Tom.Pergunta, titulo, texto, [acao], cancelar) == 0;

    /// <summary>Deu certo, com um próximo passo opcional ("Abrir PDF"). True = quis o próximo passo.</summary>
    public static bool Pronto(IWin32Window? dono, string titulo, string? texto, string proximo, string? detalhe = null) =>
        Mostrar(dono, Tom.Ok, titulo, texto, [proximo], "Fechar", detalhe: detalhe) == 0;

    /// <summary>Salvar antes de sair: true = salvar, false = não salvar, null = desistiu.</summary>
    public static bool? Salvar(IWin32Window? dono, string titulo, string? texto = null) =>
        Mostrar(dono, Tom.Aviso, titulo, texto, ["Salvar", "Não salvar"]) switch { 0 => true, 1 => false, _ => null };

    /// <summary>Caminhos diferentes, cada um num cartão com título e explicação. Devolve a posição, ou -1 se desistiu.</summary>
    public static int Escolher(IWin32Window? dono, string titulo, string? texto, params (string Titulo, string Texto)[] opcoes) =>
        Mostrar(dono, Tom.Pergunta, titulo, texto, [], opcoes: opcoes);

    /// <param name="acoes">A primeira é a principal.</param>
    /// <param name="cancelar">Null = sem botão de desistir (Esc fecha do mesmo jeito).</param>
    /// <param name="detalhe">Lista, passos ou motivo técnico, num quadro que rola.</param>
    /// <param name="marcar">Chave no pé (ex.: "Lembrar a escolha").</param>
    /// <returns>A posição da opção ou da ação escolhida; -1 = desistiu.</returns>
    public static int Mostrar(IWin32Window? dono, Tom tom, string titulo, string? texto, string[] acoes, string? cancelar = "Cancelar",
        (string Titulo, string Texto)[]? opcoes = null, string? detalhe = null, Interruptor? marcar = null)
    {
        var janela = (dono as Control)?.FindForm();
        if (janela is not { Visible: true, IsDisposed: false } || janela.WindowState == FormWindowState.Minimized) janela = null;
        using var caixa = new CaixaForm(tom, titulo, texto, acoes, cancelar, opcoes ?? [], detalhe, marcar, janela);
        using var veu = janela == null ? null : new Veu(janela);
        veu?.Show(janela);
        if (tom is Tom.Erro or Tom.Aviso or Tom.Perigo) SystemSounds.Exclamation.Play();
        caixa.ShowDialog(janela);
        return caixa.Escolha;
    }

    /// <summary>Escurece a janela de trás enquanto a caixa está aberta.</summary>
    private sealed class Veu : Form
    {
        public Veu(Form janela)
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = Color.Black;
            double forca = Tema.Atual.Escuro ? 0.55 : 0.4;
            Transicao entrada = null!;
            entrada = new Transicao(this, 0, () => Opacity = forca * entrada.Valor);
            Opacity = 0;
            Shown += (_, _) => entrada.Ir(1, 180);
            Bounds = janela.RectangleToScreen(janela.ClientRectangle);
        }

        protected override bool ShowWithoutActivation => true;
    }
}

/// <summary>A janela da <see cref="Caixa"/>. As medidas já nascem na escala da tela.</summary>
sealed class CaixaForm : Form
{
    /// <summary>-1 = desistiu.</summary>
    public int Escolha { get; private set; } = -1;

    private readonly string _paraCopiar;

    public CaixaForm(Tom tom, string titulo, string? texto, string[] acoes, string? cancelar, (string Titulo, string Texto)[] opcoes,
        string? detalhe, Interruptor? marcar, Form? janela)
    {
        Text = titulo;
        AccessibleDescription = texto;
        _paraCopiar = string.Join("\r\n\r\n", new[] { titulo, texto, detalhe }.Where(t => !string.IsNullOrWhiteSpace(t))).Replace("\r\n", "\n").Replace("\n", "\r\n");
        FormBorderStyle = FormBorderStyle.None;
        AutoScaleMode = AutoScaleMode.None;
        ShowInTaskbar = janela == null;
        StartPosition = FormStartPosition.Manual;
        KeyPreview = true;
        Font = Tema.Fonte(10.5f);

        int margem = Tema.E(26), largura = Tema.E(opcoes.Length > 0 || detalhe?.Length > 160 ? 540 : 480), util = largura - margem * 2;
        var tela = (janela != null ? Screen.FromControl(janela) : Screen.FromPoint(Cursor.Position)).WorkingArea;

        // Ícone e título lado a lado; o texto embaixo do título.
        var simbolo = new SimboloDaCaixa(tom) { Bounds = new Rectangle(margem, margem, Tema.E(44), Tema.E(44)) };
        Controls.Add(simbolo);
        int xTexto = simbolo.Right + Tema.E(16), lTexto = largura - margem - xTexto;
        var rotulo = Rotulo(titulo, Tema.Fonte(14, FontStyle.Bold), xTexto, margem, lTexto);
        if (rotulo.Height < simbolo.Height && string.IsNullOrWhiteSpace(texto)) rotulo.Top += (simbolo.Height - rotulo.Height) / 2;
        int y = rotulo.Bottom;
        if (!string.IsNullOrWhiteSpace(texto))
        {
            var corpo = Rotulo(texto, Font, xTexto, y + Tema.E(6), lTexto);
            corpo.Tag = "secundario";
            y = corpo.Bottom;
        }
        y = Math.Max(y, simbolo.Bottom) + Tema.E(20);

        var focar = new List<Control>();
        for (int i = 0; i < opcoes.Length; i++)
        {
            int qual = i;
            var cartao = new OpcaoDaCaixa(opcoes[i].Titulo, opcoes[i].Texto, util) { Location = new Point(margem, y) };
            cartao.Click += (_, _) => Escolher(qual);
            Controls.Add(cartao);
            focar.Add(cartao);
            y = cartao.Bottom + Tema.E(10);
        }
        if (opcoes.Length > 0) y += Tema.E(10);

        int pe = Tema.E(44) + margem + (marcar != null ? Tema.E(46) : 0);
        if (!string.IsNullOrWhiteSpace(detalhe))
        {
            var quadro = new Panel { Location = new Point(margem, y), Width = util, AutoScroll = true, Tag = "superficie" };
            int folga = Tema.E(14);
            var conteudo = new Label
            {
                Text = detalhe.Trim(), Font = Tema.Fonte(9.5f), Tag = "secundario", UseMnemonic = false, AutoSize = true,
                MaximumSize = new Size(util - folga * 2 - SystemInformation.VerticalScrollBarWidth, 0), Location = new Point(folga, folga),
            };
            conteudo.Size = conteudo.GetPreferredSize(conteudo.MaximumSize);
            quadro.Controls.Add(conteudo);
            quadro.AutoScrollMargin = new Size(0, folga);
            quadro.Height = Math.Min(conteudo.Height + folga * 2, Math.Max(Tema.E(90), Math.Min(Tema.E(300), tela.Height - y - pe - Tema.E(60))));
            Controls.Add(quadro);
            y = quadro.Bottom + Tema.E(20);
        }
        if (marcar != null)
        {
            marcar.Font = Tema.Fonte(10);
            marcar.Height = Tema.E(34);
            marcar.Location = new Point(margem, y);
            Controls.Add(marcar);
            y = marcar.Bottom + Tema.E(12);
        }

        // Botões à direita: a ação principal na ponta, desistir por último.
        bool perigo = tom == Tom.Perigo;
        int x = largura - margem, altura = Tema.E(44);
        Botao Novo(string nome, EstiloBotao estilo, int resultado)
        {
            var b = new Botao { Text = nome, Estilo = estilo, Font = Tema.Fonte(10.5f, estilo is EstiloBotao.Primario or EstiloBotao.Perigo ? FontStyle.Bold : FontStyle.Regular), AccessibleName = nome };
            b.Size = new Size(Math.Max(Tema.E(110), TextRenderer.MeasureText(nome, b.Font).Width + Tema.E(40)), altura);
            x -= b.Width;
            b.Location = new Point(x, y);
            x -= Tema.E(10);
            b.Click += (_, _) => Escolher(resultado);
            Controls.Add(b);
            return b;
        }
        for (int i = 0; i < acoes.Length; i++)
            focar.Add(Novo(acoes[i], i > 0 ? EstiloBotao.Secundario : perigo ? EstiloBotao.Perigo : EstiloBotao.Primario, opcoes.Length + i));
        Botao? desistir = cancelar == null ? null : Novo(cancelar, opcoes.Length > 0 || acoes.Length > 1 ? EstiloBotao.Fantasma : EstiloBotao.Secundario, -1);
        if (desistir != null) focar.Add(desistir);
        y += altura + margem;

        ClientSize = new Size(largura, Math.Min(y, tela.Height));
        var centro = janela?.RectangleToScreen(janela.ClientRectangle) ?? tela;
        Location = new Point(
            Math.Clamp(centro.X + (centro.Width - Width) / 2, tela.X, Math.Max(tela.X, tela.Right - Width)),
            Math.Clamp(centro.Y + (centro.Height - Height) / 2, tela.Y, Math.Max(tela.Y, tela.Bottom - Height)));
        Tema.Aplicar(this);
        BackColor = Tema.Atual.Superficie;
        foreach (var p in Controls.OfType<Panel>()) p.BackColor = Tema.Atual.Fundo;

        for (int i = 0; i < focar.Count; i++) focar[i].TabIndex = i;
        // Apagar algo: o Enter cai no "Cancelar", para ninguém confirmar sem ler.
        // Entra subindo um pouco, enquanto aparece.
        var lugar = Location;
        Transicao entrada = null!;
        entrada = new Transicao(this, 0, () => { Opacity = entrada.Valor; Top = lugar.Y + (int)(Tema.E(14) * (1 - entrada.Valor)); });
        if (Animacao.Ligada) { Opacity = 0; Top += Tema.E(14); }
        Shown += (_, _) => { entrada.Ir(1, 180); Activate(); (perigo && desistir != null ? desistir : focar.FirstOrDefault())?.Focus(); };
    }

    private Label Rotulo(string texto, Font fonte, int x, int y, int largura)
    {
        var l = new Label { Text = texto, Font = fonte, UseMnemonic = false, AutoSize = true, MaximumSize = new Size(largura, 0), Location = new Point(x, y) };
        l.Size = l.GetPreferredSize(l.MaximumSize);
        Controls.Add(l);
        return l;
    }

    private void Escolher(int qual)
    {
        Escolha = qual;
        DialogResult = qual < 0 ? DialogResult.Cancel : DialogResult.OK;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape) { e.Handled = true; Escolher(-1); }
        else if (e.KeyData == (Keys.Control | Keys.C))
        {
            e.Handled = true;
            try { Clipboard.SetText(_paraCopiar); } catch (ExternalException) { /* área de transferência ocupada */ }
        }
        base.OnKeyDown(e);
    }

    private static bool Windows11 => Environment.OSVersion.Version.Build >= 22000;

    protected override CreateParams CreateParams
    {
        get
        {
            var p = base.CreateParams;
            p.ClassStyle |= 0x20000; // sombra
            return p;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (!Windows11) return;
        int redondo = 2, borda = ColorTranslator.ToWin32(Tema.Atual.Borda);
        _ = DwmSetWindowAttribute(Handle, 33, ref redondo, sizeof(int));
        _ = DwmSetWindowAttribute(Handle, 34, ref borda, sizeof(int));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (Windows11) return; // o próprio Windows desenha a borda, com os cantos redondos
        using var pen = new Pen(Tema.Atual.Borda);
        e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }

    /// <summary>Dá para arrastar a caixa pelo fundo.</summary>
    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg == 0x84 && m.Result == 1) m.Result = 2;
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr janela, int atributo, ref int valor, int tamanho);
}

/// <summary>O círculo colorido da caixa: a cor e o sinal dizem o tipo do recado.</summary>
sealed class SimboloDaCaixa : Control
{
    private readonly Tom _tom;

    public SimboloDaCaixa(Tom tom)
    {
        _tom = tom;
        TabStop = false;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        SetStyle(ControlStyles.Selectable, false);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var p = Tema.Atual;
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? p.Superficie);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var cor = _tom switch
        {
            Tom.Ok => p.Escuro ? Color.FromArgb(0x2B, 0xD0, 0x96) : Color.FromArgb(0x00, 0x8A, 0x5E),
            Tom.Aviso => p.Escuro ? Color.FromArgb(0xFF, 0xC4, 0x2E) : Color.FromArgb(0xB4, 0x6A, 0x00),
            Tom.Erro or Tom.Perigo => p.Perigo,
            _ => p.TextoDestaque,
        };
        using (var fundo = new SolidBrush(Tema.Misturar(p.Superficie, cor, p.Escuro ? 0.2f : 0.13f))) g.FillEllipse(fundo, 0, 0, Width - 1, Height - 1);
        string desenho = _tom switch { Tom.Ok => "✔", Tom.Info => "ℹ", Tom.Pergunta => "?", _ => "!" };
        float lado = Width * 0.54f;
        Icones.Desenhar(g, desenho, new RectangleF((Width - lado) / 2, (Height - lado) / 2, lado, lado), cor, 2.2f);
    }
}

/// <summary>Uma escolha da caixa: cartão clicável com título, explicação e seta.</summary>
sealed class OpcaoDaCaixa : Button
{
    private bool _sobre;
    private readonly string _titulo, _texto;
    private static Font FonteTitulo => Tema.Fonte(11, FontStyle.Bold);
    private static Font FonteTexto => Tema.Fonte(9.5f);
    private const TextFormatFlags Formato = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;

    public OpcaoDaCaixa(string titulo, string texto, int largura)
    {
        (_titulo, _texto) = (titulo, texto);
        AccessibleName = titulo;
        AccessibleDescription = texto;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Cursor = Cursors.Hand;
        int l = largura - Tema.E(16 + 44);
        Size = new Size(largura, Tema.E(28) + Alto(titulo, FonteTitulo, l) + Tema.E(3) + Alto(texto, FonteTexto, l));
    }

    private static int Alto(string texto, Font fonte, int largura) =>
        TextRenderer.MeasureText(texto, fonte, new Size(largura, int.MaxValue), Formato).Height;

    protected override void OnMouseEnter(EventArgs e) { _sobre = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _sobre = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var p = Tema.Atual;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? p.Superficie);
        var r = new RectangleF(1, 1, Width - 2.5f, Height - 2.5f);
        Tema.DesenharBloco(g, r, Tema.RaioCartao, _sobre ? p.SuperficieHover : p.CartaoInterno, Focused ? p.Foco : _sobre ? p.ContornoHover : p.Borda, Focused ? 2 : 1);
        int x = Tema.E(16), l = Width - Tema.E(16 + 44), y = Tema.E(14), alto = Alto(_titulo, FonteTitulo, l);
        TextRenderer.DrawText(g, _titulo, FonteTitulo, new Rectangle(x, y, l, alto), p.Texto, Formato);
        TextRenderer.DrawText(g, _texto, FonteTexto, new Rectangle(x, y + alto + Tema.E(3), l, Height), p.TextoSecundario, Formato);
        float s = Tema.E(18);
        Icones.Desenhar(g, "▸", new RectangleF(Width - Tema.E(14) - s, (Height - s) / 2, s, s), _sobre || Focused ? p.TextoDestaque : p.TextoSecundario, 2.2f);
    }
}
