using FotoPrint.Core;
using Xunit;

namespace FotoPrint.Core.Tests;

public class MoldurasTests
{
    [Fact]
    public void Polaroid_FotoFicaDentroComBaseMaior()
    {
        var m = Molduras.Prontas.First(p => p.Nome == "Polaroid");
        var area = Molduras.AreaDaFoto(m, new Retangulo(10, 20, 80, 100));
        Assert.Equal(14, area.X, 6);
        Assert.Equal(24, area.Y, 6);
        Assert.Equal(72, area.Largura, 6);
        Assert.Equal(100 - 4 - 4 - 12, area.Altura, 6);
    }

    [Fact]
    public void BordaEMargem_SomamPorLado()
    {
        var m = new EstiloMoldura { BordaMm = 2, EspacoMm = 3 };
        Assert.Equal(new Retangulo(5, 5, 50, 30), Molduras.AreaDaFoto(m, new Retangulo(0, 0, 60, 40)));
        Assert.Equal(new Retangulo(2, 2, 56, 36), Molduras.DentroDaBorda(m, new Retangulo(0, 0, 60, 40)));
    }

    [Fact]
    public void SemMoldura_FotoOcupaAPeca()
    {
        var r = new Retangulo(1, 2, 3, 4);
        Assert.Equal(r, Molduras.AreaDaFoto(null, r));
        Assert.True(new EstiloMoldura().Vazia);
        Assert.False(new EstiloMoldura { Forma = FormaMoldura.Coracao }.Vazia);
    }

    [Fact]
    public void MargemMaiorQueAPeca_NaoFicaNegativa()
    {
        var area = Molduras.AreaDaFoto(new EstiloMoldura { EspacoMm = 50 }, new Retangulo(0, 0, 40, 40));
        Assert.Equal(1, area.Largura, 6);
        Assert.Equal(20, area.X + area.Largura / 2, 6);
    }

    [Theory]
    [InlineData(FormaMoldura.Retangulo)]
    [InlineData(FormaMoldura.Oval)]
    [InlineData(FormaMoldura.Coracao)]
    [InlineData(FormaMoldura.Estrela)]
    [InlineData(FormaMoldura.Hexagono)]
    [InlineData(FormaMoldura.Arco)]
    [InlineData(FormaMoldura.Losango)]
    public void Contorno_EncostaNosQuatroLadosDaPeca(FormaMoldura forma)
    {
        var r = new Retangulo(10, 20, 60, 40);
        var pts = Molduras.Contorno(forma, r);
        Assert.Equal(10, pts.Min(p => p.X), 6);
        Assert.Equal(70, pts.Max(p => p.X), 6);
        Assert.Equal(20, pts.Min(p => p.Y), 6);
        Assert.Equal(60, pts.Max(p => p.Y), 6);
    }

    [Fact]
    public void FormaDaPeca_RedondoViraOval()
    {
        Assert.Equal(FormaMoldura.Oval, Molduras.FormaDaPeca(null, Formato.Circulo));
        Assert.Equal(FormaMoldura.Oval, Molduras.FormaDaPeca(new EstiloMoldura { BordaMm = 1 }, Formato.Circulo));
        Assert.Equal(FormaMoldura.Coracao, Molduras.FormaDaPeca(new EstiloMoldura { Forma = FormaMoldura.Coracao }, Formato.Retangulo));
        Assert.Equal(FormaMoldura.Retangulo, Molduras.FormaDaPeca(null, Formato.Retangulo));
    }
}

public class EquidistanteTests
{
    [Fact]
    public void DuasFileirasBaguncadas_ViramGradeComEspacoIgual()
    {
        // 2 fileiras de 2, espaços diferentes (4 e 10 mm), uma meio desalinhada.
        var sel = new List<Retangulo>
        {
            new(0, 0, 20, 20), new(24, 2, 20, 20),
            new(0, 30, 20, 20), new(30, 33, 20, 20),
        };
        var r = EdicaoPagina.Equidistante(sel);
        // mediana dos espaços positivos (4, 10, 8) = 8
        Assert.Equal(new Retangulo(0, 0, 20, 20), r[0]);
        Assert.Equal(new Retangulo(28, 0, 20, 20), r[1]);
        Assert.Equal(new Retangulo(0, 28, 20, 20), r[2]);
        Assert.Equal(new Retangulo(28, 28, 20, 20), r[3]);
    }

    [Fact]
    public void Encostadas_Ganham5mm_EPecaMenorFicaCentrada()
    {
        var sel = new List<Retangulo> { new(10, 10, 30, 30), new(40, 15, 10, 10) };
        var r = EdicaoPagina.Equidistante(sel);
        Assert.Equal(new Retangulo(10, 10, 30, 30), r[0]);
        Assert.Equal(new Retangulo(45, 20, 10, 10), r[1]);
    }
}
