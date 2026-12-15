namespace FotoPrint.Core;

public enum Canto { SuperiorEsquerdo, SuperiorDireito, InferiorEsquerdo, InferiorDireito }

/// <summary>Bordas puxadas ao esticar uma peça (um lado, ou duas num canto).</summary>
[Flags]
public enum Bordas { Nenhuma = 0, Esquerda = 1, Direita = 2, Cima = 4, Baixo = 8 }

public enum Alinhamento
{
    Esquerda, CentroHorizontal, Direita,
    Topo, Meio, Base,
    /// <summary>Mesmo espaço entre as peças, da primeira à última (mínimo 3 peças).</summary>
    DistribuirHorizontal,
    DistribuirVertical,
    /// <summary>Como o "Organizar" do Canva: peças em fileiras e colunas com o mesmo espaço entre todas (2 ou mais).</summary>
    Equidistante,
}

/// <summary>Mover e redimensionar peças à mão, sem sair da área útil (margem da impressora / de segurança).</summary>
public static class EdicaoPagina
{
    public const double TamanhoMinimoMm = 5;

    // ---------------- Peça girada em qualquer ângulo ----------------
    // A peça é guardada "reta" (moldura original, centrada no lugar dela) + um ângulo em graus (horário).

    /// <summary>
    /// "Sem limite": as peças podem ir para qualquer lugar, até para fora do papel (como no Canva). Passar como área
    /// em Mover/Redimensionar/Esticar/CaberGirado quando a peça não deve ficar presa à área útil.
    /// </summary>
    public static readonly Retangulo SemLimite = new(-100_000, -100_000, 200_000, 200_000);

    /// <summary>Caixa reta que envolve a peça girada (o espaço que ela ocupa na folha).</summary>
    public static Retangulo EnvolventeGirado(Retangulo moldura, double graus)
    {
        if (Math.Abs(graus % 360) < 1e-9) return moldura;
        double rad = graus * Math.PI / 180, c = Math.Abs(Math.Cos(rad)), s = Math.Abs(Math.Sin(rad));
        double l = moldura.Largura * c + moldura.Altura * s;
        double a = moldura.Largura * s + moldura.Altura * c;
        double cx = moldura.X + moldura.Largura / 2, cy = moldura.Y + moldura.Altura / 2;
        return new Retangulo(cx - l / 2, cy - a / 2, l, a);
    }

    /// <summary>O ponto (mm) está dentro da peça girada?</summary>
    public static bool PontoDentroGirado(Retangulo moldura, double graus, double x, double y)
    {
        double cx = moldura.X + moldura.Largura / 2, cy = moldura.Y + moldura.Altura / 2;
        double rad = -graus * Math.PI / 180;
        double dx = x - cx, dy = y - cy;
        double px = dx * Math.Cos(rad) - dy * Math.Sin(rad);
        double py = dx * Math.Sin(rad) + dy * Math.Cos(rad);
        return Math.Abs(px) <= moldura.Largura / 2 && Math.Abs(py) <= moldura.Altura / 2;
    }

    /// <summary>
    /// Ajusta a peça girada para ficar dentro da área útil: se a caixa girada não cabe, diminui a peça
    /// (mantendo a proporção) só o necessário; depois empurra para dentro. Nunca recusa o giro.
    /// </summary>
    public static Retangulo CaberGirado(Retangulo moldura, double graus, Retangulo area)
    {
        var env = EnvolventeGirado(moldura, graus);
        double escala = Math.Min(1, Math.Min(area.Largura / env.Largura, area.Altura / env.Altura));
        double cx = moldura.X + moldura.Largura / 2, cy = moldura.Y + moldura.Altura / 2;
        var m = new Retangulo(cx - moldura.Largura * escala / 2, cy - moldura.Altura * escala / 2,
            moldura.Largura * escala, moldura.Altura * escala);
        env = EnvolventeGirado(m, graus);
        var dentro = Mover(env, 0, 0, area);
        return m with { X = m.X + dentro.X - env.X, Y = m.Y + dentro.Y - env.Y };
    }

