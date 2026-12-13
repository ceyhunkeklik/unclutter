using Unclutter.Core.Apps;

namespace Unclutter.Core.Uninstall;

/// <summary>
/// Runs an app's own uninstaller and waits for it.
/// </summary>
public interface IUninstallRunner
{
    /// <summary>
    /// Returns the command that would start the app's uninstaller, or null when it has none. With
    /// <paramref name="withWindow"/> set, it is the uninstaller with its window even when quiet uninstalls are on.
    /// </summary>
    UninstallCommand? GetCommand(InstalledApp app, bool withWindow = false);

    /// <summary>Runs the uninstaller, waits for it and every process it starts, then checks whether the app is gone.</summary>
    Task<UninstallResult> RunAsync(InstalledApp app, CancellationToken cancellationToken, bool withWindow = false);
}
