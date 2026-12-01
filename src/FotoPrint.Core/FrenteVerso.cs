namespace FotoPrint.Core;

/// <summary>
/// Como o verso é virado no driver (Epson "Impressão frente e verso: Manual"):
/// <b>Longa</b> = união de margem longa (vira a folha como página de livro, em volta do lado comprido);
/// <b>Curta</b> = união de margem curta (vira como calendário, em volta do lado curto).
/// </summary>
public enum UniaoMargem { Longa, Curta }

/// <summary>
/// Correção do verso medida com a folha de calibração, em mm, no sistema da PÁGINA DO VERSO
/// (X para a direita e Y para baixo, olhando o verso). O verso é desenhado deslocado por (X, Y).
/// </summary>
public readonly record struct AjusteVerso(double XMm, double YMm);

/// <summary>Um ponto da folha de calibração: onde fica a cruz na frente e onde fica a régua no verso.</summary>
public readonly record struct PontoCalibracao(int Numero, double XFrente, double YFrente, double XVerso, double YVerso);

/// <summary>
/// Geometria do frente e verso (sem impressora): onde cada peça do verso fica para cair atrás da sua frente,
/// quando o verso precisa girar 180° e os pontos da folha de calibração.
/// </summary>
public static class FrenteVerso
{
    /// <summary>Alcance das réguas da folha de calibração (de −N a +N mm).</summary>
    public const double AlcanceReguaMm = 8;

    /// <summary>
    /// Ponto da frente → mesmo ponto visto no verso (coordenadas da página do verso).
    /// Margem longa espelha na horizontal; margem curta, na vertical.
    /// </summary>
    public static (double X, double Y) PontoNoVerso(double x, double y, Papel papel, UniaoMargem uniao) =>
        uniao == UniaoMargem.Longa ? (papel.LarguraMm - x, y) : (x, papel.AlturaMm - y);

    /// <summary>Moldura da frente → moldura do verso que fica exatamente atrás dela.</summary>
    public static Retangulo NoVerso(Retangulo r, Papel papel, UniaoMargem uniao) =>
        uniao == UniaoMargem.Longa
            ? r with { X = papel.LarguraMm - r.X - r.Largura }
            : r with { Y = papel.AlturaMm - r.Y - r.Altura };

    /// <summary>
    /// O verso precisa de 180° a mais? Regra dos cartões: o verso fica certo quando se vira o CARTÃO para o lado
    /// (como página de livro, em volta do "em pé" do cartão). Se a folha vira em volta do outro eixo do cartão,
    /// o verso sairia de cabeça para baixo e é girado 180°.
    /// </summary>
    /// <param name="rotacaoFrente">Rotação final da arte da frente na folha (0, 90, 180, 270).</param>
    public static bool VersoPrecisaGirar180(int rotacaoFrente, UniaoMargem uniao)
    {
        // Arte "em pé" na folha (0/180): o eixo vertical do cartão é o vertical da folha → margem longa = virar de lado.
        bool cartaoEmPe = EncaixeImagem.Normalizar(rotacaoFrente) % 180 == 0;
        return cartaoEmPe ? uniao == UniaoMargem.Curta : uniao == UniaoMargem.Longa;
    }

    /// <summary>
    /// Pontos da folha de calibração: 1 = centro (é o que vale), 2–5 = perto dos cantos (para ver se a folha
    /// entra torta). Afastados das bordas para a régua inteira caber na área imprimível.
    /// </summary>
    public static IReadOnlyList<PontoCalibracao> PontosCalibracao(Papel papel, UniaoMargem uniao)
    {
        double mx = 32, my = 36;
        var frente = new (int, double, double)[]
        {
            (1, papel.LarguraMm / 2, papel.AlturaMm / 2),
            (2, mx, my),
            (3, papel.LarguraMm - mx, my),
            (4, mx, papel.AlturaMm - my),
            (5, papel.LarguraMm - mx, papel.AlturaMm - my),
        };
        return frente.Select(p =>
        {
            var (xv, yv) = PontoNoVerso(p.Item2, p.Item3, papel, uniao);
            return new PontoCalibracao(p.Item1, p.Item2, p.Item3, xv, yv);
        }).ToList();
    }

    /// <summary>
    /// Folhas na ordem que o driver espera (frente 1, verso 1, frente 2, verso 2...).
    /// Cada par (frente, verso) vira <paramref name="copias"/> × <paramref name="multiplicador"/> cartões; na folha do
    /// verso, a peça <c>i</c> é o verso da peça <c>i</c> da frente (a posição é espelhada por <see cref="NoVerso"/>).
    /// </summary>
    public static List<List<T>> Paginar<T>(IEnumerable<(T Frente, T Verso, int Copias)> pares, int porFolha, int multiplicador)
    {
        var folhas = new List<List<T>>();
        if (porFolha <= 0) return folhas;
        var frentes = new List<T>();
        var versos = new List<T>();
        foreach (var (f, v, c) in pares)
            for (int i = 0; i < Math.Max(0, c) * Math.Max(1, multiplicador); i++) { frentes.Add(f); versos.Add(v); }
        for (int ini = 0; ini < frentes.Count; ini += porFolha)
        {
            int n = Math.Min(porFolha, frentes.Count - ini);
            folhas.Add(frentes.GetRange(ini, n));
            folhas.Add(versos.GetRange(ini, n));
        }
        return folhas;
    }
}
