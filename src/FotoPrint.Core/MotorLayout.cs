namespace FotoPrint.Core;

/// <summary>Resultado do cálculo de uma folha: onde fica cada peça, em mm a partir do canto do papel.</summary>
public sealed class LayoutPagina
{
    public required Papel Papel { get; init; }
    public required Retangulo AreaUtil { get; init; }
    public required int Colunas { get; init; }
    public required int Linhas { get; init; }
    /// <summary>Largura da peça como ela fica na folha (já considerando se foi deitada).</summary>
    public required double LarguraPecaMm { get; init; }
    public required double AlturaPecaMm { get; init; }
    /// <summary>True quando a peça foi deitada em relação ao tamanho do preset.</summary>
    public required bool PecaGirada { get; init; }
    /// <summary>Células em ordem de leitura (linha a linha, da esquerda para a direita).</summary>
    public required IReadOnlyList<Retangulo> Celulas { get; init; }

    public int PorFolha => Celulas.Count;
}

public static class MotorLayout
{
    /// <summary>
    /// Área útil = papel − margem. Com a margem de segurança ligada, cada lado usa o MAIOR valor
    /// entre a margem física da impressora e a margem de segurança (padrão 3 mm; não soma).
    /// </summary>
    public static Retangulo CalcularAreaUtil(Papel papel, Margens margemFisica, bool margemSeguranca,
        double margemSegurancaMm = Medidas.MargemSegurancaMm)
    {
        var m = margemSeguranca ? margemFisica.NoMinimo(margemSegurancaMm) : margemFisica;
        return new Retangulo(
            m.Esquerda,
            m.Topo,
            papel.LarguraMm - m.Esquerda - m.Direita,
            papel.AlturaMm - m.Topo - m.Inferior);
    }

    public static LayoutPagina Calcular(Preset preset, Papel papel, Margens margemFisica, bool margemSeguranca)
    {
        var area = CalcularAreaUtil(papel, margemFisica, margemSeguranca, preset.MargemSegurancaEfetivaMm);

        if (area.Largura <= 0 || area.Altura <= 0)
            return Vazio(papel, area, preset.LarguraMm, preset.AlturaMm);

        if (preset.UsarAreaUtil)
        {
            return new LayoutPagina
            {
                Papel = papel,
                AreaUtil = area,
                Colunas = 1,
                Linhas = 1,
                LarguraPecaMm = area.Largura,
                AlturaPecaMm = area.Altura,
                PecaGirada = false,
                Celulas = [area],
            };
        }

        double l = preset.LarguraMm, a = preset.AlturaMm;
        if (l <= 0 || a <= 0)
            return Vazio(papel, area, l, a);

        double esp = Math.Max(0, preset.EspacamentoMm);

        // Candidatos em ordem de preferência: em caso de empate, vence o primeiro.
        var candidatos = preset.Orientacao switch
        {
            Orientacao.Retrato => new[] { (Math.Min(l, a), Math.Max(l, a)) },
            Orientacao.Paisagem => new[] { (Math.Max(l, a), Math.Min(l, a)) },
            _ => new[] { (l, a), (a, l) },
        };

        double melhorL = candidatos[0].Item1, melhorA = candidatos[0].Item2;
        int melhorCols = 0, melhorLinhas = 0;
        foreach (var (cl, ca) in candidatos)
        {
            int cols = Cabem(area.Largura, cl, esp);
            int linhas = Cabem(area.Altura, ca, esp);
            if (cols * linhas > melhorCols * melhorLinhas)
            {
                melhorCols = cols;
                melhorLinhas = linhas;
                melhorL = cl;
                melhorA = ca;
            }
        }

        // Grade centralizada na área útil.
        double larguraGrade = melhorCols * melhorL + Math.Max(0, melhorCols - 1) * esp;
        double alturaGrade = melhorLinhas * melhorA + Math.Max(0, melhorLinhas - 1) * esp;
        double x0 = area.X + (area.Largura - larguraGrade) / 2;
        double y0 = area.Y + (area.Altura - alturaGrade) / 2;

        var celulas = new List<Retangulo>(melhorCols * melhorLinhas);
        for (int lin = 0; lin < melhorLinhas; lin++)
            for (int col = 0; col < melhorCols; col++)
                celulas.Add(new Retangulo(x0 + col * (melhorL + esp), y0 + lin * (melhorA + esp), melhorL, melhorA));

        return new LayoutPagina
        {
            Papel = papel,
            AreaUtil = area,
            Colunas = melhorCols,
            Linhas = melhorLinhas,
            LarguraPecaMm = melhorL,
            AlturaPecaMm = melhorA,
            PecaGirada = Math.Abs(l - a) > Medidas.Tolerancia && Math.Abs(melhorL - l) > Medidas.Tolerancia,
            Celulas = celulas,
        };
    }

    /// <summary>Quantas peças cabem em uma direção, com tolerância para encaixes exatos.</summary>
    public static int Cabem(double disponivel, double peca, double espacamento)
    {
        if (peca <= 0 || disponivel <= 0) return 0;
        return Math.Max(0, (int)Math.Floor((disponivel + espacamento + Medidas.Tolerancia) / (peca + espacamento)));
    }

    private static LayoutPagina Vazio(Papel papel, Retangulo area, double l, double a) => new()
    {
        Papel = papel,
        AreaUtil = area,
        Colunas = 0,
        Linhas = 0,
        LarguraPecaMm = l,
        AlturaPecaMm = a,
        PecaGirada = false,
        Celulas = [],
    };
}
