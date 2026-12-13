using Unclutter.Core.Apps;

namespace Unclutter.Core.Leftovers;

/// <summary>A leftover and the app it was found for.</summary>
public sealed record AppLeftover(InstalledApp App, LeftoverItem Item);

/// <summary>Combines the leftovers of several uninstalled apps into one list to review.</summary>
public static class LeftoverMerge
{
    /// <summary>
    /// Lists every app's leftovers once. An item found for more than one app keeps its highest confidence, and an
    /// item inside a folder or key that is already listed with at least the same confidence is left out, because
    /// removing that folder or key removes it too.
    /// </summary>
    public static IReadOnlyList<AppLeftover> Combine(IEnumerable<(InstalledApp App, IReadOnlyList<LeftoverItem> Items)> scans)
    {
        var byPath = new Dictionary<string, AppLeftover>(StringComparer.OrdinalIgnoreCase);
        var order = new List<string>();
        foreach (var (app, items) in scans)
        {
            foreach (var item in items)
            {
                var key = Trim(item.Path);
                if (!byPath.TryGetValue(key, out var existing))
                {
                    byPath[key] = new AppLeftover(app, item);
                    order.Add(key);
                }
                else if (item.Confidence > existing.Item.Confidence)
                {
                    byPath[key] = existing with { Item = existing.Item with { Confidence = item.Confidence } };
                }
            }
        }

        var all = order.Select(key => byPath[key]).ToList();
        return all.Where(leftover => !all.Any(other => Covers(other.Item, leftover.Item))).ToList();
    }

    /// <summary>True when removing <paramref name="parent"/> also removes <paramref name="child"/>.</summary>
    private static bool Covers(LeftoverItem parent, LeftoverItem child) =>
        parent.Kind is LeftoverKind.Folder or LeftoverKind.RegistryKey &&
        (parent.Kind == LeftoverKind.RegistryKey) == (child.Kind == LeftoverKind.RegistryKey) &&
        parent.Confidence >= child.Confidence &&
        Trim(child.Path).StartsWith(Trim(parent.Path) + @"\", StringComparison.OrdinalIgnoreCase);

    private static string Trim(string path) => path.TrimEnd('\\');
}
