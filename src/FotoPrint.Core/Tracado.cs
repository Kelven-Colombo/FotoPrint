namespace FotoPrint.Core;

/// <summary>
/// "Traçar" como no Silhouette Studio: acha a borda da figura de um PNG sem fundo (pela transparência) e devolve
/// o contorno de fora de cada parte, já afastado <c>distanciaPx</c> da figura (o "offset" do Silhouette, para a borda
/// branca de adesivo). Buracos de dentro são ignorados (só o contorno de fora, que é o que se corta).
/// Tudo em pixels da imagem (o centro do pixel (0,0) fica em (0,5; 0,5)); quem chama converte para mm.
/// </summary>
public static class Tracado
{
    public readonly record struct Ponto(double X, double Y);

    /// <param name="alfa">Transparência de cada pixel (linha a linha, 0 = transparente, 255 = opaco).</param>
    /// <param name="limiar">Acima disso conta como figura.</param>
    /// <param name="distanciaPx">Afastamento do contorno (0 = rente à figura).</param>
    /// <param name="areaMinimaPx">Partes menores que isso (sujeira, pixels soltos) são ignoradas.</param>
    public static List<List<Ponto>> Contornos(byte[] alfa, int largura, int altura, byte limiar = 40, double distanciaPx = 0,
        double areaMinimaPx = 12)
    {
        if (largura <= 0 || altura <= 0 || alfa.Length < largura * altura) return [];
        int folga = (int)Math.Ceiling(Math.Max(0, distanciaPx)) + 2;
        int w = largura + 2 * folga, h = altura + 2 * folga;
        var dentro = new bool[w * h];
        for (int y = 0; y < altura; y++)
            for (int x = 0; x < largura; x++)
                dentro[(y + folga) * w + x + folga] = alfa[y * largura + x] > limiar;

        if (distanciaPx > 0.01) dentro = Dilatar(dentro, w, h, distanciaPx);
        PreencherBuracos(dentro, w, h);

        var contornos = new List<List<Ponto>>();
        foreach (var laco in Lacos(dentro, w, h))
        {
            if (Math.Abs(Area(laco)) < areaMinimaPx) continue;
            var limpo = Simplificar(laco, 0.8);
            limpo = Simplificar(Suavizar(Suavizar(limpo)), 0.15);
            if (limpo.Count < 3) continue;
            contornos.Add(limpo.Select(p => new Ponto(p.X - folga, p.Y - folga)).ToList());
        }
        return contornos;
    }

    /// <summary>Área com sinal (fórmula do laço).</summary>
    public static double Area(IReadOnlyList<Ponto> p)
    {
        double s = 0;
        for (int i = 0; i < p.Count; i++)
        {
            var a = p[i];
            var b = p[(i + 1) % p.Count];
            s += a.X * b.Y - b.X * a.Y;
        }
        return s / 2;
    }

    /// <summary>Engorda a figura: entra tudo que está a até <paramref name="raio"/> px de um pixel da figura (distância real).</summary>
    private static bool[] Dilatar(bool[] dentro, int w, int h, double raio)
    {
        const double Infinito = 1e20;
        var d = new double[w * h];
        for (int i = 0; i < d.Length; i++) d[i] = dentro[i] ? 0 : Infinito;
        // Transformada de distância exata (Felzenszwalb): colunas, depois linhas.
        var f = new double[Math.Max(w, h)];
        var saida = new double[Math.Max(w, h)];
        var v = new int[Math.Max(w, h)];
        var z = new double[Math.Max(w, h) + 1];
        for (int x = 0; x < w; x++)
        {
            for (int y = 0; y < h; y++) f[y] = d[y * w + x];
            Distancia1D(f, h, saida, v, z);
            for (int y = 0; y < h; y++) d[y * w + x] = saida[y];
        }
        for (int y = 0; y < h; y++)
        {
            Array.Copy(d, y * w, f, 0, w);
            Distancia1D(f, w, saida, v, z);
            Array.Copy(saida, 0, d, y * w, w);
        }
        double r2 = raio * raio;
        var r = new bool[w * h];
        for (int i = 0; i < r.Length; i++) r[i] = d[i] <= r2;
        return r;
    }

