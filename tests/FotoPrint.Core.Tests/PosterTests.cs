using FotoPrint.Core;

namespace FotoPrint.Core.Tests;

public class PosterTests
{
    private const double Prec = 1e-6;
    private static readonly Margens Tres = Margens.Iguais(3);

    [Fact]
    public void Planejar2x2_EmPe_TamanhoEFolhasComSobreposicao()
    {
        // Área de impressão 204 × 291; sobreposição 10 → passo 194 × 281.
        var p = MotorPoster.Planejar(3980, 5720, Papel.A4, Tres, 2, 2, deitada: false, 10, Encaixe.Ajustar)!;
        Assert.Equal(398, p.LarguraMm, Prec);
        Assert.Equal(572, p.AlturaMm, Prec);
        Assert.Equal(["A1", "A2", "B1", "B2"], p.Folhas.Select(f => f.Nome).ToArray());
        Assert.Equal(new Retangulo(194, 0, 204, 291), p.Folhas[1].Regiao);
        Assert.Equal(new Retangulo(0, 281, 204, 291), p.Folhas[2].Regiao);
        // A foto tem a mesma proporção do pôster: ocupa tudo.
        Assert.Equal(new Retangulo(0, 0, 398, 572), p.AreaImagem);
    }

    [Fact]
    public void RecorteDaFolha_PegaOPedacoCertoDaFoto()
    {
        var p = MotorPoster.Planejar(3980, 5720, Papel.A4, Tres, 2, 2, false, 10, Encaixe.Ajustar)!; // 10 px por mm
        var (origem, destino) = MotorPoster.RecorteDaFolha(p, p.Folhas[1])!.Value; // A2
        Assert.Equal(new Retangulo(1940, 0, 2040, 2910), origem);
        Assert.Equal(new Retangulo(3, 3, 204, 291), destino); // ocupa toda a área de impressão
    }

    [Fact]
    public void RecorteDaFolha_FotoNaoChega_Nulo()
    {
        // Foto bem deitada num pôster em pé, sem cortar: sobra branco em cima e embaixo.
        var p = MotorPoster.Planejar(4000, 1000, Papel.A4, Tres, 1, 3, false, 0, Encaixe.Ajustar)!;
        Assert.Null(MotorPoster.RecorteDaFolha(p, p.Folhas[0]));   // A1: só branco
        Assert.NotNull(MotorPoster.RecorteDaFolha(p, p.Folhas[1])); // B1: o meio, com a foto
    }

    [Fact]
    public void FolhaDeitada_GiraPapelEMargens()
    {
        var m = new Margens(2.8, 2.8, 3.2, 3.1);
        Assert.Equal(new Margens(2.8, 3.2, 3.1, 2.8), MotorPoster.Girar(m));
        var p = MotorPoster.Planejar(1000, 1000, Papel.A4, m, 1, 1, deitada: true, 0, Encaixe.Ajustar)!;
        Assert.Equal(297, p.PapelFolha.LarguraMm, Prec);
        Assert.Equal(new Retangulo(2.8, 3.2, 297 - 2.8 - 3.1, 210 - 3.2 - 2.8), p.AreaImpressao);
    }

    [Fact]
    public void Automatico_FotoDeitada_UsaMaisColunasQueLinhas()
    {
        var p = MotorPoster.PlanejarAutomatico(6000, 4000, Papel.A4, Tres, 2, 3, 10, Encaixe.Ajustar)!;
        Assert.True(p.LarguraMm > p.AlturaMm);
        Assert.Equal(6, p.Folhas.Count);
        Assert.True(p.AreaImagem.Largura > p.AreaImagem.Altura);
    }

    [Fact]
    public void PorTamanho_60cmDeLargura_MenorNumeroDeFolhas()
    {
        // Foto 3:4 com 60 cm de largura → 80 cm de altura.
        // Em pé (passo 194 × 281): 4 × 3 = 12 folhas; deitada (passo 281 × 194): 3 × 5 = 15. Fica com 12.
        var p = MotorPoster.PorTamanho(3000, 4000, Papel.A4, Tres, 600, 10)!;
        Assert.False(p.FolhaDeitada);
        Assert.Equal((4, 3), (p.Colunas, p.Linhas));
        Assert.Equal(600, p.AreaImagem.Largura, Prec);
        Assert.Equal(800, p.AreaImagem.Altura, Prec);
        Assert.True(p.AreaImagem.Largura <= p.LarguraMm + Prec && p.AreaImagem.Altura <= p.AlturaMm + Prec);
    }

    [Fact]
    public void SobreposicaoMaiorQueAFolha_Nulo() =>
        Assert.Null(MotorPoster.Planejar(1000, 1000, Papel.A4, Tres, 2, 2, false, 300, Encaixe.Ajustar));

    [Fact]
    public void PresetsPoster_DeFabrica()
    {
        var todos = PresetsPoster.Criar();
        Assert.Equal([2, 4, 6, 9, 12, 16], todos.Select(p => p.Folhas).ToArray());
    }
}
