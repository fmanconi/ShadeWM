using ShadeWM.Config;
using ShadeWM.Graphics;

namespace ShadeWM.Tray;

/// <summary>Finestra di personalizzazione "Studio" in tema scuro: transizioni, palette colori e accessibilità.</summary>
internal sealed class SettingsForm : Form
{
    private readonly Settings _settings;
    private readonly Action<TransitionKind> _onTest;
    private readonly Action _onChanged;

    private CheckBox _chkOpen = null!, _chkMin = null!, _chkClose = null!, _chkSwitch = null!;
    private ComboBox _cbTheme = null!, _cbOpen = null!, _cbMin = null!, _cbClose = null!, _cbSwitch = null!;
    private ComboBox _cbPalette = null!, _cbAccess = null!;
    private Button _colOpen = null!, _colMin = null!, _colClose = null!;
    private TrackBar _trkScale = null!, _trkDuration = null!;
    private Label _lblScale = null!, _lblDuration = null!;
    private CheckBox _chkWave = null!, _chkSuppressMin = null!, _chkAutostart = null!;
    private bool _loading;

    private static readonly Color Bg = Color.FromArgb(17, 22, 34);
    private static readonly Color Card = Color.FromArgb(26, 34, 51);
    private static readonly Color Border = Color.FromArgb(46, 58, 84);
    private static readonly Color TextMain = Color.FromArgb(236, 241, 248);
    private static readonly Color TextMuted = Color.FromArgb(156, 170, 192);
    private static readonly Color Accent = Color.FromArgb(143, 208, 176);

    public SettingsForm(Settings settings, Action<TransitionKind> onTest, Action onChanged)
    {
        _settings = settings;
        _onTest = onTest;
        _onChanged = onChanged;

        Text = Loc.T("ShadeWM — Settings", "ShadeWM — Impostazioni");
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        Icon = Branding.LoadIcon(32);
        BackColor = Bg;
        ForeColor = TextMain;
        Font = new Font("Segoe UI", 9.5f);

        SuspendLayout();
        BuildLayout();
        // the layout is written in 96 DPI pixels: let WinForms scale it
        AutoScaleDimensions = new SizeF(96f, 96f);
        AutoScaleMode = AutoScaleMode.Dpi;
        ResumeLayout(false);
        LoadFromSettings();
        // the tray menu may have changed something while the window was in the background
        Activated += (_, _) => LoadFromSettings();
    }

