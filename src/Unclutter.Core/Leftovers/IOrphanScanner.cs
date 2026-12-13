using Unclutter.Core.Apps;

namespace Unclutter.Core.Leftovers;

/// <summary>
/// Looks for what apps that are no longer installed left behind: items that no installed app uses. Only reads;
/// never changes anything. Everything it finds has low or medium confidence, so nothing is selected for removal
/// by default.
/// </summary>
public interface IOrphanScanner
{
    IReadOnlyList<LeftoverItem> Scan(IReadOnlyList<InstalledApp> installedApps, CancellationToken cancellationToken);
}
