namespace FotoPrint.Core;

/// <summary>Uma folha do modo livre: onde fica cada peça (índices na fila original, na ordem).</summary>
public sealed class FolhaLivre
{
    public List<int> Indices { get; } = [];
    public List<Retangulo> Molduras { get; } = [];
}

/// <summary>
/// Modo livre (sem preset): cada foto é um elemento com a SUA medida, como no Canva.
/// O motor arruma as peças nas folhas em linhas, na ordem da lista (da esquerda para a direita, de cima
/// para baixo), abrindo folha nova quando não cabe mais. O bloco de cada folha fica centralizado na área útil.
/// Depois a pessoa pode mover/redimensionar à mão (Editar página), como nos presets.
/// </summary>
public static class MotorLivre
{
    /// <summary>Peça maior que a área útil é reduzida (mantendo a proporção) para caber.</summary>
    public static (double Largura, double Altura) CaberNaArea(double largura, double altura, Retangulo area)
    {
        if (largura <= 0 || altura <= 0) return (0, 0);
        double k = Math.Min(1, Math.Min(area.Largura / largura, area.Altura / altura));
        return (largura * k, altura * k);
    }

    /// <param name="sozinha">
    /// Peças que ficam numa folha só delas (ex.: páginas de PDF, que já são uma folha): fecham a folha antes e depois.
    /// Null = todas podem dividir a folha.
    /// </param>
    /// <param name="zonasProibidas">Zonas onde nada entra (marcas de registro do Silhouette): as peças desviam delas.</param>
    public static List<FolhaLivre> Empacotar(IReadOnlyList<(double Largura, double Altura)> pecas, Retangulo area, double espacamentoMm,
        IReadOnlyList<bool>? sozinha = null, IReadOnlyList<Retangulo>? zonasProibidas = null)
    {
        var folhas = new List<FolhaLivre>();
        if (area.Largura <= 0 || area.Altura <= 0) return folhas;
        if (zonasProibidas is { Count: > 0 }) return EmpacotarDesviando(pecas, area, espacamentoMm, sozinha, zonasProibidas);
        double esp = Math.Max(0, espacamentoMm);
        const double tol = Medidas.Tolerancia;

        // Monta as linhas de cada folha (posições relativas ao canto do bloco).
        var atual = new FolhaLivre();
        var linhas = new List<(int Inicio, int Fim, double Altura, double Largura)>(); // índices em atual.Molduras
        double x = 0, y = 0, alturaLinha = 0;
        int inicioLinha = 0;

        void FecharLinha()
        {
            if (atual.Molduras.Count > inicioLinha)
                linhas.Add((inicioLinha, atual.Molduras.Count, alturaLinha, x - esp));
            inicioLinha = atual.Molduras.Count;
        }

        void FecharFolha()
        {
            FecharLinha();
            if (atual.Molduras.Count == 0) return;
            // Centraliza o bloco na área útil; cada linha centralizada na largura do bloco.
            double alturaBloco = linhas.Sum(l => l.Altura) + esp * Math.Max(0, linhas.Count - 1);
            double larguraBloco = linhas.Max(l => l.Largura);
            double ox = area.X + (area.Largura - larguraBloco) / 2;
            double oy = area.Y + (area.Altura - alturaBloco) / 2;
            foreach (var l in linhas)
            {
                double dx = ox + (larguraBloco - l.Largura) / 2;
                for (int i = l.Inicio; i < l.Fim; i++)
                {
                    var m = atual.Molduras[i];
                    // Dentro da linha, cada peça fica centralizada na altura da linha.
                    atual.Molduras[i] = m with { X = m.X + dx, Y = m.Y + oy + (l.Altura - m.Altura) / 2 };
                }
            }
            folhas.Add(atual);
            atual = new FolhaLivre();
            linhas.Clear();
            x = y = alturaLinha = 0;
            inicioLinha = 0;
        }

        bool anteriorSozinha = false;
        for (int i = 0; i < pecas.Count; i++)
        {
            var (l, a) = CaberNaArea(pecas[i].Largura, pecas[i].Altura, area);
            if (l <= 0 || a <= 0) continue;
            bool esta = sozinha != null && i < sozinha.Count && sozinha[i];
            // Peça "sozinha" (ou a que vem logo depois dela) começa folha nova.
            if ((esta || anteriorSozinha) && atual.Molduras.Count > 0) FecharFolha();
            anteriorSozinha = esta;

            // Não cabe na linha: nova linha.
            if (x > 0 && x + l > area.Largura + tol)
            {
                FecharLinha();
                y += alturaLinha + esp;
                x = 0;
                alturaLinha = 0;
            }
            // Não cabe na folha: nova folha.
            if (y > 0 && y + a > area.Altura + tol)
                FecharFolha();
            // (y é relativo ao bloco; a linha é guardada já com o y certo)
            atual.Indices.Add(i);
            atual.Molduras.Add(new Retangulo(x, y, l, a));
            x += l + esp;
            alturaLinha = Math.Max(alturaLinha, a);
        }
        FecharFolha();
        return folhas;
    }

