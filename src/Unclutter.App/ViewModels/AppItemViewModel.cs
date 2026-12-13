using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml.Media;
using Unclutter.Core.Apps;
using Unclutter.Core.Formatting;

namespace Unclutter.App.ViewModels;

/// <summary>
/// One row in the installed apps list.
/// </summary>
public partial class AppItemViewModel(InstalledApp app) : ObservableObject
{
    public InstalledApp App { get; } = app;

    public string DisplayName => App.DisplayName;

    public string Publisher => App.Publisher ?? string.Empty;

    public string Version => App.Version ?? string.Empty;

    public string SizeText => App.EstimatedSizeBytes is { } bytes ? ByteSize.Format(bytes) : string.Empty;

    public string InstallDateText => App.InstallDate?.ToString("d", CultureInfo.CurrentCulture) ?? string.Empty;

    public string AccessibleName => App.Publisher is null ? App.DisplayName : $"{App.DisplayName}, {App.Publisher}";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowPlaceholderIcon))]
    public partial ImageSource? Icon { get; set; }

    public bool ShowPlaceholderIcon => Icon is null;

    /// <summary>Chosen for uninstalling several apps at once. Kept while the list is searched or filtered.</summary>
    public bool IsChecked { get; set; }
}
