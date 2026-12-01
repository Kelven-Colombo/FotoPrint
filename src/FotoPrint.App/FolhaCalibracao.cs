using System.Drawing.Drawing2D;
using System.Drawing.Printing;
using FotoPrint.Core;

namespace FotoPrint.App;

/// <summary>
/// Folha de calibração do frente e verso (2 páginas, impressas com o frente e verso MANUAL do driver):
/// na frente, cruzes pretas em 5 pontos; no verso, nos mesmos pontos, réguas vermelhas X e Y de −8 a +8 mm.
/// Contra a luz, olhando o verso, o número da régua onde passa a cruz da frente É a correção a aplicar no verso
/// (régua no sistema da página do verso: X para a direita, Y para baixo). Não precisa de régua de verdade.
/// </summary>
static class FolhaCalibracao
{
    private static readonly Color Vermelho = Color.FromArgb(220, 30, 30);
    private const float ArmaCruz = 22;      // mm para cada lado do centro da cruz (cruza as réguas mesmo deslocada 8 mm)
    private const float DistRegua = 12;     // régua X 12 mm abaixo do ponto e régua Y 12 mm à direita: não se cruzam

    public static void Imprimir(string impressora, UniaoMargem uniao, byte[]? devmode)
    {
        using var doc = new PrintDocument { DocumentName = "FotoPrint - Calibração do frente e verso" };
        doc.PrinterSettings.PrinterName = impressora;
        if (!doc.PrinterSettings.IsValid) throw new InvalidOperationException($"A impressora \"{impressora}\" não está disponível.");
        if (devmode != null) Driver.Aplicar(doc.PrinterSettings, doc.DefaultPageSettings, devmode);
        doc.DefaultPageSettings.PaperSize = Impressao.AcharPapel(doc.PrinterSettings, Papel.A4);
        doc.DefaultPageSettings.Landscape = false;
        doc.OriginAtMargins = false;
        int pagina = 0;
        doc.PrintPage += (_, e) =>
        {
            var g = e.Graphics!;
            g.PageUnit = GraphicsUnit.Millimeter;
            g.TranslateTransform(
                (float)-Medidas.CentesimosDePolegadaParaMm(e.PageSettings.HardMarginX),
                (float)-Medidas.CentesimosDePolegadaParaMm(e.PageSettings.HardMarginY));
            Desenhar(g, Papel.A4, verso: pagina == 1, uniao, impressora);
            pagina++;
            e.HasMorePages = pagina < 2;
        };
        doc.Print();
    }

    /// <summary>Desenha a frente ou o verso (Graphics já em mm, origem no canto do papel).</summary>
    public static void Desenhar(Graphics g, Papel papel, bool verso, UniaoMargem uniao, string impressora)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        var pontos = FrenteVerso.PontosCalibracao(papel, uniao);
        string modo = uniao == UniaoMargem.Longa ? "União de margem LONGA" : "União de margem CURTA";

        using var titulo = new Font("Segoe UI", 4.2f, FontStyle.Bold, GraphicsUnit.Millimeter);
        using var texto = new Font("Segoe UI", 3.1f, GraphicsUnit.Millimeter);
        var areaTexto = new RectangleF(50, 60, papel.LarguraMm > 120 ? (float)papel.LarguraMm - 100 : 100, 50);
        if (!verso)
        {
            g.DrawString("FRENTE  ·  Calibração do frente e verso", titulo, Brushes.Black, areaTexto.X, areaTexto.Y);
            g.DrawString(
                $"Impressora: {impressora}\nModo no driver: Impressão frente e verso → Manual ({modo})\n\n" +
                "1. Quando o driver pedir, vire a folha para a direita e devolva à bandeja (como sempre).\n" +
                "2. Depois de impressa, olhe pelo lado do VERSO contra a luz (janela ou lâmpada).\n" +
                "3. As instruções de leitura estão impressas no verso.",
                texto, Brushes.Black, new RectangleF(areaTexto.X, areaTexto.Y + 8, areaTexto.Width, 42));
            using var caneta = new Pen(Color.Black, 0.3f);
            using var numero = new Font("Segoe UI", 4.5f, FontStyle.Bold, GraphicsUnit.Millimeter);
            foreach (var p in pontos)
            {
                float x = (float)p.XFrente, y = (float)p.YFrente;
                g.DrawLine(caneta, x - ArmaCruz, y, x + ArmaCruz, y);
                g.DrawLine(caneta, x, y - ArmaCruz, x, y + ArmaCruz);
                g.DrawEllipse(caneta, x - 1.2f, y - 1.2f, 2.4f, 2.4f);
                g.DrawString(p.Numero.ToString(), numero, Brushes.Black, x - 9, y - 9);
            }
            return;
        }