    private static void Distancia1D(double[] f, int n, double[] d, int[] v, double[] z)
    {
        int k = 0;
        v[0] = 0;
        z[0] = double.NegativeInfinity;
        z[1] = double.PositiveInfinity;
        for (int q = 1; q < n; q++)
        {
            double s = ((f[q] + (double)q * q) - (f[v[k]] + (double)v[k] * v[k])) / (2.0 * q - 2.0 * v[k]);
            while (s <= z[k] && k > 0)
            {
                k--;
                s = ((f[q] + (double)q * q) - (f[v[k]] + (double)v[k] * v[k])) / (2.0 * q - 2.0 * v[k]);
            }
            k++;
            v[k] = q;
            z[k] = s;
            z[k + 1] = double.PositiveInfinity;
        }
        k = 0;
        for (int q = 0; q < n; q++)
        {
            while (z[k + 1] < q) k++;
            int p = v[k];
            d[q] = (double)(q - p) * (q - p) + f[p];
        }
    }

    /// <summary>Tudo que o fundo de fora não alcança vira figura (tira os buracos de dentro).</summary>
    private static void PreencherBuracos(bool[] dentro, int w, int h)
    {
        var fora = new bool[w * h];
        var fila = new Queue<int>();
        void Por(int i) { if (!dentro[i] && !fora[i]) { fora[i] = true; fila.Enqueue(i); } }
        for (int x = 0; x < w; x++) { Por(x); Por((h - 1) * w + x); }
        for (int y = 0; y < h; y++) { Por(y * w); Por(y * w + w - 1); }
        while (fila.Count > 0)
        {
            int i = fila.Dequeue();
            int x = i % w, y = i / w;
            if (x > 0) Por(i - 1);
            if (x < w - 1) Por(i + 1);
            if (y > 0) Por(i - w);
            if (y < h - 1) Por(i + w);
        }
        for (int i = 0; i < dentro.Length; i++) if (!fora[i]) dentro[i] = true;
    }

    /// <summary>Quadrados marchando: os laços fechados da borda, ligando os meios das arestas entre os centros dos pixels.</summary>
    private static List<List<Ponto>> Lacos(bool[] dentro, int w, int h)
    {
        // Pontos em coordenadas dobradas (inteiras): (2X, 2Y).
        var vizinhos = new Dictionary<long, (long A, long B)>();
        static long Chave(int x2, int y2) => ((long)x2 << 32) | (uint)y2;
        void Ligar(long a, long b)
        {
            vizinhos[a] = vizinhos.TryGetValue(a, out var va) ? (va.A, b) : (b, long.MinValue);
            vizinhos[b] = vizinhos.TryGetValue(b, out var vb) ? (vb.A, a) : (a, long.MinValue);
        }
        bool Em(int x, int y) => x >= 0 && y >= 0 && x < w && y < h && dentro[y * w + x];
        for (int y = 0; y < h - 1; y++)
            for (int x = 0; x < w - 1; x++)
            {
                int caso = (Em(x, y) ? 8 : 0) | (Em(x + 1, y) ? 4 : 0) | (Em(x + 1, y + 1) ? 2 : 0) | (Em(x, y + 1) ? 1 : 0);
                if (caso is 0 or 15) continue;
                long t = Chave(2 * x + 2, 2 * y + 1), r = Chave(2 * x + 3, 2 * y + 2);
                long b = Chave(2 * x + 2, 2 * y + 3), l = Chave(2 * x + 1, 2 * y + 2);
                switch (caso)
                {
                    case 1: Ligar(l, b); break;
                    case 2: Ligar(b, r); break;
                    case 3: Ligar(l, r); break;
                    case 4: Ligar(t, r); break;
                    case 5: Ligar(t, r); Ligar(l, b); break;
                    case 6: Ligar(t, b); break;
                    case 7: Ligar(t, l); break;
                    case 8: Ligar(t, l); break;
                    case 9: Ligar(t, b); break;
                    case 10: Ligar(t, l); Ligar(b, r); break;
                    case 11: Ligar(t, r); break;
                    case 12: Ligar(l, r); break;
                    case 13: Ligar(r, b); break;
                    case 14: Ligar(l, b); break;
                }
            }
        var lacos = new List<List<Ponto>>();
        var visto = new HashSet<long>();
        foreach (var inicio in vizinhos.Keys)
        {
            if (visto.Contains(inicio)) continue;
            var laco = new List<Ponto>();
            long anterior = long.MinValue, atual = inicio;
            while (atual != long.MinValue && visto.Add(atual))
            {
                laco.Add(new Ponto((atual >> 32) / 2.0, (int)(atual & 0xFFFFFFFF) / 2.0));
                var (a, b) = vizinhos[atual];
                long proximo = a != anterior ? a : b;
                anterior = atual;
                atual = proximo;
            }
            if (laco.Count >= 3) lacos.Add(laco);
        }
        return lacos;
    }

