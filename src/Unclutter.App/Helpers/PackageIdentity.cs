using System.Runtime.InteropServices;
using System.Text;

namespace Unclutter.App.Helpers;

/// <summary>
/// Whether the app runs from an MSIX package (the Microsoft Store build), as opposed to the portable zip or the
/// Windows Installer package.
/// </summary>
internal static class PackageIdentity
{
    private const int ErrorInsufficientBuffer = 122;

    public static bool IsPackaged { get; } = DetectPackaged();

    /// <summary>
    /// The execution alias that starts this package's Unclutter.exe, declared in Package.appxmanifest. Windows does not
    /// start a program inside a package by its path, but it does start it through its alias, with the package's identity.
    /// Null when the app is not packaged or the alias does not exist.
    /// </summary>
    public static string? ExecutionAlias
    {
        get
        {
            var alias = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "WindowsApps", "Unclutter.exe");
            return IsPackaged && File.Exists(alias) ? alias : null;
        }
    }

    private static bool DetectPackaged()
    {
        // With no buffer the call fails with ERROR_INSUFFICIENT_BUFFER when the process has a package, and with
        // APPMODEL_ERROR_NO_PACKAGE (15700) when it has not.
        uint length = 0;
        return GetCurrentPackageFullName(ref length, null) == ErrorInsufficientBuffer;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetCurrentPackageFullName(ref uint packageFullNameLength, StringBuilder? packageFullName);
}
