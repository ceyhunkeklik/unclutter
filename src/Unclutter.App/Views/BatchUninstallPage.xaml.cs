using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Unclutter.App.Helpers;
using Unclutter.App.Services;
using Unclutter.App.ViewModels;
using Unclutter.Core.Apps;

namespace Unclutter.App.Views;

/// <summary>
/// Uninstalls the apps chosen in the list one after another, then offers to review all their leftovers at once.
/// </summary>
public sealed partial class BatchUninstallPage : Page
{
    public BatchUninstallPage()
    {
        ViewModel = App.Current.Services.GetRequiredService<BatchUninstallViewModel>();
        InitializeComponent();
    }

    public BatchUninstallViewModel ViewModel { get; }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (e.NavigationMode == NavigationMode.New && e.Parameter is IReadOnlyList<InstalledApp> apps)
        {
            var closer = App.Current.Services.GetRequiredService<RunningAppCloser>();
            await ViewModel.RunAsync(apps, app => closer.CloseAsync(XamlRoot, app), app => Dialogs.AskRetryWithWindowAsync(XamlRoot, app));
        }
    }

    private void OnStopClick(object sender, RoutedEventArgs e) => ViewModel.Stop();

    private void OnReviewClick(object sender, RoutedEventArgs e) => Frame.Navigate(typeof(LeftoversPage), ViewModel.RemovedApps);

    private void OnDoneClick(object sender, RoutedEventArgs e) => Frame.Navigate(typeof(AppListPage));
}
