using FotoPrint.Core;

namespace FotoPrint.Core.Tests;

public class TamanhoLivreTests
{
    // A4 com margem de segurança de 3 mm: área útil 204 × 291.
    private static readonly Retangulo Area = MotorLayout.CalcularAreaUtil(Papel.A4, Margens.Nenhuma, true);

    private static int Cabem(ResultadoLivre r, double esp = 0, Formato formato = Formato.Retangulo)
    {
        var preset = new Preset { Nome = "livre", LarguraMm = r.LarguraMm, AlturaMm = r.AlturaMm, EspacamentoMm = esp, Formato = formato };
        return MotorLayout.Calcular(preset, Papel.A4, Margens.Nenhuma, true).PorFolha;
    }

    [Fact]
    public void Uma_Quadrada_OcupaALarguraToda()
    {
        var r = TamanhoLivre.PorQuantidade(Area, 1, 1, 0)!.Value;
        Assert.Equal(204, r.LarguraMm, 6);
        Assert.Equal(204, r.AlturaMm, 6);
    }

    [Fact]
    public void Quatro_FotoEmPe2x3_GradeDoisPorDois()
    {
        // Proporção 2:3 (como 10×15 em pé). Célula 102 × 145,5 → limitada pela altura: 97 × 145,5.
        var r = TamanhoLivre.PorQuantidade(Area, 4, 2.0 / 3, 0)!.Value;
        Assert.Equal((2, 2), (r.Colunas, r.Linhas));
        Assert.Equal(97, r.LarguraMm, 6);
        Assert.Equal(145.5, r.AlturaMm, 6);
        Assert.Equal(4, Cabem(r));
    }

    [Fact]
    public void Dois_FotoDeitada_UmaEmCimaDaOutra()
    {
        // 3:2 deitada: duas empilhadas, cada uma com a largura toda (204 × 136).
        var r = TamanhoLivre.PorQuantidade(Area, 2, 1.5, 0)!.Value;
        Assert.Equal(204, r.LarguraMm, 6);
        Assert.Equal(136, r.AlturaMm, 6);
        Assert.Equal(2, Cabem(r));
    }

    [Fact]
    public void Medida_ArredondadaParaBaixo_EmDecimoDeMm()
    {
        var r = TamanhoLivre.PorQuantidade(Area, 7, 0.75, 2)!.Value;
        Assert.Equal(Math.Round(r.LarguraMm, 1), r.LarguraMm, 9);
        Assert.Equal(Math.Round(r.AlturaMm, 1), r.AlturaMm, 9);
    }

    [Theory]
    [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)] [InlineData(5)] [InlineData(6)]
    [InlineData(8)] [InlineData(9)] [InlineData(10)] [InlineData(12)] [InlineData(16)] [InlineData(20)] [InlineData(30)]
    public void SempreCabeAQuantidadePedida_EUmMmMaiorJaNaoCabe(int n)
    {
        foreach (var proporcao in new[] { 1.0, 0.75, 4.0 / 3, 2.0 / 3, 1.5, 0.5625 })
            foreach (var esp in new[] { 0.0, 2.0 })
            {
                var r = TamanhoLivre.PorQuantidade(Area, n, proporcao, esp)!.Value;
                Assert.True(Cabem(r, esp) >= n, $"n={n} p={proporcao} esp={esp}: {r}");
                // Cada lado é arredondado para baixo em 0,1 mm: a proporção pode variar um pouco.
                Assert.True(Math.Abs(r.LarguraMm / r.AlturaMm / proporcao - 1) < 0.01, $"proporção: {r}");
                // Maior: 1 mm a mais no lado maior (mantendo a proporção) e já não cabem n.
                double k = (Math.Max(r.LarguraMm, r.AlturaMm) + 1) / Math.Max(r.LarguraMm, r.AlturaMm);
                var maior = r with { LarguraMm = r.LarguraMm * k, AlturaMm = r.AlturaMm * k };
                Assert.True(Cabem(maior, esp) < n, $"não é o maior: n={n} p={proporcao} esp={esp}: {r}");
            }
    }

    [Fact]
    public void Redondo_CabeAQuantidade()
    {
        var r = TamanhoLivre.PorQuantidade(Area, 12, 1, 0)!.Value;
        Assert.Equal(r.LarguraMm, r.AlturaMm);
        Assert.True(Cabem(r, 0, Formato.Circulo) >= 12);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5000)]  // pequeno demais para cortar
    public void QuantidadeImpossivel_Null(int n) =>
        Assert.Null(TamanhoLivre.PorQuantidade(Area, n, 1, 0));
}
