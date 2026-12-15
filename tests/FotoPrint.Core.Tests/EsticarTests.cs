using FotoPrint.Core;
using Xunit;

namespace FotoPrint.Core.Tests;

public class EsticarTests
{
    private static readonly Retangulo Area = new(3, 3, 204, 291);

    [Fact]
    public void LadoDireito_SoMudaALargura()
    {
        var r = EdicaoPagina.Esticar(new Retangulo(10, 10, 100, 50), Bordas.Direita, 150, 999, Area);
        Assert.Equal(new Retangulo(10, 10, 140, 50), r);
    }

    [Fact]
    public void CantoSemProporcao_SegueOPonteiroNosDoisEixos()
    {
        var r = EdicaoPagina.Esticar(new Retangulo(10, 10, 100, 50), Bordas.Esquerda | Bordas.Cima, 30, 40, Area);
        Assert.Equal(new Retangulo(30, 40, 80, 20), r);
    }

    [Fact]
    public void NaoSaiDaAreaNemFicaMenorQue5mm()
    {
        var r = EdicaoPagina.Esticar(new Retangulo(10, 10, 100, 50), Bordas.Direita | Bordas.Baixo, 500, -100, Area);
        Assert.Equal(207, r.Direita, 6);
        Assert.Equal(5, r.Altura, 6);
    }

    [Fact]
    public void Grupo_CadaPecaEsticaNaMesmaEscala()
    {
        var grupo = new[] { new Retangulo(10, 10, 50, 50), new Retangulo(70, 10, 50, 50) };
        var r = EdicaoPagina.EsticarGrupo(grupo, Bordas.Direita, 230, 0, new Retangulo(0, 0, 300, 300));
        Assert.Equal(new Retangulo(10, 10, 100, 50), r[0]);
        Assert.Equal(new Retangulo(130, 10, 100, 50), r[1]);
    }

    [Fact]
    public void PecaGirada90_LarguraVaiNaVertical()
    {
        var moldura = new Retangulo(0, 0, 40, 20);              // deitada; girada 90° ocupa 20 × 40 na folha
        var caixa = EdicaoPagina.EnvolventeGirado(moldura, 90);
        var nova = caixa with { Altura = caixa.Altura * 2 };      // estica a altura da caixa
        var m = EdicaoPagina.MolduraPelaCaixaEsticada(moldura, 90, caixa, nova);
        Assert.Equal(80, m.Largura, 6);
        Assert.Equal(20, m.Altura, 6);
    }

    [Fact]
    public void FotoEsticada_OcupaAPecaInteiraSemGirar()
    {
        var celula = new Retangulo(0, 0, 150, 50);
        var (pos, rot) = EncaixeImagem.CalcularComRotacao(3000, 4000, celula, Encaixe.Esticar, girarAuto: true, 0);
        Assert.Equal(0, rot);                                    // foto em pé numa peça deitada: não vira sozinha
        Assert.Equal(new Retangulo(0, 0, 3000, 4000), pos.Origem);
        Assert.Equal(celula, pos.Destino);
    }

    [Fact]
    public void Simetrico_os_dois_lados_andam_igual_e_o_centro_fica()
    {
        var r = EdicaoPagina.EsticarSimetrico(new Retangulo(10, 10, 100, 50), Bordas.Direita, 90, 0, new Retangulo(-100, -100, 400, 400));
        Assert.Equal(30, r.X, 6);
        Assert.Equal(60, r.Largura, 6);
        Assert.Equal(10, r.Y, 6);
        Assert.Equal(50, r.Altura, 6);
    }

    [Fact]
    public void Simetrico_para_no_limite_do_lado_mais_perto()
    {
        // Puxa a esquerda 30 para fora; a direita só pode sair 5 (limite em 115) → os dois saem 5.
        var r = EdicaoPagina.EsticarSimetrico(new Retangulo(10, 10, 100, 50), Bordas.Esquerda, -20, 0, new Retangulo(-50, 0, 165, 100));
        Assert.Equal(5, r.X, 6);
        Assert.Equal(110, r.Largura, 6);
    }

    [Fact]
    public void Simetrico_nao_fica_menor_que_o_minimo()
    {
        var r = EdicaoPagina.EsticarSimetrico(new Retangulo(0, 0, 100, 40), Bordas.Baixo, 0, -50, new Retangulo(0, 0, 100, 40));
        Assert.Equal(5, r.Altura, 6);
        Assert.Equal(17.5, r.Y, 6);
    }
}
