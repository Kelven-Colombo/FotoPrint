using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace FotoPrint.App;

/// <summary>Cores do padrão visual (grafite quase preto no escuro, branco neutro no claro). A cor de cada trabalho entra por cima em Areas.cs.</summary>
sealed record Paleta(
    bool Escuro,
    Color Fundo,
    Color Barra,             // cabeçalho e rodapé
    Color Superficie,        // cartões
    Color CartaoInterno,     // cartão dentro de cartão, botão neutro
    Color SuperficieHover,   // sob o mouse (fundo)
    Color ContornoHover,     // sob o mouse (contorno, como no Canva)
    Color Borda,             // campos
    Color BordaCartao,       // contorno de cartões e botões
    Color Texto,
    Color TextoSecundario,
    Color Desligado,
    Color Entrada,
    Color Destaque,          // marca: marcações sobre o papel branco, miniaturas
    Color Principal,         // botão principal: topo do degradê...
    Color PrincipalBase,     // ...e base
    Color DestaqueTexto,     // texto sobre a marca
    Color MiniPeca,          // peças na miniatura dos cards (não escolhidos)
    Color MiniPecaLigada,
    Color TextoDestaque,     // informação em destaque (texto sobre cartão)
    Color Foco,
    Color LigadoBorda,       // o que está escolhido
    Color LigadoFundo,
    Color LigadoTexto,
    Color ChaveLigada,
    Color ChaveBola,         // bolinha da chave ligada
    Color TrilhoDesligado,
    Color FundoPreview,
    Color AvisoFundo,
    Color AvisoTexto,
    Color Perigo,
    Color Ok,
    Color Luz);              // filete de luz no alto dos cartões e botões

/// <summary>
/// Cores claro/escuro. Os controles desenhados por nós leem <see cref="Atual"/> ao pintar;
/// os controles padrão recebem as cores em <see cref="Aplicar"/>.
/// Papéis via Tag: "superficie" (cartão), "superficie-baixo" (cartão colado em um cabeçalho),
/// "barra" (faixa de ponta a ponta), "secundario", "aviso", "perigo", "ok".
/// </summary>
static partial class Tema
{
    public static readonly Paleta Claro = new(
        Escuro: false,
        Fundo: Cor(0xF5F6F8),
        Barra: Cor(0xFFFFFF),
        Superficie: Cor(0xFFFFFF),
        CartaoInterno: Cor(0xFFFFFF),
        SuperficieHover: Cor(0xE3E8F0),
        ContornoHover: Color.FromArgb(210, 0x5B, 0x86, 0xE5),
        Borda: Cor(0xD5DAE2),
        BordaCartao: Cor(0xE1E5EB),
        Texto: Cor(0x14171D),
        TextoSecundario: Cor(0x4B5565),
        Desligado: Cor(0x98A1B0),
        Entrada: Cor(0xFFFFFF),
        Destaque: Cor(0x3668D6),
        Principal: Cor(0x3668D6),
        PrincipalBase: Cor(0x2753B8),
        DestaqueTexto: Color.White,
        MiniPeca: Cor(0xB4BCC9),
        MiniPecaLigada: Cor(0x6E97EA),
        TextoDestaque: Cor(0x2753B8),
        Foco: Cor(0x5B86E5),
        LigadoBorda: Cor(0x8FB0F5),
        LigadoFundo: Cor(0xEFF4FF),
        LigadoTexto: Cor(0x1A3373),
        ChaveLigada: Cor(0x3668D6),
        ChaveBola: Color.White,
        TrilhoDesligado: Cor(0x939EB4),
        FundoPreview: Cor(0xE9ECF0),
        AvisoFundo: Cor(0xFEF3C6),
        AvisoTexto: Cor(0x7B3306),
        Perigo: Cor(0xC10007),
        Ok: Cor(0x006045),
        Luz: Color.FromArgb(230, 255, 255, 255));

