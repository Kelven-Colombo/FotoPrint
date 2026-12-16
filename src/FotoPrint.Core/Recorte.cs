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

    /// <summary>
    /// O pedaço da foto que aparece na peça vira recorte de verdade (fração da foto inteira, sem o giro).
    /// <paramref name="origemPx"/> é a parte usada da foto (px da foto já recortada e girada <paramref name="rotacao"/>),
    /// <paramref name="larguraPx"/> × <paramref name="alturaPx"/> a foto já recortada sem giro e <paramref name="atual"/>
    /// o recorte que já havia (somado ao novo). Null = aparece a foto inteira (nada a gravar).
    /// </summary>
    public static Retangulo? DoQueAparece(Retangulo origemPx, int larguraPx, int alturaPx, int rotacao, Retangulo? atual)
    {
        var (lg, ag) = EncaixeImagem.Girado(larguraPx, alturaPx, rotacao);
        if (lg <= 0 || ag <= 0) return null;
        var visto = new Retangulo(origemPx.X / lg, origemPx.Y / ag, origemPx.Largura / lg, origemPx.Altura / ag);
        if (visto.Largura > 0.997 && visto.Altura > 0.997) return null;
        var f = Desgirar(Limitar(visto), rotacao);
        var r = atual ?? Inteira;
        return Limitar(new Retangulo(r.X + f.X * r.Largura, r.Y + f.Y * r.Altura, f.Largura * r.Largura, f.Altura * r.Altura));
    }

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
        if (lados.HasFlag(LadosRecorte.Esquerda)) esq = Prender(esq + dx, foto.X, dir - minimo);
        if (lados.HasFlag(LadosRecorte.Direita)) dir = Prender(dir + dx, esq + minimo, foto.Direita);
        if (lados.HasFlag(LadosRecorte.Topo)) topo = Prender(topo + dy, foto.Y, baixo - minimo);
        if (lados.HasFlag(LadosRecorte.Base)) baixo = Prender(baixo + dy, topo + minimo, foto.Inferior);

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

    /// <summary>
    /// Recorte numa proporção pronta (largura/altura), como no "Taxa de proporção" do Fotos do Windows: o MAIOR
    /// retângulo nessa proporção que cabe na foto, centrado onde o recorte atual está (empurrado para dentro da foto).
    /// </summary>
    public static Retangulo NaProporcao(Retangulo atual, Retangulo foto, double proporcao)
    {
        if (proporcao <= 0 || foto.Largura <= 0 || foto.Altura <= 0) return atual;
        double l = foto.Largura, a = l / proporcao;
        if (a > foto.Altura) { a = foto.Altura; l = a * proporcao; }
        double cx = atual.X + atual.Largura / 2, cy = atual.Y + atual.Altura / 2;
        // Max: com o lado igual ao da foto, "Direita - l" pode sair um fio menor que X (arredondamento).
        double x = Math.Clamp(cx - l / 2, foto.X, Math.Max(foto.X, foto.Direita - l));
        double y = Math.Clamp(cy - a / 2, foto.Y, Math.Max(foto.Y, foto.Inferior - a));
        return new Retangulo(x, y, l, a);
    }

    /// <summary>
    /// Arrasta uma alça com a proporção TRAVADA (escolhida numa proporção pronta). Canto: como o Shift.
    /// Meio de um lado: aquele lado anda e o outro eixo cresce/encolhe junto, centrado; se não couber na foto, para
    /// no maior tamanho que cabe.
    /// </summary>
    public static Retangulo ArrastarAlcaTravada(Retangulo inicial, Retangulo foto, LadosRecorte lados, double dx, double dy,
        double minimo, double proporcao)
    {
        bool horizontal = lados.HasFlag(LadosRecorte.Esquerda) || lados.HasFlag(LadosRecorte.Direita);
        bool vertical = lados.HasFlag(LadosRecorte.Topo) || lados.HasFlag(LadosRecorte.Base);
        if (proporcao <= 0 || (horizontal && vertical)) return ArrastarAlca(inicial, foto, lados, dx, dy, minimo, proporcao);
        if (!horizontal && !vertical) return inicial;
        double esq = inicial.X, topo = inicial.Y, dir = inicial.Direita, baixo = inicial.Inferior;
        double cx = (esq + dir) / 2, cy = (topo + baixo) / 2;
        double minL = Math.Max(minimo, minimo * proporcao), minA = minL / proporcao;
        if (horizontal)
        {
            // Quanto a altura pode crescer centrada (limite da foto) → limite da largura.
            double maxA = 2 * Math.Min(cy - foto.Y, foto.Inferior - cy);
            double l;
            if (lados.HasFlag(LadosRecorte.Esquerda)) { esq = Prender(esq + dx, foto.X, dir - minL); l = dir - esq; }
            else { dir = Prender(dir + dx, esq + minL, foto.Direita); l = dir - esq; }
            l = Math.Max(minL, Math.Min(l, maxA * proporcao));
            if (lados.HasFlag(LadosRecorte.Esquerda)) esq = dir - l; else dir = esq + l;
            double a = l / proporcao;
            return new Retangulo(esq, cy - a / 2, l, a);
        }
        else
        {
            double maxL = 2 * Math.Min(cx - foto.X, foto.Direita - cx);
            double a;
            if (lados.HasFlag(LadosRecorte.Topo)) { topo = Prender(topo + dy, foto.Y, baixo - minA); a = baixo - topo; }
            else { baixo = Prender(baixo + dy, topo + minA, foto.Inferior); a = baixo - topo; }
            a = Math.Max(minA, Math.Min(a, maxL / proporcao));
            if (lados.HasFlag(LadosRecorte.Topo)) topo = baixo - a; else baixo = topo + a;
            double l = a * proporcao;
            return new Retangulo(cx - l / 2, topo, l, a);
        }
    }

    /// <summary>Clamp que não quebra quando o mínimo passa do máximo (arredondamento, recorte menor que o mínimo).</summary>
    private static double Prender(double v, double min, double max) => max < min ? min : Math.Clamp(v, min, max);

    /// <summary>Arrasta o recorte inteiro (mesmo tamanho), sem sair da foto.</summary>
    public static Retangulo Mover(Retangulo inicial, Retangulo foto, double dx, double dy) => inicial with
    {
        X = Math.Clamp(inicial.X + dx, foto.X, Math.Max(foto.X, foto.Direita - inicial.Largura)),
        Y = Math.Clamp(inicial.Y + dy, foto.Y, Math.Max(foto.Y, foto.Inferior - inicial.Altura)),
    };

    // ---------- Ajustar a foto na moldura, como no Canva: a moldura fica parada e a foto anda/cresce atrás dela ----------

    /// <summary>A foto (mesma proporção) cresce em volta do centro até cobrir a moldura inteira, se ainda não cobre.</summary>
    public static Retangulo CobrirMoldura(Retangulo foto, Retangulo moldura)
    {
        double s = Math.Max(1, Math.Max(moldura.Largura / foto.Largura, moldura.Altura / foto.Altura));
        double l = foto.Largura * s, a = foto.Altura * s;
        double cx = foto.X + foto.Largura / 2, cy = foto.Y + foto.Altura / 2;
        return MoverFoto(new Retangulo(cx - l / 2, cy - a / 2, l, a), moldura, 0, 0);
    }

    /// <summary>Arrasta a foto atrás da moldura, sem deixar aparecer canto vazio (a foto sempre cobre a moldura).</summary>
    public static Retangulo MoverFoto(Retangulo foto, Retangulo moldura, double dx, double dy) => foto with
    {
        X = Prender(foto.X + dx, moldura.Direita - foto.Largura, moldura.X),
        Y = Prender(foto.Y + dy, moldura.Inferior - foto.Altura, moldura.Y),
    };

    /// <summary>
    /// Puxa um canto da foto (o canto oposto fica parado). <paramref name="esticar"/> = false mantém a proporção da
    /// foto; true (Shift) muda largura e altura à vontade. A foto nunca fica menor que o necessário para cobrir a moldura.
    /// </summary>
    public static Retangulo EscalarFoto(Retangulo inicial, Retangulo moldura, LadosRecorte canto, double dx, double dy, bool esticar)
    {
        bool esq = canto.HasFlag(LadosRecorte.Esquerda), topo = canto.HasFlag(LadosRecorte.Topo);
        // Canto parado (o oposto ao puxado).
        double fx = esq ? inicial.Direita : inicial.X, fy = topo ? inicial.Inferior : inicial.Y;
        double l = inicial.Largura + (esq ? -dx : dx), a = inicial.Altura + (topo ? -dy : dy);
        // Para cobrir a moldura, a foto tem que ir do canto parado até o lado de lá da moldura.
        double minL = esq ? fx - moldura.X : moldura.Direita - fx, minA = topo ? fy - moldura.Y : moldura.Inferior - fy;
        if (esticar)
        {
            l = Math.Max(l, minL);
            a = Math.Max(a, minA);
        }
        else
        {
            double s = Math.Max(l / inicial.Largura, a / inicial.Altura);
            s = Math.Max(s, Math.Max(minL / inicial.Largura, minA / inicial.Altura));
            (l, a) = (inicial.Largura * s, inicial.Altura * s);
        }
        return new Retangulo(esq ? fx - l : fx, topo ? fy - a : fy, l, a);
    }

    /// <summary>Recorte (fração da foto mostrada em <paramref name="foto"/>) a partir do retângulo na tela.</summary>
    public static Retangulo EmFracao(Retangulo recorte, Retangulo foto) => new(
        (recorte.X - foto.X) / foto.Largura, (recorte.Y - foto.Y) / foto.Altura,
        recorte.Largura / foto.Largura, recorte.Altura / foto.Altura);
}

