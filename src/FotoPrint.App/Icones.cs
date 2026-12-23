using System.Drawing.Drawing2D;
using System.Globalization;

namespace FotoPrint.App;

/// <summary>
/// Ícones de traço (grade 24, traço 1,8, pontas redondas), desenhados na cor do texto.
/// Os textos dos botões e menus continuam com o símbolo na frente ("🖨  Imprimir"): quem desenha troca o símbolo
/// pelo ícone (<see cref="Separar"/>).
/// </summary>
static class Icones
{
    // Comandos: M x y (move), L x y (linha), Z (fecha), C (curva, 6 números), A cx cy r inicio varredura (arco),
    // O cx cy r (círculo), R x y w h raio (retângulo).
    private static readonly Dictionary<string, string> _desenhos = new()
    {
        ["📁"] = "M 3 18 L 3 6 L 9 6 L 11.5 9 L 21 9 L 21 18 L 19.5 19.5 L 4.5 19.5 Z",
        ["📂"] = "M 3 19 L 3 5.5 L 9 5.5 L 11 8 L 19 8 L 19 11 M 3 19 L 6 11 L 22 11 L 19 19 Z",
        ["☰"] = "M 4 6 L 20 6 M 4 12 L 20 12 M 4 18 L 20 18",
        ["⚙"] = "M 3 8 L 12 8 M 18 8 L 21 8 O 15 8 2.6 M 3 16 L 6 16 M 12 16 L 21 16 O 9 16 2.6",
        ["⛶"] = "M 4 9 L 4 4 L 9 4 M 15 4 L 20 4 L 20 9 M 20 15 L 20 20 L 15 20 M 9 20 L 4 20 L 4 15",
        ["☀"] = "O 12 12 4 M 12 2.5 L 12 4.5 M 12 19.5 L 12 21.5 M 2.5 12 L 4.5 12 M 19.5 12 L 21.5 12 M 5.3 5.3 L 6.7 6.7 M 17.3 17.3 L 18.7 18.7 M 5.3 18.7 L 6.7 17.3 M 17.3 6.7 L 18.7 5.3",
        ["🌙"] = "M 20.5 14.5 C 14 16.5 7.5 10 9.5 3.5 C 5 5 2.5 9.5 3.6 14 C 4.8 18.9 9.6 21.8 14.5 20.4 C 17.3 19.6 19.5 17.4 20.5 14.5 Z",
        ["🖨"] = "M 7 8.5 L 7 3.5 L 17 3.5 L 17 8.5 M 7 17 L 4 17 L 4 8.5 L 20 8.5 L 20 17 L 17 17 M 7 13.5 L 17 13.5 L 17 20.5 L 7 20.5 Z",
        ["🔍"] = "O 10.5 10.5 6.5 M 15.5 15.5 L 20.5 20.5",
        ["+"] = "M 12 5 L 12 19 M 5 12 L 19 12",
        ["−"] = "M 5 12 L 19 12",
        ["✕"] = "M 6 6 L 18 18 M 18 6 L 6 18",
        ["✔"] = "M 5 12.5 L 10 17.5 L 19.5 7",
        ["⟳"] = "A 12 12 8 -20 -290 M 20.5 4 L 20.5 9.5 L 15 9.5",
        ["↻"] = "A 12 12 8 -20 -290 M 20.5 4 L 20.5 9.5 L 15 9.5",
        ["↺"] = "A 12 12 8 200 290 M 3.5 4 L 3.5 9.5 L 9 9.5",
        ["↶"] = "M 8 4 L 3.5 8.5 L 8 13 M 3.5 8.5 L 14 8.5 A 14 14 5.5 -90 180 M 14 19.5 L 9 19.5",
        ["↷"] = "M 16 4 L 20.5 8.5 L 16 13 M 20.5 8.5 L 10 8.5 A 10 14 5.5 -90 -180 M 10 19.5 L 15 19.5",
        ["🔒"] = "R 5 10.5 14 10 2.5 M 8 10.5 L 8 7.5 A 12 7.5 4 180 180 M 16 7.5 L 16 10.5",
        ["🔓"] = "R 5 10.5 14 10 2.5 M 8 10.5 L 8 7 A 12 7 4 180 150",
        ["◀"] = "M 14.5 5.5 L 8 12 L 14.5 18.5",
        ["▶"] = "M 9.5 5.5 L 16 12 L 9.5 18.5",
        ["«"] = "M 11.5 6 L 5.5 12 L 11.5 18 M 18.5 6 L 12.5 12 L 18.5 18",
        ["»"] = "M 5.5 6 L 11.5 12 L 5.5 18 M 12.5 6 L 18.5 12 L 12.5 18",
        ["▾"] = "M 6 9.5 L 12 15.5 L 18 9.5",
        ["▸"] = "M 9.5 6 L 15.5 12 L 9.5 18",
        ["⤢"] = "M 14 4 L 20 4 L 20 10 M 20 4 L 14 10 M 10 20 L 4 20 L 4 14 M 4 20 L 10 14",
        ["⇄"] = "M 16 3.5 L 20 7.5 L 16 11.5 M 20 7.5 L 4 7.5 M 8 12.5 L 4 16.5 L 8 20.5 M 4 16.5 L 20 16.5",
        ["💾"] = "M 4 4 L 16 4 L 20 8 L 20 20 L 4 20 Z M 8 4 L 8 9 L 15 9 L 15 4 M 8 20 L 8 14 L 16 14 L 16 20",
        ["🎯"] = "O 12 12 8 O 12 12 3.5 M 12 1.5 L 12 5 M 12 19 L 12 22.5 M 1.5 12 L 5 12 M 19 12 L 22.5 12",
        ["⌖"] = "O 12 12 5.5 M 12 2.5 L 12 9 M 12 15 L 12 21.5 M 2.5 12 L 9 12 M 15 12 L 21.5 12",
        ["📷"] = "M 3.5 7.5 L 7.5 7.5 L 9.5 4.5 L 14.5 4.5 L 16.5 7.5 L 20.5 7.5 L 20.5 19 L 3.5 19 Z O 12 13 3.6",
        ["🖼"] = "R 3.5 4.5 17 15 2.5 O 8.5 9.5 1.6 M 4 17.5 L 9.5 12.5 L 13 16 L 16 13 L 20 17",
        ["▭"] = "R 3.5 6.5 17 11 2",
        ["▢"] = "R 4 4 16 16 6",
        ["◯"] = "O 12 12 8.5",
        ["🗋"] = "M 6 3 L 14 3 L 19 8 L 19 21 L 6 21 Z M 14 3 L 14 8 L 19 8",
        ["📄"] = "M 6 3 L 14 3 L 19 8 L 19 21 L 6 21 Z M 14 3 L 14 8 L 19 8 M 9 13 L 16 13 M 9 17 L 14 17",
        ["🗗"] = "R 3.5 8 12.5 12.5 2 M 8 8 L 8 3.5 L 20.5 3.5 L 20.5 16 L 16 16",
        ["✂"] = "O 7 17.5 2.8 O 17 17.5 2.8 M 8.8 15.3 L 17.5 4 M 15.2 15.3 L 6.5 4",
        ["⧉"] = "R 8.5 8.5 12 12 2.5 M 5 15.5 L 3.5 15.5 L 3.5 3.5 L 15.5 3.5 L 15.5 5",
        ["⎘"] = "R 8.5 8.5 12 12 2.5 M 5 15.5 L 3.5 15.5 L 3.5 3.5 L 15.5 3.5 L 15.5 5",
        ["📋"] = "R 5 4.5 14 16.5 2.5 R 8.5 2.5 7 4 1.5",
        ["↑"] = "M 12 19 L 12 5 M 6 11 L 12 5 L 18 11",
        ["↓"] = "M 12 5 L 12 19 M 6 13 L 12 19 L 18 13",
        ["⇈"] = "M 5 4 L 19 4 M 12 20 L 12 8.5 M 6.5 14 L 12 8.5 L 17.5 14",
        ["⇊"] = "M 5 20 L 19 20 M 12 4 L 12 15.5 M 6.5 10 L 12 15.5 L 17.5 10",
        ["⇤"] = "M 4 4 L 4 20 M 8 7.5 L 19 7.5 M 8 12 L 15 12 M 8 16.5 L 19 16.5",
        ["⇥"] = "M 20 4 L 20 20 M 5 7.5 L 16 7.5 M 9 12 L 16 12 M 5 16.5 L 16 16.5",
        ["⤒"] = "M 4 4 L 20 4 M 7.5 8 L 7.5 19 M 12 8 L 12 15 M 16.5 8 L 16.5 19",
        ["⤓"] = "M 4 20 L 20 20 M 7.5 5 L 7.5 16 M 12 9 L 12 16 M 16.5 5 L 16.5 16",
        ["↔"] = "M 12 3 L 12 21 M 5 8 L 19 8 L 19 16 L 5 16 Z",
        ["↕"] = "M 3 12 L 21 12 M 8 5 L 16 5 L 16 19 L 8 19 Z",
        ["⋯"] = "M 3.5 4 L 3.5 20 M 20.5 4 L 20.5 20 R 9 7 6 10 1.5",
        ["⋮"] = "M 4 3.5 L 20 3.5 M 4 20.5 L 20 20.5 R 7 9 10 6 1.5",
        // Menus no estilo do Canva (08/12/2026)
        ["🗑"] = "M 4 6.5 L 20 6.5 M 9.5 6.5 L 9.5 4 L 14.5 4 L 14.5 6.5 M 6 6.5 L 7 20 L 17 20 L 18 6.5 M 10 10.5 L 10 16 M 14 10.5 L 14 16",
        ["⇋"] = "M 12 3 L 12 21 M 9 7 L 4 17 L 9 17 Z M 15 7 L 20 17 L 15 17 Z",
        ["⇅"] = "M 3 12 L 21 12 M 7 9 L 17 4 L 17 9 Z M 7 15 L 17 20 L 17 15 Z",
        ["➜"] = "M 4 12 L 19 12 M 13 6 L 19 12 L 13 18",
        ["🗂"] = "M 12 4 L 21 8.5 L 12 13 L 3 8.5 Z M 3 12.5 L 12 17 L 21 12.5 M 3 16.5 L 12 21 L 21 16.5",
        ["▣"] = "R 3.5 3.5 17 17 2.5 R 7 7 5.5 5.5 1 R 11.5 11.5 5.5 5.5 1",
        ["◫"] = "R 3 3 8.5 8.5 1.5 R 12.5 12.5 8.5 8.5 1.5",
        ["⊟"] = "M 4 3.5 L 4 20.5 M 8 6.5 L 19 6.5 L 19 10.5 L 8 10.5 Z M 8 13.5 L 14 13.5 L 14 17.5 L 8 17.5 Z",
        ["⭳"] = "M 12 3.5 L 12 15 M 7 10 L 12 15 L 17 10 M 4 15.5 L 4 19 Q 4 20.5 5.5 20.5 L 18.5 20.5 Q 20 20.5 20 19 L 20 15.5",
        ["⬚"] = "M 6 2.5 L 6 18 L 21.5 18 M 2.5 6 L 18 6 L 18 21.5",
        ["📐"] = "R 4 4 16 16 2 M 4 9.5 L 20 9.5 M 9.5 9.5 L 9.5 20",
        ["⠿"] = "O 9 6 1 O 15 6 1 O 9 12 1 O 15 12 1 O 9 18 1 O 15 18 1",
        ["◧"] = "R 4 4 16 16 2.5 M 12 4 L 12 20",
        ["▦"] = "R 3 5 7.5 14 1.5 R 13.5 5 7.5 14 1.5",
        ["…"] = "O 5 12 1.4 O 12 12 1.4 O 19 12 1.4",
        // Linhas de corte (marcas de refile em volta de uma foto) — 11/12/2026
        // Conta-gotas: bulbo em cima à direita, tubo descendo para a esquerda.
        ["💧"] = "M 14 5 L 19 10 M 15.5 3.5 C 17 2 19 2 20.5 3.5 C 22 5 22 7 20.5 8.5 L 18 11 L 13 6 Z M 16.5 9.5 L 7 19 L 4 20 L 5 17 L 14.5 7.5",
        // Molduras: quadro com uma forma dentro.
        // Pincel ("copiar estilo"): cabo inclinado e cerdas embaixo à esquerda.
        // Sinais das caixas de diálogo.
        ["!"] = "M 12 4.5 L 12 13.5 M 12 18.7 L 12 18.8",
        ["?"] = "M 8 8.5 C 8 3.5 16 3.5 16 8.5 C 16 11.5 12 11.5 12 14.8 M 12 19.2 L 12 19.3",
        ["ℹ"] = "M 12 10.5 L 12 19 M 12 5.6 L 12 5.7",
        ["✎"] = "M 4 20 L 5 15.5 L 16 4.5 L 19.5 8 L 8.5 19 Z M 13.5 7 L 17 10.5",
        ["🖌"] = "M 20.5 3.5 L 11 13 M 11 13 L 13.5 15.5 M 9 12 L 14.5 17.5 M 9 12 C 6 12 4.5 14 4.5 16.5 C 4.5 18.5 3.5 19.5 2.5 20.5 C 6.5 21 9.5 20.5 12 18.5 L 14.5 17.5",
        ["🏠"] = "M 3.5 11 L 12 3.5 L 20.5 11 M 5.5 9.5 L 5.5 20 L 18.5 20 L 18.5 9.5 M 10 20 L 10 14.5 L 14 14.5 L 14 20",
        ["🕘"] = "O 12 12 8.5 M 12 7 L 12 12 L 15.5 14.5",
        ["⊞"] = "R 3.5 3.5 17 17 2 M 12 3.5 L 12 20.5 M 3.5 12 L 20.5 12",
        ["✦"] = "M 12 3 C 12.8 8.5 15.5 11.2 21 12 C 15.5 12.8 12.8 15.5 12 21 C 11.2 15.5 8.5 12.8 3 12 C 8.5 11.2 11.2 8.5 12 3 Z",
        ["◙"] = "R 3 3 18 18 3 O 12 12 5",
        ["⌗"] = "R 7 7 10 10 1 M 7 2.5 L 7 5 M 17 2.5 L 17 5 M 7 19 L 7 21.5 M 17 19 L 17 21.5 M 2.5 7 L 5 7 M 2.5 17 L 5 17 M 19 7 L 21.5 7 M 19 17 L 21.5 17",
    };

