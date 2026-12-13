using Unclutter.Core;
using Unclutter.Core.Abstractions;
using Unclutter.Core.Apps;

namespace Unclutter.Engine.Apps;

/// <summary>
/// Lists the current user's app packages (Microsoft Store and other MSIX apps). Frameworks, system packages,
/// Microsoft's own packages and packages whose files live outside Windows' app folder (such as identity packages
/// of desktop apps, which go away with their app) are flagged as protected. Resource packages are left out,
/// because they only add languages or scales to another package.
/// </summary>
public sealed class PackageAppInventory(IPackageManager packages, UnclutterOptions options) : IAppInventory
{
    public const string IdPrefix = "package:";

    public IReadOnlyList<InstalledApp> GetInstalledApps() =>
        packages.GetPackages()
            .Where(package => !package.IsResource && !string.IsNullOrWhiteSpace(package.DisplayName))
            .GroupBy(package => package.FamilyName, StringComparer.OrdinalIgnoreCase)
            .Select(family => ToApp(family.First()))
            .ToList();

    private InstalledApp ToApp(AppPackage package)
    {
        var app = new InstalledApp
        {
            Id = IdPrefix + package.FamilyName,
            KeyName = package.FamilyName,
            DisplayName = package.DisplayName.Trim(),
            Publisher = package.Publisher,
            Version = package.Version,
            InstallLocation = package.InstallLocation,
            InstallDate = package.InstalledDate,
            IconPath = package.LogoPath,
            Scope = AppScope.User,
            Kind = AppKind.Package,
            PackageFullName = package.FullName,
            PackageFamilyName = package.FamilyName,
            IsSystemComponent = package.IsFramework || package.IsSystem,
        };

        return app with { IsProtected = package.IsExternal || AppProtection.IsProtected(app, options.ProtectedApps) };
    }
}
