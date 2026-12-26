using System.Drawing.Drawing2D;
using ShadeWM.Config;
using ShadeWM.Graphics;
using ShadeWM.Windowing;

namespace ShadeWM.Tray;

/// <summary>Icona nell'area di notifica e menu. Tiene insieme tutte le parti e le chiude in ordine.</summary>
internal sealed class TrayApp : ApplicationContext
{
    private readonly Settings _settings;
    private readonly AnimationEngine _engine;
    private readonly TransitionDirector _director;
    private readonly WindowWatcher _watcher;
    private readonly PredictiveHook _predictive;
    private readonly NotifyIcon _icon;
    private readonly Icon _iconImage;
    private SettingsForm? _studioForm;

    public TrayApp(Settings settings, string? demo = null)
    {
        _settings = settings;
        if (_settings.ReplaceSystemAnimations) SystemIntegration.SuppressSystemMinimizeAnimation();

        _engine = new AnimationEngine();
        _director = new TransitionDirector(_settings, _engine);
        _watcher = new WindowWatcher(_director);
        _predictive = new PredictiveHook(_settings, _director);

        _iconImage = Branding.LoadIcon(SystemInformation.SmallIconSize.Width);
        _icon = new NotifyIcon
        {
            Icon = _iconImage,
            Text = "ShadeWM",
            Visible = true,
            ContextMenuStrip = BuildMenu(),
        };
        _icon.DoubleClick += (_, _) => OpenStudio();
        if (_settings.IsFirstRun && demo == null)
        {
            Welcome();
            OpenStudio();
        }

        // --demo close|open|minimize: prova da riga di comando, poi esce (serve a verificare l effetto senza toccare il menu)
        if (demo != null)
        {
            var kind = demo switch { "open" => TransitionKind.Open, "minimize" => TransitionKind.Minimize, _ => TransitionKind.Close };
            var run = new System.Windows.Forms.Timer { Interval = 1500 };
            run.Tick += (_, _) => { run.Stop(); _director.PlayTest(kind); };
            var quit = new System.Windows.Forms.Timer { Interval = 5000 };
            quit.Tick += (_, _) => ExitThread();
            run.Start(); quit.Start();
        }
    }

    /// <summary>A tray app has no window: on the first run say where it is.</summary>
    private void Welcome()
    {
        _settings.Save();
        _icon.ShowBalloonTip(6000, "ShadeWM",
            Loc.T("ShadeWM stays near the clock, sometimes under the ^ arrow.",
                  "ShadeWM resta vicino all'orologio, a volte sotto la freccia ^."), ToolTipIcon.Info);
    }

