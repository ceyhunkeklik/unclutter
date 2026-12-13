using Unclutter.Core;
using Unclutter.Core.Abstractions;
using Unclutter.Core.Apps;
using Unclutter.Engine.Apps;
using Unclutter.Engine.Tests.Fakes;

namespace Unclutter.Engine.Tests.Apps;

public class RegistryAppInventoryTests
{
    private const string Uninstall = RegistryAppInventory.UninstallKeyPath;

    private readonly InMemoryRegistry _registry = new();

    private IReadOnlyList<InstalledApp> Read() => new RegistryAppInventory(_registry, new UnclutterOptions()).GetInstalledApps();

    private InMemoryRegistry AddApp(
        RegistryRoot root,
        RegistryBitness bitness,
        string keyName,
        params (string Name, object Value)[] values) =>
        _registry.Set(root, bitness, $@"{Uninstall}\{keyName}", values);

    private InMemoryRegistry AddMachineApp(string keyName, params (string Name, object Value)[] values) =>
        AddApp(RegistryRoot.LocalMachine, RegistryBitness.Bit64, keyName, values);

    [Fact]
    public void Reads_apps_from_machine_64_bit_32_bit_and_user_locations()
    {
        AddApp(RegistryRoot.LocalMachine, RegistryBitness.Bit64, "Sixty", ("DisplayName", "Sixty Four"), ("UninstallString", "u.exe"));
        AddApp(RegistryRoot.LocalMachine, RegistryBitness.Bit32, "Thirty", ("DisplayName", "Thirty Two"), ("UninstallString", "u.exe"));
        AddApp(RegistryRoot.CurrentUser, RegistryBitness.Bit64, "Mine", ("DisplayName", "Per User"), ("UninstallString", "u.exe"));

        var apps = Read();

        apps.Should().HaveCount(3);
        apps.Should().ContainSingle(a => a.DisplayName == "Sixty Four" && a.Scope == AppScope.Machine && a.Is64Bit && a.Id == @"HKLM64\Sixty");
        apps.Should().ContainSingle(a => a.DisplayName == "Thirty Two" && a.Scope == AppScope.Machine && !a.Is64Bit && a.Id == @"HKLM32\Thirty");
        apps.Should().ContainSingle(a => a.DisplayName == "Per User" && a.Scope == AppScope.User && a.Id == @"HKCU\Mine");
    }

    [Fact]
    public void Returns_nothing_when_no_uninstall_keys_exist()
    {
        Read().Should().BeEmpty();
    }

    [Fact]
    public void Reads_and_normalizes_all_fields()
    {
        AddMachineApp(
            "Contoso.Editor",
            ("DisplayName", "  Contoso Editor  "),
            ("Publisher", "Contoso Ltd."),
            ("DisplayVersion", "2.1.0"),
            ("InstallLocation", "\"C:\\Program Files\\Contoso Editor\\\""),
            ("InstallDate", "20240315"),
            ("EstimatedSize", 2048),
            ("DisplayIcon", "\"C:\\Program Files\\Contoso Editor\\editor.exe\",0"),
            ("UninstallString", "\"C:\\Program Files\\Contoso Editor\\uninstall.exe\""),
            ("QuietUninstallString", "\"C:\\Program Files\\Contoso Editor\\uninstall.exe\" /S"));

        var app = Read().Should().ContainSingle().Subject;

        app.DisplayName.Should().Be("Contoso Editor");
        app.KeyName.Should().Be("Contoso.Editor");
        app.Publisher.Should().Be("Contoso Ltd.");
        app.Version.Should().Be("2.1.0");
        app.InstallLocation.Should().Be(@"C:\Program Files\Contoso Editor");
        app.InstallDate.Should().Be(new DateOnly(2024, 3, 15));
        app.EstimatedSizeBytes.Should().Be(2048L * 1024);
        app.IconPath.Should().Be(@"C:\Program Files\Contoso Editor\editor.exe");
        app.UninstallString.Should().Be("\"C:\\Program Files\\Contoso Editor\\uninstall.exe\"");
        app.QuietUninstallString.Should().EndWith("/S");
        app.IsMsi.Should().BeFalse();
        app.IsProtected.Should().BeFalse();
    }

    [Fact]
    public void Skips_entries_without_a_display_name()
    {
        AddMachineApp("NoName", ("UninstallString", "u.exe"));
        AddMachineApp("BlankName", ("DisplayName", "   "), ("UninstallString", "u.exe"));

        Read().Should().BeEmpty();
    }

    [Fact]
    public void Skips_entries_that_cannot_be_uninstalled()
    {
        AddMachineApp("NoUninstaller", ("DisplayName", "Orphan"));

        Read().Should().BeEmpty();
    }

