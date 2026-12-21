using System.Drawing.Drawing2D;
using FotoPrint.Core;

namespace FotoPrint.App;

sealed partial class PreviewPagina
{
    // ---------------- Recorte (como no Word) ----------------

    private int _recIndice = -1;
    /// <summary>
    /// A foto INTEIRA (mm), do jeito que aparece (já girada no quadro): o que fica de fora aparece apagado.
    /// Recorte e foto ficam no sistema da peça "reta": com a peça girada na folha, tudo gira em volta de
    /// <see cref="_recCentro"/> pelo ângulo <see cref="_recAngulo"/> (antes a foto voltava a ficar reta ao recortar).
    /// </summary>
    private Retangulo _recFoto;
    /// <summary>O recorte (mm, no sistema da peça reta).</summary>
    private Retangulo _recSel, _recSelInicial;
    private int _recRotacao;
    private LadosRecorte _recLados;
    private PointF _recCentro, _recInicioLocal;
    private double _recAngulo, _recAnguloInicio, _recAnguloMouse;

    /// <summary>
    /// Variante do recorte, como no Canva: a MOLDURA fica parada e a FOTO anda e cresce/diminui atrás dela (alças nos
    /// cantos da foto; Shift estica). No fim vira o mesmo recorte (a parte da foto que aparece na moldura).
    /// </summary>
    private bool _recNaMoldura;
    private Retangulo _recFotoInicial;
    /// <summary>Largura/altura da foto em pixels (já girada): para saber se a foto ficou esticada.</summary>
    private double _recAspectoPx = 1;
    public bool AjustandoNaMoldura => Recortando && _recNaMoldura;
    /// <summary>O último recorte aplicado deixou a foto esticada (Shift no "Ajustar na moldura").</summary>
    public bool RecorteEsticou { get; private set; }

    /// <summary>"Ajustar a foto na moldura" (como o duplo clique do Canva): a peça não muda; a foto, sim.</summary>
    public void IniciarAjusteNaMoldura(int i)
    {
        IniciarRecorte(i);
        if (!Recortando) return;
        _recNaMoldura = true;
        _recSel = CelulasAtuais[i]; // a moldura inteira (com "foto inteira", a foto passa a cobrir a moldura)
        _recFoto = Core.Recorte.CobrirMoldura(_recFoto, _recSel);
        Invalidate();
    }

    /// <summary>Modo de recorte ligado numa peça (duplo clique ou "Recortar" no menu).</summary>
    public bool Recortando => _recIndice >= 0;

    /// <summary>
    /// Recorte confirmado: índice da peça, recorte (fração da foto sem o giro escolhido), moldura reta da peça
    /// recortada na folha (mm, centrada no lugar), o giro escolhido que mantém a foto como estava na tela e o
    /// ângulo da peça na folha (a alça ↻ do recorte pode ter mudado).
    /// </summary>
    public event Action<int, Retangulo, Retangulo, int, double>? RecorteAplicado;

    private static bool Dentro(Retangulo r, PointF mm) => mm.X >= r.X && mm.X <= r.Direita && mm.Y >= r.Y && mm.Y <= r.Inferior;

    /// <summary>Ponto da folha → sistema da peça reta (gira ao contrário em volta do centro da peça).</summary>
    private PointF Local(PointF mm) => GirarEmVolta(mm, _recCentro, -_recAngulo);

    private PointF DoLocal(PointF local) => GirarEmVolta(local, _recCentro, _recAngulo);

    private static PointF GirarEmVolta(PointF p, PointF centro, double graus)
    {
        double rad = graus * Math.PI / 180, cos = Math.Cos(rad), sin = Math.Sin(rad);
        double dx = p.X - centro.X, dy = p.Y - centro.Y;
        return new PointF((float)(centro.X + dx * cos - dy * sin), (float)(centro.Y + dx * sin + dy * cos));
    }