    /// <summary>
    /// Leva a peça girada junto com a sua caixa: dada a caixa antiga e a nova (movida/redimensionada),
    /// devolve a nova moldura (mesmo centro da caixa, tamanho na mesma proporção).
    /// </summary>
    public static Retangulo MolduraPelaCaixa(Retangulo moldura, Retangulo caixaAntiga, Retangulo caixaNova)
    {
        double s = caixaAntiga.Largura > 0 ? caixaNova.Largura / caixaAntiga.Largura : 1;
        double l = moldura.Largura * s, a = moldura.Altura * s;
        double cx = caixaNova.X + caixaNova.Largura / 2, cy = caixaNova.Y + caixaNova.Altura / 2;
        return new Retangulo(cx - l / 2, cy - a / 2, l, a);
    }

    /// <summary>A peça girada 90° no lugar: largura e altura trocadas, mesmo centro.</summary>
    public static Retangulo Girar90NoCentro(Retangulo r)
    {
        double cx = r.X + r.Largura / 2, cy = r.Y + r.Altura / 2;
        return new Retangulo(cx - r.Altura / 2, cy - r.Largura / 2, r.Altura, r.Largura);
    }

    /// <summary>
    /// Gira um retângulo em volta de (<paramref name="cx"/>, <paramref name="cy"/>) por um múltiplo de 90°
    /// (sentido horário, com Y para baixo como na tela/papel).
    /// </summary>
    public static Retangulo GirarRetangulo(Retangulo r, double cx, double cy, int graus)
    {
        int g = ((graus % 360) + 360) % 360;
        if (g == 0) return r;
        (double X, double Y) P(double x, double y) => g switch
        {
            90 => (cx - (y - cy), cy + (x - cx)),
            180 => (2 * cx - x, 2 * cy - y),
            _ => (cx + (y - cy), cy - (x - cx)),
        };
        var a = P(r.X, r.Y);
        var b = P(r.Direita, r.Inferior);
        return new Retangulo(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Abs(b.X - a.X), Math.Abs(b.Y - a.Y));
    }

    /// <summary>Desloca a peça, encostando na borda da área útil se passar dela.</summary>
    public static Retangulo Mover(Retangulo r, double dx, double dy, Retangulo area)
    {
        double x = Math.Clamp(r.X + dx, area.X, Math.Max(area.X, area.Direita - r.Largura));
        double y = Math.Clamp(r.Y + dy, area.Y, Math.Max(area.Y, area.Inferior - r.Altura));
        return r with { X = x, Y = y };
    }

    /// <summary>
    /// Redimensiona puxando um <paramref name="canto"/> até o ponteiro (em mm), mantendo a proporção
    /// e o canto oposto parado. Não fica menor que 5 mm nem sai da área útil.
    /// </summary>
    /// <param name="menorLadoMm">
    /// Menor lado entre as peças que vão junto (redimensionar em grupo); por padrão, o menor lado de <paramref name="r"/>.
    /// Nenhuma peça fica com lado menor que 5 mm.
    /// </param>
    public static Retangulo Redimensionar(Retangulo r, Canto canto, double ponteiroX, double ponteiroY, Retangulo area,
        double? menorLadoMm = null)
    {
        if (r.Largura <= 0 || r.Altura <= 0) return r;
        bool direita = canto is Canto.SuperiorDireito or Canto.InferiorDireito;
        bool baixo = canto is Canto.InferiorEsquerdo or Canto.InferiorDireito;
        double ancoraX = direita ? r.X : r.Direita;
        double ancoraY = baixo ? r.Y : r.Inferior;

        // Só conta o ponteiro do lado certo da âncora (passou para o outro lado = tamanho mínimo).
        double puxadoX = Math.Max(0, direita ? ponteiroX - ancoraX : ancoraX - ponteiroX);
        double puxadoY = Math.Max(0, baixo ? ponteiroY - ancoraY : ancoraY - ponteiroY);
        double escala = Math.Max(puxadoX / r.Largura, puxadoY / r.Altura);

        double livreX = direita ? area.Direita - ancoraX : ancoraX - area.X;
        double livreY = baixo ? area.Inferior - ancoraY : ancoraY - area.Y;
        double maxima = Math.Min(livreX / r.Largura, livreY / r.Altura);
        double minima = TamanhoMinimoMm / (menorLadoMm ?? Math.Min(r.Largura, r.Altura));
        escala = Math.Clamp(escala, minima, Math.Max(minima, maxima));

        double l = r.Largura * escala, a = r.Altura * escala;
        return new Retangulo(direita ? ancoraX : ancoraX - l, baixo ? ancoraY : ancoraY - a, l, a);
    }

