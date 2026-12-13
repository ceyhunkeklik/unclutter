using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using Unclutter.App.ViewModels;
using Unclutter.Core;
using Unclutter.Core.Localization;
using Unclutter.Core.Settings;
using Unclutter.Engine.Settings;

namespace Unclutter.App.Services;

/// <summary>
/// The user's settings, kept in %LocalAppData%\Unclutter\settings.json and copied into the engine's options.
/// </summary>
public sealed class SettingsService
{
    public static readonly string DataFolder =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Unclutter");

    private static readonly string FilePath = Path.Combine(DataFolder, "settings.json");

    private readonly UnclutterOptions _options;
    private readonly ILogger<SettingsService> _logger;
    private UserSettings _settings;

    public SettingsService(UnclutterOptions options, ILogger<SettingsService> logger)
    {
        _options = options;
        _logger = logger;
        _settings = Load();
        _settings.ApplyTo(_options);
    }

    public event EventHandler<ElementTheme>? ThemeChanged;

    public ElementTheme Theme
    {
        get => _settings.Theme switch
        {
            AppTheme.Light => ElementTheme.Light,
            AppTheme.Dark => ElementTheme.Dark,
            _ => ElementTheme.Default,
        };
        set
        {
            var theme = value switch
            {
                ElementTheme.Light => AppTheme.Light,
                ElementTheme.Dark => AppTheme.Dark,
                _ => AppTheme.System,
            };
            if (Update(_settings with { Theme = theme }))
            {
                ThemeChanged?.Invoke(this, value);
            }
        }
    }

    /// <summary>The language picked in Settings, or empty to follow Windows. A change applies after a restart.</summary>
    public string Language
    {
        get => _settings.Language;
        set => Update(_settings with { Language = AppLanguages.Normalize(value) }, $"Language set to '{value}'");
    }

    /// <summary>When on, uninstallers are not started and nothing is removed; Unclutter only reports what it would do.</summary>
    public bool DryRun
    {
        get => _settings.DryRun;
        set => Update(_settings with { DryRun = value }, $"Dry run turned {(value ? "on" : "off")}");
    }

    /// <summary>When on, uninstallers run quietly when Unclutter knows how; others run as usual.</summary>
    public bool QuietUninstall
    {
        get => _settings.QuietUninstall;
        set => Update(_settings with { QuietUninstall = value }, $"Quiet uninstall turned {(value ? "on" : "off")}");
    }

    public bool UseRecycleBin
    {
        get => _settings.UseRecycleBin;
        set => Update(_settings with { UseRecycleBin = value }, $"Recycle Bin turned {(value ? "on" : "off")}");
    }

    public bool BackUpRegistry
    {
        get => _settings.BackUpRegistry;
        set => Update(_settings with { BackUpRegistry = value }, $"Registry backup turned {(value ? "on" : "off")}");
    }

    /// <summary>When on, Unclutter asks GitHub at start whether a newer release exists.</summary>
    public bool CheckForUpdates
    {
        get => _settings.CheckForUpdates;
        set => Update(_settings with { CheckForUpdates = value }, $"Update check turned {(value ? "on" : "off")}");
    }

    /// <summary>Whether the first-run tour is still to be shown; off once the user finished or skipped it.</summary>
    public bool ShowFirstRunHint
    {
        get => _settings.ShowFirstRunHint;
        set => Update(_settings with { ShowFirstRunHint = value });
    }

    public IReadOnlyList<string> ProtectedApps => _settings.ProtectedApps;

    public void AddProtectedApp(string name)
    {
        if (Update(_settings.WithProtectedApp(name), $"Protected apps named like '{name.Trim()}'"))
        {
            WeakReferenceMessenger.Default.Send(new ProtectedAppsChangedMessage());
        }
    }

    public void RemoveProtectedApp(string name)
    {
        if (Update(_settings.WithoutProtectedApp(name), $"No longer protecting apps named like '{name}'"))
        {
            WeakReferenceMessenger.Default.Send(new ProtectedAppsChangedMessage());
        }
    }

    private bool Update(UserSettings settings, string? logMessage = null)
    {
        if (settings == _settings || UserSettingsJson.Write(settings) == UserSettingsJson.Write(_settings))
        {
            return false;
        }

        _settings = settings;
        _settings.ApplyTo(_options);
        if (logMessage is not null)
        {
            _logger.LogInformation("{Change}", logMessage);
        }

        Save();
        return true;
    }

    private UserSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var settings = UserSettingsJson.Read(File.ReadAllText(FilePath), out var valid);
                if (!valid)
                {
                    _logger.LogWarning("Settings file is not valid; using defaults");
                }

                return settings;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Settings could not be read; using defaults");
        }

        return new UserSettings();
    }

    private void Save()
    {
        try
        {
            Directory.CreateDirectory(DataFolder);
            File.WriteAllText(FilePath, UserSettingsJson.Write(_settings));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Settings could not be saved");
        }
    }
}
