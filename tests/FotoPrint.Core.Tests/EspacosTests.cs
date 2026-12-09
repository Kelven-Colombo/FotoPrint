using FotoPrint.Core;
using Xunit;

namespace FotoPrint.Core.Tests;

public class EspacosTests
{
    private static Retangulo R(double x, double y, double l = 20, double a = 20) => new(x, y, l, a);

    [Fact]
    public void NoMeioDeDuas_GrudaComEspacoIgual()
    {
        // A em 0–20, B em 80–100: o meio da peça de 20 é X = 40 (espaços de 20 e 20).
        var outras = new[] { R(0, 0), R(80, 0) };
        var (dx, dy, marcas) = Espacos.Igualar(R(41.5, 0), outras, limiarMm: 3);
        Assert.Equal(-1.5, dx, 6);
        Assert.Equal(0, dy, 6);
        Assert.Equal(2, marcas.Count(m => m.Horizontal));
        Assert.All(marcas, m => Assert.Equal(20, m.Tamanho, 6));
    }

    [Fact]
    public void FileiraComEspacoQueJaExiste()
    {
        // A e B com 10 de espaço; a terceira depois de B gruda a 10 de B.
        var outras = new[] { R(0, 0), R(30, 0) };
        var (dx, _, marcas) = Espacos.Igualar(R(61, 2), outras, limiarMm: 2);
        Assert.Equal(-1, dx, 6);
        Assert.Equal(2, marcas.Count);
        Assert.All(marcas, m => Assert.Equal(10, m.Tamanho, 6));
    }

    [Fact]
    public void Longe_NaoGruda_ENaoDesenha()
    {
        var outras = new[] { R(0, 0), R(30, 0) };
        var (dx, dy, marcas) = Espacos.Igualar(R(70, 0), outras, limiarMm: 2);
        Assert.Equal(0, dx);
        Assert.Equal(0, dy);
        Assert.Empty(marcas);
    }

    [Fact]
    public void Vertical_FuncionaIgual()
    {
        var outras = new[] { R(0, 0), R(0, 25) };
        var (dx, dy, marcas) = Espacos.Igualar(R(3, 49), outras, limiarMm: 2);
        Assert.Equal(0, dx);
        Assert.Equal(1, dy, 6);
        Assert.All(marcas, m => Assert.False(m.Horizontal));
    }

    [Fact]
    public void EixoPresoPelaGuia_NaoMexe()
    {
        var outras = new[] { R(0, 0), R(80, 0) };
        var (dx, _, _) = Espacos.Igualar(R(41.5, 0), outras, limiarMm: 3, soltoX: false);
        Assert.Equal(0, dx);
    }

    [Fact]
    public void OutraFaixa_NaoConta()
    {
        // Peças em outra altura (sem faixa em comum) não são vizinhas.
        var outras = new[] { R(0, 100), R(80, 100) };
        var (dx, _, marcas) = Espacos.Igualar(R(41.5, 0), outras, limiarMm: 3);
        Assert.Equal(0, dx);
        Assert.Empty(marcas);
    }
}
