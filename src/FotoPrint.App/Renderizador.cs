using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using FotoPrint.Core;

namespace FotoPrint.App;

/// <summary>
/// Desenha uma folha. As coordenadas do Graphics devem estar em mm, com a origem no canto do papel
/// (quem chama prepara a transformação: tela ou impressora).
/// </summary>
static class Renderizador
{
    public static readonly Color CorLinhaCorte = Color.FromArgb(190, 190, 190);

    /// <param name="celulas">
    /// Moldura de cada peça nesta folha, "reta" (sem o giro na folha), já com ajustes manuais.
    /// </param>
    /// <param name="obterImagem">Devolve o bitmap da peça já girado pelo ângulo pedido (graus, horário).</param>
    /// <param name="larguraLinhaCorteMm">0,1 mm na impressão; na tela, o equivalente a 1 pixel.</param>
    /// <param name="linhasAteBorda">Prolonga as linhas de corte até a borda do papel (para a refiladora).</param>
    /// <param name="mostrarCelulasVazias">Só na tela: contorno tracejado nas células sem imagem.</param>
    /// <param name="giros">
    /// Giro de cada peça NA FOLHA, em graus (horário, qualquer ângulo): a peça inteira (moldura + foto)
    /// gira em volta do próprio centro. Null = nenhuma girada.
    /// </param>
    /// <param name="janela">
    /// Só este pedaço da folha vai aparecer (folha A4 de um pôster montado): das fotos retas, manda só o trecho visível.
    /// </param>
    /// <summary>Mostrar na tela a linha vermelha do traçado (corte do Silhouette). Nunca vai para a impressão.</summary>
    public static bool MostrarTracadoNaTela { get; set; } = true;

    /// <summary>
    /// Para o "obterImagem" da tela: a versão reduzida certa para o tamanho da foto INTEIRA na tela (pinta bem mais
    /// rápido). <paramref name="escala"/> = pixels por mm.
    /// </summary>
    public static Func<ItemImagem, int, PosicaoImagem, Bitmap> PreviewNaEscala(double escala) => (item, rotacao, pos) =>
    {
        double larguraFoto = EncaixeImagem.Girado(item.LarguraPx, item.AlturaPx, rotacao).Largura;
        double naTela = pos.Destino.Largura * escala * larguraFoto / Math.Max(1e-9, pos.Origem.Largura);
        return item.ObterPreview(rotacao, naTela);
    };

    public static void DesenharPagina(
        Graphics g,
        Papel papel,
        IReadOnlyList<Retangulo> celulas,
        Preset preset,
        IReadOnlyList<ItemImagem> pecas,
        Func<ItemImagem, int, PosicaoImagem, Bitmap> obterImagem,
        float larguraLinhaCorteMm,
        bool linhasAteBorda,
        bool mostrarCelulasVazias,
        IReadOnlyList<double>? giros = null,
        IReadOnlyDictionary<int, int>? esticando = null,
        bool esticandoCorta = false,
        bool tracar = true,
        Func<int, Retangulo, (Bitmap Imagem, Retangulo Destino)?>? fotoFixa = null,
        Retangulo? janela = null)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.CompositingQuality = CompositingQuality.HighQuality;

        using var attrs = new ImageAttributes();
        attrs.SetWrapMode(WrapMode.TileFlipXY);

