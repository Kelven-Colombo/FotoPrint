namespace FotoPrint.Core;

/// <summary>Atalho de pôster: grade de folhas (o programa gira a grade conforme a foto).</summary>
public sealed record PresetPoster(string Nome, int Colunas, int Linhas)
{
    public int Folhas => Colunas * Linhas;
}

public static class PresetsPoster
{
    public static List<PresetPoster> Criar() =>
    [
        new("2 folhas", 1, 2),
        new("4 folhas", 2, 2),
        new("6 folhas", 2, 3),
        new("9 folhas", 3, 3),
        new("12 folhas", 3, 4),
        new("16 folhas", 4, 4),
    ];
}

/// <summary>Uma folha do pôster. <see cref="Regiao"/> é o pedaço do pôster (em mm) que ela imprime.</summary>
public sealed record FolhaPoster(int Coluna, int Linha, Retangulo Regiao)
{
    /// <summary>Linha em letra, coluna em número: A1, A2, B1...</summary>
    public string Nome => MotorPoster.NomeFolha(Coluna, Linha);
}

/// <summary>Como uma foto vira um pôster: grade de folhas, tamanho final e o pedaço de cada folha.</summary>
public sealed class PlanoPoster
{
    /// <summary>Papel já na orientação da folha (deitado = largura e altura trocadas).</summary>
    public required Papel PapelFolha { get; init; }
    public required bool FolhaDeitada { get; init; }
    /// <summary>Parte da folha onde a impressora imprime (na folha, em mm).</summary>
    public required Retangulo AreaImpressao { get; init; }
    public required int Colunas { get; init; }
    public required int Linhas { get; init; }
    public required double SobreposicaoMm { get; init; }
    /// <summary>Tamanho total coberto pelas folhas montadas (mm).</summary>
    public required double LarguraMm { get; init; }
    public required double AlturaMm { get; init; }
    /// <summary>Onde a foto fica no pôster (Destino, em mm do pôster) e que parte dela aparece (Origem, px).</summary>
    public required PosicaoImagem Imagem { get; init; }
    public required IReadOnlyList<FolhaPoster> Folhas { get; init; }

    /// <summary>Tamanho final da foto montada (mm).</summary>
    public Retangulo AreaImagem => Imagem.Destino;
}

public static class MotorPoster
{
    public static string NomeFolha(int coluna, int linha) =>
        $"{(char)('A' + Math.Clamp(linha, 0, 25))}{coluna + 1}";

    /// <summary>Margens de uma folha em retrato vistas com a folha deitada (girada 90° no sentido horário).</summary>
    public static Margens Girar(Margens m) => new(m.Topo, m.Direita, m.Inferior, m.Esquerda);

    /// <summary>
    /// Pôster com <paramref name="colunas"/> × <paramref name="linhas"/> folhas. Cada folha imprime a área
    /// que a impressora alcança; folhas vizinhas repetem <paramref name="sobreposicaoMm"/> de imagem para colar.
    /// Com <paramref name="larguraImagemMm"/>, a foto fica com essa largura (centralizada); senão, Preencher/Ajustar
    /// no pôster inteiro. Null se a folha não comporta a sobreposição.
    /// </summary>
    public static PlanoPoster? Planejar(int imgLarguraPx, int imgAlturaPx, Papel papel, Margens margemFisica,
        int colunas, int linhas, bool deitada, double sobreposicaoMm, Encaixe encaixe, double? larguraImagemMm = null)
    {
        if (colunas < 1 || linhas < 1 || imgLarguraPx <= 0 || imgAlturaPx <= 0) return null;
        var papelFolha = deitada ? papel with { LarguraMm = papel.AlturaMm, AlturaMm = papel.LarguraMm } : papel;
        var margens = deitada ? Girar(margemFisica) : margemFisica;
        var area = MotorLayout.CalcularAreaUtil(papelFolha, margens, margemSeguranca: false);
        double sob = Math.Max(0, sobreposicaoMm);
        if (area.Largura <= sob || area.Altura <= sob) return null;

        double passoX = area.Largura - sob, passoY = area.Altura - sob;
        double largura = colunas * area.Largura - (colunas - 1) * sob;
        double altura = linhas * area.Altura - (linhas - 1) * sob;
        var poster = new Retangulo(0, 0, largura, altura);

        PosicaoImagem imagem;
        if (larguraImagemMm is double lf && lf > 0)
        {
            double af = lf * imgAlturaPx / imgLarguraPx;
            imagem = new PosicaoImagem(false, new Retangulo(0, 0, imgLarguraPx, imgAlturaPx),
                new Retangulo((largura - lf) / 2, (altura - af) / 2, lf, af));
        }
        else imagem = EncaixeImagem.Calcular(imgLarguraPx, imgAlturaPx, poster, encaixe, girarAuto: false);

        var folhas = new List<FolhaPoster>(colunas * linhas);
        for (int l = 0; l < linhas; l++)
            for (int c = 0; c < colunas; c++)
                folhas.Add(new FolhaPoster(c, l, new Retangulo(c * passoX, l * passoY, area.Largura, area.Altura)));

        return new PlanoPoster
        {
            PapelFolha = papelFolha,
            FolhaDeitada = deitada,
            AreaImpressao = area,
            Colunas = colunas,
            Linhas = linhas,
            SobreposicaoMm = sob,
            LarguraMm = largura,
            AlturaMm = altura,
            Imagem = imagem,
            Folhas = folhas,
        };
    }

