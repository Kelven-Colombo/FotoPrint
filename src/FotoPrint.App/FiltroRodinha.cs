namespace FotoPrint.App;

/// <summary>
/// Enquanto arrasta uma linha (lista de imagens ou camadas), o mouse fica "preso" na linha e a rodinha iria para outro
/// controle (o que tem o foco). Este filtro pega a rodinha nesse tempo e manda para quem está arrastando, para dar
/// para rolar a lista com a linha na mão.
/// </summary>
sealed class FiltroRodinha : IMessageFilter
{
    private const int WM_MOUSEWHEEL = 0x020A;
    private readonly Action<int> _rolar;

    private FiltroRodinha(Action<int> rolar) => _rolar = rolar;

    public bool PreFilterMessage(ref Message m)
    {
        if (m.Msg != WM_MOUSEWHEEL) return false;
        _rolar((short)(((long)m.WParam >> 16) & 0xFFFF));
        return true;
    }

    /// <summary>Liga o filtro; o retorno desliga (Dispose).</summary>
    public static IDisposable Ligar(Action<int> rolar)
    {
        var f = new FiltroRodinha(rolar);
        Application.AddMessageFilter(f);
        return new Desligar(f);
    }

    private sealed class Desligar(FiltroRodinha f) : IDisposable
    {
        private bool _feito;
        public void Dispose()
        {
            if (_feito) return;
            _feito = true;
            Application.RemoveMessageFilter(f);
        }
    }
}
