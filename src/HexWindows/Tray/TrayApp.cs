using System.Drawing.Drawing2D;
using HexWindows.Config;
using HexWindows.Graphics;
using HexWindows.Windowing;

namespace HexWindows.Tray;

/// <summary>Icona nell'area di notifica e menu. Tiene insieme tutte le parti e le chiude in ordine.</summary>
internal sealed class TrayApp : ApplicationContext
{
    private readonly Settings _settings;
    private readonly AnimationEngine _engine;
    private readonly TransitionDirector _director;
    private readonly WindowWatcher _watcher;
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

        _iconImage = MakeIcon();
        _icon = new NotifyIcon
        {
            Icon = _iconImage,
            Text = "HexWindows",
            Visible = true,
            ContextMenuStrip = BuildMenu(),
        };
        _icon.DoubleClick += (_, _) => Test(TransitionKind.Minimize);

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

    private ContextMenuStrip BuildMenu()
    {
        var menu = new ContextMenuStrip();

        var studio = new ToolStripMenuItem("Personalizza (Studio)...") { Font = new Font(SystemFonts.MenuFont ?? Control.DefaultFont, FontStyle.Bold) };
        studio.Click += (_, _) => OpenStudio();
        menu.Items.Add(studio);
        menu.Items.Add(new ToolStripSeparator());

        menu.Items.Add(Toggle("Chiusura", () => _settings.EnableClose, v => _settings.EnableClose = v));
        menu.Items.Add(Toggle("Minimizzazione", () => _settings.EnableMinimize, v => _settings.EnableMinimize = v));
        menu.Items.Add(Toggle("Apertura", () => _settings.EnableOpen, v => _settings.EnableOpen = v));
        menu.Items.Add(Toggle("Scopri finestra al cambio focus", () => _settings.EnableSwitchReveal, v => _settings.EnableSwitchReveal = v));
        menu.Items.Add(new ToolStripSeparator());

        menu.Items.Add(Choice("Palette colori", ColorPalettes.All.Where(p => p.Id != "Custom").Select(p => (p.Label, p.Id)).ToArray(),
            () => _settings.PaletteId, v => _settings.ApplyPalette(v)));
        menu.Items.Add(Choice("Accessibilità", new (string, AccessibilityMode)[]
            {
                ("Normale", AccessibilityMode.Normal),
                ("Alto contrasto", AccessibilityMode.HighContrast),
                ("Daltonismo (Okabe-Ito)", AccessibilityMode.ColorBlindSafe),
                ("Movimento ridotto", AccessibilityMode.ReducedMotion),
            },
            () => _settings.Accessibility, v => _settings.Accessibility = v));
        menu.Items.Add(new ToolStripSeparator());

        menu.Items.Add(Choice("Effetto chiusura", ColorPalettes.Effects.Select(e => (ColorPalettes.EffectLabel(e), e)).ToArray(),
            () => _settings.CloseEffect, v => _settings.CloseEffect = v));
        menu.Items.Add(Choice("Effetto minimizzazione", ColorPalettes.Effects.Select(e => (ColorPalettes.EffectLabel(e), e)).ToArray(),
            () => _settings.MinimizeEffect, v => _settings.MinimizeEffect = v));
        menu.Items.Add(new ToolStripSeparator());

        var duration = new ToolStripMenuItem("Durata");
        foreach (var (label, ms) in new[] { ("Veloce (450 ms)", 450), ("Normale (700 ms)", 700), ("Lenta (1100 ms)", 1100) })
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

        var testMin = new ToolStripMenuItem("Prova minimizzazione (Esagoni blu)");
        testMin.Click += (_, _) => Test(TransitionKind.Minimize);
        menu.Items.Add(testMin);
        var testClose = new ToolStripMenuItem("Prova chiusura (Esagoni rossi)");
        testClose.Click += (_, _) => Test(TransitionKind.Close);
        // il menu ruba il primo piano: si prova dopo un attimo, quando è tornato alla finestra di prima
        menu.Items.Add(testClose);
        menu.Items.Add(new ToolStripSeparator());

        menu.Items.Add(Toggle("Sostituisci l'animazione di minimizzazione di Windows", () => _settings.ReplaceSystemAnimations, v =>
        {
            _settings.ReplaceSystemAnimations = v;
            if (v) SystemIntegration.SuppressSystemMinimizeAnimation(); else SystemIntegration.RestoreSystemMinimizeAnimation();
        }));

        var autostart = new ToolStripMenuItem("Avvia con Windows") { Checked = SystemIntegration.IsAutostart(), CheckOnClick = true };
        autostart.CheckedChanged += (_, _) => SystemIntegration.SetAutostart(autostart.Checked);
        menu.Items.Add(autostart);

        var folder = new ToolStripMenuItem("Apri cartella impostazioni e log");
        folder.Click += (_, _) =>
        {
            Directory.CreateDirectory(Settings.Directory);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Settings.Directory) { UseShellExecute = true });
        };
        menu.Items.Add(folder);

        menu.Items.Add(new ToolStripSeparator());
        var exit = new ToolStripMenuItem("Esci");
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

    private void OpenStudio()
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
                _icon.ShowBalloonTip(2000, "HexWindows", "Nessuna finestra adatta in primo piano.", ToolTipIcon.Info);
        };
        t.Start();
    }

    /// <summary>Un esagono verde Orbita B con bordo lime: si disegna a codice, così non servono file di risorse.</summary>
    private static Icon MakeIcon()
    {
        using var bmp = new Bitmap(32, 32);
        using (var g = System.Drawing.Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            PointF[] Hex(float radius)
            {
                var pts = new PointF[6];
                for (int i = 0; i < 6; i++)
                {
                    double a = Math.PI / 3 * i + Math.PI / 6;
                    pts[i] = new PointF(16 + radius * (float)Math.Cos(a), 16 + radius * (float)Math.Sin(a));
                }
                return pts;
            }
            var outer = Hex(14.5f);
            // Orbita B: riempimento verde profondo, alone menta, bordo nitido lime
            using var bg = new SolidBrush(Color.FromArgb(255, 0x0E, 0x24, 0x21));
            g.FillPolygon(bg, outer);
            foreach (var (w, alpha) in new[] { (6f, 40), (4f, 80) })
            {
                using var halo = new Pen(Color.FromArgb(alpha, 0x8F, 0xD0, 0xB0), w) { LineJoin = LineJoin.Round };
                g.DrawPolygon(halo, Hex(12f));
            }
            using var edge = new Pen(Color.FromArgb(255, 0xD3, 0xE0, 0x7A), 2f) { LineJoin = LineJoin.Round };
            g.DrawPolygon(edge, Hex(12f));
            using var core = new SolidBrush(Color.FromArgb(255, 0x8F, 0xD0, 0xB0));
            g.FillPolygon(core, Hex(4.5f));
        }
        IntPtr h = bmp.GetHicon();
        try { return (Icon)Icon.FromHandle(h).Clone(); }
        finally { HexWindows.Native.NativeMethods.DestroyIcon(h); }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _icon.Visible = false;
            _icon.Dispose();
            _watcher.Dispose();
            _director.Dispose();
            _engine.Dispose();
            if (_settings.ReplaceSystemAnimations) SystemIntegration.RestoreSystemMinimizeAnimation();
            _iconImage.Dispose();
        }
        base.Dispose(disposing);
    }
}
