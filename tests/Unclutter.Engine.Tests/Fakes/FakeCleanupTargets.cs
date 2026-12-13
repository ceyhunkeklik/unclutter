using Unclutter.Core.Abstractions;
using Unclutter.Core.Cleanup;
using Unclutter.Core.Leftovers;

namespace Unclutter.Engine.Tests.Fakes;

/// <summary>
/// Records what would be recycled, exported and removed, and can fail on chosen items.
/// </summary>
public sealed class FakeCleanupTargets : IRecycleBin, IRegistryWriter
{
    public List<string> Log { get; } = [];

    public Dictionary<string, CleanupFailure> Failures { get; } = new(StringComparer.OrdinalIgnoreCase);

    private readonly List<RegistryLocation> _deleted = [];

    /// <summary>A key exists until it, or a key above it, was deleted.</summary>
    public bool KeyExists(RegistryLocation key) => !_deleted.Exists(deleted =>
        deleted.Root == key.Root && deleted.Bitness == key.Bitness &&
        (string.Equals(deleted.Path, key.Path, StringComparison.OrdinalIgnoreCase) ||
         key.Path.StartsWith(deleted.Path + "\\", StringComparison.OrdinalIgnoreCase)));

    public void Recycle(string path) => Do($"recycle {path}", path);

    public void Delete(string path) => Do($"delete for good {path}", path);

    public void Export(RegistryLocation key, string file) => Do($"export {key} > {file}", "export " + key.Path);

    public void DeleteTree(RegistryLocation key)
    {
        Do($"delete {key}", key.Path);
        _deleted.Add(key);
    }

    private void Do(string entry, string failureKey)
    {
        if (Failures.TryGetValue(failureKey, out var failure))
        {
            throw new CleanupException(failure, "failed");
        }

        Log.Add(entry);
    }
}
