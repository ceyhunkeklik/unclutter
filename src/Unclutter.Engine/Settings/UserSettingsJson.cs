using System.Text.Json;
using System.Text.Json.Serialization;
using Unclutter.Core.Localization;
using Unclutter.Core.Settings;

namespace Unclutter.Engine.Settings;

/// <summary>
/// Reads and writes <see cref="UserSettings"/> as JSON.
/// </summary>
public static class UserSettingsJson
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>Reads settings. Missing values get their defaults; unreadable JSON gives the defaults.</summary>
    public static UserSettings Read(string json, out bool valid)
    {
        try
        {
            var settings = JsonSerializer.Deserialize<UserSettings>(json, Options);
            valid = settings is not null;
            return Normalize(settings ?? new UserSettings());
        }
        catch (JsonException)
        {
            valid = false;
            return new UserSettings();
        }
    }

    public static string Write(UserSettings settings) => JsonSerializer.Serialize(settings, Options);

    private static UserSettings Normalize(UserSettings settings) =>
        (settings.ProtectedApps ?? []).Aggregate(
            settings with { ProtectedApps = [], Language = AppLanguages.Normalize(settings.Language) },
            (result, name) => result.WithProtectedApp(name ?? string.Empty));
}
