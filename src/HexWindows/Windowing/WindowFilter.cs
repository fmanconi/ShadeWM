using System.Runtime.InteropServices;
using HexWindows.Config;
using HexWindows.Native;

namespace HexWindows.Windowing;

/// <summary>Decide quali finestre meritano un'animazione: solo finestre vere, mai menu, tooltip, barra delle applicazioni.</summary>
internal static class WindowFilter
{
    private static readonly HashSet<string> BlockedClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Progman", "WorkerW", "#32768", "#32770_dummy",
        "tooltips_class32", "SysShadow", "NotifyIconOverflowWindow", "TopLevelWindowForOverflowXamlIsland",
        "XamlExplorerHostIslandWindow", "ForegroundStaging", "MultitaskingViewFrame", "Windows.UI.Core.CoreWindow",
        "TaskListThumbnailWnd", "TaskListOverlayWnd", "HexWindowsOverlay", "IME", "MSCTFIME UI", "CEF-OSC-WIDGET",
    };

    /// <summary>Finestre che non sopportano di essere rese trasparenti dall'esterno (effetto di apertura).</summary>
    private static readonly HashSet<string> NoLayeredHide = new(StringComparer.OrdinalIgnoreCase)
    {
        "ApplicationFrameWindow",
    };

    public static bool IsCandidate(IntPtr hwnd, Settings settings, bool forOpen = false)
    {
        if (hwnd == IntPtr.Zero || !NativeMethods.IsWindow(hwnd)) return false;
        if (!NativeMethods.IsWindowVisible(hwnd) || NativeMethods.IsIconic(hwnd)) return false;
        if (NativeMethods.GetAncestor(hwnd, NativeMethods.GA_ROOT) != hwnd) return false;
        if (NativeMethods.GetWindow(hwnd, NativeMethods.GW_OWNER) != IntPtr.Zero) return false;

        long ex = NativeMethods.GetExStyle(hwnd);
        long st = NativeMethods.GetStyle(hwnd);
        if ((st & NativeMethods.WS_CHILD) != 0) return false;
        if ((ex & (NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TRANSPARENT)) != 0) return false;

        if (NativeMethods.DwmGetWindowAttribute(hwnd, NativeMethods.DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0)
            return false;

        if (!NativeMethods.GetWindowRect(hwnd, out var r) || r.Width < 160 || r.Height < 100) return false;

        string cls = NativeMethods.GetClassNameOf(hwnd);
        if (BlockedClasses.Contains(cls)) return false;
        if (forOpen && NoLayeredHide.Contains(cls)) return false;
        // le finestre che coprono tutto lo schermo senza bordi (giochi, video a schermo intero) si lasciano in pace
        if (IsBorderlessFullscreen(hwnd, r, st)) return false;

        NativeMethods.GetWindowThreadProcessId(hwnd, out var pid);
        if (pid == Environment.ProcessId) return false;

        string proc = NativeMethods.GetProcessNameOf(hwnd);
        if (proc.Length > 0 && settings.ExcludedProcesses.Contains(proc, StringComparer.OrdinalIgnoreCase)) return false;
        return true;
    }

    private static bool IsBorderlessFullscreen(IntPtr hwnd, RECT r, long style)
    {
        if ((style & NativeMethods.WS_CAPTION) == NativeMethods.WS_CAPTION) return false;
        foreach (var scr in Screen.AllScreens)
        {
            var b = scr.Bounds;
            if (r.Left <= b.Left && r.Top <= b.Top && r.Right >= b.Right && r.Bottom >= b.Bottom) return true;
        }
        return false;
    }

    /// <summary>True se un gioco o un video è a schermo intero: in quel caso non si anima niente.</summary>
    public static bool UserIsBusyFullscreen()
    {
        try
        {
            if (NativeMethods.SHQueryUserNotificationState(out int state) != 0) return false;
            // Solo 3 (QUNS_RUNNING_D3D_FULL_SCREEN): 2 (BUSY) e 4 (presentation) scattano anche senza giochi su Windows 11.
            return state == 3;
        }
        catch { return false; }
    }
}
