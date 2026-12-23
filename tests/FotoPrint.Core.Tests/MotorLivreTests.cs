using FotoPrint.Core;

namespace FotoPrint.Core.Tests;

public class MotorLivreTests
{
    private static readonly Retangulo Area = MotorLayout.CalcularAreaUtil(Papel.A4, Margens.Nenhuma, true); // 3..207 × 3..294

    [Fact]
    public void UmaFoto_FicaCentralizada_NoTamanhoDela()
    {
        var folhas = MotorLivre.Empacotar([(100, 150)], Area, 0);
        var m = Assert.Single(Assert.Single(folhas).Molduras);
        Assert.Equal(new Retangulo(55, 73.5, 100, 150), m);
    }

    [Fact]
    public void FotosDeTamanhosDiferentes_LadoALado_SemSobrepor_EDentroDaArea()
    {
        var pecas = new List<(double, double)> { (100, 150), (60, 80), (90, 50), (150, 100), (30, 40) };
        var folhas = MotorLivre.Empacotar(pecas, Area, 2);
        var todas = folhas.SelectMany(f => f.Molduras.Select(m => (f, m))).ToList();
        Assert.Equal(pecas.Count, folhas.Sum(f => f.Indices.Count));
        foreach (var f in folhas)
        {
            foreach (var m in f.Molduras)
            {
                Assert.True(m.X >= Area.X - 1e-9 && m.Direita <= Area.Direita + 1e-9, $"fora na horizontal: {m}");
                Assert.True(m.Y >= Area.Y - 1e-9 && m.Inferior <= Area.Inferior + 1e-9, $"fora na vertical: {m}");
            }
            for (int i = 0; i < f.Molduras.Count; i++)
                for (int j = i + 1; j < f.Molduras.Count; j++)
                {
                    var a = f.Molduras[i]; var b = f.Molduras[j];
                    bool sobrepoe = a.X < b.Direita - 1e-9 && b.X < a.Direita - 1e-9 && a.Y < b.Inferior - 1e-9 && b.Y < a.Inferior - 1e-9;
                    Assert.False(sobrepoe, $"{a} sobrepõe {b}");
                }
        }
        // Cada peça mantém o seu tamanho.
        foreach (var f in folhas)
            for (int k = 0; k < f.Indices.Count; k++)
            {
                var (l, a) = pecas[f.Indices[k]];
                Assert.Equal(l, f.Molduras[k].Largura, 6);
                Assert.Equal(a, f.Molduras[k].Altura, 6);
            }
    }

    [Fact]
    public void NaoCabe_AbreFolhaNova_NaOrdemDaLista()
    {
        var folhas = MotorLivre.Empacotar([(150, 200), (150, 200), (50, 50)], Area, 0);
        Assert.Equal(2, folhas.Count);
        Assert.Equal([0], folhas[0].Indices);
        Assert.Equal([1, 2], folhas[1].Indices);
    }

    [Fact]
    public void MaiorQueAFolha_ReduzMantendoAProporcao()
    {
        var m = Assert.Single(Assert.Single(MotorLivre.Empacotar([(400, 300)], Area, 0)).Molduras);
        Assert.Equal(Area.Largura, m.Largura, 6);
        Assert.Equal(400.0 / 300, m.Largura / m.Altura, 6);
    }

    [Fact]
    public void Espacamento_EntrePecasDaMesmaLinha()
    {
        var f = Assert.Single(MotorLivre.Empacotar([(50, 50), (50, 50)], Area, 4));
        Assert.Equal(4, f.Molduras[1].X - f.Molduras[0].Direita, 6);
        Assert.Equal(f.Molduras[0].Y, f.Molduras[1].Y, 6);
    }
}

public class FolhasSeparadasTests
{
    private static readonly Retangulo Area = MotorLayout.CalcularAreaUtil(Papel.A4, Margens.Nenhuma, true);

    [Fact]
    public void PaginaSozinha_FicaNumaFolhaSoDela()
    {
        // Duas fotos pequenas, uma "página de PDF" pequena, mais uma foto: a página fica sozinha.
        var folhas = MotorLivre.Empacotar([(50, 50), (50, 50), (60, 80), (50, 50)], Area, 0, [false, false, true, false]);
        Assert.Equal(3, folhas.Count);
        Assert.Equal([0, 1], folhas[0].Indices);
        Assert.Equal([2], folhas[1].Indices);
        Assert.Equal([3], folhas[2].Indices);
    }