    private void BuildLayout()
    {
        int y = 16;

        var title = new Label
        {
            Text = "ShadeWM",
            Font = new Font("Segoe UI Semibold", 14f),
            ForeColor = Accent,
            Location = new Point(70, y),
            AutoSize = true,
        };
        var logo = new PictureBox
        {
            Image = Branding.LoadIcon(64).ToBitmap(),
            SizeMode = PictureBoxSizeMode.Zoom,
            Location = new Point(20, y + 4),
            Size = new Size(42, 42),
        };
        Controls.Add(logo);
        var sub = new Label
        {
            Text = Loc.T("GPU window transitions", "Transizioni GPU per le finestre"),
            ForeColor = TextMuted,
            Location = new Point(72, y + 28),
            AutoSize = true,
        };
        Controls.Add(title);
        Controls.Add(sub);
        y += 60;

        // ---- Card 1: Transizioni per evento ----
        var cardTrans = MakeCard(Loc.T("Transitions by event", "Transizioni per evento"), 20, y, 520, 200);
        Controls.Add(cardTrans);
        cardTrans.Controls.Add(MakeLabel(Loc.T("Theme:", "Tema:"), 14, 38));
        _cbTheme = MakeCombo(195, 34, 220);
        foreach (var e in ColorPalettes.Effects) _cbTheme.Items.Add(new Item(e, ColorPalettes.EffectLabel(e)));
        _cbTheme.Items.Add(new Item("Mixed", Loc.T("Mixed (custom)", "Misto (personalizzato)")));
        _cbTheme.SelectedIndexChanged += (_, _) =>
        {
            if (_loading || _cbTheme.SelectedItem is not Item it || it.Id == "Mixed") return;
            _settings.ApplyTheme(it.Id);
            _settings.Save();
            LoadFromSettings();
            _onChanged();
        };
        cardTrans.Controls.Add(_cbTheme);
        (_chkOpen, _cbOpen)     = AddEventRow(cardTrans, 66,  Loc.T("Window open", "Apertura finestra"),       () => _onTest(TransitionKind.Open));
        (_chkMin, _cbMin)       = AddEventRow(cardTrans, 98,  Loc.T("Minimize", "Minimizzazione"),          () => _onTest(TransitionKind.Minimize));
        (_chkClose, _cbClose)   = AddEventRow(cardTrans, 130, Loc.T("Close", "Chiusura completa"),       () => _onTest(TransitionKind.Close));
        (_chkSwitch, _cbSwitch) = AddEventRow(cardTrans, 162, Loc.T("Window switch", "Cambio finestra"), null);
        y += 212;

        // ---- Card 2: Palette & Accessibilità ----
        var cardColor = MakeCard(Loc.T("Palette & Accessibility", "Palette & Accessibilità"), 20, y, 520, 142);
        Controls.Add(cardColor);

        cardColor.Controls.Add(MakeLabel(Loc.T("Color palette:", "Palette colori:"), 14, 38));
        _cbPalette = MakeCombo(155, 34, 230);
        foreach (var p in ColorPalettes.All) _cbPalette.Items.Add(new Item(p.Id, p.Label));
        _cbPalette.SelectedIndexChanged += (_, _) =>
        {
            if (_loading || _cbPalette.SelectedItem is not Item it) return;
            _settings.ApplyPalette(it.Id);
            _settings.Save();
            RefreshColorButtons();
            _onChanged();
        };
        cardColor.Controls.Add(_cbPalette);

        _colOpen  = MakeColorBtn(400, 34, Loc.T("O", "A"), v => { _settings.OpenGlowColorHex = v; SetCustomPalette(); });
        _colMin   = MakeColorBtn(436, 34, "M", v => { _settings.GlowColorHex = v; SetCustomPalette(); });
        _colClose = MakeColorBtn(472, 34, "C", v => { _settings.CloseGlowColorHex = v; SetCustomPalette(); });
        var tt = new ToolTip();
        tt.SetToolTip(_colOpen, Loc.T("Open color", "Colore Apertura"));
        tt.SetToolTip(_colMin, Loc.T("Minimize color", "Colore Minimizzazione"));
        tt.SetToolTip(_colClose, Loc.T("Close color", "Colore Chiusura"));
        cardColor.Controls.AddRange(new Control[] { _colOpen, _colMin, _colClose });

        cardColor.Controls.Add(MakeLabel(Loc.T("Accessibility:", "Accessibilità:"), 14, 76));
        _cbAccess = MakeCombo(155, 72, 348);
        _cbAccess.Items.Add(new Item(nameof(AccessibilityMode.Normal), Loc.T("Normal", "Normale")));
        _cbAccess.Items.Add(new Item(nameof(AccessibilityMode.HighContrast), Loc.T("High contrast (stronger colors)", "Alto contrasto (colori più forti)")));
        _cbAccess.Items.Add(new Item(nameof(AccessibilityMode.ColorBlindSafe), Loc.T("Color blind safe (Okabe-Ito palette)", "Daltonismo (palette Okabe-Ito sicura)")));
        _cbAccess.Items.Add(new Item(nameof(AccessibilityMode.ReducedMotion), Loc.T("Reduced motion (max 220 ms, no wave)", "Movimento ridotto (max 220 ms, niente onda)")));
        _cbAccess.SelectedIndexChanged += (_, _) =>
        {
            if (_loading || _cbAccess.SelectedItem is not Item it) return;
            if (Enum.TryParse<AccessibilityMode>(it.Id, out var mode))
            {
                _settings.Accessibility = mode;
                _settings.Save();
                _onChanged();
            }
        };
        cardColor.Controls.Add(_cbAccess);

        var accNote = new Label
        {
            Text = Loc.T("O / M / C: pick the color for Open, Minimize and Close.", "A / M / C: scegli il colore di Apertura, Minimizzazione e Chiusura."),
            ForeColor = TextMuted,
            Font = new Font("Segoe UI", 8.25f),
            Location = new Point(14, 110),
            AutoSize = true,
        };
        cardColor.Controls.Add(accNote);
        y += 154;

        // ---- Card 3: Geometria & Sistema ----
        var cardGeo = MakeCard(Loc.T("Size & System", "Dimensioni & Sistema"), 20, y, 520, 118);
        Controls.Add(cardGeo);

        cardGeo.Controls.Add(MakeLabel(Loc.T("Cell size:", "Celle:"), 14, 34));
        _trkScale = new TrackBar { Minimum = 6, Maximum = 30, TickFrequency = 4, Location = new Point(110, 28), Size = new Size(140, 32), BackColor = Card };
        _lblScale = new Label { Location = new Point(252, 34), Size = new Size(34, 20), ForeColor = Accent };
        _trkScale.ValueChanged += (_, _) =>
        {
            _lblScale.Text = _trkScale.Value.ToString();
            if (_loading) return;
            _settings.HexScale = _trkScale.Value;
            _settings.Save();
        };
        cardGeo.Controls.AddRange(new Control[] { _trkScale, _lblScale });

        cardGeo.Controls.Add(MakeLabel(Loc.T("Duration:", "Durata:"), 295, 34));
        _trkDuration = new TrackBar { Minimum = 200, Maximum = 1200, SmallChange = 50, LargeChange = 100, TickFrequency = 200, Location = new Point(350, 28), Size = new Size(115, 32), BackColor = Card };
        _lblDuration = new Label { Location = new Point(468, 34), Size = new Size(46, 20), ForeColor = Accent };
        _trkDuration.ValueChanged += (_, _) =>
        {
            _lblDuration.Text = $"{_trkDuration.Value} ms";
            if (_loading) return;
            _settings.DurationMs = _trkDuration.Value;
            _settings.Save();
            _onChanged();
        };
        cardGeo.Controls.AddRange(new Control[] { _trkDuration, _lblDuration });

        _chkWave = MakeCheck(Loc.T("Directional wave", "Onda direzionale"), 14, 78, v => { _settings.WaveMix = v ? 1.0f : 0f; _settings.Save(); });
        _chkSuppressMin = MakeCheck(Loc.T("Replace Windows animation", "Sostituisci animazione Windows"), 136, 78, v =>
        {
            _settings.ReplaceSystemAnimations = v;
            if (v) SystemIntegration.SuppressSystemMinimizeAnimation(); else SystemIntegration.RestoreSystemMinimizeAnimation();
            _settings.Save();
            _onChanged();
        });
        _chkAutostart = MakeCheck(Loc.T("Start with Windows", "Avvia con Windows"), 362, 78, v => { SystemIntegration.SetAutostart(v); _onChanged(); });
        cardGeo.Controls.AddRange(new Control[] { _chkWave, _chkSuppressMin, _chkAutostart });
        y += 130;

        // ---- Footer buttons ----
        var btnReset = new Button
        {
            Text = Loc.T("Restore defaults", "Ripristina predefiniti"),
            Location = new Point(20, y),
            Size = new Size(140, 32),
            FlatStyle = FlatStyle.Flat,
            BackColor = Card,
            ForeColor = TextMuted,
        };
        btnReset.FlatAppearance.BorderColor = Border;
        btnReset.Click += (_, _) =>
        {
            _settings.EnableOpen = false; _settings.EnableMinimize = true; _settings.EnableClose = true; _settings.EnableSwitchReveal = true;
            _settings.OpenEffect = "Hexagon"; _settings.MinimizeEffect = "Hexagon"; _settings.CloseEffect = "Hexagon"; _settings.SwitchEffect = "Hexagon";
            _settings.ApplyPalette("Standard");
            _settings.Accessibility = AccessibilityMode.Normal;
            _settings.HexScale = 14f;
            _settings.DurationMs = 700;
            _settings.WaveMix = 1.0f;
            _settings.Save();
            LoadFromSettings();
            _onChanged();
        };

        var btnClose = new Button
        {
            Text = Loc.T("Done", "Chiudi"),
            Location = new Point(430, y),
            Size = new Size(110, 32),
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(37, 82, 67),
            ForeColor = TextMain,
        };
        btnClose.FlatAppearance.BorderColor = Accent;
        btnClose.Click += (_, _) => Close();
        var link = new LinkLabel
        {
            Text = $"v{Branding.Version} · GitHub",
            LinkColor = TextMuted,
            ActiveLinkColor = Accent,
            LinkBehavior = LinkBehavior.HoverUnderline,
            TextAlign = ContentAlignment.MiddleCenter,
            Location = new Point(180, y),
            Size = new Size(230, 32),
        };
        link.LinkClicked += (_, _) => Branding.OpenUrl(Branding.ProductUrl);
        Controls.AddRange(new Control[] { btnReset, link, btnClose });
        ClientSize = new Size(560, y + 48);
    }

