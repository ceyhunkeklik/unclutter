using System.Diagnostics;
using System.Runtime.InteropServices;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;
using Unclutter.App.Helpers;
using Unclutter.App.Services;
using Unclutter.Core.Updates;
using Unclutter.Engine.Updates;

namespace Unclutter.App.ViewModels;

/// <summary>
/// Looks for a newer release on GitHub and, when the user asks, downloads its installer, checks its hash and starts it.
/// Installed copies (in Program Files\Unclutter) update through the installer; portable copies link to the release page.
/// </summary>
public partial class UpdateViewModel : ObservableObject
{
    private static readonly TimeSpan CheckTimeout = TimeSpan.FromSeconds(30);

    private readonly UpdateChecker _checker;
    private readonly SettingsService _settings;
    private readonly ILogger<UpdateViewModel> _logger;

    public UpdateViewModel(UpdateChecker checker, SettingsService settings, ILogger<UpdateViewModel> logger)
    {
        _checker = checker;
        _settings = settings;
        _logger = logger;
    }

    /// <summary>Whether this copy was installed by Unclutter's Windows Installer package, so it can update itself.</summary>
    public bool IsInstalled { get; } = string.Equals(
        Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Unclutter"),
        StringComparison.OrdinalIgnoreCase);

    public bool IsPortable => !IsInstalled && !IsStoreManaged;

    /// <summary>
    /// Whether the Microsoft Store installed this copy. The Store updates it, so the app does not check GitHub and
    /// Settings hides the update options.
    /// </summary>
    public bool IsStoreManaged { get; } = PackageIdentity.IsPackaged;

    public bool CanCheckForUpdates => !IsStoreManaged;

    public bool CheckForUpdates
    {
        get => _settings.CheckForUpdates;
        set
        {
            _settings.CheckForUpdates = value;
            OnPropertyChanged();
        }
    }

    /// <summary>The newer release, once one was found.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanInstall))]
    public partial AppUpdate? Update { get; private set; }

    /// <summary>Whether the update bar at the top of the window is shown.</summary>
    [ObservableProperty]
    public partial bool IsBarOpen { get; set; }

    /// <summary>The update bar's text.</summary>
    [ObservableProperty]
    public partial string BarMessage { get; private set; } = string.Empty;

    /// <summary>The result of the last check, shown in Settings.</summary>
    [ObservableProperty]
    public partial string Status { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle), nameof(CanInstall))]
    public partial bool IsBusy { get; private set; }

    public bool IsIdle => !IsBusy;

    public bool CanInstall => !IsBusy && Update?.Installer is not null && IsInstalled;

    /// <summary>Checks once at start when the user has not turned update checks off. Errors are only logged.</summary>
    public async Task CheckAtStartAsync()
    {
        if (_settings.CheckForUpdates && !IsStoreManaged)
        {
            await CheckAsync();
        }
    }

    /// <summary>Asks GitHub for the latest release and shows the update bar when it is newer.</summary>
    public async Task CheckAsync()
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        Status = ResourceStrings.Get("Update_Checking");
        try
        {
            using var timeout = new CancellationTokenSource(CheckTimeout);
            var runtimeId = RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "win-arm64" : "win-x64";
            var update = await _checker.CheckAsync(AppVersion.Current, runtimeId, timeout.Token);
            Update = update;
            if (update is null)
            {
                _logger.LogInformation("Checked for updates: {Version} is the latest", AppVersion.Current);
                Status = ResourceStrings.Get("Update_UpToDate");
                IsBarOpen = false;
                return;
            }

            _logger.LogInformation(
                "Unclutter {Version} is available at {Page}; installer: {Installer}",
                update.Version, update.ReleasePage, update.Installer?.Name ?? "none that can be verified");
            BarMessage = ResourceStrings.Format("Update_Available", update.Version, AppVersion.Current);
            Status = BarMessage;
            IsBarOpen = true;
        }
        catch (Exception ex) when (ex is HttpRequestException or InvalidDataException or OperationCanceledException)
        {
            _logger.LogWarning(ex, "Could not check for updates");
            Status = ResourceStrings.Get("Update_CheckFailed");
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>
    /// Downloads the installer, checks its SHA-256 hash, starts it and returns true so the app can close and the
    /// installer can replace its files. Windows asks for administrator approval. Returns false when that failed.
    /// </summary>
    public async Task<bool> DownloadAndStartInstallerAsync()
    {
        if (!CanInstall || Update is not { Installer: { } installer } update)
        {
            return false;
        }

        IsBusy = true;
        BarMessage = ResourceStrings.Format("Update_Downloading", update.Version);
        var folder = Path.Combine(Path.GetTempPath(), "Unclutter-update");
        var path = Path.Combine(folder, "Unclutter-setup.msi");
        try
        {
            _logger.LogInformation("Downloading {Url}", installer.DownloadUrl);
            Directory.CreateDirectory(folder);
            await using (var file = File.Create(path))
            {
                await _checker.DownloadAsync(installer, file, CancellationToken.None);
            }

            _logger.LogInformation("{Installer} matches its SHA-256 hash {Hash}; starting it", installer.Name, installer.Sha256);
            Process.Start(new ProcessStartInfo("msiexec.exe", (string[])["/i", path]) { UseShellExecute = false })?.Dispose();
            return true;
        }
        catch (Exception ex) when (ex is HttpRequestException or InvalidDataException or IOException
                                       or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            _logger.LogWarning(ex, "The update could not be downloaded or started");
            TryDelete(path);
            BarMessage = ResourceStrings.Get("Update_InstallFailed");
            return false;
        }
        finally
        {
            IsBusy = false;
        }
    }

    public void OpenReleasePage()
    {
        if (Update is { } update)
        {
            Process.Start(new ProcessStartInfo(update.ReleasePage.AbsoluteUri) { UseShellExecute = true })?.Dispose();
        }
    }

    private void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Could not delete {Path}", path);
        }
    }
}