    /// <summary>
    /// Escolhe sozinho a grade (c × l ou l × c) e a folha (em pé ou deitada) que deixam a foto maior
    /// e com menos corte.
    /// </summary>
    public static PlanoPoster? PlanejarAutomatico(int imgLarguraPx, int imgAlturaPx, Papel papel, Margens margemFisica,
        int colunas, int linhas, double sobreposicaoMm, Encaixe encaixe)
    {
        var grades = colunas == linhas ? new[] { (colunas, linhas) } : new[] { (colunas, linhas), (linhas, colunas) };
        PlanoPoster? melhor = null;
        double melhorNota = -1;
        foreach (var (c, l) in grades)
            foreach (var deitada in new[] { false, true })
            {
                var p = Planejar(imgLarguraPx, imgAlturaPx, papel, margemFisica, c, l, deitada, sobreposicaoMm, encaixe);
                if (p == null) continue;
                // Área da foto no pôster × fração da foto que aparece (sem corte = 1).
                double nota = p.Imagem.Destino.Largura * p.Imagem.Destino.Altura
                            * (p.Imagem.Origem.Largura * p.Imagem.Origem.Altura) / ((double)imgLarguraPx * imgAlturaPx);
                if (nota > melhorNota + 1e-6) { melhor = p; melhorNota = nota; }
            }
        return melhor;
    }

    /// <summary>Pôster pelo tamanho final: a foto com <paramref name="larguraImagemMm"/> de largura, no menor número de folhas.</summary>
    public static PlanoPoster? PorTamanho(int imgLarguraPx, int imgAlturaPx, Papel papel, Margens margemFisica,
        double larguraImagemMm, double sobreposicaoMm)
    {
        if (larguraImagemMm <= 0 || imgLarguraPx <= 0 || imgAlturaPx <= 0) return null;
        double alturaImagem = larguraImagemMm * imgAlturaPx / imgLarguraPx;
        PlanoPoster? melhor = null;
        foreach (var deitada in new[] { false, true })
        {
            var teste = Planejar(imgLarguraPx, imgAlturaPx, papel, margemFisica, 1, 1, deitada, sobreposicaoMm, Encaixe.Ajustar);
            if (teste == null) continue;
            double passoX = teste.AreaImpressao.Largura - teste.SobreposicaoMm;
            double passoY = teste.AreaImpressao.Altura - teste.SobreposicaoMm;
            int c = Math.Max(1, (int)Math.Ceiling((larguraImagemMm - teste.SobreposicaoMm) / passoX - Medidas.Tolerancia));
            int l = Math.Max(1, (int)Math.Ceiling((alturaImagem - teste.SobreposicaoMm) / passoY - Medidas.Tolerancia));
            var p = Planejar(imgLarguraPx, imgAlturaPx, papel, margemFisica, c, l, deitada, sobreposicaoMm, Encaixe.Ajustar, larguraImagemMm);
            if (p != null && (melhor == null || p.Folhas.Count < melhor.Folhas.Count)) melhor = p;
        }
        return melhor;
    }

    /// <summary>
    /// Que parte da foto vai nesta folha: <c>Origem</c> em px da foto e <c>Destino</c> em mm na folha.
    /// Null se a foto não chega nesta folha (folha em branco).
    /// </summary>
    public static (Retangulo Origem, Retangulo Destino)? RecorteDaFolha(PlanoPoster plano, FolhaPoster folha)
    {
        var d = plano.Imagem.Destino;
        var r = folha.Regiao;
        double x1 = Math.Max(d.X, r.X), y1 = Math.Max(d.Y, r.Y);
        double x2 = Math.Min(d.Direita, r.Direita), y2 = Math.Min(d.Inferior, r.Inferior);
        if (x2 - x1 <= Medidas.Tolerancia || y2 - y1 <= Medidas.Tolerancia) return null;

        var o = plano.Imagem.Origem;
        double sx = o.Largura / d.Largura, sy = o.Altura / d.Altura;
        var origem = new Retangulo(o.X + (x1 - d.X) * sx, o.Y + (y1 - d.Y) * sy, (x2 - x1) * sx, (y2 - y1) * sy);
        var a = plano.AreaImpressao;
        var destino = new Retangulo(a.X + (x1 - r.X), a.Y + (y1 - r.Y), x2 - x1, y2 - y1);
        return (origem, destino);
    }
}
