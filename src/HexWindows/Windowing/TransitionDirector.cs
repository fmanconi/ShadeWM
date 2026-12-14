using System.Collections.Concurrent;
using System.Numerics;
using HexWindows.Config;
using HexWindows.Graphics;
using HexWindows.Native;

namespace HexWindows.Windowing;

internal enum WinEventKind { Foreground, Show, Hide, Destroy, MinimizeStart, MinimizeEnd, MoveSizeEnd }

/// <summary>
/// Riceve gli eventi di finestra dal thread dell'interfaccia e decide cosa animare. Lavora su un thread suo,
/// perché PrintWindow e le attese non devono mai bloccare i messaggi di sistema.
/// </summary>
internal sealed class TransitionDirector : IDisposable
{
    private readonly Settings _settings;
    private readonly AnimationEngine _engine;
    private readonly SnapshotCache _cache = new();
    private readonly BlockingCollection<(WinEventKind Kind, IntPtr Hwnd, LayeredHider? Hider)> _events = new(new ConcurrentQueue<(WinEventKind, IntPtr, LayeredHider?)>(), 512);
    private readonly Dictionary<(IntPtr Hwnd, TransitionKind Kind), long> _recent = new();
    private readonly CancellationTokenSource _cts = new();
    private readonly Thread _thread;
    /// <summary>Finestre minimizzate (o appena ripristinate): il loro Foreground è un ripristino, non uno SwitchReveal.</summary>
    private readonly ConcurrentDictionary<IntPtr, byte> _minimized = new();
    private long _lastRefresh;
    private IntPtr _prevForeground;

    public TransitionDirector(Settings settings, AnimationEngine engine)
    {
        _settings = settings;
        _engine = engine;
        _thread = new Thread(Run) { IsBackground = true, Name = "HexWindows.Director" };
        _thread.Start();
    }