    private (CheckBox, ComboBox) AddEventRow(Panel parent, int y, string label, Action? onTest)
    {
        var chk = new CheckBox { Text = label, Location = new Point(14, y + 2), Size = new Size(175, 24), ForeColor = TextMain };
        var cb = MakeCombo(195, y, 220);
        foreach (var e in ColorPalettes.Effects) cb.Items.Add(new Item(e, ColorPalettes.EffectLabel(e)));

        chk.CheckedChanged += (_, _) => { if (!_loading) SaveEventSettings(); };
        cb.SelectedIndexChanged += (_, _) => { if (!_loading) SaveEventSettings(); };
        parent.Controls.Add(chk);
        parent.Controls.Add(cb);

        if (onTest != null)
        {
            var btn = new Button
            {
                Text = Loc.T("Preview", "Anteprima"),
                Location = new Point(428, y - 1),
                Size = new Size(76, 25),
                FlatStyle = FlatStyle.Flat,
                BackColor = Bg,
                ForeColor = Accent,
                Font = new Font("Segoe UI", 8.5f),
            };
            btn.FlatAppearance.BorderColor = Border;
            btn.Click += (_, _) =>
            {
                WindowState = FormWindowState.Minimized;
                var t = new System.Windows.Forms.Timer { Interval = 320 };
                t.Tick += (_, _) => { t.Stop(); t.Dispose(); onTest(); };
                t.Start();
                // bring the window back once the effect is over
                var back = new System.Windows.Forms.Timer { Interval = 800 + _settings.EffectiveDurationMs() };
                back.Tick += (_, _) => { back.Stop(); back.Dispose(); if (!IsDisposed) WindowState = FormWindowState.Normal; };
                back.Start();
            };
            parent.Controls.Add(btn);
        }
        return (chk, cb);
    }

