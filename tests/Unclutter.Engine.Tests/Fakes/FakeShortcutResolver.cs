using Unclutter.Core.Abstractions;

namespace Unclutter.Engine.Tests.Fakes;

public sealed class FakeShortcutResolver : IShortcutResolver
{
    private readonly Dictionary<string, ShortcutTarget> _shortcuts = new(StringComparer.OrdinalIgnoreCase);

    public FakeShortcutResolver Add(string shortcutPath, string? targetPath, string? productCode = null)
    {
        _shortcuts[shortcutPath] = new ShortcutTarget(targetPath, productCode);
        return this;
    }

    public ShortcutTarget? Resolve(string shortcutPath) => _shortcuts.GetValueOrDefault(shortcutPath);
}
