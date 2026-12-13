namespace Unclutter.Core.Uninstall;

/// <summary>The program and arguments that start an app's uninstaller.</summary>
/// <param name="Quiet">True when the uninstaller runs without asking anything or showing its own windows.</param>
public sealed record UninstallCommand(string FileName, string Arguments, bool Quiet = false);
