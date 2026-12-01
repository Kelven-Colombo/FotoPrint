using FotoPrint.Core;

namespace FotoPrint.Core.Tests;

public sealed class ArmazenamentoTests : IDisposable
{
    private readonly string _pasta = Path.Combine(Path.GetTempPath(), "FotoPrintTestes", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_pasta, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    [Fact]
    public void PastaVazia_CarregaListasVaziasEConfigPadrao()
    {
        var arm = new Armazenamento(_pasta);
        Assert.Empty(arm.CarregarPresets());
        Assert.Empty(arm.CarregarPapeis());
        Assert.Null(arm.CarregarConfig().UltimoPreset);
        Assert.Empty(arm.Avisos);
    }

    [Fact]
    public void Presets_IdaEVolta_SemOsDeFabrica()
    {
        var arm = new Armazenamento(_pasta);
        var meu = new Preset
        {
            Nome = "3×4 documento",
            Categoria = "Documentos",
            LarguraMm = 30,
            AlturaMm = 40,
            Formato = Formato.Retangulo,
            Encaixe = Encaixe.Ajustar,
            EspacamentoMm = 2.5,
            Orientacao = Orientacao.Retrato,
            GirarImagemAuto = false,
            Papel = "Foto 10x15",
        };
        arm.SalvarPresets([.. PresetsFabrica.Criar(), meu]);

        var lidos = arm.CarregarPresets();
        var p = Assert.Single(lidos);
        Assert.Equal("3×4 documento", p.Nome);
        Assert.Equal("Documentos", p.Categoria);
        Assert.Equal(30, p.LarguraMm);
        Assert.Equal(Encaixe.Ajustar, p.Encaixe);
        Assert.Equal(2.5, p.EspacamentoMm);
        Assert.Equal(Orientacao.Retrato, p.Orientacao);
        Assert.False(p.GirarImagemAuto);
        Assert.Equal("Foto 10x15", p.Papel);
        Assert.False(p.Protegido);

        // Enums gravados como texto (o arquivo fica legível).
        var json = File.ReadAllText(Path.Combine(_pasta, Armazenamento.ArquivoPresets));
        Assert.Contains("\"Ajustar\"", json);
        Assert.Contains("3×4 documento", json); // "×" e acentos gravados como texto, não ×
        Assert.DoesNotContain("Protegido", json);
    }

    [Fact]
    public void Papeis_IdaEVolta_SemOA4_ESempreEmPe()
    {
        var arm = new Armazenamento(_pasta);
        arm.SalvarPapeis([Papel.A4, new Papel("Foto 10x15", 150, 100)]);
        var p = Assert.Single(arm.CarregarPapeis());
        Assert.Equal(new Papel("Foto 10x15", 100, 150), p);
    }

    [Fact]
    public void Config_IdaEVolta()
    {
        var arm = new Armazenamento(_pasta);
        arm.SalvarConfig(new ConfigApp { UltimoPreset = "10×15", UltimaImpressora = "EPSON L3250", TemaEscuro = true });
        var c = arm.CarregarConfig();
        Assert.Equal("10×15", c.UltimoPreset);
        Assert.Equal("EPSON L3250", c.UltimaImpressora);
        Assert.True(c.TemaEscuro);
    }

    [Fact]
    public void ArquivoCorrompido_EIgnoradoComAvisoECopia()
    {
        Directory.CreateDirectory(_pasta);
        File.WriteAllText(Path.Combine(_pasta, Armazenamento.ArquivoPresets), "{ isso não é json");
        var arm = new Armazenamento(_pasta);

        Assert.Empty(arm.CarregarPresets());
        Assert.Single(arm.Avisos);
        Assert.True(File.Exists(Path.Combine(_pasta, Armazenamento.ArquivoPresets + ".corrompido")));
    }

    [Fact]
    public void ExportarEImportar_IdaEVolta()
    {
        Directory.CreateDirectory(_pasta);
        var arquivo = Path.Combine(_pasta, "exportado.json");
        Armazenamento.Exportar(arquivo, new PacotePresets
        {
            Presets = [new Preset { Nome = "Polaroid", LarguraMm = 88, AlturaMm = 107, Papel = "Foto" }],
            Papeis = [new Papel("Foto", 100, 150)],
        });

        var pacote = Armazenamento.Importar(arquivo);
        Assert.Equal("Polaroid", Assert.Single(pacote.Presets).Nome);
        Assert.Equal("Foto", Assert.Single(pacote.Papeis).Nome);
    }

    [Fact]
    public void Importar_ArquivoQueNaoEJson_DaErroClaro()
    {
        Directory.CreateDirectory(_pasta);
        var arquivo = Path.Combine(_pasta, "lixo.json");
        File.WriteAllText(arquivo, "não sou json");
        Assert.Throws<InvalidDataException>(() => Armazenamento.Importar(arquivo));
    }
}
