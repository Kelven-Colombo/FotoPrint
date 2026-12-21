using System.Drawing.Drawing2D;
using FotoPrint.Core;

namespace FotoPrint.App;

sealed partial class PreviewPagina
{
    // ---------------- Barra do recorte: proporções prontas (como no Fotos do Windows) ----------------

    private ProporcaoRecorte _recProporcao = ProporcaoRecorte.Livre;
    /// <summary>Proporção pronta deitada (true) ou em pé.</summary>
    private bool _recDeitada;
    private int _recBotaoSob = -1;

    /// <summary>A proporção escolhida no recorte (Forma livre, Original ou uma pronta).</summary>
    public ProporcaoRecorte ProporcaoDoRecorte => _recProporcao;
    public bool RecorteDeitado => _recDeitada;
    /// <summary>Largura/altura da foto como aparece no recorte (para "Original").</summary>
    public double ProporcaoDaFotoNoRecorte => _recFoto.Altura > 0 ? _recFoto.Largura / _recFoto.Altura : 1;

    /// <summary>Medida (mm) da peça que está sendo recortada, como está na folha.</summary>
    public (double Largura, double Altura) PecaNoRecorte =>
        Recortando && _recIndice < CelulasAtuais.Count ? (CelulasAtuais[_recIndice].Largura, CelulasAtuais[_recIndice].Altura) : (0, 0);

    /// <summary>Pediu a lista de proporções (botão "Proporção ▾"): ponto logo abaixo do botão.</summary>
    public event Action<Point>? ProporcaoRecortePedida;

    /// <summary>Largura/altura travada agora (0 = forma livre).</summary>
    private double RazaoRecorte()
    {
        if (_recProporcao == ProporcaoRecorte.Livre) return 0;
        if (_recProporcao == ProporcaoRecorte.Original)
        {
            double r = ProporcaoDaFotoNoRecorte;
            return (r >= 1) == _recDeitada || Math.Abs(r - 1) < 1e-9 ? r : 1 / r;
        }
        return _recProporcao.Na(_recDeitada);
    }

    /// <summary>Escolhe uma proporção: o recorte vira o maior que cabe nela, no mesmo lugar.</summary>
    /// <param name="deitada">Orientação (null = a da foto em "Original", a do recorte atual nas outras).</param>
    public void DefinirProporcaoRecorte(ProporcaoRecorte p, bool? deitada = null)
    {
        if (!Recortando) return;
        _recProporcao = p;
        if (deitada != null) _recDeitada = deitada.Value;
        else if (p == ProporcaoRecorte.Original) _recDeitada = ProporcaoDaFotoNoRecorte >= 1;
        double r = RazaoRecorte();
        if (r > 0) _recSel = Core.Recorte.NaProporcao(_recSel, _recFoto, r);
        Invalidate();
    }

    /// <summary>⇄: troca em pé ↔ deitada (na forma livre, troca largura e altura do recorte).</summary>
    public void InverterProporcaoRecorte()
    {
        if (!Recortando) return;
        _recDeitada = !_recDeitada;
        double r = RazaoRecorte();
        if (r <= 0) r = _recSel.Altura / _recSel.Largura; // forma livre: o recorte deita/levanta
        _recSel = Core.Recorte.NaProporcao(_recSel, _recFoto, r);
        Invalidate();
    }

    private void ClicouBarraRecorte(string id, Point abaixo)
    {
        switch (id)
        {
            case "proporcao": ProporcaoRecortePedida?.Invoke(abaixo); break;
            case "inverter": InverterProporcaoRecorte(); break;
            case "aplicar": AplicarRecorte(); break;
            case "cancelar": CancelarRecorte(); break;
            case "trocar":
            {
                // Ajustar na moldura ⇄ recortar a foto (a mesma ferramenta, dois jeitos).
                int i = _recIndice;
                bool paraMoldura = !_recNaMoldura;
                CancelarRecorte();
                if (paraMoldura) IniciarAjusteNaMoldura(i); else IniciarRecorte(i);
                break;
            }
        }
    }

