using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.CompilerServices;
using FotoPrint.Core;

namespace FotoPrint.App;

/// <summary>
/// O "Traçar" do Silhouette Studio no FotoPrint (12/12/2026): o contorno de cada peça segue a FORMA da figura (pela
/// transparência do PNG), afastado <see cref="ItemImagem.TracadoMm"/> mm. A peça é desenhada sozinha numa máscara
/// (com o mesmo Renderizador: recorte, encaixe, espelho, cantos e moldura entram sozinhos) e a borda é achada por
/// <see cref="Tracado.Contornos"/>. Resultado em mm, relativo ao canto da peça RETA (o giro é aplicado por quem desenha).
/// Na tela é calculado em segundo plano (avisa em <see cref="Atualizou"/>); impressão e exportações esperam.
/// </summary>
static class TracadoPecas
{
    /// <summary>Resolução da máscara (px por mm): 10 = 254 DPI, sobra para cortar.</summary>
    private const double PxPorMm = 10;
    private const int LadoMaximoMascara = 1600;
    private const int LadoFonte = 1400;

    /// <summary>Um contorno ficou pronto em segundo plano (a tela repinta).</summary>
    public static event Action? Atualizou;

    private sealed record Fonte(string Chave, Bitmap Alfa, bool Transparente);
    private static readonly Dictionary<string, Fonte> _fontes = [];
    private static readonly Dictionary<string, List<PointF[]>> _cache = [];
    private static readonly Dictionary<ItemImagem, (string Chave, double L, double A, List<PointF[]> Contornos)> _ultimo = [];
    private static readonly HashSet<string> _calculando = [];
    private static readonly object _trava = new();

    private static string ChaveFonte(ItemImagem item) =>
        $"{item.Caminho}|{item.Recorte}|{item.EspelharH}|{item.EspelharV}";

    /// <summary>A foto com a transparência (já espelhada e recortada), reduzida a no máximo 1400 px.</summary>
    private static Fonte ObterFonte(ItemImagem item)
    {
        string chave = ChaveFonte(item);
        lock (_trava)
            if (_fontes.TryGetValue(chave, out var pronta)) return pronta;
        using var completa = item.CarregarParaImprimir(transparente: true);
        var alfa = ItemImagem.Redimensionar(completa, Math.Min(1.0, (double)LadoFonte / Math.Max(completa.Width, completa.Height)));
        var fonte = new Fonte(chave, alfa, TemFundoTransparente(alfa));
        lock (_trava)
        {
            if (_fontes.Count > 40)
            {
                foreach (var f in _fontes.Values) f.Alfa.Dispose();
                _fontes.Clear();
            }
            _fontes[chave] = fonte;
        }
        return fonte;
    }

    /// <summary>A foto tem partes transparentes (PNG sem fundo)? Sem isso o traçado fica do tamanho da peça.</summary>
    public static bool TemTransparencia(ItemImagem item)
    {
        if (item.Vazia) return false;
        try { return ObterFonte(item).Transparente; }
        catch { return false; }
    }

