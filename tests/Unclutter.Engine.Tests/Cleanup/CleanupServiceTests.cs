using Unclutter.Core;
using Unclutter.Core.Abstractions;
using Unclutter.Core.Cleanup;
using Unclutter.Core.Leftovers;
using Unclutter.Engine.Cleanup;
using Unclutter.Engine.Tests.Fakes;

namespace Unclutter.Engine.Tests.Cleanup;

public class CleanupServiceTests
{
    private const string Backups = @"X:\Backups";

    private readonly InMemoryFileSystem _files = new();
    private readonly FakeCleanupTargets _targets = new();

    private static readonly LeftoverItem Folder =
        new(LeftoverKind.Folder, @"X:\Data\Contoso Paint", LeftoverConfidence.High, LeftoverReason.NamedAfterApp) { SizeBytes = 300 };

    private static readonly LeftoverItem Shortcut =
        new(LeftoverKind.Shortcut, @"X:\Desktop\Paint.lnk", LeftoverConfidence.High, LeftoverReason.ShortcutToApp) { SizeBytes = 2 };

    private static LeftoverItem Key(string path, RegistryBitness bitness = RegistryBitness.Bit64)
    {
        var location = new RegistryLocation(RegistryRoot.CurrentUser, bitness, path);
        return new LeftoverItem(LeftoverKind.RegistryKey, location.ToString(), LeftoverConfidence.High, LeftoverReason.NamedAfterApp)
        {
            RegistryKey = location,
        };
    }

    public CleanupServiceTests()
    {
        _files.AddFile(@"X:\Data\Contoso Paint\settings.json").AddFile(@"X:\Desktop\Paint.lnk");
    }

    private CleanupResult Clean(bool dryRun, params LeftoverItem[] items) =>
        Clean(new UnclutterOptions { DryRun = dryRun, BackupFolder = Backups }, items);

    private CleanupResult Clean(UnclutterOptions options, params LeftoverItem[] items) =>
        new CleanupService(_targets, _targets, _files, options, new FixedTime()).Clean(items, CancellationToken.None);

    [Fact]
    public void Deletes_files_for_good_when_the_recycle_bin_is_turned_off()
    {
        var result = Clean(new UnclutterOptions { BackupFolder = Backups, UseRecycleBin = false }, Folder, Shortcut);

        _targets.Log.Should().Equal(@"delete for good X:\Data\Contoso Paint", @"delete for good X:\Desktop\Paint.lnk");
        result.Removed.Should().HaveCount(2);
        result.Recycled.Should().BeFalse();
    }

    [Fact]
    public void Removes_registry_keys_without_a_backup_when_backups_are_turned_off()
    {
        var result = Clean(new UnclutterOptions { BackupFolder = Backups, BackUpRegistry = false }, Key(@"Software\Contoso\Paint"));

        _targets.Log.Should().Equal(@"delete HKEY_CURRENT_USER\Software\Contoso\Paint");
        result.BackupFolder.Should().BeNull();
        result.Recycled.Should().BeTrue();
    }

    [Fact]
    public void Counts_a_key_as_removed_when_removing_its_parent_already_removed_it()
    {
        var result = Clean(false, Key(@"Software\Contoso"), Key(@"Software\Contoso\Paint"));

        _targets.Log.Should().HaveCount(2)
            .And.Contain(entry => entry.StartsWith(@"export HKEY_CURRENT_USER\Software\Contoso >"))
            .And.Contain(@"delete HKEY_CURRENT_USER\Software\Contoso");
        result.Removed.Should().HaveCount(2);
        result.Failed.Should().BeEmpty();
    }

    [Fact]
    public void Keeps_refusing_protected_items_with_both_safety_settings_off()
    {
        var options = new UnclutterOptions { BackupFolder = Backups, UseRecycleBin = false, BackUpRegistry = false };

        var result = Clean(options, Key(@"Software\Microsoft"), Key(@"Software\Classes\Paint.Document"), Key("Software"));

        _targets.Log.Should().BeEmpty();
        result.Failed.Should().OnlyContain(failed => failed.Reason == CleanupFailure.Protected);
    }

    [Fact]
    public void Changes_nothing_in_dry_run_mode_with_the_safety_settings_off()
    {
        var options = new UnclutterOptions { BackupFolder = Backups, DryRun = true, UseRecycleBin = false, BackUpRegistry = false };

        Clean(options, Folder, Key(@"Software\Contoso\Paint")).Removed.Should().HaveCount(2);

        _targets.Log.Should().BeEmpty();
    }

