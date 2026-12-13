using Unclutter.Core;
using Unclutter.Core.Settings;
using Unclutter.Engine.Settings;

namespace Unclutter.Engine.Tests.Settings;

public class UserSettingsTests
{
    [Fact]
    public void Defaults_are_the_safe_choices()
    {
        var settings = new UserSettings();

        settings.UseRecycleBin.Should().BeTrue();
        settings.BackUpRegistry.Should().BeTrue();
        settings.DryRun.Should().BeFalse();
        settings.ProtectedApps.Should().BeEmpty();
        settings.ShowFirstRunHint.Should().BeTrue();
        settings.CheckForUpdates.Should().BeTrue();
        settings.Language.Should().BeEmpty();
    }

    [Theory]
    [InlineData("tr-TR", "tr-TR")]
    [InlineData("zh-hans", "zh-Hans")]
    [InlineData("xx-XX", "")]
    [InlineData("", "")]
    public void Keeps_only_supported_languages(string saved, string expected) =>
        UserSettingsJson.Read($$"""{ "Language": "{{saved}}" }""", out _).Language.Should().Be(expected);

    [Fact]
    public void A_missing_language_follows_windows() =>
        UserSettingsJson.Read("""{ "Language": null }""", out _).Language.Should().BeEmpty();

    [Fact]
    public void Remembers_that_the_first_run_hint_was_closed()
    {
        var read = UserSettingsJson.Read(UserSettingsJson.Write(new UserSettings { ShowFirstRunHint = false }), out _);

        read.ShowFirstRunHint.Should().BeFalse();
        UserSettingsJson.Read("{}", out _).ShowFirstRunHint.Should().BeTrue();
    }

    [Fact]
    public void Round_trips_through_json()
    {
        var settings = new UserSettings { Theme = AppTheme.Dark, DryRun = true, UseRecycleBin = false, BackUpRegistry = false }
            .WithProtectedApp("Contoso Paint")
            .WithProtectedApp("Fabrikam");

        var read = UserSettingsJson.Read(UserSettingsJson.Write(settings), out var valid);

        valid.Should().BeTrue();
        read.Theme.Should().Be(AppTheme.Dark);
        read.DryRun.Should().BeTrue();
        read.UseRecycleBin.Should().BeFalse();
        read.BackUpRegistry.Should().BeFalse();
        read.ProtectedApps.Should().Equal("Contoso Paint", "Fabrikam");
    }

    [Fact]
    public void Safety_settings_missing_from_an_older_file_stay_on()
    {
        var read = UserSettingsJson.Read("""{ "Theme": 2, "DryRun": false }""", out var valid);

        valid.Should().BeTrue();
        read.Theme.Should().Be(AppTheme.Dark);
        read.UseRecycleBin.Should().BeTrue();
        read.BackUpRegistry.Should().BeTrue();
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("null")]
    public void Unreadable_files_give_the_defaults(string json)
    {
        var read = UserSettingsJson.Read(json, out var valid);

        valid.Should().BeFalse();
        read.Should().BeEquivalentTo(new UserSettings());
    }

    [Fact]
    public void Cleans_up_protected_names_read_from_a_file()
    {
        var read = UserSettingsJson.Read("""{ "ProtectedApps": [" Contoso ", "", "contoso", null, "Fabrikam"] }""", out _);

        read.ProtectedApps.Should().Equal("Contoso", "Fabrikam");
    }

    [Fact]
    public void Adds_and_removes_protected_names_ignoring_case()
    {
        var settings = new UserSettings().WithProtectedApp("Contoso").WithProtectedApp("CONTOSO").WithProtectedApp("  ");

        settings.ProtectedApps.Should().Equal("Contoso");
        settings.WithoutProtectedApp("contoso").ProtectedApps.Should().BeEmpty();
    }

    [Fact]
    public void Applies_to_the_engine_options()
    {
        var options = new UnclutterOptions();

        new UserSettings { DryRun = true, UseRecycleBin = false, BackUpRegistry = false }.WithProtectedApp("Contoso").ApplyTo(options);

        options.DryRun.Should().BeTrue();
        options.UseRecycleBin.Should().BeFalse();
        options.BackUpRegistry.Should().BeFalse();
        options.ProtectedApps.Should().Equal("Contoso");
    }
}
