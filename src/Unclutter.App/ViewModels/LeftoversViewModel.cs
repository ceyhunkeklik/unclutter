using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;
using Unclutter.App.Helpers;
using Unclutter.Core.Apps;
using Unclutter.Core.Cleanup;
using Unclutter.Core.Formatting;
using Unclutter.Core.Leftovers;

namespace Unclutter.App.ViewModels;

/// <summary>
/// Looks for what one or more uninstalled apps left behind and lets the user review it.
/// </summary>
public partial class LeftoversViewModel : ObservableObject
{
    private readonly ILeftoverScanner _scanner;
    private readonly IOrphanScanner _orphanScanner;
    private readonly ICleanupService _cleanup;
    private readonly IAppInventory _inventory;
    private readonly ILogger<LeftoversViewModel> _logger;
    private readonly List<LeftoverItemViewModel> _items = [];

    public LeftoversViewModel(
        ILeftoverScanner scanner,
        IOrphanScanner orphanScanner,
        ICleanupService cleanup,
        IAppInventory inventory,
        ILogger<LeftoversViewModel> logger)
    {
        _scanner = scanner;
        _orphanScanner = orphanScanner;
        _cleanup = cleanup;
        _inventory = inventory;
        _logger = logger;
        Title = string.Empty;
        Hint = string.Empty;
        SelectionText = string.Empty;
        ResultTitle = string.Empty;
        ResultMessage = string.Empty;
    }

    public ObservableCollection<LeftoverGroup> Groups { get; } = [];

    /// <summary>Items that could not be removed, with the reason, after a cleanup.</summary>
    public ObservableCollection<string> Failures { get; } = [];

    [ObservableProperty]
    public partial string Title { get; set; }

