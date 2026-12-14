using HexWindows.Native;

namespace HexWindows.Windowing;

/// <summary>Aggancia gli eventi di finestra di Windows (SetWinEventHook, fuori contesto). Va creato sul thread dell'interfaccia.</summary>
internal sealed class WindowWatcher : IDisposable
{
    private readonly TransitionDirector _director;
    private readonly WinEventProc _callback; // il delegato deve restare vivo finché l'hook esiste
    private readonly List<IntPtr> _hooks = new();

    public WindowWatcher(TransitionDirector director)
    {
        _director = director;
        _callback = OnEvent;
        const uint flags = NativeMethods.WINEVENT_OUTOFCONTEXT | NativeMethods.WINEVENT_SKIPOWNPROCESS;
        Hook(NativeMethods.EVENT_SYSTEM_FOREGROUND, NativeMethods.EVENT_SYSTEM_FOREGROUND, flags);
        Hook(NativeMethods.EVENT_SYSTEM_MOVESIZEEND, NativeMethods.EVENT_SYSTEM_MOVESIZEEND, flags);
        Hook(NativeMethods.EVENT_SYSTEM_MINIMIZESTART, NativeMethods.EVENT_SYSTEM_MINIMIZEEND, flags);
        Hook(NativeMethods.EVENT_OBJECT_DESTROY, NativeMethods.EVENT_OBJECT_HIDE, flags);
    }

    private void Hook(uint min, uint max, uint flags)
    {
        var h = NativeMethods.SetWinEventHook(min, max, IntPtr.Zero, _callback, 0, 0, flags);
        if (h == IntPtr.Zero) throw new InvalidOperationException($"SetWinEventHook {min:X}-{max:X} fallita");
        _hooks.Add(h);
    }

    private void OnEvent(IntPtr hook, uint evt, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
    {
        if (hwnd == IntPtr.Zero || idObject != NativeMethods.OBJID_WINDOW || idChild != 0) return;

        WinEventKind kind;
        switch (evt)
        {
            case NativeMethods.EVENT_SYSTEM_FOREGROUND: kind = WinEventKind.Foreground; break;
            case NativeMethods.EVENT_SYSTEM_MOVESIZEEND: kind = WinEventKind.MoveSizeEnd; break;
            case NativeMethods.EVENT_SYSTEM_MINIMIZESTART: kind = WinEventKind.MinimizeStart; break;
            case NativeMethods.EVENT_SYSTEM_MINIMIZEEND: kind = WinEventKind.MinimizeEnd; break;
            case NativeMethods.EVENT_OBJECT_DESTROY: kind = WinEventKind.Destroy; break;
            case NativeMethods.EVENT_OBJECT_HIDE: kind = WinEventKind.Hide; break;
            case NativeMethods.EVENT_OBJECT_SHOW:
                // SHOW arriva per ogni controllo di ogni programma: qui si scartano i figli, il resto lo filtra il director
                if ((NativeMethods.GetStyle(hwnd) & NativeMethods.WS_CHILD) != 0) return;
                kind = WinEventKind.Show;
                break;
            default: return;
        }
        _director.Post(kind, hwnd);
    }

    public void Dispose()
    {
        foreach (var h in _hooks) NativeMethods.UnhookWinEvent(h);
        _hooks.Clear();
    }
}
