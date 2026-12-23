using FotoPrint.Core;
using Xunit;

namespace FotoPrint.Core.Tests;

public class FotoEditadaTests
{
    [Fact]
    public void GiradaNoEditor_TrocaLarguraEAltura()
    {
        var (l, a) = FotoEditada.Medida(100, 150, 1000.0 / 1500, 1500.0 / 1000);
        Assert.Equal(150, l, 6);
        Assert.Equal(100, a, 6);
    }

    [Fact]
    public void CortadaNoEditor_MantemAAreaENaoDeforma()
    {
        var (l, a) = FotoEditada.Medida(100, 150, 2.0 / 3, 1);
        Assert.Equal(l, a, 6);
        Assert.Equal(15000, l * a, 6);
    }

    [Fact]
    public void SoCorOuBrilho_NaoMudaAMedida() =>
        Assert.Equal((100.0, 150.0), FotoEditada.Medida(100, 150, 2.0 / 3, 1001.0 / 1500));

    [Fact]
    public void QuadroDeOutraProporcao_FicaComoEsta() =>
        Assert.Equal((100.0, 100.0), FotoEditada.Medida(100, 100, 2.0 / 3, 3.0 / 2));
}
