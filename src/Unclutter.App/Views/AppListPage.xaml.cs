using System.ComponentModel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using Microsoft.Windows.Storage.Pickers;
using Unclutter.App.Helpers;
using Unclutter.App.Services;
using Unclutter.App.ViewModels;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;

namespace Unclutter.App.Views;

public sealed partial class AppListPage : Page
{
    /// <summary>True while the page itself changes the list's selection.</summary>
    private bool _syncingSelection;

    public AppListPage()
    {
        ViewModel = App.Current.Services.GetRequiredService<AppListViewModel>();
        Details = App.Current.Services.GetRequiredService<AppDetailsViewModel>();
        Home = App.Current.Services.GetRequiredService<HomeViewModel>();
        InitializeComponent();
        DropShadow.Receivers.Add(DropBackdrop);
        Home.PropertyChanged += OnHomeChanged;
        ViewModel.PropertyChanged += OnViewModelChanged;
        ViewModel.FilterApplied += OnFilterApplied;
        Unloaded += (_, _) =>
        {
            ViewModel.PropertyChanged -= OnViewModelChanged;
            ViewModel.FilterApplied -= OnFilterApplied;
            Home.PropertyChanged -= OnHomeChanged;
        };
    }

    public AppListViewModel ViewModel { get; }

    /// <summary>The panel beside the list that shows what the clicked app has on this PC.</summary>
    public AppDetailsViewModel Details { get; }

    /// <summary>Matches dropped and chosen programs to apps, and runs and reports uninstalls.</summary>
    public HomeViewModel Home { get; }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        var settings = App.Current.Services.GetRequiredService<SettingsService>();
        DryRunBar.IsOpen = settings.DryRun;
        ApplySelectionMode();
        if (!ViewModel.IsLoaded && !ViewModel.IsLoading)
        {
            await ViewModel.LoadCommand.ExecuteAsync(null);
        }

