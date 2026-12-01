using FotoPrint.Core;

namespace FotoPrint.Core.Tests;

public class MotorLivreTests
{
    private static readonly Retangulo Area = MotorLayout.CalcularAreaUtil(Papel.A4, Margens.Nenhuma, true); // 3..207 × 3..294

    [Fact]
    public void UmaFoto_FicaCentralizada_NoTamanhoDela()
    {
        var folhas = MotorLivre.Empacotar([(100, 150)], Area, 0);
        var m = Assert.Single(Assert.Single(folhas).Molduras);
        Assert.Equal(new Retangulo(55, 73.5, 100, 150), m);
    }

    [Fact]
    public void FotosDeTamanhosDiferentes_LadoALado_SemSobrepor_EDentroDaArea()
    {
        var pecas = new List<(double, double)> { (100, 150), (60, 80), (90, 50), (150, 100), (30, 40) };
        var folhas = MotorLivre.Empacotar(pecas, Area, 2);
        var todas = folhas.SelectMany(f => f.Molduras.Select(m => (f, m))).ToList();
        Assert.Equal(pecas.Count, folhas.Sum(f => f.Indices.Count));
        foreach (var f in folhas)
        {
            foreach (var m in f.Molduras)
            {
                Assert.True(m.X >= Area.X - 1e-9 && m.Direita <= Area.Direita + 1e-9, $"fora na horizontal: {m}");
                Assert.True(m.Y >= Area.Y - 1e-9 && m.Inferior <= Area.Inferior + 1e-9, $"fora na vertical: {m}");
            }
            for (int i = 0; i < f.Molduras.Count; i++)
                for (int j = i + 1; j < f.Molduras.Count; j++)
                {
                    var a = f.Molduras[i]; var b = f.Molduras[j];
                    bool sobrepoe = a.X < b.Direita - 1e-9 && b.X < a.Direita - 1e-9 && a.Y < b.Inferior - 1e-9 && b.Y < a.Inferior - 1e-9;
                    Assert.False(sobrepoe, $"{a} sobrepõe {b}");
                }
        }
        // Cada peça mantém o seu tamanho.
        foreach (var f in folhas)
            for (int k = 0; k < f.Indices.Count; k++)
            {
                var (l, a) = pecas[f.Indices[k]];
                Assert.Equal(l, f.Molduras[k].Largura, 6);
                Assert.Equal(a, f.Molduras[k].Altura, 6);
            }
    }

    [Fact]
    public void NaoCabe_AbreFolhaNova_NaOrdemDaLista()
    {
        var folhas = MotorLivre.Empacotar([(150, 200), (150, 200), (50, 50)], Area, 0);
        Assert.Equal(2, folhas.Count);
        Assert.Equal([0], folhas[0].Indices);
        Assert.Equal([1, 2], folhas[1].Indices);
    }

    [Fact]
    public void MaiorQueAFolha_ReduzMantendoAProporcao()
    {
        var m = Assert.Single(Assert.Single(MotorLivre.Empacotar([(400, 300)], Area, 0)).Molduras);
        Assert.Equal(Area.Largura, m.Largura, 6);
        Assert.Equal(400.0 / 300, m.Largura / m.Altura, 6);
    }

    [Fact]
    public void Espacamento_EntrePecasDaMesmaLinha()
    {
        var f = Assert.Single(MotorLivre.Empacotar([(50, 50), (50, 50)], Area, 4));
        Assert.Equal(4, f.Molduras[1].X - f.Molduras[0].Direita, 6);
        Assert.Equal(f.Molduras[0].Y, f.Molduras[1].Y, 6);
    }
}
