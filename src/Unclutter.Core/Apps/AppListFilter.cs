namespace Unclutter.Core.Apps;

/// <summary>
/// Searches and sorts the app list shown to the user.
/// </summary>
public static class AppListFilter
{
    /// <summary>
    /// Returns the apps that match <paramref name="search"/> (by name or publisher), in the given order.
    /// Protected apps are left out unless <paramref name="includeProtected"/> is true. When
    /// <paramref name="kind"/> is set, only apps of that kind are kept.
    /// Size and install date sort largest and newest first; apps without a value go last.
    /// </summary>
    public static IReadOnlyList<InstalledApp> Apply(
        IEnumerable<InstalledApp> apps,
        string? search,
        AppSortOrder sortOrder,
        bool includeProtected,
        AppKind? kind = null)
    {
        var term = search?.Trim();

        var matches = apps.Where(app =>
            (includeProtected || !app.IsProtected) &&
            (kind is null || app.Kind == kind) &&
            (string.IsNullOrEmpty(term) ||
             app.DisplayName.Contains(term, StringComparison.CurrentCultureIgnoreCase) ||
             (app.Publisher?.Contains(term, StringComparison.CurrentCultureIgnoreCase) ?? false)));

        var byName = StringComparer.CurrentCultureIgnoreCase;

        var sorted = sortOrder switch
        {
            AppSortOrder.Size => matches
                .OrderBy(app => app.EstimatedSizeBytes is null)
                .ThenByDescending(app => app.EstimatedSizeBytes)
                .ThenBy(app => app.DisplayName, byName),
            AppSortOrder.InstallDate => matches
                .OrderBy(app => app.InstallDate is null)
                .ThenByDescending(app => app.InstallDate)
                .ThenBy(app => app.DisplayName, byName),
            _ => matches.OrderBy(app => app.DisplayName, byName),
        };

        return sorted.ToList();
    }
}