    /// <summary>"🖨  Imprimir" → ("🖨", "Imprimir", sem seta). "Alinhar  ▾" → (null, "Alinhar", com seta).</summary>
    public static (string? Icone, string Texto, bool Seta) Separar(string texto)
    {
        string t = texto.Trim();
        bool seta = t.Length > 1 && t.EndsWith('▾');
        if (seta) t = t[..^1].TrimEnd();
        if (t.Length == 0) return (null, t, seta);
        string primeiro = StringInfo.GetNextTextElement(t);
        string chave = primeiro.Replace("️", "").Replace("＋", "+");
        if (!_desenhos.ContainsKey(chave)) return (null, t, seta);
        return (chave, t[primeiro.Length..].Trim(), seta);
    }

    public static void Desenhar(Graphics g, string icone, RectangleF r, Color cor, float traco = 1.8f)
    {
        if (!_desenhos.TryGetValue(icone, out var d)) return;
        var estado = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TranslateTransform(r.X, r.Y);
        g.ScaleTransform(r.Width / 24f, r.Height / 24f);
        using var pen = new Pen(cor, traco) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        using var path = Caminho(d);
        g.DrawPath(pen, path);
        g.Restore(estado);
    }

    private static GraphicsPath Caminho(string d)
    {
        var path = new GraphicsPath();
        var partes = d.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        int i = 0;
        float N() => float.Parse(partes[i++], CultureInfo.InvariantCulture);
        float x = 0, y = 0;
        while (i < partes.Length)
        {
            switch (partes[i++])
            {
                case "M":
                    path.StartFigure();
                    (x, y) = (N(), N());
                    break;
                case "L":
                    var (lx, ly) = (N(), N());
                    path.AddLine(x, y, lx, ly);
                    (x, y) = (lx, ly);
                    break;
                case "C":
                    var (ax, ay, bx, by, cx, cy) = (N(), N(), N(), N(), N(), N());
                    path.AddBezier(x, y, ax, ay, bx, by, cx, cy);
                    (x, y) = (cx, cy);
                    break;
                case "A":
                    var (ox, oy, ar, ini, varre) = (N(), N(), N(), N(), N());
                    path.AddArc(ox - ar, oy - ar, ar * 2, ar * 2, ini, varre);
                    double fim = (ini + varre) * Math.PI / 180;
                    (x, y) = (ox + ar * (float)Math.Cos(fim), oy + ar * (float)Math.Sin(fim));
                    break;
                case "O":
                    var (px, py, pr) = (N(), N(), N());
                    path.StartFigure();
                    path.AddEllipse(px - pr, py - pr, pr * 2, pr * 2);
                    path.StartFigure();
                    break;
                case "R":
                    var (rx, ry, rw, rh, rr) = (N(), N(), N(), N(), N());
                    path.StartFigure();
                    using (var ret = Tema.Arredondado(new RectangleF(rx, ry, rw, rh), rr)) path.AddPath(ret, false);
                    path.StartFigure();
                    break;
                case "Z":
                    path.CloseFigure();
                    break;
            }
        }
        return path;
    }
}