    /// <summary>
    /// "Juntar tudo na mesma folha": todas as peças numa folha só, na ordem da lista ou, se só assim couber, das mais altas
    /// para as mais baixas. A escala é 1 quando cabem no tamanho que têm; senão, a maior com que todas cabem (a mesma para
    /// todas; o espaço entre elas acompanha). Os índices da folha são os da lista. Null se nem pequenas elas cabem.
    /// </summary>
    public static (double Escala, FolhaLivre Folha)? JuntarNumaFolha(IReadOnlyList<(double Largura, double Altura)> pecas, Retangulo area,
        double espacamentoMm, IReadOnlyList<Retangulo>? zonasProibidas = null)
    {
        if (pecas.Count == 0 || area.Largura <= 0 || area.Altura <= 0) return null;
        var naOrdem = Enumerable.Range(0, pecas.Count).ToList();
        var porAltura = naOrdem.OrderByDescending(i => pecas[i].Altura).ToList();

        FolhaLivre? Tentar(double escala)
        {
            foreach (var ordem in new[] { naOrdem, porAltura })
            {
                var folhas = Empacotar(ordem.Select(i => (pecas[i].Largura * escala, pecas[i].Altura * escala)).ToList(), area, espacamentoMm * escala, null, zonasProibidas);
                if (folhas.Count != 1 || folhas[0].Indices.Count != pecas.Count) continue;
                var folha = new FolhaLivre();
                folha.Indices.AddRange(folhas[0].Indices.Select(k => ordem[k]));
                folha.Molduras.AddRange(folhas[0].Molduras);
                return folha;
            }
            return null;
        }

        if (Tentar(1) is { } inteira) return (1, inteira);
        (double Escala, FolhaLivre Folha)? melhor = null;
        double cabe = 0, naoCabe = 1;
        for (int k = 0; k < 24; k++)
        {
            double meio = (cabe + naoCabe) / 2;
            if (Tentar(meio) is { } folha) { melhor = (meio, folha); cabe = meio; }
            else naoCabe = meio;
        }
        return melhor;
    }

