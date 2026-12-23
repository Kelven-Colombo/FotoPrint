namespace FotoPrint.Core;

/// <summary>
/// Tamanho do quadro de um pôster montado à mão, guardado junto com as posições das fotos (que são em mm dele):
/// se a grade ou a margem da impressora mudar, as fotos acompanham o quadro novo.
/// </summary>
public sealed record QuadroPoster(int Colunas, int Linhas, bool FolhaDeitada, double LarguraMm, double AlturaMm)
{
    public static QuadroPoster De(PlanoPoster grade) =>
        new(grade.Colunas, grade.Linhas, grade.FolhaDeitada, grade.LarguraMm, grade.AlturaMm);
}

/// <summary>
/// Pôster montado à mão: um quadro do tamanho das folhas emendadas, onde as fotos ficam soltas como numa folha comum,
/// e que é cortado em folhas A4 só na hora de imprimir ou exportar. Tudo em mm do quadro.
/// </summary>
public static class MontagemPoster
{
    /// <summary>Só a grade de folhas, sem foto (a posição de cada foto é da montagem). Null se a folha não tem área útil.</summary>
    public static PlanoPoster? Grade(Papel papel, Margens margemFisica, int colunas, int linhas, bool deitada) =>
        MotorPoster.Planejar(1, 1, papel, margemFisica, colunas, linhas, deitada, 0, Encaixe.Ajustar);

    /// <summary>Menor grade, nesta orientação de folha, em que caiba um quadro de <paramref name="larguraMm"/> × <paramref name="alturaMm"/>.</summary>
    public static PlanoPoster? GradeQueCaiba(Papel papel, Margens margemFisica, bool deitada, double larguraMm, double alturaMm)
    {
        if (Grade(papel, margemFisica, 1, 1, deitada) is not { } uma) return null;
        static int Folhas(double total, double folha) => Math.Max(1, (int)Math.Ceiling((total - Medidas.Tolerancia) / folha));
        return Grade(papel, margemFisica, Folhas(larguraMm, uma.LarguraMm), Folhas(alturaMm, uma.AlturaMm), deitada);
    }

    /// <summary>
    /// Onde uma foto sozinha começa: no mesmo lugar do pôster automático. <paramref name="cortar"/> = cobre o quadro
    /// todo; com <paramref name="larguraFotoMm"/>, essa largura (se couber); senão, a foto inteira no meio.
    /// </summary>
    public static Retangulo LugarDaFoto(QuadroPoster quadro, double fotoL, double fotoA, bool cortar, double? larguraFotoMm = null)
    {
        if (fotoL <= 0 || fotoA <= 0 || (cortar && larguraFotoMm == null)) return new Retangulo(0, 0, quadro.LarguraMm, quadro.AlturaMm);
        double escala = Math.Min(quadro.LarguraMm / fotoL, quadro.AlturaMm / fotoA);
        if (larguraFotoMm is double largura && largura > 0) escala = Math.Min(escala, largura / fotoL);
        return NoMeio(new Retangulo(0, 0, quadro.LarguraMm, quadro.AlturaMm), fotoL * escala, fotoA * escala);
    }

    /// <summary>
    /// A foto ainda está onde o programa a pôs (ninguém mexeu): cobre o quadro todo, ou está inteira no meio, do maior
    /// tamanho. Com <paramref name="qualquerTamanho"/> (pôster pela largura em cm), basta estar inteira e no meio.
    /// </summary>
    public static bool EhLugarDaFoto(Retangulo r, QuadroPoster quadro, double fotoL, double fotoA, bool qualquerTamanho)
    {
        if (Iguais(r, LugarDaFoto(quadro, fotoL, fotoA, cortar: true)) || Iguais(r, LugarDaFoto(quadro, fotoL, fotoA, cortar: false))) return true;
        return qualquerTamanho && Iguais(r, LugarDaFoto(quadro, fotoL, fotoA, cortar: false, r.Largura));
    }

    /// <summary>A posição no quadro novo: o arranjo inteiro cresce ou diminui junto, sem deformar, e fica no meio.</summary>
    public static Retangulo Reencaixar(Retangulo r, QuadroPoster antigo, QuadroPoster novo)
    {
        double s = Math.Min(novo.LarguraMm / antigo.LarguraMm, novo.AlturaMm / antigo.AlturaMm);
        double dx = (novo.LarguraMm - antigo.LarguraMm * s) / 2, dy = (novo.AlturaMm - antigo.AlturaMm * s) / 2;
        return new Retangulo(r.X * s + dx, r.Y * s + dy, r.Largura * s, r.Altura * s);
    }

    /// <summary>
    /// Uma folha de fotos já montada vira pôster: a área dela (com tudo no lugar) cresce inteira até caber no quadro, no meio.
    /// Devolve onde a peça fica e quantas vezes ela cresceu.
    /// </summary>
    public static (Retangulo Lugar, double Escala) DaFolha(Retangulo peca, Retangulo areaDaFolha, QuadroPoster quadro, double? larguraMm = null)
    {
        var destino = LugarDaFoto(quadro, areaDaFolha.Largura, areaDaFolha.Altura, cortar: false, larguraMm);
        double s = destino.Largura / areaDaFolha.Largura;
        return (new Retangulo(destino.X + (peca.X - areaDaFolha.X) * s, destino.Y + (peca.Y - areaDaFolha.Y) * s, peca.Largura * s, peca.Altura * s), s);
    }