    // ---------------- Esticar (deformar), como as alças dos lados no Word ----------------

    /// <summary>
    /// Puxa as <paramref name="bordas"/> até o ponteiro (mm), SEM manter a proporção; as outras bordas ficam paradas.
    /// Não fica menor que 5 mm nem sai da área útil.
    /// </summary>
    public static Retangulo Esticar(Retangulo r, Bordas bordas, double ponteiroX, double ponteiroY, Retangulo area,
        double minimo = TamanhoMinimoMm)
    {
        double x0 = r.X, x1 = r.Direita, y0 = r.Y, y1 = r.Inferior;
        if (bordas.HasFlag(Bordas.Esquerda)) x0 = Math.Clamp(ponteiroX, Math.Min(area.X, x1 - minimo), x1 - minimo);
        if (bordas.HasFlag(Bordas.Direita)) x1 = Math.Clamp(ponteiroX, x0 + minimo, Math.Max(area.Direita, x0 + minimo));
        if (bordas.HasFlag(Bordas.Cima)) y0 = Math.Clamp(ponteiroY, Math.Min(area.Y, y1 - minimo), y1 - minimo);
        if (bordas.HasFlag(Bordas.Baixo)) y1 = Math.Clamp(ponteiroY, y0 + minimo, Math.Max(area.Inferior, y0 + minimo));
        return new Retangulo(x0, y0, x1 - x0, y1 - y0);
    }

    /// <summary>
    /// Como <see cref="Esticar"/>, mas o lado OPOSTO anda junto, ao contrário (Ctrl no corte seco, 15/12/2026): o centro
    /// fica parado e os dois lados mudam igual. Cada lado fica dentro de <paramref name="limite"/> (o máximo até onde a
    /// peça pode ir) e a peça não fica menor que <paramref name="minimo"/>.
    /// </summary>
    public static Retangulo EsticarSimetrico(Retangulo r, Bordas bordas, double ponteiroX, double ponteiroY, Retangulo limite,
        double minimo = TamanhoMinimoMm)
    {
        double x0 = r.X, x1 = r.Direita, y0 = r.Y, y1 = r.Inferior;
        // d > 0 = os dois lados entram; d < 0 = os dois saem.
        static double Limitar(double d, double a0, double a1, double l0, double l1, double minimo) =>
            Math.Clamp(d, Math.Min(0, Math.Max(l0 - a0, a1 - l1)), Math.Max(0, (a1 - a0 - minimo) / 2));
        if (bordas.HasFlag(Bordas.Esquerda) || bordas.HasFlag(Bordas.Direita))
        {
            double d = bordas.HasFlag(Bordas.Esquerda) ? ponteiroX - x0 : x1 - ponteiroX;
            d = Limitar(d, x0, x1, limite.X, limite.Direita, minimo);
            (x0, x1) = (x0 + d, x1 - d);
        }
        if (bordas.HasFlag(Bordas.Cima) || bordas.HasFlag(Bordas.Baixo))
        {
            double d = bordas.HasFlag(Bordas.Cima) ? ponteiroY - y0 : y1 - ponteiroY;
            d = Limitar(d, y0, y1, limite.Y, limite.Inferior, minimo);
            (y0, y1) = (y0 + d, y1 - d);
        }
        return new Retangulo(x0, y0, x1 - x0, y1 - y0);
    }

    /// <summary>Estica o grupo como um bloco: cada peça muda de largura e altura na mesma escala do bloco.</summary>
    public static List<Retangulo> EsticarGrupo(IReadOnlyList<Retangulo> grupo, Bordas bordas,
        double ponteiroX, double ponteiroY, Retangulo area)
    {
        var env = Envolvente(grupo);
        // O bloco não deixa nenhuma peça com lado menor que 5 mm.
        double minL = env.Largura * TamanhoMinimoMm / grupo.Min(r => r.Largura);
        double minA = env.Altura * TamanhoMinimoMm / grupo.Min(r => r.Altura);
        var novo = Esticar(env, bordas, ponteiroX, ponteiroY, area, Math.Max(minL, minA));
        if (!bordas.HasFlag(Bordas.Esquerda) && !bordas.HasFlag(Bordas.Direita)) novo = novo with { X = env.X, Largura = env.Largura };
        if (!bordas.HasFlag(Bordas.Cima) && !bordas.HasFlag(Bordas.Baixo)) novo = novo with { Y = env.Y, Altura = env.Altura };
        double sx = novo.Largura / env.Largura, sy = novo.Altura / env.Altura;
        return grupo.Select(r => new Retangulo(
            novo.X + (r.X - env.X) * sx, novo.Y + (r.Y - env.Y) * sy, r.Largura * sx, r.Altura * sy)).ToList();
    }