    public void IniciarRecorte(int i)
    {
        if (Poster != null || Preset == null || i < 0 || i >= Ocupadas) return;
        var item = Pecas[i];
        var celula = CelulasAtuais[i];
        var (pos, rot) = EncaixeImagem.CalcularComRotacao(item.LarguraPx, item.AlturaPx, celula, item.EncaixeCom(Preset.Encaixe),
            Preset.GirarImagemAuto, item.Rotacao, item.DeslocX, item.DeslocY);
        if (pos.Origem.Largura <= 0 || pos.Destino.Largura <= 0) return;
        // mm por pixel da foto em cada eixo (diferentes se a foto está esticada)
        double sx = pos.Destino.Largura / pos.Origem.Largura, sy = pos.Destino.Altura / pos.Origem.Altura;
        var (lt, at) = EncaixeImagem.Girado(item.LarguraTotalPx, item.AlturaTotalPx, rot);
        var rc = Core.Recorte.Girar(item.Recorte ?? Core.Recorte.Inteira, rot);
        // Canto da foto já recortada na folha; daí, onde ficaria a foto inteira.
        double x0 = pos.Destino.X - pos.Origem.X * sx, y0 = pos.Destino.Y - pos.Origem.Y * sy;
        _recFoto = new Retangulo(x0 - rc.X * lt * sx, y0 - rc.Y * at * sy, lt * sx, at * sy);
        _recAspectoPx = at > 0 ? (double)lt / at : 1;
        _recNaMoldura = false;
        _recSel = pos.Destino; // o que aparece hoje na peça
        _recRotacao = rot;
        _recCentro = new PointF((float)(celula.X + celula.Largura / 2), (float)(celula.Y + celula.Altura / 2));
        _recAngulo = Giro(i);
        _recIndice = i;
        _recProporcao = ProporcaoRecorte.Livre;
        _recDeitada = _recSel.Largura > _recSel.Altura;
        _recBotaoSob = -1;
        _acao = Acao.Nenhuma;
        _selecao.Clear();
        Focus();
        Invalidate();
    }

    public void CancelarRecorte()
    {
        if (_recIndice < 0) return;
        _recIndice = -1;
        _recNaMoldura = false;
        if (_acao is Acao.RecorteAlca or Acao.RecorteMover or Acao.RecorteGirar) _acao = Acao.Nenhuma;
        Invalidate();
    }

    public void AplicarRecorte()
    {
        if (_recIndice < 0 || Preset == null) return;
        int i = _recIndice;
        _recIndice = -1;
        _acao = Acao.Nenhuma;
        Invalidate();
        if (i >= Ocupadas) return;
        var item = Pecas[i];
        var naTela = Core.Recorte.Limitar(Core.Recorte.EmFracao(_recSel, _recFoto));
        var recorte = Core.Recorte.Desgirar(naTela, _recRotacao);
        // Ajustar na moldura com Shift: a foto ficou com outra proporção → a peça mostra a foto esticada.
        bool esticou = _recNaMoldura && Math.Abs(_recFoto.Largura / _recFoto.Altura / _recAspectoPx - 1) > 0.002;
        RecorteEsticou = esticou;
        _recNaMoldura = false;
        // Recortar pode trocar o "deitada/em pé" da foto, e o giro automático mudaria: compensa no giro escolhido
        // para a foto continuar como estava na tela.
        var (_, _, pl, pa) = Core.Recorte.EmPixels(recorte, item.LarguraTotalPx, item.AlturaTotalPx);
        int auto = EncaixeImagem.RotacaoTotal(pl, pa, CelulasAtuais[i],
            Preset.GirarImagemAuto && !esticou && item.EncaixeCom(Preset.Encaixe) != Encaixe.Esticar, 0);
        int rotUsuario = EncaixeImagem.Normalizar(_recRotacao - auto);
        // Moldura reta da peça recortada, centrada onde o recorte está na folha (com a peça girada, o centro gira junto).
        var centro = DoLocal(new PointF((float)(_recSel.X + _recSel.Largura / 2), (float)(_recSel.Y + _recSel.Altura / 2)));
        var naFolha = new Retangulo(centro.X - _recSel.Largura / 2, centro.Y - _recSel.Altura / 2, _recSel.Largura, _recSel.Altura);
        RecorteAplicado?.Invoke(i, recorte, naFolha, rotUsuario, _recAngulo);
    }

    /// <summary>Alça do recorte sob o ponto (na tela): canto = dois lados.</summary>
    private LadosRecorte AlcaRecorteEm(Point px)
    {
        if (!Recortando) return LadosRecorte.Nenhum;
        var local = Local(ParaMm(px));
        var p0 = PontoTela(local.X, local.Y); // o ponto como se a peça estivesse reta
        // Na moldura (Canva): só os 4 cantos da FOTO.
        foreach (var (lados, p) in _recNaMoldura ? AlcasRecorte(ParaTela(_recFoto)).Take(4) : AlcasRecorte(ParaTela(_recSel)))
            if (Math.Abs(p0.X - p.X) <= (_recNaMoldura ? 11 : 9) && Math.Abs(p0.Y - p.Y) <= (_recNaMoldura ? 11 : 9)) return lados;
        return LadosRecorte.Nenhum;
    }

    /// <summary>Onde fica a alça ↻ do recorte na tela (embaixo do recorte, girando com a peça).</summary>
    private PointF PosicaoAlcaGiroRecorte()
    {
        var (e, _, _) = Transformacao();
        var local = new PointF((float)(_recSel.X + _recSel.Largura / 2), (float)(_recSel.Inferior + DistanciaAlcaGiro / e));
        var mm = DoLocal(local);
        return PontoTela(mm.X, mm.Y);
    }

