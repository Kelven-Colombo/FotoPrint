using FotoPrint.Core;

namespace FotoPrint.Core.Tests;

public class MontagemPosterTests
{
    private const double Prec = 1e-6;
    private static readonly Margens Tres = Margens.Iguais(3);

    // Folha em pé: 204 × 291 mm úteis.
    private static QuadroPoster Quadro(int colunas, int linhas, bool deitada = false) =>
        QuadroPoster.De(MontagemPoster.Grade(Papel.A4, Tres, colunas, linhas, deitada)!);

    [Fact]
    public void DaFolha_OArranjoCresceInteiroNoMeioDoQuadro()
    {
        var area = new Retangulo(3, 3, 204, 291);
        var quadro = Quadro(1, 2, deitada: true); // 291 × 408
        var (tudo, s) = MontagemPoster.DaFolha(area, area, quadro);
        Assert.Equal(408d / 291, s, 6);
        Assert.Equal((291 - 204 * s) / 2, tudo.X, 6);
        var (a, _) = MontagemPoster.DaFolha(new Retangulo(13, 23, 50, 40), area, quadro);
        var (b, _) = MontagemPoster.DaFolha(new Retangulo(73, 23, 50, 40), area, quadro);
        Assert.Equal(60 * s, b.X - a.X, 6);
        Assert.Equal((50 * s, 40 * s), (a.Largura, a.Altura));
    }

    [Fact]
    public void AreaDaFolha_IncluiAFotoAteABordaSemSairDoPapel()
    {
        var r = MontagemPoster.AreaDaFolha(new Retangulo(6, 6, 198, 285), [new Retangulo(-10, 50, 100, 100)], 210, 297);
        Assert.Equal(new Retangulo(0, 6, 204, 285), r);
    }

    [Fact]
    public void Grade_2x1_TemOTamanhoDasFolhasEmendadas()
    {
        var g = MontagemPoster.Grade(Papel.A4, Tres, 2, 1, deitada: false)!;
        Assert.Equal((408d, 291d), (g.LarguraMm, g.AlturaMm));
        Assert.Equal(["A1", "A2"], g.Folhas.Select(f => f.Nome).ToArray());
        Assert.Equal(new Retangulo(204, 0, 204, 291), g.Folhas[1].Regiao);
    }

    [Theory]
    [InlineData(3000, 4000, false)]
    [InlineData(3000, 4000, true)]
    [InlineData(4000, 3000, false)]
    [InlineData(4000, 3000, true)]
    public void LugarDaFoto_UmaFotoFicaIgualAoPosterAutomatico(int l, int a, bool cortar)
    {
        var plano = MotorPoster.PlanejarAutomatico(l, a, Papel.A4, Tres, 2, 1, 0, cortar ? Encaixe.Preencher : Encaixe.Ajustar)!;
        var r = MontagemPoster.LugarDaFoto(QuadroPoster.De(plano), l, a, cortar);
        Assert.Equal(plano.AreaImagem.X, r.X, 4);
        Assert.Equal(plano.AreaImagem.Y, r.Y, 4);
        Assert.Equal(plano.AreaImagem.Largura, r.Largura, 4);
        Assert.Equal(plano.AreaImagem.Altura, r.Altura, 4);
    }

    [Fact]
    public void LugarDaFoto_PelaLargura_IgualAoPosterPorTamanho()
    {
        var plano = MotorPoster.PorTamanho(3000, 4000, Papel.A4, Tres, 600, 0)!;
        var r = MontagemPoster.LugarDaFoto(QuadroPoster.De(plano), 3000, 4000, cortar: false, 600);
        Assert.Equal(plano.AreaImagem.X, r.X, 4);
        Assert.Equal(600, r.Largura, 4);
        Assert.Equal(800, r.Altura, 4);
    }

    [Fact]
    public void EhLugarDaFoto_SoEnquantoNinguemMexeu()
    {
        var q = Quadro(2, 2);
        var lugar = MontagemPoster.LugarDaFoto(q, 3, 4, cortar: false);
        Assert.True(MontagemPoster.EhLugarDaFoto(lugar, q, 3, 4, false));
        Assert.True(MontagemPoster.EhLugarDaFoto(new Retangulo(0, 0, q.LarguraMm, q.AlturaMm), q, 3, 4, false));
        Assert.False(MontagemPoster.EhLugarDaFoto(lugar with { X = lugar.X + 5 }, q, 3, 4, false));
        var menor = MontagemPoster.LugarDaFoto(q, 3, 4, cortar: false, 200);
        Assert.False(MontagemPoster.EhLugarDaFoto(menor, q, 3, 4, false));
        Assert.True(MontagemPoster.EhLugarDaFoto(menor, q, 3, 4, true));
        Assert.False(MontagemPoster.EhLugarDaFoto(menor with { Altura = menor.Altura + 20 }, q, 3, 4, true)); // esticada
    }