    /// <summary>
    /// Moldura (reta, sem o giro) de uma peça cuja caixa na folha foi esticada. Peça girada 90/270: a largura dela
    /// está na vertical da folha. Só para peças retas (0/90/180/270).
    /// </summary>
    public static Retangulo MolduraPelaCaixaEsticada(Retangulo moldura, double graus, Retangulo caixaAntiga, Retangulo caixaNova)
    {
        double sx = caixaAntiga.Largura > 0 ? caixaNova.Largura / caixaAntiga.Largura : 1;
        double sy = caixaAntiga.Altura > 0 ? caixaNova.Altura / caixaAntiga.Altura : 1;
        bool deitada = Math.Abs(Math.Round(graus / 90)) % 2 == 1;
        double l = moldura.Largura * (deitada ? sy : sx), a = moldura.Altura * (deitada ? sx : sy);
        double cx = caixaNova.X + caixaNova.Largura / 2, cy = caixaNova.Y + caixaNova.Altura / 2;
        return new Retangulo(cx - l / 2, cy - a / 2, l, a);
    }

    /// <summary>Peça reta (0/90/180/270): só essas se esticam pelos lados.</summary>
    public static bool Reta(double graus) => Math.Abs(graus / 90 - Math.Round(graus / 90)) < 1e-6;

    // ---------------- Grupo (seleção múltipla) e sobreposição ----------------

    /// <summary>True se as duas peças se cobrem (só encostar não conta).</summary>
    public static bool Sobrepoe(Retangulo a, Retangulo b) =>
        a.X < b.Direita - Medidas.Tolerancia && b.X < a.Direita - Medidas.Tolerancia &&
        a.Y < b.Inferior - Medidas.Tolerancia && b.Y < a.Inferior - Medidas.Tolerancia;

    /// <summary>Nenhuma das peças que estão sendo mexidas cobre uma das que ficaram paradas.</summary>
    public static bool SemSobreposicao(IEnumerable<Retangulo> moveis, IReadOnlyList<Retangulo> fixos) =>
        moveis.All(m => fixos.All(f => !Sobrepoe(m, f)));

    /// <summary>
    /// Lugar para uma peça nova na folha (colar, trazer de outra folha): o <paramref name="desejado"/> se estiver livre;
    /// senão, o lugar livre mais perto dele (procura em passos de 2 mm). Null se não há espaço livre na área útil.
    /// </summary>
    public static Retangulo? LugarLivre(Retangulo desejado, Retangulo area, IReadOnlyList<Retangulo> ocupadas)
    {
        if (desejado.Largura > area.Largura + Medidas.Tolerancia || desejado.Altura > area.Altura + Medidas.Tolerancia) return null;
        var inicio = Mover(desejado, 0, 0, area);
        if (ocupadas.All(o => !Sobrepoe(inicio, o))) return inicio;
        const double passo = 2;
        Retangulo? melhor = null;
        double melhorDist = double.MaxValue;
        for (double y = area.Y; y + desejado.Altura <= area.Inferior + Medidas.Tolerancia; y += passo)
            for (double x = area.X; x + desejado.Largura <= area.Direita + Medidas.Tolerancia; x += passo)
            {
                var r = desejado with { X = x, Y = y };
                double d = (x - inicio.X) * (x - inicio.X) + (y - inicio.Y) * (y - inicio.Y);
                if (d >= melhorDist || ocupadas.Any(o => Sobrepoe(r, o))) continue;
                melhor = r;
                melhorDist = d;
            }
        return melhor;
    }

    /// <summary>Menor retângulo que contém todas as peças.</summary>
    public static Retangulo Envolvente(IReadOnlyList<Retangulo> rs)
    {
        double x = rs.Min(r => r.X), y = rs.Min(r => r.Y);
        return new Retangulo(x, y, rs.Max(r => r.Direita) - x, rs.Max(r => r.Inferior) - y);
    }

