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

public class RecorteProporcaoTests
{
    private static readonly Retangulo Foto = new(0, 0, 150, 100);

    private static void Perto(double esperado, double v) => Assert.Equal(esperado, v, 6);

    [Fact]
    public void NaProporcao_MaiorQueCabe_CentradoNoRecorteAtual()
    {
        // Quadrado numa foto 150 × 100: 100 × 100, centrado onde estava o recorte (centro em x = 75).
        var r = Recorte.NaProporcao(new Retangulo(25, 0, 100, 100), Foto, 1);
        Perto(25, r.X); Perto(0, r.Y); Perto(100, r.Largura); Perto(100, r.Altura);
        // Recorte encostado na direita: o quadrado é empurrado para dentro da foto.
        r = Recorte.NaProporcao(new Retangulo(140, 40, 10, 10), Foto, 1);
        Perto(50, r.X); Perto(150, r.Direita);
        // Em pé (2:3) usa a altura toda.
        r = Recorte.NaProporcao(new Retangulo(0, 0, 150, 100), Foto, 2.0 / 3);
        Perto(100, r.Altura); Perto(200.0 / 3, r.Largura); Perto(75, r.X + r.Largura / 2);
    }

    [Fact]
    public void NaProporcao_LadoIgualAoDaFoto_ComArredondamento_NaoQuebra()
    {
        // Foto em posição "quebrada" (0,1 + 0,2 ≠ 0,3 em double) e a proporção da própria foto.
        var foto = new Retangulo(0.1, 0.2, 0.2 + 1e-12, 0.3);
        var r = Recorte.NaProporcao(foto, foto, foto.Largura / foto.Altura);
        Perto(foto.Largura, r.Largura);
        r = Recorte.NaProporcao(new Retangulo(37.123, 12.7, 3, 4), new Retangulo(37.1, 12.3, 101.6, 67.733333), 1.5);
        Assert.True(r.Largura > 0);
    }

    [Fact]
    public void AlcaTravada_NoLado_MudaOOutroEixoCentrado()
    {
        var ini = new Retangulo(50, 25, 40, 40); // quadrado, centro (70, 45)
        var r = Recorte.ArrastarAlcaTravada(ini, Foto, LadosRecorte.Direita, 20, 0, 2, 1);
        Perto(60, r.Largura); Perto(60, r.Altura); Perto(50, r.X); Perto(45, r.Y + r.Altura / 2);
        // Não cabe na altura (centro em y = 45 → no máximo 90 de altura): para em 90 × 90.
        r = Recorte.ArrastarAlcaTravada(ini, Foto, LadosRecorte.Direita, 200, 0, 2, 1);
        Perto(90, r.Largura); Perto(90, r.Altura); Perto(0, r.Y);
        // Lado de cima.
        r = Recorte.ArrastarAlcaTravada(ini, Foto, LadosRecorte.Topo, 0, -10, 2, 1);
        Perto(50, r.Altura); Perto(50, r.Largura); Perto(65, r.Inferior); Perto(70, r.X + r.Largura / 2);
    }

    [Fact]
    public void AlcaTravada_NoCanto_MantemAProporcao()
    {
        var r = Recorte.ArrastarAlcaTravada(new Retangulo(10, 10, 30, 40), Foto, LadosRecorte.Direita | LadosRecorte.Base, 30, 5, 2, 0.75);
        Perto(0.75, r.Largura / r.Altura);
        Perto(10, r.X); Perto(10, r.Y);
    }

    [Fact]
    public void Prontas_NomeEValorNaOrientacao()
    {
        var p = ProporcaoRecorte.Prontas.First(x => x.Nome == "10 × 15");
        Assert.Equal("10 × 15", p.NomeNa(false));
        Assert.Equal("15 × 10", p.NomeNa(true));
        Perto(1.5, p.Na(true)); Perto(2.0 / 3, p.Na(false));
        Assert.Equal("16 : 9", ProporcaoRecorte.Prontas.First(x => x.Nome == "9 : 16").NomeNa(true));
        Assert.Equal("Quadrado", ProporcaoRecorte.Prontas[0].NomeNa(true));
        Assert.Equal("A4", ProporcaoRecorte.Prontas.First(x => x.Nome == "A4").NomeNa(true));
    }

    // ---- Ajustar a foto na moldura (Canva) ----
    private static readonly Retangulo Moldura = new(10, 10, 40, 30);

    [Fact]
    public void CobrirMoldura_AumentaAFotoQueNaoCobre()
    {
        var f = Recorte.CobrirMoldura(new Retangulo(10, 15, 40, 20), Moldura); // 2:1, mais baixa que a moldura
        Assert.Equal(60, f.Largura, 6);
        Assert.Equal(30, f.Altura, 6);
        Assert.True(f.X <= Moldura.X && f.Direita >= Moldura.Direita && f.Y <= Moldura.Y + 1e-9 && f.Inferior >= Moldura.Inferior - 1e-9);
    }

