using FotoPrint.Core;

namespace FotoPrint.Core.Tests;

public class MotorLayoutTests
{
    private const double Prec = 1e-6;

    private static Preset Fabrica(string nome) => PresetsFabrica.Criar().Single(p => p.Nome == nome);

    // Tabela de presets de fábrica do docs/ESPECIFICACAO.md: A4, margem física 0, espaçamento 0.
    [Theory]
    [InlineData("6×8", 9, 9)]
    [InlineData("9×13", 4, 4)]
    [InlineData("10×15", 2, 2)]
    [InlineData("13×18", 2, 2)]
    [InlineData("20×25", 1, 1)]
    [InlineData("Folha A4 inteira", 1, 1)]
    [InlineData("3×4", 36, 45)]   // peça 3,2 × 4,2: margem 6 mm (198 × 285) → 6 × 6; sem margem (210 × 297) deitada → 5 × 9
    [InlineData("5×9", 12, 12)]
    [InlineData("5×8", 12, 12)]
    [InlineData("6×10", 8, 8)]
    [InlineData("3×3", 54, 63)]
    [InlineData("4×4", 35, 35)]
    [InlineData("5×5", 20, 20)]
    [InlineData("6×6", 12, 12)]
    [InlineData("7×7", 8, 12)]
    [InlineData("8×8", 6, 6)]
    [InlineData("9×9", 6, 6)]
    [InlineData("10×10", 4, 4)]
    public void PresetsDeFabrica_QuantidadePorFolha(string nome, int comMargem, int semMargem)
    {
        var preset = Fabrica(nome);
        Assert.Equal(comMargem, MotorLayout.Calcular(preset, Papel.A4, Margens.Nenhuma, true).PorFolha);
        Assert.Equal(semMargem, MotorLayout.Calcular(preset, Papel.A4, Margens.Nenhuma, false).PorFolha);
    }