/// <summary>Menus no tema: fundo de cartão, item sob o mouse arredondado e ícones de traço.</summary>
sealed class RenderizadorMenu : ToolStripProfessionalRenderer
{
    protected override void InitializeItem(ToolStripItem item)
    {
        base.InitializeItem(item);
        if (item is ToolStripMenuItem) item.Padding = new Padding(0, Tema.E(5), 0, Tema.E(5)); // linhas mais altas
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ToolStrip, object> _cantos = new();

    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
    {
        // Menu suspenso com cantos arredondados (como no Canva): recorta a janela do menu no tamanho atual.
        if (e.ToolStrip is ToolStripDropDown dd && dd.Width > 0)
        {
            if (!_cantos.TryGetValue(dd, out var tam) || (Size)tam != dd.Size)
            {
                _cantos.AddOrUpdate(dd, dd.Size);
                using var forma = Tema.Arredondado(new RectangleF(0, 0, dd.Width, dd.Height), Tema.E(10));
                dd.Region = new Region(forma);
            }
        }
        using var b = new SolidBrush(Tema.Atual.Superficie);
        e.Graphics.FillRectangle(b, e.AffectedBounds);
    }

    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {
        using var pen = new Pen(Tema.Atual.Borda);
        if (e.ToolStrip is ToolStripDropDown)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var forma = Tema.Arredondado(new RectangleF(0.5f, 0.5f, e.ToolStrip.Width - 1.5f, e.ToolStrip.Height - 1.5f), Tema.E(10));
            e.Graphics.DrawPath(pen, forma);
            return;
        }
        e.Graphics.DrawRectangle(pen, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
    }

    /// <summary>Setinha do submenu (▸) em traço, na cor do texto.</summary>
    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
    {
        if (e.Item is not ToolStripMenuItem) { base.OnRenderArrow(e); return; }
        int lado = Tema.E(14);
        var r = e.ArrowRectangle;
        Icones.Desenhar(e.Graphics, "▸", new RectangleF(r.X + (r.Width - lado) / 2f, r.Y + (r.Height - lado) / 2f, lado, lado),
            e.Item.Enabled ? Tema.Atual.TextoSecundario : Tema.Atual.Desligado);
    }

    protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }

    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        using (var b = new SolidBrush(Tema.Atual.Superficie)) e.Graphics.FillRectangle(b, new Rectangle(Point.Empty, e.Item.Size));
        if (!e.Item.Selected || !e.Item.Enabled) return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var hover = new SolidBrush(Tema.Atual.SuperficieHover);
        using var path = Tema.Arredondado(new RectangleF(3, 1, e.Item.Width - 7, e.Item.Height - 3), Tema.E(8));
        e.Graphics.FillPath(hover, path);
    }

    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
    {
        using var pen = new Pen(Tema.Atual.BordaCartao);
        int y = e.Item.Height / 2;
        e.Graphics.DrawLine(pen, 8, y, e.Item.Width - 8, y);
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        var p = Tema.Atual;
        e.TextColor = e.Item.Enabled ? p.Texto : p.Desligado;
        var (icone, texto, _) = Icones.Separar(e.Text ?? "");
        if (e.Text != e.Item.Text)
        {
            if (string.IsNullOrWhiteSpace(e.Text)) return; // espaço guardado para o ✔
            // Atalho (Ctrl+C...) num selo arredondado à direita, como no Canva.
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var tam = TextRenderer.MeasureText(g, e.Text, e.TextFont, Size.Empty, TextFormatFlags.NoPadding);
            var tr = e.TextRectangle;
            var selo = new RectangleF(tr.Right - tam.Width - Tema.E(8), tr.Y + (tr.Height - tam.Height) / 2f - Tema.E(3),
                tam.Width + Tema.E(10), tam.Height + Tema.E(6));
            using (var fundo = new SolidBrush(p.Escuro ? Color.FromArgb(28, 255, 255, 255) : Color.FromArgb(14, 0, 0, 0)))
            using (var forma = Tema.Arredondado(selo, Tema.E(6)))
                g.FillPath(fundo, forma);
            TextRenderer.DrawText(g, e.Text, e.TextFont, Rectangle.Round(selo), e.Item.Enabled ? p.TextoSecundario : p.Desligado,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            return;
        }
        var r = e.TextRectangle;
        int lado = Tema.E(17);
        int recuo = lado + Tema.E(10);
        // Todos os itens alinhados na mesma coluna de texto, com ou sem ícone.
        if (icone != null)
            Icones.Desenhar(e.Graphics, icone, new RectangleF(r.X, r.Y + (r.Height - lado) / 2f, lado, lado), e.TextColor);
        TextRenderer.DrawText(e.Graphics, icone != null ? texto : e.Text, e.TextFont, new Rectangle(r.X + recuo, r.Y, r.Width, r.Height), e.TextColor,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        // Opção ligada: ✔ na ponta direita, na cor de destaque.
        if (e.Item is ToolStripMenuItem { Checked: true } && string.IsNullOrWhiteSpace(((ToolStripMenuItem)e.Item).ShortcutKeyDisplayString))
        {
            int l = Tema.E(16);
            Icones.Desenhar(e.Graphics, "✔", new RectangleF(e.Item.Width - l - Tema.E(14), (e.Item.Height - l) / 2f, l, l), p.TextoDestaque, 2.2f);
        }
    }

    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e) { } // o ✔ vai à direita (acima)
}
