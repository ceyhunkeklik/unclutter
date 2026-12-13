namespace Unclutter.Core.Updates;

/// <summary>A release of Unclutter that is newer than the running one.</summary>
/// <param name="Version">The release's version, such as <c>1.2.0</c>.</param>
/// <param name="ReleasePage">The release's page on GitHub, with its notes and downloads.</param>
/// <param name="Installer">
/// The Windows Installer package for this PC's architecture, or null when the release has none that can be verified.
/// </param>
public sealed record AppUpdate(string Version, Uri ReleasePage, ReleaseAsset? Installer);

/// <summary>A file attached to a release, with the SHA-256 hash GitHub reports for it (lowercase hex).</summary>
public sealed record ReleaseAsset(string Name, Uri DownloadUrl, string Sha256);
