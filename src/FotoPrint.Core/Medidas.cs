using System.Globalization;

namespace FotoPrint.Core;

/// <summary>Constantes e conversões de medida. O Core trabalha em mm; a tela mostra cm.</summary>
public static class Medidas
{
    /// <summary>Folga usada nas comparações "cabe / não cabe" (mm).</summary>
    public const double Tolerancia = 0.01;

    /// <summary>Margem de segurança aplicada quando a opção está ligada (mm).</summary>
    public const double MargemSegurancaMm = 3.0;

    public const double MmPorPolegada = 25.4;

    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    public static double CmParaMm(double cm) => cm * 10.0;

    public static double MmParaCm(double mm) => mm / 10.0;

    /// <summary>Ex.: 55 → "5,5"; 100 → "10".</summary>
    public static string FormatarCm(double mm) => Math.Round(MmParaCm(mm), 2).ToString("0.##", PtBr);

    /// <summary>Ex.: (100, 150) → "10 × 15 cm".</summary>
    public static string FormatarTamanhoCm(double larguraMm, double alturaMm) =>
        $"{FormatarCm(larguraMm)} × {FormatarCm(alturaMm)} cm";

    /// <summary>Converte centésimos de polegada (unidade do System.Drawing.Printing) em mm.</summary>
    public static double CentesimosDePolegadaParaMm(double valor) => valor / 100.0 * MmPorPolegada;

    public static double MmParaPolegadas(double mm) => mm / MmPorPolegada;
}
