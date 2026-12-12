using FotoPrint.Core;

namespace FotoPrint.Core.Tests;

public class FrenteVersoTests
{
    private static readonly Papel A4 = Papel.A4;

    [Fact]
    public void MargemLonga_EspelhaNaHorizontal()
    {
        var r = new Retangulo(10, 20, 50, 90);
        Assert.Equal(new Retangulo(150, 20, 50, 90), FrenteVerso.NoVerso(r, A4, UniaoMargem.Longa));
    }

    [Fact]
    public void MargemCurta_EspelhaNaVertical()
    {
        var r = new Retangulo(10, 20, 50, 90);
        Assert.Equal(new Retangulo(10, 187, 50, 90), FrenteVerso.NoVerso(r, A4, UniaoMargem.Curta));
    }

    [Theory]
    [InlineData(UniaoMargem.Longa)]
    [InlineData(UniaoMargem.Curta)]
    public void GradeDeCartoes_VersoOcupaAsMesmasCasas(UniaoMargem uniao)
    {
        // Grade centralizada é simétrica: o conjunto de casas do verso é o mesmo da frente (só muda quem fica onde).
        var preset = PresetsFabrica.Criar().Single(p => p.Nome == "5×9");
        var layout = MotorLayout.Calcular(preset, A4, Margens.Nenhuma, true);
        var versos = layout.Celulas.Select(c => FrenteVerso.NoVerso(c, A4, uniao)).ToList();
        foreach (var v in versos)
            Assert.Contains(layout.Celulas, c => Math.Abs(c.X - v.X) < 1e-9 && Math.Abs(c.Y - v.Y) < 1e-9);
    }

    [Theory]
    [InlineData(0, UniaoMargem.Longa, false)]   // cartão em pé, folha vira de lado: verso já fica certo
    [InlineData(0, UniaoMargem.Curta, true)]    // cartão em pé, folha vira por cima: verso de cabeça para baixo
    [InlineData(90, UniaoMargem.Longa, true)]   // cartão deitado na folha: o contrário
    [InlineData(90, UniaoMargem.Curta, false)]
    [InlineData(270, UniaoMargem.Longa, true)]
    [InlineData(180, UniaoMargem.Longa, false)]
    public void Verso180_DependeDaPosicaoDoCartaoEDaMargem(int rotacao, UniaoMargem uniao, bool esperado) =>
        Assert.Equal(esperado, FrenteVerso.VersoPrecisaGirar180(rotacao, uniao));

    [Theory]
    [InlineData(UniaoMargem.Longa)]
    [InlineData(UniaoMargem.Curta)]
    public void PontosDeCalibracao_ReguaInteiraDentroDaFolhaEEspelhada(UniaoMargem uniao)
    {
        var pontos = FrenteVerso.PontosCalibracao(A4, uniao);
        Assert.Equal(5, pontos.Count);
        Assert.Equal(1, pontos[0].Numero);
        Assert.Equal((105, 148.5), (pontos[0].XFrente, pontos[0].YFrente));
        foreach (var p in pontos)
        {
            Assert.Equal(FrenteVerso.PontoNoVerso(p.XFrente, p.YFrente, A4, uniao), (p.XVerso, p.YVerso));
            // Régua de ±8 mm + números: longe da borda (área imprimível da L3250 ~3 mm).
            Assert.InRange(p.XVerso, 20, A4.LarguraMm - 20);
            Assert.InRange(p.YVerso, 20, A4.AlturaMm - 20);
        }
    }

    [Fact]
    public void Paginar_FrenteEVersoIntercalados_ComAsMesmasPosicoes()
    {
        var folhas = FrenteVerso.Paginar(new[] { ("F1", "V1", 3), ("F2", "V2", 2) }, porFolha: 4, multiplicador: 1);
        Assert.Equal(4, folhas.Count); // frente 1, verso 1, frente 2, verso 2
        Assert.Equal(new[] { "F1", "F1", "F1", "F2" }, folhas[0]);
        Assert.Equal(new[] { "V1", "V1", "V1", "V2" }, folhas[1]);
        Assert.Equal(new[] { "F2" }, folhas[2]);
        Assert.Equal(new[] { "V2" }, folhas[3]);
    }

    [Fact]
    public void Paginar_ComMultiplicador()
    {
        var folhas = FrenteVerso.Paginar(new[] { ("F", "V", 5) }, porFolha: 10, multiplicador: 2);
        Assert.Equal(2, folhas.Count);
        Assert.Equal(10, folhas[0].Count);
        Assert.All(folhas[1], v => Assert.Equal("V", v));
    }

    [Fact]
    public void L3250_VemComACalibracaoDaLoja_EASalvaTemPrioridade()
    {
        var c = new ConfigApp();
        Assert.Equal(new AjusteVerso(-0.5, -0.25), c.VersoDe("EPSON79B028 (L3250 Series)", UniaoMargem.Longa));
        Assert.Equal(new AjusteVerso(0, -0.5), c.VersoDe("EPSON L3250 Series", UniaoMargem.Curta));
        Assert.Null(c.VersoDe("HP LaserJet", UniaoMargem.Longa));
        c.AjustesVerso[ConfigApp.ChaveVerso("EPSON L3250 Series", UniaoMargem.Longa)] = new AjusteVerso(1, 2);
        Assert.Equal(new AjusteVerso(1, 2), c.VersoDe("EPSON L3250 Series", UniaoMargem.Longa));
    }

    [Fact]
    public void PadraoL3250_ApagaCalibracoesAntigasUmaVez()
    {
        var c = new ConfigApp();
        c.AjustesVerso[ConfigApp.ChaveVerso("EPSON L3250 Series", UniaoMargem.Longa)] = new AjusteVerso(3, 3);
        c.AjustesVerso[ConfigApp.ChaveVerso("HP LaserJet", UniaoMargem.Longa)] = new AjusteVerso(1, 1);
        Assert.True(c.AplicarPadraoL3250());
        Assert.Equal(new AjusteVerso(-0.5, -0.25), c.VersoDe("EPSON L3250 Series", UniaoMargem.Longa));
        Assert.Equal(new AjusteVerso(1, 1), c.VersoDe("HP LaserJet", UniaoMargem.Longa));
        // Calibrada depois: vale a nova, e a troca não acontece de novo.
        c.AjustesVerso[ConfigApp.ChaveVerso("EPSON L3250 Series", UniaoMargem.Longa)] = new AjusteVerso(2, 2);
        Assert.False(c.AplicarPadraoL3250());
        Assert.Equal(new AjusteVerso(2, 2), c.VersoDe("EPSON L3250 Series", UniaoMargem.Longa));
    }
}
