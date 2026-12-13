using System.Text;
using System.Text.RegularExpressions;
using Unclutter.Core.Abstractions;
using Unclutter.Core.Apps;
using Unclutter.Core.Uninstall;

namespace Unclutter.Engine.Uninstall;

/// <summary>
/// Finds a way to run an app's uninstaller quietly, only where it is known to work: Windows Installer, Inno Setup,
/// NSIS, WiX Burn and Squirrel uninstallers with their silent switches, then the app's own quiet command. Anything
/// else has no quiet command and runs as usual: switches are never guessed.
/// </summary>
/// <remarks>
/// An installer is recognized only by something it is sure to leave: the Windows Installer product code, Inno
/// Setup's uninstaller name, the NSIS data marker, the Burn section in the program, and Squirrel's Update.exe with its --uninstall switch. InstallShield and Advanced Installer apps
/// are Windows Installer apps in most cases and are covered by the product code; their own setup programs need a
/// recorded answer file to run quietly, so they run with their window.
/// </remarks>
public sealed partial class QuietCommandBuilder(IFileSystem fileSystem)
{
    /// <summary>NSIS uninstallers carry this marker in their data, which follows the program stub.</summary>
    private static readonly byte[] NsisMarker = Encoding.ASCII.GetBytes("NullsoftInst");

    /// <summary>How much of an uninstaller is read to look for the NSIS marker.</summary>
    private const int NsisSearchBytes = 4 * 1024 * 1024;

    /// <summary>WiX Burn bundles carry a program section with this name, listed in the program header.</summary>
    private static readonly byte[] BurnSection = Encoding.ASCII.GetBytes(".wixburn");

    /// <summary>How much of a program is read to find its section names, which follow the program header.</summary>
    private const int HeaderBytes = 4096;

    public UninstallCommand? Build(InstalledApp app)
    {
        // Windows Installer: remove by product code, without any user interface and without restarting Windows.
        if (app.ProductCode is { } productCode)
        {
            return new UninstallCommand("msiexec.exe", $"/x {productCode} /qn /norestart", Quiet: true);
        }

        // Known uninstallers come first: their switches are quieter than what some apps register, such as Inno
        // Setup's /SILENT, which still shows progress and may ask questions.
        if (UninstallCommandBuilder.Build(app) is { } command)
        {
            if (UninstallCommandBuilder.IsMsiexec(command.FileName))
            {
                return QuietMsi(command);
            }

            if (InnoUninstaller().IsMatch(Path.GetFileName(command.FileName)))
            {
                return Append(command, "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART");
            }

            if (IsNsis(command.FileName))
            {
                return HasSwitch(command.Arguments, "/S") ? command with { Quiet = true } : Append(command, "/S");
            }

            // WiX Burn: the bundle's setup program removes every package it installed. The uninstall entry's bundle
            // values are not enough: some apps write them but register an uninstaller of their own.
            if (Contains(command.FileName, BurnSection, HeaderBytes))
            {
                return Ensure(command, "/uninstall", "/quiet", "/norestart");
            }

            // Squirrel, used by many Electron apps: Update.exe --uninstall, and -s for silent.
            if (Path.GetFileName(command.FileName).Equals("Update.exe", StringComparison.OrdinalIgnoreCase) &&
                HasSwitch(command.Arguments, "--uninstall"))
            {
                return Ensure(command, "-s");
            }
        }

        if (UninstallCommandBuilder.Parse(app.QuietUninstallString) is { } own)
        {
            return UninstallCommandBuilder.IsMsiexec(own.FileName) ? QuietMsi(own) : own with { Quiet = true };
        }

        return null;
    }

    /// <summary>Replaces any user interface switch of msiexec with /qn and makes sure Windows is not restarted.</summary>
    private static UninstallCommand QuietMsi(UninstallCommand command)
    {
        var arguments = MsiUiSwitch().Replace(command.Arguments, string.Empty).Trim();
        arguments += " /qn";
        if (!HasSwitch(arguments, "/norestart"))
        {
            arguments += " /norestart";
        }

        return command with { Arguments = arguments.Trim(), Quiet = true };
    }

    private bool IsNsis(string program) => Contains(program, NsisMarker, NsisSearchBytes);

    private bool Contains(string program, byte[] marker, int searchBytes) =>
        Path.IsPathRooted(program) && fileSystem.FileExists(program) &&
        fileSystem.ReadStart(program, searchBytes).AsSpan().IndexOf(marker) >= 0;

    /// <summary>Adds each switch the command does not have yet.</summary>
    private static UninstallCommand Ensure(UninstallCommand command, params string[] switches) =>
        Append(command, string.Join(' ', switches.Where(name => !HasSwitch(command.Arguments, name))));

    private static UninstallCommand Append(UninstallCommand command, string switches) =>
        command with { Arguments = $"{command.Arguments} {switches}".Trim(), Quiet = true };

    private static bool HasSwitch(string arguments, string name) =>
        arguments.Split(' ', StringSplitOptions.RemoveEmptyEntries).Any(part => part.Equals(name, StringComparison.OrdinalIgnoreCase));

    /// <summary>Inno Setup names its uninstallers unins000.exe, unins001.exe and so on.</summary>
    [GeneratedRegex(@"^unins\d{3}\.exe$", RegexOptions.IgnoreCase)]
    private static partial Regex InnoUninstaller();

    /// <summary>msiexec's user interface switches, with the space before them: /q with an optional level, and /passive.</summary>
    [GeneratedRegex(@"(^|\s+)[/-](q[nbrf]?[+-]?|passive)(?=\s|$)", RegexOptions.IgnoreCase)]
    private static partial Regex MsiUiSwitch();
}
