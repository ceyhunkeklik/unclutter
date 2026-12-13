namespace Unclutter.Core.Apps;

/// <summary>
/// An installed application: a desktop app from the Windows uninstall list, or an app package.
/// </summary>
public sealed record InstalledApp
{
    /// <summary>Stable identifier made of the registry location and the uninstall key name.</summary>
    public required string Id { get; init; }

    /// <summary>Name of the uninstall key, for example a product code or the app's own key name.</summary>
    public required string KeyName { get; init; }

    public required string DisplayName { get; init; }

    public string? Publisher { get; init; }

    public string? Version { get; init; }

    /// <summary>Install folder without surrounding quotes or a trailing separator.</summary>
    public string? InstallLocation { get; init; }

    public DateOnly? InstallDate { get; init; }

    /// <summary>Size reported by the installer, in bytes.</summary>
    public long? EstimatedSizeBytes { get; init; }

    /// <summary>Path of the file that holds the app's icon, without quotes or icon index.</summary>
    public string? IconPath { get; init; }

    public string? UninstallString { get; init; }

    public string? QuietUninstallString { get; init; }

    /// <summary>Windows Installer product code, for MSI-based apps.</summary>
    public string? ProductCode { get; init; }

    public bool IsMsi => ProductCode is not null;

    /// <summary>True when the entry comes from the 64-bit registry view.</summary>
    public bool Is64Bit { get; init; }

    public AppScope Scope { get; init; }

    public AppKind Kind { get; init; }

    /// <summary>For app packages: the package full name, used to remove it.</summary>
    public string? PackageFullName { get; init; }

    /// <summary>For app packages: the package family name, which names its data folder.</summary>
    public string? PackageFamilyName { get; init; }

    public bool IsSystemComponent { get; init; }

    /// <summary>True for system components, runtimes and drivers, which Unclutter never removes.</summary>
    public bool IsProtected { get; init; }
}
