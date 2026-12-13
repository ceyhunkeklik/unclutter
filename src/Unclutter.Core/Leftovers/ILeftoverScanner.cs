using Unclutter.Core.Apps;

namespace Unclutter.Core.Leftovers;

/// <summary>
/// Finds files, folders, shortcuts and registry keys an app left behind. Only reads; never changes anything.
/// </summary>
public interface ILeftoverScanner
{
    /// <summary>Finds what <paramref name="app"/> left behind, never touching what belongs to <paramref name="installedApps"/>.</summary>
    IReadOnlyList<LeftoverItem> Scan(InstalledApp app, IReadOnlyList<InstalledApp> installedApps, CancellationToken cancellationToken);
}