    [Fact]
    public void Reencaixar_DobroDoTamanho_TudoDobraEDeOutraFormaFicaNoMeio()
    {
        var r = MontagemPoster.Reencaixar(new Retangulo(10, 20, 100, 50), Quadro(1, 1), Quadro(2, 2));
        Assert.Equal(new Retangulo(20, 40, 200, 100), r);
        // De 1 × 1 para 2 × 1: mesma altura, então não cresce; só vai para o meio (sobram 102 mm de cada lado).
        var lado = MontagemPoster.Reencaixar(new Retangulo(10, 20, 100, 50), Quadro(1, 1), Quadro(2, 1));
        Assert.Equal(new Retangulo(112, 20, 100, 50), lado);
    }

    [Fact]
    public void Arrumar_DuasFotosEmPeNo2x1_UmaEmCadaFolha()
    {
        var r = MontagemPoster.Arrumar([(204, 291), (204, 291)], Quadro(2, 1));
        Assert.Equal(new Retangulo(0, 0, 204, 291), r[0]);
        Assert.Equal(new Retangulo(204, 0, 204, 291), r[1]);
    }

    [Fact]
    public void Arrumar_NinguemSobrepoeNemSaiDoQuadro()
    {
        var q = Quadro(2, 2);
        var fotos = Enumerable.Range(0, 7).Select(i => i % 2 == 0 ? (3d, 4d) : (16d, 9d)).ToList();
        var r = MontagemPoster.Arrumar(fotos, q);
        Assert.Equal(7, r.Count);
        for (int i = 0; i < r.Count; i++)
        {
            Assert.True(r[i].X >= -Prec && r[i].Y >= -Prec && r[i].Direita <= q.LarguraMm + Prec && r[i].Inferior <= q.AlturaMm + Prec);
            Assert.Equal(fotos[i].Item1 / fotos[i].Item2, r[i].Largura / r[i].Altura, 6);
            for (int j = i + 1; j < r.Count; j++) Assert.False(EdicaoPagina.Sobrepoe(r[i], r[j]));
        }
        Assert.Empty(MontagemPoster.Arrumar([], q));
    }

    [Fact]
    public void LugarParaMaisUma_CabeNoQuadroEDesceACadaFoto()
    {
        var q = Quadro(2, 1);
        var a = MontagemPoster.LugarParaMaisUma(q, 3, 4, 1);
        var b = MontagemPoster.LugarParaMaisUma(q, 3, 4, 2);
        Assert.Equal(q.LarguraMm / 2, a.X + a.Largura / 2, 6);
        Assert.Equal(a.X + 10, b.X, 6);
        Assert.Equal(a.Y + 10, b.Y, 6);
    }

    [Fact]
    public void Recortar_AsFolhasJuntasCobremAFotoInteiraSemRepetir()
    {
        var g = MontagemPoster.Grade(Papel.A4, Tres, 2, 2, false)!;
        var origem = new Retangulo(0, 0, 3000, 2000);
        var destino = new Retangulo(50, 100, 300, 200);
        var partes = g.Folhas.Select(f => MontagemPoster.Recortar(origem, destino, f.Regiao)).OfType<(Retangulo Origem, Retangulo Destino)>().ToList();
        Assert.Equal(4, partes.Count);
        Assert.Equal(3000d * 2000, partes.Sum(p => p.Origem.Largura * p.Origem.Altura), 3);
        Assert.Equal(300d * 200, partes.Sum(p => p.Destino.Largura * p.Destino.Altura), 3);
        Assert.Null(MontagemPoster.Recortar(origem, new Retangulo(0, 0, 100, 100), g.Folhas[3].Regiao));
    }

    [Fact]
    public void Aparece_ContaOGiroEFotoEncostadaNaEmendaNaoEntraNaVizinha()
    {
        var g = MontagemPoster.Grade(Papel.A4, Tres, 2, 1, false)!;
        var foto = new Retangulo(0, 100, 204, 50); // termina bem na emenda
        Assert.True(MontagemPoster.Aparece(foto, 0, g.Folhas[0].Regiao));
        Assert.False(MontagemPoster.Aparece(foto, 0, g.Folhas[1].Regiao));
        var emPe = new Retangulo(150, 50, 40, 200);
        Assert.False(MontagemPoster.Aparece(emPe, 0, g.Folhas[1].Regiao));
        Assert.True(MontagemPoster.Aparece(emPe, 90, g.Folhas[1].Regiao));
    }

    [Fact]
    public void GradeQueCaiba_ArredondaParaCima()
    {
        var g = MontagemPoster.GradeQueCaiba(Papel.A4, Tres, false, 410, 291)!;
        Assert.Equal((3, 1), (g.Colunas, g.Linhas));
    }
}
