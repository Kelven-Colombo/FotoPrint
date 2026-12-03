namespace FotoPrint.Core;

/// <summary>Lados que uma alça de recorte mexe (canto = dois lados).</summary>
[Flags]
public enum LadosRecorte
{
    Nenhum = 0,
    Esquerda = 1,
    Topo = 2,
    Direita = 4,
    Base = 8,
}

/// <summary>
/// Recorte de uma foto, como no Word. Guardado em fração da foto (0 a 1), na foto SEM a rotação escolhida
/// (já com a orientação EXIF): assim girar a foto depois não estraga o recorte.
/// </summary>
public static class Recorte
{
    /// <summary>A foto inteira (sem recorte).</summary>
    public static readonly Retangulo Inteira = new(0, 0, 1, 1);

    /// <summary>Recorte que não corta nada (ou quase nada) conta como "sem recorte".</summary>
    public static bool EhInteira(Retangulo r) =>
        r.X < 1e-4 && r.Y < 1e-4 && r.Direita > 1 - 1e-4 && r.Inferior > 1 - 1e-4;

    /// <summary>Mantém o recorte dentro da foto, com pelo menos 1% de cada lado.</summary>
    public static Retangulo Limitar(Retangulo r)
    {
        double x = Math.Clamp(r.X, 0, 0.99), y = Math.Clamp(r.Y, 0, 0.99);
        double l = Math.Clamp(r.Largura, 0.01, 1 - x), a = Math.Clamp(r.Altura, 0.01, 1 - y);
        return new Retangulo(x, y, l, a);
    }

    /// <summary>O mesmo recorte visto na foto girada <paramref name="graus"/> (0/90/180/270, horário).</summary>
    public static Retangulo Girar(Retangulo r, int graus) => EncaixeImagem.Normalizar(graus) switch
    {
        90 => new Retangulo(1 - r.Inferior, r.X, r.Altura, r.Largura),
        180 => new Retangulo(1 - r.Direita, 1 - r.Inferior, r.Largura, r.Altura),
        270 => new Retangulo(r.Y, 1 - r.Direita, r.Altura, r.Largura),
        _ => r,
    };

    /// <summary>Volta um recorte da foto girada para a foto sem giro.</summary>
    public static Retangulo Desgirar(Retangulo r, int graus) => Girar(r, 360 - EncaixeImagem.Normalizar(graus));

    /// <summary>O recorte em pixels de uma foto <paramref name="largura"/> × <paramref name="altura"/> (pelo menos 1 px).</summary>
    public static (int X, int Y, int Largura, int Altura) EmPixels(Retangulo r, int largura, int altura)
    {
        int x = Math.Clamp((int)Math.Round(r.X * largura), 0, Math.Max(0, largura - 1));
        int y = Math.Clamp((int)Math.Round(r.Y * altura), 0, Math.Max(0, altura - 1));
        int d = Math.Clamp((int)Math.Round(r.Direita * largura), x + 1, Math.Max(x + 1, largura));
        int b = Math.Clamp((int)Math.Round(r.Inferior * altura), y + 1, Math.Max(y + 1, altura));
        return (x, y, d - x, b - y);
    }

    /// <summary>
    /// Arrasta uma alça do recorte (em mm, na tela): os lados de <paramref name="lados"/> andam
    /// <paramref name="dx"/>/<paramref name="dy"/>, sem sair da foto e sem ficar menor que <paramref name="minimo"/>.
    /// <paramref name="proporcao"/> &gt; 0 mantém largura/altura (Shift num canto).
    /// </summary>
    public static Retangulo ArrastarAlca(Retangulo inicial, Retangulo foto, LadosRecorte lados, double dx, double dy,
        double minimo, double proporcao = 0)
    {
        double esq = inicial.X, topo = inicial.Y, dir = inicial.Direita, baixo = inicial.Inferior;
        if (lados.HasFlag(LadosRecorte.Esquerda)) esq = Math.Clamp(esq + dx, foto.X, dir - minimo);
        if (lados.HasFlag(LadosRecorte.Direita)) dir = Math.Clamp(dir + dx, esq + minimo, foto.Direita);
        if (lados.HasFlag(LadosRecorte.Topo)) topo = Math.Clamp(topo + dy, foto.Y, baixo - minimo);
        if (lados.HasFlag(LadosRecorte.Base)) baixo = Math.Clamp(baixo + dy, topo + minimo, foto.Inferior);

        bool canto = (lados.HasFlag(LadosRecorte.Esquerda) || lados.HasFlag(LadosRecorte.Direita))
                  && (lados.HasFlag(LadosRecorte.Topo) || lados.HasFlag(LadosRecorte.Base));
        if (proporcao > 0 && canto)
        {
            // Fica com o lado que mais encolheu/cresceu e ajusta o outro, preso no canto oposto.
            double l = dir - esq, a = baixo - topo;
            if (l / a > proporcao) l = a * proporcao; else a = l / proporcao;
            if (lados.HasFlag(LadosRecorte.Esquerda)) esq = dir - l; else dir = esq + l;
            if (lados.HasFlag(LadosRecorte.Topo)) topo = baixo - a; else baixo = topo + a;
        }
        return new Retangulo(esq, topo, dir - esq, baixo - topo);
    }

    /// <summary>Arrasta o recorte inteiro (mesmo tamanho), sem sair da foto.</summary>
    public static Retangulo Mover(Retangulo inicial, Retangulo foto, double dx, double dy) => inicial with
    {
        X = Math.Clamp(inicial.X + dx, foto.X, Math.Max(foto.X, foto.Direita - inicial.Largura)),
        Y = Math.Clamp(inicial.Y + dy, foto.Y, Math.Max(foto.Y, foto.Inferior - inicial.Altura)),
    };

    /// <summary>Recorte (fração da foto mostrada em <paramref name="foto"/>) a partir do retângulo na tela.</summary>
    public static Retangulo EmFracao(Retangulo recorte, Retangulo foto) => new(
        (recorte.X - foto.X) / foto.Largura, (recorte.Y - foto.Y) / foto.Altura,
        recorte.Largura / foto.Largura, recorte.Altura / foto.Altura);
}
