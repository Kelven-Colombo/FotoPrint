using System.Diagnostics;
using System.Runtime.InteropServices;

namespace FotoPrint.App;

/// <summary>
/// Animações curtas da tela (24/12/2026). Um relógio só para todas, ligado apenas enquanto algo se mexe: parado, custa zero.
/// Com "Efeitos de animação" desligado no Windows, ou por área de trabalho remota, tudo muda na hora.
/// </summary>
static class Animacao
{
    private static readonly System.Windows.Forms.Timer _relogio = new() { Interval = 15 };
    private static readonly List<Transicao> _vivas = [];

    static Animacao() => _relogio.Tick += (_, _) =>
    {
        foreach (var t in _vivas.ToArray()) if (!t.Andar()) _vivas.Remove(t);
        if (_vivas.Count == 0) _relogio.Stop();
    };

    public static bool Ligada
    {
        get
        {
            bool ligada = true;
            _ = SystemParametersInfo(0x1042 /* SPI_GETCLIENTAREAANIMATION */, 0, ref ligada, 0);
            return ligada && !SystemInformation.TerminalServerSession;
        }
    }

    internal static void Entrar(Transicao t)
    {
        if (!_vivas.Contains(t)) _vivas.Add(t);
        _relogio.Start();
    }

    internal static void Sair(Transicao t) => _vivas.Remove(t);

    /// <summary>Começa rápido e pousa devagar.</summary>
    public static float Suave(float t) => 1 - MathF.Pow(1 - Math.Clamp(t, 0, 1), 3);

    [DllImport("user32.dll")]
    private static extern bool SystemParametersInfo(uint acao, uint p1, [MarshalAs(UnmanagedType.Bool)] ref bool valor, uint p2);
}

/// <summary>Um número que vai até o alvo aos poucos, redesenhando o controle (ou chamando <paramref name="aCada"/>).</summary>
sealed class Transicao(Control dono, float valor = 0, Action? aCada = null)
{
    private float _de;
    private long _inicio;
    private int _ms;

    /// <summary>Anda sempre na mesma velocidade (quem usa aplica a suavidade em cada pedaço).</summary>
    public bool Constante { get; init; }

    public float Valor { get; private set; } = valor;
    public float Alvo { get; private set; } = valor;

    public void Ir(float alvo, int ms = 160)
    {
        if (alvo == Alvo) return;
        if (!dono.IsHandleCreated || !dono.Visible || !Animacao.Ligada) { Pular(alvo); return; }
        (_de, Alvo, _ms) = (Valor, alvo, ms);
        _inicio = 0; // conta do primeiro quadro: se o clique também recalcula a folha, a animação não perde o começo
        Animacao.Entrar(this);
    }

    /// <summary>Muda na hora, sem animar.</summary>
    public void Pular(float alvo)
    {
        Animacao.Sair(this);
        Valor = Alvo = alvo;
        Avisar();
    }

    /// <summary>False = chegou.</summary>
    internal bool Andar()
    {
        if (dono.IsDisposed) return false;
        long agora = Stopwatch.GetTimestamp();
        if (_inicio == 0) _inicio = agora - Stopwatch.Frequency / 100;
        float t = dono.Visible ? (float)(Stopwatch.GetElapsedTime(_inicio, agora).TotalMilliseconds / _ms) : 1;
        Valor = t >= 1 ? Alvo : _de + (Alvo - _de) * (Constante ? t : Animacao.Suave(t));
        Avisar();
        return t < 1;
    }

    private void Avisar()
    {
        if (aCada != null) aCada(); else dono.Invalidate();
    }
}