    [Fact]
    public void PaginasSeguidas_CadaUmaNaSuaFolha()
    {
        var folhas = MotorLivre.Empacotar([(210, 297), (210, 297), (100, 100)], Area, 0, [true, true, true]);
        Assert.Equal(3, folhas.Count);
        Assert.All(folhas, f => Assert.Single(f.Indices));
    }

    [Fact]
    public void SemMarcacao_JuntaComoAntes()
    {
        var folhas = MotorLivre.Empacotar([(50, 50), (60, 80), (50, 50)], Area, 0, null);
        Assert.Single(folhas);
    }

    [Fact]
    public void Compactar_JuntaSeguidas_EClonaQuandoAFotoReaparece()
    {
        var a = new Foto("a"); var b = new Foto("b");
        var r = Fila.Compactar([a, a, b, a, b, b], f => new Foto(f.Nome + "'"));
        Assert.Equal(4, r.Count);
        Assert.Same(a, r[0].Item); Assert.Equal(2, r[0].Copias);
        Assert.Same(b, r[1].Item); Assert.Equal(1, r[1].Copias);
        Assert.Equal("a'", r[2].Item.Nome); Assert.NotSame(a, r[2].Item); Assert.Equal(1, r[2].Copias);
        Assert.Equal("b'", r[3].Item.Nome); Assert.Equal(2, r[3].Copias);
    }

    [Fact]
    public void Compactar_DesfazOMontar()
    {
        var a = new Foto("a"); var b = new Foto("b");
        var fila = Fila.Montar([(a, 3), (b, 2)], 1);
        var r = Fila.Compactar(fila, f => new Foto("x"));
        Assert.Equal([(a, 3), (b, 2)], r);
    }

    [Fact]
    public void LugarLivre_UsaODesejadoSeEstiverLivre()
    {
        var r = EdicaoPagina.LugarLivre(new Retangulo(20, 20, 50, 50), Area, [new Retangulo(100, 100, 50, 50)]);
        Assert.Equal(new Retangulo(20, 20, 50, 50), r);
    }

    [Fact]
    public void LugarLivre_DesviaDaPecaQueJaEstaLa()
    {
        var ocupada = new Retangulo(20, 20, 50, 50);
        var r = EdicaoPagina.LugarLivre(new Retangulo(30, 30, 50, 50), Area, [ocupada]);
        Assert.NotNull(r);
        Assert.False(EdicaoPagina.Sobrepoe(r!.Value, ocupada));
        Assert.True(r.Value.X >= Area.X && r.Value.Direita <= Area.Direita + 0.01 && r.Value.Inferior <= Area.Inferior + 0.01);
    }

    [Fact]
    public void LugarLivre_FolhaCheia_DevolveNull()
    {
        Assert.Null(EdicaoPagina.LugarLivre(new Retangulo(30, 30, 50, 50), Area, [Area]));
    }

    [Fact]
    public void Juntar_CabeNoTamanhoDeAgora_NaoDiminui()
    {
        var r = MotorLivre.JuntarNumaFolha([(60, 80), (60, 80), (90, 60)], Area, 2)!.Value;
        Assert.Equal(1, r.Escala);
        Assert.Equal([0, 1, 2], r.Folha.Indices);
        Assert.Equal((90d, 60d), (Math.Round(r.Folha.Molduras[2].Largura, 6), Math.Round(r.Folha.Molduras[2].Altura, 6)));
    }

    [Fact]
    public void Juntar_NaoCabe_DiminuiTodasIgualSemSobrepor()
    {
        var pecas = new (double, double)[] { (190, 270), (100, 150), (150, 100) };
        var r = MotorLivre.JuntarNumaFolha(pecas, Area, 2)!.Value;
        Assert.InRange(r.Escala, 0.3, 0.99);
        Assert.Equal(3, r.Folha.Molduras.Count);
        for (int k = 0; k < 3; k++)
        {
            var m = r.Folha.Molduras[k];
            Assert.Equal(pecas[r.Folha.Indices[k]].Item1 * r.Escala, m.Largura, 3);
            Assert.Equal(pecas[r.Folha.Indices[k]].Item2 * r.Escala, m.Altura, 3);
            Assert.True(m.X >= Area.X - 0.01 && m.Y >= Area.Y - 0.01 && m.Direita <= Area.Direita + 0.01 && m.Inferior <= Area.Inferior + 0.01);
            for (int j = 0; j < k; j++) Assert.False(EdicaoPagina.Sobrepoe(m, r.Folha.Molduras[j]));
        }
    }

    [Fact]
    public void Juntar_SemPecas_DevolveNull() => Assert.Null(MotorLivre.JuntarNumaFolha([], Area, 2));

    private sealed record Foto(string Nome);
}
