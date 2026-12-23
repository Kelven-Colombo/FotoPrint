using System.Globalization;
using System.Text;

namespace FotoPrint.Core;

/// <summary>
/// Busca do "Procurar uma ferramenta" (Ctrl+K): sem acento, sem diferença de maiúscula, com × igual a x e vírgula igual
/// a ponto. Todas as palavras digitadas precisam aparecer; quem casa pelo nome vem antes de quem casa pelas palavras extras.
/// </summary>
public static class BuscaDeAcoes
{
    public static string Normalizar(string texto)
    {
        var sb = new StringBuilder();
        foreach (char c in texto.ToLowerInvariant().Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            sb.Append(c switch { '×' => 'x', ',' => '.', '-' or '/' or '|' => ' ', _ => c });
        }
        // "10 x 15" e "10x15" são a mesma medida.
        return System.Text.RegularExpressions.Regex.Replace(sb.ToString(), @"(?<=\d)\s*x\s*(?=\d)", "x").Trim();
    }

    /// <summary>0 = não casa; quanto maior, mais em cima na lista.</summary>
    public static int Pontuar(string busca, string nome, string palavras)
    {
        var termos = Normalizar(busca).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (termos.Length == 0) return 1;
        string n = " " + Normalizar(nome), p = " " + Normalizar(palavras);
        int pontos = 0;
        foreach (var t in termos)
        {
            if (n.StartsWith(" " + t, StringComparison.Ordinal)) pontos += 8;
            else if (n.Contains(" " + t, StringComparison.Ordinal)) pontos += 6;
            else if (p.Contains(" " + t, StringComparison.Ordinal)) pontos += 3;
            else if (t.Length >= 3 && (n + p).Contains(t, StringComparison.Ordinal)) pontos += 1;
            else return 0;
        }
        return pontos;
    }
}
