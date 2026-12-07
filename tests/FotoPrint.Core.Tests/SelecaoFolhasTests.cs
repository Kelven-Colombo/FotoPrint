using FotoPrint.Core;
using Xunit;

namespace FotoPrint.Core.Tests;

public class SelecaoFolhasTests
{
    [Theory]
    [InlineData("", "0,1,2,3,4,5,6,7,8,9")]
    [InlineData("Todas", "0,1,2,3,4,5,6,7,8,9")]
    [InlineData("1-3, 5, 8", "0,1,2,4,7")]
    [InlineData("1 - 3 ; 5", "0,1,2,4")]
    [InlineData("5-3", "2,3,4")]
    [InlineData("8-", "7,8,9")]
    [InlineData("-2", "0,1")]
    [InlineData("2–4", "1,2,3")]
    [InlineData("3, 3, 1-3", "0,1,2")]
    [InlineData("10", "9")]
    public void Ler_Validos(string texto, string esperado)
    {
        var (folhas, erro) = SelecaoFolhas.Ler(texto, 10);
        Assert.Null(erro);
        Assert.Equal(esperado, string.Join(",", folhas!));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("11")]
    [InlineData("2-12")]
    [InlineData("a")]
    [InlineData("1-2-3")]
    [InlineData("-")]
    [InlineData(",")]
    public void Ler_Invalidos_DaoErro(string texto)
    {
        var (folhas, erro) = SelecaoFolhas.Ler(texto, 10);
        Assert.Null(folhas);
        Assert.False(string.IsNullOrWhiteSpace(erro));
    }

    [Fact]
    public void Descrever_JuntaIntervalos()
    {
        Assert.Equal("1–3, 5, 7, 8", SelecaoFolhas.Descrever([0, 1, 2, 4, 6, 7], 10));
        Assert.Equal("todas", SelecaoFolhas.Descrever([0, 1, 2], 3));
    }
}
