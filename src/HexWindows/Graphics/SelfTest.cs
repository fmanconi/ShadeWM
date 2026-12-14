using System.Drawing.Imaging;
using System.Numerics;
using System.Runtime.InteropServices;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Vortice.Mathematics;

namespace HexWindows.Graphics;

/// <summary>
/// <c>HexWindows.exe --selftest cartella</c>: compila lo shader, disegna una finestra finta a vari punti dell'animazione
/// e salva dei PNG, senza aprire nessuna finestra sullo schermo. Serve a vedere l'effetto senza toccare il desktop.
/// </summary>
internal static class SelfTest
{
    public static int Run(string outDir, string effect)
    {
        Directory.CreateDirectory(outDir);
        const int Pad = 72, W = 640, H = 400;
        int ow = W + Pad * 2, oh = H + Pad * 2;

        using var gpu = new GpuContext();
        var ps = gpu.GetPixelShader(effect);

        // finestra finta: barra del titolo, sfondo blu, righe di "testo"
        var pixels = new byte[W * H * 4];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                byte r = 40, g = 90, b = 160;
                if (y < 32) { r = 240; g = 240; b = 245; }
                else if ((y / 18) % 2 == 0 && x > 30 && x < W - 30 - (y * 7 % 200)) { r = 235; g = 235; b = 245; }
                int i = (y * W + x) * 4;
                pixels[i] = b; pixels[i + 1] = g; pixels[i + 2] = r; pixels[i + 3] = 255;
            }

        var handle = GCHandle.Alloc(pixels, GCHandleType.Pinned);
        ID3D11Texture2D photo;
        try
        {
            photo = gpu.Device.CreateTexture2D(new Texture2DDescription
            {
                Width = W, Height = H, MipLevels = 1, ArraySize = 1, Format = Format.B8G8R8A8_UNorm,
                SampleDescription = new SampleDescription(1, 0), Usage = ResourceUsage.Immutable, BindFlags = BindFlags.ShaderResource,
            }, new[] { new SubresourceData(handle.AddrOfPinnedObject(), W * 4) });
        }
        finally { handle.Free(); }
        using var photoView = gpu.Device.CreateShaderResourceView(photo);

        using var target = gpu.Device.CreateTexture2D(new Texture2DDescription
        {
            Width = (uint)ow, Height = (uint)oh, MipLevels = 1, ArraySize = 1, Format = Format.B8G8R8A8_UNorm,
            SampleDescription = new SampleDescription(1, 0), Usage = ResourceUsage.Default, BindFlags = BindFlags.RenderTarget,
        });
        using var rtv = gpu.Device.CreateRenderTargetView(target);
        using var staging = gpu.Device.CreateTexture2D(new Texture2DDescription
        {
            Width = (uint)ow, Height = (uint)oh, MipLevels = 1, ArraySize = 1, Format = Format.B8G8R8A8_UNorm,
            SampleDescription = new SampleDescription(1, 0), Usage = ResourceUsage.Staging, CPUAccessFlags = CpuAccessFlags.Read,
        });
        using var cb = gpu.Device.CreateBuffer(new BufferDescription((uint)Marshal.SizeOf<ShaderParams>(), BindFlags.ConstantBuffer, ResourceUsage.Default));

        var ctx = gpu.Context;
        foreach (float progress in new[] { 0f, 0.2f, 0.35f, 0.5f, 0.65f, 0.8f, 0.95f })
        {
            var p = new ShaderParams
            {
                OverlaySize = new Vector2(ow, oh), WindowOrigin = new Vector2(Pad, Pad), WindowSize = new Vector2(W, H),
                Progress = progress, Time = progress * 0.7f, CornerRadius = 8, EdgeWidth = 0.10f, FlameReach = Pad, Seed = 7f,
                GlowColor = new Vector3(0.561f, 0.816f, 0.690f), HexScale = 14f, ClickOrigin = new Vector2(0.95f, 0.06f), WaveMix = 1.0f,
            };
            ctx.UpdateSubresource(in p, cb);
            ctx.OMSetRenderTargets(rtv);
            ctx.ClearRenderTargetView(rtv, new Color4(0, 0, 0, 0));
            ctx.RSSetViewport(0, 0, ow, oh);
            ctx.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
            ctx.VSSetShader(gpu.VertexShader);
            ctx.PSSetShader(ps);
            ctx.PSSetConstantBuffer(0, cb);
            ctx.PSSetShaderResource(0, photoView);
            ctx.PSSetSampler(0, gpu.Sampler);
            ctx.Draw(3, 0);
            ctx.CopyResource(staging, target);

            var map = ctx.Map(staging, 0, MapMode.Read);
            using var bmp = new Bitmap(ow, oh, PixelFormat.Format32bppArgb);
            var bd = bmp.LockBits(new Rectangle(0, 0, ow, oh), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            unsafe
            {
                for (int y = 0; y < oh; y++)
                {
                    byte* s = (byte*)map.DataPointer + (long)y * map.RowPitch;
                    byte* d = (byte*)bd.Scan0 + (long)y * bd.Stride;
                    for (int x = 0; x < ow; x++)
                    {
                        // premoltiplicato -> composto su grigio scuro, così si vede anche l'alpha
                        float a = s[x * 4 + 3] / 255f;
                        for (int c = 0; c < 3; c++)
                            d[x * 4 + c] = (byte)Math.Min(255, s[x * 4 + c] + (1 - a) * 28);
                        d[x * 4 + 3] = 255;
                    }
                }
            }
            bmp.UnlockBits(bd);
            ctx.Unmap(staging, 0);
            bmp.Save(Path.Combine(outDir, $"{effect}-{(int)(progress * 100):D3}.png"), ImageFormat.Png);
        }
        photo.Dispose();
        return 0;
    }
}
