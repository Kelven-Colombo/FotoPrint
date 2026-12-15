namespace FotoPrint.App;

/// <summary>
/// Cor e espessura das linhas de corte (11/12/2026, pedido da loja): em volta das fotos e até a borda (refiladora).
/// Vale para a prévia, a impressão, o PDF e o PNG/JPEG. Guardado na configuração (vale para todas as janelas).
/// </summary>
static class EstiloCorte
{
    public static readonly Color CorPadrao = Color.FromArgb(190, 190, 190);
    public const double EspessuraPadraoMm = 0.1;
    /// <summary>Espessuras oferecidas (mm).</summary>
    public static readonly double[] Espessuras = [0.1, 0.2, 0.3, 0.5, 0.8];

    public static Color ContornoCor { get; set; } = CorPadrao;
    public static double ContornoMm { get; set; } = EspessuraPadraoMm;
    public static Color BordaCor { get; set; } = CorPadrao;
    public static double BordaMm { get; set; } = EspessuraPadraoMm;

    /// <summary>
    /// Linha impressa em volta da borda branca do adesivo (15/12/2026): branco sobre papel branco não aparece, então a
    /// borda ganha uma linha para cortar na tesoura. Cinza escuro de propósito: o "Traçar" do Silhouette Studio ignora o
    /// que é claro, e com a linha ele passa a traçar a borda inteira (não só a figura).
    /// </summary>
    public static readonly Color AdesivoCorPadrao = Color.FromArgb(90, 90, 90);
    public const double AdesivoMmPadrao = 0.2;
    public static bool AdesivoLinha { get; set; } = true;
    public static Color AdesivoCor { get; set; } = AdesivoCorPadrao;
    public static double AdesivoMm { get; set; } = AdesivoMmPadrao;

    public static void Carregar(Core.ConfigApp c)
    {
        ContornoCor = c.CorteContornoCor != 0 ? Color.FromArgb(c.CorteContornoCor) : CorPadrao;
        ContornoMm = c.CorteContornoMm > 0 ? c.CorteContornoMm : EspessuraPadraoMm;
        BordaCor = c.CorteBordaCor != 0 ? Color.FromArgb(c.CorteBordaCor) : CorPadrao;
        BordaMm = c.CorteBordaMm > 0 ? c.CorteBordaMm : EspessuraPadraoMm;
        AdesivoLinha = !c.AdesivoSemLinha;
        AdesivoCor = c.AdesivoCor != 0 ? Color.FromArgb(c.AdesivoCor) : AdesivoCorPadrao;
        AdesivoMm = c.AdesivoMm > 0 ? c.AdesivoMm : AdesivoMmPadrao;
    }

    public static void Guardar(Core.ConfigApp c)
    {
        c.CorteContornoCor = ContornoCor.ToArgb();
        c.CorteContornoMm = ContornoMm;
        c.CorteBordaCor = BordaCor.ToArgb();
        c.CorteBordaMm = BordaMm;
        c.AdesivoSemLinha = !AdesivoLinha;
        c.AdesivoCor = AdesivoCor.ToArgb();
        c.AdesivoMm = AdesivoMm;
    }

    public static string NomeEspessura(double mm) => mm switch
    {
        <= 0.1 => "Fininha",
        <= 0.2 => "Fina",
        <= 0.3 => "Média",
        <= 0.5 => "Grossa",
        _ => "Bem grossa",
    };
}
