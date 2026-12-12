using System.ComponentModel;
using System.Drawing.Printing;
using System.Runtime.InteropServices;

namespace FotoPrint.App;

/// <summary>
/// Tela de preferências do driver da impressora (a mesma que o Windows abre em "Preferências")
/// e aplicação do DEVMODE resultante na impressão.
/// </summary>
static class Driver
{
    private const int DM_OUT_BUFFER = 2;
    private const int DM_IN_PROMPT = 4;
    private const int DM_IN_BUFFER = 8;
    private const int IDOK = 1;
    private const uint GMEM_MOVEABLE = 0x0002;

    /// <summary>
    /// Abre a tela do driver já com <paramref name="devmodeAtual"/> (se houver).
    /// Devolve o DEVMODE escolhido, ou null se o usuário cancelou.
    /// </summary>
    public static byte[]? AbrirPreferencias(IWin32Window dono, string impressora, byte[]? devmodeAtual)
    {
        if (!OpenPrinter(impressora, out var hPrinter, IntPtr.Zero))
            throw new Win32Exception(Marshal.GetLastWin32Error(), $"Não foi possível abrir a impressora \"{impressora}\".");

        IntPtr entrada = IntPtr.Zero, saida = IntPtr.Zero;
        try
        {
            int tamanho = DocumentProperties(dono.Handle, hPrinter, impressora, IntPtr.Zero, IntPtr.Zero, 0);
            if (tamanho <= 0)
                throw new Win32Exception(Marshal.GetLastWin32Error(), "O driver da impressora não respondeu.");

            // Ponto de partida: o que já foi escolhido antes, ou o padrão da impressora.
            var inicial = devmodeAtual is { Length: > 0 } && devmodeAtual.Length <= tamanho
                ? devmodeAtual
                : PadraoDaImpressora(impressora);

            entrada = Marshal.AllocHGlobal(tamanho);
            saida = Marshal.AllocHGlobal(tamanho);
            ZerarMemoria(entrada, tamanho);
            Marshal.Copy(inicial, 0, entrada, Math.Min(inicial.Length, tamanho));

            int r = DocumentProperties(dono.Handle, hPrinter, impressora, saida, entrada,
                DM_IN_PROMPT | DM_IN_BUFFER | DM_OUT_BUFFER);
            if (r != IDOK) return null;

            var resultado = new byte[tamanho];
            Marshal.Copy(saida, resultado, 0, tamanho);
            return resultado;
        }
        finally
        {
            if (entrada != IntPtr.Zero) Marshal.FreeHGlobal(entrada);
            if (saida != IntPtr.Zero) Marshal.FreeHGlobal(saida);
            ClosePrinter(hPrinter);
        }
    }

    /// <summary>Aplica o DEVMODE salvo nas configurações de impressão e de página.</summary>
    public static void Aplicar(PrinterSettings ps, PageSettings pagina, byte[] devmode)
    {
        IntPtr h = GlobalAlloc(GMEM_MOVEABLE, (UIntPtr)devmode.Length);
        if (h == IntPtr.Zero) throw new OutOfMemoryException();
        try
        {
            var p = GlobalLock(h);
            Marshal.Copy(devmode, 0, p, devmode.Length);
            GlobalUnlock(h);
            ps.SetHdevmode(h);
            pagina.SetHdevmode(h);
        }
        finally
        {
            GlobalFree(h);
        }
    }

    /// <summary>
    /// "Preto e branco / escala de cinza" escolhido na tela do driver (campo dmColor do DEVMODE). Null = o driver
    /// não informa (vale colorido).
    /// </summary>
    public static bool? PretoEBranco(byte[]? devmode)
    {
        // DEVMODEW: dmFields fica no byte 72 e dmColor no 92 (depois do nome de 32 caracteres e da união de 16 bytes).
        const int DM_COLOR = 0x800, DMCOLOR_MONOCHROME = 1;
        if (devmode == null || devmode.Length < 94) return null;
        int campos = BitConverter.ToInt32(devmode, 72);
        if ((campos & DM_COLOR) == 0) return null;
        return BitConverter.ToInt16(devmode, 92) == DMCOLOR_MONOCHROME;
    }

    /// <summary>Papel escolhido na tela do driver, em mm (para avisar se for diferente do preset).</summary>
    public static (string Nome, double LarguraMm, double AlturaMm)? PapelEscolhido(string impressora, byte[] devmode)
    {
        try
        {
            var ps = new PrinterSettings { PrinterName = impressora };
            var pg = (PageSettings)ps.DefaultPageSettings.Clone();
            Aplicar(ps, pg, devmode);
            var p = pg.PaperSize;
            return (p.PaperName,
                FotoPrint.Core.Medidas.CentesimosDePolegadaParaMm(p.Width),
                FotoPrint.Core.Medidas.CentesimosDePolegadaParaMm(p.Height));
        }
        catch { return null; }
    }

    private static byte[] PadraoDaImpressora(string impressora)
    {
        var ps = new PrinterSettings { PrinterName = impressora };
        IntPtr h = ps.GetHdevmode();
        try
        {
            var p = GlobalLock(h);
            int tamanho = (int)GlobalSize(h);
            var bytes = new byte[tamanho];
            Marshal.Copy(p, bytes, 0, tamanho);
            GlobalUnlock(h);
            return bytes;
        }
        finally
        {
            GlobalFree(h);
        }
    }

    private static void ZerarMemoria(IntPtr p, int tamanho) => Marshal.Copy(new byte[tamanho], 0, p, tamanho);

    [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "OpenPrinterW")]
    private static extern bool OpenPrinter(string pPrinterName, out IntPtr phPrinter, IntPtr pDefault);

    [DllImport("winspool.drv", SetLastError = true)]
    private static extern bool ClosePrinter(IntPtr hPrinter);

    [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "DocumentPropertiesW")]
    private static extern int DocumentProperties(IntPtr hwnd, IntPtr hPrinter, string pDeviceName,
        IntPtr pDevModeOutput, IntPtr pDevModeInput, int fMode);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GlobalAlloc(uint uFlags, UIntPtr dwBytes);

    [DllImport("kernel32.dll")]
    private static extern IntPtr GlobalLock(IntPtr hMem);

    [DllImport("kernel32.dll")]
    private static extern bool GlobalUnlock(IntPtr hMem);

    [DllImport("kernel32.dll")]
    private static extern IntPtr GlobalFree(IntPtr hMem);

    [DllImport("kernel32.dll")]
    private static extern UIntPtr GlobalSize(IntPtr hMem);
}