    private void SaveEventSettings()
    {
        _settings.EnableOpen = _chkOpen.Checked;
        _settings.EnableMinimize = _chkMin.Checked;
        _settings.EnableClose = _chkClose.Checked;
        _settings.EnableSwitchReveal = _chkSwitch.Checked;
        if (_cbOpen.SelectedItem is Item o) _settings.OpenEffect = o.Id;
        if (_cbMin.SelectedItem is Item m) _settings.MinimizeEffect = m.Id;
        if (_cbClose.SelectedItem is Item c) _settings.CloseEffect = c.Id;
        if (_cbSwitch.SelectedItem is Item s) _settings.SwitchEffect = s.Id;
        _loading = true;
        SelectCombo(_cbTheme, _settings.ActiveTheme());
        _loading = false;
        _settings.Save();
        _onChanged();
    }

    private void SetCustomPalette()
    {
        _settings.PaletteId = "Custom";
        SelectCombo(_cbPalette, "Custom");
        _settings.Save();
        RefreshColorButtons();
        _onChanged();
    }

    private void LoadFromSettings()
    {
        _loading = true;
        _chkOpen.Checked = _settings.EnableOpen;
        _chkMin.Checked = _settings.EnableMinimize;
        _chkClose.Checked = _settings.EnableClose;
        _chkSwitch.Checked = _settings.EnableSwitchReveal;

        SelectCombo(_cbTheme, _settings.ActiveTheme());
        SelectCombo(_cbOpen, _settings.OpenEffect);
        SelectCombo(_cbMin, _settings.MinimizeEffect);
        SelectCombo(_cbClose, _settings.CloseEffect);
        SelectCombo(_cbSwitch, _settings.SwitchEffect);
        SelectCombo(_cbPalette, _settings.PaletteId);
        SelectCombo(_cbAccess, _settings.Accessibility.ToString());

        _trkScale.Value = Math.Clamp((int)Math.Round(_settings.HexScale), 6, 30);
        _lblScale.Text = _trkScale.Value.ToString();
        _trkDuration.Value = Math.Clamp(_settings.DurationMs, 200, 1200);
        _lblDuration.Text = $"{_trkDuration.Value} ms";

        _chkWave.Checked = _settings.WaveMix > 0f;
        _chkSuppressMin.Checked = _settings.ReplaceSystemAnimations;
        _chkAutostart.Checked = SystemIntegration.IsAutostart();
        RefreshColorButtons();
        _loading = false;
    }

