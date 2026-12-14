using System.Collections.Concurrent;
using HexWindows.Config;
using HexWindows.Native;

namespace HexWindows.Graphics;

/// <summary>
/// Thread di rendering. A riposo dorme; device e shader (tutti e 4) restano pronti dall'avvio.
/// Il passo dei fotogrammi lo dà DwmFlush, cioè il ritmo dello schermo.
/// </summary>
internal sealed class AnimationEngine : IDisposable
{
    private enum Mode { Play, Arm, TriggerOrPlay }
    private readonly ConcurrentQueue<(AnimationRequest Req, Mode Mode)> _queue = new();
    private readonly AutoResetEvent _wake = new(false);
    private readonly Thread _thread;
    private readonly List<ActiveAnimation> _active = new();
    private volatile bool _quit;
    private GpuContext? _gpu;

    public AnimationEngine()
    {
        _thread = new Thread(Run) { IsBackground = true, Name = "HexWindows.Render", Priority = ThreadPriority.Highest };
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();
    }

    public int ActiveCount => _active.Count + _queue.Count;

    public void Play(AnimationRequest request) => Enqueue(request, Mode.Play);

    /// <summary>Pre-arma l'overlay di una finestra (progress 0, trasparente ai clic). Ignorato se la finestra ha già un'animazione.</summary>
    public void Arm(AnimationRequest request) => Enqueue(request, Mode.Arm);

    /// <summary>Se la finestra ha un overlay armato lo fa partire subito da t = 0, altrimenti è un normale Play.</summary>
    public void TriggerArmedOrPlay(AnimationRequest request) => Enqueue(request, Mode.TriggerOrPlay);

    private void Enqueue(AnimationRequest request, Mode mode)
    {
        _queue.Enqueue((request, mode));
        _wake.Set();
    }

    private void Run()
    {
        // device fermo e shader già pronti: la prima chiusura non paga né creazione né compilazione
        try
        {
            _gpu = new GpuContext();
            foreach (var effect in ColorPalettes.Effects) _gpu.GetPixelShader(effect);
        }
        catch (Exception ex) { Log.Error("Pre-inizializzazione GPU fallita", ex); }

        while (!_quit)
        {
            while (_queue.TryDequeue(out var item)) Dispatch(item.Req, item.Mode);

            if (_active.Count == 0)
            {
                // device e shader restano vivi: un device senza swap chain non usa GPU e evita stalli al risveglio
                _wake.WaitOne();
                continue;
            }

            PumpMessages();
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                bool keep;
                try { keep = _active[i].Step(); }
                catch (Exception ex) { Log.Error("Fotogramma fallito", ex); keep = false; }
                if (!keep)
                {
                    _active[i].Dispose();
                    _active.RemoveAt(i);
                }
            }
            NativeMethods.DwmFlush();
        }

        foreach (var a in _active) a.Dispose();
        _active.Clear();
        while (_queue.TryDequeue(out var r)) { try { r.Req.Cleanup?.Invoke(); } catch { } }
        _gpu?.Dispose();
    }

    private void Dispatch(AnimationRequest req, Mode mode)
    {
        var hwnd = req.Snapshot.Hwnd;
        if (mode == Mode.Arm)
        {
            // niente duplicati: già armata o già animata
            if (!req.Armed || _active.Any(a => a.Hwnd == hwnd)) { try { req.Cleanup?.Invoke(); } catch { } return; }
        }
        else if (mode == Mode.TriggerOrPlay)
        {
            var armed = _active.FirstOrDefault(a => a.Hwnd == hwnd && a.IsArmed);
            if (armed != null)
            {
                try
                {
                    armed.Trigger(req.Kind, req.Effect, req.GlowColor, req.DurationMs, req.ClickOrigin, req.HexScale, req.WaveMix);
                    try { req.Cleanup?.Invoke(); } catch { }
                    return;
                }
                catch (Exception ex) { Log.Error("Trigger dell'overlay armato fallito", ex); }
            }
        }
        Start(req);
    }

    private void Start(AnimationRequest req)
    {
        try
        {
            _gpu ??= new GpuContext();
            // un SwitchReveal non uccide mai un'animazione vera in corso sulla stessa finestra: si scarta
            if (req.IsReveal && _active.Any(a => a.Hwnd == req.Snapshot.Hwnd && !a.IsReveal))
            {
                try { req.Cleanup?.Invoke(); } catch { }
                return;
            }
            // una sola animazione per finestra: la vecchia si chiude subito (Dispose esegue il suo Cleanup)
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                if (_active[i].Hwnd != req.Snapshot.Hwnd) continue;
                try { _active[i].Dispose(); } catch (Exception ex) { Log.Error("Dispose animazione precedente fallito", ex); }
                _active.RemoveAt(i);
            }
            _active.Add(new ActiveAnimation(_gpu, req));
        }
        catch (Exception ex)
        {
            Log.Error("Animazione non partita", ex);
            try { req.Cleanup?.Invoke(); } catch { }
            // un device rotto non si riusa: alla prossima animazione se ne fa uno nuovo
            if (_active.Count == 0) { try { _gpu?.Dispose(); } catch { } _gpu = null; }
        }
    }

    private static void PumpMessages()
    {
        while (NativeMethods.PeekMessage(out var msg, IntPtr.Zero, 0, 0, NativeMethods.PM_REMOVE))
        {
            NativeMethods.TranslateMessage(ref msg);
            NativeMethods.DispatchMessage(ref msg);
        }
    }

    public void Dispose()
    {
        _quit = true;
        _wake.Set();
        _thread.Join(2000);
    }
}