    [Fact]
    public void Recycles_files_and_backs_up_registry_keys_before_removing_them()
    {
        var result = Clean(false, Folder, Shortcut, Key(@"Software\Contoso\Paint"), Key(@"Software\Contoso Paint"));

        _targets.Log.Should().Equal(
            @"recycle X:\Data\Contoso Paint",
            @"recycle X:\Desktop\Paint.lnk",
            @"export HKEY_CURRENT_USER\Software\Contoso\Paint > X:\Backups\2026-12-13_09-30-00\001.reg",
            @"delete HKEY_CURRENT_USER\Software\Contoso\Paint",
            @"export HKEY_CURRENT_USER\Software\Contoso Paint > X:\Backups\2026-12-13_09-30-00\002.reg",
            @"delete HKEY_CURRENT_USER\Software\Contoso Paint");
        result.Removed.Should().HaveCount(4);
        result.Failed.Should().BeEmpty();
        result.RemovedBytes.Should().Be(302);
        result.BackupFolder.Should().Be(@"X:\Backups\2026-12-13_09-30-00");
    }

    [Fact]
    public void Never_removes_a_registry_key_whose_backup_failed()
    {
        _targets.Failures[@"export Software\Contoso\Paint"] = CleanupFailure.Other;

        var result = Clean(false, Key(@"Software\Contoso\Paint"));

        _targets.Log.Should().BeEmpty();
        result.Failed.Should().ContainSingle().Which.Reason.Should().Be(CleanupFailure.BackupFailed);
    }

    [Fact]
    public void Reports_items_in_use_and_carries_on()
    {
        _targets.Failures[Folder.Path] = CleanupFailure.InUse;

        var result = Clean(false, Folder, Shortcut);

        result.Failed.Should().ContainSingle().Which.Should().Match<FailedLeftover>(failed =>
            failed.Item == Folder && failed.Reason == CleanupFailure.InUse);
        result.Removed.Should().Equal(Shortcut);
    }

    [Fact]
    public void Counts_items_that_are_already_gone_as_removed()
    {
        var gone = Folder with { Path = @"X:\Data\Gone" };

        var result = Clean(false, gone);

        result.Removed.Should().Equal(gone);
        _targets.Log.Should().BeEmpty();
    }

    [Fact]
    public void Changes_nothing_in_dry_run_mode()
    {
        var result = Clean(true, Folder, Key(@"Software\Contoso\Paint"));

        _targets.Log.Should().BeEmpty();
        result.DryRun.Should().BeTrue();
        result.Removed.Should().HaveCount(2);
        result.BackupFolder.Should().BeNull();
    }

    [Theory]
    [InlineData(@"Software")]
    [InlineData(@"Software\Microsoft")]
    [InlineData(@"Software\Microsoft\Windows\CurrentVersion\Uninstall")]
    [InlineData(@"Software\Microsoft\Windows\CurrentVersion")]
    [InlineData(@"Software\Classes\Contoso")]
    [InlineData(@"Software\Policies\Contoso")]
    [InlineData(@"System\CurrentControlSet\Services\Contoso")]
    public void Refuses_system_registry_keys(string path)
    {
        var result = Clean(false, Key(path));

        result.Failed.Should().ContainSingle().Which.Reason.Should().Be(CleanupFailure.Protected);
        _targets.Log.Should().BeEmpty();
    }

    [Fact]
    public void Allows_an_apps_own_uninstall_entry()
    {
        Clean(false, Key(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\ContosoPaint")).Failed.Should().BeEmpty();
    }

    [Fact]
    public void Refuses_shared_folders()
    {
        var shared = Folder with { Path = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) };

        Clean(false, shared).Failed.Should().ContainSingle().Which.Reason.Should().Be(CleanupFailure.Protected);
        _targets.Log.Should().BeEmpty();
    }

    [Fact]
    public void Uses_a_new_backup_folder_when_one_with_the_same_time_exists()
    {
        _files.AddDirectory(@"X:\Backups\2026-12-13_09-30-00");

        Clean(false, Key(@"Software\Contoso")).BackupFolder.Should().Be(@"X:\Backups\2026-12-13_09-30-00_2");
    }

    private sealed class FixedTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 12, 13, 9, 30, 0, TimeSpan.Zero);

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }
}
