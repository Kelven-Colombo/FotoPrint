using System.Text.Json.Serialization;

namespace FotoPrint.Core;

/// <summary>Forma da moldura (o recorte da peça). Retângulo segue a peça (e o "Arredondar os cantos").</summary>
public enum FormaMoldura { Retangulo, Oval, Coracao, Estrela, Hexagono, Arco, Losango }

/// <summary>
/// Moldura de uma foto, como as do Canva: forma + borda colorida + paspatur (margem interna) + base mais alta
/// (Polaroid). Medidas em mm; cores em ARGB. Vale para todas as cópias da foto.
/// </summary>
public sealed record EstiloMoldura
{
    public string Nome { get; init; } = "";
    public FormaMoldura Forma { get; init; }
    /// <summary>Espessura da borda colorida, em mm (0 = sem borda).</summary>
    public double BordaMm { get; init; }
    public int BordaCor { get; init; } = unchecked((int)0xFF000000);
    /// <summary>Paspatur: margem entre a borda e a foto, em mm (0 = a foto encosta na borda).</summary>
    public double EspacoMm { get; init; }
    /// <summary>Margem a mais embaixo (a "base" da Polaroid), em mm.</summary>
    public double BaseMm { get; init; }
    public int EspacoCor { get; init; } = unchecked((int)0xFFFFFFFF);

    /// <summary>Não muda nada (sem borda, sem margem, retângulo): é o mesmo que "sem moldura".</summary>
    [JsonIgnore] public bool Vazia => Forma == FormaMoldura.Retangulo && BordaMm <= 0 && EspacoMm <= 0 && BaseMm <= 0;
    [JsonIgnore] public bool TemMargem => EspacoMm > 0 || BaseMm > 0;

    /// <summary>A mesma moldura, sem o nome (para comparar com as prontas).</summary>
    /// <remarks>JsonIgnore: cada SemNome é um objeto novo com outro SemNome, e o salvar do projeto/modelo entrava num
    /// ciclo sem fim ("A possible object cycle was detected", bug de 17/12/2026).</remarks>
    [JsonIgnore] public EstiloMoldura SemNome => this with { Nome = "" };
}

public static class Molduras
{
    private static int Cor(uint argb) => unchecked((int)argb);

    /// <summary>Molduras prontas (de fábrica), na ordem da janela.</summary>
    public static readonly IReadOnlyList<EstiloMoldura> Prontas =
    [
        new() { Nome = "Polaroid", EspacoMm = 4, BaseMm = 12, EspacoCor = Cor(0xFFFFFFFF) },
        new() { Nome = "Borda branca", EspacoMm = 3, EspacoCor = Cor(0xFFFFFFFF) },
        new() { Nome = "Linha preta", BordaMm = 0.8, BordaCor = Cor(0xFF111111) },
        new() { Nome = "Preta com branco", BordaMm = 3, BordaCor = Cor(0xFF111111), EspacoMm = 3 },
        new() { Nome = "Dourada", BordaMm = 3, BordaCor = Cor(0xFFC9A227), EspacoMm = 2.5 },
        new() { Nome = "Madeira", BordaMm = 5, BordaCor = Cor(0xFF8B5A2B), EspacoMm = 3 },
        new() { Nome = "Rosa", BordaMm = 3, BordaCor = Cor(0xFFEC4899) },
        new() { Nome = "Azul", BordaMm = 3, BordaCor = Cor(0xFF2563EB) },
        new() { Nome = "Círculo", Forma = FormaMoldura.Oval },
        new() { Nome = "Círculo com borda", Forma = FormaMoldura.Oval, BordaMm = 2.5, BordaCor = Cor(0xFFFFFFFF) },
        new() { Nome = "Coração", Forma = FormaMoldura.Coracao },
        new() { Nome = "Coração com borda", Forma = FormaMoldura.Coracao, BordaMm = 2.5, BordaCor = Cor(0xFFE11D48) },
        new() { Nome = "Estrela", Forma = FormaMoldura.Estrela },
        new() { Nome = "Hexágono", Forma = FormaMoldura.Hexagono },
        new() { Nome = "Arco", Forma = FormaMoldura.Arco },
        new() { Nome = "Losango", Forma = FormaMoldura.Losango },
    ];

    public static string NomeDaForma(FormaMoldura f) => f switch
    {
        FormaMoldura.Oval => "Oval / círculo",
        FormaMoldura.Coracao => "Coração",
        FormaMoldura.Estrela => "Estrela",
        FormaMoldura.Hexagono => "Hexágono",
        FormaMoldura.Arco => "Arco",
        FormaMoldura.Losango => "Losango",
        _ => "Retângulo",
    };

    /// <summary>Forma que vale para a peça: a da moldura, ou a do tamanho (redondo = oval).</summary>
    public static FormaMoldura FormaDaPeca(EstiloMoldura? m, Formato formato) =>
        m is { Forma: not FormaMoldura.Retangulo } ? m.Forma : formato == Formato.Circulo ? FormaMoldura.Oval : FormaMoldura.Retangulo;

