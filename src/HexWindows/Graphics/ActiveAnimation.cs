using System.Numerics;
using System.Runtime.InteropServices;
using HexWindows.Native;
using HexWindows.Windowing;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DirectComposition;
using Vortice.DXGI;
using Vortice.Mathematics;

namespace HexWindows.Graphics;

internal enum TransitionKind { Close, Minimize, Open }

/// <summary>Cosa animare e come. <see cref="Cleanup"/> gira sempre, anche se l'animazione fallisce.</summary>
internal sealed class AnimationRequest
{
    public required Snapshot Snapshot { get; init; }
    /// <summary>Finestra precedente da mostrare dietro gli esagoni emergenti (SwitchReveal).</summary>
    public Snapshot? BackgroundSnapshot { get; init; }
    public required TransitionKind Kind { get; init; }
    public required int DurationMs { get; init; }
    public required string Effect { get; init; }
    public Vector3 GlowColor { get; init; } = new(0.18f, 0.86f, 1.0f);
    public float HexScale { get; init; } = 14f;
    public float WaveMix { get; init; } = 1.0f;
    /// <summary>UV 0..1 dentro la finestra da cui parte l'onda.</summary>
    public Vector2 ClickOrigin { get; init; } = new(0.5f, 0.96f);
    public Action? Cleanup { get; init; }
    /// <summary>SwitchReveal: ha priorità minima, non deve mai interrompere un'Open/Minimize/Close sulla stessa finestra.</summary>
    public bool IsReveal { get; init; }
    /// <summary>Overlay pre-armato: resta fermo a progress 0 finché non arriva Trigger (o scade ArmTimeoutMs).</summary>
    public bool Armed { get; init; }
}

[StructLayout(LayoutKind.Sequential)]
internal struct ShaderParams
{
    public Vector2 OverlaySize;
    public Vector2 WindowOrigin;
    public Vector2 WindowSize;
    public float Progress;
    public float Time;
    public float CornerRadius;
    public float EdgeWidth;
    public float FlameReach;
    public float Seed;
    // --- usati da Hexagon (stesso ordine e allineamento del cbuffer Params: 80 byte) ---
    public Vector3 GlowColor;   // offset 48
    public float HexScale;      // 60
    public Vector2 ClickOrigin; // 64
    public float WaveMix;       // 72
    public float Pad0;          // 76
}

/// <summary>Un'animazione in corso: un overlay, una swap chain di composizione, una texture con la foto della finestra.</summary>
internal sealed class ActiveAnimation : IDisposable
{
    /// <summary>Margine attorno alla finestra per l'alone degli esagoni e le bande del Glitch.</summary>
    private const int Pad = 24;
    /// <summary>Tempo in più a fine apertura, per dare a Windows il tempo di mostrare la finestra vera prima di togliere l'overlay.</summary>
    private const long HoldMsOpen = 100;
    /// <summary>A fine chiusura/minimizzazione l'overlay è già trasparente: basta un fotogramma.</summary>
    private const long HoldMsOther = 0;
    /// <summary>Progresso del primo fotogramma in chiusura/minimizzazione (0 = finestra intatta, nessun lampo).</summary>
    private const float StartProgress = 0.00f;
    /// <summary>Un overlay armato senza Trigger si chiude in silenzio dopo questo tempo.</summary>
    public const long ArmTimeoutMs = 450;

    private readonly GpuContext _gpu;
    private AnimationRequest _req;
    private readonly OverlayWindow _window;
    private readonly IDXGISwapChain1 _swapChain;
    private readonly IDCompositionTarget _target = null!;
    private readonly IDCompositionVisual _visual;
    private readonly ID3D11Texture2D _photo;
    private readonly ID3D11ShaderResourceView _photoView;
    private readonly ID3D11Texture2D? _bgPhoto;
    private readonly ID3D11ShaderResourceView? _bgView;
    private readonly ID3D11RenderTargetView _rtv;
    private readonly ID3D11Buffer _constants;
    private ID3D11PixelShader _pixelShader;
    private readonly uint _width, _height;
    private readonly float _seed;
    /// <summary>Parte DOPO la creazione di finestra, swap chain e texture e dopo il primo Present: il frame 0 è davvero t = 0.</summary>
    private long _startTick;
    private long _holdEndTick = -1;
    private int _cleanupDone;
    private bool _disposed;
    private long _armedTick;

    public bool Finished { get; private set; }
    /// <summary>True finché l'overlay aspetta il Trigger: fermo a progress 0, identico alla finestra vera.</summary>
    public bool IsArmed { get; private set; }

    public IntPtr Hwnd => _req.Snapshot.Hwnd;
    public bool IsReveal => _req.IsReveal;

