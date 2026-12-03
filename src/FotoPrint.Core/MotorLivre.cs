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
    public static List<FolhaLivre> Empacotar(IReadOnlyList<(double Largura, double Altura)> pecas, Retangulo area, double espacamentoMm,
        IReadOnlyList<bool>? sozinha = null)
    {
        var folhas = new List<FolhaLivre>();
        if (area.Largura <= 0 || area.Altura <= 0) return folhas;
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
}