    /// <summary>Retângulo encolhido por lado (cima, direita, baixo, esquerda), nunca menor que 1 mm.</summary>
    public static Retangulo Encolher(Retangulo r, double cima, double direita, double baixo, double esquerda)
    {
        double l = r.Largura - esquerda - direita, a = r.Altura - cima - baixo;
        double x = r.X + esquerda, y = r.Y + cima;
        if (l < 1) { x = r.X + r.Largura / 2 - 0.5; l = 1; }
        if (a < 1) { y = r.Y + r.Altura / 2 - 0.5; a = 1; }
        return new Retangulo(x, y, l, a);
    }

    /// <summary>Por dentro da borda colorida (onde fica o paspatur).</summary>
    public static Retangulo DentroDaBorda(EstiloMoldura m, Retangulo peca)
    {
        double b = Math.Max(0, m.BordaMm);
        return Encolher(peca, b, b, b, b);
    }

    /// <summary>Onde a foto entra: a peça menos a borda, o paspatur e a base.</summary>
    public static Retangulo AreaDaFoto(EstiloMoldura? m, Retangulo peca)
    {
        if (m == null) return peca;
        double e = Math.Max(0, m.BordaMm) + Math.Max(0, m.EspacoMm);
        return Encolher(peca, e, e, e + Math.Max(0, m.BaseMm), e);
    }

    /// <summary>
    /// Contorno da forma ajustada ao retângulo, como polígono (mm). Retângulo = 4 pontos; oval e curvas são
    /// amostradas fino o bastante para a impressão (erro &lt; 0,03 mm numa peça de 10 cm).
    /// </summary>
    public static IReadOnlyList<(double X, double Y)> Contorno(FormaMoldura forma, Retangulo r)
    {
        var unitario = Unitario(forma);
        var pts = new (double X, double Y)[unitario.Count];
        for (int i = 0; i < pts.Length; i++)
            pts[i] = (r.X + unitario[i].X * r.Largura, r.Y + unitario[i].Y * r.Altura);
        return pts;
    }

    private static readonly Dictionary<FormaMoldura, IReadOnlyList<(double X, double Y)>> _unitarios = [];

    /// <summary>A forma dentro do quadrado [0,1]² (encostando nos 4 lados).</summary>
    public static IReadOnlyList<(double X, double Y)> Unitario(FormaMoldura forma)
    {
        lock (_unitarios)
        {
            if (_unitarios.TryGetValue(forma, out var pronto)) return pronto;
            var pts = Normalizar(Gerar(forma));
            _unitarios[forma] = pts;
            return pts;
        }
    }

    private static List<(double X, double Y)> Gerar(FormaMoldura forma)
    {
        var p = new List<(double X, double Y)>();
        switch (forma)
        {
            case FormaMoldura.Oval:
                for (int i = 0; i < 240; i++)
                {
                    double t = 2 * Math.PI * i / 240;
                    p.Add((Math.Cos(t), Math.Sin(t)));
                }
                break;
            case FormaMoldura.Coracao:
                // Curva clássica do coração (y para baixo na tela).
                for (int i = 0; i < 360; i++)
                {
                    double t = 2 * Math.PI * i / 360;
                    double x = 16 * Math.Pow(Math.Sin(t), 3);
                    double y = 13 * Math.Cos(t) - 5 * Math.Cos(2 * t) - 2 * Math.Cos(3 * t) - Math.Cos(4 * t);
                    p.Add((x, -y));
                }
                break;
            case FormaMoldura.Estrela:
                for (int i = 0; i < 10; i++)
                {
                    double t = -Math.PI / 2 + Math.PI * i / 5;
                    double raio = i % 2 == 0 ? 1 : 0.45;
                    p.Add((raio * Math.Cos(t), raio * Math.Sin(t)));
                }
                break;
            case FormaMoldura.Hexagono:
                p.AddRange([(0, 0.5), (0.25, 0), (0.75, 0), (1, 0.5), (0.75, 1), (0.25, 1)]);
                break;
            case FormaMoldura.Losango:
                p.AddRange([(0.5, 0), (1, 0.5), (0.5, 1), (0, 0.5)]);
                break;
            case FormaMoldura.Arco:
                // Janela em arco: meia-elipse em cima (40% da altura), lados retos embaixo.
                p.Add((0, 1));
                for (int i = 0; i <= 120; i++)
                {
                    double t = Math.PI + Math.PI * i / 120;
                    p.Add((0.5 + 0.5 * Math.Cos(t), 0.4 + 0.4 * Math.Sin(t)));
                }
                p.Add((1, 1));
                break;
            default:
                p.AddRange([(0, 0), (1, 0), (1, 1), (0, 1)]);
                break;
        }
        return p;
    }

    private static IReadOnlyList<(double X, double Y)> Normalizar(List<(double X, double Y)> p)
    {
        double minX = p.Min(q => q.X), maxX = p.Max(q => q.X), minY = p.Min(q => q.Y), maxY = p.Max(q => q.Y);
        return p.Select(q => ((q.X - minX) / (maxX - minX), (q.Y - minY) / (maxY - minY))).ToArray();
    }
}
