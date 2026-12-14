using HexWindows.Native;

namespace HexWindows.Windowing;

/// <summary>Foto di una finestra: pixel BGRA opachi, ritagliati sul bordo visibile (senza ombra).</summary>
internal sealed class Snapshot
{
    public required IntPtr Hwnd { get; init; }
    /// <summary>Rettangolo visibile della finestra in pixel dello schermo.</summary>
    public required RECT Bounds { get; init; }
    public required int Width { get; init; }
    public required int Height { get; init; }
    public required byte[] Pixels { get; init; }
    public required float CornerRadius { get; init; }
    public long TakenAtTick { get; init; } = Environment.TickCount64;
    public long LastUsedTick { get; set; } = Environment.TickCount64;

    /// <summary>Ritaglia una porzione rettangolare della foto (per scoprire solo l'area coperta al cambio finestra).</summary>
    public Snapshot? Crop(RECT region, IntPtr targetHwnd)
    {
        int x0 = Math.Max(Bounds.Left, region.Left);
        int y0 = Math.Max(Bounds.Top, region.Top);
        int x1 = Math.Min(Bounds.Right, region.Right);
        int y1 = Math.Min(Bounds.Bottom, region.Bottom);
        int cw = x1 - x0;
        int ch = y1 - y0;
        if (cw < 16 || ch < 16) return null;

        int sx = x0 - Bounds.Left;
        int sy = y0 - Bounds.Top;
        var dst = new byte[cw * ch * 4];
        int srcStride = Width * 4;
        int dstStride = cw * 4;
        for (int y = 0; y < ch; y++)
            Buffer.BlockCopy(Pixels, (sy + y) * srcStride + sx * 4, dst, y * dstStride, dstStride);

        return new Snapshot
        {
            Hwnd = targetHwnd,
            Bounds = new RECT { Left = x0, Top = y0, Right = x1, Bottom = y1 },
            Width = cw,
            Height = ch,
            Pixels = dst,
            CornerRadius = 0f,
        };
    }
}