    public ContextMenuStrip BuildMenu()
    {
        var menu = new ContextMenuStrip();

        var studio = new ToolStripMenuItem(Loc.T("Settings...", "Impostazioni...")) { Font = new Font(SystemFonts.MenuFont ?? Control.DefaultFont, FontStyle.Bold) };
        studio.Click += (_, _) => OpenStudio();
        menu.Items.Add(studio);
        menu.Items.Add(new ToolStripSeparator());

        menu.Items.Add(Toggle(Loc.T("Close", "Chiusura"), () => _settings.EnableClose, v => _settings.EnableClose = v));
        menu.Items.Add(Toggle(Loc.T("Minimize", "Minimizzazione"), () => _settings.EnableMinimize, v => _settings.EnableMinimize = v));
        menu.Items.Add(Toggle(Loc.T("Open", "Apertura"), () => _settings.EnableOpen, v => _settings.EnableOpen = v));
        menu.Items.Add(Toggle(Loc.T("Reveal on window switch", "Scopri finestra al cambio focus"), () => _settings.EnableSwitchReveal, v => _settings.EnableSwitchReveal = v));
        menu.Items.Add(new ToolStripSeparator());

        menu.Items.Add(Choice(Loc.T("Color palette", "Palette colori"), ColorPalettes.All.Where(p => p.Id != "Custom").Select(p => (p.Label, p.Id)).ToArray(),
            () => _settings.PaletteId, v => _settings.ApplyPalette(v)));
        menu.Items.Add(Choice(Loc.T("Accessibility", "Accessibilità"), new (string, AccessibilityMode)[]
            {
                (Loc.T("Normal", "Normale"), AccessibilityMode.Normal),
                (Loc.T("High contrast", "Alto contrasto"), AccessibilityMode.HighContrast),
                (Loc.T("Color blind safe (Okabe-Ito)", "Daltonismo (Okabe-Ito)"), AccessibilityMode.ColorBlindSafe),
                (Loc.T("Reduced motion", "Movimento ridotto"), AccessibilityMode.ReducedMotion),
            },
            () => _settings.Accessibility, v => _settings.Accessibility = v));
        menu.Items.Add(new ToolStripSeparator());

        menu.Items.Add(Choice(Loc.T("Transition theme", "Tema transizioni"), ColorPalettes.Effects.Select(e => (ColorPalettes.EffectLabel(e), e)).ToArray(),
            () => _settings.ActiveTheme(), v => _settings.ApplyTheme(v)));
        menu.Items.Add(new ToolStripSeparator());

        var duration = new ToolStripMenuItem(Loc.T("Duration", "Durata"));
        foreach (var (label, ms) in new[] { (Loc.T("Fast (450 ms)", "Veloce (450 ms)"), 450), (Loc.T("Normal (700 ms)", "Normale (700 ms)"), 700), (Loc.T("Slow (1100 ms)", "Lenta (1100 ms)"), 1100) })
        {
            var item = new ToolStripMenuItem(label) { Checked = _settings.DurationMs == ms };
            item.Click += (_, _) =>
            {
                _settings.DurationMs = ms;
                _settings.Save();
                foreach (ToolStripMenuItem o in duration.DropDownItems) o.Checked = ReferenceEquals(o, item);
            };
            duration.DropDownItems.Add(item);
        }
        menu.Items.Add(duration);

        menu.Items.Add(new ToolStripSeparator());

        menu.Items.Add(Toggle(Loc.T("Replace Windows animation", "Sostituisci animazione Windows"), () => _settings.ReplaceSystemAnimations, v =>
        {
            _settings.ReplaceSystemAnimations = v;
            if (v) SystemIntegration.SuppressSystemMinimizeAnimation(); else SystemIntegration.RestoreSystemMinimizeAnimation();
        }));

        var autostart = new ToolStripMenuItem(Loc.T("Start with Windows", "Avvia con Windows")) { Checked = SystemIntegration.IsAutostart(), CheckOnClick = true };
        autostart.CheckedChanged += (_, _) => SystemIntegration.SetAutostart(autostart.Checked);
        menu.Items.Add(autostart);

        var folder = new ToolStripMenuItem(Loc.T("Open settings and log folder", "Apri cartella impostazioni e log"));
        folder.Click += (_, _) =>
        {
            Directory.CreateDirectory(Settings.Directory);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Settings.Directory) { UseShellExecute = true });
        };
        menu.Items.Add(folder);

        var about = new ToolStripMenuItem($"ShadeWM {Branding.Version} - GitHub");
        about.Click += (_, _) => Branding.OpenUrl(Branding.ProductUrl);
        menu.Items.Add(about);

        menu.Items.Add(new ToolStripSeparator());
        var exit = new ToolStripMenuItem(Loc.T("Exit", "Esci"));
        exit.Click += (_, _) => ExitThread();
        menu.Items.Add(exit);
        return menu;
    }

    /// <summary>Sottomenu a scelta singola: la voce attiva ha la spunta, il valore si salva subito.</summary>
    private ToolStripMenuItem Choice<T>(string title, (string Label, T Value)[] options, Func<T> get, Action<T> set)
    {
        var root = new ToolStripMenuItem(title);
        var cmp = EqualityComparer<T>.Default;
        foreach (var (label, value) in options)
        {
            var item = new ToolStripMenuItem(label) { Checked = IsSame(get(), value) };
            item.Click += (_, _) =>
            {
                set(value);
                _settings.Save();
                foreach (ToolStripMenuItem o in root.DropDownItems) o.Checked = ReferenceEquals(o, item);
            };
            root.DropDownItems.Add(item);
        }
        return root;

        bool IsSame(T a, T b) => a is string sa && b is string sb
            ? string.Equals(sa, sb, StringComparison.OrdinalIgnoreCase)
            : cmp.Equals(a, b);
    }

    private ToolStripMenuItem Toggle(string text, Func<bool> get, Action<bool> set)
    {
        var item = new ToolStripMenuItem(text) { Checked = get(), CheckOnClick = true };
        item.CheckedChanged += (_, _) => { set(item.Checked); _settings.Save(); };
        return item;
    }

    public void OpenStudio()
    {
        if (_studioForm is { IsDisposed: false })
        {
            if (_studioForm.WindowState == FormWindowState.Minimized) _studioForm.WindowState = FormWindowState.Normal;
            _studioForm.Activate();
            return;
        }
        _studioForm = new SettingsForm(_settings, Test, () => _icon.ContextMenuStrip = BuildMenu());
        _studioForm.Show();
    }

    private void Test(TransitionKind kind)
    {
        // dopo il clic sul menu il primo piano torna alla finestra di prima solo dopo un istante
        var t = new System.Windows.Forms.Timer { Interval = 400 };
        t.Tick += (_, _) =>
        {
            t.Stop(); t.Dispose();
            if (!_director.PlayTest(kind))
                _icon.ShowBalloonTip(2000, "ShadeWM", Loc.T("No suitable window in the foreground.", "Nessuna finestra adatta in primo piano."), ToolTipIcon.Info);
        };
        t.Start();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _icon.Visible = false;
            _icon.Dispose();
            _predictive.Dispose();
            _watcher.Dispose();
            _director.Dispose();
            _engine.Dispose();
            if (_settings.ReplaceSystemAnimations) SystemIntegration.RestoreSystemMinimizeAnimation();
            _iconImage.Dispose();
        }
        base.Dispose(disposing);
    }
}
