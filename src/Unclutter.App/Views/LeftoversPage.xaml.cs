using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Unclutter.App.Helpers;
using Unclutter.App.Services;
using Unclutter.App.ViewModels;
using Unclutter.Core;
using Unclutter.Core.Apps;

namespace Unclutter.App.Views;

/// <summary>
/// Shows what one or more uninstalled apps left behind, or what removed apps left behind in general.
/// </summary>
public sealed partial class LeftoversPage : Page
{
    /// <summary>The navigation parameter that asks for the leftovers of apps that are no longer installed.</summary>
    public const string Orphans = "orphans";

    public LeftoversPage()
    {
        ViewModel = App.Current.Services.GetRequiredService<LeftoversViewModel>();
        InitializeComponent();
    }

    public LeftoversViewModel ViewModel { get; }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (e.NavigationMode != NavigationMode.New)
        {
            return;
        }

        if (e.Parameter is InstalledApp app)
        {
            await ViewModel.ScanAsync(new List<InstalledApp> { app });
        }
        else if (e.Parameter is IReadOnlyList<InstalledApp> apps)
        {
            await ViewModel.ScanAsync(apps);
        }
        else if (e.Parameter is Orphans)
        {
            await ViewModel.ScanOrphansAsync();
        }
    }

    private void OnDoneClick(object sender, RoutedEventArgs e) => Frame.Navigate(typeof(AppListPage));

    private void OnOpenBackupClick(object sender, RoutedEventArgs e) => ViewModel.OpenBackupFolder();

    /// <summary>Says what will happen to the selected items with the current safety settings.</summary>
    private static string ConfirmMessage()
    {
        var options = App.Current.Services.GetRequiredService<UnclutterOptions>();
        return ResourceStrings.Get(options.UseRecycleBin ? "Cleanup_ConfirmFiles" : "Cleanup_ConfirmFilesDeleted") + " " +
            ResourceStrings.Get(options.BackUpRegistry ? "Cleanup_ConfirmKeys" : "Cleanup_ConfirmKeysNoBackup");
    }

    private async void OnRemoveClick(object sender, RoutedEventArgs e)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            FlowDirection = AppLanguage.FlowDirection,
            Title = ResourceStrings.Plural("Cleanup_ConfirmTitle", ViewModel.SelectedCount),
            Content = new TextBlock { Text = ConfirmMessage(), TextWrapping = TextWrapping.Wrap },
            PrimaryButtonText = ResourceStrings.Get("Cleanup_ConfirmButton"),
            CloseButtonText = ResourceStrings.Get("Uninstall_CancelButton"),
            DefaultButton = ContentDialogButton.Close,
        };

        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
        {
            await ViewModel.RemoveSelectedAsync();
        }
    }
}
