using Unclutter.Core.Abstractions;
using Unclutter.Core.Apps;
using Unclutter.Engine.Paths;

namespace Unclutter.Engine.Apps;

/// <summary>
/// Matches a dropped program, shortcut or folder to the installed app it belongs to.
/// </summary>
/// <remarks>
/// Evidence, strongest first: the app's icon or uninstaller is the dropped file itself; the item lies
/// inside the app's own install folder (the most specific folder wins); the item's folder contains the
/// app's icon or uninstaller; the folder or program is named after the app. Shared folders such as
/// Program Files, and vendor folders that several apps report as their install location, never count.
/// When two apps are equally likely, no app is chosen.
/// </remarks>
public sealed class DroppedItemMatcher(IFileSystem fileSystem, IShortcutResolver shortcuts) : IAppMatcher
{
    public AppMatchResult Match(string droppedPath, IReadOnlyList<InstalledApp> apps)
    {
        var path = droppedPath;

        if (HasExtension(path, ".lnk"))
        {
            var target = shortcuts.Resolve(path);
            if (target is null)
            {
                return AppMatchResult.ShortcutNotResolved;
            }

            if (target.ProductCode is { } productCode &&
                apps.FirstOrDefault(app => string.Equals(app.ProductCode, productCode, StringComparison.OrdinalIgnoreCase)) is { } msiApp)
            {
                return AppMatchResult.Matched(msiApp);
            }

            if (target.TargetPath is null)
            {
                return target.ProductCode is null ? AppMatchResult.ShortcutNotResolved : AppMatchResult.NoMatch;
            }

            path = target.TargetPath;
        }

        var isFolder = fileSystem.DirectoryExists(path);
        if (!isFolder && !(HasExtension(path, ".exe") && fileSystem.FileExists(path)))
        {
            return AppMatchResult.UnsupportedItem;
        }

        var item = new DroppedItem(PathUtil.Normalize(path) ?? path, isFolder);
        var vendorFolders = FindVendorFolders(apps);

        var ranked = apps
            .Select(app => (App: app, Score: Score(app, item, vendorFolders)))
            .Where(candidate => candidate.Score > 0)
            .OrderByDescending(candidate => candidate.Score)
            .Take(2)
            .ToList();

        if (ranked.Count == 0 || (ranked.Count == 2 && ranked[0].Score == ranked[1].Score))
        {
            return AppMatchResult.NoMatch;
        }

        return AppMatchResult.Matched(ranked[0].App);
    }

    private static int Score(InstalledApp app, DroppedItem item, HashSet<string> vendorFolders)
    {
        var uninstaller = PathUtil.GetProgramPath(app.UninstallString);

        if (!item.IsFolder)
        {
            if (PathUtil.AreSame(app.IconPath, item.Path))
            {
                return 3000;
            }

            if (PathUtil.AreSame(uninstaller, item.Path))
            {
                return 2900;
            }
        }

        var score = 0;

        if (PathUtil.Normalize(app.InstallLocation) is { } installLocation &&
            !SharedFolders.IsShared(installLocation) &&
            !vendorFolders.Contains(installLocation) &&
            PathUtil.IsSameOrUnder(item.Path, installLocation))
        {
            score += 1000 + installLocation.Length;
        }

        if (item.Folder is { } folder && !SharedFolders.IsShared(folder) && !vendorFolders.Contains(folder))
        {
            if (PathUtil.IsSameOrUnder(app.IconPath, folder) || PathUtil.IsSameOrUnder(uninstaller, folder))
            {
                score += 400;
            }

            if (IsNamedAfter(app.DisplayName, Path.GetFileName(folder)) ||
                (!item.IsFolder && IsNamedAfter(app.DisplayName, Path.GetFileNameWithoutExtension(item.Path))))
            {
                score += 250;
            }
        }

        return score;
    }

    /// <summary>
    /// Install locations that several apps report. Such a folder belongs to a vendor, not to one app,
    /// so it says nothing about which app owns an item.
    /// </summary>
    private static HashSet<string> FindVendorFolders(IReadOnlyList<InstalledApp> apps) =>
        apps
            .Select(app => PathUtil.Normalize(app.InstallLocation))
            .OfType<string>()
            .GroupBy(location => location, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// True when <paramref name="name"/> is the app's name, or its name followed by a version or
    /// architecture such as "2.1 (x64)".
    /// </summary>
    internal static bool IsNamedAfter(string displayName, string? name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length < 3)
        {
            return false;
        }

        if (displayName.Equals(name, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (!displayName.StartsWith(name + " ", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var rest = displayName[(name.Length + 1)..];
        return rest.Length > 0 && (char.IsDigit(rest[0]) || rest[0] == '(' || rest[0] == 'v' && rest.Length > 1 && char.IsDigit(rest[1]));
    }

    private static bool HasExtension(string path, string extension) =>
        Path.GetExtension(path.Trim().Trim('"')).Equals(extension, StringComparison.OrdinalIgnoreCase);

    private sealed record DroppedItem(string Path, bool IsFolder)
    {
        public string? Folder => IsFolder ? Path : PathUtil.GetDirectory(Path);
    }
}
