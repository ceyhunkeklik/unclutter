using System.Runtime.InteropServices;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Unclutter.App.Helpers;
using Unclutter.App.Services;
using Unclutter.App.ViewModels;
using Unclutter.App.Views;
using Windows.Graphics;
using Windows.System;

namespace Unclutter.App;

public sealed partial class MainWindow : Window
{
    // Sizes in effective pixels; they are scaled by the window's DPI before use.
    private const int DefaultWidth = MinimumWidth;
    private const int DefaultHeight = MaximumHeight;
    private const int MinimumWidth = 720;
    private const int MinimumHeight = 520;
    private const int MaximumWidth = 1280;
    private const int MaximumHeight = 900;

    private readonly OverlappedPresenter _presenter = OverlappedPresenter.Create();

    public MainWindow()
    {
        Updates = App.Current.Services.GetRequiredService<UpdateViewModel>();
        InitializeComponent();

        Title = ResourceStrings.Get("AppDisplayName");
        RootGrid.FlowDirection = AppLanguage.FlowDirection;
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);

        // The window has a maximum size, so maximizing (also by double-clicking the title bar) is turned off.
        _presenter.IsMaximizable = false;
        AppWindow.SetPresenter(_presenter);

        var scale = GetScale();
        ApplySizeLimits(scale);
        // The window opens as narrow and as tall as allowed, but never taller than the screen's work area, and centered on it.
        var workArea = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary).WorkArea;
        var size = new SizeInt32(Scale(DefaultWidth, scale), Math.Min(Scale(DefaultHeight, scale), workArea.Height));
        AppWindow.MoveAndResize(new RectInt32(
            workArea.X + (workArea.Width - size.Width) / 2,
            workArea.Y + (workArea.Height - size.Height) / 2,
            size.Width,
            size.Height));

        RootGrid.Loaded += (_, _) => RootGrid.XamlRoot.Changed += (_, _) => ApplySizeLimits(GetScale());

        ContentFrame.Navigated += (_, _) => AppTitleBar.IsBackButtonVisible = ContentFrame.CanGoBack;
        AppTitleBar.BackRequested += (_, _) => GoBack();

        // Alt+Left and the keyboard's Back key go back, like the title bar's back button.
        foreach (var (key, modifiers) in new[] { (VirtualKey.Left, VirtualKeyModifiers.Menu), (VirtualKey.GoBack, VirtualKeyModifiers.None) })
        {
            var accelerator = new KeyboardAccelerator { Key = key, Modifiers = modifiers };
            accelerator.Invoked += (_, args) => args.Handled = GoBack();
            RootGrid.KeyboardAccelerators.Add(accelerator);
        }

        // Drag and drop from Explorer into an app running as administrator needs the shell drop message.
        if (Environment.IsPrivilegedProcess)
        {
            var drops = App.Current.Services.GetRequiredService<WindowFileDropService>();
            drops.FileDropped += OnFileDropped;
            drops.Attach(WinRT.Interop.WindowNative.GetWindowHandle(this));
        }

        var settings = App.Current.Services.GetRequiredService<SettingsService>();
        RootGrid.RequestedTheme = settings.Theme;
        settings.ThemeChanged += (_, theme) => RootGrid.RequestedTheme = theme;

        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "Unclutter.ico"));

        ContentFrame.Navigate(typeof(AppListPage));
    }

    public UpdateViewModel Updates { get; }

    private async void OnInstallUpdateClick(object sender, RoutedEventArgs e)
    {
        if (await Updates.DownloadAndStartInstallerAsync())
        {
            // The installer replaces the app's files, so the app must not be running.
            App.Current.Quit();
        }
    }

    private void OnReleasePageClick(object sender, RoutedEventArgs e) => Updates.OpenReleasePage();

    private async void OnFileDropped(object? sender, string path)
    {
        if (ContentFrame.Content is not AppListPage)
        {
            ContentFrame.Navigate(typeof(AppListPage));
        }

        if (ContentFrame.Content is AppListPage page)
        {
            await page.ShowAppOfPathAsync(path);
        }
    }

    private void ApplySizeLimits(double scale)
    {
        _presenter.PreferredMinimumWidth = Scale(MinimumWidth, scale);
        _presenter.PreferredMinimumHeight = Scale(MinimumHeight, scale);
        _presenter.PreferredMaximumWidth = Scale(MaximumWidth, scale);
        _presenter.PreferredMaximumHeight = Scale(MaximumHeight, scale);
    }

    private double GetScale() => GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(this)) / 96.0;

    private static int Scale(int effectivePixels, double scale) => (int)Math.Round(effectivePixels * scale);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(nint hwnd);

    private bool GoBack()
    {
        if (!ContentFrame.CanGoBack)
        {
            return false;
        }

        ContentFrame.GoBack();
        return true;
    }
}