    [ObservableProperty]
    public partial string Hint { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty), nameof(HasItems), nameof(CanRemove))]
    public partial bool IsScanning { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasItems), nameof(CanRemove), nameof(IsEmpty))]
    public partial bool IsCleaning { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasItems), nameof(CanRemove), nameof(IsEmpty))]
    public partial bool IsCleaned { get; set; }

    [ObservableProperty]
    public partial string ResultTitle { get; set; }

    [ObservableProperty]
    public partial string ResultMessage { get; set; }

    [ObservableProperty]
    public partial bool HasFailures { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasBackup))]
    public partial string? BackupFolder { get; set; }

    public bool HasBackup => BackupFolder is not null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanRemove))]
    public partial int SelectedCount { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    public partial bool HasError { get; set; }

    [ObservableProperty]
    public partial string SelectionText { get; set; }

    public bool HasItems => !IsScanning && !IsCleaning && !IsCleaned && _items.Count > 0;

    public bool IsEmpty => !IsScanning && !IsCleaned && !HasError && _items.Count == 0;

    public bool CanRemove => HasItems && SelectedCount > 0;

    /// <summary>
    /// Scans for what the apps left behind and lists it once. Only reads; nothing is removed here.
    /// </summary>
    public async Task ScanAsync(IReadOnlyList<InstalledApp> apps)
    {
        if (apps.Count == 0)
        {
            return;
        }

        var title = apps.Count == 1
            ? ResourceStrings.Format("Leftovers_Title", apps[0].DisplayName)
            : ResourceStrings.Plural("Leftovers_TitleMany", apps.Count);
        await ScanAsync(title, ResourceStrings.Get("Leftovers_Hint"), () =>
        {
            var installed = _inventory.GetInstalledApps();
            var leftovers = LeftoverMerge.Combine(apps.Select(app => (app, _scanner.Scan(app, installed, CancellationToken.None))).ToList());
            foreach (var app in apps)
            {
                _logger.LogInformation("Found {Count} leftovers of {AppId}", leftovers.Count(leftover => leftover.App == app), app.Id);
            }

            foreach (var (app, item) in leftovers)
            {
                _logger.LogInformation(
                    "Leftover of {AppId} {Kind} {Confidence} {Reason}: {Path}", app.Id, item.Kind, item.Confidence, item.Reason, item.Path);
            }

            return leftovers
                .Select(leftover => new LeftoverItemViewModel(leftover.Item, apps.Count > 1 ? leftover.App.DisplayName : null))
                .ToList();
        });
    }

    /// <summary>
    /// Scans for what apps that are no longer installed left behind. Only reads; nothing is removed here, and
    /// nothing found starts selected.
    /// </summary>
    public async Task ScanOrphansAsync() =>
        await ScanAsync(ResourceStrings.Get("Leftovers_OrphansTitle"), ResourceStrings.Get("Leftovers_OrphansHint"), () =>
        {
            var items = _orphanScanner.Scan(_inventory.GetInstalledApps(), CancellationToken.None);
            _logger.LogInformation("Found {Count} leftovers of removed apps", items.Count);
            foreach (var item in items)
            {
                _logger.LogInformation("Orphaned {Kind} {Confidence} {Reason}: {Path}", item.Kind, item.Confidence, item.Reason, item.Path);
            }

            return items.Select(item => new LeftoverItemViewModel(item)).ToList();
        });

    private async Task ScanAsync(string title, string hint, Func<List<LeftoverItemViewModel>> scan)
    {
        Title = title;
        Hint = hint;
        SetItems(new List<LeftoverItemViewModel>());
        HasError = false;
        IsCleaned = false;
        Failures.Clear();
        HasFailures = false;
        BackupFolder = null;
        IsScanning = true;
        try
        {
            SetItems(await Task.Run(scan));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Scanning for leftovers failed: {Title}", title);
            HasError = true;
        }
        finally
        {
            IsScanning = false;
        }
    }

    /// <summary>
    /// Removes the selected items: files and folders go to the Recycle Bin and registry keys are backed up first,
    /// unless the user turned those off in Settings.
    /// The caller has already asked the user to confirm.
    /// </summary>
    public async Task RemoveSelectedAsync()
    {
        var selected = _items.Where(item => item.IsSelected).Select(item => item.Item).ToList();
        if (selected.Count == 0 || IsCleaning)
        {
            return;
        }

        IsCleaning = true;
        try
        {
            _logger.LogInformation("Removing {Count} leftovers", selected.Count);
            var result = await Task.Run(() => _cleanup.Clean(selected, CancellationToken.None));
            foreach (var item in result.Removed)
            {
                _logger.LogInformation("Removed {Kind}: {Path}", item.Kind, item.Path);
            }

            // A removed uninstall entry takes its app off the installed apps list.
            if (!result.DryRun && result.Removed.FirstOrDefault(item => item.Reason == LeftoverReason.BrokenUninstallEntry) is { } entry)
            {
                WeakReferenceMessenger.Default.Send(new AppUninstalledMessage(entry.Path));
            }

            foreach (var failed in result.Failed)
            {
                _logger.LogWarning("Could not remove {Path}: {Reason} {Detail}", failed.Item.Path, failed.Reason, failed.Detail);
            }

            if (result.BackupFolder is not null)
            {
                _logger.LogInformation("Registry backup written to {Folder}", result.BackupFolder);
            }

            ShowResult(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Removing leftovers failed");
            ResultTitle = ResourceStrings.Get("Cleanup_FailedTitle");
            ResultMessage = ResourceStrings.Get("Cleanup_Error");
            IsCleaned = true;
        }
        finally
        {
            IsCleaning = false;
        }
    }

    public void OpenBackupFolder()
    {
        if (BackupFolder is { } folder && Directory.Exists(folder))
        {
            Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
        }
    }

    /// <summary>Says how the removed items can be brought back, or that some cannot.</summary>
    private static string RestoreNote(CleanupResult result)
    {
        var note = string.Empty;
        if (result.Removed.Any(item => item.RegistryKey is null))
        {
            note += " " + ResourceStrings.Get(result.Recycled ? "Cleanup_RestoreFiles" : "Cleanup_FilesDeleted");
        }

        if (result.Removed.Any(item => item.RegistryKey is not null))
        {
            note += " " + ResourceStrings.Get(result.BackupFolder is not null ? "Cleanup_RestoreKeys" : "Cleanup_KeysNotBackedUp");
        }

        return note;
    }

    private void ShowResult(CleanupResult result)
    {
        ResultTitle = ResourceStrings.Get(result.DryRun
            ? "Cleanup_DryRunTitle"
            : result.Failed.Count == 0 ? "Cleanup_DoneTitle" : "Cleanup_PartlyDoneTitle");
        ResultMessage = result.DryRun
            ? ResourceStrings.Plural("Cleanup_DryRun", result.Removed.Count)
            : ResourceStrings.Plural("Cleanup_Done", result.Removed.Count, ByteSize.Format(result.RemovedBytes))
              + RestoreNote(result);

        Failures.Clear();
        foreach (var failed in result.Failed)
        {
            var reason = ResourceStrings.Get($"Cleanup_Failure{failed.Reason}");
            Failures.Add(failed.Reason == CleanupFailure.InUse && failed.Detail is { } files
                ? $"{failed.Item.Path}: {reason} ({files})"
                : $"{failed.Item.Path}: {reason}");
        }

        HasFailures = Failures.Count > 0;
        BackupFolder = result.BackupFolder;
        IsCleaned = true;
    }

    private void SetItems(IReadOnlyList<LeftoverItemViewModel> items)
    {
        foreach (var item in _items)
        {
            item.PropertyChanged -= OnItemChanged;
        }

        _items.Clear();
        _items.AddRange(items);
        foreach (var item in _items)
        {
            item.PropertyChanged += OnItemChanged;
        }

        Groups.Clear();
        foreach (var group in LeftoverGroup.Build(_items))
        {
            Groups.Add(group);
        }

        UpdateSelection();
        OnPropertyChanged(nameof(HasItems));
        OnPropertyChanged(nameof(IsEmpty));
    }

    private void OnItemChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(LeftoverItemViewModel.IsSelected))
        {
            UpdateSelection();
        }
    }

    private void UpdateSelection()
    {
        var selected = _items.Where(item => item.IsSelected).ToList();
        SelectedCount = selected.Count;
        var bytes = selected.Sum(item => item.Item.SizeBytes ?? 0);
        SelectionText = ResourceStrings.Plural("Leftovers_Selection", selected.Count, _items.Count, ByteSize.Format(bytes));
    }
}