    private bool NaAlcaGiroRecorte(Point px)
    {
        if (!Recortando || _recNaMoldura) return false;
        var p = PosicaoAlcaGiroRecorte();
        return Math.Abs(px.X - p.X) <= 12 && Math.Abs(px.Y - p.Y) <= 12;
    }

    private static IEnumerable<(LadosRecorte, PointF)> AlcasRecorte(RectangleF r)
    {
        float cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2;
        yield return (LadosRecorte.Esquerda | LadosRecorte.Topo, new PointF(r.Left, r.Top));
        yield return (LadosRecorte.Direita | LadosRecorte.Topo, new PointF(r.Right, r.Top));
        yield return (LadosRecorte.Esquerda | LadosRecorte.Base, new PointF(r.Left, r.Bottom));
        yield return (LadosRecorte.Direita | LadosRecorte.Base, new PointF(r.Right, r.Bottom));
        yield return (LadosRecorte.Topo, new PointF(cx, r.Top));
        yield return (LadosRecorte.Base, new PointF(cx, r.Bottom));
        yield return (LadosRecorte.Esquerda, new PointF(r.Left, cy));
        yield return (LadosRecorte.Direita, new PointF(r.Right, cy));
    }

    private void DesenharRecorte(Graphics g, Paleta tema)
    {
        var item = Pecas[_recIndice];
        var foto = ParaTela(_recFoto);
        var sel = ParaTela(_recSel);
        var img = item.ObterPreviewInteira(_recRotacao);
        var centroTela = PontoTela(_recCentro.X, _recCentro.Y);
        // Tira a peça como está na folha (fundo de papel, no ângulo de antes de abrir o recorte).
        var cantosPeca = CantosNaTela(_recIndice);
        g.FillPolygon(Brushes.White, cantosPeca);
        using (var cobre = new Pen(Color.White, 3)) g.DrawPolygon(cobre, cantosPeca); // a borda suavizada da peça também

        // Daqui em diante, no sistema da peça: a tela gira em volta do centro da peça (peça girada na folha).
        var giroAntes = g.Save();
        g.TranslateTransform(centroTela.X, centroTela.Y);
        g.RotateTransform((float)_recAngulo);
        g.TranslateTransform(-centroTela.X, -centroTela.Y);
        // Foto inteira apagada, com o recorte aceso por cima.
        var estado = g.Save();
        g.InterpolationMode = InterpolationMode.HighQualityBilinear;
        g.FillRectangle(Brushes.White, foto);
        using (var apagada = new System.Drawing.Imaging.ImageAttributes())
        {
            apagada.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix { Matrix33 = 0.35f });
            g.DrawImage(img, Rectangle.Round(foto), 0, 0, img.Width, img.Height, GraphicsUnit.Pixel, apagada);
        }
        g.SetClip(sel, CombineMode.Intersect);
        g.DrawImage(img, foto);
        g.Restore(estado);

        using (var bordaFoto = new Pen(Color.FromArgb(140, 0, 0, 0), 1))
            g.DrawRectangle(bordaFoto, foto.X, foto.Y, foto.Width, foto.Height);
        using (var linha = new Pen(tema.Destaque, _recNaMoldura ? 2.5f : 1.5f))
            g.DrawRectangle(linha, sel.X, sel.Y, sel.Width, sel.Height);
        if (_recNaMoldura)
        {
            // Como no Canva: bolinhas brancas nos cantos da FOTO (a moldura fica parada).
            foreach (var (_, p) in AlcasRecorte(foto).Take(4))
            {
                using var bolinha = new GraphicsPath();
                bolinha.AddEllipse(p.X - 7, p.Y - 7, 14, 14);
                DesenharAlcaBranca(g, bolinha);
            }
            g.Restore(giroAntes);
            DesenharEtiquetaRecorte(g, tema, "Arraste a foto · cantos aumentam · Shift estica");
            DesenharBarraRecorte(g, tema);
            return;
        }

