using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Unclutter.App.Services;

namespace Unclutter.App.Helpers;

public static class Dialogs
{
    /// <summary>
    /// Shows a dialog whose default button is Cancel, or only an OK button when <paramref name="primaryButtonText"/>
    /// is null. Returns true when the primary button was chosen.
    /// </summary>
    public static async Task<bool> ConfirmAsync(XamlRoot root, string title, string message, string? primaryButtonText)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = root,
            FlowDirection = AppLanguage.FlowDirection,
            Title = title,
            Content = new ScrollViewer { Content = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap } },
            CloseButtonText = ResourceStrings.Get(primaryButtonText is null ? "Processes_OkButton" : "Uninstall_CancelButton"),
            DefaultButton = ContentDialogButton.Close,
        };
        if (primaryButtonText is not null)
        {
            dialog.PrimaryButtonText = primaryButtonText;
        }

        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    /// <summary>Asks whether to run an app's uninstaller again with its window, after a quiet uninstall did not remove it.</summary>
    public static Task<bool> AskRetryWithWindowAsync(XamlRoot root, Core.Apps.InstalledApp app) =>
        ConfirmAsync(
            root,
            ResourceStrings.Format("Uninstall_RetryTitle", app.DisplayName),
            ResourceStrings.Format("Uninstall_RetryMessage", app.DisplayName),
            ResourceStrings.Get("Uninstall_RetryButton"));
}
