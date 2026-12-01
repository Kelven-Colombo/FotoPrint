using FotoPrint.Core;

namespace FotoPrint.Core.Tests;

public class CatalogoTests
{
    private static readonly List<Papel> SoA4 = [Papel.A4];

    [Fact]
    public void NomeLivre_AcrescentaNumeroQuandoJaExiste()
    {
        Assert.Equal("10×15", Catalogo.NomeLivre("10×15", ["9×13"]));
        Assert.Equal("10×15 (2)", Catalogo.NomeLivre("10×15", ["10×15"]));
        Assert.Equal("10×15 (3)", Catalogo.NomeLivre(" 10×15 ", ["10×15", "10×15 (2)"]));
        Assert.Equal("Novo (2)", Catalogo.NomeLivre("Novo", ["NOVO"])); // ignora maiúsculas
    }

    [Fact]
    public void Duplicar_PresetDeFabrica_GeraCopiaEditavelEIndependente()
    {
        var fabrica = PresetsFabrica.Criar();
        var original = fabrica.Single(p => p.Nome == "10×15");
        var copia = Catalogo.Duplicar(original, fabrica.Select(p => p.Nome));

        Assert.False(copia.Protegido);
        Assert.Equal("10×15 (cópia)", copia.Nome);
        Assert.Equal(original.LarguraMm, copia.LarguraMm);

        copia.LarguraMm = 55;
        Assert.Equal(100, original.LarguraMm);
        Assert.True(original.Protegido);
    }

    [Fact]
    public void Clonar_CopiaTambemAConfigDoDriver()
    {
        var p = new Preset { Nome = "a", ConfigDriver = new ConfigDriver { Impressora = "EPSON", DevModeBase64 = "AAA" } };
        var c = p.Clonar();
        c.ConfigDriver!.Impressora = "Outra";
        Assert.Equal("EPSON", p.ConfigDriver.Impressora);
    }

    [Theory]
    [InlineData("", 100, 150, 0, "A4", "nome")]
    [InlineData("Existente", 100, 150, 0, "A4", "Já existe")]
    [InlineData("ok", 0, 150, 0, "A4", "maiores que zero")]
    [InlineData("ok", 1001, 150, 0, "A4", "máximo")]
    [InlineData("ok", 100, 150, -1, "A4", "espaçamento")]
    [InlineData("ok", 100, 150, 0, "Inexistente", "não está cadastrado")]
    public void ValidarPreset_RecusaDadosInvalidos(string nome, double l, double a, double esp, string papel, string trecho)
    {
        var p = new Preset { Nome = nome, LarguraMm = l, AlturaMm = a, EspacamentoMm = esp, Papel = papel };
        var outros = new[] { new Preset { Nome = "existente" } };
        var erro = Catalogo.ValidarPreset(p, outros, SoA4);
        Assert.NotNull(erro);
        Assert.Contains(trecho, erro, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ValidarPreset_AceitaPresetValido()
    {
        var p = new Preset { Nome = "Polaroid", LarguraMm = 88, AlturaMm = 107, EspacamentoMm = 2, Papel = "a4" };
        Assert.Null(Catalogo.ValidarPreset(p, PresetsFabrica.Criar(), SoA4));
    }

    [Fact]
    public void EmRetrato_DeixaOPapelSempreEmPe()
    {
        Assert.Equal(new Papel("10x15", 100, 150), Catalogo.EmRetrato(new Papel("10x15", 150, 100)));
        Assert.Equal(Papel.A4, Catalogo.EmRetrato(Papel.A4));
    }

    [Fact]
    public void BuscarPapel_DesconhecidoVoltaParaA4()
    {
        var papeis = new List<Papel> { Papel.A4, new("Foto 10x15", 100, 150) };
        Assert.Equal(150, Catalogo.BuscarPapel("foto 10x15", papeis).AlturaMm);
        Assert.Equal(Papel.A4, Catalogo.BuscarPapel("sumiu", papeis));
    }

    [Fact]
    public void Mesclar_RenomeiaRepetidosEAjustaPapelComMesmoNomeETamanhoDiferente()
    {
        var presets = PresetsFabrica.Criar();
        var papeis = new List<Papel> { Papel.A4, new("Foto", 100, 150) };
        var pacote = new PacotePresets
        {
            Papeis = [new Papel("Foto", 130, 180), new Papel("A4", 210, 297), new Papel("Largo", 300, 200)],
            Presets =
            [
                new Preset { Nome = "10×15", Categoria = "Fotos", LarguraMm = 100, AlturaMm = 150, Papel = "Foto" },
                new Preset { Nome = "Etiqueta", Categoria = "", LarguraMm = 40, AlturaMm = 20, Papel = "Largo" },
                new Preset { Nome = "Sem papel", LarguraMm = 40, AlturaMm = 20, Papel = "Nao existe" },
                new Preset { Nome = "Inválido", LarguraMm = 0, AlturaMm = 20 },
            ],
        };

        var r = Catalogo.Mesclar(presets, papeis, pacote);

        Assert.Equal(3, r.Presets);
        Assert.Equal(2, r.Papeis); // "Foto (2)" e "Largo"; o A4 igual é ignorado
        Assert.Contains(papeis, p => p.Nome == "Foto (2)" && p.LarguraMm == 130);
        Assert.Contains(papeis, p => p.Nome == "Largo" && p.LarguraMm == 200 && p.AlturaMm == 300);

        var foto = presets.Single(p => p.Nome == "10×15 (2)");
        Assert.Equal("Foto (2)", foto.Papel);
        Assert.False(foto.Protegido);
        Assert.Equal(Catalogo.CategoriaPadrao, presets.Single(p => p.Nome == "Etiqueta").Categoria);
        Assert.Equal("A4", presets.Single(p => p.Nome == "Sem papel").Papel);
        Assert.DoesNotContain(presets, p => p.Nome == "Inválido");
    }
}
