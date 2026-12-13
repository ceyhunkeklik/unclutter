using System.Text.RegularExpressions;

namespace Unclutter.Engine.Leftovers;

/// <summary>
/// The names an app is known by on disk and in the registry, compared without case, spaces or punctuation.
/// </summary>
internal static partial class AppNames
{
    private const int MinimumLength = 3;

    private static readonly string[] ArchitectureWords = ["x64", "x86", "amd64", "arm64", "64-bit", "32-bit", "64bit", "32bit"];

    private static readonly string[] CompanySuffixes =
        ["inc", "inc.", "llc", "ltd", "ltd.", "limited", "corp", "corp.", "corporation", "gmbh", "co.", "co", "s.a.", "ag", "b.v."];

    /// <summary>Lowercase letters and digits only: "7-Zip 26.06" becomes "7zip2606".</summary>
    public static string Normalize(string name) =>
        new([.. name.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant)]);

    /// <summary>Normalized names of the app: its name without version or architecture, and without its publisher.</summary>
    public static IReadOnlyList<string> For(string displayName, string? publisher, string? installFolderName)
    {
        var names = new List<string>();
        var clean = CleanDisplayName(displayName);
        names.Add(Normalize(clean));

        if (CleanPublisher(publisher) is { } company &&
            clean.StartsWith(company + " ", StringComparison.OrdinalIgnoreCase))
        {
            names.Add(Normalize(clean[(company.Length + 1)..]));
        }

        if (installFolderName is not null)
        {
            names.Add(Normalize(installFolderName));
        }

        return [.. names.Where(name => name.Length >= MinimumLength).Distinct()];
    }

    /// <summary>The publisher without its legal suffix, normalized: "Contoso Ltd." becomes "contoso".</summary>
    public static string? NormalizedPublisher(string? publisher) =>
        CleanPublisher(publisher) is { } company && Normalize(company) is { Length: >= MinimumLength } normalized ? normalized : null;

    /// <summary>"7-Zip 26.06 (x64)" becomes "7-Zip"; "Tool v2 - en-us" becomes "Tool".</summary>
    internal static string CleanDisplayName(string displayName)
    {
        var name = Bracketed().Replace(displayName, " ");
        var dash = name.IndexOf(" - ", StringComparison.Ordinal);
        if (dash > 0)
        {
            name = name[..dash];
        }

        var words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
        while (words.Count > 1 && IsVersionOrArchitecture(words[^1]))
        {
            words.RemoveAt(words.Count - 1);
        }

        return string.Join(' ', words);
    }

    /// <summary>True for "Tool 2.1" or "Tool_v3" when the app is "Tool".</summary>
    public static bool IsVersionedName(string normalizedName, string normalizedAppName) =>
        normalizedName.Length > normalizedAppName.Length &&
        normalizedName.StartsWith(normalizedAppName, StringComparison.Ordinal) &&
        normalizedName[normalizedAppName.Length] is var next &&
        (char.IsDigit(next) ||
         next == 'v' && normalizedName.Length > normalizedAppName.Length + 1 && char.IsDigit(normalizedName[normalizedAppName.Length + 1]));

    private static string? CleanPublisher(string? publisher)
    {
        if (string.IsNullOrWhiteSpace(publisher))
        {
            return null;
        }

        var words = publisher.Replace(",", " ", StringComparison.Ordinal).Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
        while (words.Count > 1 && CompanySuffixes.Contains(words[^1], StringComparer.OrdinalIgnoreCase))
        {
            words.RemoveAt(words.Count - 1);
        }

        return string.Join(' ', words);
    }

    private static bool IsVersionOrArchitecture(string word) =>
        char.IsDigit(word[0]) ||
        word.Length > 1 && (word[0] is 'v' or 'V') && char.IsDigit(word[1]) ||
        ArchitectureWords.Contains(word, StringComparer.OrdinalIgnoreCase);

    [GeneratedRegex(@"\([^)]*\)|\[[^\]]*\]")]
    private static partial Regex Bracketed();
}
