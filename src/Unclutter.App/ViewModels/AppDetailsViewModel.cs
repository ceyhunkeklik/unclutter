using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;
using Unclutter.App.Helpers;
using Unclutter.Core.Apps;
using Unclutter.Core.Formatting;
using Unclutter.Core.Leftovers;

namespace Unclutter.App.ViewModels;

/// <summary>
/// The side panel of the app list: what one app has on this PC, with sizes. It only reads; removing happens
/// after the app's own uninstaller has run.
/// </summary>
public partial class AppDetailsViewModel(ILeftoverScanner scanner, IAppInventory inventory, ILogger<AppDetailsViewModel> logger)
    : ObservableObject
{
    private CancellationTokenSource? _scan;

    public ObservableCollection<DetailGroup> Groups { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsOpen), nameof(CanUninstall), nameof(IsProtected), nameof(ProtectedText))]
    public partial AppItemViewModel? App { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasItems), nameof(IsEmpty))]
    public partial bool IsScanning { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    public partial bool HasError { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasItems), nameof(IsEmpty))]
    public partial string TotalText { get; set; } = string.Empty;

    public bool IsOpen => App is not null;

    /// <summary>Protected apps are shown but cannot be uninstalled.</summary>
    public bool CanUninstall => App is { App.IsProtected: false };

    public bool IsProtected => App is { App.IsProtected: true };

    public string ProtectedText => App is { App.IsProtected: true } item ? ResourceStrings.Format("Match_Protected", item.DisplayName) : string.Empty;

    public bool HasItems => !IsScanning && TotalText.Length > 0;

    public bool IsEmpty => !IsScanning && !HasError && TotalText.Length == 0;

    /// <summary>Opens the panel for <paramref name="item"/> and looks for what the app has on this PC.</summary>
    public async Task ShowAsync(AppItemViewModel item)
    {
        _scan?.Cancel();
        var scan = _scan = new CancellationTokenSource();
        App = item;
        Groups.Clear();
        TotalText = string.Empty;
        HasError = false;
        IsScanning = true;
        try
        {
            var items = await Task.Run(() =>
            {
                var installed = inventory.GetInstalledApps();
                return scanner.Scan(item.App, installed, scan.Token).Select(found => new LeftoverItemViewModel(found)).ToList();
            });
            if (scan.IsCancellationRequested)
            {
                return;
            }

            var groups = new List<DetailGroup>();

            // The install folder is the app itself. When it is not known, the size the installer reported stands in for it.
            if (item.App.EstimatedSizeBytes is { } installed && !items.Any(found => found.Item.Reason == LeftoverReason.InstallFolder))
            {
                groups.Add(new DetailGroup(
                    ResourceStrings.Get("AppDetails_GroupApp"),
                    new List<DetailRow> { new("\uE71D", item.DisplayName, ResourceStrings.Get("AppDetails_AppSize"), installed) }));
            }

            groups.AddRange(LeftoverGroup.Build(items).Select(group => new DetailGroup(
                group.Title,
                group.Select(found => new DetailRow(found.Glyph, found.Path, found.ReasonText, found.Item.SizeBytes)))));
            foreach (var group in groups)
            {
                Groups.Add(group);
            }

            var rows = groups.SelectMany(group => group).ToList();
            var bytes = rows.Sum(row => row.SizeBytes ?? 0);
            TotalText = rows.Count == 0 ? string.Empty : ResourceStrings.Plural("AppDetails_Total", rows.Count, ByteSize.Format(bytes));
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Looking up the details of {AppId} failed", item.App.Id);
            if (!scan.IsCancellationRequested)
            {
                HasError = true;
            }
        }
        finally
        {
            if (!scan.IsCancellationRequested)
            {
                IsScanning = false;
            }
        }
    }

    public void Close()
    {
        _scan?.Cancel();
        _scan = null;
        App = null;
        Groups.Clear();
        TotalText = string.Empty;
        IsScanning = false;
        HasError = false;
    }
}