    /// <summary>Move o grupo inteiro junto (a formação não muda), sem sair da área útil.</summary>
    public static List<Retangulo> MoverGrupo(IReadOnlyList<Retangulo> grupo, double dx, double dy, Retangulo area)
    {
        var env = Envolvente(grupo);
        var movido = Mover(env, dx, dy, area);
        double rx = movido.X - env.X, ry = movido.Y - env.Y;
        return grupo.Select(r => r with { X = r.X + rx, Y = r.Y + ry }).ToList();
    }

    /// <summary>Redimensiona o grupo como um bloco, puxando um canto do retângulo que envolve todas as peças.</summary>
    public static List<Retangulo> RedimensionarGrupo(IReadOnlyList<Retangulo> grupo, Canto canto,
        double ponteiroX, double ponteiroY, Retangulo area)
    {
        var env = Envolvente(grupo);
        double menorLado = grupo.Min(r => Math.Min(r.Largura, r.Altura));
        var novo = Redimensionar(env, canto, ponteiroX, ponteiroY, area, menorLado);
        double esc = novo.Largura / env.Largura;
        return grupo.Select(r => new Retangulo(
            novo.X + (r.X - env.X) * esc, novo.Y + (r.Y - env.Y) * esc, r.Largura * esc, r.Altura * esc)).ToList();
    }

    /// <summary>
    /// Do último estado sem sobreposição até o desejado: vai o mais longe possível sem cobrir outra peça
    /// (a peça "encosta" e para). Se já começou sobreposta (ajuste antigo), não trava.
    /// </summary>
    public static List<Retangulo> SemSobrepor(IReadOnlyList<Retangulo> ultimoValido, IReadOnlyList<Retangulo> desejado,
        IReadOnlyList<Retangulo> fixos)
    {
        if (SemSobreposicao(desejado, fixos) || !SemSobreposicao(ultimoValido, fixos)) return desejado.ToList();
        double livre = 0, bate = 1;
        for (int i = 0; i < 24; i++)
        {
            double t = (livre + bate) / 2;
            if (SemSobreposicao(Interpolar(ultimoValido, desejado, t), fixos)) livre = t; else bate = t;
        }
        return Interpolar(ultimoValido, desejado, livre);
    }

    /// <summary>
    /// Mover arrastando sem passar por cima de outras peças: encosta e desliza rente à peça do caminho
    /// (continua andando no eixo que está livre), como nos editores de imagem.
    /// </summary>
    public static List<Retangulo> MoverGrupoSemSobrepor(IReadOnlyList<Retangulo> inicial, IReadOnlyList<Retangulo> ultimo,
        double dx, double dy, Retangulo area, IReadOnlyList<Retangulo> fixos)
    {
        var desejado = MoverGrupo(inicial, dx, dy, area);
        if (SemSobreposicao(desejado, fixos) || !SemSobreposicao(ultimo, fixos)) return desejado;

        double udx = ultimo[0].X - inicial[0].X, udy = ultimo[0].Y - inicial[0].Y;
        // Primeiro anda na horizontal e depois na vertical; e o contrário. Fica com o que chegar mais perto.
        var soX = SemSobrepor(ultimo, MoverGrupo(inicial, dx, udy, area), fixos);
        var xDepoisY = SemSobrepor(soX, MoverGrupo(inicial, soX[0].X - inicial[0].X, dy, area), fixos);
        var soY = SemSobrepor(ultimo, MoverGrupo(inicial, udx, dy, area), fixos);
        var yDepoisX = SemSobrepor(soY, MoverGrupo(inicial, dx, soY[0].Y - inicial[0].Y, area), fixos);

        double Distancia(List<Retangulo> r) => Math.Pow(r[0].X - desejado[0].X, 2) + Math.Pow(r[0].Y - desejado[0].Y, 2);
        return Distancia(xDepoisY) <= Distancia(yDepoisX) ? xDepoisY : yDepoisX;
    }

