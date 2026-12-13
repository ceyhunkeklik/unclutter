using System.Text.RegularExpressions;
using Unclutter.Core.Apps;
using Unclutter.Core.Uninstall;

namespace Unclutter.Engine.Uninstall;

/// <summary>
/// Turns an app's uninstall entry into a program and its arguments.
/// </summary>
public static partial class UninstallCommandBuilder
{
    public static UninstallCommand? Build(InstalledApp app)
    {
        // MSI apps: always remove by product code, never repair or reinstall.
        if (app.ProductCode is { } productCode)
        {
            return new UninstallCommand("msiexec.exe", $"/x {productCode}");
        }

        return Parse(app.UninstallString);
    }

    /// <summary>Splits a command line from an uninstall entry into a program and its arguments.</summary>
    public static UninstallCommand? Parse(string? commandLine)
    {
        if (string.IsNullOrWhiteSpace(commandLine))
        {
            return null;
        }

        var (program, arguments) = Split(Environment.ExpandEnvironmentVariables(commandLine.Trim()));
        if (program.Length == 0)
        {
            return null;
        }

        if (IsMsiexec(program))
        {
            // Entries sometimes say /I (install or repair) where they mean remove.
            arguments = MsiInstallSwitch().Replace(arguments, "/X$1");
        }

        return new UninstallCommand(program, arguments);
    }

    public static bool IsMsiexec(string program) =>
        Path.GetFileName(program).Equals("msiexec.exe", StringComparison.OrdinalIgnoreCase) ||
        Path.GetFileName(program).Equals("msiexec", StringComparison.OrdinalIgnoreCase);

    private static (string Program, string Arguments) Split(string commandLine)
    {
        if (commandLine.StartsWith('"'))
        {
            var closingQuote = commandLine.IndexOf('"', 1);
            return closingQuote > 0
                ? (commandLine[1..closingQuote].Trim(), commandLine[(closingQuote + 1)..].Trim())
                : (commandLine.Trim('"').Trim(), string.Empty);
        }

        // Unquoted paths may contain spaces: the program ends at ".exe".
        var exe = commandLine.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
        if (exe >= 0 && (exe + 4 == commandLine.Length || commandLine[exe + 4] == ' '))
        {
            return (commandLine[..(exe + 4)], commandLine[(exe + 4)..].Trim());
        }

        var space = commandLine.IndexOf(' ');
        return space < 0 ? (commandLine, string.Empty) : (commandLine[..space], commandLine[(space + 1)..].Trim());
    }

    [GeneratedRegex(@"/I\s*(\{[0-9A-Fa-f\-]{36}\})", RegexOptions.IgnoreCase)]
    private static partial Regex MsiInstallSwitch();
}
