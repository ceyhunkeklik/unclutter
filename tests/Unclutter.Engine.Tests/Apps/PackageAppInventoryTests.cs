using Unclutter.Core;
using Unclutter.Core.Apps;
using Unclutter.Engine.Apps;
using Unclutter.Engine.Tests.Fakes;

namespace Unclutter.Engine.Tests.Apps;

public class PackageAppInventoryTests
{
    private readonly FakePackageManager _packages = new();

    private IReadOnlyList<InstalledApp> Apps(params string[] userProtected) =>
        new PackageAppInventory(_packages, new UnclutterOptions { ProtectedApps = userProtected }).GetInstalledApps();

    [Fact]
    public void Lists_packages_as_user_apps_that_windows_removes()
    {
        _packages.Add("Contoso.Notes_abc123", "Contoso Notes");

        var app = Apps().Single();

        app.Id.Should().Be("package:Contoso.Notes_abc123");
        app.DisplayName.Should().Be("Contoso Notes");
        app.Kind.Should().Be(AppKind.Package);
        app.Scope.Should().Be(AppScope.User);
        app.PackageFamilyName.Should().Be("Contoso.Notes_abc123");
        app.PackageFullName.Should().Be("Contoso.Notes_1.0.0.0_x64__abc123");
        app.IsProtected.Should().BeFalse();
    }

    [Fact]
    public void Protects_frameworks_system_microsoft_and_desktop_identity_packages()
    {
        _packages.Add("Contoso.Runtime_abc123", "Contoso Runtime", framework: true)
            .Add("Windows.Shell_abc123", "Shell Experience", system: true)
            .Add("Microsoft.Photos_8wekyb3d8bbwe", "Photos", publisher: "Microsoft Corporation")
            .Add("Contoso.EditorIdentity_abc123", "Contoso Editor", external: true)
            .Add("Contoso.Notes_abc123", "Contoso Notes");

        Apps().Where(app => app.IsProtected).Select(app => app.DisplayName)
            .Should().BeEquivalentTo("Contoso Runtime", "Shell Experience", "Photos", "Contoso Editor");
    }

    [Fact]
    public void Protects_packages_the_user_protected_by_name()
    {
        _packages.Add("Contoso.Notes_abc123", "Contoso Notes");

        Apps("notes").Single().IsProtected.Should().BeTrue();
    }

    [Fact]
    public void Leaves_out_resource_packages_and_keeps_one_entry_per_family()
    {
        _packages.Add("Contoso.Notes_abc123", "Contoso Notes")
            .Add("Contoso.Notes_abc123", "Contoso Notes")
            .Add("Contoso.Notes.Language_abc123", "Contoso Notes language pack", resource: true);

        Apps().Should().ContainSingle().Which.DisplayName.Should().Be("Contoso Notes");
    }

    [Fact]
    public void The_combined_inventory_lists_desktop_apps_and_packages()
    {
        var registry = new InMemoryRegistry();
        registry.Set(
            Core.Abstractions.RegistryRoot.LocalMachine,
            Core.Abstractions.RegistryBitness.Bit64,
            RegistryAppInventory.UninstallKeyPath + @"\Contoso.Editor",
            ("DisplayName", "Contoso Editor"),
            ("UninstallString", @"C:\Apps\Contoso\uninstall.exe"));
        _packages.Add("Contoso.Notes_abc123", "Contoso Notes");
        var options = new UnclutterOptions();

        var apps = new CombinedAppInventory(new RegistryAppInventory(registry, options), new PackageAppInventory(_packages, options))
            .GetInstalledApps();

        apps.Select(app => (app.DisplayName, app.Kind)).Should().BeEquivalentTo(
            [("Contoso Editor", AppKind.Desktop), ("Contoso Notes", AppKind.Package)]);
    }
}