    /// <summary>
    /// Como o <see cref="Empacotar"/>, mas desviando das zonas proibidas (cantos das marcas do Silhouette): cada peça
    /// vai no primeiro lugar livre da linha (pulando a zona), linhas de cima para baixo. No fim, cada linha e o bloco são
    /// centralizados só se isso não puser nenhuma peça numa zona.
    /// </summary>
    private static List<FolhaLivre> EmpacotarDesviando(IReadOnlyList<(double Largura, double Altura)> pecas, Retangulo area,
        double espacamentoMm, IReadOnlyList<bool>? sozinha, IReadOnlyList<Retangulo> zonas)
    {
        var folhas = new List<FolhaLivre>();
        double esp = Math.Max(0, espacamentoMm);
        const double tol = Medidas.Tolerancia;
        var atual = new FolhaLivre();
        var linhas = new List<(int Inicio, int Fim)>();
        double x = area.X, y = area.Y, alturaLinha = 0;
        int inicioLinha = 0;

        bool Livre(Retangulo r) => !MarcasSilhouette.Toca(r, zonas);
        bool TodasLivres(IEnumerable<Retangulo> rs) => rs.All(Livre);

        void FecharLinha()
        {
            if (atual.Molduras.Count > inicioLinha) linhas.Add((inicioLinha, atual.Molduras.Count));
            inicioLinha = atual.Molduras.Count;
        }

        void FecharFolha()
        {
            FecharLinha();
            if (atual.Molduras.Count > 0)
            {
                // Centraliza cada linha na largura (se não cair numa zona) e depois o bloco na altura.
                foreach (var (ini, fim) in linhas)
                {
                    double direita = Enumerable.Range(ini, fim - ini).Max(i => atual.Molduras[i].Direita);
                    double dx = (area.Direita - direita) / 2;
                    var movidas = Enumerable.Range(ini, fim - ini).Select(i => atual.Molduras[i] with { X = atual.Molduras[i].X + dx }).ToList();
                    if (dx > tol && TodasLivres(movidas))
                        for (int k = 0; k < movidas.Count; k++) atual.Molduras[ini + k] = movidas[k];
                }
                double baixo = atual.Molduras.Max(m => m.Inferior);
                double dy = (area.Inferior - baixo) / 2;
                var descidas = atual.Molduras.Select(m => m with { Y = m.Y + dy }).ToList();
                if (dy > tol && TodasLivres(descidas))
                    for (int k = 0; k < descidas.Count; k++) atual.Molduras[k] = descidas[k];
                folhas.Add(atual);
            }
            atual = new FolhaLivre();
            linhas.Clear();
            x = area.X; y = area.Y; alturaLinha = 0;
            inicioLinha = 0;
        }

        // Primeiro lugar livre na faixa da linha atual, a partir de x; null = não cabe nesta linha.
        Retangulo? LugarNaLinha(double l, double a)
        {
            if (y + a > area.Inferior + tol) return null;
            double px = x;
            while (px + l <= area.Direita + tol)
            {
                var r = new Retangulo(px, y, l, a);
                var bate = zonas.Where(z => EdicaoPagina.Sobrepoe(r, z)).ToList();
                if (bate.Count == 0) return r;
                px = Math.Max(px + tol * 10, bate.Max(z => z.Direita) + esp);
            }
            return null;
        }

        bool anteriorSozinha = false;
        for (int i = 0; i < pecas.Count; i++)
        {
            var (l, a) = CaberNaArea(pecas[i].Largura, pecas[i].Altura, area);
            if (l <= 0 || a <= 0) continue;
            bool esta = sozinha != null && i < sozinha.Count && sozinha[i];
            if ((esta || anteriorSozinha) && atual.Molduras.Count > 0) FecharFolha();
            anteriorSozinha = esta;

            Retangulo? lugar = null;
            for (int tentativa = 0; tentativa < 1000 && lugar == null; tentativa++)
            {
                lugar = LugarNaLinha(l, a);
                if (lugar != null) break;
                if (alturaLinha > 0)
                {
                    // Linha cheia: próxima linha.
                    FecharLinha();
                    y += alturaLinha + esp;
                    x = area.X;
                    alturaLinha = 0;
                    continue;
                }
                // Linha vazia e não coube (a zona tampa a faixa): desce até o fim da zona que está no caminho.
                double proximo = zonas.Where(z => z.Inferior > y + tol).Select(z => z.Inferior).DefaultIfEmpty(double.NaN).Min();
                if (!double.IsNaN(proximo) && proximo + a <= area.Inferior + tol) { y = proximo; x = area.X; continue; }
                if (atual.Molduras.Count > 0) { FecharFolha(); continue; }
                // Folha vazia e nem assim cabe: fica no canto de baixo à direita (o canto livre).
                lugar = new Retangulo(area.Direita - l, area.Inferior - a, l, a);
            }
            if (lugar is not { } r) continue;
            atual.Indices.Add(i);
            atual.Molduras.Add(r);
            x = r.Direita + esp;
            alturaLinha = Math.Max(alturaLinha, r.Inferior - y);
        }
        FecharFolha();
        return folhas;
    }
}