    private (RectangleF Barra, List<(RectangleF R, string Id, string Icone, string? Texto, string Dica)> Botoes)? LayoutBarraRecorte()
    {
        if (!Recortando || _acao is Acao.RecorteAlca or Acao.RecorteMover or Acao.RecorteGirar) return null;
        var fonte = Tema.Fonte(9.5f, FontStyle.Bold);
        string nome = _recProporcao == ProporcaoRecorte.Livre || _recProporcao == ProporcaoRecorte.Original
            ? _recProporcao.Nome : _recProporcao.NomeNa(_recDeitada);
        var defs = new List<(string Id, string Icone, string? Texto, string Dica)>
        {
            _recNaMoldura
                ? ("trocar", "⬚", "Recortar", "Recortar as bordas da foto, com proporções prontas (3 × 4, 10 × 15...)")
                : ("trocar", "🖼", "Ajustar", "Voltar a ajustar a foto dentro da moldura (arrastar e aumentar)"),
            ("proporcao", "▭", nome + "  ▾", "Proporção do recorte: forma livre, a da foto ou um tamanho pronto (3 × 4, 10 × 15...)"),
            ("inverter", "⇄", null, _recDeitada ? "Deixar em pé" : "Deixar deitado"),
            ("aplicar", "✔", "Aplicar", "Aplicar o recorte (Enter)"),
            ("cancelar", "✕", null, "Cancelar (Esc)"),
        };
        if (_recNaMoldura) defs.RemoveAll(d => d.Id is "proporcao" or "inverter");
        float lado = Tema.E(34), folga = Tema.E(5), icone = Tema.E(16);
        var larguras = defs.Select(d => d.Texto == null ? lado
            : icone + Tema.E(8) + TextRenderer.MeasureText(d.Texto, fonte).Width + Tema.E(22)).ToList();
        float w = larguras.Sum() + 2 * folga + Tema.E(6), h = lado + 2 * folga;
        // Embaixo de tudo (foto, alça ↻); sem espaço, em cima da etiqueta da medida.
        var cantos = new[] { new PointF((float)_recFoto.X, (float)_recFoto.Y), new PointF((float)_recFoto.Direita, (float)_recFoto.Y),
            new PointF((float)_recFoto.X, (float)_recFoto.Inferior), new PointF((float)_recFoto.Direita, (float)_recFoto.Inferior) }
            .Select(p => { var m = DoLocal(p); return PontoTela(m.X, m.Y); }).ToList();
        var ag = PosicaoAlcaGiroRecorte();
        float baixo = Math.Max(cantos.Max(p => p.Y), ag.Y + 12), topoFoto = cantos.Min(p => p.Y), meioX = cantos.Average(p => p.X);
        float limite = Height - h - Tema.E(64); // as pílulas de página e zoom ficam embaixo
        float x = Math.Clamp(meioX - w / 2, 4, Math.Max(4, Width - w - 4));
        // Onde a barra pode ficar, na ordem de preferência: embaixo da foto, em cima dela (acima da etiqueta da medida),
        // no alto da tela, no pé da tela. Fica na primeira que não cobre o recorte nem as alças dele (11/12/2026:
        // com a foto ocupando a tela, a barra tampava a parte de baixo e não dava para puxar a alça de baixo).
        var area = _recNaMoldura ? _recFoto : _recSel; // na moldura, as alças ficam nos cantos da foto
        var sel = new[] { new PointF((float)area.X, (float)area.Y), new PointF((float)area.Direita, (float)area.Y),
            new PointF((float)area.X, (float)area.Inferior), new PointF((float)area.Direita, (float)area.Inferior) }
            .Select(p => { var m = DoLocal(p); return PontoTela(m.X, m.Y); }).ToList();
        float folgaAlca = Tema.E(16);
        var zona = RectangleF.FromLTRB(sel.Min(p => p.X) - folgaAlca, sel.Min(p => p.Y) - folgaAlca,
            sel.Max(p => p.X) + folgaAlca, Math.Max(sel.Max(p => p.Y), ag.Y) + folgaAlca);
        var candidatos = new[] { baixo + Tema.E(12), topoFoto - h - Tema.E(48), Tema.E(8), limite }
            .Where(c => c >= 4 && c <= Math.Max(4, limite)).ToList();
        if (candidatos.Count == 0) candidatos.Add(Math.Max(4, limite));
        float Cobre(float yy) { var r = RectangleF.Intersect(new RectangleF(x, yy, w, h), zona); return r.IsEmpty ? 0 : r.Width * r.Height; }
        float y = candidatos.FirstOrDefault(c => Cobre(c) == 0, candidatos.OrderBy(Cobre).First());
        var lista = new List<(RectangleF, string, string, string?, string)>();
        float cx = x + folga;
        for (int k = 0; k < defs.Count; k++)
        {
            if (defs[k].Id == "aplicar" && k > 0) cx += Tema.E(6); // separa "aplicar/cancelar"
            lista.Add((new RectangleF(cx, y + folga, larguras[k], lado), defs[k].Id, defs[k].Icone, defs[k].Texto, defs[k].Dica));
            cx += larguras[k];
        }
        return (new RectangleF(x, y, w, h), lista);
    }

