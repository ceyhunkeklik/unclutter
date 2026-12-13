using System.Globalization;
using Unclutter.Core;
using Unclutter.Core.Abstractions;
using Unclutter.Core.Apps;

namespace Unclutter.Engine.Apps;

/// <summary>
/// Reads installed apps from the uninstall keys of the machine (64-bit and 32-bit views) and the current user.
/// </summary>
public sealed class RegistryAppInventory(IRegistry registry, UnclutterOptions options) : IAppInventory
{
    public const string UninstallKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall";

    // Order matters: when the same app is registered twice, the first location wins.
    private static readonly (RegistryRoot Root, RegistryBitness Bitness, string Prefix)[] Locations =
    [
        (RegistryRoot.LocalMachine, RegistryBitness.Bit64, "HKLM64"),
        (RegistryRoot.LocalMachine, RegistryBitness.Bit32, "HKLM32"),
        (RegistryRoot.CurrentUser, RegistryBitness.Bit64, "HKCU"),
    ];

    private static readonly string[] SkippedReleaseTypes = ["Update", "Hotfix", "Security Update", "Service Pack"];

    public IReadOnlyList<InstalledApp> GetInstalledApps()
    {
        var apps = new List<InstalledApp>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (root, bitness, prefix) in Locations)
        {
            using var uninstallKey = registry.OpenKey(root, bitness, UninstallKeyPath);
            if (uninstallKey is null)
            {
                continue;
            }

            foreach (var keyName in uninstallKey.GetSubKeyNames())
            {
                using var appKey = uninstallKey.OpenSubKey(keyName);
                if (appKey is null)
                {
                    continue;
                }

                var app = ReadApp(appKey, keyName, prefix, root, bitness);
                if (app is not null && seen.Add(DuplicateKey(app)))
                {
                    apps.Add(app);
                }
            }
        }

        return apps;
    }

    private InstalledApp? ReadApp(
        IRegistryKey key,
        string keyName,
        string prefix,
        RegistryRoot root,
        RegistryBitness bitness)
    {
        var displayName = ReadString(key, "DisplayName");
        if (displayName is null)
        {
            return null;
        }

        // Updates and patches are listed under their parent product.
        if (ReadString(key, "ParentKeyName") is not null ||
            ReadString(key, "ReleaseType") is { } releaseType &&
            Array.Exists(SkippedReleaseTypes, type => type.Equals(releaseType, StringComparison.OrdinalIgnoreCase)))
        {
            return null;
        }

        var isWindowsInstaller = ReadNumber(key, "WindowsInstaller") == 1;
        var uninstallString = ReadString(key, "UninstallString");
        if (uninstallString is null && !isWindowsInstaller)
        {
            return null;
        }

        var app = new InstalledApp
        {
            Id = $@"{prefix}\{keyName}",
            KeyName = keyName,
            DisplayName = displayName,
            Publisher = ReadString(key, "Publisher"),
            Version = ReadString(key, "DisplayVersion"),
            InstallLocation = NormalizePath(ReadString(key, "InstallLocation")),
            InstallDate = ParseInstallDate(ReadString(key, "InstallDate")),
            EstimatedSizeBytes = ReadNumber(key, "EstimatedSize") is > 0 and var kilobytes ? kilobytes * 1024 : null,
            IconPath = ParseIconPath(ReadString(key, "DisplayIcon")),
            UninstallString = uninstallString,
            QuietUninstallString = ReadString(key, "QuietUninstallString"),
            ProductCode = isWindowsInstaller && Guid.TryParse(keyName, out _) ? keyName.ToUpperInvariant() : null,
            Is64Bit = bitness == RegistryBitness.Bit64,
            Scope = root == RegistryRoot.LocalMachine ? AppScope.Machine : AppScope.User,
            IsSystemComponent = ReadNumber(key, "SystemComponent") == 1,
        };

        return app with { IsProtected = AppProtection.IsProtected(app, options.ProtectedApps) };
    }

    private static string DuplicateKey(InstalledApp app) =>
        app.ProductCode ?? $"{app.DisplayName}|{app.Version}|{app.Publisher}";

    private static string? ReadString(IRegistryKey key, string name)
    {
        var raw = key.GetValue(name);
        var text = raw switch
        {
            string value => value,
            int or long => Convert.ToString(raw, CultureInfo.InvariantCulture),
            _ => null,
        };

        text = text?.Replace("\0", string.Empty, StringComparison.Ordinal).Trim();
        return string.IsNullOrEmpty(text) ? null : text;
    }

    private static long? ReadNumber(IRegistryKey key, string name) => key.GetValue(name) switch
    {
        int value => (uint)value,
        long value => value,
        string value when long.TryParse(value.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) => number,
        _ => null,
    };

    internal static string? NormalizePath(string? path)
    {
        if (path is null)
        {
            return null;
        }

        var trimmed = path.Trim().Trim('"').Trim();
        if (trimmed.Length > 3)
        {
            trimmed = trimmed.TrimEnd('\\', '/');
        }

        return trimmed.Length == 0 ? null : trimmed;
    }

    internal static DateOnly? ParseInstallDate(string? value)
    {
        if (value is null)
        {
            return null;
        }

        string[] formats = ["yyyyMMdd", "yyyy-MM-dd", "M/d/yyyy", "MM/dd/yyyy"];
        return DateOnly.TryParseExact(value, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : null;
    }

    /// <summary>Turns a DisplayIcon value such as <c>"C:\App\app.exe",0</c> into a plain file path.</summary>
    internal static string? ParseIconPath(string? value)
    {
        if (value is null)
        {
            return null;
        }

        var path = value.Trim();
        if (path.StartsWith('"'))
        {
            var closingQuote = path.IndexOf('"', 1);
            path = closingQuote > 0 ? path[1..closingQuote] : path.Trim('"');
        }
        else
        {
            var comma = path.LastIndexOf(',');
            if (comma > 0 && int.TryParse(path[(comma + 1)..].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out _))
            {
                path = path[..comma];
            }
        }

        return NormalizePath(path);
    }
}