    /// <summary>Chiamato dal thread dell'interfaccia: deve essere istantaneo.</summary>
    public void Post(WinEventKind kind, IntPtr hwnd)
    {
        // stato "minimizzata": aggiornato prima di ogni scarto, dal thread UI (ConcurrentDictionary)
        if (kind == WinEventKind.MinimizeStart) _minimized[hwnd] = 0;
        else if (kind == WinEventKind.Destroy) _minimized.TryRemove(hwnd, out _);
        else if (kind == WinEventKind.MinimizeEnd)
        {
            // il Foreground del ripristino può arrivare un attimo dopo MinimizeEnd: si toglie con un piccolo ritardo
            _ = Task.Delay(750).ContinueWith(t => _minimized.TryRemove(hwnd, out byte unused));
        }

        // le finestre di cui non abbiamo foto non hanno una chiusura da animare: si scartano subito
        if (kind is WinEventKind.Destroy or WinEventKind.Hide && !_cache.Contains(hwnd)) return;

        // Fast-path: chiusura e minimizzazione non aspettano in coda dietro un PrintWindow di RefreshForeground.
        // _engine.Play fa solo Enqueue + Set, quindi è sicuro dal thread UI.
        if (kind is WinEventKind.Destroy or WinEventKind.Hide or WinEventKind.MinimizeStart)
        {
            try { PlayImmediate(kind, hwnd); }
            catch (Exception ex) { Log.Error($"Fast-path {kind} fallito", ex); }
            return;
        }

        // Apertura: la finestra va nascosta qui, subito, prima che il director faccia in tempo a lasciarla vedere intera.
        LayeredHider? hider = null;
        if (kind is WinEventKind.Show or WinEventKind.MinimizeEnd)
        {
            try
            {
                if (_settings.EnableOpen && !WindowFilter.UserIsBusyFullscreen() && !WasRecentlyAnimated(hwnd, TransitionKind.Open)
                    && WindowFilter.IsCandidate(hwnd, _settings, forOpen: true))
                {
                    var cached = kind == WinEventKind.MinimizeEnd ? _cache.Peek(hwnd) : null;
                    hider = LayeredHider.TryHide(hwnd);
                    if (hider != null)
                    {
                        MarkAnimated(hwnd, TransitionKind.Open); // il SHOW a raffica successivo non deve rinascondere
                        if (cached != null)
                        {
                            // 0 ms di attesa: la foto c'è già, si parte dal thread UI (Play fa solo Enqueue + Set)
                            var orig = kind == WinEventKind.MinimizeEnd ? new Vector2(0.5f, 0.0f) : new Vector2(-0.5f, 0.5f);
                            try { Play(cached, TransitionKind.Open, hider.Restore, orig); }
                            catch (Exception ex) { hider.Restore(); Log.Error("Fast-path apertura fallito", ex); }
                            return;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                hider?.Restore();
                hider = null;
                Log.Error($"Nascondere {kind} fallito", ex);
            }
        }
        if (!_events.TryAdd((kind, hwnd, hider))) hider?.Restore();
    }

    private void PlayImmediate(WinEventKind kind, IntPtr hwnd)
    {
        bool close = kind != WinEventKind.MinimizeStart;
        if (!(close ? _settings.EnableClose : _settings.EnableMinimize)) return;
        if (WindowFilter.UserIsBusyFullscreen()) return;

        // Take per Destroy/Hide (HIDE e DESTROY di fila: la seconda non rifà l'effetto), Peek per la minimizzazione
        var snap = close ? _cache.Take(hwnd) : _cache.Peek(hwnd);
        var tk = close ? TransitionKind.Close : TransitionKind.Minimize;
        if (snap == null || WasRecentlyAnimated(hwnd, tk)) return;
        Play(snap, tk, null);
    }

    private void Run()
    {
        var ct = _cts.Token;
        try { PreCache(5); }
        catch (Exception ex) { Log.Error("Pre-cattura all'avvio fallita", ex); }
        try
        {
            while (!ct.IsCancellationRequested)
            {
                if (_events.TryTake(out var ev, 250, ct))
                {
                    try { Handle(ev.Kind, ev.Hwnd, ev.Hider); }
                    catch (Exception ex) { ev.Hider?.Restore(); Log.Error($"Evento {ev.Kind} fallito", ex); }
                }
                if (Environment.TickCount64 - _lastRefresh >= _settings.SnapshotIntervalMs)
                {
                    _lastRefresh = Environment.TickCount64;
                    try { RefreshForeground(); }
                    catch (Exception ex) { Log.Error("Aggiornamento foto fallito", ex); }
                }
            }
        }
        catch (OperationCanceledException) { }
    }

    /// <summary>All'avvio fotografa subito le prime finestre candidate (ordine Z), così anche chiudere una finestra già aperta ha la sua foto.</summary>
    private void PreCache(int max)
    {
        var found = new List<IntPtr>();
        NativeMethods.EnumWindows((h, _) =>
        {
            if (WindowFilter.IsCandidate(h, _settings)) found.Add(h);
            return found.Count < max;
        }, IntPtr.Zero);
        foreach (var h in found) CaptureIfCandidate(h);
        Log.Info($"Pre-cattura all'avvio: {found.Count} finestre");
    }

    private void Handle(WinEventKind kind, IntPtr hwnd, LayeredHider? hider)
    {
        if (WindowFilter.UserIsBusyFullscreen()) { hider?.Restore(); return; }

        switch (kind)
        {
            case WinEventKind.Foreground:
                HandleForeground(hwnd);
                break;

            case WinEventKind.Hide:
            case WinEventKind.Destroy:
            {
                var snap = _cache.Take(hwnd); // Take: HIDE e DESTROY arrivano in sequenza, la seconda non deve rifare l'effetto
                if (snap == null || !_settings.EnableClose || WasRecentlyAnimated(hwnd, TransitionKind.Close)) return;
                Play(snap, TransitionKind.Close, null);
                break;
            }

            case WinEventKind.MinimizeStart:
            {
                if (!_settings.EnableMinimize || WasRecentlyAnimated(hwnd, TransitionKind.Minimize)) return;
                var snap = _cache.Peek(hwnd);
                if (snap == null) return;
                Play(snap, TransitionKind.Minimize, null);
                break;
            }

            case WinEventKind.MoveSizeEnd: // spostata/ridimensionata: foto subito, coordinate giuste alla chiusura
                CaptureIfCandidate(hwnd);
                break;

            case WinEventKind.Show:
                PlayOpen(hwnd, hider, new Vector2(-0.5f, 0.5f)); // finestra nuova: parte dal centro
                break;
            case WinEventKind.MinimizeEnd:
                PlayOpen(hwnd, hider, new Vector2(0.5f, 0.0f));  // da miniaturizzata: parte dal basso
                break;
        }
    }

    /// <summary><paramref name="hider"/>: finestra già nascosta da <see cref="Post"/> (Show/MinimizeEnd); se null si nasconde qui.</summary>
    private void PlayOpen(IntPtr hwnd, LayeredHider? hider, Vector2? originOverride = null)
    {
        if (hider == null)
        {
            if (!_settings.EnableOpen || WasRecentlyAnimated(hwnd, TransitionKind.Open)) return;
            if (!WindowFilter.IsCandidate(hwnd, _settings, forOpen: true)) return;
            hider = LayeredHider.TryHide(hwnd);
            if (hider == null) return;
        }

        Snapshot? snap = null;
        try
        {
            Thread.Sleep(Math.Max(0, _settings.OpenCaptureDelayMs)); // il tempo di disegnarsi
            if (NativeMethods.IsWindow(hwnd) && NativeMethods.IsWindowVisible(hwnd) && !NativeMethods.IsIconic(hwnd))
                snap = WindowCapture.Capture(hwnd);
        }
        finally
        {
            if (snap == null) hider.Restore(); // PrintWindow nullo (es. WinUI3/Mica con alpha=1): niente rettangoli vuoti
        }
        if (snap == null) return;

        _cache.Put(snap);
        try { Play(snap, TransitionKind.Open, hider.Restore, originOverride); }
        catch { hider.Restore(); throw; }
    }

    private void Play(Snapshot snap, TransitionKind kind, Action? cleanup, Vector2? originOverride = null)
    {
        MarkAnimated(snap.Hwnd, kind);
        Log.Info($"Play: {kind} {_settings.EffectFor(kind)} {snap.Width}x{snap.Height} ({snap.Bounds.Left},{snap.Bounds.Top} {snap.Width}x{snap.Height})");
        var req = MakeRequest(snap, kind, cleanup, originOverride);
        // chiusura/minimizzazione: se il clic predittivo ha già armato l'overlay, parte da lì senza ricrearlo
        if (kind == TransitionKind.Open) _engine.Play(req); else _engine.TriggerArmedOrPlay(req);
    }

    /// <summary>Mouse-down sui pulsanti della barra del titolo: arma l'overlay prima che Windows minimizzi/chiuda.
    /// Chiamato dal worker di <see cref="PredictiveHook"/> (mai dal thread del hook).</summary>
    public void ArmWindow(IntPtr hwnd, RECT bounds)
    {
        if (WasRecentlyAnimated(hwnd, TransitionKind.Minimize) || WasRecentlyAnimated(hwnd, TransitionKind.Close)) return;
        var snap = _cache.Peek(hwnd);
        // foto assente o vecchia (finestra spostata/ridimensionata): si cattura al volo
        if (snap == null || Math.Abs(snap.Bounds.Left - bounds.Left) > 2 || Math.Abs(snap.Bounds.Top - bounds.Top) > 2
            || Math.Abs(snap.Bounds.Right - bounds.Right) > 2 || Math.Abs(snap.Bounds.Bottom - bounds.Bottom) > 2)
        {
            snap = WindowCapture.Capture(hwnd);
            if (snap == null) return;
            _cache.Put(snap);
        }
        // la finestra potrebbe essere sparita mentre si fotografava
        if (!NativeMethods.IsWindow(hwnd) || !NativeMethods.IsWindowVisible(hwnd) || NativeMethods.IsIconic(hwnd)) return;
        var req = MakeRequest(snap, TransitionKind.Minimize, null);
        _engine.Arm(new AnimationRequest
        {
            Snapshot = req.Snapshot, Kind = req.Kind, DurationMs = req.DurationMs, Effect = req.Effect,
            GlowColor = req.GlowColor, HexScale = req.HexScale, WaveMix = req.WaveMix, ClickOrigin = req.ClickOrigin,
            Armed = true,
        });
    }

    private AnimationRequest MakeRequest(Snapshot snap, TransitionKind kind, Action? cleanup, Vector2? originOverride = null) => new()
    {
        Snapshot = snap,
        Kind = kind,
        DurationMs = _settings.EffectiveDurationMs(),
        Effect = _settings.EffectFor(kind),
        GlowColor = _settings.GlowColorFor(kind),
        HexScale = Math.Clamp(_settings.HexScale, 4f, 60f),
        WaveMix = _settings.EffectiveWaveMix(),
        ClickOrigin = originOverride ?? OriginFor(snap, kind),
        Cleanup = cleanup,
    };

    /// <summary>Da dove parte l'onda: apertura dal basso (in Open progress va 1→0, quindi origine in alto = parte dal basso);
    /// minimizzazione e chiusura partono sempre dall'angolo in alto a destra (corner high right).</summary>
    private static Vector2 OriginFor(Snapshot snap, TransitionKind kind)
        => kind == TransitionKind.Open ? new Vector2(0.5f, 0.0f) : new Vector2(1.0f, 0.0f);

    /// <summary>Prova dal menu: l'effetto di chiusura sulla finestra in primo piano, senza chiuderla.</summary>
    public bool PlayTest(TransitionKind kind)
    {
        var hwnd = NativeMethods.GetForegroundWindow();
        if (!WindowFilter.IsCandidate(hwnd, _settings))
        {
            // clic sulla tray/taskbar: il primo piano non è una finestra vera, si prende la prima candidata nell'ordine Z
            IntPtr found = IntPtr.Zero;
            NativeMethods.EnumWindows((h, _) =>
            {
                if (!WindowFilter.IsCandidate(h, _settings)) return true;
                found = h;
                return false;
            }, IntPtr.Zero);
            hwnd = found;
        }
        if (hwnd == IntPtr.Zero) { Log.Info("PlayTest: nessuna finestra candidata"); return false; }
        var snap = WindowCapture.Capture(hwnd);
        if (snap == null) return false;
        Log.Info($"Play: {kind} {_settings.EffectFor(kind)} {snap.Width}x{snap.Height} (prova)");
        _engine.Play(MakeRequest(snap, kind, null));
        return true;
    }

    private void HandleForeground(IntPtr hwnd)
    {
        var prev = _prevForeground;
        if (WindowFilter.IsCandidate(hwnd, _settings))
            _prevForeground = hwnd;

        if (_settings.EnableSwitchReveal && prev != IntPtr.Zero && prev != hwnd
            && !_minimized.ContainsKey(hwnd) // ripristino da minimizzata: ci pensa Open, niente SwitchReveal
            && _cache.Contains(hwnd) // solo se stiamo passando a una finestra già esistente (non una appena aperta!)
            && NativeMethods.IsWindow(prev) && NativeMethods.IsWindowVisible(prev) && !NativeMethods.IsIconic(prev)
            && !WasRecentlyAnimated(prev, TransitionKind.Close) && !WasRecentlyAnimated(prev, TransitionKind.Minimize)
            && !WasRecentlyAnimated(hwnd, TransitionKind.Open)
            && WindowFilter.IsCandidate(hwnd, _settings))
        {
            var prevSnap = _cache.Peek(prev);
            if (prevSnap != null && NativeMethods.GetWindowRect(hwnd, out var newRect))
            {
                if (NativeMethods.DwmGetWindowAttribute(hwnd, NativeMethods.DWMWA_EXTENDED_FRAME_BOUNDS, out RECT eb, System.Runtime.InteropServices.Marshal.SizeOf<RECT>()) == 0
                    && eb.Width > 0 && eb.Height > 0)
                    newRect = eb;

                var newSnap = WindowCapture.Capture(hwnd);
                var croppedPrev = prevSnap.Crop(newRect, hwnd);
                var croppedNew = newSnap?.Crop(prevSnap.Bounds, hwnd);
                if (croppedNew != null && croppedPrev != null && croppedNew.Width >= 120 && croppedNew.Height >= 120)
                {
                    MarkAnimated(hwnd, TransitionKind.Open);
                    Log.Info($"Play: SwitchReveal Hexagon {croppedNew.Width}x{croppedNew.Height} ({croppedNew.Bounds.Left},{croppedNew.Bounds.Top})");
                    _engine.Play(new AnimationRequest
                    {
                        Snapshot = croppedNew,
                        BackgroundSnapshot = croppedPrev,
                        Kind = TransitionKind.Open,
                        DurationMs = Math.Min(_settings.EffectiveDurationMs(), 380),
                        Effect = _settings.SwitchEffect,
                        GlowColor = Vector3.Zero, // neutro: gli esagoni di B emergono da 100% trasparenti a 0% sopra A
                        HexScale = Math.Clamp(_settings.HexScale, 4f, 60f),
                        WaveMix = _settings.EffectiveWaveMix(),
                        ClickOrigin = new Vector2(-0.5f, 0.5f), // parte dal centro e si espande verso i bordi
                        Cleanup = null,
                        IsReveal = true,
                    });
                }
                if (newSnap != null) _cache.Put(newSnap);
                return;
            }
        }

        CaptureIfCandidate(hwnd);
    }

    private void RefreshForeground()
    {
        if (_engine.ActiveCount > 0 || WindowFilter.UserIsBusyFullscreen()) return;
        CaptureIfCandidate(NativeMethods.GetForegroundWindow());
    }

    private void CaptureIfCandidate(IntPtr hwnd)
    {
        if (!WindowFilter.IsCandidate(hwnd, _settings)) return;
        var snap = WindowCapture.Capture(hwnd);
        if (snap != null) _cache.Put(snap);
    }

    // Una finestra che riceve due eventi ravvicinati (SHOW a raffica, HIDE+DESTROY) si anima una volta sola.
    // _recent è toccato sia dal thread UI (fast-path) sia dal director: va protetto.
    // Il debounce è per (finestra, tipo): un'apertura non blocca mai una minimizzazione o una chiusura, e viceversa.
    private static long DebounceMs(TransitionKind kind) => kind == TransitionKind.Close ? 800 : 500;

    private bool WasRecentlyAnimated(IntPtr hwnd, TransitionKind kind)
    {
        long now = Environment.TickCount64;
        lock (_recent)
            return _recent.TryGetValue((hwnd, kind), out var t) && now - t < DebounceMs(kind);
    }

    private void MarkAnimated(IntPtr hwnd, TransitionKind kind)
    {
        long now = Environment.TickCount64;
        lock (_recent)
        {
            if (_recent.Count > 64)
                foreach (var k in _recent.Where(kv => now - kv.Value > 10_000).Select(kv => kv.Key).ToList()) _recent.Remove(k);
            _recent[(hwnd, kind)] = now;
        }
    }

    public void Dispose()
    {
        _cts.Cancel();
        _thread.Join(1500);
        LayeredHider.RestoreAll();
        _cache.Clear();
    }
}
