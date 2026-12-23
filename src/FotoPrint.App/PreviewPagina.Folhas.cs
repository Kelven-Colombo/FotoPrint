using System.Drawing.Drawing2D;
using FotoPrint.Core;

namespace FotoPrint.App;

/// <summary>
/// Botões de cada folha, como no Canva (22/12/2026): em cima dela, mover para cima/baixo, duplicar, excluir e adicionar;
/// embaixo da última, "Adicionar página". Quem faz a ação é a janela (<see cref="AcaoNaFolha"/>).
/// </summary>
sealed partial class PreviewPagina
{
    /// <summary>Botão de folha clicado: "subir", "descer", "duplicar", "excluir" ou "nova", e o número da folha.</summary>
    public event Action<string, int>? AcaoNaFolha;
    /// <summary>A janela diz se dá para mexer nas folhas agora (não no pôster nem no frente e verso).</summary>
    public Func<bool>? ControlesDeFolha { get; set; }
    /// <summary>Foto escolhida na lista: as peças dela nas outras folhas também ficam contornadas.</summary>
    public Func<ItemImagem, bool>? EscolhidaNaLista { get; set; }

    private bool TemControlesDeFolha => Poster == null && MensagemVazia == null && LayoutFolha != null && (ControlesDeFolha?.Invoke() ?? false);

    /// <summary>Espaço entre as folhas (mm): os botões precisam de uma altura mínima na tela.</summary>
    private double EspacoEntreFolhas => TemControlesDeFolha ? Math.Max(EspacoFolhasMm, Tema.E(46) / EscalaBase().Escala) : EspacoFolhasMm;

    private float AlturaCabecalhoFolha(float escala) => TemControlesDeFolha ? Tema.E(44) : (float)(EspacoFolhasMm * escala);

    private sealed record ControleDaFolha(string Id, string Icone, string Dica, bool Ativo, int Folha, RectangleF Area);
    private (string Id, int Folha)? _controleSob;

    private IEnumerable<ControleDaFolha> ControlesDaFolha(int p)
    {
        if (!TemControlesDeFolha || TamanhoExibido is not var (l, a)) yield break;
        var (e, ox, oy) = TransformacaoDaFolha(p);
        float lado = Tema.E(32), y = oy - Tema.E(38);
        bool vazia = p < N && N == 1 && Pecas.Count == 0;
        (string, string, string, bool)[] botoes =
        [
            ("subir", "↑", "Mover esta página para cima", p > 0),
            ("descer", "↓", "Mover esta página para baixo", p < N - 1),
            ("duplicar", "⧉", "Duplicar esta página (Ctrl+Shift+D)", !vazia),
            ("excluir", "🗑", "Excluir esta página", !vazia),
            ("nova", "+", "Adicionar página em branco abaixo desta (Ctrl+Enter)", true),
        ];
        // Com uma folha só não há para onde mover.
        if (N == 1) botoes = botoes[2..];
        float x0 = InicioDosBotoes(p, botoes.Length, ox, (float)(l * e)).X;
        for (int k = 0; k < botoes.Length; k++)
        {
            var (id, icone, dica, ativo) = botoes[k];
            yield return new(id, icone, dica, ativo, p, new RectangleF(x0 + k * lado, y, lado, lado));
        }
        if (p != N - 1) yield break;
        float w = Math.Min(Tema.E(210), Width - Tema.E(12));
        yield return new("final", "", "", true, p, new RectangleF(ox + (float)(l * e) / 2 - w / 2, oy + (float)(a * e) + Tema.E(8), w, Tema.E(36)));
    }

    /// <summary>
    /// Botões na ponta direita da folha. Folha estreita na tela: passam um pouco dela para não cobrir o nome; se nem assim
    /// couber, o nome sai.
    /// </summary>
    private (float X, bool ComNome) InicioDosBotoes(int p, int quantos, float ox, float largura)
    {
        float total = quantos * Tema.E(32), fimNome = ox + TextRenderer.MeasureText(NomeDaFolha(p), Font).Width + Tema.E(4);
        float x = Math.Max(ox + largura - total, fimNome);
        if (x + total <= Width - Tema.E(4)) return (x, true);
        return (Math.Clamp(ox + largura - total, Tema.E(4), Math.Max(Tema.E(4), Width - Tema.E(4) - total)), false);
    }

