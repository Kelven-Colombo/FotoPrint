namespace FotoPrint.Core;

/// <summary>
/// Quais folhas imprimir/exportar, como no Canva: "1-3, 5, 8" (números da tela, a partir de 1).
/// Aceita vírgula ou ponto e vírgula, traço comum ou "–", intervalo ao contrário ("5-3"), aberto ("5-" = da 5 até a
/// última; "-3" = da 1 até a 3) e espaços. Vazio ou "todas" = todas.
/// </summary>
public static class SelecaoFolhas
{
    /// <summary>
    /// Folhas escolhidas (índices a partir de 0, em ordem, sem repetir), ou o erro em português para mostrar na tela.
    /// </summary>
    public static (List<int>? Folhas, string? Erro) Ler(string? texto, int total)
    {
        if (total <= 0) return ([], null);
        var t = (texto ?? "").Trim().ToLowerInvariant();
        if (t is "" or "todas" or "tudo") return (Enumerable.Range(0, total).ToList(), null);

        var escolhidas = new SortedSet<int>();
        foreach (var parte0 in t.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var parte = parte0.Replace('–', '-').Replace('—', '-').Replace(" ", "");
            if (parte == "") continue;
            int a, b;
            int traco = parte.IndexOf('-');
            if (traco < 0)
            {
                if (!int.TryParse(parte, out a)) return (null, $"\"{parte0}\" não é um número de folha.");
                b = a;
            }
            else
            {
                string ini = parte[..traco], fim = parte[(traco + 1)..];
                if (fim.Contains('-')) return (null, $"\"{parte0}\" não é um intervalo (use, por exemplo, 2-5).");
                if (ini == "" && fim == "") return (null, "Falta o número da folha antes ou depois do traço.");
                if (ini == "") a = 1;
                else if (!int.TryParse(ini, out a)) return (null, $"\"{parte0}\" não é um intervalo de folhas.");
                if (fim == "") b = total;
                else if (!int.TryParse(fim, out b)) return (null, $"\"{parte0}\" não é um intervalo de folhas.");
                if (a > b) (a, b) = (b, a);
            }
            if (a < 1 || b > total)
                return (null, total == 1 ? "Só existe a folha 1." : $"As folhas vão de 1 a {total}.");
            for (int k = a; k <= b; k++) escolhidas.Add(k - 1);
        }
        if (escolhidas.Count == 0) return (null, "Escolha pelo menos uma folha.");
        return (escolhidas.ToList(), null);
    }

    /// <summary>Texto curto das folhas (índices a partir de 0): "1–3, 5"; todas = "todas".</summary>
    public static string Descrever(IReadOnlyList<int> folhas, int total)
    {
        if (folhas.Count == total && total > 0) return "todas";
        var partes = new List<string>();
        var ordem = folhas.Distinct().Order().ToList();
        for (int i = 0; i < ordem.Count;)
        {
            int j = i;
            while (j + 1 < ordem.Count && ordem[j + 1] == ordem[j] + 1) j++;
            partes.Add(j == i ? $"{ordem[i] + 1}" : j == i + 1 ? $"{ordem[i] + 1}, {ordem[j] + 1}" : $"{ordem[i] + 1}–{ordem[j] + 1}");
            i = j + 1;
        }
        return string.Join(", ", partes);
    }
}
