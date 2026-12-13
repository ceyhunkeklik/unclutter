using Unclutter.Core.Formatting;

namespace Unclutter.App.ViewModels;

/// <summary>One line in the app details panel: the app itself, or something it has on this PC.</summary>
public sealed record DetailRow(string Glyph, string Title, string Subtitle, long? SizeBytes)
{
    public string SizeText => SizeBytes is { } bytes ? ByteSize.Format(bytes) : string.Empty;

    public string AccessibleName => $"{Title}, {Subtitle}";
}

/// <summary>A titled group of rows in the app details panel.</summary>
public sealed class DetailGroup(string title, IEnumerable<DetailRow> rows) : List<DetailRow>(rows)
{
    public string Title { get; } = title;
}