    private bool CabeNomeDaFolha(int p)
    {
        if (!TemControlesDeFolha || TamanhoExibido is not var (l, _)) return true;
        var (e, ox, _) = TransformacaoDaFolha(p);
        return InicioDosBotoes(p, N == 1 ? 3 : 5, ox, (float)(l * e)).ComNome;
    }

    private ControleDaFolha? ControleDaFolhaEm(Point px)
    {
        if (!TemControlesDeFolha || Recortando) return null;
        for (int p = 0; p < N; p++)
            foreach (var c in ControlesDaFolha(p)) if (c.Area.Contains(px)) return c;
        return null;
    }

    /// <summary>Realce e dica do botão sob o mouse. True = o mouse está num botão de folha.</summary>
    private bool AtualizarControleSob(Point px)
    {
        var c = BotaoBarraEm(px) == null ? ControleDaFolhaEm(px) : null;
        (string, int)? sob = c == null ? null : (c.Id, c.Folha);
        if (sob != _controleSob)
        {
            _controleSob = sob;
            Invalidate();
            if (c is { Dica.Length: > 0 }) _dicaBarra.Show(c.Dica, this, px.X + 12, px.Y + 22, 2500); else _dicaBarra.Hide(this);
        }
        return c is { Ativo: true };
    }

    private void DesenharControlesDaFolha(Graphics g, Paleta tema, int p)
    {
        foreach (var c in ControlesDaFolha(p))
        {
            bool sob = c.Ativo && _controleSob == (c.Id, c.Folha);
            if (c.Id == "final")
            {
                using var fundo = new SolidBrush(sob ? tema.SuperficieHover : tema.Superficie);
                using var borda = new Pen(sob ? tema.ContornoHover : tema.Borda);
                using var forma = Tema.Arredondado(c.Area, Tema.E(10f));
                g.FillPath(fundo, forma);
                g.DrawPath(borda, forma);
                TextRenderer.DrawText(g, "+  Adicionar página", Tema.Fonte(10, FontStyle.Bold), Rectangle.Round(c.Area), tema.Texto,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                continue;
            }
            if (sob)
                using (var fundo = new SolidBrush(tema.SuperficieHover))
                using (var forma = Tema.Arredondado(RectangleF.Inflate(c.Area, -1, -1), Tema.E(8f))) g.FillPath(fundo, forma);
            float lado = Tema.E(18f);
            Icones.Desenhar(g, c.Icone, new RectangleF(c.Area.X + (c.Area.Width - lado) / 2, c.Area.Y + (c.Area.Height - lado) / 2, lado, lado),
                !c.Ativo ? Color.FromArgb(90, tema.Desligado) : c.Id == "excluir" && sob ? tema.Perigo : sob ? tema.Texto : tema.TextoSecundario);
        }
    }

    private void DesenharEscolhidas(Graphics g, Paleta tema, float e, float ox, float oy, IReadOnlyList<ItemImagem> pecas, IReadOnlyList<Retangulo> celulas, IReadOnlyList<double>? giros)
    {
        if (EscolhidaNaLista == null || _modo != ModoEdicao.Layout) return;
        using var caneta = new Pen(tema.Destaque, 3) { LineJoin = LineJoin.Round };
        for (int i = 0; i < pecas.Count && i < celulas.Count; i++)
        {
            if (!EscolhidaNaLista(pecas[i])) continue;
            var c = celulas[i];
            var estado = g.Save();
            g.TranslateTransform(ox + (float)(c.X + c.Largura / 2) * e, oy + (float)(c.Y + c.Altura / 2) * e);
            if (giros != null && i < giros.Count) g.RotateTransform((float)giros[i]);
            g.DrawRectangle(caneta, (float)(-c.Largura / 2) * e, (float)(-c.Altura / 2) * e, (float)c.Largura * e, (float)c.Altura * e);
            g.Restore(estado);
        }
    }
}
