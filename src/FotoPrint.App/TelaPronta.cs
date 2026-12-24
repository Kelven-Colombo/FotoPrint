using System.Runtime.InteropServices;

namespace FotoPrint.App;

/// <summary>
/// Um desenho guardado na memória da tela. Copiar um pedaço dele (inteiro ou meio transparente) é feito pelo próprio
/// Windows e leva menos de 1 ms: é o que deixa a animação leve.
/// </summary>
sealed class TelaPronta : IDisposable
{
    private readonly BufferedGraphicsContext _contexto;
    private readonly BufferedGraphics _memoria;

    public Size Tamanho { get; }
    public Graphics Graphics => _memoria.Graphics;

    public TelaPronta(Graphics modelo, Size tamanho)
    {
        Tamanho = new Size(Math.Max(1, tamanho.Width), Math.Max(1, tamanho.Height));
        _contexto = new BufferedGraphicsContext { MaximumBuffer = Tamanho + new Size(1, 1) };
        _memoria = _contexto.Allocate(modelo, new Rectangle(Point.Empty, Tamanho));
    }

    /// <summary>Copia o pedaço <paramref name="de"/> para <paramref name="para"/> (posição na superfície, sem transformação).</summary>
    public void Copiar(Graphics destino, Rectangle de, Point para, float opacidade = 1)
    {
        de.Intersect(new Rectangle(Point.Empty, Tamanho));
        if (de.IsEmpty || opacidade <= 0) return;
        IntPtr alvo = destino.GetHdc(), origem = Graphics.GetHdc();
        try
        {
            if (opacidade >= 1) BitBlt(alvo, para.X, para.Y, de.Width, de.Height, origem, de.X, de.Y, 0x00CC0020 /* SRCCOPY */);
            else AlphaBlend(alvo, para.X, para.Y, de.Width, de.Height, origem, de.X, de.Y, de.Width, de.Height, (uint)(opacidade * 255) << 16);
        }
        finally
        {
            Graphics.ReleaseHdc(origem);
            destino.ReleaseHdc(alvo);
        }
    }

    public void Dispose()
    {
        _memoria.Dispose();
        _contexto.Dispose();
    }

    [DllImport("gdi32.dll")]
    private static extern bool BitBlt(IntPtr alvo, int x, int y, int l, int a, IntPtr origem, int ox, int oy, uint modo);

    [DllImport("msimg32.dll")]
    private static extern bool AlphaBlend(IntPtr alvo, int x, int y, int l, int a, IntPtr origem, int ox, int oy, int ol, int oa, uint mistura);
}