    /// <summary>
    /// Alinha a seleção <b>em relação à folha</b>: bordas = bordas da área útil (margem de segurança); centro = centro do papel.
    /// Com várias peças, o grupo vai junto como um bloco (a formação não muda, como no Canva).
    /// Distribuir espalha as peças com espaços iguais entre elas e até as bordas da área útil.
    /// Devolve null se o resultado deixaria peças umas sobre as outras (aí não se aplica nada).
    /// </summary>
    public static List<Retangulo>? Alinhar(IReadOnlyList<Retangulo> selecao, Alinhamento modo, Retangulo area,
        Papel papel, IReadOnlyList<Retangulo> fixos, bool permitirSobrepor = false)
    {
        if (selecao.Count == 0) return null;
        var env = Envolvente(selecao);
        double cx = papel.LarguraMm / 2, cy = papel.AlturaMm / 2;

        List<Retangulo> Deslocar(double dx, double dy) => selecao.Select(s => s with { X = s.X + dx, Y = s.Y + dy }).ToList();
        var resultado = modo switch
        {
            Alinhamento.Esquerda => Deslocar(area.X - env.X, 0),
            Alinhamento.CentroHorizontal => Deslocar(cx - (env.X + env.Largura / 2), 0),
            Alinhamento.Direita => Deslocar(area.Direita - env.Direita, 0),
            Alinhamento.Topo => Deslocar(0, area.Y - env.Y),
            Alinhamento.Meio => Deslocar(0, cy - (env.Y + env.Altura / 2)),
            Alinhamento.Base => Deslocar(0, area.Inferior - env.Inferior),
            Alinhamento.DistribuirHorizontal => Distribuir(selecao, area, horizontal: true),
            Alinhamento.Equidistante => Equidistante(selecao),
            _ => Distribuir(selecao, area, horizontal: false),
        };
        if (resultado == null) return null;
        resultado = MoverGrupo(resultado, 0, 0, area); // nunca passa da área útil
        return permitirSobrepor || SemSobreposicaoEntreSi(resultado, fixos) ? resultado : null;
    }

    private static bool SemSobreposicaoEntreSi(List<Retangulo> resultado, IReadOnlyList<Retangulo> fixos)
    {
        for (int i = 0; i < resultado.Count; i++)
            for (int j = i + 1; j < resultado.Count; j++)
                if (Sobrepoe(resultado[i], resultado[j])) return false;
        return SemSobreposicao(resultado, fixos);
    }

    /// <summary>
    /// Alinha as peças <b>umas com as outras</b> (como no Canva com várias selecionadas): a referência é o retângulo
    /// que envolve a seleção. Esquerda = todas na borda esquerda dele; centros = no centro dele; etc.
    /// Distribuir: a primeira e a última ficam onde estão e as do meio ganham espaços iguais entre si.
    /// Null se ficariam umas sobre as outras (e isso não é permitido).
    /// </summary>
    public static List<Retangulo>? AlinharEntreSi(IReadOnlyList<Retangulo> selecao, Alinhamento modo, Retangulo area,
        IReadOnlyList<Retangulo> fixos, bool permitirSobrepor = false)
    {
        if (selecao.Count == 0) return null;
        var env = Envolvente(selecao);
        double cx = env.X + env.Largura / 2, cy = env.Y + env.Altura / 2;
        var resultado = modo switch
        {
            Alinhamento.Esquerda => selecao.Select(s => s with { X = env.X }).ToList(),
            Alinhamento.CentroHorizontal => selecao.Select(s => s with { X = cx - s.Largura / 2 }).ToList(),
            Alinhamento.Direita => selecao.Select(s => s with { X = env.Direita - s.Largura }).ToList(),
            Alinhamento.Topo => selecao.Select(s => s with { Y = env.Y }).ToList(),
            Alinhamento.Meio => selecao.Select(s => s with { Y = cy - s.Altura / 2 }).ToList(),
            Alinhamento.Base => selecao.Select(s => s with { Y = env.Inferior - s.Altura }).ToList(),
            Alinhamento.DistribuirHorizontal => DistribuirEntreSi(selecao, horizontal: true),
            Alinhamento.Equidistante => Equidistante(selecao),
            _ => DistribuirEntreSi(selecao, horizontal: false),
        };
        // Espaçar igual anda como um bloco (cada uma presa à área desmancharia o espaço igual).
        resultado = modo == Alinhamento.Equidistante ? MoverGrupo(resultado, 0, 0, area)
            : resultado.Select(r => Mover(r, 0, 0, area)).ToList();
        return permitirSobrepor || SemSobreposicaoEntreSi(resultado, fixos) ? resultado : null;
    }

