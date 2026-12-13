using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Unclutter.App.Services;
using Unclutter.App.ViewModels;
using Unclutter.App.Views;
using Unclutter.Core.Apps;
using Microsoft.Extensions.DependencyInjection;

namespace Unclutter.App.Helpers;

/// <summary>
/// The steps from "Uninstall" to the leftovers review: confirm, close the app if it runs, run its uninstaller.
/// </summary>
public static class UninstallFlow
{
    /// <summary>
    /// Asks the user to confirm, then uninstalls <paramref name="app"/> on the app list, which shows the progress,
    /// and opens its leftovers when it was removed.
    /// </summary>
    public static async Task RunAsync(Frame frame, XamlRoot xamlRoot, HomeViewModel home, AppItemViewModel app)
    {
        if (home.IsBusy)
        {
            return;
        }

        var confirmed = await Dialogs.ConfirmAsync(
            xamlRoot,
            ResourceStrings.Format("Uninstall_ConfirmTitle", app.DisplayName),
            ResourceStrings.Get(
                app.App.Kind == AppKind.Package ? "Uninstall_ConfirmPackageMessage"
                : await home.IsQuietAsync(app.App) ? "Uninstall_ConfirmQuietMessage"
                : "Uninstall_ConfirmMessage"),
            ResourceStrings.Get("Uninstall_ConfirmButton"));
        if (!confirmed ||
            !await App.Current.Services.GetRequiredService<RunningAppCloser>().CloseAsync(xamlRoot, app.App, busy => home.IsBusy = busy))
        {
            return;
        }

        home.HasMessage = false;
        home.SelectedApp = app;
        if (await home.UninstallSelectedAsync(removing => Dialogs.AskRetryWithWindowAsync(xamlRoot, removing)) is { } removed)
        {
            frame.Navigate(typeof(LeftoversPage), removed);
        }
    }
}