    public ActiveAnimation(GpuContext gpu, AnimationRequest req)
    {
        _gpu = gpu;
        _req = req;
        IsArmed = req.Armed;
        var snap = req.Snapshot;
        _width = (uint)(snap.Width + Pad * 2);
        _height = (uint)(snap.Height + Pad * 2);
        _seed = Random.Shared.NextSingle() * 50f;

        _window = new OverlayWindow(snap.Bounds.Left - Pad, snap.Bounds.Top - Pad, (int)_width, (int)_height);

        _swapChain = gpu.Factory.CreateSwapChainForComposition(gpu.Device, new SwapChainDescription1
        {
            Width = _width,
            Height = _height,
            Format = Format.B8G8R8A8_UNorm,
            Stereo = false,
            SampleDescription = new SampleDescription(1, 0),
            BufferUsage = Usage.RenderTargetOutput,
            BufferCount = 2,
            Scaling = Scaling.Stretch,
            SwapEffect = SwapEffect.FlipSequential,
            AlphaMode = Vortice.DXGI.AlphaMode.Premultiplied,
        });

        _visual = gpu.CompDevice.CreateVisual();
        _visual.SetContent(_swapChain);
        gpu.CompDevice.CreateTargetForHwnd(_window.Handle, true, out _target!);
        _target.SetRoot(_visual);
        gpu.CompDevice.Commit();

        using (var back = _swapChain.GetBuffer<ID3D11Texture2D>(0))
            _rtv = gpu.Device.CreateRenderTargetView(back);

        var texDesc = new Texture2DDescription
        {
            Width = (uint)snap.Width,
            Height = (uint)snap.Height,
            MipLevels = 1,
            ArraySize = 1,
            Format = Format.B8G8R8A8_UNorm,
            SampleDescription = new SampleDescription(1, 0),
            Usage = ResourceUsage.Immutable,
            BindFlags = BindFlags.ShaderResource,
        };
        var handle = GCHandle.Alloc(snap.Pixels, GCHandleType.Pinned);
        try
        {
            _photo = gpu.Device.CreateTexture2D(texDesc,
                new[] { new SubresourceData(handle.AddrOfPinnedObject(), (uint)(snap.Width * 4)) });
        }
        finally { handle.Free(); }
        _photoView = gpu.Device.CreateShaderResourceView(_photo);

        if (req.BackgroundSnapshot is { } bg)
        {
            var bgDesc = new Texture2DDescription
            {
                Width = (uint)bg.Width,
                Height = (uint)bg.Height,
                MipLevels = 1,
                ArraySize = 1,
                Format = Format.B8G8R8A8_UNorm,
                SampleDescription = new SampleDescription(1, 0),
                Usage = ResourceUsage.Immutable,
                BindFlags = BindFlags.ShaderResource,
            };
            var bgHandle = GCHandle.Alloc(bg.Pixels, GCHandleType.Pinned);
            try
            {
                _bgPhoto = gpu.Device.CreateTexture2D(bgDesc,
                    new[] { new SubresourceData(bgHandle.AddrOfPinnedObject(), (uint)(bg.Width * 4)) });
            }
            finally { bgHandle.Free(); }
            _bgView = gpu.Device.CreateShaderResourceView(_bgPhoto);
        }

        _constants = gpu.Device.CreateBuffer(new BufferDescription(
            (uint)Marshal.SizeOf<ShaderParams>(), BindFlags.ConstantBuffer, ResourceUsage.Default));
        _pixelShader = gpu.GetPixelShader(req.Effect);

        // primo fotogramma prima di mostrare l'overlay: in chiusura/minimizzazione parte da 0 (identico alla finestra),
        // in apertura parte da 1.0 (tutto trasparente) e la curva morbida fa emergere i primi esagoni da 0% di opacità
        RenderFrame(_req.Kind == TransitionKind.Open ? 1.0f : StartProgress, 0f);
        _window.Show();
        gpu.CompDevice.Commit();
        NativeMethods.DwmFlush();
        _startTick = _armedTick = Environment.TickCount64;
    }

    /// <summary>Fa partire da t = 0 un overlay armato, senza ricreare finestra né swap chain.</summary>
    public void Trigger(TransitionKind kind, string effect, Vector3 glowColor,
        int? durationMs = null, Vector2? clickOrigin = null, float? hexScale = null, float? waveMix = null)
    {
        if (!IsArmed || _disposed) return;
        _req = new AnimationRequest
        {
            Snapshot = _req.Snapshot,
            Kind = kind,
            DurationMs = durationMs ?? _req.DurationMs,
            Effect = effect,
            GlowColor = glowColor,
            HexScale = hexScale ?? _req.HexScale,
            WaveMix = waveMix ?? _req.WaveMix,
            ClickOrigin = clickOrigin ?? _req.ClickOrigin,
            Cleanup = _req.Cleanup,
        };
        _pixelShader = _gpu.GetPixelShader(effect);
        IsArmed = false;
        _startTick = Environment.TickCount64;
    }