    /// <summary>Douglas-Peucker num laço fechado: tira pontos que se afastam menos que <paramref name="tolerancia"/> da reta.</summary>
    public static List<Ponto> Simplificar(List<Ponto> laco, double tolerancia)
    {
        if (laco.Count < 4) return laco;
        // Corta o laço no ponto mais longe do primeiro: duas linhas abertas.
        int longe = 0;
        double maior = -1;
        for (int i = 1; i < laco.Count; i++)
        {
            double dx = laco[i].X - laco[0].X, dy = laco[i].Y - laco[0].Y, d = dx * dx + dy * dy;
            if (d > maior) { maior = d; longe = i; }
        }
        var manter = new bool[laco.Count];
        manter[0] = manter[longe] = true;
        Marcar(laco, 0, longe, tolerancia, manter);
        var fechado = laco.Concat([laco[0]]).ToList();
        var manterFechado = new bool[fechado.Count];
        Array.Copy(manter, manterFechado, laco.Count);
        Marcar(fechado, longe, fechado.Count - 1, tolerancia, manterFechado);
        for (int i = 0; i < laco.Count; i++) manter[i] |= manterFechado[i];
        return laco.Where((_, i) => manter[i]).ToList();
    }

    private static void Marcar(List<Ponto> p, int ini, int fim, double tol, bool[] manter)
    {
        var pilha = new Stack<(int, int)>();
        pilha.Push((ini, fim));
        while (pilha.Count > 0)
        {
            var (a, b) = pilha.Pop();
            if (b <= a + 1) continue;
            double ax = p[a].X, ay = p[a].Y, bx = p[b].X, by = p[b].Y;
            double dx = bx - ax, dy = by - ay, len = Math.Sqrt(dx * dx + dy * dy);
            int idx = -1;
            double maior = tol;
            for (int i = a + 1; i < b; i++)
            {
                double d = len < 1e-9 ? Math.Sqrt((p[i].X - ax) * (p[i].X - ax) + (p[i].Y - ay) * (p[i].Y - ay))
                    : Math.Abs(dy * p[i].X - dx * p[i].Y + bx * ay - by * ax) / len;
                if (d > maior) { maior = d; idx = i; }
            }
            if (idx < 0) continue;
            manter[idx] = true;
            pilha.Push((a, idx));
            pilha.Push((idx, b));
        }
    }

    /// <summary>Chaikin: arredonda os cantos em degrau (um passo).</summary>
    public static List<Ponto> Suavizar(List<Ponto> laco)
    {
        if (laco.Count < 3) return laco;
        var r = new List<Ponto>(laco.Count * 2);
        for (int i = 0; i < laco.Count; i++)
        {
            var a = laco[i];
            var b = laco[(i + 1) % laco.Count];
            r.Add(new Ponto(0.75 * a.X + 0.25 * b.X, 0.75 * a.Y + 0.25 * b.Y));
            r.Add(new Ponto(0.25 * a.X + 0.75 * b.X, 0.25 * a.Y + 0.75 * b.Y));
        }
        return r;
    }
}