        int n = Math.Min(pecas.Count, celulas.Count);
        var contornosRetos = new List<(Retangulo Contorno, double Raio, FormaMoldura Forma, bool Linha)>(n); // peças retas (0/90/180/270): linhas normais
        var contornosTortos = new List<(Retangulo Contorno, double Giro, double Cx, double Cy, double Raio, FormaMoldura Forma, bool Linha)>(); // outros ângulos
        var tracados = new List<(List<PointF[]> Contornos, Retangulo Moldura, double Giro)>(); // "Traçar" (forma da figura)
        var adesivos = new List<(List<PointF[]> Contornos, Retangulo Moldura, double Giro)>(); // linha impressa da borda branca
        var ocupado = new List<Retangulo>(n);                        // espaço que cada peça ocupa na folha
        for (int i = 0; i < n; i++)
        {
            var item = pecas[i];
            var moldura = celulas[i];
            double giro = GiroDaPeca(giros, i);
            // Cada foto pode ter o seu "Cortar para preencher" (senão vale o geral).
            var encaixe = item.EncaixeCom(preset.Encaixe);
            int rotUsuario = item.Rotacao;
            // Na tela, enquanto se puxa a alça do lado: a foto já aparece esticada, com o giro que tinha ao começar.
            // Alça do lado SEM Shift (como no Canva): a peça muda e a foto é cortada (não deforma).
            if (esticando != null && esticando.TryGetValue(i, out int rotEsticando))
                (encaixe, rotUsuario) = esticandoCorta ? (Encaixe.Preencher, item.Rotacao) : (Encaixe.Esticar, rotEsticando);
            // Moldura (forma, borda, paspatur): a foto entra na área de dentro.
            var estilo = MolduraDe(item);
            var forma = Molduras.FormaDaPeca(estilo, preset.Formato);
            var areaFoto = Molduras.AreaDaFoto(estilo, moldura);
            bool contornarFoto = encaixe == Encaixe.Ajustar && forma == FormaMoldura.Retangulo && estilo == null;
            var (pos, rotacao) = EncaixeImagem.CalcularComRotacao(item.LarguraPx, item.AlturaPx, areaFoto, encaixe,
                preset.GirarImagemAuto, rotUsuario, item.DeslocX, item.DeslocY);
            var img = obterImagem(item, rotacao, pos);

            // O bitmap pode ser uma versão reduzida: converte a origem (px da original girada) para px do bitmap.
            double larguraOriginal = EncaixeImagem.Girado(item.LarguraPx, item.AlturaPx, rotacao).Largura;
            double escala = img.Width / larguraOriginal;
            var origem = new RectangleF(
                (float)(pos.Origem.X * escala), (float)(pos.Origem.Y * escala),
                (float)(pos.Origem.Largura * escala), (float)(pos.Origem.Altura * escala));
            var d = pos.Destino;
            // Corte seco (alça do lado, na tela): a foto INTEIRA fica parada no lugar; só a borda da peça anda.
            if (fotoFixa?.Invoke(i, moldura) is var (imgFixa, destinoFixo))
            {
                img = imgFixa;
                d = destinoFixo;
                origem = new RectangleF(0, 0, img.Width, img.Height);
            }
            var visivel = d;
            if (janela is Retangulo jan && giro == 0
                && MontagemPoster.Recortar(new Retangulo(origem.X, origem.Y, origem.Width, origem.Height), d, jan) is var (o2, d2))
            {
                origem = new RectangleF((float)o2.X, (float)o2.Y, (float)o2.Largura, (float)o2.Altura);
                visivel = d2;
            }
            var pontos = new[]
            {
                new PointF((float)visivel.X, (float)visivel.Y),
                new PointF((float)visivel.Direita, (float)visivel.Y),
                new PointF((float)visivel.X, (float)visivel.Inferior),
            };

            double cx = moldura.X + moldura.Largura / 2, cy = moldura.Y + moldura.Altura / 2;
            // Imagem inteira (sem cortar) em peça retangular: a linha contorna a foto, não a sobra branca.
            var contornoPeca = contornarFoto ? d : moldura;
            // Cantos arredondados: com a foto inteira, quem arredonda é a própria foto (não a sobra branca).
            double raio = forma == FormaMoldura.Retangulo ? RaioDosCantos(item, contornoPeca, Formato.Retangulo) : 0;
            // "Traçar" (como no Silhouette): o contorno segue a forma da figura do PNG; na tela é feito em segundo plano.
            var tracado = tracar ? TracadoPecas.Contornos(item, preset, moldura.Largura, moldura.Altura, esperar: !mostrarCelulasVazias) : null;
            var estado = g.Save();
            if (giro != 0) Girar(g, cx, cy, giro);
            if (tracado != null && item.TracadoBranco)
                using (var branco = TracadoPecas.Caminho(tracado, moldura)) g.FillPath(Brushes.White, branco);
            if (estilo != null) PintarMoldura(g, estilo, forma, moldura, raio);
            var clip = estilo != null ? areaFoto : raio > 0 ? contornoPeca : moldura;
            using (var contorno = CaminhoForma(forma, clip, RaioDentro(estilo, raio, estilo?.BordaMm + estilo?.EspacoMm ?? 0)))
                g.SetClip(contorno, CombineMode.Intersect);
            // Moldura vazia: a "foto" cinza só aparece na tela (não sai na impressão nem nas exportações).
            if (!item.Vazia || mostrarCelulasVazias) g.DrawImage(img, pontos, origem, GraphicsUnit.Pixel, attrs);
            g.Restore(estado);
            // Borda branca (adesivo) na tela: branco sobre o papel branco não aparece, então ganha uma sombra cinza do lado de
            // fora, como um adesivo em cima da folha. Na impressão e nas exportações, só o branco.
            if (tracado != null && item.TracadoBranco && mostrarCelulasVazias)
                using (var forma2 = TracadoPecas.Caminho(tracado, moldura, giro))
                using (var dentro = new Region(forma2))
                {
                    var sombra = g.Save();
                    g.ExcludeClip(dentro);
                    using (var larga = new Pen(Color.FromArgb(40, 0, 0, 0), 2.4f) { LineJoin = LineJoin.Round }) g.DrawPath(larga, forma2);
                    using (var perto = new Pen(Color.FromArgb(85, 0, 0, 0), 1.0f) { LineJoin = LineJoin.Round }) g.DrawPath(perto, forma2);
                    g.Restore(sombra);
                }

            ocupado.Add(EdicaoPagina.EnvolventeGirado(moldura, giro));
            if (EhReto(giro))
                contornosRetos.Add((EdicaoPagina.GirarRetangulo(contornoPeca, cx, cy, (int)Math.Round(giro)), raio, forma, item.ContornoCom(preset.LinhaCorte)));
            else
                contornosTortos.Add((contornoPeca, giro, cx, cy, raio, forma, item.ContornoCom(preset.LinhaCorte)));
            // Traçado da figura (Silhouette): ferramenta separada do contorno da peça. Só a linha vermelha, e só na tela.
            if (tracado != null && mostrarCelulasVazias && MostrarTracadoNaTela) tracados.Add((tracado, moldura, giro));
            if (tracado != null && item.TracadoBranco && EstiloCorte.AdesivoLinha) adesivos.Add((tracado, moldura, giro));
        }

