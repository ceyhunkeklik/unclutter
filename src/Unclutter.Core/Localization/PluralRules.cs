using System.Globalization;

namespace Unclutter.Core.Localization;

/// <summary>The plural forms a language can use for a count, named as in the Unicode CLDR plural rules.</summary>
public enum PluralCategory
{
    One,
    Two,
    Few,
    Many,
    Other,
}

/// <summary>
/// Picks the plural form of a count for the languages the app is translated into, following the CLDR rules
/// for whole numbers. Languages that are not listed use the English rule.
/// </summary>
public static class PluralRules
{
    public static PluralCategory Select(CultureInfo culture, long count)
    {
        ArgumentNullException.ThrowIfNull(culture);
        var n = Math.Abs(count);

        return Language(culture) switch
        {
            // No plural forms.
            "ja" or "zh" or "ko" or "vi" or "th" or "id" => PluralCategory.Other,

            // 0 and 1 take the singular.
            "fr" or "pt" or "hi" => n is 0 or 1 ? PluralCategory.One : PluralCategory.Other,

            "ru" or "uk" => (n % 10, n % 100) switch
            {
                (1, not 11) => PluralCategory.One,
                (>= 2 and <= 4, < 12 or > 14) => PluralCategory.Few,
                _ => PluralCategory.Many,
            },

            "pl" => n == 1 ? PluralCategory.One : (n % 10, n % 100) switch
            {
                (>= 2 and <= 4, < 12 or > 14) => PluralCategory.Few,
                _ => PluralCategory.Many,
            },

            "cs" => n switch
            {
                1 => PluralCategory.One,
                >= 2 and <= 4 => PluralCategory.Few,
                _ => PluralCategory.Other,
            },

            "ro" => n == 1 ? PluralCategory.One : n == 0 || n % 100 is >= 2 and <= 19 ? PluralCategory.Few : PluralCategory.Other,

            "he" => n switch
            {
                1 => PluralCategory.One,
                2 => PluralCategory.Two,
                _ => PluralCategory.Other,
            },

            // Zero takes the form for the rest ("Other"), which has no number word of its own.
            "ar" => n == 0 ? PluralCategory.Other : n switch
            {
                1 => PluralCategory.One,
                2 => PluralCategory.Two,
                _ => (n % 100) switch
                {
                    >= 3 and <= 10 => PluralCategory.Few,
                    >= 11 => PluralCategory.Many,
                    _ => PluralCategory.Other,
                },
            },

            // English, German, Spanish, Italian, Turkish, Dutch and the rest.
            _ => n == 1 ? PluralCategory.One : PluralCategory.Other,
        };
    }

    private static string Language(CultureInfo culture)
    {
        while (!culture.IsNeutralCulture && culture.Parent != CultureInfo.InvariantCulture)
        {
            culture = culture.Parent;
        }

        return culture.TwoLetterISOLanguageName;
    }
}
