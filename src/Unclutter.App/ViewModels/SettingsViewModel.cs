using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using Unclutter.App.Helpers;
using Unclutter.App.Services;
using Unclutter.Core;
using Unclutter.Core.Apps;
using Unclutter.Core.Localization;

namespace Unclutter.App.ViewModels;

/// <summary>
/// The settings screen.
/// </summary>
public partial class SettingsViewModel : ObservableObject
{
    private static readonly ElementTheme[] Themes = [ElementTheme.Default, ElementTheme.Light, ElementTheme.Dark];

    private readonly SettingsService _settings;
    private readonly UnclutterOptions _options;
    private readonly IAppInventory _inventory;
    private readonly ILogger<SettingsViewModel> _logger;
    private List<string>? _appNames;

    public SettingsViewModel(SettingsService settings, UnclutterOptions options, IAppInventory inventory, ILogger<SettingsViewModel> logger)
    {
        _settings = settings;
        _options = options;
        _inventory = inventory;
        _logger = logger;
        ThemeIndex = Math.Max(0, Array.IndexOf(Themes, settings.Theme));
        Languages =
        [
            new LanguageOption(string.Empty, ResourceStrings.Get("Settings_LanguageSystem")),
            .. AppLanguages.Supported.Select(tag => new LanguageOption(tag, AppLanguage.NativeName(tag))),
        ];
        LanguageIndex = Math.Max(0, Languages.FindIndex(option => option.Tag == settings.Language));
        DryRun = settings.DryRun;
        QuietUninstall = settings.QuietUninstall;
        ProtectedApps = new ObservableCollection<ProtectedAppItem>(settings.ProtectedApps.Select(name => new ProtectedAppItem(name)));
    }

    [ObservableProperty]
    public partial int ThemeIndex { get; set; }

    [ObservableProperty]
    public partial bool DryRun { get; set; }

    [ObservableProperty]
    public partial bool QuietUninstall { get; set; }

    /// <summary>"Use Windows setting" first, then each translation by its own name.</summary>
    public List<LanguageOption> Languages { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NeedsRestart))]
    public partial int LanguageIndex { get; set; }

    /// <summary>The language was changed; it applies after a restart.</summary>
    public bool NeedsRestart => _settings.Language != AppLanguage.Chosen;

    public bool UseRecycleBin
    {
        get => _settings.UseRecycleBin;
        set
        {
            _settings.UseRecycleBin = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsRecycleBinOff));
        }
    }

    public bool BackUpRegistry
    {
        get => _settings.BackUpRegistry;
        set
        {
            _settings.BackUpRegistry = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsBackupOff));
        }
    }

    public bool IsRecycleBinOff => !UseRecycleBin;

    public bool IsBackupOff => !BackUpRegistry;

    /// <summary>The names the user protected. Built-in protection rules are not listed and cannot be removed.</summary>
    public ObservableCollection<ProtectedAppItem> ProtectedApps { get; }

    public bool HasNoProtectedApps => ProtectedApps.Count == 0;

    public string Version => AppVersion.Current;

    public void AddProtectedApp(string name)
    {
        _settings.AddProtectedApp(name);
        Refresh();
    }

    public void RemoveProtectedApp(string name)
    {
        _settings.RemoveProtectedApp(name);
        Refresh();
    }

    /// <summary>Names of installed apps that contain the text, for suggestions while typing.</summary>
    public async Task<IReadOnlyList<string>> SuggestAppNamesAsync(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return [];
        }

        if (_appNames is null)
        {
            try
            {
                var apps = await Task.Run(_inventory.GetInstalledApps);
                _appNames = apps.Where(app => !app.IsProtected).Select(app => app.DisplayName)
                    .Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.CurrentCultureIgnoreCase).ToList();
            }
            catch (Exception ex)
            {
                // Suggestions are a convenience; typing a name still works.
                _logger.LogWarning(ex, "Installed apps could not be read for suggestions");
                _appNames = [];
            }
        }

        return _appNames.Where(name => name.Contains(text.Trim(), StringComparison.CurrentCultureIgnoreCase)).Take(8).ToList();
    }

    public void OpenLogFolder() => OpenFolder(Path.Combine(SettingsService.DataFolder, "Logs"));

    public void OpenBackupFolder() => OpenFolder(_options.BackupFolder);

    partial void OnThemeIndexChanged(int value)
    {
        if (value >= 0 && value < Themes.Length)
        {
            _settings.Theme = Themes[value];
        }
    }

    partial void OnDryRunChanged(bool value) => _settings.DryRun = value;

    partial void OnQuietUninstallChanged(bool value) => _settings.QuietUninstall = value;

    partial void OnLanguageIndexChanged(int value)
    {
        if (value >= 0 && value < Languages.Count)
        {
            _settings.Language = Languages[value].Tag;
        }
    }

    /// <summary>Starts Unclutter again so a new language applies.</summary>
    public void Restart()
    {
        var reason = Microsoft.Windows.AppLifecycle.AppInstance.Restart(string.Empty);
        _logger.LogWarning("Unclutter could not restart itself: {Reason}", reason);
    }

    private void Refresh()
    {
        ProtectedApps.Clear();
        foreach (var name in _settings.ProtectedApps)
        {
            ProtectedApps.Add(new ProtectedAppItem(name));
        }

        _appNames = null;
        OnPropertyChanged(nameof(HasNoProtectedApps));
    }

    private static void OpenFolder(string folder)
    {
        Directory.CreateDirectory(folder);
        Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
    }
}

/// <summary>A language in the language list: its tag (empty for "Use Windows setting") and its name.</summary>
public sealed record LanguageOption(string Tag, string Name);

/// <summary>A name in the user's protected apps list.</summary>
public sealed record ProtectedAppItem(string Name)
{
    public string RemoveLabel => string.Format(CultureInfo.CurrentCulture, ResourceStrings.Get("Settings_ProtectedRemove"), Name);
}
