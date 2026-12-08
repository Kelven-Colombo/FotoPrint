using System.Text.Json.Serialization;

namespace FotoPrint.Core;

public enum Formato { Retangulo, Circulo }

public enum Encaixe
{
    /// <summary>A imagem cobre a peça inteira; o excesso é cortado (centralizado).</summary>
    Preencher,
    /// <summary>A imagem aparece inteira, na proporção original; sobra branco.</summary>
    Ajustar,
    /// <summary>A imagem inteira é esticada até a peça (deformada, como puxar o lado de uma foto no Word).</summary>
    Esticar,
}

public enum Orientacao
{
    /// <summary>Testa a peça em pé e deitada e usa a que cabe mais por folha.</summary>
    Automatica,
    /// <summary>Peça em pé (lado maior na vertical).</summary>
    Retrato,
    /// <summary>Peça deitada (lado maior na horizontal).</summary>
    Paisagem,
}

/// <summary>Retângulo em mm (ou em pixels, quando indicado), origem no canto superior esquerdo.</summary>
public readonly record struct Retangulo(double X, double Y, double Largura, double Altura)
{
    public double Direita => X + Largura;
    public double Inferior => Y + Altura;
}

/// <summary>Margens de cada lado, em mm.</summary>
public readonly record struct Margens(double Esquerda, double Topo, double Direita, double Inferior)
{
    public static Margens Nenhuma => new(0, 0, 0, 0);

    public static Margens Iguais(double valor) => new(valor, valor, valor, valor);

    public double Maior => Math.Max(Math.Max(Esquerda, Direita), Math.Max(Topo, Inferior));

    /// <summary>Cada lado passa a ser pelo menos <paramref name="minimo"/> (usa o maior, não soma).</summary>
    public Margens NoMinimo(double minimo) => new(
        Math.Max(Esquerda, minimo), Math.Max(Topo, minimo),
        Math.Max(Direita, minimo), Math.Max(Inferior, minimo));
}

public sealed record Papel(string Nome, double LarguraMm, double AlturaMm)
{
    public static Papel A4 { get; } = new("A4", 210, 297);

    [JsonIgnore]
    public string Descricao => $"{Nome} ({Medidas.FormatarTamanhoCm(LarguraMm, AlturaMm)})";
}

/// <summary>Configuração do driver salva no preset (Fase 3).</summary>
public sealed class ConfigDriver
{
    public string Impressora { get; set; } = "";
    public string DevModeBase64 { get; set; } = "";
}

public sealed class Preset
{
    public string Nome { get; set; } = "";
    public string Categoria { get; set; } = "";
    public double LarguraMm { get; set; }
    public double AlturaMm { get; set; }
    /// <summary>A peça ocupa toda a área útil (preset "Folha A4 inteira").</summary>
    public bool UsarAreaUtil { get; set; }
    public Formato Formato { get; set; } = Formato.Retangulo;
    public Encaixe Encaixe { get; set; } = Encaixe.Preencher;
    public double EspacamentoMm { get; set; }
    /// <summary>Margem de segurança deste preset, em mm. Null = padrão (3 mm). Ex.: 3×4 usa 6 mm (alicate de corte).</summary>
    public double? MargemSegurancaMm { get; set; }
    public bool LinhaCorte { get; set; }
    public Orientacao Orientacao { get; set; } = Orientacao.Automatica;
    public bool GirarImagemAuto { get; set; } = true;
    public string Papel { get; set; } = "A4";
    public ConfigDriver? ConfigDriver { get; set; }
    /// <summary>Presets de fábrica. Nunca é salvo no JSON.</summary>
    [JsonIgnore]
    public bool Protegido { get; set; }

    /// <summary>Margem de segurança que vale para este preset (mm).</summary>
    [JsonIgnore]
    public double MargemSegurancaEfetivaMm => MargemSegurancaMm ?? Medidas.MargemSegurancaMm;

    /// <summary>Tamanho para mostrar na tela, sempre em cm.</summary>
    [JsonIgnore]
    public string DescricaoTamanho =>
        UsarAreaUtil ? "Folha inteira" : Medidas.FormatarTamanhoCm(LarguraMm, AlturaMm);

    /// <summary>Cópia independente (inclusive a configuração do driver).</summary>
    public Preset Clonar()
    {
        var c = (Preset)MemberwiseClone();
        c.ConfigDriver = ConfigDriver == null
            ? null
            : new ConfigDriver { Impressora = ConfigDriver.Impressora, DevModeBase64 = ConfigDriver.DevModeBase64 };
        return c;
    }

    /// <summary>Copia todos os campos editáveis de outro preset para este (mantém a mesma instância).</summary>
    public void CopiarDe(Preset o)
    {
        var c = o.Clonar();
        Nome = c.Nome;
        Categoria = c.Categoria;
        LarguraMm = c.LarguraMm;
        AlturaMm = c.AlturaMm;
        UsarAreaUtil = c.UsarAreaUtil;
        Formato = c.Formato;
        Encaixe = c.Encaixe;
        EspacamentoMm = c.EspacamentoMm;
        MargemSegurancaMm = c.MargemSegurancaMm;
        LinhaCorte = c.LinhaCorte;
        Orientacao = c.Orientacao;
        GirarImagemAuto = c.GirarImagemAuto;
        Papel = c.Papel;
        ConfigDriver = c.ConfigDriver;
        Protegido = c.Protegido;
    }
}
