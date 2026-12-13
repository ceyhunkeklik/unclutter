using Unclutter.App.Helpers;
using Unclutter.Core.Leftovers;

namespace Unclutter.App.ViewModels;

/// <summary>A titled group of leftovers, such as folders or registry keys.</summary>
public sealed class LeftoverGroup(string title, IEnumerable<LeftoverItemViewModel> items) : List<LeftoverItemViewModel>(items)
{
    private static readonly (string TitleKey, LeftoverKind[] Kinds)[] Layout =
    [
        ("Leftovers_GroupFiles", [LeftoverKind.Folder, LeftoverKind.File]),
        ("Leftovers_GroupShortcuts", [LeftoverKind.Shortcut]),
        ("Leftovers_GroupRegistry", [LeftoverKind.RegistryKey]),
    ];

    public string Title { get; } = title;

    /// <summary>Sorts <paramref name="items"/> into the groups shown to the user, leaving out empty ones.</summary>
    public static IEnumerable<LeftoverGroup> Build(IReadOnlyList<LeftoverItemViewModel> items)
    {
        foreach (var (titleKey, kinds) in Layout)
        {
            var members = items.Where(item => kinds.Contains(item.Item.Kind)).ToList();
            if (members.Count > 0)
            {
                yield return new LeftoverGroup(ResourceStrings.Get(titleKey), members);
            }
        }
    }
}
