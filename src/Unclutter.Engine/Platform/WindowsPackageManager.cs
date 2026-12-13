using System.Runtime.InteropServices;
using Unclutter.Core.Abstractions;
using Windows.ApplicationModel;
using Windows.Management.Deployment;

namespace Unclutter.Engine.Platform;

/// <summary>Reads and removes the current user's app packages through Windows' package manager.</summary>
public sealed class WindowsPackageManager : IPackageManager
{
    private readonly PackageManager _manager = new();

    public IReadOnlyList<AppPackage> GetPackages()
    {
        var result = new List<AppPackage>();

        // An empty user ID means the current user.
        foreach (var package in _manager.FindPackagesForUser(string.Empty))
        {
            if (Read(package) is { } read)
            {
                result.Add(read);
            }
        }

        return result;
    }

    public async Task<PackageRemoval> RemoveAsync(string fullName, CancellationToken cancellationToken)
    {
        try
        {
            var result = await _manager.RemovePackageAsync(fullName).AsTask(cancellationToken);
            return result.ExtendedErrorCode is null || result.ExtendedErrorCode.HResult == 0
                ? new PackageRemoval(true)
                : new PackageRemoval(false, $"{result.ErrorText} (0x{result.ExtendedErrorCode.HResult:X8})");
        }
        catch (COMException ex)
        {
            return new PackageRemoval(false, $"{ex.Message} (0x{ex.HResult:X8})");
        }
    }

    /// <summary>Reads what Unclutter needs from a package, or null when the package cannot be read.</summary>
    private static AppPackage? Read(Package package)
    {
        try
        {
            var id = package.Id;
            var version = id.Version;
            return new AppPackage
            {
                FullName = id.FullName,
                FamilyName = id.FamilyName,
                DisplayName = Try(() => package.DisplayName) is { Length: > 0 } name ? name : id.Name,
                Publisher = Try(() => package.PublisherDisplayName),
                Version = $"{version.Major}.{version.Minor}.{version.Build}.{version.Revision}",
                InstallLocation = Try(() => package.InstalledPath),
                InstalledDate = Try(() => (DateTimeOffset?)package.InstalledDate) is { } installed && installed.Year > 1601
                    ? DateOnly.FromDateTime(installed.LocalDateTime)
                    : null,
                LogoPath = Try(() => package.Logo) is { IsFile: true } logo ? logo.LocalPath : null,
                IsFramework = package.IsFramework,
                IsResource = package.IsResourcePackage,
                IsSystem = Try(() => (PackageSignatureKind?)package.SignatureKind) == PackageSignatureKind.System,
                IsExternal = Try(() => package.InstalledPath) is not { } path ||
                    !path.Contains(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase),
            };
        }
        catch (Exception ex) when (ex is COMException or ArgumentException or UnauthorizedAccessException)
        {
            // A package that is being installed or is broken; it is left out of the list.
            return null;
        }
    }

    private static T? Try<T>(Func<T> read)
    {
        try
        {
            return read();
        }
        catch (Exception ex) when (ex is COMException or ArgumentException or UnauthorizedAccessException or FileNotFoundException)
        {
            return default;
        }
    }
}