    /// <summary>Un fotogramma. Restituisce false quando l'animazione è finita e si può eliminare.</summary>
    public bool Step()
    {
        if (_disposed) return false;
        if (IsArmed)
        {
            // fermo a progress 0 (già presentato): scaduto il tempo senza Trigger, via in silenzio
            if (Environment.TickCount64 - _armedTick < ArmTimeoutMs) return true;
            Finished = true;
            return false;
        }
        float elapsed = (Environment.TickCount64 - _startTick) / 1000f;
        float t = Math.Clamp(elapsed * 1000f / Math.Max(_req.DurationMs, 50), 0f, 1f);
        float progress;
        if (_req.Kind == TransitionKind.Open)
        {
            float eased = t * t * (3f - 2f * t) * 0.7f + t * 0.3f;
            progress = 1f - eased;
        }
        else
            progress = t * t * (3f - 2f * t) * 0.65f + t * 0.35f; // partenza morbida da 0 senza scatto iniziale

        bool open = _req.Kind == TransitionKind.Open;
        bool holding = _holdEndTick >= 0;
        // durante l'hold dell'apertura l'overlay resta la finestra solida e identica, mentre quella vera si ridisegna sotto
        if (holding && open) progress = 0f;
        RenderFrame(progress, elapsed);

        if (t >= 1f)
        {
            long now = Environment.TickCount64;
            if (!holding)
            {
                _holdEndTick = now + (open ? HoldMsOpen : HoldMsOther);
                SafeCleanup(); // per l'apertura: qui la finestra vera torna visibile sotto l'overlay (in background)
            }
            else if (now >= _holdEndTick) { Finished = true; return false; }
        }
        return true;
    }

    private void RenderFrame(float progress, float time)
    {
        var snap = _req.Snapshot;
        var p = new ShaderParams
        {
            OverlaySize = new Vector2(_width, _height),
            WindowOrigin = new Vector2(Pad, Pad),
            WindowSize = new Vector2(snap.Width, snap.Height),
            Progress = progress,
            Time = time,
            CornerRadius = snap.CornerRadius,
            EdgeWidth = 0.10f,
            FlameReach = Pad,
            Seed = _seed,
            GlowColor = _req.GlowColor,
            HexScale = _req.HexScale,
            ClickOrigin = _req.ClickOrigin,
            WaveMix = _req.WaveMix,
        };

        var ctx = _gpu.Context;
        ctx.UpdateSubresource(in p, _constants);
        ctx.OMSetRenderTargets(_rtv);
        ctx.ClearRenderTargetView(_rtv, new Color4(0f, 0f, 0f, 0f));
        ctx.RSSetViewport(0, 0, _width, _height);
        ctx.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
        ctx.IASetInputLayout(null);
        ctx.VSSetShader(_gpu.VertexShader);
        ctx.PSSetShader(_pixelShader);
        ctx.PSSetConstantBuffer(0, _constants);
        ctx.PSSetShaderResource(0, _photoView);
        ctx.PSSetShaderResource(1, _bgView!);
        ctx.PSSetSampler(0, _gpu.Sampler);
        ctx.Draw(3, 0);
        _swapChain.Present(0, PresentFlags.None);
    }

    /// <summary>Idempotente. Di default gira su un thread del pool: RedrawWindow sincrono su finestre pesanti non blocca il render.</summary>
    private void SafeCleanup(bool sync = false)
    {
        if (Interlocked.Exchange(ref _cleanupDone, 1) != 0) return;
        var cleanup = _req.Cleanup;
        if (cleanup == null) return;
        void Run()
        {
            try { cleanup(); }
            catch (Exception ex) { Config.Log.Error("Cleanup dell'animazione fallito", ex); }
        }
        if (sync) Run(); else Task.Run(Run);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        SafeCleanup(sync: true); // animazione interrotta: la finestra non deve restare nascosta (no-op se già lanciato)
        _gpu.Context.OMSetRenderTargets(0, Array.Empty<ID3D11RenderTargetView>());
        _target.Dispose();
        _visual.Dispose();
        _bgView?.Dispose();
        _bgPhoto?.Dispose();
        _photoView.Dispose();
        _photo.Dispose();
        _rtv.Dispose();
        _constants.Dispose();
        _swapChain.Dispose();
        _window.Dispose();
    }
}
