using Unclutter.Core.Apps;
using Unclutter.Core.Uninstall;

namespace Unclutter.Engine.Uninstall;

/// <summary>
/// Uninstalls several apps one after another, because most uninstallers cannot run at the same time.
/// </summary>
public sealed class BatchUninstaller(IUninstallRunner runner)
{
    /// <summary>
    /// Runs each app's uninstaller in order and reports every status change.
    /// </summary>
    /// <param name="apps">The apps, in the order to uninstall them.</param>
    /// <param name="prepare">Called before each app, for example to close its running processes; when it
    /// returns false the app is skipped.</param>
    /// <param name="progress">Receives every status change.</param>
    /// <param name="retryWithWindow">Called when a quiet uninstall did not remove an app; when it returns true the
    /// uninstaller runs again with its window.</param>
    /// <param name="cancellationToken">Stops waiting for the current uninstaller and skips the apps not started yet.</param>
    /// <returns>The last status of every app.</returns>
    public async Task<IReadOnlyList<BatchUpdate>> RunAsync(
        IReadOnlyList<InstalledApp> apps,
        Func<InstalledApp, Task<bool>> prepare,
        Action<BatchUpdate> progress,
        Func<InstalledApp, Task<bool>> retryWithWindow,
        CancellationToken cancellationToken)
    {
        var results = apps.Select(app => new BatchUpdate(app, BatchStatus.Waiting)).ToList();
        for (var index = 0; index < apps.Count; index++)
        {
            var app = apps[index];
            BatchUpdate update;
            if (app.IsProtected)
            {
                update = new BatchUpdate(app, BatchStatus.Protected);
            }
            else if (cancellationToken.IsCancellationRequested || !await prepare(app) || cancellationToken.IsCancellationRequested)
            {
                update = new BatchUpdate(app, BatchStatus.Skipped);
            }
            else
            {
                progress(new BatchUpdate(app, BatchStatus.Running));
                var result = await runner.RunAsync(app, cancellationToken);
                if (result.CanRetryWithWindow && !cancellationToken.IsCancellationRequested && await retryWithWindow(app))
                {
                    progress(new BatchUpdate(app, BatchStatus.Running));
                    result = await runner.RunAsync(app, cancellationToken, withWindow: true);
                }

                update = new BatchUpdate(app, BatchStatus.Finished, result);
            }

            results[index] = update;
            progress(update);
        }

        return results;
    }
}
