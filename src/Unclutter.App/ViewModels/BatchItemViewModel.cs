using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml.Media;
using Unclutter.App.Helpers;
using Unclutter.Core.Apps;
using Unclutter.Core.Uninstall;

namespace Unclutter.App.ViewModels;

/// <summary>One app in a batch uninstall and where it stands.</summary>
public partial class BatchItemViewModel : ObservableObject
{
    public BatchItemViewModel(InstalledApp app)
    {
        App = app;
        StatusText = ResourceStrings.Get("Batch_StatusWaiting");
        Glyph = string.Empty;
    }

    public InstalledApp App { get; }

    public string DisplayName => App.DisplayName;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowPlaceholderIcon))]
    public partial ImageSource? Icon { get; set; }

    public bool ShowPlaceholderIcon => Icon is null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AccessibleName))]
    public partial string StatusText { get; set; }

    [ObservableProperty]
    public partial bool IsRunning { get; set; }

    /// <summary>A check mark when the app was removed, a warning when it was not, nothing while waiting.</summary>
    [ObservableProperty]
    public partial string Glyph { get; set; }

    public string AccessibleName => $"{DisplayName}, {StatusText}";

    public void Update(BatchUpdate update)
    {
        IsRunning = update.Status == BatchStatus.Running;
        var key = update.Status switch
        {
            BatchStatus.Finished => $"Batch_Status{update.Result?.Outcome}",
            _ => $"Batch_Status{update.Status}",
        };

        var text = ResourceStrings.Get(key);
        if (update.Result?.Error is { Length: > 0 } error)
        {
            text += " " + error;
        }

        if (update.Result?.RestartRequired == true)
        {
            text += " " + ResourceStrings.Get("Uninstall_RestartRequired");
        }

        StatusText = text;
        Glyph = update.Status switch
        {
            BatchStatus.Waiting or BatchStatus.Running => string.Empty,
            BatchStatus.Finished when update.Result?.Outcome == UninstallOutcome.Removed => "",
            BatchStatus.Finished when update.Result?.Outcome == UninstallOutcome.DryRun => "",
            BatchStatus.Skipped or BatchStatus.Protected => "",
            _ => "",
        };
    }
}
