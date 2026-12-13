using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Serilog;
using Unclutter.App.Helpers;
using Unclutter.App.Services;
using Unclutter.App.Services.Elevation;
using Unclutter.App.ViewModels;
using Unclutter.Core;
using Unclutter.Core.Abstractions;
using Unclutter.Core.Apps;
using Unclutter.Core.Cleanup;
using Unclutter.Core.Leftovers;
using Unclutter.Core.Processes;
using Unclutter.Core.Uninstall;
using Unclutter.Engine.Apps;
using Unclutter.Engine.Cleanup;
using Unclutter.Engine.Elevation;
using Unclutter.Engine.Leftovers;
using Unclutter.Engine.Platform;
using Unclutter.Engine.Processes;
using Unclutter.Engine.Uninstall;
using Unclutter.Engine.Updates;

namespace Unclutter.App;

public partial class App : Application
{
    private readonly IHost _host;
    private MainWindow? _window;
    private bool _showingError;

    public static new App Current => (App)Application.Current;

    public IServiceProvider Services => _host.Services;

    public App()
    {
        InitializeComponent();

        var builder = Host.CreateApplicationBuilder();

        var logDirectory = Path.Combine(SettingsService.DataFolder, "Logs");

        builder.Services.AddSerilog(config => config
            .MinimumLevel.Information()
            .WriteTo.File(
                Path.Combine(logDirectory, "unclutter-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 14));

        builder.Services.AddSingleton<IRegistry, WindowsRegistry>();
        builder.Services.AddSingleton<IFileSystem, WindowsFileSystem>();
        builder.Services.AddSingleton<IShortcutResolver, ShellShortcutResolver>();
        builder.Services.AddSingleton<IPackageManager, WindowsPackageManager>();
        builder.Services.AddSingleton<RegistryAppInventory>();
        builder.Services.AddSingleton<PackageAppInventory>();
        builder.Services.AddSingleton<IAppInventory, CombinedAppInventory>();
        builder.Services.AddSingleton<IAppMatcher, DroppedItemMatcher>();
        builder.Services.AddSingleton(new UnclutterOptions());
        builder.Services.AddSingleton<IProcessRunner, JobProcessRunner>();
        builder.Services.AddSingleton<QuietCommandBuilder>();
        builder.Services.AddSingleton(ElevationContext.Current());
        builder.Services.AddSingleton<IElevatedHelper, ElevatedHelperClient>();
        builder.Services.AddSingleton<UninstallRunner>();
        builder.Services.AddSingleton<IUninstallRunner, ElevatingUninstallRunner>();
        builder.Services.AddSingleton<IRunningProcesses, SystemProcesses>();
        builder.Services.AddSingleton<AppProcessCloser>();
        builder.Services.AddSingleton(ScanLocations.FromEnvironment());
        builder.Services.AddSingleton<ILeftoverScanner, LeftoverScanner>();
        builder.Services.AddSingleton<IOrphanScanner, OrphanScanner>();
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<IRecycleBin, WindowsRecycleBin>();
        builder.Services.AddSingleton<IRegistryWriter, WindowsRegistryWriter>();
        builder.Services.AddSingleton<CleanupService>();
        builder.Services.AddSingleton<ICleanupService, ElevatingCleanupService>();
        builder.Services.AddSingleton<WindowFileDropService>();
        builder.Services.AddSingleton<AppIconService>();
        builder.Services.AddSingleton<RunningAppCloser>();
        builder.Services.AddSingleton<BatchUninstaller>();
        builder.Services.AddSingleton<AppListViewModel>();
        builder.Services.AddSingleton<AppDetailsViewModel>();
        builder.Services.AddSingleton<HomeViewModel>();
        builder.Services.AddSingleton<LeftoversViewModel>();
        builder.Services.AddSingleton<BatchUninstallViewModel>();
        builder.Services.AddSingleton<SettingsService>();
        builder.Services.AddSingleton<SettingsViewModel>();
        builder.Services.AddSingleton(new UpdateChecker(new HttpClient { Timeout = TimeSpan.FromMinutes(10) }));
        builder.Services.AddSingleton<UpdateViewModel>();
        builder.Services.AddSingleton<MainWindow>();

        _host = builder.Build();

        UnhandledException += OnUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
        AppDomain.CurrentDomain.UnhandledException += OnFatalException;
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        if (SynchronizationContext.Current is { } uiContext)
        {
            SynchronizationContext.SetSynchronizationContext(new ErrorCatchingSynchronizationContext(uiContext, OnUiError));
        }

        AppLanguage.Apply(_host.Services.GetRequiredService<SettingsService>().Language);
        _host.Start();

        var logger = _host.Services.GetRequiredService<ILogger<App>>();
        logger.LogInformation("Unclutter {Version} started", AppVersion.Current);

        _window = _host.Services.GetRequiredService<MainWindow>();
        _window.Closed += OnMainWindowClosed;
        _window.Activate();

        _ = _host.Services.GetRequiredService<UpdateViewModel>().CheckAtStartAsync();
    }

    /// <summary>Closes the main window, which ends the app.</summary>
    public void Quit() => _window?.Close();

    private void OnMainWindowClosed(object sender, WindowEventArgs args)
    {
        _host.Services.GetRequiredService<ILogger<App>>().LogInformation("Unclutter is closing");
        _host.StopAsync().GetAwaiter().GetResult();
        _host.Dispose();
    }

    /// <summary>An error on the UI thread that nothing caught: log it, keep the app running and tell the user.</summary>
    private void OnUnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        OnUiError(e.Exception);
    }

    private void OnUiError(Exception exception)
    {
        Logger.LogError(exception, "Unhandled exception");
        ShowErrorDialog();
    }

    /// <summary>A failed background task that nobody awaited: log it so it is not lost.</summary>
    private void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        Logger.LogError(e.Exception, "Unobserved task exception");
        e.SetObserved();
    }

    /// <summary>An error the process cannot survive: log it before Windows ends the app.</summary>
    private void OnFatalException(object sender, System.UnhandledExceptionEventArgs e)
    {
        Logger.LogCritical(e.ExceptionObject as Exception, "Fatal unhandled exception");
    }

    private ILogger<App> Logger => _host.Services.GetRequiredService<ILogger<App>>();

    private async void ShowErrorDialog()
    {
        if (_showingError || _window?.Content?.XamlRoot is not { } root)
        {
            return;
        }

        _showingError = true;
        try
        {
            var dialog = new ContentDialog
            {
                XamlRoot = root,
                FlowDirection = AppLanguage.FlowDirection,
                Title = ResourceStrings.Get("Error_Title"),
                Content = new TextBlock { Text = ResourceStrings.Get("Error_Message"), TextWrapping = TextWrapping.Wrap },
                PrimaryButtonText = ResourceStrings.Get("Error_OpenLogs"),
                CloseButtonText = ResourceStrings.Get("Error_Continue"),
                DefaultButton = ContentDialogButton.Close,
            };

            if (await dialog.ShowAsync() == ContentDialogResult.Primary)
            {
                _host.Services.GetRequiredService<SettingsViewModel>().OpenLogFolder();
            }
        }
        catch (Exception ex)
        {
            // Another dialog may be open; the error is already logged.
            Logger.LogWarning(ex, "The error dialog could not be shown");
        }
        finally
        {
            _showingError = false;
        }
    }
}
