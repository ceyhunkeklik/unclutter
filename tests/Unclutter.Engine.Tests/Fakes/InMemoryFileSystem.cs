using Unclutter.Core.Abstractions;

namespace Unclutter.Engine.Tests.Fakes;

/// <summary>
/// A file system that lives in memory, so tests never touch real files.
/// </summary>
public sealed class InMemoryFileSystem : IFileSystem
{
    private readonly Dictionary<string, long> _files = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _directories = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, byte[]> _contents = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Adds a file and all its parent folders.</summary>
    public InMemoryFileSystem AddFile(string path, long size = 0)
    {
        _files[path] = size;
        AddDirectory(Path.GetDirectoryName(path)!);
        return this;
    }

    /// <summary>Adds a file with its content and all its parent folders.</summary>
    public InMemoryFileSystem AddFile(string path, byte[] content)
    {
        _contents[path] = content;
        return AddFile(path, content.Length);
    }

    /// <summary>Adds a folder and all its parent folders.</summary>
    public InMemoryFileSystem AddDirectory(string path)
    {
        for (var current = path; !string.IsNullOrEmpty(current); current = Path.GetDirectoryName(current))
        {
            _directories.Add(current.TrimEnd('\\'));
        }

        return this;
    }

    public bool FileExists(string path) => _files.ContainsKey(path);

    public bool DirectoryExists(string path) => _directories.Contains(path.TrimEnd('\\'));

    public IEnumerable<string> GetDirectories(string path) =>
        _directories.Where(directory => IsChildOf(directory, path)).ToList();

    public IEnumerable<string> GetFiles(string path) =>
        _files.Keys.Where(file => IsChildOf(file, path)).ToList();

    public long GetFileSize(string path) => _files.GetValueOrDefault(path);

    public bool IsEmptyFolder(string path) =>
        DirectoryExists(path) && !GetDirectories(path).Any() && !GetFiles(path).Any();

    public byte[] ReadStart(string path, int maxBytes) =>
        _contents.TryGetValue(path, out var content) ? content[..Math.Min(maxBytes, content.Length)] : [];

    private static bool IsChildOf(string path, string folder) =>
        string.Equals(Path.GetDirectoryName(path), folder.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
}
