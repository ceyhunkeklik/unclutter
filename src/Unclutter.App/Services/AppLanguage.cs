using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using Microsoft.Windows.Globalization;
using Unclutter.Core.Localization;

namespace Unclutter.App.Services;

/// <summary>
/// Sets the language of the UI once at startup. The language cannot change while the app runs, so a new choice
/// in Settings takes effect after a restart.
/// </summary>
public static class AppLanguage
{
    /// <summary>The language the UI uses in this run.</summary>
    public static string Current { get; private set; } = AppLanguages.Fallback;

    /// <summary>The language that was picked in Settings when the app started, or empty when it follows Windows.</summary>
    public static string Chosen { get; private set; } = string.Empty;

    /// <summary>The layout direction of the UI language: right to left for Arabic and Hebrew.</summary>
    public static FlowDirection FlowDirection =>
        CultureInfo.CurrentUICulture.TextInfo.IsRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

    /// <param name="chosen">The language picked in Settings, or empty to follow Windows.</param>
    public static void Apply(string chosen)
    {
        Chosen = chosen;
        Current = chosen.Length > 0 ? chosen : AppLanguages.Match(CultureInfo.CurrentUICulture.Name);
        ApplicationLanguages.PrimaryLanguageOverride = Current;

        // WinUI's own text (such as the On and Off of toggle switches) comes from its .mui files, which follow the
        // process's preferred UI languages rather than the override above.
        // WinUI names its Chinese files zh-CN and zh-TW.
        var languages = Current switch
        {
            "zh-Hans" => "zh-Hans\0zh-CN",
            "zh-Hant" => "zh-Hant\0zh-TW",
            _ => Current,
        };
        if (!SetProcessPreferredUILanguages(MuiLanguageName, languages + "\0\0", out _))
        {
            Debug.WriteLine($"SetProcessPreferredUILanguages failed: {Marshal.GetLastWin32Error()}");
        }

        var culture = CultureInfo.GetCultureInfo(Current);
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.CurrentUICulture = culture;

        // Dates and numbers follow the Windows regional format, unless the user picked a language in Settings.
        if (chosen.Length > 0)
        {
            CultureInfo.DefaultThreadCurrentCulture = culture;
            CultureInfo.CurrentCulture = culture;
        }
    }

    private const uint MuiLanguageName = 0x8;

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetProcessPreferredUILanguages(uint flags, string languages, out uint count);

    /// <summary>The name of a language in that language, such as "Deutsch" or "日本語".</summary>
    public static string NativeName(string tag)
    {
        var culture = CultureInfo.GetCultureInfo(tag);
        if (!culture.IsNeutralCulture && tag != "pt-BR")
        {
            culture = culture.Parent;
        }

        var name = culture.NativeName;
        return name.Length == 0 ? tag : culture.TextInfo.ToUpper(name[0]) + name[1..];
    }
}
