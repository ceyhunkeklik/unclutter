using Unclutter.Core.Abstractions;
using Unclutter.Core.Apps;
using Unclutter.Core.Leftovers;
using Unclutter.Engine.Apps;
using Unclutter.Engine.Paths;

namespace Unclutter.Engine.Leftovers;

/// <summary>
/// Finds what an uninstalled app left behind in its install folder, AppData, ProgramData, Program Files,
/// the Start menu, the desktop and the Software and Uninstall registry keys. It only reads.
/// </summary>
/// <remarks>
/// Rules that are never broken: shared and system folders are never offered themselves; nothing that
/// holds, or lies inside, another installed app's folders is offered; nothing named after another
/// installed app is offered; a publisher folder is offered only when no other app from that publisher
/// is installed and it holds nothing else.
/// </remarks>
public sealed class LeftoverScanner(
    IFileSystem fileSystem,
    IRegistry registry,
    IShortcutResolver shortcuts,
    ScanLocations locations) : ILeftoverScanner
{
    private static readonly string[] SharedRegistryKeys =
        ["Microsoft", "Classes", "Policies", "WOW6432Node", "Clients", "RegisteredApplications", "ODBC", "Windows"];

    private static readonly (RegistryRoot Root, RegistryBitness Bitness)[] RegistryViews =
    [
        (RegistryRoot.LocalMachine, RegistryBitness.Bit64),
        (RegistryRoot.LocalMachine, RegistryBitness.Bit32),
        (RegistryRoot.CurrentUser, RegistryBitness.Bit64),
    ];

    public IReadOnlyList<LeftoverItem> Scan(InstalledApp app, IReadOnlyList<InstalledApp> installedApps, CancellationToken cancellationToken)
    {
        var context = new ScanContext(app, [.. installedApps.Where(other => other.Id != app.Id)]);
        var found = new List<LeftoverItem>();

        AddInstallFolder(context, found);
        AddPackageData(context, found);
        foreach (var root in locations.DataFolders)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ScanFolder(context, root, found);
        }

        cancellationToken.ThrowIfCancellationRequested();
        ScanShortcuts(context, found);

        cancellationToken.ThrowIfCancellationRequested();
        ScanRegistry(context, found);

        return Finish(found, cancellationToken);
    }

    private void AddInstallFolder(ScanContext context, List<LeftoverItem> found)
    {
        if (context.InstallFolder is { } folder && fileSystem.DirectoryExists(folder) && context.IsSafe(folder))
        {
            found.Add(new LeftoverItem(LeftoverKind.Folder, folder, LeftoverConfidence.High, LeftoverReason.InstallFolder));
        }
    }

    /// <summary>The data folder Windows keeps for an app package, when removing the package left it behind.</summary>
    private void AddPackageData(ScanContext context, List<LeftoverItem> found)
    {
        if (context.App.Kind != AppKind.Package ||
            locations.PackageData is not { } packages ||
            context.App.PackageFamilyName is not { Length: > 0 } family ||
            family.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            return;
        }

        var folder = Path.Combine(packages, family);
        if (fileSystem.DirectoryExists(folder) && context.IsSafe(folder))
        {
            found.Add(new LeftoverItem(LeftoverKind.Folder, folder, LeftoverConfidence.High, LeftoverReason.PackageData));
        }
    }

    private void ScanFolder(ScanContext context, string root, List<LeftoverItem> found)
    {
        foreach (var folder in fileSystem.GetDirectories(root))
        {
            var name = Path.GetFileName(folder);
            if (context.Match(name) is { } match)
            {
                AddIfSafe(context, found, new LeftoverItem(LeftoverKind.Folder, folder, match.Confidence, match.Reason));
            }
            else if (context.IsPublisher(name))
            {
                var children = fileSystem.GetDirectories(folder).ToList();
                var matched = children
                    .Select(child => (Path: child, Match: context.Match(Path.GetFileName(child))))
                    .Where(child => child.Match is not null)
                    .ToList();

                foreach (var (path, match2) in matched)
                {
                    AddIfSafe(context, found, new LeftoverItem(LeftoverKind.Folder, path, match2!.Confidence, match2.Reason));
                }

                if (matched.Count > 0 && matched.Count == children.Count && !fileSystem.GetFiles(folder).Any() &&
                    context.PublisherFolderAllowed)
                {
                    AddIfSafe(context, found, new LeftoverItem(LeftoverKind.Folder, folder, LeftoverConfidence.Medium, LeftoverReason.PublisherFolder));
                }
            }
        }
    }

    private void ScanShortcuts(ScanContext context, List<LeftoverItem> found)
    {
        foreach (var startMenu in locations.StartMenus)
        {
            foreach (var folder in fileSystem.GetDirectories(startMenu))
            {
                if (context.Match(Path.GetFileName(folder)) is { } match)
                {
                    AddIfSafe(context, found, new LeftoverItem(LeftoverKind.Folder, folder, match.Confidence, match.Reason));
                }
            }

            foreach (var shortcut in ShortcutsUnder(startMenu, recursive: true))
            {
                CheckShortcut(context, shortcut, found);
            }
        }

        foreach (var desktop in locations.Desktops)
        {
            foreach (var shortcut in ShortcutsUnder(desktop, recursive: false))
            {
                CheckShortcut(context, shortcut, found);
            }
        }
    }

    private IEnumerable<string> ShortcutsUnder(string folder, bool recursive)
    {
        var shortcutFiles = fileSystem.GetFiles(folder)
            .Where(file => file.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase));

        return recursive
            ? shortcutFiles.Concat(fileSystem.GetDirectories(folder).SelectMany(child => ShortcutsUnder(child, recursive: true)))
            : shortcutFiles;
    }

    private void CheckShortcut(ScanContext context, string shortcut, List<LeftoverItem> found)
    {
        var target = shortcuts.Resolve(shortcut);
        if (target is null)
        {
            return;
        }

        if (context.IsAppTarget(target))
        {
            found.Add(new LeftoverItem(LeftoverKind.Shortcut, shortcut, LeftoverConfidence.High, LeftoverReason.ShortcutToApp));
            return;
        }

        var targetMissing = target.TargetPath is { } path && !fileSystem.FileExists(path) && !fileSystem.DirectoryExists(path);
        if (targetMissing && context.Match(Path.GetFileNameWithoutExtension(shortcut)) is { Confidence: LeftoverConfidence.High })
        {
            found.Add(new LeftoverItem(LeftoverKind.Shortcut, shortcut, LeftoverConfidence.Medium, LeftoverReason.BrokenShortcut));
        }
    }

    private void ScanRegistry(ScanContext context, List<LeftoverItem> found)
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
                if (SharedRegistryKeys.Contains(name, StringComparer.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (context.Match(name) is { } match)
                {
                    found.Add(RegistryItem(root, bitness, $@"Software\{name}", match.Confidence, match.Reason));
                }
                else if (context.IsPublisher(name))
                {
                    using var publisherKey = software.OpenSubKey(name);
                    var children = publisherKey?.GetSubKeyNames() ?? [];
                    var matched = children.Where(child => context.Match(child) is not null).ToList();

                    foreach (var child in matched)
                    {
                        var match2 = context.Match(child)!;
                        found.Add(RegistryItem(root, bitness, $@"Software\{name}\{child}", match2.Confidence, match2.Reason));
                    }

                    if (matched.Count > 0 && matched.Count == children.Count && context.PublisherFolderAllowed)
                    {
                        found.Add(RegistryItem(root, bitness, $@"Software\{name}", LeftoverConfidence.Medium, LeftoverReason.PublisherFolder));
                    }
                }
            }
        }

        // The uninstall entry itself, when the uninstaller left it behind. App packages have none.
        if (context.App.Kind == AppKind.Package)
        {
            return;
        }

        var appRoot = context.App.Scope == AppScope.Machine ? RegistryRoot.LocalMachine : RegistryRoot.CurrentUser;
        var appBitness = context.App.Is64Bit ? RegistryBitness.Bit64 : RegistryBitness.Bit32;
        var entryPath = $@"{RegistryAppInventory.UninstallKeyPath}\{context.App.KeyName}";
        using var entry = registry.OpenKey(appRoot, appBitness, entryPath);
        if (entry is not null)
        {
            found.Add(RegistryItem(appRoot, appBitness, entryPath, LeftoverConfidence.High, LeftoverReason.UninstallEntry));
        }
    }

    private static LeftoverItem RegistryItem(
        RegistryRoot root,
        RegistryBitness bitness,
        string path,
        LeftoverConfidence confidence,
        LeftoverReason reason)
    {
        var location = new RegistryLocation(root, bitness, path);
        return new LeftoverItem(LeftoverKind.RegistryKey, location.ToString(), confidence, reason) { RegistryKey = location };
    }

    private static void AddIfSafe(ScanContext context, List<LeftoverItem> found, LeftoverItem item)
    {
        if (context.IsSafe(item.Path))
        {
            found.Add(item);
        }
    }

    /// <summary>
    /// Keeps one item per path (the most confident), drops items inside a folder that is offered with at
    /// least the same confidence, and measures files and folders.
    /// </summary>
    private List<LeftoverItem> Finish(List<LeftoverItem> found, CancellationToken cancellationToken)
    {
        var unique = found
            .GroupBy(item => item.Path, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.MaxBy(item => item.Confidence)!)
            .ToList();

        var folders = unique.Where(item => item.Kind == LeftoverKind.Folder).ToList();
        var result = new List<LeftoverItem>();
        foreach (var item in unique)
        {
            var covered = item.Kind == LeftoverKind.RegistryKey
                ? unique.Any(other => other != item && other.Kind == LeftoverKind.RegistryKey &&
                    other.Confidence >= item.Confidence && IsUnderKey(item.Path, other.Path))
                : folders.Any(folder => folder != item && folder.Confidence >= item.Confidence &&
                    PathUtil.IsSameOrUnder(item.Path, folder.Path));
            if (covered)
            {
                continue;
            }

            cancellationToken.ThrowIfCancellationRequested();
            result.Add(item.Kind switch
            {
                LeftoverKind.Folder => item with { SizeBytes = FolderSize(item.Path) },
                LeftoverKind.File or LeftoverKind.Shortcut => item with { SizeBytes = fileSystem.GetFileSize(item.Path) },
                _ => item,
            });
        }

        return [.. result.OrderBy(item => item.Kind).ThenBy(item => item.Path, StringComparer.OrdinalIgnoreCase)];
    }

    private static bool IsUnderKey(string path, string parent) =>
        path.StartsWith(parent + "\\", StringComparison.OrdinalIgnoreCase);

    private long FolderSize(string folder) =>
        fileSystem.GetFiles(folder).Sum(fileSystem.GetFileSize) +
        fileSystem.GetDirectories(folder).Sum(FolderSize);

    private sealed record NameMatch(LeftoverConfidence Confidence, LeftoverReason Reason);

    /// <summary>What is known about the app being cleaned up and the apps that must be left alone.</summary>
    private sealed class ScanContext
    {
        private readonly IReadOnlyList<string> _names;
        private readonly HashSet<string> _otherNames;
        private readonly string? _publisher;
        private readonly List<string> _otherAppFolders;
        private readonly string? _uninstaller;

        public ScanContext(InstalledApp app, IReadOnlyList<InstalledApp> others)
        {
            App = app;

            // Windows manages a package's install folder and removes it with the package.
            InstallFolder = app.Kind == AppKind.Package ? null : AppFolders.OwnInstallFolder(app, others);

            _names = AppNames.For(app.DisplayName, app.Publisher, InstallFolder is null ? null : Path.GetFileName(InstallFolder));
            _otherNames = others
                .SelectMany(other => AppNames.For(other.DisplayName, other.Publisher, InstallFolderName(other)))
                .ToHashSet(StringComparer.Ordinal);
            _publisher = AppNames.NormalizedPublisher(app.Publisher);
            PublisherFolderAllowed = _publisher is not null &&
                others.All(other => AppNames.NormalizedPublisher(other.Publisher) != _publisher);
            _otherAppFolders = [.. others.SelectMany(AppFolders.KnownFolders)];
            _uninstaller = PathUtil.GetProgramPath(app.UninstallString);
        }

        public InstalledApp App { get; }

        /// <summary>The app's install folder, when it belongs to this app alone.</summary>
        public string? InstallFolder { get; }

        public bool PublisherFolderAllowed { get; }

        public NameMatch? Match(string name)
        {
            var normalized = AppNames.Normalize(name);
            if (_otherNames.Contains(normalized))
            {
                return null;
            }

            if (_names.Contains(normalized))
            {
                return new NameMatch(LeftoverConfidence.High, LeftoverReason.NamedAfterApp);
            }

            return _names.Any(appName => AppNames.IsVersionedName(normalized, appName))
                ? new NameMatch(LeftoverConfidence.Medium, LeftoverReason.NamedAfterAppVersion)
                : null;
        }

        public bool IsPublisher(string name) => _publisher is not null && AppNames.Normalize(name) == _publisher;

        /// <summary>False for shared folders and for anything that holds or lies inside another app's folders.</summary>
        public bool IsSafe(string path) =>
            !SharedFolders.IsShared(path) &&
            !_otherAppFolders.Any(folder => PathUtil.IsSameOrUnder(path, folder) || PathUtil.IsSameOrUnder(folder, path));

        public bool IsAppTarget(ShortcutTarget target)
        {
            if (App.ProductCode is not null && string.Equals(target.ProductCode, App.ProductCode, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return target.TargetPath is { } path &&
                (InstallFolder is not null && PathUtil.IsSameOrUnder(path, InstallFolder) ||
                 PathUtil.AreSame(path, App.IconPath) ||
                 PathUtil.AreSame(path, _uninstaller));
        }

        private static string? InstallFolderName(InstalledApp app) =>
            PathUtil.Normalize(app.InstallLocation) is { } location && !SharedFolders.IsShared(location) ? Path.GetFileName(location) : null;
    }
}