    [Fact]
    public void PresetsDeFabrica_SaoDezessete_TodosProtegidosComLinhaDeCorte()
    {
        var todos = PresetsFabrica.Criar();
        Assert.Equal(18, todos.Count);
        Assert.Contains(todos, p => p.Nome == PresetsFabrica.Inicial);
        Assert.All(todos, p =>
        {
            Assert.True(p.Protegido);
            Assert.False(p.LinhaCorte);
            Assert.Equal(Orientacao.Automatica, p.Orientacao);
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TamanhoDaPeca_NuncaMudaComAMargem(bool margem)
    {
        foreach (var p in PresetsFabrica.Criar().Where(p => !p.UsarAreaUtil))
        {
            var layout = MotorLayout.Calcular(p, Papel.A4, Margens.Nenhuma, margem);
            Assert.All(layout.Celulas, c =>
            {
                var lados = new[] { c.Largura, c.Altura }.Order().ToArray();
                var esperado = new[] { p.LarguraMm, p.AlturaMm }.Order().ToArray();
                Assert.Equal(esperado[0], lados[0], Prec);
                Assert.Equal(esperado[1], lados[1], Prec);
            });
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Celulas_FicamDentroDaAreaUtil_ESemSobreposicao(bool margem)
    {
        foreach (var p in PresetsFabrica.Criar())
        {
            var layout = MotorLayout.Calcular(p, Papel.A4, Margens.Nenhuma, margem);
            var area = layout.AreaUtil;
            foreach (var c in layout.Celulas)
            {
                Assert.True(c.X >= area.X - Medidas.Tolerancia, $"{p.Nome}: saiu pela esquerda");
                Assert.True(c.Y >= area.Y - Medidas.Tolerancia, $"{p.Nome}: saiu por cima");
                Assert.True(c.Direita <= area.Direita + Medidas.Tolerancia, $"{p.Nome}: saiu pela direita");
                Assert.True(c.Inferior <= area.Inferior + Medidas.Tolerancia, $"{p.Nome}: saiu por baixo");
            }
            for (int i = 0; i < layout.Celulas.Count; i++)
                for (int j = i + 1; j < layout.Celulas.Count; j++)
                {
                    var a = layout.Celulas[i];
                    var b = layout.Celulas[j];
                    bool sobrepoe = a.X < b.Direita - Prec && b.X < a.Direita - Prec
                                 && a.Y < b.Inferior - Prec && b.Y < a.Inferior - Prec;
                    Assert.False(sobrepoe, $"{p.Nome}: células {i} e {j} se sobrepõem");
                }
        }
    }

    [Fact]
    public void Foto10x15_ComMargem_PosicaoExataECentralizada()
    {
        var layout = MotorLayout.Calcular(Fabrica("10×15"), Papel.A4, Margens.Nenhuma, true);

        // Empate (2 em pé ou 2 deitadas): mantém a orientação do preset (em pé).
        Assert.False(layout.PecaGirada);
        Assert.Equal(2, layout.Colunas);
        Assert.Equal(1, layout.Linhas);
        // Área útil 204 × 291 a partir de (3, 3); grade 200 × 150 centralizada.
        Assert.Equal(new Retangulo(5, 73.5, 100, 150), layout.Celulas[0]);
        Assert.Equal(new Retangulo(105, 73.5, 100, 150), layout.Celulas[1]);
    }

    [Fact]
    public void Cartao6x10_ComMargem_DeitaAPecaPorqueCabeMais()
    {
        var layout = MotorLayout.Calcular(Fabrica("6×10"), Papel.A4, Margens.Nenhuma, true);
        Assert.True(layout.PecaGirada);
        Assert.Equal(100, layout.LarguraPecaMm, Prec);
        Assert.Equal(60, layout.AlturaPecaMm, Prec);
        Assert.Equal(2, layout.Colunas);
        Assert.Equal(4, layout.Linhas);
    }

    [Fact]
    public void Redondo7x7_SemMargem_EncaixeExatoOcupaALarguraToda()
    {
        var layout = MotorLayout.Calcular(Fabrica("7×7"), Papel.A4, Margens.Nenhuma, false);
        Assert.Equal(3, layout.Colunas);
        Assert.Equal(4, layout.Linhas);
        Assert.Equal(0, layout.Celulas[0].X, Prec);
        Assert.Equal(210, layout.Celulas[2].Direita, Prec);
        Assert.Equal((297 - 280) / 2.0, layout.Celulas[0].Y, Prec);
    }

    [Fact]
    public void EncaixeExato_ComErroDePontoFlutuante_AindaCabe()
    {
        // 0,1 + 0,2 em double dá 0,30000000000000004; o motor não pode perder a peça por isso.
        Assert.Equal(3, MotorLayout.Cabem(0.9, 0.1 + 0.2, 0));
        Assert.Equal(7, MotorLayout.Cabem(210, 30, 0));
        Assert.Equal(6, MotorLayout.Cabem(209.98, 30, 0)); // além da tolerância, não cabe
    }

    [Fact]
    public void MargemSeguranca_NaoSomaComAMargemFisica_UsaAMaior()
    {
        var fisica = Margens.Iguais(5);
        var area = MotorLayout.CalcularAreaUtil(Papel.A4, fisica, true);
        Assert.Equal(new Retangulo(5, 5, 200, 287), area);

        // 5×5: com 200 × 287 cabem 4 × 5 = 20. Se somasse (8 mm), seriam 3 × 5 = 15.
        Assert.Equal(20, MotorLayout.Calcular(Fabrica("5×5"), Papel.A4, fisica, true).PorFolha);
    }

    [Fact]
    public void Preset3x4_MargemDe6mm_GradeComecaA6mmDaBorda()
    {
        var layout = MotorLayout.Calcular(Fabrica("3×4"), Papel.A4, Margens.Iguais(3.2), true);
        Assert.Equal(new Retangulo(6, 6, 198, 285), layout.AreaUtil);
        Assert.All(layout.Celulas, c => Assert.True(c.X >= 6 - Prec && c.Direita <= 204 + Prec));
        Assert.Equal(32, layout.LarguraPecaMm, Prec); // 3,2 × 4,2 cm (folga para o alicate)
        Assert.Equal(42, layout.AlturaPecaMm, Prec);
    }

    [Fact]
    public void MargemPersonalizada_MaiorQueAFisica_PrevaleceMenorNao()
    {
        var p = new Preset { Nome = "t", LarguraMm = 50, AlturaMm = 50, MargemSegurancaMm = 10 };
        Assert.Equal(new Retangulo(10, 10, 190, 277), MotorLayout.Calcular(p, Papel.A4, Margens.Iguais(3), true).AreaUtil);
        p.MargemSegurancaMm = 1; // menor que a física (3): vale a física
        Assert.Equal(new Retangulo(3, 3, 204, 291), MotorLayout.Calcular(p, Papel.A4, Margens.Iguais(3), true).AreaUtil);
    }

    [Fact]
    public void MargemSegurancaDesligada_AindaRespeitaAMargemFisica()
    {
        var fisica = new Margens(3.2, 3.0, 3.4, 4.1);
        var area = MotorLayout.CalcularAreaUtil(Papel.A4, fisica, false);
        Assert.Equal(3.2, area.X, Prec);
        Assert.Equal(3.0, area.Y, Prec);
        Assert.Equal(210 - 3.2 - 3.4, area.Largura, Prec);
        Assert.Equal(297 - 3.0 - 4.1, area.Altura, Prec);
    }

    [Theory]
    [InlineData(true, 3, 3, 204, 291)]
    [InlineData(false, 0, 0, 210, 297)]
    public void FolhaInteira_UsaAAreaUtil(bool margem, double x, double y, double l, double a)
    {
        var layout = MotorLayout.Calcular(Fabrica("Folha A4 inteira"), Papel.A4, Margens.Nenhuma, margem);
        Assert.Single(layout.Celulas);
        Assert.Equal(new Retangulo(x, y, l, a), layout.Celulas[0]);
    }

    [Fact]
    public void Espacamento_EntraEntreAsPecasMasNaoNasBordas()
    {
        var p = new Preset { Nome = "t", LarguraMm = 50, AlturaMm = 50, EspacamentoMm = 2, Orientacao = Orientacao.Retrato };
        // 204 disponível: 4 × 50 + 3 × 2 = 206 > 204 → 3 colunas; 291: 5 × 50 + 4 × 2 = 258 → 5 linhas.
        var layout = MotorLayout.Calcular(p, Papel.A4, Margens.Nenhuma, true);
        Assert.Equal(3, layout.Colunas);
        Assert.Equal(5, layout.Linhas);
        Assert.Equal(52, layout.Celulas[1].X - layout.Celulas[0].X, Prec);
        Assert.Equal(50, layout.Celulas[0].Largura, Prec);
    }

    [Fact]
    public void OrientacaoFixa_Paisagem_DeitaMesmoCabendoMenos()
    {
        var p = new Preset { Nome = "t", LarguraMm = 60, AlturaMm = 80, Orientacao = Orientacao.Paisagem };
        var layout = MotorLayout.Calcular(p, Papel.A4, Margens.Nenhuma, true);
        Assert.Equal(80, layout.LarguraPecaMm, Prec);
        Assert.Equal(60, layout.AlturaPecaMm, Prec);
        Assert.Equal(8, layout.PorFolha);
    }

    [Fact]
    public void PecaMaiorQueOPapel_NenhumaCelula()
    {
        var p = new Preset { Nome = "t", LarguraMm = 300, AlturaMm = 400 };
        Assert.Equal(0, MotorLayout.Calcular(p, Papel.A4, Margens.Nenhuma, true).PorFolha);
    }
}
