using FotoPrint.Core;

namespace FotoPrint.Core.Tests;

public class EncaixeImagemTests
{
    private const double Prec = 1e-6;
    private static readonly Retangulo PecaEmPe = new(5, 73.5, 100, 150);

    [Fact]
    public void FotoDeitada_EmPecaEmPe_GiraEPreencheCortandoOExcesso()
    {
        // 4000 × 3000 girada vira 3000 × 4000 (proporção 0,75); a peça é 0,667 → corta nas laterais.
        var p = EncaixeImagem.Calcular(4000, 3000, PecaEmPe, Encaixe.Preencher, girarAuto: true);
        Assert.True(p.Girar90);
        Assert.Equal(PecaEmPe, p.Destino);
        Assert.Equal(4000 * 100.0 / 150.0, p.Origem.Largura, Prec);
        Assert.Equal(4000, p.Origem.Altura, Prec);
        Assert.Equal((3000 - 4000 * 100.0 / 150.0) / 2, p.Origem.X, Prec);
        Assert.Equal(0, p.Origem.Y, Prec);
    }

    [Fact]
    public void SemGiroAutomatico_NaoGira()
    {
        var p = EncaixeImagem.Calcular(4000, 3000, PecaEmPe, Encaixe.Preencher, girarAuto: false);
        Assert.False(p.Girar90);
        // Proporção da origem = proporção da peça.
        Assert.Equal(100.0 / 150.0, p.Origem.Largura / p.Origem.Altura, Prec);
    }

    [Fact]
    public void Ajustar_ImagemInteiraCentralizada_SobraBranco()
    {
        var p = EncaixeImagem.Calcular(1000, 1000, PecaEmPe, Encaixe.Ajustar, girarAuto: true);
        Assert.False(p.Girar90);
        Assert.Equal(new Retangulo(0, 0, 1000, 1000), p.Origem);
        Assert.Equal(new Retangulo(5, 73.5 + 25, 100, 100), p.Destino);
    }

    [Fact]
    public void PecaQuadrada_NuncaGira()
    {
        var circulo = new Retangulo(0, 0, 50, 50);
        Assert.False(EncaixeImagem.Calcular(4000, 3000, circulo, Encaixe.Preencher, true).Girar90);
    }

    [Theory]
    [InlineData(4000, 3000, 0, 90)]    // deitada em peça em pé: a automática deita 90°
    [InlineData(4000, 3000, 90, 180)]  // + 1 clique
    [InlineData(4000, 3000, 270, 0)]   // + 3 cliques = volta a 0
    [InlineData(3000, 4000, 0, 0)]     // em pé em peça em pé: nada
    [InlineData(3000, 4000, 90, 90)]
    public void RotacaoTotal_AutomaticaMaisAEscolhida(int l, int a, int usuario, int esperado) =>
        Assert.Equal(esperado, EncaixeImagem.RotacaoTotal(l, a, PecaEmPe, girarAuto: true, usuario));

    [Fact]
    public void CalcularComRotacao_GiraAsDimensoesAntesDeEncaixar()
    {
        // Foto em pé (3000 × 4000) girada 90° pelo usuário vira 4000 × 3000 numa peça em pé (100 × 150).
        var (pos, rot) = EncaixeImagem.CalcularComRotacao(3000, 4000, PecaEmPe, Encaixe.Preencher, true, 90);
        Assert.Equal(90, rot);
        Assert.Equal(3000, pos.Origem.Altura, Prec);                  // a altura vem dos 3000 px
        Assert.Equal(100.0 / 150.0, pos.Origem.Largura / pos.Origem.Altura, Prec);
        Assert.Equal((4000, 3000), EncaixeImagem.Girado(3000, 4000, 270));
        Assert.Equal((3000, 4000), EncaixeImagem.Girado(3000, 4000, 180));
    }

    [Fact]
    public void DpiEfetivo_ImagemDe1181pxEm10cm_DaPerto300()
    {
        var celula = new Retangulo(0, 0, 100, 100);
        var p = EncaixeImagem.Calcular(1181, 1181, celula, Encaixe.Preencher, true);
        Assert.Equal(300, EncaixeImagem.DpiEfetivo(p), 0);
    }
}
