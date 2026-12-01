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
    public static (double Dx, double Dy, List<Guia> Linhas) Alinhar(Retangulo movendo, IEnumerable<Retangulo> outras,
        Retangulo area, Papel papel, double limiarMm)
    {
        var xs = new List<double> { area.X, area.Direita, papel.LarguraMm / 2 };
        var ys = new List<double> { area.Y, area.Inferior, papel.AlturaMm / 2 };
        foreach (var o in outras)
        {
            xs.AddRange([o.X, o.Direita, o.X + o.Largura / 2]);
            ys.AddRange([o.Y, o.Inferior, o.Y + o.Altura / 2]);
        }

        double dx = MelhorAjuste([movendo.X, movendo.Direita, movendo.X + movendo.Largura / 2], xs, limiarMm);
        double dy = MelhorAjuste([movendo.Y, movendo.Inferior, movendo.Y + movendo.Altura / 2], ys, limiarMm);

        var final = movendo with { X = movendo.X + dx, Y = movendo.Y + dy };
        var linhas = new List<Guia>();
        foreach (var x in Coincidentes([final.X, final.Direita, final.X + final.Largura / 2], xs)) linhas.Add(new Guia(true, x));
        foreach (var y in Coincidentes([final.Y, final.Inferior, final.Y + final.Altura / 2], ys)) linhas.Add(new Guia(false, y));
        return (dx, dy, linhas);
    }

    private static double MelhorAjuste(double[] pontos, List<double> guias, double limiar)
    {
        double melhor = 0, menor = double.MaxValue;
        foreach (var p in pontos)
            foreach (var g in guias)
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
