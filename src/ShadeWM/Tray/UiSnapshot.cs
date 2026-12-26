using ShadeWM.Config;

namespace ShadeWM.Tray;

/// <summary>Draws the settings window (not the tray menu) off screen, to check the layout without capturing the desktop.</summary>
internal static class UiSnapshot
{
    private const uint RenderFullContent = 2;

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool PrintWindow(IntPtr window, IntPtr dc, uint flags);

    public static void Run(string dir)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Directory.CreateDirectory(dir);

        using var form = new SettingsForm(new Settings(), _ => { }, () => { })
        {
            StartPosition = FormStartPosition.Manual,
            Location = new Point(-32000, -32000),
            ShowInTaskbar = false,
        };
        form.Show();
        Application.DoEvents();
        using var bmp = new Bitmap(form.Width, form.Height);
        using (var canvas = System.Drawing.Graphics.FromImage(bmp))
        {
            var dc = canvas.GetHdc();
            PrintWindow(form.Handle, dc, RenderFullContent);
            canvas.ReleaseHdc(dc);
        }
        bmp.Save(Path.Combine(dir, $"settings-{(Loc.UseItalian ? "it" : "en")}.png"));
    }
}
