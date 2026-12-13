using Unclutter.Core.Apps;
using Unclutter.Core.Processes;
using Unclutter.Engine.Apps;
using Unclutter.Engine.Paths;

namespace Unclutter.Engine.Processes;

/// <summary>
/// Finds an app's running processes and closes them before it is uninstalled.
/// </summary>
/// <remarks>
/// A process belongs to the app only by where its program lives: inside the app's own install folder or
/// its icon's folder, or the icon's program itself. Names are never used. Unclutter itself, the app's
/// uninstaller, programs in the Windows folder and processes whose path cannot be read are never touched.
/// </remarks>
public sealed class AppProcessCloser(IRunningProcesses processes)
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(250);
    private static readonly TimeSpan KillWait = TimeSpan.FromSeconds(5);

    public IReadOnlyList<RunningProcess> FindRunning(InstalledApp app, IReadOnlyList<InstalledApp> installedApps)
    {
        var others = installedApps.Where(other => other.Id != app.Id).ToList();
        var otherFolders = others.SelectMany(AppFolders.KnownFolders).ToList();
        var folders = new[] { AppFolders.OwnInstallFolder(app, others), PathUtil.GetDirectory(app.IconPath) }
            .OfType<string>()
            .Where(folder => !SharedFolders.IsShared(folder) &&
                !otherFolders.Any(other => PathUtil.IsSameOrUnder(other, folder) || PathUtil.IsSameOrUnder(folder, other)))
            .ToList();

        var uninstaller = PathUtil.GetProgramPath(app.UninstallString);
        var ownProgram = Environment.ProcessPath;

        return
        [
            .. processes.GetProcesses().Where(process =>
                process.Id != Environment.ProcessId &&
                !PathUtil.AreSame(process.Path, ownProgram) &&
                !PathUtil.AreSame(process.Path, uninstaller) &&
                !SharedFolders.IsShared(PathUtil.GetDirectory(process.Path)) &&
                (PathUtil.AreSame(process.Path, app.IconPath) ||
                 folders.Exists(folder => PathUtil.IsSameOrUnder(process.Path, folder)))),
        ];
    }

    /// <summary>
    /// Asks each process to close, or kills it with its child processes when <paramref name="force"/> is set,
    /// then waits up to <paramref name="wait"/>. Returns the processes that are still running.
    /// </summary>
    public async Task<IReadOnlyList<RunningProcess>> CloseAsync(
        IReadOnlyList<RunningProcess> running,
        bool force,
        TimeSpan wait,
        CancellationToken cancellationToken)
    {
        foreach (var process in StillRunning(running))
        {
            if (force)
            {
                processes.Kill(process);
            }
            else
            {
                processes.RequestClose(process);
            }
        }

        var deadline = DateTime.UtcNow + (force ? TimeSpan.FromTicks(Math.Max(wait.Ticks, KillWait.Ticks)) : wait);
        var remaining = StillRunning(running);
        while (remaining.Count > 0 && DateTime.UtcNow < deadline)
        {
            await Task.Delay(PollInterval, cancellationToken);
            remaining = StillRunning(running);
        }

        return remaining;
    }

    /// <summary>Matches by id and program path, so a new process that reuses an id is not mistaken for the old one.</summary>
    private List<RunningProcess> StillRunning(IReadOnlyList<RunningProcess> running)
    {
        var current = processes.GetProcesses();
        return [.. running.Where(process => current.Any(now => now.Id == process.Id && PathUtil.AreSame(now.Path, process.Path)))];
    }
}
