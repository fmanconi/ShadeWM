using System.Numerics;
using System.Text.Json;

namespace ShadeWM.Config;

/// <summary>Impostazioni salvate in %APPDATA%\ShadeWM\settings.json.</summary>
internal sealed class Settings
{
    /// <summary>True when no settings file exists yet.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsFirstRun => !File.Exists(FilePath);

    public bool EnableClose { get; set; } = true;
    public bool EnableMinimize { get; set; } = true;
    // Spento di default: senza DLL injection l'apertura fa sempre un lampo di 1 frame prima di EVENT_OBJECT_SHOW. Resta attivabile da menu/Studio.
    public bool EnableOpen { get; set; } = false;
    public bool EnableSwitchReveal { get; set; } = true;

    /// <summary>Durata dell'effetto in millisecondi.</summary>
    public int DurationMs { get; set; } = 700;

    /// <summary>Effetto in chiusura completa ("Hexagon", "Pixelate", "Iris", "Glitch").</summary>
    public string CloseEffect { get; set; } = "Hexagon";

    /// <summary>Effetto in minimizzazione.</summary>
    public string MinimizeEffect { get; set; } = "Hexagon";

    /// <summary>Effetto in apertura.</summary>
    public string OpenEffect { get; set; } = "Hexagon";

    /// <summary>Effetto al cambio finestra (scoperta neutra).</summary>
    public string SwitchEffect { get; set; } = "Hexagon";

    public string ActiveTheme()
        => string.Equals(OpenEffect, MinimizeEffect, StringComparison.OrdinalIgnoreCase)
           && string.Equals(MinimizeEffect, CloseEffect, StringComparison.OrdinalIgnoreCase)
           && string.Equals(CloseEffect, SwitchEffect, StringComparison.OrdinalIgnoreCase)
            ? CloseEffect : "Mixed";

    public void ApplyTheme(string effect)
    {
        OpenEffect = effect;
        MinimizeEffect = effect;
        CloseEffect = effect;
        SwitchEffect = effect;
    }

    /// <summary>Preset palette attivo ("Standard", "OrbitaB", "Monochrome", "Cyberpunk", "WarmAmber", "Custom").</summary>
    public string PaletteId { get; set; } = "Standard";

    /// <summary>Modalità accessibilità (Normal, HighContrast, ColorBlindSafe, ReducedMotion).</summary>
    public AccessibilityMode Accessibility { get; set; } = AccessibilityMode.Normal;

    public void ApplyPalette(string id)
    {
        var p = ColorPalettes.Find(id);
        PaletteId = p.Id;
        if (p.Id != "Custom")
        {
            OpenGlowColorHex = p.OpenHex;
            GlowColorHex = p.MinimizeHex;
            CloseGlowColorHex = p.CloseHex;
        }
    }

    public int EffectiveDurationMs()
        => Accessibility == AccessibilityMode.ReducedMotion ? Math.Min(DurationMs, 220) : DurationMs;

    public float EffectiveWaveMix()
        => Accessibility == AccessibilityMode.ReducedMotion ? 0f : Math.Clamp(WaveMix, 0f, 1f);

    public string EffectFor(Graphics.TransitionKind kind) => kind switch
    {
        Graphics.TransitionKind.Close => CloseEffect,
        Graphics.TransitionKind.Minimize => MinimizeEffect,
        _ => OpenEffect,
    };

    /// <summary>Colore esagoni in minimizzazione, #RRGGBB (default blu).</summary>
    public string GlowColorHex { get; set; } = "#3898FF";

    /// <summary>Colore esagoni in apertura, #RRGGBB (default verde sito Orbita B).</summary>
    public string OpenGlowColorHex { get; set; } = "#8FD0B0";

    /// <summary>Colore esagoni in chiusura completa, #RRGGBB (default rosso cremisi).</summary>
    public string CloseGlowColorHex { get; set; } = "#E03A4E";

    /// <summary>Quanti esagoni in verticale: meno = tessere più grandi.</summary>
    public float HexScale { get; set; } = 14f;