    [Fact]
    public void MoverFoto_NaoDeixaCantoVazio()
    {
        var foto = new Retangulo(0, 0, 80, 60);
        var r = Recorte.MoverFoto(foto, Moldura, 50, 50); // empurrou demais para baixo/direita
        Assert.Equal(10, r.X, 6);
        Assert.Equal(10, r.Y, 6);
        r = Recorte.MoverFoto(foto, Moldura, -100, -100);
        Assert.Equal(Moldura.Direita - 80, r.X, 6);
        Assert.Equal(Moldura.Inferior - 60, r.Y, 6);
    }

    [Fact]
    public void EscalarFoto_MantemAProporcao_ECantoOpostoParado()
    {
        var foto = new Retangulo(0, 0, 80, 60);
        var r = Recorte.EscalarFoto(foto, Moldura, LadosRecorte.Direita | LadosRecorte.Base, 40, 0, esticar: false);
        Assert.Equal(120, r.Largura, 6);
        Assert.Equal(90, r.Altura, 6);
        Assert.Equal(0, r.X, 6);
        Assert.Equal(0, r.Y, 6);
    }

    [Fact]
    public void EscalarFoto_NuncaFicaMenorQueAMoldura()
    {
        var foto = new Retangulo(0, 0, 80, 60);
        // Puxa o canto de cima/esquerda para dentro, muito: o canto parado (50+... ) fica, e a foto cobre até a borda.
        var r = Recorte.EscalarFoto(foto, Moldura, LadosRecorte.Esquerda | LadosRecorte.Topo, 200, 200, esticar: false);
        Assert.True(r.X <= Moldura.X + 1e-9 && r.Y <= Moldura.Y + 1e-9);
        Assert.Equal(80, r.Direita, 6);
        Assert.Equal(60, r.Inferior, 6);
        Assert.Equal(80.0 / 60, r.Largura / r.Altura, 6);
    }

    [Fact]
    public void EscalarFoto_ComShift_Estica()
    {
        var foto = new Retangulo(0, 0, 80, 60);
        var r = Recorte.EscalarFoto(foto, Moldura, LadosRecorte.Direita | LadosRecorte.Base, 20, -5, esticar: true);
        Assert.Equal(100, r.Largura, 6);
        Assert.Equal(55, r.Altura, 6);
        r = Recorte.EscalarFoto(foto, Moldura, LadosRecorte.Direita | LadosRecorte.Base, -70, 0, esticar: true);
        Assert.Equal(Moldura.Direita, r.Largura, 6); // parou ao cobrir a moldura
    }
}

public class RecorteDoQueApareceTests
{
    [Fact]
    public void FotoInteiraNaoGravaNada() =>
        Assert.Null(FotoPrint.Core.Recorte.DoQueAparece(new Retangulo(0, 0, 2000, 1000), 2000, 1000, 0, null));

    [Fact]
    public void CorteDoMeioViraFracao()
    {
        // 2000 × 1000 numa peça quadrada: aparece o meio (500..1500).
        var r = FotoPrint.Core.Recorte.DoQueAparece(new Retangulo(500, 0, 1000, 1000), 2000, 1000, 0, null)!.Value;
        Assert.Equal(0.25, r.X, 6); Assert.Equal(0, r.Y, 6); Assert.Equal(0.5, r.Largura, 6); Assert.Equal(1, r.Altura, 6);
    }

    [Fact]
    public void SomaAoRecorteQueJaHavia()
    {
        // Já recortada na metade da direita; agora aparece a metade de cima dela.
        var r = FotoPrint.Core.Recorte.DoQueAparece(new Retangulo(0, 0, 1000, 500), 1000, 1000, 0, new Retangulo(0.5, 0, 0.5, 1))!.Value;
        Assert.Equal(0.5, r.X, 6); Assert.Equal(0, r.Y, 6); Assert.Equal(0.5, r.Largura, 6); Assert.Equal(0.5, r.Altura, 6);
    }

    [Fact]
    public void FotoGiradaVoltaParaASemGiro()
    {
        // 2000 × 1000 girada 90° (fica 1000 × 2000); aparece a metade de cima da girada = metade da esquerda da original.
        var r = FotoPrint.Core.Recorte.DoQueAparece(new Retangulo(0, 0, 1000, 1000), 2000, 1000, 90, null)!.Value;
        Assert.Equal(0, r.X, 6); Assert.Equal(0, r.Y, 6); Assert.Equal(0.5, r.Largura, 6); Assert.Equal(1, r.Altura, 6);
    }
}
