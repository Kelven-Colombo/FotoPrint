using FotoPrint.Core;

namespace FotoPrint.Core.Tests;

public class FilaEMedidasTests
{
    [Fact]
    public void Montar_RepeteCopiasVezesMultiplicador_NaOrdem()
    {
        var fila = Fila.Montar([("A", 2), ("B", 1)], multiplicador: 3);
        Assert.Equal(["A", "A", "A", "A", "A", "A", "B", "B", "B"], fila);
    }

    [Fact]
    public void Paginar_MisturaImagensNaMesmaFolha()
    {
        var fila = Fila.Montar([("A", 3), ("B", 2)], 1);
        var paginas = Fila.Paginar(fila, porFolha: 2);
        Assert.Equal(3, paginas.Count);
        Assert.Equal(["A", "A"], paginas[0]);
        Assert.Equal(["A", "B"], paginas[1]);
        Assert.Equal(["B"], paginas[2]);
    }

    [Fact]
    public void Paginar_FilaVaziaOuPresetQueNaoCabe_SemPaginas()
    {
        Assert.Empty(Fila.Paginar(new List<string>(), 4));
        Assert.Empty(Fila.Paginar(["A"], 0));
        Assert.Equal(0, Fila.ContarPaginas(5, 0));
        Assert.Equal(3, Fila.ContarPaginas(5, 2));
    }

    [Theory]
    [InlineData(0, 9, 1, 0, 0)]    // sem peças: nada a completar
    [InlineData(9, 9, 1, 0, 0)]    // folha cheia
    [InlineData(5, 9, 1, 4, 4)]    // faltam 4 → +4 cópias
    [InlineData(14, 9, 1, 4, 4)]   // 2ª folha com 5 → faltam 4
    [InlineData(5, 9, 2, 4, 2)]    // ×2: +2 cópias = 4 peças
    [InlineData(6, 9, 2, 3, 1)]    // ×2: só dá +1 cópia (2 peças) sem abrir folha nova
    [InlineData(8, 9, 3, 1, 0)]    // ×3: não cabe nem 1 cópia
    [InlineData(5, 0, 1, 0, 0)]    // tamanho que não cabe na folha
    public void CompletarFolha(int total, int porFolha, int mult, int faltam, int copias)
    {
        Assert.Equal(faltam, Fila.PecasFaltando(total, porFolha));
        Assert.Equal(copias, Fila.CopiasParaCompletar(total, porFolha, mult));
        if (copias > 0)
            Assert.Equal(Fila.ContarPaginas(total, porFolha), Fila.ContarPaginas(total + copias * mult, porFolha));
    }

    [Theory]
    [InlineData(100, true)]
    [InlineData(149.9, true)]
    [InlineData(150, false)]
    [InlineData(300, false)]
    [InlineData(0, false)] // sem imagem: sem alerta
    public void ResolucaoBaixa_AbaixoDe150Dpi(double dpi, bool alerta) =>
        Assert.Equal(alerta, EncaixeImagem.ResolucaoBaixa(dpi));

    [Fact]
    public void ResolucaoBaixa_FotoDe600pxEm10x15_Alerta()
    {
        // 600 × 900 px em 10 × 15 cm ≈ 152 DPI (ok); 400 × 600 px ≈ 102 DPI (alerta).
        var celula = new Retangulo(0, 0, 100, 150);
        Assert.False(EncaixeImagem.ResolucaoBaixa(EncaixeImagem.DpiEfetivo(EncaixeImagem.Calcular(600, 900, celula, Encaixe.Preencher, true))));
        Assert.True(EncaixeImagem.ResolucaoBaixa(EncaixeImagem.DpiEfetivo(EncaixeImagem.Calcular(400, 600, celula, Encaixe.Preencher, true))));
    }

    [Theory]
    [InlineData(100, 150, "10 × 15 cm")]
    [InlineData(55, 90, "5,5 × 9 cm")]
    [InlineData(204, 291, "20,4 × 29,1 cm")]
    public void FormatarTamanhoCm(double l, double a, string esperado) =>
        Assert.Equal(esperado, Medidas.FormatarTamanhoCm(l, a));

    [Fact]
    public void Conversoes()
    {
        Assert.Equal(55, Medidas.CmParaMm(5.5), 9);
        Assert.Equal(25.4, Medidas.CentesimosDePolegadaParaMm(100), 9);
    }
}
