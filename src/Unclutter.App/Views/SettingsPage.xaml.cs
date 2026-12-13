using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Unclutter.App.Helpers;
using Unclutter.App.Services;
using Unclutter.App.ViewModels;

namespace Unclutter.App.Views;

public sealed partial class SettingsPage : Page
{
    private bool _updatingSwitches;

    public SettingsPage()
    {
        ViewModel = App.Current.Services.GetRequiredService<SettingsViewModel>();
        InitializeComponent();

        _updatingSwitches = true;
        RecycleBinSwitch.IsOn = ViewModel.UseRecycleBin;
        BackupSwitch.IsOn = ViewModel.BackUpRegistry;
        _updatingSwitches = false;
    }

    public SettingsViewModel ViewModel { get; }

    public UpdateViewModel Updates { get; } = App.Current.Services.GetRequiredService<UpdateViewModel>();

    private async void OnCheckNowClick(object sender, RoutedEventArgs e) => await Updates.CheckAsync();

    private async void OnRecycleBinToggled(object sender, RoutedEventArgs e)
    {
        if (_updatingSwitches)
        {
            return;
        }

        if (RecycleBinSwitch.IsOn || await ConfirmTurnOffAsync("Settings_RecycleBinConfirm"))
        {
            ViewModel.UseRecycleBin = RecycleBinSwitch.IsOn;
        }
        else
        {
            SetSwitch(RecycleBinSwitch, true);
        }
    }

    private async void OnBackupToggled(object sender, RoutedEventArgs e)
    {
        if (_updatingSwitches)
        {
            return;
        }

        if (BackupSwitch.IsOn || await ConfirmTurnOffAsync("Settings_BackupConfirm"))
        {
            ViewModel.BackUpRegistry = BackupSwitch.IsOn;
        }
        else
        {
            SetSwitch(BackupSwitch, true);
        }
    }

    /// <summary>Asks before a safety setting is turned off. Keeping it on is the default answer.</summary>
    private async Task<bool> ConfirmTurnOffAsync(string resource)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            FlowDirection = AppLanguage.FlowDirection,
            Title = ResourceStrings.Get(resource + "Title"),
            Content = new TextBlock { Text = ResourceStrings.Get(resource + "Message"), TextWrapping = TextWrapping.Wrap },
            PrimaryButtonText = ResourceStrings.Get("Settings_TurnOffButton"),
            CloseButtonText = ResourceStrings.Get("Settings_KeepOnButton"),
            DefaultButton = ContentDialogButton.Close,
        };

        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    private void SetSwitch(ToggleSwitch toggle, bool isOn)
    {
        _updatingSwitches = true;
        toggle.IsOn = isOn;
        _updatingSwitches = false;
    }

    private async void OnProtectedTextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason == AutoSuggestionBoxTextChangeReason.UserInput)
        {
            var text = sender.Text;
            var names = await ViewModel.SuggestAppNamesAsync(text);
            if (sender.Text == text)
            {
                sender.ItemsSource = names;
            }
        }
    }

    private void OnProtectedQuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args) =>
        AddProtected(args.ChosenSuggestion as string ?? args.QueryText);

    private void OnProtectedAddClick(object sender, RoutedEventArgs e) => AddProtected(ProtectedBox.Text);

    private void AddProtected(string name)
    {
        if (!string.IsNullOrWhiteSpace(name))
        {
            ViewModel.AddProtectedApp(name);
            ProtectedBox.Text = string.Empty;
            ProtectedBox.ItemsSource = null;
        }
    }

    private void OnProtectedRemoveClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string name })
        {
            ViewModel.RemoveProtectedApp(name);
            ProtectedBox.Focus(FocusState.Programmatic);
        }
    }

    private void OnOpenLogsClick(object sender, RoutedEventArgs e) => ViewModel.OpenLogFolder();

    private void OnRestartClick(object sender, RoutedEventArgs e) => ViewModel.Restart();

    private void OnOpenBackupsClick(object sender, RoutedEventArgs e) => ViewModel.OpenBackupFolder();
}
