using System.Runtime.InteropServices;
using ShadeWM.Native;

namespace ShadeWM.Graphics;

/// <summary>
/// Finestra senza bordi, sempre in primo piano, trasparente ai clic e senza bitmap di reindirizzamento:
/// il contenuto lo mette DirectComposition. Deve vivere e morire sul thread di rendering.
/// </summary>
internal sealed class OverlayWindow : IDisposable
{
    private const string ClassName = "ShadeWMOverlay";
    private static bool _registered;
    private static readonly WndProc Proc = WindowProc; // tenuto vivo per tutta la vita del processo

    public IntPtr Handle { get; private set; }

    public OverlayWindow(int x, int y, int width, int height)
    {
        EnsureClass();
        uint ex = (uint)(NativeMethods.WS_EX_NOREDIRECTIONBITMAP | NativeMethods.WS_EX_TOPMOST | NativeMethods.WS_EX_TRANSPARENT
                         | NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_LAYERED);
        Handle = NativeMethods.CreateWindowEx(ex, ClassName, "ShadeWM overlay", NativeMethods.WS_POPUP,
            x, y, width, height, IntPtr.Zero, IntPtr.Zero, NativeMethods.GetModuleHandle(null), IntPtr.Zero);
        if (Handle == IntPtr.Zero) throw new InvalidOperationException("CreateWindowEx fallita: " + Marshal.GetLastWin32Error());
    }

    public void Show()
        => NativeMethods.SetWindowPos(Handle, NativeMethods.HWND_TOPMOST, 0, 0, 0, 0,
            NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);

    private static void EnsureClass()
    {
        if (_registered) return;
        var cls = new WNDCLASSEX
        {
            cbSize = Marshal.SizeOf<WNDCLASSEX>(),
            lpfnWndProc = Marshal.GetFunctionPointerForDelegate(Proc),
            hInstance = NativeMethods.GetModuleHandle(null),
            hCursor = NativeMethods.LoadCursor(IntPtr.Zero, new IntPtr(32512)),
            lpszClassName = ClassName,
        };
        if (NativeMethods.RegisterClassEx(ref cls) == 0) throw new InvalidOperationException("RegisterClassEx fallita");
        _registered = true;
    }

    private static IntPtr WindowProc(IntPtr hwnd, uint msg, IntPtr w, IntPtr l)
    {
        if (msg == NativeMethods.WM_NCHITTEST) return new IntPtr(NativeMethods.HTTRANSPARENT);
        if (msg == NativeMethods.WM_MOUSEACTIVATE) return new IntPtr(NativeMethods.MA_NOACTIVATE);
        return NativeMethods.DefWindowProc(hwnd, msg, w, l);
    }

    public void Dispose()
    {
        if (Handle != IntPtr.Zero) { NativeMethods.DestroyWindow(Handle); Handle = IntPtr.Zero; }
    }
}
