namespace FotoPrint.Core;

/// <summary>
/// Margem no formato do Print &amp; Cut do Silhouette Studio: a área de corte fica a <see cref="InsetMm"/> da borda do
/// papel (o "Inserir" do Studio) e três cantos (em cima à esquerda, em cima à direita e embaixo à esquerda) são das
/// marcas de registro, onde nada pode ser impresso. O canto de baixo à direita fica livre.
/// Valores padrão = os do Studio (Inserir 1 cm, Comprimento 2 cm).
/// </summary>
public static class MarcasSilhouette
{
    public const double InsetPadraoMm = 10;
    public const double ComprimentoPadraoMm = 20;
    /// <summary>Folga entre a ponta da marca e a primeira peça (o sensor da máquina precisa de papel limpo em volta).</summary>
    public const double FolgaMm = 1;

    /// <summary>Lado da zona proibida de cada marca, medido a partir do canto do papel.</summary>
    public static double LadoZona(double insetMm, double comprimentoMm) => insetMm + comprimentoMm + FolgaMm;

    /// <summary>As três zonas das marcas (em mm a partir do canto do papel).</summary>
    public static IReadOnlyList<Retangulo> Zonas(Papel papel, double insetMm, double comprimentoMm)
    {
        double s = LadoZona(insetMm, comprimentoMm);
        return
        [
            new Retangulo(0, 0, s, s),
            new Retangulo(papel.LarguraMm - s, 0, s, s),
            new Retangulo(0, papel.AlturaMm - s, s, s),
        ];
    }

    /// <summary>As linhas das marcas como o Studio desenha (quadrado cheio em cima à esquerda, cantoneiras nos outros dois).</summary>
    public static (Retangulo Quadrado, IReadOnlyList<(double X1, double Y1, double X2, double Y2)> Linhas) Desenho(
        Papel papel, double insetMm, double comprimentoMm)
    {
        double i = insetMm, c = comprimentoMm, w = papel.LarguraMm, h = papel.AlturaMm;
        var quadrado = new Retangulo(i, i, 5, 5);
        return (quadrado,
        [
            (w - i - c, i, w - i, i), (w - i, i, w - i, i + c),       // em cima à direita
            (i, h - i - c, i, h - i), (i, h - i, i + c, h - i),       // embaixo à esquerda
        ]);
    }

    public static bool Toca(Retangulo r, IReadOnlyList<Retangulo>? zonas) =>
        zonas != null && zonas.Any(z => EdicaoPagina.Sobrepoe(r, z));
}
