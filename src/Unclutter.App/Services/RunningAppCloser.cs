using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using Unclutter.App.Helpers;
using Unclutter.Core.Apps;
using Unclutter.Core.Processes;
using Unclutter.Engine.Processes;

namespace Unclutter.App.Services;

/// <summary>
/// Before an app is uninstalled: offers to close its running processes, and to force them closed if they do not exit.
/// </summary>
public sealed class RunningAppCloser(AppProcessCloser closer, IAppInventory inventory, ILogger<RunningAppCloser> logger)
{
    /// <summary>
    /// Returns true when none of the app's processes are running any more; false when the user cancels or processes
    /// are still running. <paramref name="busy"/> is told while processes are being closed.
    /// </summary>
    public async Task<bool> CloseAsync(XamlRoot root, InstalledApp app, Action<bool>? busy = null)
    {
        var running = await FindAsync(app);
        if (running.Count == 0)
        {
            return true;
        }

        if (!await Dialogs.ConfirmAsync(
                root,
                ResourceStrings.Format("Processes_RunningTitle", app.DisplayName),
                ResourceStrings.Get("Processes_RunningMessage") + Environment.NewLine + Environment.NewLine + List(running),
                ResourceStrings.Get("Processes_CloseButton")))
        {
            return false;
        }

        running = await CloseAsync(running, force: false, busy);
        if (running.Count == 0)
        {
            return true;
        }

        if (!await Dialogs.ConfirmAsync(
                root,
                ResourceStrings.Get("Processes_StillRunningTitle"),
                ResourceStrings.Get("Processes_ForceMessage") + Environment.NewLine + Environment.NewLine + List(running),
                ResourceStrings.Get("Processes_ForceButton")))
        {
            return false;
        }

        running = await CloseAsync(running, force: true, busy);
        if (running.Count == 0)
        {
            return true;
        }

        await Dialogs.ConfirmAsync(
            root,
            ResourceStrings.Get("Processes_StillRunningTitle"),
            ResourceStrings.Get("Processes_CouldNotClose") + Environment.NewLine + Environment.NewLine + List(running),
            primaryButtonText: null);
        return false;
    }

    private async Task<IReadOnlyList<RunningProcess>> FindAsync(InstalledApp app)
    {
        try
        {
            var running = await Task.Run(() => closer.FindRunning(app, inventory.GetInstalledApps()));
            logger.LogInformation("{Count} processes of {AppId} are running", running.Count, app.Id);
            return running;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Looking for running processes of {AppId} failed", app.Id);
            return [];
        }
    }

    private async Task<IReadOnlyList<RunningProcess>> CloseAsync(IReadOnlyList<RunningProcess> processes, bool force, Action<bool>? busy)
    {
        busy?.Invoke(true);
        try
        {
            foreach (var process in processes)
            {
                logger.LogInformation(
                    force ? "Killing process {Id} {Path} and its child processes" : "Asking process {Id} {Path} to close",
                    process.Id,
                    process.Path);
            }

            var remaining = await closer.CloseAsync(processes, force, TimeSpan.FromSeconds(10), CancellationToken.None);
            logger.LogInformation("{Count} processes are still running", remaining.Count);
            return remaining;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Closing processes failed");
            return processes;
        }
        finally
        {
            busy?.Invoke(false);
        }
    }

    private static string List(IReadOnlyList<RunningProcess> processes) =>
        string.Join(Environment.NewLine, processes.Select(process => $"{process.Name} ({process.Id})").Distinct().Take(10));
}
