namespace Unclutter.Engine.Paths;

/// <summary>
/// Path comparisons that ignore case, quotes and trailing separators.
/// </summary>
public static class PathUtil
{
    /// <summary>Returns a full path without quotes or a trailing separator, or null when it is not a valid path.</summary>
    public static string? Normalize(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        try
        {
            var full = Path.GetFullPath(Environment.ExpandEnvironmentVariables(path.Trim().Trim('"')));
            var root = Path.GetPathRoot(full);
            return full.Length > (root?.Length ?? 0) ? full.TrimEnd('\\', '/') : full;
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }
    }

    public static bool AreSame(string? first, string? second)
    {
        var a = Normalize(first);
        var b = Normalize(second);
        return a is not null && b is not null && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>True when <paramref name="path"/> is <paramref name="folder"/> or lies inside it.</summary>
    public static bool IsSameOrUnder(string? path, string? folder)
    {
        var p = Normalize(path);
        var f = Normalize(folder);
        if (p is null || f is null)
        {
            return false;
        }

        if (string.Equals(p, f, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var prefix = f.EndsWith('\\') ? f : f + '\\';
        return p.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }

    public static string? GetDirectory(string? path) =>
        Normalize(path) is { } full ? Path.GetDirectoryName(full) : null;

    /// <summary>
    /// Extracts the program path from a command line such as <c>"C:\App\uninstall.exe" /S</c>.
    /// Returns null for Windows Installer commands, which run from the system folder.
    /// </summary>
    public static string? GetProgramPath(string? commandLine)
    {
        if (string.IsNullOrWhiteSpace(commandLine))
        {
            return null;
        }

        var text = commandLine.Trim();
        string program;
        if (text.StartsWith('"'))
        {
            var closingQuote = text.IndexOf('"', 1);
            program = closingQuote > 0 ? text[1..closingQuote] : text.Trim('"');
        }
        else
        {
            var exe = text.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
            program = exe >= 0 ? text[..(exe + 4)] : text.Split(' ')[0];
        }

        return Path.GetFileName(program).Equals("msiexec.exe", StringComparison.OrdinalIgnoreCase)
            ? null
            : Normalize(program);
    }
}
