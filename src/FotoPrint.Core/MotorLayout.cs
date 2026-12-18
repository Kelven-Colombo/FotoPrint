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

    /// <param name="zonasProibidas">Zonas onde nada entra (marcas de registro do Silhouette): as casas da grade que
    /// tocam nelas saem, e a orientação escolhida é a que deixa mais casas.</param>
    public static LayoutPagina Calcular(Preset preset, Papel papel, Margens margemFisica, bool margemSeguranca,
        IReadOnlyList<Retangulo>? zonasProibidas = null)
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
        List<Retangulo> celulas = [];
        foreach (var (cl, ca) in candidatos)
        {
            int cols = Cabem(area.Largura, cl, esp);
            int linhas = Cabem(area.Altura, ca, esp);
            var grade = Grade(area, cols, linhas, cl, ca, esp, zonasProibidas);
            if (grade.Count > celulas.Count)
            {
                melhorCols = cols;
                melhorLinhas = linhas;
                melhorL = cl;
                melhorA = ca;
                celulas = grade;
            }
        }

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

    /// <summary>
    /// Grade centralizada na área útil. Com zonas proibidas, as casas que tocam nelas saem; se encostar a grade numa
    /// das pontas (em cima/embaixo, esquerda/direita) deixar mais casas, fica a que deixa mais.
    /// </summary>
    private static List<Retangulo> Grade(Retangulo area, int cols, int linhas, double l, double a, double esp,
        IReadOnlyList<Retangulo>? zonas)
    {
        if (cols <= 0 || linhas <= 0) return [];
        double larguraGrade = cols * l + Math.Max(0, cols - 1) * esp;
        double alturaGrade = linhas * a + Math.Max(0, linhas - 1) * esp;
        double folgaX = area.Largura - larguraGrade, folgaY = area.Altura - alturaGrade;
        List<Retangulo> Montar(double fx, double fy)
        {
            double x0 = area.X + folgaX * fx, y0 = area.Y + folgaY * fy;
            var lista = new List<Retangulo>(cols * linhas);
            for (int lin = 0; lin < linhas; lin++)
                for (int col = 0; col < cols; col++)
                {
                    var r = new Retangulo(x0 + col * (l + esp), y0 + lin * (a + esp), l, a);
                    if (!MarcasSilhouette.Toca(r, zonas)) lista.Add(r);
                }
            return lista;
        }
        var melhor = Montar(0.5, 0.5);
        if (zonas == null || zonas.Count == 0) return melhor;
        foreach (var (fx, fy) in new[] { (0.5, 0.0), (0.5, 1.0), (0.0, 0.5), (1.0, 0.5), (1.0, 1.0), (1.0, 0.0), (0.0, 1.0) })
        {
            var g = Montar(fx, fy);
            if (g.Count > melhor.Count) melhor = g;
        }
        return melhor;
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