        // Borda branca do adesivo: linha IMPRESSA em volta dela (tesoura; e o "Traçar" do Studio passa a ver a borda).
        if (adesivos.Count > 0) // também nos PNG do Silhouette (larguraLinhaCorteMm = 0): é parte da arte
        {
            using var linhaAdesivo = new Pen(EstiloCorte.AdesivoCor, (float)Math.Max(larguraLinhaCorteMm, EstiloCorte.AdesivoMm)) { LineJoin = LineJoin.Round };
            foreach (var t in adesivos)
                using (var p = TracadoPecas.Caminho(t.Contornos, t.Moldura, t.Giro)) g.DrawPath(linhaAdesivo, p);
        }
        // Linha do traçado (corte do Silhouette): vermelha e SÓ na tela, separada das linhas de corte impressas (pedido de 14/12/2026).
        if (tracados.Count > 0)
        {
            using var vermelha = new Pen(Color.FromArgb(230, 30, 40), Math.Max(larguraLinhaCorteMm * 1.5f, 0.12f));
            foreach (var t in tracados)
                using (var p = TracadoPecas.Caminho(t.Contornos, t.Moldura, t.Giro)) g.DrawPath(vermelha, p);
        }
        bool algumContorno = contornosRetos.Any(t => t.Linha) || contornosTortos.Any(t => t.Linha);
        if (larguraLinhaCorteMm > 0 && (algumContorno || linhasAteBorda))
        {
            // Cor e espessura escolhidas (EstiloCorte); na tela, nunca mais fina que 1 pixel.
            using var caneta = new Pen(EstiloCorte.ContornoCor, (float)Math.Max(larguraLinhaCorteMm, EstiloCorte.ContornoMm));
            using var canetaBorda = new Pen(EstiloCorte.BordaCor, (float)Math.Max(larguraLinhaCorteMm, EstiloCorte.BordaMm));
            // Contorno de cada foto (opcional: chave "Linha de corte em volta das fotos").
            if (algumContorno)
            {
                foreach (var (c, raio, forma, _) in contornosRetos.Where(t => t.Linha))
                    DesenharContorno(g, caneta, c, forma, raio);
                foreach (var (c, giro, cx, cy, raio, forma, _) in contornosTortos.Where(t => t.Linha))
                {
                    var estado = g.Save();
                    Girar(g, cx, cy, giro);
                    DesenharContorno(g, caneta, c, forma, raio);
                    g.Restore(estado);
                }
            }

            // Linhas até a borda da folha (refiladora): só para peças retas; as tortas só bloqueiam.
            if (linhasAteBorda)
            {
                var obstaculos = contornosTortos.Select(t => EdicaoPagina.EnvolventeGirado(t.Contorno, t.Giro)).ToList();
                foreach (var s in LinhasCorte.AteABorda(papel, contornosRetos.Select(t => t.Contorno).ToList(), obstaculos))
                    g.DrawLine(canetaBorda, (float)s.X1, (float)s.Y1, (float)s.X2, (float)s.Y2);
            }
        }

