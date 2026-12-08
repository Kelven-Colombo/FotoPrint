namespace FotoPrint.Core;

/// <summary>Presets que vêm com o programa. Não podem ser editados, só duplicados.</summary>
public static class PresetsFabrica
{
    public const string Fotos = "Fotos";
    public const string Documentos = "Documentos";
    /// <summary>Preset em que o programa abre: folha inteira, foto sem cortes.</summary>
    public const string Inicial = "Folha A4 inteira";
    public const string CartaoDeVisita = "Cartão de visita";
    public const string Redondos = "Redondos";

    /// <summary>Cria uma lista nova (cópias independentes) dos presets de fábrica.</summary>
    public static List<Preset> Criar() =>
    [
        // Do maior para o menor, começando pela folha inteira (pedido da loja, 08/12/2026).
        new Preset
        {
            Nome = "Folha A4 inteira",
            Categoria = Fotos,
            LarguraMm = 210,
            AlturaMm = 297,
            UsarAreaUtil = true,
            Encaixe = Encaixe.Ajustar,
            Protegido = true,
        },
        Peca(Fotos, "20×25", 200, 250),
        Peca(Fotos, "13×18", 130, 180),
        Peca(Fotos, "10×15", 100, 150),
        Peca(Fotos, "9×13", 90, 130),
        Peca(Fotos, "6×8", 60, 80),

        // Foto 3×4 de documento: impressa com 3,2 × 4,2 cm (folga para o alicate cortar o 3×4 de dentro)
        // e margem de 6 mm para o alicate encaixar na borda da folha.
        Peca(Documentos, "3×4", 32, 42, margemSegurancaMm: 6),

        Peca(CartaoDeVisita, "5×9", 50, 90),
        Peca(CartaoDeVisita, "5×8", 50, 80),
        Peca(CartaoDeVisita, "6×10", 60, 100),

        Peca(Redondos, "3×3", 30, 30, Formato.Circulo),
        Peca(Redondos, "4×4", 40, 40, Formato.Circulo),
        Peca(Redondos, "5×5", 50, 50, Formato.Circulo),
        Peca(Redondos, "6×6", 60, 60, Formato.Circulo),
        Peca(Redondos, "7×7", 70, 70, Formato.Circulo),
        Peca(Redondos, "8×8", 80, 80, Formato.Circulo),
        Peca(Redondos, "9×9", 90, 90, Formato.Circulo),
        Peca(Redondos, "10×10", 100, 100, Formato.Circulo),
    ];

    private static Preset Peca(string categoria, string nome, double larguraMm, double alturaMm,
        Formato formato = Formato.Retangulo, double? margemSegurancaMm = null) => new()
    {
        MargemSegurancaMm = margemSegurancaMm,
        Nome = nome,
        Categoria = categoria,
        LarguraMm = larguraMm,
        AlturaMm = alturaMm,
        Formato = formato,
        Encaixe = Encaixe.Preencher,
        LinhaCorte = false,
        Orientacao = Orientacao.Automatica,
        Protegido = true,
    };
}
