using Unclutter.Core.Abstractions;

namespace Unclutter.Core.Leftovers;

public enum LeftoverKind
{
    Folder,
    File,
    Shortcut,
    RegistryKey,
}

public enum LeftoverConfidence
{
    Low,
    Medium,
    High,
}

/// <summary>Why an item was found. The UI turns it into a readable hint.</summary>
public enum LeftoverReason
{
    /// <summary>The app's own install folder.</summary>
    InstallFolder,

    /// <summary>A folder or key named after the app.</summary>
    NamedAfterApp,

    /// <summary>A folder or key named after the app and a version, such as "Tool 2.1".</summary>
    NamedAfterAppVersion,

    /// <summary>The publisher's folder or key, and no other app from that publisher is installed.</summary>
    PublisherFolder,

    /// <summary>A shortcut that points into the app's install folder or at its program.</summary>
    ShortcutToApp,

    /// <summary>A shortcut named after the app whose target no longer exists.</summary>
    BrokenShortcut,

    /// <summary>The app's uninstall entry is still in the registry.</summary>
    UninstallEntry,

    /// <summary>The data folder Windows keeps for an app package.</summary>
    PackageData,

    /// <summary>A shortcut whose target no longer exists.</summary>
    MissingTarget,

    /// <summary>An empty folder that no installed app uses.</summary>
    EmptyFolder,

    /// <summary>An empty registry key that no installed app uses.</summary>
    EmptyKey,

    /// <summary>A folder in Program Files that no installed app uses and that holds no programs.</summary>
    NoOwner,

    /// <summary>An uninstall entry whose uninstaller and install folder are both gone.</summary>
    BrokenUninstallEntry,

    /// <summary>The data folder of an app package that is no longer installed.</summary>
    OrphanedPackageData,
}

/// <summary>A registry key, in the view it was found in.</summary>
public sealed record RegistryLocation(RegistryRoot Root, RegistryBitness Bitness, string Path)
{
    /// <summary>The key as Registry Editor shows it, for example HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Tool.</summary>
    public override string ToString()
    {
        var root = Root == RegistryRoot.LocalMachine ? "HKEY_LOCAL_MACHINE" : "HKEY_CURRENT_USER";
        var path = Path;
        const string software = "Software\\";
        if (Root == RegistryRoot.LocalMachine && Bitness == RegistryBitness.Bit32 &&
            path.StartsWith(software, StringComparison.OrdinalIgnoreCase))
        {
            path = path[..software.Length] + "WOW6432Node\\" + path[software.Length..];
        }

        return $@"{root}\{path}";
    }
}

/// <summary>Something an app left behind after it was uninstalled.</summary>
public sealed record LeftoverItem(LeftoverKind Kind, string Path, LeftoverConfidence Confidence, LeftoverReason Reason)
{
    /// <summary>Set for registry keys: where the key lives.</summary>
    public RegistryLocation? RegistryKey { get; init; }

    /// <summary>Total size of a file or folder, when known.</summary>
    public long? SizeBytes { get; init; }
}