    public static readonly Paleta Escuro = new(
        Escuro: true,
        Fundo: Cor(0x0B0E13),
        Barra: Cor(0x0B0E13),
        Superficie: Cor(0x141921),
        CartaoInterno: Cor(0x1E2530),
        SuperficieHover: Cor(0x2F3846),
        ContornoHover: Color.FromArgb(190, 0x4C, 0xC9, 0xF0),
        Borda: Cor(0x353F4E),
        BordaCartao: Color.FromArgb(26, 255, 255, 255),
        Texto: Cor(0xEDF0F4),
        TextoSecundario: Cor(0xA9B2C0),
        Desligado: Cor(0x6E798A),
        Entrada: Cor(0x0E1218),
        Destaque: Cor(0x3668D6),
        Principal: Cor(0x3668D6),
        PrincipalBase: Cor(0x2753B8),
        DestaqueTexto: Color.White,
        MiniPeca: Cor(0xA3ADBB),
        MiniPecaLigada: Cor(0x35A9CF),
        TextoDestaque: Cor(0x4CC9F0),
        Foco: Cor(0x4CC9F0),
        LigadoBorda: Cor(0x2B7B94),
        LigadoFundo: Cor(0x12262E),
        LigadoTexto: Cor(0xFFFFFF),
        ChaveLigada: Cor(0x4CC9F0),
        ChaveBola: Cor(0x0D1836),
        TrilhoDesligado: Cor(0x3A4351),
        FundoPreview: Cor(0x10141A),
        AvisoFundo: Cor(0x3A3320),
        AvisoTexto: Cor(0xFEE685),
        Perigo: Cor(0xFF6467),
        Ok: Cor(0xA4F4CF),
        Luz: Color.FromArgb(15, 255, 255, 255));

    /// <summary>Faixa escura fixa nos dois temas (aviso da tela cheia).</summary>
    public static readonly Color FaixaEscura = Cor(0x1E2530);

    public static Paleta Atual { get; private set; } = Claro;

    public static void Definir(bool escuro)
    {
        Atual = Montar(escuro);
        if (ToolStripManager.Renderer is not RenderizadorMenu) ToolStripManager.Renderer = new RenderizadorMenu();
    }

    // ---------------- Escala da tela (100%, 125%, 150%...) ----------------

    private static float _esc;

    /// <summary>1 = 100%, 1,25 = 125%... As medidas no código são pensadas em 100%.</summary>
    public static float Esc
    {
        get
        {
            if (_esc == 0) using (var g = Graphics.FromHwnd(IntPtr.Zero)) _esc = g.DpiX / 96f;
            return _esc;
        }
    }

    public static int E(int px) => (int)Math.Round(px * Esc);
    public static float E(float px) => px * Esc;
    public static Padding E(Padding p) => new(E(p.Left), E(p.Top), E(p.Right), E(p.Bottom));

    /// <summary>
    /// Aumenta a janela montada em medidas de 100% para a escala da tela (senão a letra cresce e o resto não).
    /// Chamar no fim da montagem, ANTES de <see cref="Aplicar"/>. O que nasce depois já usa <see cref="E(int)"/>.
    /// </summary>
    public static void Escalar(Form f)
    {
        if (Math.Abs(Esc - 1) > 0.01f) f.Scale(new SizeF(Esc, Esc));
        // Em tela pequena com escala grande a janela não pode passar da tela.
        var area = Screen.FromPoint(Cursor.Position).WorkingArea;
        f.MinimumSize = new Size(Math.Min(f.MinimumSize.Width, area.Width), Math.Min(f.MinimumSize.Height, area.Height));
        if (!f.AutoSize) f.Size = new Size(Math.Min(f.Width, area.Width), Math.Min(f.Height, area.Height));
    }

    /// <summary>True se o Windows estiver com o modo escuro para aplicativos.</summary>
    public static bool WindowsEstaEscuro()
    {
        try
        {
            var v = Registry.GetValue(
                @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                "AppsUseLightTheme", 1);
            return v is int i && i == 0;
        }
        catch { return false; }
    }

