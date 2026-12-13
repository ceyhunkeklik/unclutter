using Unclutter.Core.Apps;
using Unclutter.Core.Leftovers;

namespace Unclutter.Engine.Tests.Leftovers;

public class LeftoverMergeTests
{
    private static readonly InstalledApp Paint = new() { Id = "paint", KeyName = "paint", DisplayName = "Contoso Paint" };
    private static readonly InstalledApp Viewer = new() { Id = "viewer", KeyName = "viewer", DisplayName = "Contoso Viewer" };

    private static LeftoverItem Folder(string path, LeftoverConfidence confidence) =>
        new(LeftoverKind.Folder, path, confidence, LeftoverReason.NamedAfterApp);

    private static LeftoverItem Key(string path, LeftoverConfidence confidence) =>
        new(LeftoverKind.RegistryKey, path, confidence, LeftoverReason.NamedAfterApp);

    [Fact]
    public void Keeps_every_app_s_leftovers_with_the_app_they_belong_to()
    {
        var merged = LeftoverMerge.Combine([
            (Paint, [Folder(@"X:\Data\Contoso Paint", LeftoverConfidence.High)]),
            (Viewer, [Folder(@"X:\Data\Contoso Viewer", LeftoverConfidence.Medium)]),
        ]);

        merged.Select(leftover => (leftover.App.DisplayName, leftover.Item.Path)).Should().Equal(
            ("Contoso Paint", @"X:\Data\Contoso Paint"),
            ("Contoso Viewer", @"X:\Data\Contoso Viewer"));
    }

    [Fact]
    public void Lists_an_item_found_for_two_apps_once_with_its_highest_confidence()
    {
        var merged = LeftoverMerge.Combine([
            (Paint, [Folder(@"X:\Data\Contoso", LeftoverConfidence.Low)]),
            (Viewer, [Folder(@"x:\data\contoso\", LeftoverConfidence.Medium)]),
        ]);

        merged.Should().ContainSingle().Which.Should().Be(
            new AppLeftover(Paint, Folder(@"X:\Data\Contoso", LeftoverConfidence.Medium)));
    }

    [Fact]
    public void Leaves_out_items_inside_a_listed_folder_or_key()
    {
        var merged = LeftoverMerge.Combine([
            (Paint, [Folder(@"X:\Data\Contoso", LeftoverConfidence.High), Key(@"HKCU\Software\Contoso", LeftoverConfidence.High)]),
            (Viewer, [Folder(@"X:\Data\Contoso\Viewer", LeftoverConfidence.High), Key(@"HKCU\Software\Contoso\Viewer", LeftoverConfidence.Medium)]),
        ]);

        merged.Select(leftover => leftover.Item.Path).Should().Equal(@"X:\Data\Contoso", @"HKCU\Software\Contoso");
    }

    [Fact]
    public void Keeps_a_more_certain_item_inside_a_less_certain_folder()
    {
        var merged = LeftoverMerge.Combine([
            (Paint, [Folder(@"X:\Data\Contoso", LeftoverConfidence.Low)]),
            (Viewer, [Folder(@"X:\Data\Contoso\Viewer", LeftoverConfidence.High), Folder(@"X:\Data\ContosoViewer", LeftoverConfidence.High)]),
        ]);

        merged.Select(leftover => leftover.Item.Path).Should().Equal(
            @"X:\Data\Contoso", @"X:\Data\Contoso\Viewer", @"X:\Data\ContosoViewer");
    }
}