    private static bool TemFundoTransparente(Bitmap bmp)
    {
        if (!Image.IsAlphaPixelFormat(bmp.PixelFormat)) return false;
        var dados = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            var linha = new byte[bmp.Width * 4];
            int transparentes = 0;
            for (int y = 0; y < bmp.Height; y++)
            {
                System.Runtime.InteropServices.Marshal.Copy(dados.Scan0 + y * dados.Stride, linha, 0, linha.Length);
                for (int x = 3; x < linha.Length; x += 4)
                    if (linha[x] < 200 && ++transparentes > bmp.Width * bmp.Height / 500) return true;
            }
            return false;
        }
        finally { bmp.UnlockBits(dados); }
    }

    private static string Chave(ItemImagem item, Preset preset, double largura, double altura, double distancia) =>
        string.Join("|", ChaveFonte(item), item.Rotacao, item.EncaixeCom(preset.Encaixe), item.DeslocX.ToString("0.###"),
            item.DeslocY.ToString("0.###"), item.Arredondar.ToString("0.###"), item.MolduraEstilo, preset.Formato, preset.GirarImagemAuto,
            largura.ToString("0.0"), altura.ToString("0.0"), distancia.ToString("0.00"));

    /// <summary>
    /// Contornos da peça (mm, relativos ao canto da peça reta de <paramref name="largura"/> × <paramref name="altura"/>),
    /// ou null se a peça não usa o traçado. Com <paramref name="esperar"/> = false (tela) devolve o último que existe
    /// (esticado para o tamanho novo) e calcula o certo em segundo plano.
    /// </summary>
    public static List<PointF[]>? Contornos(ItemImagem item, Preset preset, double largura, double altura, bool esperar)
    {
        if (item.TracadoMm is not double distancia || item.Vazia || largura <= 0 || altura <= 0) return null;
        string chave = Chave(item, preset, largura, altura, distancia);
        lock (_trava)
            if (_cache.TryGetValue(chave, out var pronto)) return pronto;
        if (esperar) return Calcular(item, preset, largura, altura, distancia, chave);

        bool comecar;
        lock (_trava) comecar = _calculando.Add(chave);
        if (comecar)
            Task.Run(() =>
            {
                try { Calcular(item, preset, largura, altura, distancia, chave); }
                catch (Exception ex) { Registro.Erro("Traçar contorno", ex); }
                finally { lock (_trava) _calculando.Remove(chave); }
                Atualizou?.Invoke();
            });
        // Enquanto isso: o último desta foto, esticado para a medida nova (no arraste, muda a cada passo).
        lock (_trava)
            if (_ultimo.TryGetValue(item, out var u) && u.L > 0 && u.A > 0)
            {
                float sx = (float)(largura / u.L), sy = (float)(altura / u.A);
                return u.Contornos.Select(c => c.Select(p => new PointF(p.X * sx, p.Y * sy)).ToArray()).ToList();
            }
        return null;
    }

    private static List<PointF[]> Calcular(ItemImagem item, Preset preset, double largura, double altura, double distancia, string chave)
    {
        var fonte = ObterFonte(item);
        double folga = distancia + 1;
        double k = Math.Min(PxPorMm, LadoMaximoMascara / Math.Max(largura + 2 * folga, altura + 2 * folga));
        int w = Math.Max(4, (int)Math.Ceiling((largura + 2 * folga) * k));
        int h = Math.Max(4, (int)Math.Ceiling((altura + 2 * folga) * k));
        byte[] alfa;
        lock (fonte) // o bitmap da fonte é de todos: um desenho por vez
        {
            using var mascara = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(mascara))
            {
                g.Clear(Color.Transparent);
                g.ScaleTransform((float)k, (float)k);
                g.TranslateTransform((float)folga, (float)folga);
                var papel = new Papel("Traçado", largura, altura);
                Bitmap? girada = null;
                int rotGirada = -1;
                try
                {
                    Renderizador.DesenharPagina(g, papel, [new Retangulo(0, 0, largura, altura)], preset, [item],
                        (_, rot, _) =>
                        {
                            if (rot == 0) return fonte.Alfa;
                            if (rotGirada != rot)
                            {
                                girada?.Dispose();
                                girada = (Bitmap)fonte.Alfa.Clone();
                                girada.RotateFlip(ItemImagem.TipoRotacao(rot));
                                rotGirada = rot;
                            }
                            return girada!;
                        },
                        larguraLinhaCorteMm: 0, linhasAteBorda: false, mostrarCelulasVazias: false, tracar: false);
                }
                finally { girada?.Dispose(); }
            }
            alfa = Alfas(mascara);
        }
        var contornos = Tracado.Contornos(alfa, w, h, limiar: 40, distanciaPx: distancia * k, areaMinimaPx: Math.Max(12, k * k * 0.5))
            .Select(c => c.Select(p => new PointF((float)(p.X / k - folga), (float)(p.Y / k - folga))).ToArray())
            .ToList();
        lock (_trava)
        {
            if (_cache.Count > 400) _cache.Clear();
            _cache[chave] = contornos;
            _ultimo[item] = (chave, largura, altura, contornos);
        }
        return contornos;
    }

    private static byte[] Alfas(Bitmap bmp)
    {
        var r = new byte[bmp.Width * bmp.Height];
        var dados = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            var linha = new byte[bmp.Width * 4];
            for (int y = 0; y < bmp.Height; y++)
            {
                System.Runtime.InteropServices.Marshal.Copy(dados.Scan0 + y * dados.Stride, linha, 0, linha.Length);
                for (int x = 0; x < bmp.Width; x++) r[y * bmp.Width + x] = linha[x * 4 + 3];
            }
        }
        finally { bmp.UnlockBits(dados); }
        return r;
    }

    /// <summary>Os contornos como um caminho (mm da folha), já na posição e no giro da peça.</summary>
    public static GraphicsPath Caminho(List<PointF[]> contornos, Retangulo moldura, double giro = 0)
    {
        var path = new GraphicsPath(FillMode.Winding);
        foreach (var c in contornos)
            if (c.Length >= 3)
                path.AddPolygon(c.Select(p => new PointF((float)(p.X + moldura.X), (float)(p.Y + moldura.Y))).ToArray());
        if (giro != 0)
        {
            using var m = new Matrix();
            m.RotateAt((float)giro, new PointF((float)(moldura.X + moldura.Largura / 2), (float)(moldura.Y + moldura.Altura / 2)));
            path.Transform(m);
        }
        return path;
    }
}
