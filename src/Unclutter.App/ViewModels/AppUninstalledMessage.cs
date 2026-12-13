namespace Unclutter.App.ViewModels;

/// <summary>Sent when an app's uninstaller removed it, so lists of installed apps can be refreshed.</summary>
public sealed record AppUninstalledMessage(string AppId);
