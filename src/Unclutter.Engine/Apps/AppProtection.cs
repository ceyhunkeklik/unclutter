using Unclutter.Core.Apps;

namespace Unclutter.Engine.Apps;

/// <summary>
/// Decides which apps Unclutter must never uninstall: system components, runtimes and drivers, Microsoft's own
/// app packages, and the apps the user protected.
/// </summary>
public static class AppProtection
{
    private static readonly string[] RuntimeNameParts =
    [
        "Visual C++",
        ".NET Runtime",
        ".NET Framework",
        "Windows Desktop Runtime",
        "ASP.NET Core",
        "Windows App Runtime",
        "Windows App SDK",
        "WebView2 Runtime",
        "Windows SDK",
        "Windows Software Development Kit",
    ];

    private static readonly string[] MicrosoftComponentPrefixes =
    [
        "Windows ",
        "Microsoft Windows ",
        "Microsoft Edge",
        "Microsoft Update Health Tools",
        "Update for ",
        "Security Update for ",
    ];

    /// <summary>True when a built-in rule protects the app, or its name contains one of the user's protected names.</summary>
    public static bool IsProtected(InstalledApp app, IReadOnlyList<string> userProtected) =>
        IsProtected(app) ||
        userProtected.Any(name => !string.IsNullOrWhiteSpace(name) &&
            app.DisplayName.Contains(name.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>True when a built-in rule protects the app. These rules cannot be turned off.</summary>
    public static bool IsProtected(InstalledApp app)
    {
        if (app.IsSystemComponent)
        {
            return true;
        }

        var name = app.DisplayName;

        if (name.Contains("driver", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        // Microsoft's own app packages are part of Windows or come with it.
        if (app.Kind == AppKind.Package && IsMicrosoft(app.Publisher))
        {
            return true;
        }

        if (IsMicrosoft(app.Publisher))
        {
            if (Array.Exists(RuntimeNameParts, part => name.Contains(part, StringComparison.OrdinalIgnoreCase)) ||
                Array.Exists(MicrosoftComponentPrefixes, prefix => name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsMicrosoft(string? publisher) =>
        publisher is not null && publisher.StartsWith("Microsoft", StringComparison.OrdinalIgnoreCase);
}
