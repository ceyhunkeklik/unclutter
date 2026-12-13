using System.Text;
using Unclutter.Core;
using Unclutter.Core.Apps;
using Unclutter.Core.Uninstall;
using Unclutter.Engine.Apps;
using Unclutter.Engine.Tests.Fakes;
using Unclutter.Engine.Uninstall;

namespace Unclutter.Engine.Tests.Uninstall;

public class QuietCommandBuilderTests
{
    private const string ProductCode = "{12345678-ABCD-4ABC-8ABC-1234567890AB}";

    private readonly InMemoryFileSystem _files = new();

    private UninstallCommand? Build(string? uninstallString, string? quietString = null, string? productCode = null) =>
        new QuietCommandBuilder(_files).Build(new InstalledApp
        {
            Id = "app",
            KeyName = "app",
            DisplayName = "App",
            UninstallString = uninstallString,
            QuietUninstallString = quietString,
            ProductCode = productCode,
        });

    /// <summary>A program stub followed by NSIS data, as an NSIS uninstaller is laid out.</summary>
    private static byte[] NsisUninstaller() =>
        [.. new byte[70_000], .. Encoding.ASCII.GetBytes("\xEF\xBE\xAD\xDENullsoftInst"), .. new byte[1_000]];

    [Fact]
    public void Removes_msi_apps_by_product_code_without_a_window_or_a_restart()
    {
        Build($"MsiExec.exe /I{ProductCode}", productCode: ProductCode)
            .Should().Be(new UninstallCommand("msiexec.exe", $"/x {ProductCode} /qn /norestart", Quiet: true));
    }

    [Fact]
    public void Uses_the_app_s_own_quiet_command()
    {
        Build(@"C:\Tools\uninstall.exe", quietString: "\"C:\\Tools\\uninstall.exe\" --silent")
            .Should().Be(new UninstallCommand(@"C:\Tools\uninstall.exe", "--silent", Quiet: true));
    }

    [Fact]
    public void Makes_an_msiexec_quiet_command_remove_without_restarting()
    {
        Build(@"C:\Tools\uninstall.exe", quietString: $"MsiExec.exe /I{ProductCode} /qb")
            .Should().Be(new UninstallCommand("MsiExec.exe", $"/X{ProductCode} /qn /norestart", Quiet: true));
    }

    [Theory]
    [InlineData($"MsiExec.exe /X{ProductCode}", $"/X{ProductCode} /qn /norestart")]
    [InlineData($"MsiExec.exe /X{ProductCode} /passive /norestart", $"/X{ProductCode} /norestart /qn")]
    [InlineData($"MsiExec.exe -x {ProductCode} /qb-", $"-x {ProductCode} /qn /norestart")]
    public void Makes_msiexec_uninstall_strings_quiet(string uninstallString, string arguments)
    {
        Build(uninstallString).Should().Be(new UninstallCommand("MsiExec.exe", arguments, Quiet: true));
    }

    [Theory]
    [InlineData(@"""C:\Program Files\Tool\unins000.exe""", "")]
    [InlineData(@"""C:\Program Files\Tool\unins001.exe"" /LOG", "/LOG ")]
    public void Adds_the_silent_switches_of_inno_setup_uninstallers(string uninstallString, string existing)
    {
        Build(uninstallString)!.Arguments.Should().Be($"{existing}/VERYSILENT /SUPPRESSMSGBOXES /NORESTART");
    }

    [Fact]
    public void Prefers_inno_setup_s_very_silent_switch_to_the_registered_quiet_command()
    {
        Build(@"""C:\Tools\unins000.exe""", quietString: @"""C:\Tools\unins000.exe"" /SILENT")!
            .Arguments.Should().Be("/VERYSILENT /SUPPRESSMSGBOXES /NORESTART");
    }

    [Fact]
    public void Adds_the_silent_switch_of_nsis_uninstallers_it_recognizes_from_the_file()
    {
        _files.AddFile(@"C:\Program Files\Tool\uninst.exe", NsisUninstaller());

        Build(@"""C:\Program Files\Tool\uninst.exe""")
            .Should().Be(new UninstallCommand(@"C:\Program Files\Tool\uninst.exe", "/S", Quiet: true));
    }

    [Fact]
    public void Does_not_add_the_nsis_switch_twice()
    {
        _files.AddFile(@"C:\Program Files\Tool\uninst.exe", NsisUninstaller());

        Build(@"""C:\Program Files\Tool\uninst.exe"" /S")!.Arguments.Should().Be("/S");
    }

    [Fact]
    public void Recognizes_burn_bundles_by_their_program_section()
    {
        _files.AddFile(@"C:\Cache\bundle.exe", [.. new byte[400], .. Encoding.ASCII.GetBytes(".wixburn"), .. new byte[2_000]]);

        Build(@"""C:\Cache\bundle.exe"" /modify")!.Arguments.Should().Be("/modify /uninstall /quiet /norestart");
    }

    [Fact]
    public void Removes_squirrel_apps_quietly()
    {
        Build(@"""C:\Users\Test\AppData\Local\Chat\Update.exe"" --uninstall")
            .Should().Be(new UninstallCommand(@"C:\Users\Test\AppData\Local\Chat\Update.exe", "--uninstall -s", Quiet: true));
    }

    [Theory]
    [InlineData(@"""C:\Users\Test\AppData\Local\Chat\Update.exe"" --processStart Chat.exe")]
    [InlineData(@"""C:\Program Files\Game App\GameUninstall.exe"" /uninstall")]
    [InlineData(@"""C:\Program Files\InstallShield Installation Information\{1}\setup.exe"" -runfromtemp -l0x0409 -removeonly")]
    public void Never_guesses_switches(string uninstallString)
    {
        _files.AddFile(@"C:\Program Files\InstallShield Installation Information\{1}\setup.exe", new byte[80_000])
            .AddFile(@"C:\Program Files\Game App\GameUninstall.exe", new byte[80_000]);

        Build(uninstallString).Should().BeNull();
    }

    [Theory]
    [InlineData(@"""C:\Program Files\Tool\uninstall.exe""")]
    [InlineData(@"""C:\Program Files\Tool\missing.exe""")]
    [InlineData(@"rundll32.exe C:\Tools\setup.dll,Uninstall")]
    [InlineData(null)]
    public void Has_no_quiet_command_for_unknown_uninstallers(string? uninstallString)
    {
        _files.AddFile(@"C:\Program Files\Tool\uninstall.exe", new byte[80_000]);

        Build(uninstallString).Should().BeNull();
    }

    [Fact]
    public void The_runner_uses_the_quiet_command_only_when_quiet_uninstalls_are_on()
    {
        var app = new InstalledApp
        {
            Id = "app", KeyName = "app", DisplayName = "App", UninstallString = @"""C:\Program Files\Tool\unins000.exe""",
        };
        UninstallRunner Runner(bool quiet) => new(
            new FakeProcessRunner(),
            new FakePackageManager(),
            new PackageAppInventory(new FakePackageManager(), new UnclutterOptions()),
            new QuietCommandBuilder(_files),
            new UnclutterOptions { QuietUninstall = quiet });

        Runner(quiet: false).GetCommand(app)!.Quiet.Should().BeFalse();
        Runner(quiet: true).GetCommand(app)!.Quiet.Should().BeTrue();
    }
}
