using System.Diagnostics;
using System.Runtime.InteropServices;

namespace FotoPrint.App;

/// <summary>
/// Abre um arquivo no editor do app Fotos do Windows (23/12/2026). Usa o mesmo comando do botão direito do Explorer
/// ("Editar com o Visualizador de Fotos"), que já abre na edição. Sem ele (Windows sem o app Fotos novo): o Fotos
/// normal, em que a pessoa clica em Editar; sem o Fotos, o Paint.
/// </summary>
static class EditorDoWindows
{
    public enum Resultado { Editando, SoAberto, Paint, Falhou }

    public static Resultado Abrir(string arquivo)
    {
        AllowSetForegroundWindow(-1); // deixa a janela do editor vir para a frente
        try { if (AbrirNaEdicao(arquivo)) return Resultado.Editando; }
        catch (Exception ex) { Registro.Erro("Editor do Fotos", ex); }
        if (Iniciar("ms-photos:viewer?fileName=" + Uri.EscapeDataString(arquivo))) return Resultado.SoAberto;
        return Iniciar("mspaint.exe", $"\"{arquivo}\"") ? Resultado.Paint : Resultado.Falhou;
    }

    private static bool Iniciar(string oQue, string argumentos = "")
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo(oQue, argumentos) { UseShellExecute = true });
            return true;
        }
        catch (Exception ex)
        {
            Registro.Erro("Abrir " + oQue.Split('?')[0], ex);
            return false;
        }
    }

    private static bool AbrirNaEdicao(string arquivo)
    {
        var (classe, idComando) = (new Guid("BFE0E2A4-C70C-4AD7-AC3D-10D1ECEBB5B4"), typeof(IExplorerCommand).GUID);
        const uint servidorLocal = 4;
        if (CoCreateInstance(ref classe, IntPtr.Zero, servidorLocal, ref idComando, out var objeto) != 0) return false;
        object? item = null, lista = null;
        try
        {
            var (idItem, idLista) = (new Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), new Guid("b63ea76d-1f85-456f-a19c-48159efa858b"));
            SHCreateItemFromParsingName(arquivo, IntPtr.Zero, ref idItem, out item);
            SHCreateShellItemArrayFromShellItem(item, ref idLista, out lista);
            var comando = (IExplorerCommand)objeto;
            // 0 = ligado; outro valor = o Fotos não edita este arquivo.
            return comando.GetState(lista, true, out int estado) == 0 && estado == 0 && comando.Invoke(lista, IntPtr.Zero) == 0;
        }
        finally
        {
            foreach (var o in new[] { lista, item, objeto }) if (o != null) Marshal.ReleaseComObject(o);
        }
    }

    [ComImport, Guid("a08ce4d0-fa25-44ab-b57c-c7b1c323e0b9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IExplorerCommand
    {
        [PreserveSig] int GetTitle([MarshalAs(UnmanagedType.Interface)] object itens, out IntPtr texto);
        [PreserveSig] int GetIcon([MarshalAs(UnmanagedType.Interface)] object itens, out IntPtr texto);
        [PreserveSig] int GetToolTip([MarshalAs(UnmanagedType.Interface)] object itens, out IntPtr texto);
        [PreserveSig] int GetCanonicalName(out Guid nome);
        [PreserveSig] int GetState([MarshalAs(UnmanagedType.Interface)] object itens, [MarshalAs(UnmanagedType.Bool)] bool podeDemorar, out int estado);
        [PreserveSig] int Invoke([MarshalAs(UnmanagedType.Interface)] object itens, IntPtr contexto);
    }

    [DllImport("user32.dll")]
    private static extern bool AllowSetForegroundWindow(int processo);

    [DllImport("ole32.dll")]
    private static extern int CoCreateInstance(ref Guid classe, IntPtr externo, uint contexto, ref Guid id, [MarshalAs(UnmanagedType.Interface)] out object objeto);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    private static extern void SHCreateItemFromParsingName(string caminho, IntPtr contexto, ref Guid id, [MarshalAs(UnmanagedType.Interface)] out object item);

    [DllImport("shell32.dll", PreserveSig = false)]
    private static extern void SHCreateShellItemArrayFromShellItem([MarshalAs(UnmanagedType.Interface)] object item, ref Guid id, [MarshalAs(UnmanagedType.Interface)] out object lista);
}
