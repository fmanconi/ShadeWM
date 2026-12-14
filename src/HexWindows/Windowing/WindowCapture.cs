using System.Runtime.InteropServices;
using HexWindows.Config;
using HexWindows.Native;

namespace HexWindows.Windowing;

internal static class WindowCapture
{
    /// <summary>
    /// Fotografa una finestra con PrintWindow(PW_RENDERFULLCONTENT), che funziona anche se è coperta
    /// da altre finestre. Restituisce null se la finestra non si lascia fotografare (nera o vuota).
    /// </summary>
    public static Snapshot? Capture(IntPtr hwnd)
    {
        if (!NativeMethods.GetWindowRect(hwnd, out var wr)) return null;
        if (NativeMethods.DwmGetWindowAttribute(hwnd, NativeMethods.DWMWA_EXTENDED_FRAME_BOUNDS, out RECT eb, Marshal.SizeOf<RECT>()) != 0
            || eb.Width <= 0 || eb.Height <= 0)
            eb = wr;

        int fullW = wr.Width, fullH = wr.Height;
        if (fullW < 16 || fullH < 16 || fullW > 16384 || fullH > 16384) return null;

        var bmi = new BITMAPINFOHEADER
        {
            biSize = Marshal.SizeOf<BITMAPINFOHEADER>(),
            biWidth = fullW,
            biHeight = -fullH, // top-down
            biPlanes = 1,
            biBitCount = 32,
        };

        IntPtr dc = NativeMethods.CreateCompatibleDC(IntPtr.Zero);
        if (dc == IntPtr.Zero) return null;
        IntPtr dib = NativeMethods.CreateDIBSection(dc, ref bmi, 0, out var bits, IntPtr.Zero, 0);
        if (dib == IntPtr.Zero || bits == IntPtr.Zero) { NativeMethods.DeleteDC(dc); return null; }
        var old = NativeMethods.SelectObject(dc, dib);

        try
        {
            if (!NativeMethods.PrintWindow(hwnd, dc, NativeMethods.PW_RENDERFULLCONTENT)) return null;

            // ritaglio sul bordo visibile (extended frame bounds) dentro la foto della finestra intera
            int cx = Math.Clamp(eb.Left - wr.Left, 0, fullW - 1);
            int cy = Math.Clamp(eb.Top - wr.Top, 0, fullH - 1);
            int cw = Math.Min(eb.Width, fullW - cx);
            int ch = Math.Min(eb.Height, fullH - cy);
            if (cw < 16 || ch < 16) return null;

            var pixels = new byte[cw * ch * 4];
            unsafe
            {
                byte* src = (byte*)bits;
                bool anyColor = false;
                for (int y = 0; y < ch; y++)
                {
                    uint* s = (uint*)(src + ((long)(cy + y) * fullW + cx) * 4);
                    fixed (byte* d0 = &pixels[y * cw * 4])
                    {
                        uint* d = (uint*)d0;
                        for (int x = 0; x < cw; x++)
                        {
                            uint px = s[x] | 0xFF000000u;
                            d[x] = px;
                            if ((px & 0x00FFFFFF) != 0) anyColor = true;
                        }
                    }
                }
                if (!anyColor) return null; // tutto nero: il programma non si lascia fotografare
            }

            float radius = NativeMethods.IsZoomed(hwnd) ? 0f : 8f * NativeMethods.GetDpiForWindow(hwnd) / 96f;
            return new Snapshot
            {
                Hwnd = hwnd,
                Bounds = new RECT { Left = eb.Left, Top = eb.Top, Right = eb.Left + cw, Bottom = eb.Top + ch },
                Width = cw,
                Height = ch,
                Pixels = pixels,
                CornerRadius = radius,
            };
        }
        catch (Exception ex)
        {
            Log.Error("Cattura fallita", ex);
            return null;
        }
        finally
        {
            NativeMethods.SelectObject(dc, old);
            NativeMethods.DeleteObject(dib);
            NativeMethods.DeleteDC(dc);
        }
    }
}
