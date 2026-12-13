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

    public void Recycle(string path) => Do($"recycle {path}", path);

    public void Delete(string path) => Do($"delete for good {path}", path);

    public void Export(RegistryLocation key, string file) => Do($"export {key} > {file}", "export " + key.Path);

    public void DeleteTree(RegistryLocation key) => Do($"delete {key}", key.Path);

    private void Do(string entry, string failureKey)
    {
        if (Failures.TryGetValue(failureKey, out var failure))
        {
            throw new CleanupException(failure, "failed");
        }

        Log.Add(entry);
    }
}
