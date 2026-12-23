using System.Drawing.Drawing2D;
using FotoPrint.Core;

namespace FotoPrint.App;

sealed partial class PreviewPagina
{
    // ---------------- Desenho ----------------

    /// <summary>Mostrar "Este tamanho não cabe" quando a grade não tem casas (desligado no modo livre).</summary>
    public bool AvisoNaoCabe { get; set; } = true;

    protected override void OnPaint(PaintEventArgs e)
    {
        // Avisa a janela quando a seleção mudou (a lista acende as fotos selecionadas).
        string sel = PaginaAtiva + ":" + string.Join(",", _selecao);
        if (sel != _ultimaSelecao)
        {
            _ultimaSelecao = sel;
            if (SelecaoMudou != null) BeginInvoke(() => SelecaoMudou?.Invoke());
        }
        var tema = Tema.Atual;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? tema.Fundo);
        using (var fundo = new SolidBrush(tema.FundoPreview))
        using (var path = Tema.Arredondado(new RectangleF(0, 0, Width - 1, Height - 1), 20))
            g.FillPath(fundo, path);
        if (Width < 50 || Height < 50) return;
        if (MensagemVazia != null)
        {
            TextRenderer.DrawText(g, MensagemVazia, Font, ClientRectangle, tema.TextoSecundario,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
            return;
        }
        if (Poster != null) { DesenharPoster(g, tema, Poster); return; }
        if (LayoutFolha == null || Preset == null) return;

        var papel = LayoutFolha.Papel;
        using (var clipFundo = Tema.Arredondado(new RectangleF(0, 0, Width - 1, Height - 1), 20))
            g.SetClip(clipFundo);

        // Todas as folhas que aparecem na tela (a tira rola); a ativa usa as peças "ao vivo" (edição).
        for (int p = 0; p < N; p++)
        {
            var (ep, oxp, oyp) = TransformacaoDaFolha(p);
            float alt = (float)(papel.AlturaMm * ep);
            if (oyp > Height || oyp + alt < 0) continue;
            bool ativa = p == (N > 1 ? PaginaAtiva : 0);
            var dados = ativa || DadosDaPagina == null ? (Pecas, CelulasAtuais, GiroDasPecas) : DadosDaPagina(p);
            DesenharFolha(g, tema, papel, ep, oxp, oyp, dados.Item1, dados.Item2, dados.Item3,
                ativa && _acao == Acao.Esticar ? _esticando : null, esticarCorta: _esticarCorta);
            if (!ativa) DesenharEscolhidas(g, tema, ep, oxp, oyp, dados.Item1, dados.Item2, dados.Item3);
            if (N > 1 || TemControlesDeFolha)
            {
                // Número da folha no espaço de cima e a ativa contornada (como no Canva).
                float espaco = AlturaCabecalhoFolha(ep);
                if (espaco >= 16 && CabeNomeDaFolha(p))
                    TextRenderer.DrawText(g, NomeDaFolha(p), Font, new Point((int)oxp, (int)(oyp - espaco / 2 - Font.Height / 2f)),
                        ativa ? tema.TextoDestaque : tema.TextoSecundario);
                DesenharControlesDaFolha(g, tema, p);
                if (ativa && N > 1)
                    using (var borda = new Pen(Color.FromArgb(160, tema.Destaque), 2))
                        g.DrawRectangle(borda, oxp - 3, oyp - 3, (float)(papel.LarguraMm * ep) + 6, alt + 6);
            }
        }
        var (escala, ox, oy) = Transformacao();
        float lp = (float)(papel.LarguraMm * escala), ap = (float)(papel.AlturaMm * escala);

        if (Recortando && _recIndice >= Ocupadas) CancelarRecorte();
        if (!Recortando && _modo == ModoEdicao.Layout && _destinoFolha < 0) DesenharForaDoPapel(g, tema, papel);
        if (Recortando) DesenharRecorte(g, tema);
        else DesenharEdicao(g, tema);
        DesenharMolduraAlvo(g, tema);

        if (LayoutFolha.PorFolha == 0 && AvisoNaoCabe)
        {
            TextRenderer.DrawText(g, TextoNaoCabe ?? "Este tamanho não cabe na folha.", Font,
                new Rectangle((int)ox, (int)oy, (int)lp, (int)ap), TextoNaoCabe != null ? Color.FromArgb(71, 85, 105) : Color.FromArgb(185, 28, 28),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
        }
    }

    private void DesenharFolha(Graphics g, Paleta tema, Papel papel, float escala, float ox, float oy,
        IReadOnlyList<ItemImagem> pecas, IReadOnlyList<Retangulo> celulas, IReadOnlyList<double>? giros,
        IReadOnlyDictionary<int, int>? esticando = null, bool soPecas = false, bool esticarCorta = false)
    {
        float lp = (float)(papel.LarguraMm * escala), ap = (float)(papel.AlturaMm * escala);
        if (!soPecas)
        {
            using (var sombra = new SolidBrush(Color.FromArgb(tema.Escuro ? 120 : 45, 0, 0, 0)))
                g.FillRectangle(sombra, ox + 3, oy + 4, lp, ap);
            g.FillRectangle(Brushes.White, ox, oy, lp, ap); // o papel é branco nos dois temas
        }

        var estado = g.Save();
        g.TranslateTransform(ox, oy);
        g.ScaleTransform(escala, escala);
        if (!soPecas && GradeMontagem != null) RenderizadorPoster.DesenharMargemExterna(g, GradeMontagem);
        // O que passa do papel não aparece (nem sai na impressão); a parte de fora da peça selecionada é
        // desenhada apagada depois (DesenharForaDoPapel).
        if (!soPecas) g.IntersectClip(new RectangleF(0, 0, (float)papel.LarguraMm, (float)papel.AlturaMm));

        // Faixa da borda onde nada é impresso (margem da impressora / margem de segurança).
        var area = LayoutFolha!.AreaUtil;
        if (!soPecas)
        using (var faixa = new Region(new RectangleF(0, 0, (float)papel.LarguraMm, (float)papel.AlturaMm)))
        using (var hachura = new HatchBrush(HatchStyle.BackwardDiagonal, Color.FromArgb(90, 150, 150, 160), Color.FromArgb(18, 150, 150, 160)))
        {
            faixa.Exclude(new RectangleF((float)area.X, (float)area.Y, (float)area.Largura, (float)area.Altura));
            g.FillRegion(hachura, faixa);
        }
        if (!soPecas && MarcasSilhouette is { } marcas) DesenharMarcasSilhouette(g, papel, marcas, escala);

        g.InterpolationMode = _zoom > 1.5f ? InterpolationMode.HighQualityBicubic : InterpolationMode.HighQualityBilinear;
        Renderizador.DesenharPagina(g, papel, celulas, Preset!, pecas, Renderizador.PreviewNaEscala(escala),
            larguraLinhaCorteMm: 1f / escala, linhasAteBorda: LinhasAteBorda, mostrarCelulasVazias: true,
            giros: giros, esticando: esticando, esticandoCorta: esticarCorta,
            fotoFixa: esticando != null && _secoIndice >= 0 ? FotoFixaDoCorteSeco : null);
        if (!soPecas && GradeMontagem != null) RenderizadorPoster.DesenharGradeDaMontagem(g, GradeMontagem, 1f / escala);
        g.Restore(estado);
    }

    /// <summary>Etiqueta sempre inteira dentro da prévia (a peça pode estar saindo pela beirada).</summary>
    private Rectangle NaTela(Rectangle r)
    {
        int x = Math.Clamp(r.X, 6, Math.Max(6, Width - r.Width - 6));
        int y = Math.Clamp(r.Y, 6, Math.Max(6, Height - r.Height - 6));
        return r with { X = x, Y = y };
    }

    /// <summary>
    /// Como no Canva: a parte da peça selecionada (ou sendo levada) que passa do papel aparece apagada por cima do
    /// fundo, para a pessoa ver onde a peça está; o resto do que passa do papel não aparece.
    /// </summary>
    private void DesenharForaDoPapel(Graphics g, Paleta tema, Papel papel)
    {
        var indices = (_acao is Acao.Mover or Acao.Redimensionar or Acao.Girar or Acao.Esticar ? _grupo : [.. _selecao])
            .Where(i => i < Ocupadas).ToList();
        if (indices.Count == 0) return;
        var (e, ox, oy) = Transformacao();
        var folhaTela = new RectangleF(ox, oy, (float)(papel.LarguraMm * e), (float)(papel.AlturaMm * e));
        using var regiao = new Region();
        regiao.MakeEmpty();
        foreach (int i in indices)
        {
            using var path = new GraphicsPath();
            path.AddPolygon(CantosNaTela(i));
            regiao.Union(path);
        }
        regiao.Exclude(folhaTela);
        if (regiao.IsEmpty(g)) return;
        var estado = g.Save();
        g.SetClip(regiao, CombineMode.Intersect);
        DesenharFolha(g, tema, papel, e, ox, oy, Pecas, CelulasAtuais, GiroDasPecas,
            _acao == Acao.Esticar ? _esticando : null, soPecas: true, esticarCorta: _esticarCorta);
        using (var veu = new SolidBrush(Color.FromArgb(tema.Escuro ? 150 : 140, tema.FundoPreview)))
            g.FillRegion(veu, regiao);
        g.Restore(estado);
    }

    private void DesenharPoster(Graphics g, Paleta tema, VisaoPoster vp)
    {
        var (escala, ox, oy) = Transformacao();
        var (l, a) = TamanhoExibido!.Value;
        float lp = (float)(l * escala), ap = (float)(a * escala);
        using (var clipFundo = Tema.Arredondado(new RectangleF(0, 0, Width - 1, Height - 1), 20))
            g.SetClip(clipFundo);
        if (vp.Separadas != null)
        {
            var antes = g.Save();
            g.TranslateTransform(ox, oy);
            g.ScaleTransform(escala, escala);
            g.InterpolationMode = InterpolationMode.HighQualityBilinear;
            RenderizadorPoster.DesenharSeparadas(g, vp.Plano, 1f / escala, tema.Escuro, f => vp.Separadas(g, f, escala));
            g.Restore(antes);
            return;
        }
        using (var sombra = new SolidBrush(Color.FromArgb(tema.Escuro ? 120 : 45, 0, 0, 0)))
            g.FillRectangle(sombra, ox + 3, oy + 4, lp, ap);
        g.FillRectangle(Brushes.White, ox, oy, lp, ap);

        var estado = g.Save();
        g.TranslateTransform(ox, oy);
        g.ScaleTransform(escala, escala);
        g.InterpolationMode = _zoom > 1.5f ? InterpolationMode.HighQualityBicubic : InterpolationMode.HighQualityBilinear;
        var img = vp.Item.ObterPreview(vp.Item.Rotacao);
        if (vp.VisaoGeral)
        {
            RenderizadorPoster.DesenharMargemExterna(g, vp.Plano);
            RenderizadorPoster.DesenharVisaoGeral(g, vp.Plano, vp.Folha, img, vp.Item.LarguraGirada, 1f / escala, tema.Destaque);
        }
        else
        {
            // Faixa onde a impressora não imprime (vai ser cortada ou ficar por baixo da vizinha).
            var area = vp.Plano.AreaImpressao;
            using (var faixa = new Region(new RectangleF(0, 0, (float)l, (float)a)))
            using (var hachura = new HatchBrush(HatchStyle.BackwardDiagonal, Color.FromArgb(90, 150, 150, 160), Color.FromArgb(18, 150, 150, 160)))
            {
                faixa.Exclude(new RectangleF((float)area.X, (float)area.Y, (float)area.Largura, (float)area.Altura));
                g.FillRegion(hachura, faixa);
            }
            // Na tela a linha fica um pouco mais grossa (1,5 px) para dar para ver; na impressão é 0,1 mm.
            RenderizadorPoster.DesenharFolha(g, vp.Plano, vp.Folha, img, vp.Item.LarguraGirada, 1.5f / escala, vp.Emendas);
        }
        g.Restore(estado);
    }

    private void DesenharEdicao(Graphics g, Paleta tema)
    {
        if (_modo != ModoEdicao.Layout) return;
        var celulas = CelulasAtuais;

        // Peças sendo levadas para outra folha: onde vão cair.
        if (_destinoFolha >= 0 && _fantasmas.Count > 0)
        {
            var (e, ox, oy) = TransformacaoDaFolha(_destinoFolha);
            using var preenche = new SolidBrush(Color.FromArgb(70, tema.Destaque));
            using var borda = new Pen(tema.Destaque, 2) { DashStyle = DashStyle.Dash };
            foreach (var c in _fantasmas)
            {
                var r = new RectangleF(ox + (float)c.X * e, oy + (float)c.Y * e, (float)c.Largura * e, (float)c.Altura * e);
                g.FillRectangle(preenche, r);
                g.DrawRectangle(borda, r.X, r.Y, r.Width, r.Height);
            }
            var envF = EdicaoPagina.Envolvente(_fantasmas);
            string textoF = $"Soltar na folha {_destinoFolha + 1}";
            var tamF = TextRenderer.MeasureText(textoF, Font);
            var etiquetaF = new Rectangle((int)(ox + (envF.X + envF.Largura / 2) * e - tamF.Width / 2f - 6), (int)(oy + envF.Y * e) - tamF.Height - 12,
                tamF.Width + 12, tamF.Height + 6);
            using (var fundo = new SolidBrush(tema.Destaque))
            using (var path = Tema.Arredondado(etiquetaF, 6))
                g.FillPath(fundo, path);
            TextRenderer.DrawText(g, textoF, Font, etiquetaF, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }

        // Como no Canva: contorno só na peça sob o mouse e, mais forte, na selecionada. As outras ficam limpas
        // (22/12/2026: o tracejado em volta de todas parecia um contorno já aplicado).
        using (var sobMouse = new Pen(tema.Destaque, 2.5f) { LineJoin = LineJoin.Round })
        using (var selecionada = new Pen(tema.Destaque, 3) { LineJoin = LineJoin.Round })
        {
            var sobGrupo = _sobMouse >= 0 && _acao == Acao.Nenhuma ? ComGrupo(_sobMouse).ToHashSet() : [];
            for (int i = 0; i < Ocupadas; i++)
            {
                bool sel1 = _selecao.Contains(i);
                if (!sel1 && !sobGrupo.Contains(i)) continue;
                using var forma = ContornoNaTela(i); // segue cantos arredondados/forma e o giro
                g.DrawPath(sel1 ? selecionada : sobMouse, forma);
            }
        }

        // Levando para fora do papel: avisa que, soltando ali, a foto sai da folha.
        if (_acao == Acao.Mover && ForaDoPapel() is { Count: > 0 } fora)
        {
            var envFora = ParaTela(EdicaoPagina.Envolvente(fora.Select(Caixa).ToList()));
            string textoFora = fora.Count == _grupo.Count(i => i < Ocupadas)
                ? (fora.Count == 1 ? "Soltar aqui tira a foto da folha" : "Soltar aqui tira as fotos da folha")
                : $"{fora.Count} vão sair da folha";
            var tamFora = TextRenderer.MeasureText(textoFora, Font);
            var etiquetaFora = NaTela(new Rectangle((int)(envFora.X + envFora.Width / 2 - tamFora.Width / 2f - 8), (int)envFora.Y - tamFora.Height - 14, tamFora.Width + 16, tamFora.Height + 8));
            using (var fundo = new SolidBrush(tema.Perigo))
            using (var path = Tema.Arredondado(etiquetaFora, 6))
                g.FillPath(fundo, path);
            TextRenderer.DrawText(g, textoFora, Font, etiquetaFora, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        // Guias de alinhamento (só enquanto arrasta)
        if (_guias.Count > 0 && LayoutFolha != null)
        {
            var folha = ParaTela(new Retangulo(0, 0, LayoutFolha.Papel.LarguraMm, LayoutFolha.Papel.AlturaMm));
            var (e, ox, oy) = Transformacao();
            using var caneta = new Pen(CorGuia, 1.5f);
            foreach (var gu in _guias)
            {
                if (gu.Vertical)
                {
                    float x = ox + (float)gu.Posicao * e;
                    g.DrawLine(caneta, x, folha.Top, x, folha.Bottom);
                }
                else
                {
                    float y = oy + (float)gu.Posicao * e;
                    g.DrawLine(caneta, folha.Left, y, folha.Right, y);
                }
            }
        }

        // Espaços iguais (setinhas rosa com a medida no meio)
        if (_espacos.Count > 0)
        {
            var (e, ox, oy) = Transformacao();
            using var caneta = new Pen(CorGuia, 1.5f);
            foreach (var esp in _espacos)
            {
                PointF a, b;
                if (esp.Horizontal) { a = new PointF(ox + (float)esp.Inicio * e, oy + (float)esp.Linha * e); b = new PointF(ox + (float)esp.Fim * e, a.Y); }
                else { a = new PointF(ox + (float)esp.Linha * e, oy + (float)esp.Inicio * e); b = new PointF(a.X, oy + (float)esp.Fim * e); }
                g.DrawLine(caneta, a, b);
                // Tracinhos nas pontas.
                if (esp.Horizontal) { g.DrawLine(caneta, a.X, a.Y - 5, a.X, a.Y + 5); g.DrawLine(caneta, b.X, b.Y - 5, b.X, b.Y + 5); }
                else { g.DrawLine(caneta, a.X - 5, a.Y, a.X + 5, a.Y); g.DrawLine(caneta, b.X - 5, b.Y, b.X + 5, b.Y); }
                string txt = Medidas.FormatarCm(esp.Tamanho) + " cm";
                var tamTxt = TextRenderer.MeasureText(txt, Font);
                var meio = new PointF((a.X + b.X) / 2, (a.Y + b.Y) / 2);
                var pilula = new Rectangle((int)(meio.X - tamTxt.Width / 2f - 6), (int)(meio.Y - tamTxt.Height / 2f - 2), tamTxt.Width + 12, tamTxt.Height + 4);
                using (var fundo = new SolidBrush(CorGuia))
                using (var path = Tema.Arredondado(pilula, pilula.Height / 2f))
                    g.FillPath(fundo, path);
                TextRenderer.DrawText(g, txt, Font, pilula, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        }

        // Laço de seleção
        if (_acao == Acao.Laco)
        {
            var l = ParaTela(RetanguloLaco());
            using var preenche = new SolidBrush(Color.FromArgb(40, tema.Destaque));
            using var borda = new Pen(tema.Destaque, 1) { DashStyle = DashStyle.Dash };
            g.FillRectangle(preenche, l);
            g.DrawRectangle(borda, l.X, l.Y, l.Width, l.Height);
        }

        if (EnvolventeSelecao() is not Retangulo env) return;
        var sel = ParaTela(env);
        bool girada = _selecao.Count == 1 && Giro(_selecao.Min) != 0;
        if (_selecao.Count > 1 || girada)
            using (var grupo = new Pen(tema.Destaque, 2))
                g.DrawRectangle(grupo, sel.X - 3, sel.Y - 3, sel.Width + 6, sel.Height + 6);

        // Alça ↻ para girar (uma peça selecionada): bolinha branca com sombra, como no Canva.
        if (PosicaoAlcaGiro() is PointF ag)
        {
            var circulo = new RectangleF(ag.X - 12, ag.Y - 12, 24, 24);
            using (var caminho = new GraphicsPath()) { caminho.AddEllipse(circulo); DesenharAlcaBranca(g, caminho); }
            Icones.Desenhar(g, "⟳", RectangleF.Inflate(circulo, -5, -5), Color.FromArgb(40, 44, 52), 2f);
        }

        // Travada: no lugar das alças, um cadeado no canto (como no Canva).
        if (SelecaoBloqueada)
        {
            var cadeado = new RectangleF(sel.Right - 12, sel.Top - 12, 24, 24);
            using (var caminho = new GraphicsPath()) { caminho.AddEllipse(cadeado); DesenharAlcaBranca(g, caminho); }
            Icones.Desenhar(g, "🔒", RectangleF.Inflate(cadeado, -5, -5), Color.FromArgb(40, 44, 52), 1.8f);
            DesenharBarra(g, tema);
            return;
        }

        // Alças: bolinhas brancas nos cantos e pílulas brancas nos lados, com sombra (aparecem em qualquer foto).
        foreach (var (_, p) in Cantos(sel))
            using (var caminho = new GraphicsPath())
            {
                caminho.AddEllipse(p.X - 7, p.Y - 7, 14, 14);
                DesenharAlcaBranca(g, caminho);
            }
        // Alças dos lados (esticar/deformar).
        if (PodeEsticar)
            foreach (var (lado, p) in Lados(sel))
            {
                bool deitada = lado is Bordas.Cima or Bordas.Baixo;
                float w = deitada ? 22 : 8, h = deitada ? 8 : 22;
                using var barra = Tema.Arredondado(new RectangleF(p.X - w / 2, p.Y - h / 2, w, h), 4);
                DesenharAlcaBranca(g, barra);
            }

        DesenharBarra(g, tema);
        // Etiqueta: tamanho em cm (uma peça) ou quantas estão selecionadas — só enquanto mexe (como no Canva);
        // parada, a barra flutuante fica no lugar dela e as medidas estão no painel Posição.
        if (_acao is not (Acao.Mover or Acao.Redimensionar or Acao.Esticar or Acao.Girar)) return;
        // Como no Canva, a etiqueta anda junto com o mouse: posição ao mover, medida ao redimensionar, ângulo ao girar.
        string texto;
        if (_acao == Acao.Girar) texto = $"{_giroAtual:0}°";
        else if (_acao == Acao.Mover)
            texto = $"X {Medidas.FormatarCm(env.X)}  ·  Y {Medidas.FormatarCm(env.Y)} cm";
        else if (_selecao.Count == 1)
        {
            var c = celulas[_selecao.Min];
            texto = Medidas.FormatarTamanhoCm(c.Largura, c.Altura);
        }
        else texto = $"{_selecao.Count} peças  ·  {Medidas.FormatarTamanhoCm(env.Largura, env.Altura)}";
        var tam = TextRenderer.MeasureText(texto, Font);
        var etiqueta = NaTela(new Rectangle(_mouseAgora.X + 18, _mouseAgora.Y + 20, tam.Width + 12, tam.Height + 6));
        using (var fundo = new SolidBrush(tema.Destaque))
        using (var path = Tema.Arredondado(etiqueta, 6))
            g.FillPath(fundo, path);
        TextRenderer.DrawText(g, texto, Font, etiqueta, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }
}
