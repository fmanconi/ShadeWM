using System.Runtime.InteropServices;

namespace ShadeWM.Config;

/// <summary>UI strings: English is the base, Italian is used when Windows is in Italian.</summary>
internal static class Loc
{
    // InvariantGlobalization is on, so CultureInfo cannot tell the UI language: ask Windows.
    [DllImport("kernel32.dll")]
    private static extern ushort GetUserDefaultUILanguage();

    private const int PrimaryLanguageMask = 0x3FF;
    private const int Italian = 0x10;

    /// <summary>Set by --lang, to check both languages on one machine.</summary>
    public static bool UseItalian { get; set; } = (GetUserDefaultUILanguage() & PrimaryLanguageMask) == Italian;

    public static string T(string english, string italian) => UseItalian ? italian : english;
}
