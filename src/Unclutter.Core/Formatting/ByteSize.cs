using System.Globalization;

namespace Unclutter.Core.Formatting;

/// <summary>
/// Formats byte counts for display, for example "1.5 MB".
/// </summary>
public static class ByteSize
{
    private static readonly string[] Units = ["B", "KB", "MB", "GB", "TB"];

    public static string Format(long bytes) => Format(bytes, CultureInfo.CurrentCulture);

    public static string Format(long bytes, IFormatProvider provider)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(bytes);

        double value = bytes;
        var unit = 0;
        while (value >= 1024 && unit < Units.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        var format = unit == 0 || value >= 10 ? "0" : "0.#";
        return $"{value.ToString(format, provider)} {Units[unit]}";
    }
}
