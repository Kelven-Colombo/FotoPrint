namespace FotoPrint.Core;

/// <summary>Tamanho calculado pela quantidade: peça (na proporção pedida) e a grade que ela forma.</summary>
public readonly record struct ResultadoLivre(double LarguraMm, double AlturaMm, int Colunas, int Linhas);

/// <summary>
/// "Tamanho livre" da aba Fotos (o mesmo esquema do pôster): ou a pessoa digita a medida em cm,
/// ou diz quantas fotos quer por folha e o programa acha o maior tamanho que cabe.
/// </summary>
public static class TamanhoLivre
{
    /// <summary>Menor lado aceito para uma peça (abaixo disso não dá para cortar).</summary>
    public const double MinimoMm = 5;

    /// <summary>
    /// Maior peça com a proporção <paramref name="proporcao"/> (largura ÷ altura) de modo que caibam pelo menos
    /// <paramref name="quantidade"/> na área útil. Testa todas as grades e a peça em pé e deitada.
    /// A medida volta na proporção pedida (o motor de layout deita a peça se for preciso) e arredondada
    /// para BAIXO em 0,1 mm, para nunca faltar espaço. Null = não cabe.
    /// </summary>
    public static ResultadoLivre? PorQuantidade(Retangulo area, int quantidade, double proporcao, double espacamentoMm)
    {
        if (quantidade < 1 || proporcao <= 0 || double.IsNaN(proporcao) || area.Largura <= 0 || area.Altura <= 0)
            return null;
        double esp = Math.Max(0, espacamentoMm);

        ResultadoLivre? melhor = null;
        double melhorArea = 0;
        for (int cols = 1; cols <= quantidade; cols++)
        {
            int linhas = (quantidade + cols - 1) / cols;
            double celulaL = (area.Largura - (cols - 1) * esp) / cols;
            double celulaA = (area.Altura - (linhas - 1) * esp) / linhas;
            if (celulaL <= 0 || celulaA <= 0) continue;

            foreach (bool deitada in new[] { false, true })
            {
                // Proporção da peça como ela fica na folha.
                double p = deitada ? 1 / proporcao : proporcao;
                double l = Math.Min(celulaL, celulaA * p);
                double a = l / p;
                double areaPeca = l * a;
                if (areaPeca <= melhorArea + 1e-6) continue; // empate: fica a grade com menos colunas (a primeira)
                melhorArea = areaPeca;
                // Devolve na proporção pedida (largura ÷ altura = proporcao).
                var (pl, pa) = deitada ? (a, l) : (l, a);
                melhor = new ResultadoLivre(ParaBaixo(pl), ParaBaixo(pa), cols, linhas);
            }
        }
        if (melhor is not ResultadoLivre r || Math.Min(r.LarguraMm, r.AlturaMm) < MinimoMm) return null;
        return r;
    }

    private static double ParaBaixo(double mm) => Math.Floor(mm * 10 + 1e-9) / 10;
}
