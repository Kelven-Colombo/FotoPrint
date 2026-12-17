namespace FotoPrint.Core;

/// <summary>Linha guia de alinhamento (vertical em X ou horizontal em Y), em mm.</summary>
public readonly record struct Guia(bool Vertical, double Posicao);

/// <summary>
/// Alinhamento "imã" ao mover peças, como no Canva: quando a borda ou o centro da peça chega perto
/// da borda/centro de outra peça, da área útil ou do centro da folha, ela gruda ali.
/// </summary>
public static class Guias
{
    /// <summary>
    /// Quanto deslocar (<c>Dx</c>, <c>Dy</c>) para grudar na guia mais próxima dentro de <paramref name="limiarMm"/>,
    /// e quais guias ficam valendo depois disso (para desenhar).
    /// </summary>
    /// <param name="limiarAreaMm">Alcance do imã das bordas da área útil (a margem de segurança), mais forte que o das
    /// peças (pedido do usuário, 17/12/2026: "o da margem está muito fraco"). 0 = o mesmo de <paramref name="limiarMm"/>.</param>
    public static (double Dx, double Dy, List<Guia> Linhas) Alinhar(Retangulo movendo, IEnumerable<Retangulo> outras,
        Retangulo area, Papel papel, double limiarMm, double limiarAreaMm = 0)
    {
        var (xs, ys) = Linhas(outras, area, papel, limiarMm, limiarAreaMm);
        double dx = MelhorAjuste([movendo.X, movendo.Direita, movendo.X + movendo.Largura / 2], xs);
        double dy = MelhorAjuste([movendo.Y, movendo.Inferior, movendo.Y + movendo.Altura / 2], ys);
        var (lx, ly) = (xs.Select(g => g.Pos).ToList(), ys.Select(g => g.Pos).ToList());

        var final = movendo with { X = movendo.X + dx, Y = movendo.Y + dy };
        var linhas = new List<Guia>();
        foreach (var x in Coincidentes([final.X, final.Direita, final.X + final.Largura / 2], lx)) linhas.Add(new Guia(true, x));
        foreach (var y in Coincidentes([final.Y, final.Inferior, final.Y + final.Altura / 2], ly)) linhas.Add(new Guia(false, y));
        return (dx, dy, linhas);
    }

    /// <summary>
    /// Imã ao redimensionar pelo canto: o canto (<paramref name="x"/>, <paramref name="y"/>) gruda na guia mais perto.
    /// Com a proporção travada só um eixo pode grudar: fica o que precisa andar menos.
    /// </summary>
    public static (double X, double Y) GrudarCanto(double x, double y, IEnumerable<Retangulo> outras, Retangulo area,
        Papel papel, double limiarMm, double limiarAreaMm = 0, bool soUmEixo = true)
    {
        var (xs, ys) = Linhas(outras, area, papel, limiarMm, limiarAreaMm);
        double dx = MelhorAjuste([x], xs), dy = MelhorAjuste([y], ys);
        bool temX = Math.Abs(dx) > 1e-9 || xs.Any(g => Math.Abs(g.Pos - x) < 1e-9);
        bool temY = Math.Abs(dy) > 1e-9 || ys.Any(g => Math.Abs(g.Pos - y) < 1e-9);
        if (soUmEixo && temX && temY) { if (Math.Abs(dx) <= Math.Abs(dy)) dy = 0; else dx = 0; }
        return (x + dx, y + dy);
    }

    private static (List<(double Pos, double Limiar)> Xs, List<(double Pos, double Limiar)> Ys) Linhas(
        IEnumerable<Retangulo> outras, Retangulo area, Papel papel, double limiar, double limiarArea)
    {
        double la = Math.Max(limiar, limiarArea);
        var xs = new List<(double, double)> { (area.X, la), (area.Direita, la), (papel.LarguraMm / 2, limiar) };
        var ys = new List<(double, double)> { (area.Y, la), (area.Inferior, la), (papel.AlturaMm / 2, limiar) };
        foreach (var o in outras)
        {
            xs.AddRange([(o.X, limiar), (o.Direita, limiar), (o.X + o.Largura / 2, limiar)]);
            ys.AddRange([(o.Y, limiar), (o.Inferior, limiar), (o.Y + o.Altura / 2, limiar)]);
        }
        return (xs, ys);
    }

    private static double MelhorAjuste(double[] pontos, List<(double Pos, double Limiar)> guias)
    {
        double melhor = 0, menor = double.MaxValue;
        foreach (var p in pontos)
            foreach (var (g, limiar) in guias)
            {
                double d = g - p;
                if (Math.Abs(d) <= limiar && Math.Abs(d) < menor)
                {
                    menor = Math.Abs(d);
                    melhor = d;
                }
            }
        return melhor;
    }

    private static IEnumerable<double> Coincidentes(double[] pontos, List<double> guias) =>
        guias.Where(g => pontos.Any(p => Math.Abs(g - p) < 0.02)).Distinct();
}
