using System.Reflection;

namespace Unclutter.App.Helpers;

/// <summary>The app's Semantic Versioning string, such as 1.0.0-rc.1, as set in Directory.Build.props.</summary>
internal static class AppVersion
{
    public static string Current { get; } =
        typeof(AppVersion).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? typeof(AppVersion).Assembly.GetName().Version?.ToString(3)
        ?? string.Empty;
}