        if (settings.ShowFirstRunHint)
        {
            StartTour();
        }
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        base.OnNavigatedFrom(e);
        Details.Close();
    }

    /// <summary>Opens the clicked app in the side panel, where it can be uninstalled.</summary>
    private async void OnAppClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is AppItemViewModel item)
        {
            await Details.ShowAsync(item);
        }
    }

    /// <summary>The first-run tour: the list, the buttons above it and the safety settings.</summary>
    private void StartTour()
    {
        UpdateLayout();
        Tour.Start(
        [
            new(AppList, ResourceStrings.Get("Onboarding_List_Title"), ResourceStrings.Get("Onboarding_List_Body")),
            new(CommandBar, ResourceStrings.Get("Onboarding_Buttons_Title"), ResourceStrings.Get("Onboarding_Buttons_Body")),
            new(SettingsButton, ResourceStrings.Get("Onboarding_Safety_Title"), ResourceStrings.Get("Onboarding_Safety_Body")),
        ]);
    }

    /// <summary>The tour is shown once, whether the user finished it or skipped it.</summary>
    private void OnTourFinished(object? sender, EventArgs e) =>
        App.Current.Services.GetRequiredService<SettingsService>().ShowFirstRunHint = false;

    private void OnSettingsClick(object sender, RoutedEventArgs e) => Frame.Navigate(typeof(SettingsPage));

    private void OnOrphansClick(object sender, RoutedEventArgs e) => Frame.Navigate(typeof(LeftoversPage), LeftoversPage.Orphans);

    private void OnStopWaitingClick(object sender, RoutedEventArgs e) => Home.StopWaiting();

    /// <summary>The progress of an uninstall is shown above the list, so the panel gives way to it.</summary>
    private void OnHomeChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(HomeViewModel.IsUninstalling) && Home.IsUninstalling)
        {
            Details.Close();
        }
    }

    private async void OnChooseClick(object sender, RoutedEventArgs e)
    {
        var picker = new FileOpenPicker(XamlRoot.ContentIslandEnvironment.AppWindowId)
        {
            SuggestedStartLocation = PickerLocationId.ComputerFolder,
        };
        picker.FileTypeFilter.Add(".exe");
        picker.FileTypeFilter.Add(".lnk");

        var result = await picker.PickSingleFileAsync();
        if (result is not null)
        {
            await ShowAppOfPathAsync(result.Path);
        }
    }

    /// <summary>Finds the app that owns a dropped or chosen item and opens it in the panel, or explains why none was found.</summary>
    public async Task ShowAppOfPathAsync(string path)
    {
        await Home.SelectFromPathAsync(path);
        if (Home.SelectedApp is { } item)
        {
            Home.SelectedApp = null;
            await Details.ShowAsync(item);
        }
        else if (Home.HasMessage)
        {
            // Why no app was found is a short notice, so it is a small dialog rather than another bar in the list.
            var (title, message) = (Home.MessageTitle, Home.Message);
            Home.HasMessage = false;
            await Dialogs.ConfirmAsync(XamlRoot, title, message, primaryButtonText: null);
        }
    }

    private void OnDragOver(object sender, DragEventArgs e)
    {
        if (!e.DataView.Contains(StandardDataFormats.StorageItems))
        {
            e.AcceptedOperation = DataPackageOperation.None;
            return;
        }

        e.AcceptedOperation = DataPackageOperation.Link;
        e.DragUIOverride.IsCaptionVisible = false;
        DropOverlay.Opacity = 1;
    }

    private void OnDragLeave(object sender, DragEventArgs e) => DropOverlay.Opacity = 0;

    private async void OnDrop(object sender, DragEventArgs e)
    {
        DropOverlay.Opacity = 0;
        if (!e.DataView.Contains(StandardDataFormats.StorageItems))
        {
            return;
        }

        var items = await e.DataView.GetStorageItemsAsync();
        if (items.Count > 0 && items[0] is IStorageItem item && !string.IsNullOrEmpty(item.Path))
        {
            await ShowAppOfPathAsync(item.Path);
        }
    }

    private void OnCloseDetailsClick(object sender, RoutedEventArgs e) => Details.Close();

    /// <summary>
    /// The panel is transparent, like the window behind it, so the list is cut off where the panel covers it
    /// instead of showing through.
    /// </summary>
    private void UpdateListClip() =>
        ListContent.Clip = DetailsView.IsPaneOpen
            ? new RectangleGeometry
            {
                Rect = new Windows.Foundation.Rect(
                    0, 0, Math.Max(0, ListContent.ActualWidth - DetailsView.OpenPaneLength), ListContent.ActualHeight),
            }
            : null;

    private void OnPaneOpening(SplitView sender, object args) => UpdateListClip();

    private void OnPaneClosed(SplitView sender, object args) => UpdateListClip();

    private void OnListSizeChanged(object sender, SizeChangedEventArgs e) => UpdateListClip();

    private void OnPaneClosing(SplitView sender, SplitViewPaneClosingEventArgs args) => Details.Close();

    private void OnEscapeInvoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        Details.Close();
        args.Handled = true;
    }

    private async void OnUninstallDetailsClick(object sender, RoutedEventArgs e)
    {
        if (Details.App is { } app)
        {
            await UninstallFlow.RunAsync(Frame, XamlRoot, Home, app);
        }
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AppListViewModel.IsSelecting))
        {
            ApplySelectionMode();
        }
    }

    /// <summary>In select mode the list allows several apps to be checked; otherwise a click opens an app.</summary>
    private void ApplySelectionMode()
    {
        _syncingSelection = true;
        AppList.SelectedItem = null;
        AppList.SelectionMode = ViewModel.IsSelecting ? ListViewSelectionMode.Multiple : ListViewSelectionMode.Single;
        _syncingSelection = false;
        RestoreSelection();
    }

    private void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingSelection || ViewModel.IsApplyingFilter || !ViewModel.IsSelecting)
        {
            return;
        }

        foreach (var item in e.RemovedItems.OfType<AppItemViewModel>())
        {
            ViewModel.SetChecked(item, false);
        }

        // Protected apps cannot be uninstalled, so they do not stay selected.
        var refused = e.AddedItems.OfType<AppItemViewModel>().Where(item => !ViewModel.SetChecked(item, true)).ToList();
        if (refused.Count > 0)
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                _syncingSelection = true;
                foreach (var item in refused)
                {
                    AppList.SelectedItems.Remove(item);
                }

                _syncingSelection = false;
            });
        }
    }

    private void OnFilterApplied(object? sender, EventArgs e) => RestoreSelection();

    /// <summary>Shows the checked apps that are visible as selected.</summary>
    private void RestoreSelection()
    {
        if (!ViewModel.IsSelecting)
        {
            return;
        }

        _syncingSelection = true;
        foreach (var item in ViewModel.Apps.Where(item => item.IsChecked && !AppList.SelectedItems.Contains(item)))
        {
            AppList.SelectedItems.Add(item);
        }

        _syncingSelection = false;
    }

    private async void OnUninstallCheckedClick(object sender, RoutedEventArgs e)
    {
        var apps = ViewModel.CheckedApps;
        if (apps.Count == 0)
        {
            return;
        }

        var names = string.Join(Environment.NewLine, apps.Take(15).Select(app => app.DisplayName));
        if (apps.Count > 15)
        {
            names += Environment.NewLine + "…";
        }

        if (await Dialogs.ConfirmAsync(
                XamlRoot,
                ResourceStrings.Plural("Batch_ConfirmTitle", apps.Count),
                ResourceStrings.Get("Batch_ConfirmMessage") + Environment.NewLine + Environment.NewLine + names,
                ResourceStrings.Get("Uninstall_ConfirmButton")))
        {
            ViewModel.IsSelecting = false;
            Frame.Navigate(typeof(BatchUninstallPage), apps);
        }
    }
}
