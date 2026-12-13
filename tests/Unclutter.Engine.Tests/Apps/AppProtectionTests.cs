using Unclutter.Core.Apps;
using Unclutter.Engine.Apps;

namespace Unclutter.Engine.Tests.Apps;

public class AppProtectionTests
{
    private static InstalledApp App(string name, string? publisher = null, bool systemComponent = false) => new()
    {
        Id = name,
        KeyName = name,
        DisplayName = name,
        Publisher = publisher,
        IsSystemComponent = systemComponent,
    };

    [Theory]
    [InlineData("Microsoft Visual C++ 2015-2022 Redistributable (x64) - 14.40.33810", "Microsoft Corporation")]
    [InlineData("Microsoft .NET Runtime - 9.0.0 (x64)", "Microsoft Corporation")]
    [InlineData("Microsoft Windows Desktop Runtime - 9.0.0 (x64)", "Microsoft Corporation")]
    [InlineData("Microsoft ASP.NET Core 9.0.0 - Shared Framework (x64)", "Microsoft Corporation")]
    [InlineData("Microsoft Edge WebView2 Runtime", "Microsoft Corporation")]
    [InlineData("Microsoft Edge", "Microsoft Corporation")]
    [InlineData("Windows Software Development Kit - Windows 10.0.26100", "Microsoft Corporation")]
    [InlineData("Microsoft Update Health Tools", "Microsoft Corporation")]
    [InlineData("Contoso Audio Driver", "Contoso")]
    [InlineData("Windows Driver Package - Contoso (usbser) Ports", "Contoso")]
    public void Protects_runtimes_system_components_and_drivers(string name, string publisher)
    {
        AppProtection.IsProtected(App(name, publisher)).Should().BeTrue();
    }

    [Fact]
    public void Protects_entries_marked_as_system_components()
    {
        AppProtection.IsProtected(App("Anything", "Contoso", systemComponent: true)).Should().BeTrue();
    }

    [Theory]
    [InlineData("Microsoft Visual Studio Code", "Microsoft Corporation")]
    [InlineData("Microsoft Teams", "Microsoft Corporation")]
    [InlineData("Contoso Editor", "Contoso")]
    [InlineData("Windows Toolkit", "Contoso")]
    [InlineData("Visual C++ Tutorial", null)]
    public void Leaves_ordinary_apps_unprotected(string name, string? publisher)
    {
        AppProtection.IsProtected(App(name, publisher)).Should().BeFalse();
    }

    [Theory]
    [InlineData("Contoso Paint 3.1 (x64)", "contoso paint")]
    [InlineData("Contoso Paint", "  Paint ")]
    public void Protects_apps_whose_name_contains_a_name_the_user_protected(string name, string protectedName)
    {
        AppProtection.IsProtected(App(name, "Contoso"), [protectedName]).Should().BeTrue();
    }

    [Fact]
    public void Ignores_blank_user_entries()
    {
        AppProtection.IsProtected(App("Contoso Paint", "Contoso"), ["", "   "]).Should().BeFalse();
    }

    [Fact]
    public void Keeps_the_built_in_rules_with_an_empty_user_list()
    {
        AppProtection.IsProtected(App("Anything", "Contoso", systemComponent: true), []).Should().BeTrue();
    }
}
