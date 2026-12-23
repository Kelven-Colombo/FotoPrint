using FotoPrint.Core;

namespace FotoPrint.Core.Tests;

public class BuscaDeAcoesTests
{
    [Theory]
    [InlineData("poster", "Pôster")]
    [InlineData("MARGEM", "Margem de segurança")]
    [InlineData("10 x 15", "10×15")]
    [InlineData("10x15", "Foto 10 × 15")]
    [InlineData("5,5", "Círculo 5.5")]
    [InlineData("seg marg", "Margem de segurança")]
    public void Acha_sem_acento_e_sem_ligar_para_a_escrita(string busca, string nome) =>
        Assert.True(BuscaDeAcoes.Pontuar(busca, nome, "") > 0);

    [Fact]
    public void Todas_as_palavras_precisam_aparecer() =>
        Assert.Equal(0, BuscaDeAcoes.Pontuar("margem azul", "Margem de segurança", "borda"));

    [Fact]
    public void Nome_vem_antes_das_palavras_extras() =>
        Assert.True(BuscaDeAcoes.Pontuar("girar", "Girar a peça", "") > BuscaDeAcoes.Pontuar("girar", "Medida", "girar"));

    [Fact]
    public void Busca_vazia_mostra_tudo() => Assert.True(BuscaDeAcoes.Pontuar("  ", "Qualquer", "") > 0);
}
