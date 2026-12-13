namespace Unclutter.Core.Localization;

/// <summary>The languages the app is translated into.</summary>
public static class AppLanguages
{
    /// <summary>The language used when the Windows display language is not one of <see cref="Supported"/>.</summary>
    public const string Fallback = "en-US";

    public static IReadOnlyList<string> Supported { get; } =
        [
            "en-US", "tr-TR", "de-DE", "fr-FR", "es-ES", "pt-BR", "it-IT", "ru-RU", "ja-JP", "zh-Hans",
            "zh-Hant", "ko-KR", "ar-SA", "he-IL", "nl-NL", "pl-PL", "sv-SE", "cs-CZ", "uk-UA", "hu-HU",
            "ro-RO", "el-GR", "da-DK", "fi-FI", "nb-NO", "id-ID", "vi-VN", "th-TH", "hi-IN",
        ];

    /// <summary>
    /// The supported language closest to a Windows display language: the same tag, else the same language
    /// (German for de-AT), else <see cref="Fallback"/>. Chinese in Taiwan, Hong Kong and Macao, or in Traditional
    /// script, gets Traditional Chinese and the rest Simplified; Norwegian Nynorsk gets Bokmål.
    /// </summary>
    public static string Match(string? windowsLanguage)
    {
        var exact = Normalize(windowsLanguage);
        if (exact.Length > 0)
        {
            return exact;
        }

        var parts = windowsLanguage?.Split('-') ?? [];
        var language = parts.Length > 0 ? parts[0] : string.Empty;
        if (string.Equals(language, "zh", StringComparison.OrdinalIgnoreCase))
        {
            return parts.Any(part => part.ToUpperInvariant() is "HANT" or "TW" or "HK" or "MO") ? "zh-Hant" : "zh-Hans";
        }

        if (language.ToUpperInvariant() is "NO" or "NN")
        {
            return "nb-NO";
        }

        return Supported.FirstOrDefault(tag => string.Equals(tag.Split('-')[0], language, StringComparison.OrdinalIgnoreCase))
            ?? Fallback;
    }

    /// <summary>
    /// Returns the supported language tag that matches <paramref name="tag"/>, ignoring case, or an empty string
    /// (follow Windows) when it is blank or not supported.
    /// </summary>
    public static string Normalize(string? tag) =>
        Supported.FirstOrDefault(language => string.Equals(language, tag?.Trim(), StringComparison.OrdinalIgnoreCase))
        ?? string.Empty;
}
