using ShadeWM.Native;
using Microsoft.Win32;

namespace ShadeWM.Config;

/// <summary>Avvio con Windows e animazione di minimizzazione di sistema.</summary>
internal static class SystemIntegration
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValue = "ShadeWM";

    // ---- avvio automatico ----
    public static bool IsAutostart()
    {
        using var k = Registry.CurrentUser.OpenSubKey(RunKey);
        return k?.GetValue(RunValue) != null;
    }

    public static void SetAutostart(bool on)
    {
        using var k = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
        if (k == null) return;
        if (on) k.SetValue(RunValue, $"\"{Environment.ProcessPath}\"");
        else k.DeleteValue(RunValue, throwOnMissingValue: false);
    }

    /// <summary>Remove the autostart entry only if it points to this executable, not to another copy.</summary>
    public static void RemoveOwnAutostart()
    {
        using var k = Registry.CurrentUser.OpenSubKey(RunKey);
        var value = (k?.GetValue(RunValue) as string)?.Trim('"');
        if (string.Equals(value, Environment.ProcessPath, StringComparison.OrdinalIgnoreCase)) SetAutostart(false);
    }

    // ---- animazione di minimizzazione di Windows ----
    // Se restasse accesa, lavorerebbe sotto la nostra. La si spegne mentre l'app gira e la si rimette a posto
    // all'uscita; un file segnaposto permette di ripristinarla anche se l'app è stata chiusa a forza.
    private static string MarkerPath => Path.Combine(Settings.Directory, "minanimate-was-on");

    public static void SuppressSystemMinimizeAnimation()
    {
        var info = new ANIMATIONINFO { cbSize = (uint)System.Runtime.InteropServices.Marshal.SizeOf<ANIMATIONINFO>() };
        if (!NativeMethods.SystemParametersInfo(NativeMethods.SPI_GETANIMATION, info.cbSize, ref info, 0)) return;
        if (info.iMinAnimate == 0) return; // era già spenta: non è roba nostra, non la tocchiamo
        Directory.CreateDirectory(Settings.Directory);
        File.WriteAllText(MarkerPath, "1");
        info.iMinAnimate = 0;
        NativeMethods.SystemParametersInfo(NativeMethods.SPI_SETANIMATION, info.cbSize, ref info, 0);
    }

    public static void RestoreSystemMinimizeAnimation()
    {
        if (!File.Exists(MarkerPath)) return;
        var info = new ANIMATIONINFO { cbSize = (uint)System.Runtime.InteropServices.Marshal.SizeOf<ANIMATIONINFO>(), iMinAnimate = 1 };
        NativeMethods.SystemParametersInfo(NativeMethods.SPI_SETANIMATION, info.cbSize, ref info, 0);
        try { File.Delete(MarkerPath); } catch { }
    }
}
