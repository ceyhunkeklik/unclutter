namespace Unclutter.Core.Apps;

/// <summary>
/// Lists the applications installed on the machine.
/// </summary>
public interface IAppInventory
{
    /// <summary>Reads the installed applications. Entries are deduplicated; protected ones are included and flagged.</summary>
    IReadOnlyList<InstalledApp> GetInstalledApps();
}
