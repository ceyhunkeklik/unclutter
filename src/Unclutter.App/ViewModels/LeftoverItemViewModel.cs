using CommunityToolkit.Mvvm.ComponentModel;
using Unclutter.App.Helpers;
using Unclutter.Core.Formatting;
using Unclutter.Core.Leftovers;

namespace Unclutter.App.ViewModels;

/// <summary>
/// One leftover in the review list. High confidence items start selected.
/// </summary>
public partial class LeftoverItemViewModel : ObservableObject
{
    /// <param name="appName">The app it was found for, when the leftovers of several apps are reviewed together.</param>
    public LeftoverItemViewModel(LeftoverItem item, string? appName = null)
    {
        Item = item;
        AppName = appName;
        IsSelected = item.Confidence == LeftoverConfidence.High;
    }

    public LeftoverItem Item { get; }

    public string? AppName { get; }

    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    public string Path => Item.Path;

    public string Glyph => Item.Kind switch
    {
        LeftoverKind.Folder => "",
        LeftoverKind.Shortcut => "",
        LeftoverKind.RegistryKey => "",
        _ => "",
    };

    public string SizeText => Item.SizeBytes is { } bytes ? ByteSize.Format(bytes) : string.Empty;

    public string ConfidenceText => ResourceStrings.Get($"Leftovers_Confidence{Item.Confidence}");

    public string ReasonText => ResourceStrings.Get($"Leftovers_Reason{Item.Reason}");

    /// <summary>Why it was found, and for which app when several apps are reviewed together.</summary>
    public string DetailText => AppName is null ? ReasonText : $"{AppName} · {ReasonText}";

    public string AccessibleName => $"{Path}, {ConfidenceText}, {DetailText}";
}