    /// <summary>0 = le tessere cadono in ordine casuale, 0.62 = onda che parte dal punto di clic.</summary>
    public float WaveMix { get; set; } = 1.0f;

    public static readonly Vector3 DefaultGlow = new(0x8F / 255f, 0xD0 / 255f, 0xB0 / 255f);

    /// <summary>GlowColorHex come RGB 0..1; se il testo non è un colore valido torna il verde menta di default.</summary>
    public Vector3 GlowColor() => ParseHexColor(GlowColorHex);

    public Vector3 GlowColorFor(Graphics.TransitionKind kind)
    {
        if (Accessibility == AccessibilityMode.ColorBlindSafe)
        {
            return ParseHexColor(kind switch
            {
                Graphics.TransitionKind.Close => "#D55E00", // Okabe-Ito Vermilion
                Graphics.TransitionKind.Open => "#009E73",  // Okabe-Ito Bluish-Green
                _ => "#56B4E9",                             // Okabe-Ito Sky Blue
            });
        }
        if (Accessibility == AccessibilityMode.HighContrast)
        {
            return ParseHexColor(kind switch
            {
                Graphics.TransitionKind.Close => "#FF4D6D",
                Graphics.TransitionKind.Open => "#4ADE80",
                _ => "#60A5FA",
            });
        }
        return ParseHexColor(kind switch
        {
            Graphics.TransitionKind.Close => CloseGlowColorHex,
            Graphics.TransitionKind.Open => OpenGlowColorHex,
            _ => GlowColorHex,
        });
    }

    public static Vector3 ParseHexColor(string? hex)
    {
        try
        {
            var s = (hex ?? "").Trim().TrimStart('#');
            if (s.Length == 6 && int.TryParse(s, System.Globalization.NumberStyles.HexNumber,
                    System.Globalization.CultureInfo.InvariantCulture, out int rgb))
                return new Vector3(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f);
        }
        catch { /* si ricade sul default */ }
        return DefaultGlow;
    }

    /// <summary>Disattiva l'animazione di minimizzazione di Windows finché l'app è in esecuzione.</summary>
    public bool ReplaceSystemAnimations { get; set; } = true;

    /// <summary>Ogni quanto si rifà la foto della finestra in primo piano (serve per la chiusura).</summary>
    public int SnapshotIntervalMs { get; set; } = 400;

    /// <summary>Attesa prima di fotografare una finestra appena aperta, perché abbia il tempo di disegnarsi.</summary>
    public int OpenCaptureDelayMs { get; set; } = 35;

    public List<string> ExcludedProcesses { get; set; } = new()
    {
        "SearchHost", "StartMenuExperienceHost", "ShellExperienceHost", "LockApp",
        "TextInputHost", "ScreenClippingHost", "PickerHost", "SnippingTool", "MATLABWindow",
    };

    public static string Directory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ShadeWM");
    public static string FilePath => Path.Combine(Directory, "settings.json");

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static Settings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var s = JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new Settings();
                s.MigrateEffects();
                return s;
            }
        }
        catch (Exception ex) { Log.Error("Impostazioni illeggibili, uso i valori di default", ex); }
        return new Settings();
    }

    /// <summary>Effetti che non esistono più: "Burn" (Carta che brucia) è stato sostituito da "Glitch" il 14/12/2026.</summary>
    private void MigrateEffects()
    {
        static string Fix(string e) => string.Equals(e, "Burn", StringComparison.OrdinalIgnoreCase) ? "Glitch" : e;
        string c = Fix(CloseEffect), m = Fix(MinimizeEffect), o = Fix(OpenEffect);
        if (c == CloseEffect && m == MinimizeEffect && o == OpenEffect) return;
        CloseEffect = c; MinimizeEffect = m; OpenEffect = o;
        Log.Info("Impostazioni: effetto Burn sostituito con Glitch");
        Save();
    }

    public void Save()
    {
        try
        {
            System.IO.Directory.CreateDirectory(Directory);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Json));
        }
        catch (Exception ex) { Log.Error("Impossibile salvare le impostazioni", ex); }
    }
}
