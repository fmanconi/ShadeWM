namespace ShadeWM.Config;

internal enum AccessibilityMode
{
    Normal,
    HighContrast,
    ColorBlindSafe,
    ReducedMotion,
}

internal sealed record ColorPalette(
    string Id,
    string Label,
    string OpenHex,
    string MinimizeHex,
    string CloseHex);

internal static class ColorPalettes
{
    public static readonly ColorPalette[] All =
    {
        new("Standard",   Loc.T("Standard (Green / Blue / Red)", "Standard (Verde / Blu / Rosso)"),       "#8FD0B0", "#3898FF", "#E03A4E"),
        new("OrbitaB",    Loc.T("Orbita B (Forest green & Mint)", "Orbita B (Verde foresta & Menta)"),     "#8FD0B0", "#699E85", "#D3E07A"),
        new("Monochrome", Loc.T("Monochrome (Neutral grey)", "Monocromatico (Grigio neutro)"),        "#94A3B8", "#64748B", "#475569"),
        new("Cyberpunk",  Loc.T("Cyberpunk (Cyan / Purple / Magenta)", "Cyberpunk (Ciano / Viola / Magenta)"),  "#2EDBFF", "#AD6BFF", "#FF387A"),
        new("WarmAmber",  Loc.T("Amber & Terracotta", "Ambra & Terracotta"),                   "#F59E0B", "#FB923C", "#DC2626"),
        new("Custom",     Loc.T("Custom", "Personalizzata"),                       "#8FD0B0", "#3898FF", "#E03A4E"),
    };

    public static readonly string[] Effects = { "Hexagon", "Pixelate", "Iris", "Glitch" };

    public static string EffectLabel(string id) => id switch
    {
        "Hexagon"  => Loc.T("Hexagons", "Esagoni"),
        "Pixelate" => Loc.T("Pixelate (Mosaic)", "Pixelate (Mosaico)"),
        "Iris"     => Loc.T("Iris (Radial)", "Iride (Radiale)"),
        "Glitch"   => "Glitch",
        _          => id,
    };

    public static ColorPalette Find(string id)
        => All.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase)) ?? All[0];
}
