using Unclutter.Core.Abstractions;

namespace Unclutter.Engine.Tests.Fakes;

/// <summary>
/// A registry that lives in memory, so tests never touch the real one.
/// </summary>
public sealed class InMemoryRegistry : IRegistry
{
    private readonly Dictionary<(RegistryRoot, RegistryBitness), Node> _roots = [];

    /// <summary>Creates the key (and its parents) if needed and sets the given values.</summary>
    public InMemoryRegistry Set(
        RegistryRoot root,
        RegistryBitness bitness,
        string path,
        params (string Name, object Value)[] values)
    {
        if (!_roots.TryGetValue((root, bitness), out var node))
        {
            node = new Node();
            _roots[(root, bitness)] = node;
        }

        foreach (var part in path.Split('\\', StringSplitOptions.RemoveEmptyEntries))
        {
            if (!node.Children.TryGetValue(part, out var child))
            {
                child = new Node();
                node.Children[part] = child;
            }

            node = child;
        }

        foreach (var (name, value) in values)
        {
            node.Values[name] = value;
        }

        return this;
    }

    /// <summary>Removes a key and everything under it, if it exists.</summary>
    public void Remove(RegistryRoot root, RegistryBitness bitness, string path)
    {
        if (!_roots.TryGetValue((root, bitness), out var node))
        {
            return;
        }

        var parts = path.Split('\\', StringSplitOptions.RemoveEmptyEntries);
        foreach (var part in parts[..^1])
        {
            if (!node.Children.TryGetValue(part, out node))
            {
                return;
            }
        }

        node.Children.Remove(parts[^1]);
    }

    public IRegistryKey? OpenKey(RegistryRoot root, RegistryBitness bitness, string path)
    {
        if (!_roots.TryGetValue((root, bitness), out var node))
        {
            return null;
        }

        foreach (var part in path.Split('\\', StringSplitOptions.RemoveEmptyEntries))
        {
            if (!node.Children.TryGetValue(part, out node))
            {
                return null;
            }
        }

        return new Key(node);
    }

    private sealed class Node
    {
        public Dictionary<string, Node> Children { get; } = new(StringComparer.OrdinalIgnoreCase);

        public Dictionary<string, object> Values { get; } = new(StringComparer.OrdinalIgnoreCase);
    }

    private sealed class Key(Node node) : IRegistryKey
    {
        public IReadOnlyList<string> GetSubKeyNames() => [.. node.Children.Keys];

        public IReadOnlyList<string> GetValueNames() => [.. node.Values.Keys];

        public IRegistryKey? OpenSubKey(string name) =>
            node.Children.TryGetValue(name, out var child) ? new Key(child) : null;

        public object? GetValue(string name) => node.Values.GetValueOrDefault(name);

        public void Dispose()
        {
        }
    }
}