    private (RectangleF R, string Id)? BotaoRecorteEm(Point px)
    {
        if (LayoutBarraRecorte() is not { } lb) return null;
        foreach (var b in lb.Botoes) if (b.R.Contains(px)) return (b.R, b.Id);
        return null;
    }

    private bool AtualizarBotaoRecorteSob(Point px)
    {
        int sob = -1;
        string? dica = null;
        if (LayoutBarraRecorte() is { } lb)
            for (int k = 0; k < lb.Botoes.Count; k++)
                if (lb.Botoes[k].R.Contains(px)) { sob = k; dica = lb.Botoes[k].Dica; }
        if (sob != _recBotaoSob)
        {
            _recBotaoSob = sob;
            Invalidate();
            if (dica != null) _dicaBarra.Show(dica, this, px.X + 12, px.Y + 22, 2500); else _dicaBarra.Hide(this);
        }
        return sob >= 0;
    }

    private void DesenharBarraRecorte(Graphics g, Paleta tema)
    {
        if (LayoutBarraRecorte() is not { } lb) return;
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
        var fonte = Tema.Fonte(9.5f, FontStyle.Bold);
        float icone = Tema.E(16);
        for (int k = 0; k < botoes.Count; k++)
        {
            var (r, id, ic, texto, _) = botoes[k];
            var dentro = RectangleF.Inflate(r, -2, -2);
            bool aplicar = id == "aplicar";
            if (aplicar)
                using (var principal = new SolidBrush(k == _recBotaoSob ? ControlPaint.Light(tema.Principal, 0.15f) : tema.Principal))
                using (var forma = Tema.Arredondado(dentro, Tema.E(8)))
                    g.FillPath(principal, forma);
            else if (k == _recBotaoSob || (id == "proporcao" && _recProporcao != ProporcaoRecorte.Livre))
                using (var hover = new SolidBrush(id == "proporcao" && _recProporcao != ProporcaoRecorte.Livre && k != _recBotaoSob
                    ? tema.LigadoFundo : tema.SuperficieHover))
                using (var forma = Tema.Arredondado(dentro, Tema.E(8)))
                    g.FillPath(hover, forma);
            var cor = aplicar ? Color.White : id == "proporcao" && _recProporcao != ProporcaoRecorte.Livre ? tema.TextoDestaque : tema.Texto;
            if (texto == null)
            {
                Icones.Desenhar(g, ic, new RectangleF(r.X + (r.Width - icone) / 2, r.Y + (r.Height - icone) / 2, icone, icone), cor);
                continue;
            }
            float ix = r.X + Tema.E(11);
            Icones.Desenhar(g, ic, new RectangleF(ix, r.Y + (r.Height - icone) / 2, icone, icone), cor);
            var rt = Rectangle.Round(new RectangleF(ix + icone + Tema.E(6), r.Y, r.Right - ix - icone - Tema.E(6), r.Height));
            TextRenderer.DrawText(g, texto, fonte, rt, cor, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        if (e.Button != MouseButtons.Left || LayoutFolha == null || Preset == null || Poster != null) return;
        if (Recortando)
        {
            if (BotaoRecorteEm(e.Location) == null) AplicarRecorte(); // clique duplo nos botões da barra não aplica
            return;
        }
        int i = CelulaEm(ParaMm(e.Location), soComFoto: true);
        if (i < 0) return;
        _acao = Acao.Nenhuma;
        // Como no Canva: duplo clique ajusta a foto na moldura (o recorte do Word fica no ⬚ e no menu da peça).
        IniciarAjusteNaMoldura(i);
    }
}