    /// <summary>Espaços iguais entre as peças, sem mexer na primeira e na última (na ordem em que estão).</summary>
    private static List<Retangulo> DistribuirEntreSi(IReadOnlyList<Retangulo> selecao, bool horizontal)
    {
        var resultado = selecao.ToList();
        if (selecao.Count < 3) return resultado;
        var ordem = Enumerable.Range(0, selecao.Count)
            .OrderBy(i => horizontal ? selecao[i].X + selecao[i].Largura / 2 : selecao[i].Y + selecao[i].Altura / 2).ToList();
        var primeira = selecao[ordem[0]];
        var ultima = selecao[ordem[^1]];
        double inicio = horizontal ? primeira.X : primeira.Y;
        double fim = horizontal ? ultima.Direita : ultima.Inferior;
        double soma = selecao.Sum(r => horizontal ? r.Largura : r.Altura);
        double espaco = (fim - inicio - soma) / (selecao.Count - 1);
        double pos = inicio;
        foreach (var i in ordem)
        {
            var r = selecao[i];
            resultado[i] = horizontal ? r with { X = pos } : r with { Y = pos };
            pos += (horizontal ? r.Largura : r.Altura) + espaco;
        }
        return resultado;
    }

    /// <summary>Espaços iguais entre as peças e até as bordas da área útil (na ordem em que estão). Null se não cabem.</summary>
    private static List<Retangulo>? Distribuir(IReadOnlyList<Retangulo> selecao, Retangulo area, bool horizontal)
    {
        var resultado = selecao.ToList();
        var ordem = Enumerable.Range(0, selecao.Count)
            .OrderBy(i => horizontal ? selecao[i].X : selecao[i].Y).ToList();
        double inicio = horizontal ? area.X : area.Y;
        double tamanho = horizontal ? area.Largura : area.Altura;
        double soma = selecao.Sum(r => horizontal ? r.Largura : r.Altura);
        double espaco = (tamanho - soma) / (selecao.Count + 1);
        if (espaco < -Medidas.Tolerancia) return null;
        espaco = Math.Max(0, espaco);
        double pos = inicio + espaco;
        foreach (var i in ordem)
        {
            var r = selecao[i];
            resultado[i] = horizontal ? r with { X = pos } : r with { Y = pos };
            pos += (horizontal ? r.Largura : r.Altura) + espaco;
        }
        return resultado;
    }

    /// <summary>
    /// "Organizar" do Canva: as peças são lidas em fileiras (pela altura do centro) e, dentro delas, da esquerda para
    /// a direita; depois ficam numa grade arrumada (coluna = a mais larga dela, fileira = a mais alta), cada uma
    /// centrada na sua casa, com o MESMO espaço entre todas. O espaço é a mediana dos espaços que já existiam
    /// (5 mm se elas se encostam ou se sobrepõem). O canto de cima à esquerda do conjunto não sai do lugar.
    /// </summary>
    public static List<Retangulo> Equidistante(IReadOnlyList<Retangulo> selecao)
    {
        var resultado = selecao.ToList();
        if (selecao.Count < 2) return resultado;
        double alturaMedia = selecao.Average(r => r.Altura);
        var fileiras = new List<List<int>>();
        double centroDaFileira = double.NegativeInfinity;
        foreach (int i in Enumerable.Range(0, selecao.Count).OrderBy(i => selecao[i].Y + selecao[i].Altura / 2))
        {
            double c = selecao[i].Y + selecao[i].Altura / 2;
            if (fileiras.Count == 0 || c - centroDaFileira > alturaMedia / 2)
            {
                fileiras.Add([]);
                centroDaFileira = c;
            }
            fileiras[^1].Add(i);
        }
        foreach (var f in fileiras) f.Sort((a, b) => selecao[a].X.CompareTo(selecao[b].X));

        // Espaço de agora (mediana dos positivos, entre vizinhas e entre fileiras).
        var espacos = new List<double>();
        foreach (var f in fileiras)
            for (int k = 1; k < f.Count; k++) espacos.Add(selecao[f[k]].X - selecao[f[k - 1]].Direita);
        for (int k = 1; k < fileiras.Count; k++)
            espacos.Add(fileiras[k].Min(i => selecao[i].Y) - fileiras[k - 1].Max(i => selecao[i].Inferior));
        var positivos = espacos.Where(e => e > 0.5).OrderBy(e => e).ToList();
        double espaco = positivos.Count > 0 ? positivos[positivos.Count / 2] : 5;

        int colunas = fileiras.Max(f => f.Count);
        var larguras = Enumerable.Range(0, colunas)
            .Select(j => fileiras.Where(f => j < f.Count).Max(f => selecao[f[j]].Largura)).ToArray();
        var env = Envolvente(selecao);
        double y = env.Y;
        foreach (var f in fileiras)
        {
            double altura = f.Max(i => selecao[i].Altura);
            double x = env.X;
            for (int j = 0; j < f.Count; j++)
            {
                var r = selecao[f[j]];
                resultado[f[j]] = r with { X = x + (larguras[j] - r.Largura) / 2, Y = y + (altura - r.Altura) / 2 };
                x += larguras[j] + espaco;
            }
            y += altura + espaco;
        }
        return resultado;
    }