/// <summary>
/// Proporção pronta do recorte. <see cref="Largura"/> × <see cref="Altura"/> é a forma "em pé" (ou quadrada);
/// a tela vira deitada conforme o recorte. Proporção 0 = livre; Original = a da foto (decidida na tela).
/// </summary>
public sealed record ProporcaoRecorte(string Nome, double Largura, double Altura, string? Detalhe = null)
{
    public double Valor => Altura > 0 ? Largura / Altura : 0;

    /// <summary>Proporção na orientação pedida (deitada = troca os lados).</summary>
    public double Na(bool deitada) => Valor <= 0 ? 0 : deitada ? Math.Max(Valor, 1 / Valor) : Math.Min(Valor, 1 / Valor);

    /// <summary>Nome na orientação (ex.: "10 × 15" em pé, "15 × 10" deitada, "16 : 9"; quadrado, A4 e livre não mudam).</summary>
    public string NomeNa(bool deitada)
    {
        string sep = Nome.Contains('×') ? " × " : Nome.Contains(':') ? " : " : "";
        if (sep == "" || Largura == Altura) return Nome;
        double menor = Math.Min(Largura, Altura), maior = Math.Max(Largura, Altura);
        static string F(double v) => v.ToString("0.#", System.Globalization.CultureInfo.GetCultureInfo("pt-BR"));
        return deitada ? F(maior) + sep + F(menor) : F(menor) + sep + F(maior);
    }

    public static readonly ProporcaoRecorte Livre = new("Forma livre", 0, 0);
    public static readonly ProporcaoRecorte Original = new("Original", 0, 0, "a da foto");

    /// <summary>As prontas, pensadas na loja: tamanhos de foto e de documento, e as de tela/redes.</summary>
    public static readonly IReadOnlyList<ProporcaoRecorte> Prontas =
    [
        new("Quadrado", 1, 1, "1 : 1"),
        new("3 × 4", 3, 4, "documento"),
        new("5 × 7", 5, 7),
        new("10 × 15", 10, 15, "2 : 3 · também 20 × 30"),
        new("13 × 18", 13, 18),
        new("15 × 21", 15, 21),
        new("20 × 25", 20, 25, "4 : 5"),
        new("A4", 210, 297, "21 × 29,7"),
        new("9 : 16", 9, 16, "story, tela de celular"),
    ];
}
