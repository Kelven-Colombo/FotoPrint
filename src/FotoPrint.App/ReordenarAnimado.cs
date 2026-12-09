namespace FotoPrint.App;

/// <summary>
/// Conta de "arrastar para mudar a ordem", como no Canva: a linha levada segue o mouse e, assim que o meio dela
/// passa do meio da vizinha, as outras deslizam para abrir o espaço (com uma animação curta). Serve para a lista de
/// imagens e para o painel Camadas. Tudo em pixels, na coordenada do conteúdo (sem a rolagem).
/// </summary>
sealed class ReordenarAnimado
{
    private readonly float[] _alturas;
    private readonly float _vao, _topo;
    private readonly float[] _y;
    private readonly float _pega;

    /// <summary>Linha levada (índice na ordem de antes).</summary>
    public int Levada { get; }
    /// <summary>Lugar onde a linha levada vai entrar (0 = primeira).</summary>
    public int Destino { get; private set; }
    /// <summary>Topo da linha levada (segue o mouse).</summary>
    public float YLevada { get; private set; }

    /// <param name="alturas">Altura de cada linha, na ordem atual.</param>
    /// <param name="vao">Espaço entre uma linha e a outra.</param>
    /// <param name="topo">Onde a primeira linha começa.</param>
    public ReordenarAnimado(float[] alturas, float vao, float topo, int levada, float mouseY)
    {
        _alturas = alturas;
        _vao = vao;
        _topo = topo;
        Levada = Destino = levada;
        _y = new float[alturas.Length];
        float y = topo;
        for (int i = 0; i < alturas.Length; i++) { _y[i] = y; y += alturas[i] + vao; }
        YLevada = _y[levada];
        _pega = mouseY - YLevada;
    }

    public int Quantidade => _alturas.Length;
    public float Altura(int i) => _alturas[i];

    /// <summary>Fim da última linha (para limitar até onde a levada vai).</summary>
    private float Fim => _topo + _alturas.Sum() + _vao * Math.Max(0, _alturas.Length - 1);

    /// <summary>O mouse andou: a levada vai junto e o lugar de entrada é o mais perto do meio dela.</summary>
    public void Mover(float mouseY)
    {
        float h = _alturas[Levada];
        YLevada = Math.Clamp(mouseY - _pega, _topo - h / 2, Fim - h / 2);
        float meio = YLevada + h / 2;
        int melhor = 0;
        float distancia = float.MaxValue;
        for (int k = 0; k < _alturas.Length; k++)
        {
            float d = Math.Abs(TopoNoLugar(k) + h / 2 - meio);
            if (d < distancia) { distancia = d; melhor = k; }
        }
        Destino = melhor;
    }

    /// <summary>Topo da levada se ela entrar no lugar k.</summary>
    private float TopoNoLugar(int k)
    {
        float y = _topo;
        int contadas = 0;
        for (int i = 0; i < _alturas.Length && contadas < k; i++)
        {
            if (i == Levada) continue;
            y += _alturas[i] + _vao;
            contadas++;
        }
        return y;
    }

    /// <summary>Ordem final (índices de antes): as outras na mesma ordem e a levada no destino.</summary>
    public List<int> OrdemFinal()
    {
        var ordem = Enumerable.Range(0, _alturas.Length).Where(i => i != Levada).ToList();
        ordem.Insert(Math.Clamp(Destino, 0, ordem.Count), Levada);
        return ordem;
    }

    /// <summary>Onde a linha i deve ficar agora (as outras abrem espaço para a levada).</summary>
    public float Alvo(int i)
    {
        var ordem = OrdemFinal();
        float y = _topo;
        foreach (int j in ordem)
        {
            if (j == i) return y;
            y += _alturas[j] + _vao;
        }
        return y;
    }

    /// <summary>Topo do lugar onde a levada vai cair (o espaço vazio).</summary>
    public float TopoDoDestino => Alvo(Levada);

    /// <summary>Linha que saiu do lugar por causa da levada (fica destacada enquanto arrasta).</summary>
    public bool Afetada(int i) =>
        i != Levada && (Levada < Destino ? i > Levada && i <= Destino : i >= Destino && i < Levada);

    /// <summary>Topo da linha i na tela agora (a levada segue o mouse; as outras, a animação).</summary>
    public float Y(int i) => i == Levada ? YLevada : _y[i];

    /// <summary>Soltou: a levada também desliza até o lugar dela.</summary>
    public bool Soltando { get; set; }

    /// <summary>Um passo da animação (as linhas deslizam até o lugar novo). True = ainda está andando.</summary>
    public bool Passo()
    {
        bool andando = false;
        var ordem = OrdemFinal();
        float y = _topo;
        foreach (int j in ordem)
        {
            if (j == Levada && Soltando)
            {
                float d = y - YLevada;
                if (Math.Abs(d) < 0.5f) YLevada = y;
                else { YLevada += d * 0.38f; andando = true; }
            }
            else if (j != Levada)
            {
                float d = y - _y[j];
                if (Math.Abs(d) < 0.5f) _y[j] = y;
                else { _y[j] += d * 0.38f; andando = true; }
            }
            y += _alturas[j] + _vao;
        }
        return andando;
    }
}
