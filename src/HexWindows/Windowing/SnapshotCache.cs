namespace HexWindows.Windowing;

/// <summary>
/// Ultima foto di ogni finestra recente. Serve alla chiusura: quando Windows ci avvisa che la finestra
/// sta sparendo, non si può più fotografare, quindi si usa l'ultima foto buona.
/// </summary>
internal sealed class SnapshotCache
{
    private const int MaxEntries = 6;
    private readonly object _gate = new();
    private readonly Dictionary<IntPtr, Snapshot> _items = new();

    public void Put(Snapshot s)
    {
        lock (_gate)
        {
            _items[s.Hwnd] = s;
            while (_items.Count > MaxEntries)
            {
                var oldest = _items.Values.MinBy(x => x.LastUsedTick)!;
                _items.Remove(oldest.Hwnd);
            }
        }
    }

    public bool Contains(IntPtr hwnd) { lock (_gate) return _items.ContainsKey(hwnd); }

    public Snapshot? Peek(IntPtr hwnd)
    {
        lock (_gate)
        {
            if (!_items.TryGetValue(hwnd, out var s)) return null;
            s.LastUsedTick = Environment.TickCount64;
            return s;
        }
    }

    public Snapshot? Take(IntPtr hwnd)
    {
        lock (_gate) return _items.Remove(hwnd, out var s) ? s : null;
    }

    public void Clear() { lock (_gate) _items.Clear(); }
}
