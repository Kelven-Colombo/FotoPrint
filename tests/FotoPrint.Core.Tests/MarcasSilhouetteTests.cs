using FotoPrint.Core;

namespace FotoPrint.Core.Tests;

public class MarcasSilhouetteTests
{
    private static readonly Papel A4 = new("A4", 210, 297);
    private static readonly Retangulo Area = new(10, 10, 190, 277);
    private static IReadOnlyList<Retangulo> Zonas => MarcasSilhouette.Zonas(A4, 10, 20);

    [Fact]
    public void TresZonasNosCantosMenosOdeBaixoDireita()
    {
        var z = Zonas;
        Assert.Equal(3, z.Count);
        Assert.Equal(new Retangulo(0, 0, 31, 31), z[0]);
        Assert.Equal(new Retangulo(179, 0, 31, 31), z[1]);
        Assert.Equal(new Retangulo(0, 266, 31, 31), z[2]);
    }

    [Fact]
    public void LivreNenhumaPecaNasZonasEAproveitaOsCantos()
    {
        var pecas = Enumerable.Repeat((30.0, 30.0), 60).ToList();
        var folhas = MotorLivre.Empacotar(pecas, Area, 1, zonasProibidas: Zonas);
        foreach (var f in folhas)
            foreach (var m in f.Molduras)
            {
                Assert.False(MarcasSilhouette.Toca(m, Zonas));
                Assert.True(m.X >= Area.X - 0.01 && m.Direita <= Area.Direita + 0.01 && m.Y >= Area.Y - 0.01 && m.Inferior <= Area.Inferior + 0.01);
            }
        // 6 × 8 = 48 casas de 31 mm na área; os 3 cantos tiram 3: cabem pelo menos 45 na 1ª folha.
        Assert.True(folhas[0].Molduras.Count >= 45);
    }

    [Fact]
    public void GradeTiraSoAsCasasDosCantos()
    {
        var preset = new Preset { Nome = "3x3", LarguraMm = 30, AlturaMm = 30, Orientacao = Orientacao.Automatica };
        var sem = MotorLayout.Calcular(preset, A4, new Margens(0, 0, 0, 0), true);
        var p10 = new Preset { Nome = "3x3", LarguraMm = 30, AlturaMm = 30, Orientacao = Orientacao.Automatica, MargemSegurancaMm = 10 };
        var com = MotorLayout.Calcular(p10, A4, new Margens(0, 0, 0, 0), true, Zonas);
        Assert.All(com.Celulas, c => Assert.False(MarcasSilhouette.Toca(c, Zonas)));
        Assert.True(com.PorFolha >= 6 * 9 - 3);
        Assert.True(sem.PorFolha > 0);
    }
}
