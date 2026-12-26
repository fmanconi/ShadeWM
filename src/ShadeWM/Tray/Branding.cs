namespace ShadeWM.Tray;

/// <summary>Name, version, icon and links shared by the tray, the settings window and the installer.</summary>
internal static class Branding
{
    public const string ProductUrl = "https://github.com/fmanconi/ShadeWM";

    public static string Version => typeof(Branding).Assembly.GetName().Version?.ToString(3) ?? "";

    public static Icon LoadIcon(int size)
    {
        using var s = typeof(Branding).Assembly.GetManifestResourceStream("ShadeWM.ico")!;
        return new Icon(s, size, size);
    }

    public static void OpenUrl(string url)
        => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
}
