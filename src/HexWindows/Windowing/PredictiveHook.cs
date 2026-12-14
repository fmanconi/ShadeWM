using System.Collections.Concurrent;
using HexWindows.Config;
using HexWindows.Native;

namespace HexWindows.Windowing;

/// <summary>
/// Trigger predittivo: al mouse-down sui pulsanti della barra del titolo (minimizza/chiudi) arma l'overlay,
/// 50-150 ms prima che Windows agisca al mouse-up. La callback del hook non fa altro che accodare le coordinate.
/// </summary>
internal sealed class PredictiveHook : IDisposable
{
    private readonly Settings _settings;
    private readonly TransitionDirector _director;
    private readonly ConcurrentQueue<(int X, int Y)> _clicks = new();
    private readonly AutoResetEvent _signal = new(false);
    private readonly LowLevelMouseProc _proc; // tenuto vivo finché l'hook esiste
    private readonly Thread _hookThread;
    private readonly Thread _worker;
    private readonly ManualResetEventSlim _hookReady = new(false);
    private volatile bool _quit;
    private uint _hookThreadId;
    private IntPtr _hook;

    public PredictiveHook(Settings settings, TransitionDirector director)
    {
        _settings = settings;
        _director = director;
        _proc = HookProc;
        _hookThread = new Thread(HookLoop) { IsBackground = true, Name = "HexWindows.PredictiveHook", Priority = ThreadPriority.Highest };
        _worker = new Thread(WorkerLoop) { IsBackground = true, Name = "HexWindows.PredictiveWorker" };
        _worker.Start();
        _hookThread.Start();
        _hookReady.Wait(2000);
    }

    private void HookLoop()
    {
        _hookThreadId = NativeMethods.GetCurrentThreadId();
        _hook = NativeMethods.SetWindowsHookEx(NativeMethods.WH_MOUSE_LL, _proc, NativeMethods.GetModuleHandle(null), 0);
        if (_hook == IntPtr.Zero) Log.Error("Hook mouse predittivo non installato");
        _hookReady.Set();
        if (_hook == IntPtr.Zero) return;
        while (NativeMethods.GetMessage(out _, IntPtr.Zero, 0, 0) > 0) { }
        NativeMethods.UnhookWindowsHookEx(_hook);
        _hook = IntPtr.Zero;
    }

    /// <summary>Zero lavoro lento: legge il punto, accoda, passa oltre.</summary>
    private IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && wParam.ToInt32() == NativeMethods.WM_LBUTTONDOWN)
        {
            // MSLLHOOKSTRUCT: pt è l'inizio della struttura (due Int32)
            _clicks.Enqueue((System.Runtime.InteropServices.Marshal.ReadInt32(lParam, 0), System.Runtime.InteropServices.Marshal.ReadInt32(lParam, 4)));
            _signal.Set();
        }
        return NativeMethods.CallNextHookEx(IntPtr.Zero, nCode, wParam, lParam);
    }

    private void WorkerLoop()
    {
        while (!_quit)
        {
            _signal.WaitOne();
            while (!_quit && _clicks.TryDequeue(out var c))
            {
                try { Handle(new POINT { X = c.X, Y = c.Y }); }
                catch (Exception ex) { Log.Error("Arma predittiva fallita", ex); }
            }
        }
    }

    private void Handle(POINT pt)
    {
        if (!(_settings.EnableMinimize || _settings.EnableClose)) return;
        if (WindowFilter.UserIsBusyFullscreen()) return;

        IntPtr hwnd = NativeMethods.GetAncestor(NativeMethods.WindowFromPoint(pt), NativeMethods.GA_ROOT);
        if (hwnd == IntPtr.Zero || !ContainsPoint(hwnd, pt, out _))
        {
            var fg = NativeMethods.GetForegroundWindow();
            if (fg != IntPtr.Zero && ContainsPoint(fg, pt, out _)) hwnd = fg;
        }
        if (hwnd == IntPtr.Zero || !WindowFilter.IsCandidate(hwnd, _settings)) return;
        if (!ContainsPoint(hwnd, pt, out var bounds)) return;

        float scale = Math.Max(1f, NativeMethods.GetDpiForWindow(hwnd) / 96f);
        if (pt.Y < bounds.Top || pt.Y > bounds.Top + (int)(52 * scale)) return;
        if (pt.X < bounds.Right - (int)(168 * scale) || pt.X > bounds.Right) return;

        _director.ArmWindow(hwnd, bounds);
    }

    private static bool ContainsPoint(IntPtr hwnd, POINT pt, out RECT bounds)
    {
        if (NativeMethods.DwmGetWindowAttribute(hwnd, NativeMethods.DWMWA_EXTENDED_FRAME_BOUNDS, out bounds, System.Runtime.InteropServices.Marshal.SizeOf<RECT>()) != 0
            || bounds.Width <= 0)
        {
            if (!NativeMethods.GetWindowRect(hwnd, out bounds)) return false;
        }
        return pt.X >= bounds.Left && pt.X <= bounds.Right && pt.Y >= bounds.Top && pt.Y <= bounds.Bottom;
    }

    public void Dispose()
    {
        _quit = true;
        if (_hookThreadId != 0) NativeMethods.PostThreadMessage(_hookThreadId, NativeMethods.WM_QUIT, UIntPtr.Zero, IntPtr.Zero);
        _signal.Set();
        _hookThread.Join(1000);
        _worker.Join(1000);
    }
}