        if (mostrarCelulasVazias && larguraLinhaCorteMm > 0)
        {
            using var tracejado = new Pen(Color.FromArgb(160, 175, 195), larguraLinhaCorteMm) { DashStyle = DashStyle.Dash };
            for (int i = n; i < celulas.Count; i++)
            {
                // Casa vazia embaixo de uma foto movida/girada à mão: não desenha (só polui).
                if (ocupado.Any(c => EdicaoPagina.Sobrepoe(c, celulas[i]))) continue;
                DesenharContorno(g, tracejado, celulas[i], Molduras.FormaDaPeca(null, preset.Formato));
            }
        }
    }

    public static double GiroDaPeca(IReadOnlyList<double>? giros, int i) =>
        giros != null && i < giros.Count ? ((giros[i] % 360) + 360) % 360 : 0;

    /// <summary>Ângulo "reto" (0, 90, 180, 270): a peça continua com bordas na horizontal/vertical.</summary>
    public static bool EhReto(double giro)
    {
        double r = ((giro % 90) + 90) % 90;
        return r < 0.01 || r > 89.99;
    }

    /// <summary>Gira o desenho em volta de (cx, cy).</summary>
    public static void Girar(Graphics g, double cx, double cy, double graus)
    {
        g.TranslateTransform((float)cx, (float)cy);
        g.RotateTransform((float)graus);
        g.TranslateTransform((float)-cx, (float)-cy);
    }

    /// <summary>Raio (mm) dos cantos arredondados da peça; 0 = retos (ou peça redonda, que já é redonda).</summary>
    public static double RaioDosCantos(ItemImagem item, Retangulo contorno, Formato formato) =>
        formato == Formato.Circulo || item.Arredondar <= 0 ? 0
        : Math.Clamp(item.Arredondar, 0, 1) * Math.Min(contorno.Largura, contorno.Altura) / 2;

    /// <summary>Moldura que vale (null = sem moldura ou moldura que não muda nada).</summary>
    public static EstiloMoldura? MolduraDe(ItemImagem item) => item.MolduraEstilo is { Vazia: false } m ? m : null;

    /// <summary>Raio dos cantos de dentro (borda, foto): concêntrico com o de fora.</summary>
    public static double RaioDentro(EstiloMoldura? m, double raio, double recuo) => m == null ? raio : Math.Max(0, raio - recuo);

    /// <summary>Contorno da forma no retângulo (raio só vale no retângulo).</summary>
    public static GraphicsPath CaminhoForma(FormaMoldura forma, Retangulo c, double raio = 0)
    {
        var path = new GraphicsPath();
        var r = new RectangleF((float)c.X, (float)c.Y, (float)c.Largura, (float)c.Altura);
        switch (forma)
        {
            case FormaMoldura.Retangulo when raio > 0.01: AdicionarArredondado(path, r, (float)raio); break;
            case FormaMoldura.Retangulo: path.AddRectangle(r); break;
            case FormaMoldura.Oval: path.AddEllipse(r); break;
            default: path.AddPolygon(Molduras.Contorno(forma, c).Select(p => new PointF((float)p.X, (float)p.Y)).ToArray()); break;
        }
        return path;
    }

    /// <summary>Pinta a borda colorida e o paspatur da moldura (a foto vem depois, por cima).</summary>
    public static void PintarMoldura(Graphics g, EstiloMoldura m, FormaMoldura forma, Retangulo peca, double raio)
    {
        if (m.BordaMm > 0)
        {
            using var b = new SolidBrush(Color.FromArgb(m.BordaCor));
            using var p = CaminhoForma(forma, peca, raio);
            g.FillPath(b, p);
        }
        if (m.TemMargem)
        {
            using var b = new SolidBrush(Color.FromArgb(m.EspacoCor));
            using var p = CaminhoForma(forma, Molduras.DentroDaBorda(m, peca), RaioDentro(m, raio, m.BordaMm));
            g.FillPath(b, p);
        }
    }

    /// <summary>Retângulo de cantos redondos (raio até a metade do lado menor = "pílula").</summary>
    public static void AdicionarArredondado(GraphicsPath path, RectangleF r, float raio)
    {
        raio = Math.Min(raio, Math.Min(r.Width, r.Height) / 2);
        float d = raio * 2;
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
    }

    private static void DesenharContorno(Graphics g, Pen caneta, Retangulo c, FormaMoldura forma, double raio = 0)
    {
        // A linha fica centrada no contorno: não aumenta o tamanho da peça.
        if (forma == FormaMoldura.Retangulo && raio <= 0.01)
            g.DrawRectangle(caneta, (float)c.X, (float)c.Y, (float)c.Largura, (float)c.Altura);
        else
        {
            using var path = CaminhoForma(forma, c, raio);
            g.DrawPath(caneta, path);
        }
    }
}