    /// <summary>
    /// A parte da folha que vai para o pôster: a área útil mais o que passar dela (foto até a borda), sem sair do papel.
    /// </summary>
    public static Retangulo AreaDaFolha(Retangulo areaUtil, IEnumerable<Retangulo> caixas, double papelL, double papelA)
    {
        double x1 = areaUtil.X, y1 = areaUtil.Y, x2 = areaUtil.Direita, y2 = areaUtil.Inferior;
        foreach (var c in caixas)
            (x1, y1, x2, y2) = (Math.Min(x1, c.X), Math.Min(y1, c.Y), Math.Max(x2, c.Direita), Math.Max(y2, c.Inferior));
        (x1, y1, x2, y2) = (Math.Max(0, x1), Math.Max(0, y1), Math.Min(papelL, x2), Math.Min(papelA, y2));
        return new Retangulo(x1, y1, x2 - x1, y2 - y1);
    }

    /// <summary>
    /// Várias fotos no mesmo quadro: em fileiras e colunas iguais, cada uma inteira no meio da sua casa, na divisão que
    /// deixa as fotos maiores. Ex.: duas fotos em pé num pôster de 2 × 1 ficam lado a lado.
    /// </summary>
    public static List<Retangulo> Arrumar(IReadOnlyList<(double Largura, double Altura)> fotos, QuadroPoster quadro)
    {
        var melhor = new List<Retangulo>();
        double melhorArea = -1;
        for (int colunas = 1; colunas <= fotos.Count; colunas++)
        {
            int linhas = (fotos.Count + colunas - 1) / colunas;
            double l = quadro.LarguraMm / colunas, a = quadro.AlturaMm / linhas;
            var lugares = new List<Retangulo>(fotos.Count);
            for (int i = 0; i < fotos.Count; i++)
            {
                double escala = Math.Min(l / fotos[i].Largura, a / fotos[i].Altura);
                lugares.Add(NoMeio(new Retangulo(i % colunas * l, i / colunas * a, l, a), fotos[i].Largura * escala, fotos[i].Altura * escala));
            }
            double area = lugares.Sum(r => r.Largura * r.Altura);
            if (area > melhorArea + 1e-6) (melhor, melhorArea) = (lugares, area);
        }
        return melhor;
    }

    /// <summary>Foto a mais num pôster que já tem fotos: metade do quadro, no meio, um pouco abaixo da anterior.</summary>
    public static Retangulo LugarParaMaisUma(QuadroPoster quadro, double fotoL, double fotoA, int jaTem)
    {
        double escala = Math.Min(quadro.LarguraMm / 2 / fotoL, quadro.AlturaMm / 2 / fotoA);
        var meio = NoMeio(new Retangulo(0, 0, quadro.LarguraMm, quadro.AlturaMm), fotoL * escala, fotoA * escala);
        double passo = 10 * ((jaTem - 1) % 5);
        return EdicaoPagina.Mover(meio, passo, passo, new Retangulo(0, 0, quadro.LarguraMm, quadro.AlturaMm));
    }

    /// <summary>A peça (já girada) aparece neste pedaço do quadro.</summary>
    public static bool Aparece(Retangulo moldura, double giro, Retangulo regiao, double folga = 0)
    {
        var c = EdicaoPagina.EnvolventeGirado(moldura, giro);
        return c.Direita + folga > regiao.X + Medidas.Tolerancia && c.X - folga < regiao.Direita - Medidas.Tolerancia
            && c.Inferior + folga > regiao.Y + Medidas.Tolerancia && c.Y - folga < regiao.Inferior - Medidas.Tolerancia;
    }

    /// <summary>
    /// Só o pedaço da foto que cai dentro de <paramref name="regiao"/> (a impressora recebe só o que a folha mostra).
    /// Null se a foto não chega ali.
    /// </summary>
    public static (Retangulo Origem, Retangulo Destino)? Recortar(Retangulo origem, Retangulo destino, Retangulo regiao)
    {
        double x1 = Math.Max(destino.X, regiao.X), y1 = Math.Max(destino.Y, regiao.Y);
        double x2 = Math.Min(destino.Direita, regiao.Direita), y2 = Math.Min(destino.Inferior, regiao.Inferior);
        if (x2 - x1 <= Medidas.Tolerancia || y2 - y1 <= Medidas.Tolerancia) return null;
        double sx = origem.Largura / destino.Largura, sy = origem.Altura / destino.Altura;
        return (new Retangulo(origem.X + (x1 - destino.X) * sx, origem.Y + (y1 - destino.Y) * sy, (x2 - x1) * sx, (y2 - y1) * sy),
            new Retangulo(x1, y1, x2 - x1, y2 - y1));
    }

    private static Retangulo NoMeio(Retangulo area, double l, double a) =>
        new(area.X + (area.Largura - l) / 2, area.Y + (area.Altura - a) / 2, l, a);

    private static bool Iguais(Retangulo a, Retangulo b) =>
        Math.Abs(a.X - b.X) < 0.05 && Math.Abs(a.Y - b.Y) < 0.05
        && Math.Abs(a.Largura - b.Largura) < 0.05 && Math.Abs(a.Altura - b.Altura) < 0.05;
}
