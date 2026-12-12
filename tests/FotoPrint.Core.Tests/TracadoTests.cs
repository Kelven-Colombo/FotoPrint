using FotoPrint.Core;
using Xunit;

public class TracadoTests
{
    private static byte[] Imagem(int w, int h, Func<int, int, bool> dentro)
    {
        var a = new byte[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                a[y * w + x] = dentro(x, y) ? (byte)255 : (byte)0;
        return a;
    }

    private static (double X0, double Y0, double X1, double Y1) Caixa(List<Tracado.Ponto> p) =>
        (p.Min(q => q.X), p.Min(q => q.Y), p.Max(q => q.X), p.Max(q => q.Y));

    [Fact]
    public void QuadradoViraUmContornoRente()
    {
        var a = Imagem(40, 40, (x, y) => x >= 10 && x < 30 && y >= 10 && y < 30);
        var c = Tracado.Contornos(a, 40, 40);
        Assert.Single(c);
        var (x0, y0, x1, y1) = Caixa(c[0]);
        Assert.InRange(x0, 9.5, 11); Assert.InRange(y0, 9.5, 11);
        Assert.InRange(x1, 29, 30.5); Assert.InRange(y1, 29, 30.5);
    }

    [Fact]
    public void DistanciaAfastaOContorno()
    {
        var a = Imagem(40, 40, (x, y) => x >= 10 && x < 30 && y >= 10 && y < 30);
        var c = Tracado.Contornos(a, 40, 40, distanciaPx: 6);
        Assert.Single(c);
        var (x0, y0, x1, y1) = Caixa(c[0]);
        Assert.InRange(x0, 3.5, 5); Assert.InRange(x1, 35, 36.5);
        Assert.InRange(y0, 3.5, 5); Assert.InRange(y1, 35, 36.5);
    }

    [Fact]
    public void DuasFigurasDoisContornos_EOffsetGrandeJunta()
    {
        var a = Imagem(60, 30, (x, y) => y >= 10 && y < 20 && (x is >= 5 and < 20 || x is >= 30 and < 45));
        Assert.Equal(2, Tracado.Contornos(a, 60, 30).Count);
        Assert.Single(Tracado.Contornos(a, 60, 30, distanciaPx: 6));
    }

    [Fact]
    public void BuracoDeDentroEIgnorado_ECirculoFicaRedondo()
    {
        var a = Imagem(80, 80, (x, y) =>
        {
            double d = Math.Sqrt((x + 0.5 - 40) * (x + 0.5 - 40) + (y + 0.5 - 40) * (y + 0.5 - 40));
            return d <= 30 && d >= 10;
        });
        var c = Tracado.Contornos(a, 80, 80);
        Assert.Single(c);
        foreach (var p in c[0])
        {
            double d = Math.Sqrt((p.X - 40) * (p.X - 40) + (p.Y - 40) * (p.Y - 40));
            Assert.InRange(d, 28.5, 31);
        }
        Assert.InRange(Math.Abs(Tracado.Area(c[0])), Math.PI * 30 * 30 * 0.95, Math.PI * 30 * 30 * 1.05);
    }

    [Fact]
    public void SujeiraPequenaSome_ETudoTransparenteNaoTemContorno()
    {
        var a = Imagem(40, 40, (x, y) => (x == 2 && y == 2) || (x >= 10 && x < 30 && y >= 10 && y < 30));
        Assert.Single(Tracado.Contornos(a, 40, 40));
        Assert.Empty(Tracado.Contornos(new byte[100], 10, 10));
    }
}
