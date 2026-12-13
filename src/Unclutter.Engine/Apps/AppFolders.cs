using Unclutter.Core.Apps;
using Unclutter.Engine.Paths;

namespace Unclutter.Engine.Apps;

/// <summary>
/// The folders an installed app's files live in.
/// </summary>
public static class AppFolders
{
    /// <summary>The app's install folder, when it is not a shared folder and no other app reports the same one.</summary>
    public static string? OwnInstallFolder(InstalledApp app, IEnumerable<InstalledApp> others)
    {
        var location = PathUtil.Normalize(app.InstallLocation);
        return location is not null &&
               !SharedFolders.IsShared(location) &&
               !others.Any(other => other.Id != app.Id && PathUtil.AreSame(other.InstallLocation, location))
            ? location
            : null;
    }

    /// <summary>Folders known to hold the app's files: its install folder and the folders of its icon and uninstaller. Shared folders are left out.</summary>
    public static IEnumerable<string> KnownFolders(InstalledApp app) =>
        new[]
        {
            PathUtil.Normalize(app.InstallLocation),
            PathUtil.GetDirectory(app.IconPath),
            PathUtil.GetDirectory(PathUtil.GetProgramPath(app.UninstallString)),
        }
        .OfType<string>()
        .Where(folder => !SharedFolders.IsShared(folder));
}
