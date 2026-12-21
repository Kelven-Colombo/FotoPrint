using System.Drawing.Drawing2D;
using FotoPrint.Core;

namespace FotoPrint.App;

sealed partial class PreviewPagina
{
    // ---------------- Barra flutuante em cima da seleção (como no Canva) ----------------

    /// <summary>Botão da barra: ícone (ver <see cref="Icones"/>), identificador e dica.</summary>
    public sealed record BotaoBarra(string Icone, string Id, string Dica);

    /// <summary>Quais botões a barra mostra para a seleção atual (quem decide é a MainForm). Null = sem barra.</summary>
    public Func<IReadOnlyList<BotaoBarra>>? BotoesDaBarra { get; set; }
    /// <summary>Clicou num botão da barra: id e ponto (na prévia) logo abaixo dele, para abrir menus.</summary>
    public event Action<string, Point>? BarraClicada;

    private int _botaoSob = -1;
    private readonly ToolTip _dicaBarra = new();

    private (RectangleF Barra, List<(RectangleF R, BotaoBarra B)> Botoes)? LayoutBarra()
    {
        if (_modo != ModoEdicao.Layout || Recortando || Poster != null || _acao != Acao.Nenhuma || _selecao.Count == 0
            || BotoesDaBarra == null || EnvolventeSelecao() is not Retangulo env) return null;
        var botoes = BotoesDaBarra();
        if (botoes.Count == 0) return null;
        var sel = ParaTela(env);
        float lado = Tema.E(34), folga = Tema.E(5);
        float w = botoes.Count * lado + 2 * folga, h = lado + 2 * folga;
        float x = Math.Clamp(sel.X + sel.Width / 2 - w / 2, 4, Math.Max(4, Width - w - 4));
        float y = sel.Top - h - Tema.E(12);
        if (y < 4) y = sel.Bottom + DistanciaAlcaGiro + Tema.E(18); // sem espaço em cima: embaixo da alça ↻
        var lista = botoes.Select((b, k) => (new RectangleF(x + folga + k * lado, y + folga, lado, lado), b)).ToList();
        return (new RectangleF(x, y, w, h), lista);
    }

    private (RectangleF R, BotaoBarra B)? BotaoBarraEm(Point px)
    {
        if (LayoutBarra() is not { } lb) return null;
        foreach (var b in lb.Botoes) if (b.R.Contains(px)) return b;
        return null;
    }

    /// <summary>Atualiza o botão sob o mouse (realce e dica). True = o mouse está num botão da barra.</summary>
    private bool AtualizarBotaoSob(Point px)
    {
        int sob = -1;
        string? dica = null;
        if (LayoutBarra() is { } lb)
            for (int k = 0; k < lb.Botoes.Count; k++)
                if (lb.Botoes[k].R.Contains(px)) { sob = k; dica = lb.Botoes[k].B.Dica; }
        if (sob != _botaoSob)
        {
            _botaoSob = sob;
            Invalidate();
            if (dica != null) _dicaBarra.Show(dica, this, px.X + 12, px.Y + 22, 2500); else _dicaBarra.Hide(this);
        }
        return sob >= 0;
    }

    private void DesenharBarra(Graphics g, Paleta tema)
    {
        if (LayoutBarra() is not { } lb) return;
        var (barra, botoes) = lb;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float raio = Tema.E(10);
        using (var sombra = new SolidBrush(Color.FromArgb(tema.Escuro ? 110 : 40, 0, 0, 0)))
        using (var formaSombra = Tema.Arredondado(new RectangleF(barra.X + 1, barra.Y + 3, barra.Width, barra.Height), raio))
            g.FillPath(sombra, formaSombra);
        using (var fundo = new SolidBrush(tema.Superficie))
        using (var borda = new Pen(tema.Borda))
        using (var forma = Tema.Arredondado(barra, raio))
        {
            g.FillPath(fundo, forma);
            g.DrawPath(borda, forma);
        }
        for (int k = 0; k < botoes.Count; k++)
        {
            var (r, b) = botoes[k];
            if (k == _botaoSob)
                using (var hover = new SolidBrush(tema.SuperficieHover))
                using (var forma = Tema.Arredondado(RectangleF.Inflate(r, -2, -2), Tema.E(8)))
                    g.FillPath(hover, forma);
            float icone = Tema.E(18);
            Icones.Desenhar(g, b.Icone, new RectangleF(r.X + (r.Width - icone) / 2, r.Y + (r.Height - icone) / 2, icone, icone),
                b.Id == "excluir" && k == _botaoSob ? Color.FromArgb(220, 38, 38) : tema.Texto);
        }
    }
}
