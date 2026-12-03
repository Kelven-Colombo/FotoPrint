namespace FotoPrint.Core;

/// <summary>Monta a fila de peças e divide em páginas.</summary>
public static class Fila
{
    /// <summary>
    /// Cada imagem aparece (cópias × multiplicador) vezes, na ordem da lista,
    /// com as cópias da mesma imagem juntas.
    /// </summary>
    public static List<T> Montar<T>(IEnumerable<(T Item, int Copias)> itens, int multiplicador)
    {
        int mult = Math.Max(1, multiplicador);
        var fila = new List<T>();
        foreach (var (item, copias) in itens)
        {
            int total = Math.Max(0, copias) * mult;
            for (int i = 0; i < total; i++)
                fila.Add(item);
        }
        return fila;
    }

    /// <summary>Divide a fila em páginas de até <paramref name="porFolha"/> peças (imagens misturadas).</summary>
    public static List<List<T>> Paginar<T>(IReadOnlyList<T> fila, int porFolha)
    {
        if (porFolha <= 0 || fila.Count == 0) return [];
        return fila.Chunk(porFolha).Select(c => c.ToList()).ToList();
    }

    /// <summary>
    /// O contrário do <see cref="Montar{T}"/> (com multiplicador 1): junta as peças seguidas da mesma foto numa
    /// entrada com N cópias. Se a mesma foto aparece de novo mais adiante (separada por outras), essa outra
    /// sequência vira uma entrada nova, criada por <paramref name="clonar"/>.
    /// </summary>
    public static List<(T Item, int Copias)> Compactar<T>(IReadOnlyList<T> fila, Func<T, T> clonar) where T : class
    {
        var resultado = new List<(T Item, int Copias)>();
        var usados = new HashSet<T>(ReferenceEqualityComparer.Instance);
        int i = 0;
        while (i < fila.Count)
        {
            var atual = fila[i];
            int n = 1;
            while (i + n < fila.Count && ReferenceEquals(fila[i + n], atual)) n++;
            resultado.Add((usados.Add(atual) ? atual : clonar(atual), n));
            i += n;
        }
        return resultado;
    }

    public static int ContarPaginas(int totalPecas, int porFolha) =>
        porFolha <= 0 || totalPecas <= 0 ? 0 : (totalPecas + porFolha - 1) / porFolha;

    /// <summary>Quantas peças faltam para a última folha ficar cheia (0 se já está cheia ou não há peças).</summary>
    public static int PecasFaltando(int totalPecas, int porFolha) =>
        porFolha <= 0 || totalPecas <= 0 ? 0 : (porFolha - totalPecas % porFolha) % porFolha;

    /// <summary>
    /// Cópias a mais na última imagem para encher a última folha sem criar outra.
    /// Com multiplicador, cada cópia vira N peças; arredonda para baixo (nunca abre folha nova).
    /// </summary>
    public static int CopiasParaCompletar(int totalPecas, int porFolha, int multiplicador) =>
        PecasFaltando(totalPecas, porFolha) / Math.Max(1, multiplicador);
}
