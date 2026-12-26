using ShadeWM.Config;
using ShadeWM.Tray;

namespace ShadeWM;

internal static class Program
{
    private const string QuitEventName = @"Local\ShadeWM.Quit";
    private const string ShowEventName = @"Local\ShadeWM.Show";

    private static void Signal(string name)
    {
        if (!EventWaitHandle.TryOpenExisting(name, out var handle)) return;
        using (handle) handle.Set();
    }

    private static void RequestQuit()
    {
        if (!EventWaitHandle.TryOpenExisting(QuitEventName, out var quit)) return;
        using (quit) quit.Set();
        // wait until the other copy has released its mutex
        for (int i = 0; i < 50 && Mutex.TryOpenExisting(@"Local\ShadeWM.SingleInstance", out var m); i++)
        {
            m.Dispose();
            Thread.Sleep(100);
        }
    }

    [STAThread]
    private static void Main(string[] args)
    {
        int lang = Array.IndexOf(args, "--lang");
        if (lang >= 0 && lang + 1 < args.Length) Config.Loc.UseItalian = args[lang + 1] == "it";

        // --quit: ask the running copy to exit cleanly (used by the installer)
        if (args.Contains("--quit")) { RequestQuit(); return; }

        // --cleanup: undo what the app changed in Windows (used by the uninstaller)
        if (args.Contains("--cleanup"))
        {
            RequestQuit();
            SystemIntegration.RestoreSystemMinimizeAnimation();
            SystemIntegration.RemoveOwnAutostart();
            return;
        }

        // --render-ui <dir>: draw the settings window and the tray menu to PNG, without touching the desktop
        int ru = Array.IndexOf(args, "--render-ui");
        if (ru >= 0 && ru + 1 < args.Length) { UiSnapshot.Run(args[ru + 1]); return; }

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

        using var mutex = new Mutex(true, @"Local\ShadeWM.SingleInstance", out bool first);
        if (!first) { Signal(ShowEventName); return; } // one tray copy: a second launch opens its settings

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
        Log.Info($"Avvio ShadeWM {typeof(Program).Assembly.GetName().Version}, Close={settings.CloseEffect}, Minimize={settings.MinimizeEffect}, Open={settings.EnableOpen}");
        using var quit = new EventWaitHandle(false, EventResetMode.AutoReset, QuitEventName);
        using var show = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
        int di = Array.IndexOf(args, "--demo");
        var app = new TrayApp(settings, di >= 0 && di + 1 < args.Length ? args[di + 1] : null);
        var ui = SynchronizationContext.Current;
        ThreadPool.RegisterWaitForSingleObject(quit, (_, _) => ui?.Post(_ => app.ExitThread(), null), null, -1, true);
        ThreadPool.RegisterWaitForSingleObject(show, (_, _) => ui?.Post(_ => app.OpenStudio(), null), null, -1, false);
        Application.Run(app);
    }
}
