using FotoPrint.Core;
using Xunit;

namespace FotoPrint.Core.Tests;

public class RecorteTests
{
    private static void Igual(Retangulo esperado, Retangulo r)
    {
        Assert.Equal(esperado.X, r.X, 6);
        Assert.Equal(esperado.Y, r.Y, 6);
        Assert.Equal(esperado.Largura, r.Largura, 6);
        Assert.Equal(esperado.Altura, r.Altura, 6);
    }

    [Fact]
    public void Girar90_LevaOCantoDeCimaEsquerdoParaCimaDireita()
    {
        // Pedaço do canto de cima à esquerda (10% × 20%): girando 90° horário, vai para cima à direita.
        Igual(new Retangulo(0.8, 0, 0.2, 0.1), Recorte.Girar(new Retangulo(0, 0, 0.1, 0.2), 90));
        Igual(new Retangulo(0.9, 0.8, 0.1, 0.2), Recorte.Girar(new Retangulo(0, 0, 0.1, 0.2), 180));
        Igual(new Retangulo(0, 0.9, 0.2, 0.1), Recorte.Girar(new Retangulo(0, 0, 0.1, 0.2), 270));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(90)]
    [InlineData(180)]
    [InlineData(270)]
    public void Desgirar_VoltaAoOriginal(int graus)
    {
        var r = new Retangulo(0.1, 0.25, 0.3, 0.6);
        Igual(r, Recorte.Desgirar(Recorte.Girar(r, graus), graus));
    }

    [Fact]
    public void EmPixels_ArredondaEFicaDentroDaFoto()
    {
        Assert.Equal((100, 50, 200, 100), Recorte.EmPixels(new Retangulo(0.25, 0.25, 0.5, 0.5), 400, 200));
        Assert.Equal((0, 0, 400, 200), Recorte.EmPixels(Recorte.Inteira, 400, 200));
        var (_, _, l, a) = Recorte.EmPixels(new Retangulo(0.5, 0.5, 0.00001, 0.00001), 400, 200);
        Assert.True(l >= 1 && a >= 1);
    }

    [Fact]
    public void EhInteira()
    {
        Assert.True(Recorte.EhInteira(Recorte.Inteira));
        Assert.False(Recorte.EhInteira(new Retangulo(0, 0, 0.9, 1)));
    }

    [Fact]
    public void ArrastarAlca_NaoSaiDaFotoNemFicaMenorQueOMinimo()
    {
        var foto = new Retangulo(0, 0, 100, 50);
        var r = Recorte.ArrastarAlca(foto, foto, LadosRecorte.Esquerda, -20, 0, 5);
        Igual(foto, r); // não passa da borda da foto
        r = Recorte.ArrastarAlca(foto, foto, LadosRecorte.Direita | LadosRecorte.Base, -200, -10, 5);
        Igual(new Retangulo(0, 0, 5, 40), r);
    }

    [Fact]
    public void ArrastarAlca_ComProporcao_PresoNoCantoOposto()
    {
        var foto = new Retangulo(0, 0, 100, 50);
        var r = Recorte.ArrastarAlca(foto, foto, LadosRecorte.Esquerda | LadosRecorte.Topo, 50, 0, 5, proporcao: 2);
        Igual(new Retangulo(50, 25, 50, 25), r);
    }

    [Fact]
    public void Mover_ParaNaBordaDaFoto()
    {
        var foto = new Retangulo(0, 0, 100, 50);
        Igual(new Retangulo(70, 0, 30, 20), Recorte.Mover(new Retangulo(10, 10, 30, 20), foto, 500, -30));
    }

    [Fact]
    public void EmFracao()
    {
        Igual(new Retangulo(0.5, 0.2, 0.25, 0.5),
            Recorte.EmFracao(new Retangulo(60, 30, 25, 25), new Retangulo(10, 20, 100, 50)));
    }
}
