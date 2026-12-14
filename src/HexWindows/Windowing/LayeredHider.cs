using System.Collections.Concurrent;
using HexWindows.Native;

namespace HexWindows.Windowing;

/// <summary>
/// Rende invisibile (alpha 0) una finestra di un altro processo mentre l'overlay anima la sua apertura,
/// poi la rimette com'era. Si fa con WS_EX_LAYERED: se la finestra è già layered o appartiene a un
/// processo elevato, non si tocca e l'apertura non viene animata.
/// </summary>
internal sealed class LayeredHider
{
    private static readonly ConcurrentDictionary<IntPtr, LayeredHider> Active = new();
    private int _restored;

    public IntPtr Hwnd { get; }

    private LayeredHider(IntPtr hwnd) => Hwnd = hwnd;

    public static LayeredHider? TryHide(IntPtr hwnd)
    {
        long ex = NativeMethods.GetExStyle(hwnd);
        if ((ex & NativeMethods.WS_EX_LAYERED) != 0) return null;
        if (Active.ContainsKey(hwnd)) return null;

        NativeMethods.SetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE, new IntPtr(ex | NativeMethods.WS_EX_LAYERED));
        if ((NativeMethods.GetExStyle(hwnd) & NativeMethods.WS_EX_LAYERED) == 0) return null; // non ci è riuscito (processo elevato)
        if (!NativeMethods.SetLayeredWindowAttributes(hwnd, 0, 1, NativeMethods.LWA_ALPHA))
        {
            NativeMethods.SetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE, new IntPtr(ex));
            return null;
        }
        var h = new LayeredHider(hwnd);
        Active[hwnd] = h;
        return h;
    }

    public void Restore()
    {
        if (Interlocked.Exchange(ref _restored, 1) != 0) return;
        Active.TryRemove(Hwnd, out _);
        if (!NativeMethods.IsWindow(Hwnd)) return;
        NativeMethods.SetLayeredWindowAttributes(Hwnd, 0, 255, NativeMethods.LWA_ALPHA);
        long ex = NativeMethods.GetExStyle(Hwnd);
        NativeMethods.SetWindowLongPtr(Hwnd, NativeMethods.GWL_EXSTYLE, new IntPtr(ex & ~NativeMethods.WS_EX_LAYERED));
        NativeMethods.RedrawWindow(Hwnd, IntPtr.Zero, IntPtr.Zero,
            NativeMethods.RDW_INVALIDATE | NativeMethods.RDW_ALLCHILDREN | NativeMethods.RDW_FRAME | NativeMethods.RDW_UPDATENOW);
    }

    /// <summary>All'uscita dell'app: nessuna finestra deve restare invisibile.</summary>
    public static void RestoreAll()
    {
        foreach (var h in Active.Values.ToArray()) h.Restore();
    }
}
