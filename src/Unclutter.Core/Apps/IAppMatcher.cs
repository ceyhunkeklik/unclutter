namespace Unclutter.Core.Apps;

public enum AppMatchStatus
{
    /// <summary>The dropped item belongs to an installed app.</summary>
    Matched,

    /// <summary>No installed app owns the dropped item.</summary>
    NoMatch,

    /// <summary>The dropped shortcut could not be read or points nowhere.</summary>
    ShortcutNotResolved,

    /// <summary>The item is not a program, a shortcut or a folder.</summary>
    UnsupportedItem,
}

/// <summary>The outcome of matching a dropped item to an installed app.</summary>
/// <param name="Status">Whether and why the match succeeded or failed.</param>
/// <param name="App">The matched app, when <paramref name="Status"/> is <see cref="AppMatchStatus.Matched"/>.</param>
public sealed record AppMatchResult(AppMatchStatus Status, InstalledApp? App = null)
{
    public static AppMatchResult Matched(InstalledApp app) => new(AppMatchStatus.Matched, app);

    public static readonly AppMatchResult NoMatch = new(AppMatchStatus.NoMatch);

    public static readonly AppMatchResult ShortcutNotResolved = new(AppMatchStatus.ShortcutNotResolved);

    public static readonly AppMatchResult UnsupportedItem = new(AppMatchStatus.UnsupportedItem);
}

/// <summary>
/// Finds the installed app that a dropped program, shortcut or folder belongs to.
/// </summary>
public interface IAppMatcher
{
    AppMatchResult Match(string droppedPath, IReadOnlyList<InstalledApp> apps);
}
