using System.Text.RegularExpressions;
using Unclutter.Core.Abstractions;
using Unclutter.Core.Apps;
using Unclutter.Core.Leftovers;
using Unclutter.Engine.Apps;
using Unclutter.Engine.Paths;

namespace Unclutter.Engine.Leftovers;

/// <summary>
/// Finds what apps that are no longer installed left behind: shortcuts whose target is gone, empty folders and
/// registry keys, Program Files folders without programs that no app uses, uninstall entries whose uninstaller and
/// folder are gone, and the data of app packages that are no longer installed. It only reads.
/// </summary>
/// <remarks>
/// Everything is offered with low or medium confidence, so nothing starts selected. The same rules as for an
/// uninstalled app's leftovers are never broken: shared and system folders are never offered; nothing that holds,
/// or lies inside, an installed app's folders is offered; nothing named after an installed app or its publisher is
/// offered.
/// </remarks>
public sealed partial class OrphanScanner(
    IFileSystem fileSystem,
    IRegistry registry,
    IShortcutResolver shortcuts,
    IPackageManager packages,
    ScanLocations locations) : IOrphanScanner
{
    /// <summary>How deep a Program Files folder is searched for programs.</summary>
    private const int MaxProgramSearchDepth = 12;

    /// <summary>Files that make a folder hold programs, which are never offered without an owner.</summary>
    private static readonly string[] ProgramExtensions = [".exe", ".dll", ".sys", ".msi", ".ocx", ".com", ".scr", ".cpl", ".nupkg"];

    /// <summary>Folder and key names that belong to Windows or are shared, by their start.</summary>
    private static readonly string[] ReservedPrefixes =
    [
        "Microsoft", "Windows", "Internet Explorer", "Reference Assemblies", "MSBuild", "Uninstall Information",
        "ModifiableWindowsApps", "Package Cache", "Packages", "PowerShell", "dotnet", "regid.", "USOShared",
        "USOPrivate", "Temp", "Startup", "Accessibility", "Accessories", "Administrative Tools", "Maintenance",
        "System Tools", "Classes", "Policies", "WOW6432Node", "Clients", "RegisteredApplications", "ODBC",
        "Common", "NuGet", "ssh", "PeerDist",
    ];

    private static readonly (RegistryRoot Root, RegistryBitness Bitness)[] RegistryViews =
    [
        (RegistryRoot.LocalMachine, RegistryBitness.Bit64),
        (RegistryRoot.LocalMachine, RegistryBitness.Bit32),
        (RegistryRoot.CurrentUser, RegistryBitness.Bit64),
    ];

    public IReadOnlyList<LeftoverItem> Scan(IReadOnlyList<InstalledApp> installedApps, CancellationToken cancellationToken)
    {
        var owners = new Owners(installedApps);
        var found = new List<LeftoverItem>();

        foreach (var root in locations.DataFolders)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var isProgramFolder = locations.ProgramFolders.Any(folder => PathUtil.AreSame(folder, root));
            foreach (var folder in fileSystem.GetDirectories(root))
            {
                if (!owners.IsFree(folder))
                {
                    continue;
                }

                if (fileSystem.IsEmptyFolder(folder))
                {
                    found.Add(Folder(folder, isProgramFolder ? LeftoverConfidence.Medium : LeftoverConfidence.Low, LeftoverReason.EmptyFolder));
                }
                else if (isProgramFolder && !HoldsPrograms(folder, depth: 0, cancellationToken))
                {
                    found.Add(Folder(folder, LeftoverConfidence.Medium, LeftoverReason.NoOwner));
                }
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        ScanShortcuts(owners, found, cancellationToken);

        cancellationToken.ThrowIfCancellationRequested();
        ScanRegistry(owners, found);
        ScanUninstallEntries(installedApps, found);

        cancellationToken.ThrowIfCancellationRequested();
        ScanPackageData(owners, found);

        return [.. found
            .DistinctBy(item => item.Path, StringComparer.OrdinalIgnoreCase)
            .Select(item => item.Kind == LeftoverKind.Folder ? item with { SizeBytes = FolderSize(item.Path) } : item)
            .OrderBy(item => item.Kind)
            .ThenBy(item => item.Path, StringComparer.OrdinalIgnoreCase)];
    }

    private void ScanShortcuts(Owners owners, List<LeftoverItem> found, CancellationToken cancellationToken)
    {
        foreach (var startMenu in locations.StartMenus)
        {
            ScanStartMenuFolder(owners, startMenu, isRoot: true, found, cancellationToken);
        }

        foreach (var desktop in locations.Desktops)
        {
            foreach (var shortcut in Shortcuts(desktop))
            {
                CheckShortcut(shortcut, found);
            }
        }
    }

    private void ScanStartMenuFolder(Owners owners, string folder, bool isRoot, List<LeftoverItem> found, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!isRoot && owners.IsFree(folder) && fileSystem.IsEmptyFolder(folder))
        {
            found.Add(Folder(folder, LeftoverConfidence.Medium, LeftoverReason.EmptyFolder));
            return;
        }

        foreach (var shortcut in Shortcuts(folder))
        {
            CheckShortcut(shortcut, found);
        }

        foreach (var child in fileSystem.GetDirectories(folder))
        {
            if (!IsReserved(Path.GetFileName(child)))
            {
                ScanStartMenuFolder(owners, child, isRoot: false, found, cancellationToken);
            }
        }
    }

    private IEnumerable<string> Shortcuts(string folder) =>
        fileSystem.GetFiles(folder).Where(file => file.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// A shortcut whose target is gone. Targets on network shares, on drives that are not there now, and targets
    /// that cannot be read for sure are left alone.
    /// </summary>
    private void CheckShortcut(string shortcut, List<LeftoverItem> found)
    {
        if (shortcuts.Resolve(shortcut)?.TargetPath is not { Length: > 0 } target)
        {
            return;
        }

        target = Environment.ExpandEnvironmentVariables(target);
        if (target.Contains('%') || !Path.IsPathFullyQualified(target) || target.StartsWith(@"\\", StringComparison.Ordinal))
        {
            return;
        }

        var root = Path.GetPathRoot(target);
        if (root is null || !fileSystem.DirectoryExists(root) || fileSystem.FileExists(target) || fileSystem.DirectoryExists(target))
        {
            return;
        }

        found.Add(new LeftoverItem(LeftoverKind.Shortcut, shortcut, LeftoverConfidence.Medium, LeftoverReason.MissingTarget)
        {
            SizeBytes = fileSystem.GetFileSize(shortcut),
        });
    }

    /// <summary>Empty keys directly under Software that no installed app uses.</summary>
    private void ScanRegistry(Owners owners, List<LeftoverItem> found)
    {
        foreach (var (root, bitness) in RegistryViews)
        {
            using var software = registry.OpenKey(root, bitness, "Software");
            if (software is null)
            {
                continue;
            }

            foreach (var name in software.GetSubKeyNames())
            {
                if (IsReserved(name) || owners.Owns(name))
                {
                    continue;
                }

                using var key = software.OpenSubKey(name);
                if (key is not null && key.GetSubKeyNames().Count == 0 && key.GetValueNames().Count == 0)
                {
                    found.Add(RegistryItem(new RegistryLocation(root, bitness, $@"Software\{name}"), LeftoverConfidence.Low, LeftoverReason.EmptyKey));
                }
            }
        }
    }

    /// <summary>
    /// Uninstall entries of desktop apps whose uninstaller is gone from a drive that is there, and whose install
    /// folder is gone too. Windows Installer entries and protected apps are left alone.
    /// </summary>
    private void ScanUninstallEntries(IReadOnlyList<InstalledApp> installedApps, List<LeftoverItem> found)
    {
        foreach (var app in installedApps)
        {
            if (app.Kind != AppKind.Desktop || app.IsProtected || app.ProductCode is not null ||
                PathUtil.GetProgramPath(app.UninstallString) is not { } uninstaller ||
                !Path.IsPathFullyQualified(uninstaller) || uninstaller.StartsWith(@"\\", StringComparison.Ordinal) ||
                Path.GetPathRoot(uninstaller) is not { } root || !fileSystem.DirectoryExists(root) ||
                fileSystem.FileExists(uninstaller) ||
                (PathUtil.Normalize(app.InstallLocation) is { } location && fileSystem.DirectoryExists(location)))
            {
                continue;
            }

            var location2 = new RegistryLocation(
                app.Scope == AppScope.Machine ? RegistryRoot.LocalMachine : RegistryRoot.CurrentUser,
                app.Is64Bit ? RegistryBitness.Bit64 : RegistryBitness.Bit32,
                $@"{RegistryAppInventory.UninstallKeyPath}\{app.KeyName}");
            found.Add(RegistryItem(location2, LeftoverConfidence.Medium, LeftoverReason.BrokenUninstallEntry));
        }
    }

    /// <summary>Data folders of app packages that are no longer installed for the current user.</summary>
    private void ScanPackageData(Owners owners, List<LeftoverItem> found)
    {
        if (locations.PackageData is not { } packageData)
        {
            return;
        }

        var installed = packages.GetPackages()
            .Select(package => package.FamilyName)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var folder in fileSystem.GetDirectories(packageData))
        {
            var name = Path.GetFileName(folder);
            if (FamilyName().IsMatch(name) && !installed.Contains(name) && !IsReserved(name) && owners.IsSafe(folder))
            {
                found.Add(Folder(folder, LeftoverConfidence.Low, LeftoverReason.OrphanedPackageData));
            }
        }
    }

    private bool HoldsPrograms(string folder, int depth, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // Too deep to be sure: treat it as holding programs, so it is not offered.
        if (depth > MaxProgramSearchDepth)
        {
            return true;
        }

        return fileSystem.GetFiles(folder).Any(file => ProgramExtensions.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase)) ||
            fileSystem.GetDirectories(folder).Any(child => HoldsPrograms(child, depth + 1, cancellationToken));
    }

    private long FolderSize(string folder) =>
        fileSystem.GetFiles(folder).Sum(fileSystem.GetFileSize) +
        fileSystem.GetDirectories(folder).Sum(FolderSize);

    private static LeftoverItem Folder(string path, LeftoverConfidence confidence, LeftoverReason reason) =>
        new(LeftoverKind.Folder, path, confidence, reason);

    private static LeftoverItem RegistryItem(RegistryLocation location, LeftoverConfidence confidence, LeftoverReason reason) =>
        new(LeftoverKind.RegistryKey, location.ToString(), confidence, reason) { RegistryKey = location };

    private static bool IsReserved(string name) =>
        ReservedPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));

    /// <summary>A package family name: the package name, an underscore and the 13-character publisher ID.</summary>
    [GeneratedRegex(@"^[A-Za-z0-9.\-]+_[a-z0-9]{13}$")]
    private static partial Regex FamilyName();

    /// <summary>The names and folders of the installed apps, which orphans must never touch.</summary>
    private sealed class Owners(IReadOnlyList<InstalledApp> installedApps)
    {
        private readonly List<string> _names =
        [
            .. installedApps
                .SelectMany(app => AppNames.For(app.DisplayName, app.Publisher, InstallFolderName(app))
                    .Append(AppNames.NormalizedPublisher(app.Publisher) ?? string.Empty)
                    .Append(AppNames.Normalize(app.Publisher ?? string.Empty)))
                .Where(name => name.Length >= 3)
                .Distinct(),
        ];

        private readonly List<string> _folders = [.. installedApps.SelectMany(AppFolders.KnownFolders)];

        /// <summary>True when a name could belong to an installed app or publisher: either name starts with the other.</summary>
        public bool Owns(string name)
        {
            var normalized = AppNames.Normalize(name);
            return normalized.Length < 3 || _names.Any(owner =>
                owner.StartsWith(normalized, StringComparison.Ordinal) || normalized.StartsWith(owner, StringComparison.Ordinal));
        }

        /// <summary>False for shared folders and for anything that holds or lies inside an installed app's folders.</summary>
        public bool IsSafe(string path) =>
            !SharedFolders.IsShared(path) &&
            !_folders.Any(folder => PathUtil.IsSameOrUnder(path, folder) || PathUtil.IsSameOrUnder(folder, path));

        /// <summary>A folder that is safe, not reserved and not named after an installed app or publisher.</summary>
        public bool IsFree(string path) =>
            !IsReserved(Path.GetFileName(path)) && !Owns(Path.GetFileName(path)) && IsSafe(path);

        private static string? InstallFolderName(InstalledApp app) =>
            PathUtil.Normalize(app.InstallLocation) is { } location && !SharedFolders.IsShared(location) ? Path.GetFileName(location) : null;
    }
}