        g.DrawString("VERSO  ·  leia aqui, contra a luz", titulo, new SolidBrush(Vermelho), areaTexto.X, areaTexto.Y);
        g.DrawString(
            (uniao == UniaoMargem.Curta
                ? "MARGEM CURTA: virando a folha para a direita, este verso fica de cabeça para baixo em relação à frente. " +
                  "É assim mesmo (o driver gira o verso). Gire a folha até este texto ficar certo e leia normalmente.\n"
                : "") +
            "Use o ponto 1 (centro):\n" +
            "• Régua X (deitada): o número onde passa a linha EM PÉ da cruz da frente.\n" +
            "• Régua Y (em pé): o número onde passa a linha DEITADA da cruz da frente.\n" +
            "• No FotoPrint: Frente e verso → Calibrar → digite X e Y (pode usar meio: 0,5 / −1,5).\n" +
            "Se a cruz cair no 0 das duas réguas, não há deslocamento.\n" +
            "Pontos 2 a 5 só para conferir: se derem bem diferentes do 1, a folha está entrando torta " +
            "(ajuste a guia lateral da bandeja e imprima de novo).",
            texto, Brushes.Black, new RectangleF(areaTexto.X, areaTexto.Y + 8, areaTexto.Width, 52));
        foreach (var p in pontos)
            Reguas(g, (float)p.XVerso, (float)p.YVerso, p.Numero);
    }

    /// <summary>Régua X (deitada, logo abaixo do ponto) e régua Y (em pé, logo à direita), de −8 a +8 mm.</summary>
    private static void Reguas(Graphics g, float cx, float cy, int numero)
    {
        using var caneta = new Pen(Vermelho, 0.12f);
        using var canetaForte = new Pen(Vermelho, 0.22f);
        using var pincel = new SolidBrush(Vermelho);
        using var fonte = new Font("Segoe UI", 2f, FontStyle.Bold, GraphicsUnit.Millimeter);
        using var fonteRotulo = new Font("Segoe UI", 3f, FontStyle.Bold, GraphicsUnit.Millimeter);
        var centro = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Near };
        var esquerda = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center };
        float a = (float)FrenteVerso.AlcanceReguaMm;

        // Régua X: linha deitada em y = cy + DistRegua; marcas para baixo; valor = distância ao "0" (em x = cx).
        float yx = cy + DistRegua;
        g.DrawLine(caneta, cx - a, yx, cx + a, yx);
        for (int k = -(int)(a * 2); k <= a * 2; k++)
        {
            float x = cx + k * 0.5f;
            float tam = Tamanho(k);
            g.DrawLine(k == 0 ? canetaForte : caneta, x, yx, x, yx + tam);
            // Sem sinal (não cabe a cada 2 mm): o lado do 0 diz o sinal ("−" à esquerda, "+" à direita).
            if (k % 4 == 0) g.DrawString(Math.Abs(k / 2).ToString(), fonte, pincel, x, yx + 4.4f, centro);
        }
        g.DrawString("X", fonteRotulo, pincel, cx - a - 8.5f, yx + 1.6f, esquerda);
        g.DrawString("−", fonteRotulo, pincel, cx - a - 3.6f, yx + 5.4f, esquerda);
        g.DrawString("+", fonteRotulo, pincel, cx + a + 1.2f, yx + 5.4f, esquerda);

        // Régua Y: linha em pé em x = cx + DistRegua; marcas para a direita; positivo para baixo.
        float xy = cx + DistRegua;
        g.DrawLine(caneta, xy, cy - a, xy, cy + a);
        for (int k = -(int)(a * 2); k <= a * 2; k++)
        {
            float y = cy + k * 0.5f;
            float tam = Tamanho(k);
            g.DrawLine(k == 0 ? canetaForte : caneta, xy, y, xy + tam, y);
            if (k % 4 == 0) g.DrawString(Rotulo(k / 2), fonte, pincel, xy + 4.4f, y, esquerda);
        }
        g.DrawString("Y", fonteRotulo, pincel, xy - 1.1f, cy - a - 4.6f);
        g.DrawString(numero.ToString(), fonteRotulo, pincel, cx - 9, cy - 9);
    }

    /// <summary>Marca: 0,5 mm curta, 1 mm média, 2 mm longa (com número), 0 mais longa e grossa.</summary>
    private static float Tamanho(int meiosMm) => meiosMm == 0 ? 4f : meiosMm % 4 == 0 ? 3f : meiosMm % 2 == 0 ? 2f : 1.1f;

    private static string Rotulo(int v) => v == 0 ? "0" : v > 0 ? $"+{v}" : $"−{-v}";
}