    [Theory]
    [InlineData("Update")]
    [InlineData("Hotfix")]
    [InlineData("Security Update")]
    public void Skips_updates_and_patches(string releaseType)
    {
        AddMachineApp("Patch", ("DisplayName", "Patch"), ("UninstallString", "u.exe"), ("ReleaseType", releaseType));
        AddMachineApp("Child", ("DisplayName", "Child"), ("UninstallString", "u.exe"), ("ParentKeyName", "Parent"));

        Read().Should().BeEmpty();
    }

    [Fact]
    public void Detects_msi_apps_and_their_product_code()
    {
        const string productCode = "{12345678-ABCD-4ABC-8ABC-1234567890AB}";
        AddMachineApp(productCode.ToLowerInvariant(), ("DisplayName", "Fabrikam Tool"), ("WindowsInstaller", 1));

        var app = Read().Should().ContainSingle().Subject;

        app.IsMsi.Should().BeTrue();
        app.ProductCode.Should().Be(productCode);
    }

    [Fact]
    public void Removes_duplicates_and_keeps_the_first_location()
    {
        const string productCode = "{12345678-ABCD-4ABC-8ABC-1234567890AB}";
        AddApp(RegistryRoot.LocalMachine, RegistryBitness.Bit64, productCode, ("DisplayName", "Msi App"), ("WindowsInstaller", 1));
        AddApp(RegistryRoot.LocalMachine, RegistryBitness.Bit32, productCode, ("DisplayName", "Msi App"), ("WindowsInstaller", 1));
        AddApp(RegistryRoot.LocalMachine, RegistryBitness.Bit64, "Same", ("DisplayName", "Same App"), ("DisplayVersion", "1.0"), ("UninstallString", "u.exe"));
        AddApp(RegistryRoot.CurrentUser, RegistryBitness.Bit64, "Same", ("DisplayName", "same app"), ("DisplayVersion", "1.0"), ("UninstallString", "u.exe"));
        AddApp(RegistryRoot.CurrentUser, RegistryBitness.Bit64, "Newer", ("DisplayName", "Same App"), ("DisplayVersion", "2.0"), ("UninstallString", "u.exe"));

        var apps = Read();

        apps.Select(a => a.Id).Should().BeEquivalentTo(
            [$@"HKLM64\{productCode}", @"HKLM64\Same", @"HKCU\Newer"]);
    }

    [Fact]
    public void Handles_numbers_stored_as_text()
    {
        AddMachineApp("Text", ("DisplayName", "Text"), ("UninstallString", "u.exe"), ("EstimatedSize", "10"), ("SystemComponent", "1"));

        var app = Read().Should().ContainSingle().Subject;

        app.EstimatedSizeBytes.Should().Be(10240);
        app.IsSystemComponent.Should().BeTrue();
        app.IsProtected.Should().BeTrue();
    }

    [Theory]
    [InlineData("20231231", 2023, 12, 31)]
    [InlineData("2023-12-31", 2023, 12, 31)]
    [InlineData("12/31/2023", 2023, 12, 31)]
    public void Parses_install_dates(string value, int year, int month, int day)
    {
        RegistryAppInventory.ParseInstallDate(value).Should().Be(new DateOnly(year, month, day));
    }

    [Theory]
    [InlineData("not a date")]
    [InlineData("20231340")]
    public void Ignores_invalid_install_dates(string value)
    {
        RegistryAppInventory.ParseInstallDate(value).Should().BeNull();
    }

    [Theory]
    [InlineData(@"C:\App\app.exe", @"C:\App\app.exe")]
    [InlineData(@"C:\App\app.exe,0", @"C:\App\app.exe")]
    [InlineData(@"C:\App\app.exe,-101", @"C:\App\app.exe")]
    [InlineData("\"C:\\App Dir\\app.exe\",1", @"C:\App Dir\app.exe")]
    [InlineData("\"C:\\App Dir\\app.ico\"", @"C:\App Dir\app.ico")]
    public void Parses_icon_paths(string value, string expected)
    {
        RegistryAppInventory.ParseIconPath(value).Should().Be(expected);
    }

    [Theory]
    [InlineData(@"C:\", @"C:\")]
    [InlineData(@"C:\Apps\Tool\", @"C:\Apps\Tool")]
    [InlineData("\"C:\\Apps\\Tool\"", @"C:\Apps\Tool")]
    [InlineData("  ", null)]
    public void Normalizes_paths(string value, string? expected)
    {
        RegistryAppInventory.NormalizePath(value).Should().Be(expected);
    }
}
