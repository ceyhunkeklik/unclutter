using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml.Controls;
using Unclutter.App.Helpers;
using Unclutter.App.Services;
using Unclutter.Core.Apps;
using Unclutter.Core.Uninstall;

namespace Unclutter.App.ViewModels;

/// <summary>
/// The home screen: finds the installed app that a dropped or chosen item belongs to.
/// </summary>
public partial class HomeViewModel : ObservableObject
{
    private readonly IAppInventory _inventory;
    private readonly IAppMatcher _matcher;
    private readonly IUninstallRunner _uninstaller;
    private readonly AppIconService _icons;
    private readonly ILogger<HomeViewModel> _logger;
    private CancellationTokenSource? _uninstallCancellation;

    public HomeViewModel(
        IAppInventory inventory,
        IAppMatcher matcher,
        IUninstallRunner uninstaller,
        AppIconService icons,
        ILogger<HomeViewModel> logger)
    {
        _inventory = inventory;
        _matcher = matcher;
        _uninstaller = uninstaller;
        _icons = icons;
        _logger = logger;
        MessageTitle = string.Empty;
        Message = string.Empty;
        UninstallStatus = string.Empty;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle), nameof(IsMatching))]
    public partial bool IsBusy { get; set; }

    public bool IsIdle => !IsBusy;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsMatching))]
    public partial bool IsUninstalling { get; set; }

    public bool IsMatching => IsBusy && !IsUninstalling;

    [ObservableProperty]
    public partial string UninstallStatus { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelectedApp))]
    public partial AppItemViewModel? SelectedApp { get; set; }

    public bool HasSelectedApp => SelectedApp is not null;

    [ObservableProperty]
    public partial bool HasMessage { get; set; }

    [ObservableProperty]
    public partial string MessageTitle { get; set; }

    [ObservableProperty]
    public partial string Message { get; set; }

    [ObservableProperty]
    public partial InfoBarSeverity MessageSeverity { get; set; }

    /// <summary>Finds the app that owns <paramref name="path"/> and shows it, or explains why none was found.</summary>
    public async Task SelectFromPathAsync(string path)
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        HasMessage = false;
        SelectedApp = null;
        try
        {
            var result = await Task.Run(() => _matcher.Match(path, _inventory.GetInstalledApps()));
            _logger.LogInformation("Matched a dropped item: {Status} {AppId}", result.Status, result.App?.Id);
            await ShowResultAsync(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Matching a dropped item failed");
            ShowMessage("Match_ErrorTitle", ResourceStrings.Get("Match_Error"), InfoBarSeverity.Error);
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>
    /// Runs the selected app's own uninstaller and reports the outcome. The caller has already asked the user to confirm.
    /// When a quiet uninstall did not remove the app, <paramref name="retryWithWindow"/> asks whether to run the
    /// uninstaller again with its window.
    /// </summary>
    /// <returns>The app, when it was removed and its leftovers can be looked for; otherwise null.</returns>
    public async Task<InstalledApp?> UninstallSelectedAsync(Func<InstalledApp, Task<bool>> retryWithWindow)
    {
        if (IsBusy || SelectedApp is not { } item)
        {
            return null;
        }

        var app = item.App;
        IsBusy = true;
        IsUninstalling = true;
        HasMessage = false;
        UninstallStatus = ResourceStrings.Format(
            app.Kind == AppKind.Package ? "Uninstall_RunningPackage"
            : await IsQuietAsync(app) ? "Uninstall_RunningQuiet"
            : "Uninstall_Running",
            app.DisplayName);
        _uninstallCancellation = new CancellationTokenSource();
        try
        {
            _logger.LogInformation("Uninstalling {AppId} ({Name} {Version})", app.Id, app.DisplayName, app.Version);
            var result = await _uninstaller.RunAsync(app, _uninstallCancellation.Token);
            LogResult(app, result);
            if (result.CanRetryWithWindow && await retryWithWindow(app))
            {
                UninstallStatus = ResourceStrings.Format("Uninstall_Running", app.DisplayName);
                _logger.LogInformation("Uninstalling {AppId} again with the uninstaller's window", app.Id);
                result = await _uninstaller.RunAsync(app, _uninstallCancellation.Token, withWindow: true);
                LogResult(app, result);
            }

            ShowUninstallResult(app, result);
            return result.Outcome == UninstallOutcome.Removed ? app : null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Uninstalling {AppId} failed", app.Id);
            ShowMessage("Match_ErrorTitle", ResourceStrings.Get("Uninstall_Error"), InfoBarSeverity.Error);
            return null;
        }
        finally
        {
            _uninstallCancellation.Dispose();
            _uninstallCancellation = null;
            IsUninstalling = false;
            IsBusy = false;
        }
    }

    private void LogResult(InstalledApp app, UninstallResult result) =>
        _logger.LogInformation(
            "Uninstall of {AppId} finished: {Outcome}, exit code {ExitCode}, command {Command}",
            app.Id, result.Outcome, result.ExitCode, result.Command);

    /// <summary>Whether the app's uninstaller will run quietly, with the current settings.</summary>
    public async Task<bool> IsQuietAsync(InstalledApp app)
    {
        try
        {
            return await Task.Run(() => _uninstaller.GetCommand(app)?.Quiet == true);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Reading the uninstall command of {AppId} failed", app.Id);
            return false;
        }
    }

    /// <summary>Stops waiting for the uninstaller. The uninstaller itself keeps running.</summary>
    public void StopWaiting() => _uninstallCancellation?.Cancel();

    /// <summary>Shows an app picked from the installed apps list.</summary>
    public async Task ShowAppAsync(InstalledApp app)
    {
        if (IsBusy)
        {
            return;
        }

        HasMessage = false;
        SelectedApp = null;
        _logger.LogInformation("Picked from the list: {AppId}", app.Id);
        await ShowResultAsync(AppMatchResult.Matched(app));
    }

    public void Clear()
    {
        SelectedApp = null;
        HasMessage = false;
    }

    private async Task ShowResultAsync(AppMatchResult result)
    {
        switch (result.Status)
        {
            case AppMatchStatus.Matched when result.App is { IsProtected: true } app:
                ShowMessage(
                    "Match_ProtectedTitle",
                    string.Format(CultureInfo.CurrentCulture, ResourceStrings.Get("Match_Protected"), app.DisplayName),
                    InfoBarSeverity.Warning);
                break;

            case AppMatchStatus.Matched when result.App is { } app:
                var item = new AppItemViewModel(app);
                SelectedApp = item;
                item.Icon = await _icons.LoadAsync(app.IconPath);
                break;

            case AppMatchStatus.ShortcutNotResolved:
                ShowMessage("Match_FailedTitle", ResourceStrings.Get("Match_ShortcutNotResolved"), InfoBarSeverity.Informational);
                break;

            case AppMatchStatus.UnsupportedItem:
                ShowMessage("Match_FailedTitle", ResourceStrings.Get("Match_Unsupported"), InfoBarSeverity.Informational);
                break;

            default:
                ShowMessage("Match_FailedTitle", ResourceStrings.Get("Match_NoMatch"), InfoBarSeverity.Informational);
                break;
        }
    }

    private void ShowUninstallResult(InstalledApp app, UninstallResult result)
    {
        var isPackage = app.Kind == AppKind.Package;
        var (titleKey, messageKey, severity) = result.Outcome switch
        {
            UninstallOutcome.DryRun when isPackage => ("Uninstall_DryRunTitle", "Uninstall_DryRunPackage", InfoBarSeverity.Informational),
            UninstallOutcome.Failed when isPackage => ("Uninstall_FailedTitle", "Uninstall_PackageFailed", InfoBarSeverity.Error),
            UninstallOutcome.Removed => ("Uninstall_RemovedTitle", "Uninstall_Removed", InfoBarSeverity.Success),
            UninstallOutcome.NotRemoved => ("Uninstall_NotRemovedTitle", "Uninstall_NotRemoved", InfoBarSeverity.Warning),
            UninstallOutcome.Cancelled => ("Uninstall_StoppedTitle", "Uninstall_Stopped", InfoBarSeverity.Informational),
            UninstallOutcome.TimedOut => ("Uninstall_StoppedTitle", "Uninstall_TimedOut", InfoBarSeverity.Warning),
            UninstallOutcome.NoUninstaller => ("Uninstall_FailedTitle", "Uninstall_NoUninstaller", InfoBarSeverity.Warning),
            UninstallOutcome.DryRun => ("Uninstall_DryRunTitle", "Uninstall_DryRun", InfoBarSeverity.Informational),
            UninstallOutcome.ElevationDeclined => ("Uninstall_NotRemovedTitle", "Uninstall_ElevationDeclined", InfoBarSeverity.Warning),
            _ => ("Uninstall_FailedTitle", "Uninstall_Failed", InfoBarSeverity.Error),
        };

        var message = ResourceStrings.Format(messageKey, app.DisplayName);
        if (result.Error is { Length: > 0 } error)
        {
            message += " " + error;
        }

        if (result.RestartRequired)
        {
            message += " " + ResourceStrings.Get("Uninstall_RestartRequired");
        }

        if (result.Outcome == UninstallOutcome.Removed)
        {
            SelectedApp = null;
            WeakReferenceMessenger.Default.Send(new AppUninstalledMessage(app.Id));
        }

        ShowMessage(titleKey, message, severity);
    }

    private void ShowMessage(string titleKey, string message, InfoBarSeverity severity)
    {
        MessageTitle = ResourceStrings.Get(titleKey);
        Message = message;
        MessageSeverity = severity;
        HasMessage = true;
    }
}
