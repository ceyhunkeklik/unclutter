using Unclutter.Core.Apps;

namespace Unclutter.Engine.Apps;

/// <summary>Desktop apps from the registry followed by the current user's app packages.</summary>
public sealed class CombinedAppInventory(RegistryAppInventory desktopApps, PackageAppInventory packages) : IAppInventory
{
    public IReadOnlyList<InstalledApp> GetInstalledApps() =>
        [.. desktopApps.GetInstalledApps(), .. packages.GetInstalledApps()];
}
