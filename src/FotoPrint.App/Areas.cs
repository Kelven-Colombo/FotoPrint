using System.Drawing.Drawing2D;

namespace FotoPrint.App;

/// <summary>
/// A cor de cada tipo de trabalho (padrão visual novo): botões, abas e o que está ligado seguem a área aberta. A barra de cima
/// é neutra, só com um fio da cor embaixo; na página inicial (área null), um fio com as quatro.
/// </summary>
static partial class Tema
{
    public static readonly (Color A, Color B)[] Areas =
    [
        (Cor(0x1D5FD6), Cor(0x0A7AA9)), // Fotos: azul
        (Cor(0x7130D8), Cor(0xA438C9)), // Frente e verso: violeta
        (Cor(0xB01F86), Cor(0xCD3D66)), // Pôster: magenta
        (Cor(0x0B756C), Cor(0x0A7A91)), // Silhouette: verde-água
    ];
    public static readonly (Color A, Color B) Neutra = (Cor(0x44557C), Cor(0x5F6F98));

    public static int? Area { get; private set; }

    public static void DefinirArea(int? area) { Area = area; Atual = Montar(Atual.Escuro); }

    private static Paleta Montar(bool escuro)
    {
        var p = escuro ? Escuro : Claro;
        if (Area is not int i) return p;
        var a = Areas[i].A;
        Color Puxar(Color c, float t) => Misturar(c, a, t);
        var brilho = Puxar(Color.White, 0.5f);
        var forte = Puxar(Color.White, 0.91f);
        return escuro
            ? p with
            {
                Fundo = Puxar(p.Fundo, 0.06f), Barra = Puxar(p.Barra, 0.06f), Superficie = Puxar(p.Superficie, 0.08f), CartaoInterno = Puxar(p.CartaoInterno, 0.13f),
                SuperficieHover = Puxar(p.SuperficieHover, 0.22f), Borda = Puxar(p.Borda, 0.22f), Entrada = Puxar(p.Entrada, 0.05f), FundoPreview = Puxar(p.FundoPreview, 0.06f),
                Principal = forte, PrincipalBase = a, Destaque = a, TextoDestaque = brilho, Foco = brilho, ContornoHover = Color.FromArgb(190, brilho),
                LigadoBorda = Puxar(Color.White, 0.72f), LigadoFundo = Puxar(p.Superficie, 0.34f), ChaveLigada = brilho, MiniPecaLigada = brilho,
            }
            : p with
            {
                Fundo = Puxar(p.Fundo, 0.05f), Borda = Puxar(p.Borda, 0.13f), BordaCartao = Puxar(p.BordaCartao, 0.1f), FundoPreview = Puxar(p.FundoPreview, 0.06f),
                SuperficieHover = Puxar(Color.White, 0.13f), Principal = forte, PrincipalBase = a, Destaque = a, TextoDestaque = a, Foco = Puxar(Color.White, 0.74f),
                ContornoHover = Color.FromArgb(210, Puxar(Color.White, 0.74f)), LigadoBorda = Puxar(Color.White, 0.6f), LigadoFundo = Puxar(Color.White, 0.08f),
                LigadoTexto = Puxar(Cor(0x0B1020), 0.66f), ChaveLigada = a, MiniPecaLigada = Puxar(Color.White, 0.6f),
            };
    }

    // ---------------- Desenho ----------------

    /// <summary>O fio embaixo da barra de cima: a cor da área aberta; na página inicial, as quatro.</summary>
    public static void PintarFio(Graphics g, Rectangle r)
    {
        if (Area is int i)
        {
            using var cor = new LinearGradientBrush(Rectangle.Inflate(r, 1, 1), Areas[i].A, Areas[i].B, LinearGradientMode.Horizontal);
            g.FillRectangle(cor, r);
            return;
        }
        using var b = new LinearGradientBrush(Rectangle.Inflate(r, 1, 1), Color.Black, Color.Black, LinearGradientMode.Horizontal)
        {
            InterpolationColors = new ColorBlend { Colors = [Areas[0].A, Areas[1].A, Areas[2].B, Areas[3].A], Positions = [0, 0.36f, 0.68f, 1] },
        };
        g.FillRectangle(b, r);
    }

    public static void Cheio(Graphics g, RectangleF r, float raio, (Color A, Color B) cores)
    {
        using var path = Arredondado(r, raio);
        using var b = new LinearGradientBrush(RectangleF.Inflate(r, 1, 1), cores.A, cores.B, 40f);
        g.FillPath(b, path);
        using var pen = new Pen(Color.FromArgb(46, 255, 255, 255));
        if (r.Width > raio * 2 + 2) g.DrawLine(pen, r.X + raio, r.Y + 1, r.Right - raio, r.Y + 1);
    }
}
