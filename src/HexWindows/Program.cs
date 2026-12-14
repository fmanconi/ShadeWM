using HexWindows.Config;
using HexWindows.Tray;

namespace HexWindows;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        int st = Array.IndexOf(args, "--selftest");
        if (st >= 0 && st + 1 < args.Length)
        {
            // --selftest <cartella> [Hexagon|Glitch]: senza il nome prova entrambi gli effetti
            string? only = st + 2 < args.Length ? args[st + 2] : null;
            int rc = 0;
            foreach (var effect in only != null ? new[] { only } : Config.ColorPalettes.Effects)
                rc |= Graphics.SelfTest.Run(args[st + 1], effect);
            Environment.ExitCode = rc;
            return;
        }

        using var mutex = new Mutex(true, @"Local\HexWindows.SingleInstance", out bool first);
        if (!first) return; // una sola copia nella tray

        try
        {
            System.Diagnostics.Process.GetCurrentProcess().PriorityClass = System.Diagnostics.ProcessPriorityClass.AboveNormal;
            Thread.CurrentThread.Priority = ThreadPriority.Highest;
        }
        catch { }

        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        // se l'ultima volta l'app è stata chiusa a forza, rimette a posto l'animazione di sistema
        SystemIntegration.RestoreSystemMinimizeAnimation();

        Application.ThreadException += (_, e) => Log.Error("Eccezione nell'interfaccia", e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            Log.Error("Eccezione non gestita", e.ExceptionObject as Exception);
            Windowing.LayeredHider.RestoreAll();
            SystemIntegration.RestoreSystemMinimizeAnimation();
        };
        Application.ApplicationExit += (_, _) => Windowing.LayeredHider.RestoreAll();

        var settings = Settings.Load();
        Log.Info($"Avvio HexWindows {typeof(Program).Assembly.GetName().Version}, Close={settings.CloseEffect}, Minimize={settings.MinimizeEffect}, Open={settings.EnableOpen}");
        int di = Array.IndexOf(args, "--demo");
        Application.Run(new TrayApp(settings, di >= 0 && di + 1 < args.Length ? args[di + 1] : null));
    }
}
