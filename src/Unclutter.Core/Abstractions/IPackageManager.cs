namespace Unclutter.Core.Abstractions;

/// <summary>An MSIX app package installed for the current user.</summary>
public sealed record AppPackage
{
    /// <summary>The package full name, which includes version and architecture.</summary>
    public required string FullName { get; init; }

    /// <summary>The package family name, which stays the same across updates.</summary>
    public required string FamilyName { get; init; }

    public required string DisplayName { get; init; }

    public string? Publisher { get; init; }

    public string? Version { get; init; }

    public string? InstallLocation { get; init; }

    public DateOnly? InstalledDate { get; init; }

    /// <summary>The package's logo image.</summary>
    public string? LogoPath { get; init; }

    /// <summary>A framework package other apps depend on, such as a runtime library.</summary>
    public bool IsFramework { get; init; }

    /// <summary>A resource package that only adds languages or scales to another package.</summary>
    public bool IsResource { get; init; }

    /// <summary>Part of Windows: signed as a system package.</summary>
    public bool IsSystem { get; init; }

    /// <summary>
    /// The package's files live outside Windows' app package folder: an identity package that belongs to a desktop
    /// app (a "sparse" package), or an app registered from a folder during development.
    /// </summary>
    public bool IsExternal { get; init; }
}

/// <summary>What happened when a package was removed.</summary>
public sealed record PackageRemoval(bool Succeeded, string? Error = null);

/// <summary>Lists and removes the current user's app packages.</summary>
public interface IPackageManager
{
    IReadOnlyList<AppPackage> GetPackages();

    /// <summary>Removes the package and its data for the current user.</summary>
    Task<PackageRemoval> RemoveAsync(string fullName, CancellationToken cancellationToken);
}
