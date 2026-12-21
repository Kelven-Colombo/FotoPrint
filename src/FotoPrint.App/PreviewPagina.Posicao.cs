using System.Drawing.Drawing2D;
using FotoPrint.Core;

namespace FotoPrint.App;

sealed partial class PreviewPagina
{
    // ---------------- Painel "Posição" (medidas digitadas) ----------------

    private List<int> SelecaoValida => _selecao.Where(i => i < Ocupadas).Order().ToList();

    /// <summary>Espaço que a seleção ocupa na folha (as peças já giradas), em mm; null sem seleção.</summary>
    public Retangulo? CaixaDaSelecao => SelecaoValida is { Count: > 0 } s ? EdicaoPagina.Envolvente(s.Select(Caixa).ToList()) : null;

    /// <summary>A peça selecionada (moldura reta e giro), quando só uma está selecionada.</summary>
    public (int Indice, Retangulo Moldura, double Giro)? PecaSozinha =>
        SelecaoValida is [var i] ? (i, CelulasAtuais[i], Giro(i)) : null;

    /// <summary>Leva a seleção (como um bloco) até o canto x, y (mm), sem sair da área útil.</summary>
    public void PosicionarSelecao(double x, double y)
    {
        if (_modo != ModoEdicao.Layout || LayoutFolha == null || SelecaoBloqueada || CaixaDaSelecao is not { } caixa) return;
        IniciarGrupo(Acao.Nenhuma);
        double dx = x - caixa.X, dy = y - caixa.Y;
        AplicarGrupo(PermitirSobrepor ? EdicaoPagina.MoverGrupo(_grupoInicial, dx, dy, Livre)
            : EdicaoPagina.MoverGrupoSemSobrepor(_grupoInicial, _grupoInicial, dx, dy, Livre, _fixos));
        _acao = Acao.Nenhuma;
        Invalidate();
    }

    /// <summary>Nova largura × altura (mm) da peça selecionada, no mesmo centro; nunca sai da área útil.</summary>
    public void MedirSelecao(double largura, double altura)
    {
        if (_modo != ModoEdicao.Layout || LayoutFolha == null || SelecaoBloqueada || PecaSozinha is not { } p) return;
        largura = Math.Max(5, largura);
        altura = Math.Max(5, altura);
        double cx = p.Moldura.X + p.Moldura.Largura / 2, cy = p.Moldura.Y + p.Moldura.Altura / 2;
        var nova = EdicaoPagina.CaberGirado(new Retangulo(cx - largura / 2, cy - altura / 2, largura, altura), p.Giro, Livre);
        EdicaoIniciada?.Invoke();
        CelulasAlteradas?.Invoke(new Dictionary<int, Retangulo> { [p.Indice] = nova });
        Invalidate();
    }

    /// <summary>Giro (graus) da peça selecionada; se girada não couber, diminui só o necessário.</summary>
    public void GirarSelecao(double giro)
    {
        if (_modo != ModoEdicao.Layout || LayoutFolha == null || SelecaoBloqueada || PecaSozinha is not { } p) return;
        giro = ((giro % 360) + 360) % 360;
        EdicaoIniciada?.Invoke();
        GiroAlterado?.Invoke(p.Indice, giro, EdicaoPagina.CaberGirado(p.Moldura, giro, Livre));
        Invalidate();
    }

    /// <summary>Fecha uma edição feita por fora (painel Posição): entra no Ctrl+Z.</summary>
    public void ConcluirEdicao() => EdicaoConcluida?.Invoke();

    /// <summary>
    /// Só as casas com foto são peças de verdade: as vazias (tracejadas) não se selecionam,
    /// não bloqueiam o caminho e não servem de guia.
    /// </summary>
    private int Ocupadas => Math.Min(Pecas.Count, CelulasAtuais.Count);

    private double Giro(int i) => Renderizador.GiroDaPeca(GiroDasPecas, i);

    /// <summary>Espaço (reto) que a peça ocupa na folha, já girada.</summary>
    private Retangulo Caixa(int i) => EdicaoPagina.EnvolventeGirado(CelulasAtuais[i], Giro(i));

    private PointF PontoTela(double xMm, double yMm)
    {
        var (e, ox, oy) = Transformacao();
        return new PointF(ox + (float)xMm * e, oy + (float)yMm * e);
    }

    /// <summary>Os 4 cantos da peça girada, na tela (para desenhar o contorno de seleção).</summary>
    private PointF[] CantosNaTela(int i)
    {
        var m = CelulasAtuais[i];
        double cx = m.X + m.Largura / 2, cy = m.Y + m.Altura / 2, rad = Giro(i) * Math.PI / 180;
        double cos = Math.Cos(rad), sin = Math.Sin(rad);
        PointF P(double x, double y)
        {
            double dx = x - cx, dy = y - cy;
            return PontoTela(cx + dx * cos - dy * sin, cy + dx * sin + dy * cos);
        }
        return [P(m.X, m.Y), P(m.Direita, m.Y), P(m.Direita, m.Inferior), P(m.X, m.Inferior)];
    }

    /// <summary>
    /// Contorno da peça na tela seguindo a FORMA dela (cantos arredondados, oval, coração...), girado junto. É o
    /// contorno fino de referência, o de "sob o mouse" e o de selecionada.
    /// </summary>
    private GraphicsPath ContornoNaTela(int i)
    {
        var m = CelulasAtuais[i];
        var item = i < Pecas.Count ? Pecas[i] : null;
        var forma = Molduras.FormaDaPeca(item != null ? Renderizador.MolduraDe(item) : null, Preset?.Formato ?? Formato.Retangulo);
        double raio = forma == FormaMoldura.Retangulo && item != null ? Renderizador.RaioDosCantos(item, m, Formato.Retangulo) : 0;
        var path = Renderizador.CaminhoForma(forma, m, raio);
        var (e, ox, oy) = Transformacao();
        using var matriz = new Matrix();
        matriz.Translate(ox, oy);
        matriz.Scale(e, e);
        double giro = Giro(i);
        if (giro != 0) matriz.RotateAt((float)giro, new PointF((float)(m.X + m.Largura / 2), (float)(m.Y + m.Altura / 2)));
        path.Transform(matriz);
        return path;
    }
}
