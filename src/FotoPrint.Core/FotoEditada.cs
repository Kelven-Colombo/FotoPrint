namespace FotoPrint.Core;

/// <summary>Contas da foto que voltou de um editor de fora (pode ter sido girada ou cortada lá).</summary>
public static class FotoEditada
{
    /// <summary>Mesma proporção, com folga para o arredondamento dos pixels.</summary>
    public static bool MesmaProporcao(double a, double b, double folga = 0.01) =>
        a > 0 && b > 0 && Math.Abs(a / b - 1) <= folga;

    /// <summary>
    /// Medida na folha depois da edição. Quadro que tinha a proporção da foto acompanha a proporção nova, ocupando a
    /// mesma área (girar 10 × 15 dá 15 × 10). Quadro de outra proporção (moldura, esticada, cortada) fica como está.
    /// </summary>
    public static (double Largura, double Altura) Medida(double largura, double altura, double proporcaoAntes, double proporcaoDepois)
    {
        if (largura <= 0 || altura <= 0 || proporcaoDepois <= 0) return (largura, altura);
        if (!MesmaProporcao(largura / altura, proporcaoAntes, 0.02) || MesmaProporcao(proporcaoAntes, proporcaoDepois)) return (largura, altura);
        double area = largura * altura;
        return (Math.Sqrt(area * proporcaoDepois), Math.Sqrt(area / proporcaoDepois));
    }
}
