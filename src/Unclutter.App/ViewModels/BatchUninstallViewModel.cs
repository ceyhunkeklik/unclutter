using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;
using Unclutter.App.Helpers;
using Unclutter.App.Services;
using Unclutter.Core.Apps;
using Unclutter.Core.Uninstall;
using Unclutter.Engine.Uninstall;

namespace Unclutter.App.ViewModels;

/// <summary>
/// Uninstalls several apps one after another and shows where each one stands.
/// </summary>
public partial class BatchUninstallViewModel : ObservableObject
{
    private readonly BatchUninstaller _batch;
    private readonly AppIconService _icons;
    private readonly ILogger<BatchUninstallViewModel> _logger;
    private CancellationTokenSource? _stop;

    public BatchUninstallViewModel(BatchUninstaller batch, AppIconService icons, ILogger<BatchUninstallViewModel> logger)
    {
        _batch = batch;
        _icons = icons;
        _logger = logger;
        ProgressText = string.Empty;
    }

    public ObservableCollection<BatchItemViewModel> Items { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFinished), nameof(CanReviewLeftovers))]
    public partial bool IsRunning { get; set; }

    public bool IsFinished => !IsRunning;

    /// <summary>"Uninstalling 2 of 5" while running; how many were removed afterwards.</summary>
    [ObservableProperty]
    public partial string ProgressText { get; set; }

    /// <summary>The apps that were removed, whose leftovers can be reviewed together.</summary>
    public IReadOnlyList<InstalledApp> RemovedApps { get; private set; } = new List<InstalledApp>();

    public bool CanReviewLeftovers => !IsRunning && RemovedApps.Count > 0;

    /// <summary>
    /// Uninstalls the apps in order. <paramref name="prepare"/> runs before each app, to close its processes;
    /// when it returns false the app is skipped. <paramref name="retryWithWindow"/> asks whether to run an
    /// uninstaller again with its window after a quiet uninstall did not remove the app. The caller has already
    /// asked the user to confirm.
    /// </summary>
    public async Task RunAsync(
        IReadOnlyList<InstalledApp> apps,
        Func<InstalledApp, Task<bool>> prepare,
        Func<InstalledApp, Task<bool>> retryWithWindow)
    {
        if (IsRunning)
        {
            return;
        }

        Items.Clear();
        foreach (var app in apps)
        {
            Items.Add(new BatchItemViewModel(app));
        }

        RemovedApps = new List<InstalledApp>();
        IsRunning = true;
        _stop = new CancellationTokenSource();
        _ = LoadIconsAsync();
        _logger.LogInformation("Uninstalling {Count} apps: {AppIds}", apps.Count, string.Join(", ", apps.Select(app => app.Id)));
        try
        {
            var results = await _batch.RunAsync(
                apps,
                prepare,
                update =>
                {
                    if (update.Status == BatchStatus.Running)
                    {
                        var position = Items.TakeWhile(item => item.App.Id != update.App.Id).Count() + 1;
                        ProgressText = ResourceStrings.Format("Batch_Progress", position, apps.Count);
                    }

                    OnUpdate(update);
                },
                retryWithWindow,
                _stop.Token);

            RemovedApps = results
                .Where(result => result.Result?.Outcome == UninstallOutcome.Removed)
                .Select(result => result.App)
                .ToList();
            ProgressText = ResourceStrings.Format(
                "Batch_Summary",
                RemovedApps.Count,
                results.Count(result => result.Result?.Outcome != UninstallOutcome.Removed));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Uninstalling several apps failed");
            ProgressText = ResourceStrings.Get("Uninstall_Error");
        }
        finally
        {
            _stop.Dispose();
            _stop = null;
            IsRunning = false;
        }
    }

    /// <summary>Stops waiting for the current uninstaller and skips the apps not started yet.</summary>
    public void Stop() => _stop?.Cancel();

    private void OnUpdate(BatchUpdate update)
    {
        if (update.Status == BatchStatus.Running)
        {
            _logger.LogInformation("Uninstalling {AppId} ({Name} {Version})", update.App.Id, update.App.DisplayName, update.App.Version);
        }
        else if (update.Result is { } result)
        {
            _logger.LogInformation(
                "Uninstall of {AppId} finished: {Outcome}, exit code {ExitCode}, command {Command}, error {Error}",
                update.App.Id, result.Outcome, result.ExitCode, result.Command, result.Error);
            if (result.Outcome == UninstallOutcome.Removed)
            {
                WeakReferenceMessenger.Default.Send(new AppUninstalledMessage(update.App.Id));
            }
        }
        else
        {
            _logger.LogInformation("Did not uninstall {AppId}: {Status}", update.App.Id, update.Status);
        }

        Items.FirstOrDefault(item => item.App.Id == update.App.Id)?.Update(update);
    }

    private async Task LoadIconsAsync()
    {
        foreach (var item in Items.ToList())
        {
            item.Icon = await _icons.LoadAsync(item.App.IconPath);
        }
    }
}