    private static readonly Dictionary<(float, FontStyle), Font> _fontes = [];

    /// <summary>Fonte Segoe UI. Cada tamanho/estilo é criado uma vez só e reaproveitado (não descartar).</summary>
    public static Font Fonte(float tamanho, FontStyle estilo = FontStyle.Regular)
    {
        if (!_fontes.TryGetValue((tamanho, estilo), out var f))
            _fontes[(tamanho, estilo)] = f = new Font("Segoe UI", tamanho, estilo);
        return f;
    }

    private static Icon? _icone;
    private static bool _iconeLido;

    /// <summary>Ícone do programa (o mesmo do .exe), usado em todas as janelas.</summary>
    public static Icon? Icone
    {
        get
        {
            if (!_iconeLido)
            {
                _iconeLido = true;
                try { _icone = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { _icone = null; }
            }
            return _icone;
        }
    }

    /// <summary>Aplica as cores atuais no controle e em todos os filhos.</summary>
    public static void Aplicar(Control raiz)
    {
        AplicarEm(raiz);
        foreach (Control filho in raiz.Controls)
            Aplicar(filho);
    }

    private static void AplicarEm(Control c)
    {
        var p = Atual;
        var papel = c.Tag as string;
        switch (c)
        {
            case Form f:
                f.BackColor = p.Fundo;
                f.ForeColor = p.Texto;
                if (Icone != null) f.Icon = Icone;
                BarraDeTitulo(f);
                break;
            case TextBox t:
                t.BackColor = p.Entrada;
                t.ForeColor = p.Texto;
                Campos.Vestir(t);
                break;
            case NumericUpDown n:
                n.BackColor = p.Entrada;
                n.ForeColor = p.Texto;
                Campos.Vestir(n);
                break;
            case ComboBox cb:
                cb.BackColor = p.Entrada;
                cb.ForeColor = p.Texto;
                cb.FlatStyle = FlatStyle.Flat;
                Campos.Vestir(cb);
                TemaNativo(cb, "DarkMode_CFD", "CFD");
                break;
            case ListBox lb:
                lb.BackColor = p.Superficie;
                lb.ForeColor = p.Texto;
                TemaNativo(lb, "DarkMode_Explorer", "Explorer");
                break;
            case Label l:
                l.ForeColor = papel switch
                {
                    "secundario" => p.TextoSecundario,
                    "aviso" => p.AvisoTexto,
                    "perigo" => p.Perigo,
                    "ok" => p.Ok,
                    _ => p.Texto,
                };
                if (papel == "aviso") l.BackColor = p.AvisoFundo;
                break;
        }

        if (papel is "superficie" or "superficie-baixo" or "barra")
        {
            c.BackColor = papel == "barra" ? p.Barra : p.Superficie;
            if (papel != "barra" && c is (Panel or UserControl) and not BarraFlutuante) ContornoEmPainel(c);
        }
        if (c is ScrollableControl { AutoScroll: true }) TemaNativo(c, "DarkMode_Explorer", "Explorer");
        c.Invalidate();
    }

    /// <summary>Barras de rolagem e listas nativas no tema certo (Windows 10/11).</summary>
    private static void TemaNativo(Control c, string escuro, string claro)
    {
        if (c.IsHandleCreated)
            _ = SetWindowTheme(c.Handle, Atual.Escuro ? escuro : claro, null);
        else
            c.HandleCreated += (_, _) => SetWindowTheme(c.Handle, Atual.Escuro ? escuro : claro, null);
    }

    private static void BarraDeTitulo(Form f)
    {
        void Aplicar()
        {
            int valor = Atual.Escuro ? 1 : 0;
            try { _ = DwmSetWindowAttribute(f.Handle, 20 /* DWMWA_USE_IMMERSIVE_DARK_MODE */, ref valor, sizeof(int)); }
            catch { /* Windows antigo: ignora */ }
            try
            {
                // Windows 11: barra de título na cor da janela.
                int cor = ColorTranslator.ToWin32(Atual.Barra);
                _ = DwmSetWindowAttribute(f.Handle, 35 /* DWMWA_CAPTION_COLOR */, ref cor, sizeof(int));
            }
            catch { /* Windows 10: ignora */ }
        }
        if (f.IsHandleCreated) Aplicar();
        else f.HandleCreated += (_, _) => Aplicar();
    }

    // ---------------- Blocos: borda de 1 px e filete de luz no alto ----------------

    public static float RaioCartao => E(14f);

    /// <summary>Canto de botões: 14 nos normais, 10 nos pequenos.</summary>
    public static float RaioBotao(int altura) => altura >= E(36) ? E(12f) : E(10f);

    public static Color Misturar(Color a, Color b, float t) => Color.FromArgb(
        (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));

    public static Color MisturarComAlfa(Color a, Color b, float t) => Color.FromArgb((int)(a.A + (b.A - a.A) * t), Misturar(a, b, t));

    /// <summary>Bloco arredondado (botão, card): face, contorno fino e filete de luz. <paramref name="faceBase"/> = degradê vertical.</summary>
    public static void DesenharBloco(Graphics g, RectangleF r, float raio, Color face, Color borda, float larguraBorda = 1,
        Color? faceBase = null, Color? luz = null)
    {
        using var path = Arredondado(r, raio);
        using (Brush b = faceBase is Color fim
            ? new LinearGradientBrush(RectangleF.Inflate(r, 1, 1), face, fim, LinearGradientMode.Vertical)
            : new SolidBrush(face))
            g.FillPath(b, path);
        if (r.Width > raio * 2 + 2)
            using (var pen = new Pen(luz ?? Atual.Luz, 1))
                g.DrawLine(pen, r.X + raio, r.Y + 1, r.Right - raio, r.Y + 1);
        if (borda.A > 0) using (var pen = new Pen(borda, larguraBorda)) g.DrawPath(pen, path);
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Control, object> _comContorno = new();

    /// <summary>Painéis "superficie" viram cartões: cantos arredondados e contorno de 1 px.</summary>
    private static void ContornoEmPainel(Control c)
    {
        if (c is Form || _comContorno.TryGetValue(c, out _)) return;
        _comContorno.Add(c, true);
        c.Resize += (_, _) => c.Invalidate();
        c.Paint += (_, e) => PintarContorno(e.Graphics, c, emCima: c.Tag as string != "superficie-baixo", embaixo: true);
    }

    /// <summary>Recorta os cantos (na cor de fora) e desenha o contorno. Sem um dos lados, o cartão continua no vizinho.</summary>
    public static void PintarContorno(Graphics g, Control c, bool emCima, bool embaixo)
    {
        var antes = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        // Sem um dos lados, a forma passa da beirada (e fica reta ali).
        float topo = emCima ? 0.5f : -30, fim = embaixo ? c.Height - 1f : c.Height + 30;
        using var path = Arredondado(new RectangleF(0.5f, topo, c.Width - 1.5f, fim - topo), RaioCartao);
        using (var fora = new GraphicsPath())
        {
            fora.AddRectangle(new RectangleF(-1, -31, c.Width + 2, c.Height + 62));
            fora.AddPath(path, false);
            using var b = new SolidBrush(c.Parent?.BackColor ?? Atual.Fundo);
            g.FillPath(b, fora);
        }
        using (var pen = new Pen(Atual.BordaCartao)) g.DrawPath(pen, path);
        g.SmoothingMode = antes;
    }

    public static GraphicsPath Arredondado(RectangleF r, float raio)
    {
        var path = new GraphicsPath();
        float d = Math.Min(raio * 2, Math.Min(r.Width, r.Height));
        if (d <= 0) { path.AddRectangle(r); return path; }
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    private static Color Cor(int rgb) => Color.FromArgb(255, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255);

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    private static extern int SetWindowTheme(IntPtr hWnd, string pszSubAppName, string? pszSubIdList);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);
}
