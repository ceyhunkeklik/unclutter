using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Messaging;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Unclutter.App.Helpers;
using Unclutter.App.Services;
using Unclutter.Core.Apps;

namespace Unclutter.App.ViewModels;

/// <summary>
/// The installed apps list: loading, search, sorting, the protected-apps toggle, and choosing several apps to
/// uninstall at once.
/// </summary>
public partial class AppListViewModel : ObservableObject, IRecipient<AppUninstalledMessage>, IRecipient<ProtectedAppsChangedMessage>
{
    private readonly IAppInventory _inventory;
    private readonly AppIconService _icons;
    private readonly ILogger<AppListViewModel> _logger;
    private List<AppItemViewModel> _allItems = [];

    public AppListViewModel(IAppInventory inventory, AppIconService icons, ILogger<AppListViewModel> logger)
    {
        _inventory = inventory;
        _icons = icons;
        _logger = logger;
        SearchText = string.Empty;
        CountText = string.Empty;
        CheckedText = string.Empty;
        WeakReferenceMessenger.Default.RegisterAll(this);
    }

    public ObservableCollection<AppItemViewModel> Apps { get; } = [];

    [ObservableProperty]
    public partial string SearchText { get; set; }

    /// <summary>Index into the sort options, in <see cref="AppSortOrder"/> order.</summary>
    [ObservableProperty]
    public partial int SortIndex { get; set; }

    [ObservableProperty]
    public partial bool ShowProtectedApps { get; set; }

    /// <summary>Which apps are shown: 0 all, 1 desktop apps, 2 Store apps (app packages).</summary>
    [ObservableProperty]
    public partial int KindIndex { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    public partial bool IsLoading { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    public partial bool HasError { get; set; }

    [ObservableProperty]
    public partial string CountText { get; set; }

    /// <summary>The user is choosing several apps to uninstall; clicking an app checks it instead of opening it.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBrowsing))]
    public partial bool IsSelecting { get; set; }

    public bool IsBrowsing => !IsSelecting;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasChecked))]
    public partial int CheckedCount { get; set; }

    public bool HasChecked => CheckedCount > 0;

    [ObservableProperty]
    public partial string CheckedText { get; set; }

    /// <summary>The checked apps, including ones the current search hides.</summary>
    public IReadOnlyList<InstalledApp> CheckedApps =>
        _allItems.Where(item => item.IsChecked).Select(item => item.App).ToList();

    /// <summary>True while the visible apps are being replaced; selection changes then are not the user's.</summary>
    public bool IsApplyingFilter { get; private set; }

    /// <summary>The visible apps were replaced, so the page can show the checked ones as selected again.</summary>
    public event EventHandler? FilterApplied;

    public bool IsLoaded { get; private set; }

    /// <summary>An app was uninstalled: the list is read again the next time it is shown.</summary>
    public void Receive(AppUninstalledMessage message) => IsLoaded = false;

    /// <summary>The protected apps changed: the list is read again the next time it is shown.</summary>
    public void Receive(ProtectedAppsChangedMessage message) => IsLoaded = false;

    public bool IsEmpty => !IsLoading && !HasError && Apps.Count == 0;

    [RelayCommand]
    private async Task LoadAsync()
    {
        IsLoading = true;
        HasError = false;
        try
        {
            var apps = await Task.Run(_inventory.GetInstalledApps);
            _logger.LogInformation(
                "Found {AppCount} installed apps ({ProtectedCount} protected)",
                apps.Count,
                apps.Count(app => app.IsProtected));

            _allItems = apps.Select(app => new AppItemViewModel(app)).ToList();
            IsLoaded = true;
            ApplyFilter();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Reading the installed apps failed");
            HasError = true;
        }
        finally
        {
            IsLoading = false;
        }

        await LoadIconsAsync(_allItems);
    }

    partial void OnSearchTextChanged(string value) => ApplyFilter();

    partial void OnSortIndexChanged(int value) => ApplyFilter();

    partial void OnShowProtectedAppsChanged(bool value) => ApplyFilter();

    partial void OnKindIndexChanged(int value) => ApplyFilter();

    partial void OnIsSelectingChanged(bool value)
    {
        foreach (var item in _allItems)
        {
            item.IsChecked = false;
        }

        UpdateChecked();
    }

    /// <summary>Checks or unchecks an app. Protected apps cannot be checked.</summary>
    public bool SetChecked(AppItemViewModel item, bool isChecked)
    {
        item.IsChecked = isChecked && !item.App.IsProtected;
        UpdateChecked();
        return item.IsChecked == isChecked;
    }

    private void UpdateChecked()
    {
        CheckedCount = _allItems.Count(item => item.IsChecked);
        CheckedText = ResourceStrings.Plural("AppList_Checked", CheckedCount);
    }

    private void ApplyFilter()
    {
        var itemsByApp = _allItems.ToDictionary(item => item.App.Id);
        var sortOrder = Enum.IsDefined((AppSortOrder)SortIndex) ? (AppSortOrder)SortIndex : AppSortOrder.Name;
        AppKind? kind = KindIndex switch
        {
            1 => AppKind.Desktop,
            2 => AppKind.Package,
            _ => null,
        };
        var visible = AppListFilter.Apply(_allItems.Select(item => item.App), SearchText, sortOrder, ShowProtectedApps, kind);

        IsApplyingFilter = true;
        try
        {
            Apps.Clear();
            foreach (var app in visible)
            {
                Apps.Add(itemsByApp[app.Id]);
            }
        }
        finally
        {
            IsApplyingFilter = false;
        }

        CountText = ResourceStrings.Plural("AppList_Count", Apps.Count);
        OnPropertyChanged(nameof(IsEmpty));
        UpdateChecked();
        FilterApplied?.Invoke(this, EventArgs.Empty);
    }

    private async Task LoadIconsAsync(IEnumerable<AppItemViewModel> items)
    {
        foreach (var item in items.Where(item => item.Icon is null))
        {
            item.Icon = await _icons.LoadAsync(item.App.IconPath);
        }
    }
}