    private void RefreshColorButtons()
    {
        _colOpen.BackColor = FromHex(_settings.OpenGlowColorHex);
        _colMin.BackColor = FromHex(_settings.GlowColorHex);
        _colClose.BackColor = FromHex(_settings.CloseGlowColorHex);
    }

    private static Color FromHex(string hex)
    {
        try { return ColorTranslator.FromHtml(hex); }
        catch { return Accent; }
    }

    private static Panel MakeCard(string title, int x, int y, int w, int h)
    {
        var p = new Panel { Location = new Point(x, y), Size = new Size(w, h), BackColor = Card };
        p.Paint += (_, e) =>
        {
            using var pen = new Pen(Border);
            e.Graphics.DrawRectangle(pen, 0, 0, p.Width - 1, p.Height - 1);
        };
        p.Controls.Add(new Label
        {
            Text = title,
            UseMnemonic = false,
            Font = new Font("Segoe UI Semibold", 9.5f),
            ForeColor = Accent,
            Location = new Point(12, 8),
            AutoSize = true,
        });
        return p;
    }

    private static Label MakeLabel(string text, int x, int y)
        => new() { Text = text, Location = new Point(x, y), AutoSize = true, ForeColor = TextMuted };

    private static ComboBox MakeCombo(int x, int y, int w)
        => new()
        {
            Location = new Point(x, y),
            Size = new Size(w, 24),
            DropDownStyle = ComboBoxStyle.DropDownList,
            FlatStyle = FlatStyle.Flat,
            BackColor = Bg,
            ForeColor = TextMain,
        };

    private CheckBox MakeCheck(string text, int x, int y, Action<bool> onToggle)
    {
        var chk = new CheckBox { Text = text, Location = new Point(x, y), AutoSize = true, ForeColor = TextMain };
        chk.CheckedChanged += (_, _) => { if (!_loading) onToggle(chk.Checked); };
        return chk;
    }

    private Button MakeColorBtn(int x, int y, string label, Action<string> onPick)
    {
        var b = new Button
        {
            Text = label,
            Location = new Point(x, y),
            Size = new Size(30, 24),
            FlatStyle = FlatStyle.Flat,
            ForeColor = Color.White,
            Font = new Font("Segoe UI Semibold", 8f),
        };
        b.FlatAppearance.BorderColor = Border;
        b.Click += (_, _) =>
        {
            using var dlg = new ColorDialog { Color = b.BackColor, FullOpen = true };
            if (dlg.ShowDialog(this) == DialogResult.OK)
                onPick($"#{dlg.Color.R:X2}{dlg.Color.G:X2}{dlg.Color.B:X2}");
        };
        return b;
    }

    private static void SelectCombo(ComboBox cb, string id)
    {
        for (int i = 0; i < cb.Items.Count; i++)
            if (cb.Items[i] is Item it && string.Equals(it.Id, id, StringComparison.OrdinalIgnoreCase))
            { cb.SelectedIndex = i; return; }
        if (cb.Items.Count > 0) cb.SelectedIndex = 0;
    }

    private sealed record Item(string Id, string Label) { public override string ToString() => Label; }
}
