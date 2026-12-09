namespace FotoPrint.Core;

/// <summary>
/// Um espaço entre duas peças para desenhar (setinhas rosa, como no Canva), em mm.
/// Horizontal: vai de <see cref="Inicio"/> a <see cref="Fim"/> em X, na altura <see cref="Linha"/>; vertical: em Y, na posição X <see cref="Linha"/>.
/// </summary>
public readonly record struct Espaco(bool Horizontal, double Inicio, double Fim, double Linha)
{
    public double Tamanho => Fim - Inicio;
}

/// <summary>
/// Espaços iguais ao mover uma peça, como no Canva: ela gruda quando o espaço até a vizinha fica igual ao do outro
/// lado, ou igual a um espaço que já existe entre outras peças da folha (para fazer fileiras com espaço igual).
/// </summary>
public static class Espacos
{
    private const double Igual = 0.05; // mm: espaços "iguais" para desenhar

    /// <summary>
    /// Quanto deslocar para os espaços ficarem iguais (só nos eixos em que <paramref name="soltoX"/>/<paramref name="soltoY"/>
    /// = true, ou seja, que a guia de borda/centro não pegou), e quais espaços desenhar na posição final.
    /// </summary>
    public static (double Dx, double Dy, List<Espaco> Marcas) Igualar(Retangulo movendo, IReadOnlyList<Retangulo> outras,
        double limiarMm, bool soltoX = true, bool soltoY = true)
    {
        double dx = soltoX ? Ajuste(movendo, outras, limiarMm, horizontal: true) : 0;
        double dy = soltoY ? Ajuste(movendo, outras, limiarMm, horizontal: false) : 0;
        var final = movendo with { X = movendo.X + dx, Y = movendo.Y + dy };
        var marcas = Marcas(final, outras, horizontal: true);
        marcas.AddRange(Marcas(final, outras, horizontal: false));
        return (dx, dy, marcas);
    }

    // ---- Tudo em "eixo": horizontal = X é o eixo, Y a faixa; vertical = troca. ----
    private static (double Ini, double Fim, double FaixaIni, double FaixaFim) Eixo(Retangulo r, bool horizontal) =>
        horizontal ? (r.X, r.Direita, r.Y, r.Inferior) : (r.Y, r.Inferior, r.X, r.Direita);

    private static bool MesmaFaixa(Retangulo a, Retangulo b, bool horizontal)
    {
        var (_, _, ai, af) = Eixo(a, horizontal);
        var (_, _, bi, bf) = Eixo(b, horizontal);
        return Math.Min(af, bf) - Math.Max(ai, bi) > 0.01;
    }

    /// <summary>A vizinha mais perto antes e depois da peça, na mesma faixa (sem sobrepor no eixo).</summary>
    private static (Retangulo? Antes, Retangulo? Depois) Vizinhas(Retangulo r, IReadOnlyList<Retangulo> outras, bool horizontal)
    {
        var (ini, fim, _, _) = Eixo(r, horizontal);
        Retangulo? antes = null, depois = null;
        double melhorAntes = double.MaxValue, melhorDepois = double.MaxValue;
        foreach (var o in outras)
        {
            if (!MesmaFaixa(r, o, horizontal)) continue;
            var (oi, of, _, _) = Eixo(o, horizontal);
            if (of <= ini + 0.01 && ini - of < melhorAntes) { melhorAntes = ini - of; antes = o; }
            else if (oi >= fim - 0.01 && oi - fim < melhorDepois) { melhorDepois = oi - fim; depois = o; }
        }
        return (antes, depois);
    }

    /// <summary>Espaços que já existem entre outras peças vizinhas (na mesma faixa, sem nada no meio).</summary>
    private static List<(Retangulo A, Retangulo B, double Tamanho)> EspacosExistentes(IReadOnlyList<Retangulo> outras, bool horizontal)
    {
        var lista = new List<(Retangulo, Retangulo, double)>();
        foreach (var a in outras)
        {
            var resto = outras.Where(o => o != a).ToList();
            if (Vizinhas(a, resto, horizontal).Depois is Retangulo b)
            {
                double t = Eixo(b, horizontal).Ini - Eixo(a, horizontal).Fim;
                if (t > 0.01) lista.Add((a, b, t));
            }
        }
        return lista;
    }

    private static double Ajuste(Retangulo r, IReadOnlyList<Retangulo> outras, double limiar, bool horizontal)
    {
        var (antes, depois) = Vizinhas(r, outras, horizontal);
        var (ini, fim, _, _) = Eixo(r, horizontal);
        double melhor = 0, menor = double.MaxValue;
        void Testar(double d)
        {
            if (Math.Abs(d) <= limiar && Math.Abs(d) < menor) { menor = Math.Abs(d); melhor = d; }
        }
        double tam = fim - ini;
        // No meio das duas vizinhas: espaço igual dos dois lados.
        if (antes is Retangulo a0 && depois is Retangulo d0)
        {
            double livre = Eixo(d0, horizontal).Ini - Eixo(a0, horizontal).Fim - tam;
            if (livre > 0.01) Testar(Eixo(a0, horizontal).Fim + livre / 2 - ini);
        }
        // Igual a um espaço que já existe entre outras peças.
        foreach (var (_, _, t) in EspacosExistentes(outras, horizontal))
        {
            if (antes is Retangulo a) Testar(Eixo(a, horizontal).Fim + t - ini);
            if (depois is Retangulo d) Testar(Eixo(d, horizontal).Ini - t - fim);
        }
        return melhor;
    }

    private static Espaco Marca(Retangulo a, Retangulo b, bool horizontal)
    {
        var (_, af, ai2, af2) = Eixo(a, horizontal);
        var (bi, _, bi2, bf2) = Eixo(b, horizontal);
        double meio = (Math.Max(ai2, bi2) + Math.Min(af2, bf2)) / 2; // no meio da parte em comum
        return new Espaco(horizontal, af, bi, meio);
    }

    /// <summary>Na posição final: os espaços da peça até as vizinhas que ficaram iguais a outro espaço (o dela ou das outras).</summary>
    private static List<Espaco> Marcas(Retangulo r, IReadOnlyList<Retangulo> outras, bool horizontal)
    {
        var marcas = new List<Espaco>();
        var (antes, depois) = Vizinhas(r, outras, horizontal);
        var proprios = new List<Espaco>();
        if (antes is Retangulo a) proprios.Add(Marca(a, r, horizontal));
        if (depois is Retangulo d) proprios.Add(Marca(r, d, horizontal));
        proprios.RemoveAll(e => e.Tamanho <= 0.01);
        if (proprios.Count == 0) return marcas;

        var existentes = EspacosExistentes(outras, horizontal).Select(x => Marca(x.A, x.B, horizontal)).ToList();
        foreach (var p in proprios)
        {
            var iguais = existentes.Where(e => Math.Abs(e.Tamanho - p.Tamanho) < Igual).ToList();
            bool doOutroLado = proprios.Any(o => o != p && Math.Abs(o.Tamanho - p.Tamanho) < Igual);
            if (iguais.Count == 0 && !doOutroLado) continue;
            if (!marcas.Contains(p)) marcas.Add(p);
            foreach (var e in iguais) if (!marcas.Contains(e)) marcas.Add(e);
        }
        return marcas;
    }
}