    private static List<Retangulo> Interpolar(IReadOnlyList<Retangulo> a, IReadOnlyList<Retangulo> b, double t) =>
        a.Zip(b, (p, q) => new Retangulo(
            p.X + (q.X - p.X) * t, p.Y + (q.Y - p.Y) * t,
            p.Largura + (q.Largura - p.Largura) * t, p.Altura + (q.Altura - p.Altura) * t)).ToList();
}

/// <summary>Linhas auxiliares para a refiladora (guilhotina de corte reto).</summary>
public static class LinhasCorte
{
    public readonly record struct Segmento(double X1, double Y1, double X2, double Y2);

    /// <summary>
    /// Prolonga cada borda das peças até a borda do papel, na mesma reta (vertical ou horizontal).
    /// A linha nunca passa por cima de uma peça: só corre pela margem e pelos espaços entre as peças.
    /// </summary>
    /// <param name="obstaculos">
    /// Peças que não geram linha mas que as linhas não podem atravessar (ex.: peças giradas num ângulo "torto").
    /// </param>
    public static List<Segmento> AteABorda(Papel papel, IReadOnlyList<Retangulo> contornos,
        IReadOnlyList<Retangulo>? obstaculos = null)
    {
        const double tol = Medidas.Tolerancia;
        var segmentos = new List<Segmento>();
        var todos = obstaculos == null ? contornos : [.. contornos, .. obstaculos];

        foreach (var x in Distintos(contornos.SelectMany(c => new[] { c.X, c.Direita })))
        {
            var bloqueios = todos.Where(c => c.X + tol < x && x < c.Direita - tol).Select(c => (c.Y, c.Inferior));
            foreach (var (ini, fim) in Livres(0, papel.AlturaMm, bloqueios))
                segmentos.Add(new Segmento(x, ini, x, fim));
        }
        foreach (var y in Distintos(contornos.SelectMany(c => new[] { c.Y, c.Inferior })))
        {
            var bloqueios = todos.Where(c => c.Y + tol < y && y < c.Inferior - tol).Select(c => (c.X, c.Direita));
            foreach (var (ini, fim) in Livres(0, papel.LarguraMm, bloqueios))
                segmentos.Add(new Segmento(ini, y, fim, y));
        }
        return segmentos;
    }

    private static List<double> Distintos(IEnumerable<double> valores)
    {
        var lista = new List<double>();
        foreach (var v in valores.Order())
            if (lista.Count == 0 || v - lista[^1] > Medidas.Tolerancia) lista.Add(v);
        return lista;
    }

    /// <summary>Trechos de [ini, fim] que não estão cobertos por nenhum bloqueio.</summary>
    private static IEnumerable<(double, double)> Livres(double ini, double fim, IEnumerable<(double A, double B)> bloqueios)
    {
        double atual = ini;
        foreach (var (a, b) in bloqueios.OrderBy(b => b.A))
        {
            if (a > atual + Medidas.Tolerancia) yield return (atual, Math.Min(a, fim));
            atual = Math.Max(atual, b);
            if (atual >= fim) yield break;
        }
        if (fim > atual + Medidas.Tolerancia) yield return (atual, fim);
    }
}
