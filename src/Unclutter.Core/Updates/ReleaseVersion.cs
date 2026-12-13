namespace Unclutter.Core.Updates;

/// <summary>
/// Compares release versions like <c>1.2.3</c>, <c>v1.2.3</c> or <c>1.2.3-rc.1+build</c>.
/// </summary>
public static class ReleaseVersion
{
    /// <summary>
    /// Whether <paramref name="candidate"/> is newer than <paramref name="current"/>. A release is newer than its own
    /// pre-releases; a pre-release is never offered over the same numbers. Versions that cannot be read are not newer.
    /// </summary>
    public static bool IsNewer(string candidate, string current)
    {
        if (!TryParse(candidate, out var next, out var nextIsPreRelease) || !TryParse(current, out var now, out var nowIsPreRelease))
        {
            return false;
        }

        var order = next.CompareTo(now);
        return order > 0 || (order == 0 && nowIsPreRelease && !nextIsPreRelease);
    }

    /// <summary>The version without a leading <c>v</c> and without build metadata after <c>+</c>.</summary>
    public static string Clean(string version)
    {
        version = version.Trim().TrimStart('v', 'V');
        var plus = version.IndexOf('+', StringComparison.Ordinal);
        return plus < 0 ? version : version[..plus];
    }

    private static bool TryParse(string text, out Version version, out bool isPreRelease)
    {
        var clean = Clean(text);
        var dash = clean.IndexOf('-', StringComparison.Ordinal);
        isPreRelease = dash >= 0;
        if (Version.TryParse(dash < 0 ? clean : clean[..dash], out var parsed))
        {
            version = new Version(parsed.Major, parsed.Minor, Math.Max(parsed.Build, 0));
            return true;
        }

        version = new Version();
        return false;
    }
}
