namespace HexWindows.Config;

/// <summary>Log minimale su file (%APPDATA%\HexWindows\hexwindows.log), tagliato oltre 512 KB.</summary>
internal static class Log
{
    private static readonly object Gate = new();
    private static string Path_ => Path.Combine(Settings.Directory, "hexwindows.log");

    public static void Info(string msg) => Write("INFO ", msg);
    public static void Error(string msg, Exception? ex = null) => Write("ERROR", ex == null ? msg : $"{msg}: {ex}");

    private static void Write(string level, string msg)
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(Settings.Directory);
                var fi = new FileInfo(Path_);
                if (fi.Exists && fi.Length > 512 * 1024) fi.Delete();
                File.AppendAllText(Path_, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {level} {msg}{Environment.NewLine}");
            }
        }
        catch { /* il log non deve mai rompere l'app */ }
    }
}