        // Alças como no Word: cantos em "L" e traços no meio dos lados (pretos com contorno branco).
        const float c = 12, grossura = 4;
        using var preta = new Pen(Color.Black, grossura) { StartCap = LineCap.Square, EndCap = LineCap.Square };
        using var branca = new Pen(Color.White, grossura + 2.5f) { StartCap = LineCap.Square, EndCap = LineCap.Square };
        float meioC = Math.Min(c, sel.Width / 3), meioA = Math.Min(c, sel.Height / 3);
        var tracos = new List<(PointF, PointF)>
        {
            (new(sel.Left, sel.Top + meioA), new(sel.Left, sel.Top)), (new(sel.Left, sel.Top), new(sel.Left + meioC, sel.Top)),
            (new(sel.Right - meioC, sel.Top), new(sel.Right, sel.Top)), (new(sel.Right, sel.Top), new(sel.Right, sel.Top + meioA)),
            (new(sel.Left, sel.Bottom - meioA), new(sel.Left, sel.Bottom)), (new(sel.Left, sel.Bottom), new(sel.Left + meioC, sel.Bottom)),
            (new(sel.Right - meioC, sel.Bottom), new(sel.Right, sel.Bottom)), (new(sel.Right, sel.Bottom), new(sel.Right, sel.Bottom - meioA)),
        };
        float cx = sel.X + sel.Width / 2, cy = sel.Y + sel.Height / 2;
        tracos.Add((new(cx - meioC / 2, sel.Top), new(cx + meioC / 2, sel.Top)));
        tracos.Add((new(cx - meioC / 2, sel.Bottom), new(cx + meioC / 2, sel.Bottom)));
        tracos.Add((new(sel.Left, cy - meioA / 2), new(sel.Left, cy + meioA / 2)));
        tracos.Add((new(sel.Right, cy - meioA / 2), new(sel.Right, cy + meioA / 2)));
        foreach (var (a, b) in tracos) g.DrawLine(branca, a, b);
        foreach (var (a, b) in tracos) g.DrawLine(preta, a, b);
        // Haste da alça ↻ (a bolinha é desenhada sem giro, para o símbolo ficar de pé).
        using (var haste = new Pen(tema.Destaque, 1.5f))
            g.DrawLine(haste, cx, sel.Bottom, cx, sel.Bottom + DistanciaAlcaGiro - 10);
        g.Restore(giroAntes);

        var ag = PosicaoAlcaGiroRecorte();
        var circulo = new RectangleF(ag.X - 10, ag.Y - 10, 20, 20);
        g.FillEllipse(Brushes.White, circulo);
        using (var bordaAlca = new Pen(tema.Destaque, 1.5f)) g.DrawEllipse(bordaAlca, circulo);
        using (var fonteAlca = new Font(Font.FontFamily, 10f, FontStyle.Bold))
            TextRenderer.DrawText(g, "↻", fonteAlca, Rectangle.Round(circulo), tema.Destaque,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

        // Etiqueta: medida do recorte (e o ângulo, se girada) e como terminar. Fica em cima do que está na tela.
        var cantos = new[] { new PointF((float)_recFoto.X, (float)_recFoto.Y), new PointF((float)_recFoto.Direita, (float)_recFoto.Y),
            new PointF((float)_recFoto.X, (float)_recFoto.Inferior), new PointF((float)_recFoto.Direita, (float)_recFoto.Inferior) }
            .Select(p => { var m = DoLocal(p); return PontoTela(m.X, m.Y); }).ToList();
        string angulo = _recAngulo > 0.05 && _recAngulo < 359.95 ? $"  ·  {_recAngulo:0.#}°" : "";
        DesenharEtiquetaRecorte(g, tema, $"{Medidas.FormatarTamanhoCm(_recSel.Largura, _recSel.Altura)}{angulo}", cantos, ag);
        DesenharBarraRecorte(g, tema);
    }

    private void DesenharEtiquetaRecorte(Graphics g, Paleta tema, string texto, List<PointF>? cantos = null, PointF? alca = null)
    {
        cantos ??= new[] { new PointF((float)_recSel.X, (float)_recSel.Y), new PointF((float)_recSel.Direita, (float)_recSel.Inferior) }
            .Select(p => { var m = DoLocal(p); return PontoTela(m.X, m.Y); }).ToList();
        float topo = cantos.Min(p => p.Y), baixo = Math.Max(cantos.Max(p => p.Y), (alca?.Y ?? 0) + 12), meioX = cantos.Average(p => p.X);
        var tam = TextRenderer.MeasureText(texto, Font);
        var etiqueta = NaTela(new Rectangle((int)(meioX - tam.Width / 2 - 6), (int)topo - tam.Height - 14, tam.Width + 12, tam.Height + 6));
        if (etiqueta.Top < 4) etiqueta.Y = (int)baixo + 10;
        etiqueta.X = Math.Clamp(etiqueta.X, 4, Math.Max(4, Width - etiqueta.Width - 4));
        using (var fundo = new SolidBrush(tema.Destaque))
        using (var path = Tema.Arredondado(etiqueta, 6))
            g.FillPath(fundo, path);
        TextRenderer.DrawText(g, texto, Font, etiqueta, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }
}
