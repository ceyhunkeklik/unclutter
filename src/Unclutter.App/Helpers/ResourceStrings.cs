using System.Globalization;
using Microsoft.Windows.ApplicationModel.Resources;
using Unclutter.Core.Localization;

namespace Unclutter.App.Helpers;

/// <summary>
/// Reads UI text from <c>Strings/&lt;culture&gt;/Resources.resw</c>.
/// </summary>
public static class ResourceStrings
{
    private static readonly ResourceLoader Loader = new();

    public static string Get(string key) => Loader.GetString(key);

    /// <summary>Formats the text of <paramref name="key"/> with the current culture.</summary>
    public static string Format(string key, params object[] args) =>
        string.Format(CultureInfo.CurrentCulture, Get(key), args);

    /// <summary>
    /// Formats the plural form of <paramref name="key"/> that fits <paramref name="count"/> in the UI language:
    /// <c>key_One</c>, <c>key_Few</c>, <c>key_Many</c> or <c>key_Other</c>, falling back to <c>key_Other</c>.
    /// The count is <c>{0}</c>; <paramref name="args"/> follow as <c>{1}</c>, <c>{2}</c> and so on.
    /// </summary>
    public static string Plural(string key, long count, params object[] args)
    {
        var category = PluralRules.Select(CultureInfo.CurrentUICulture, count);
        var text = TryGet($"{key}_{category}") ?? Get($"{key}_{PluralCategory.Other}");
        return string.Format(CultureInfo.CurrentCulture, text, [count, .. args]);
    }

    private static string? TryGet(string key)
    {
        try
        {
            var text = Loader.GetString(key);
            return string.IsNullOrEmpty(text) ? null : text;
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or ArgumentException)
        {
            return null;
        }
    }
}
