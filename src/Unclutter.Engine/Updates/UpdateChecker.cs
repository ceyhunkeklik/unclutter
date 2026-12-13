using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Unclutter.Core.Updates;

namespace Unclutter.Engine.Updates;

/// <summary>
/// Looks for a newer Unclutter release on GitHub and downloads its installer. Only stable releases are considered,
/// and an installer is offered only when GitHub reports its SHA-256 hash, which the download is checked against.
/// </summary>
public sealed class UpdateChecker(HttpClient http)
{
    public static readonly Uri LatestRelease = new("https://api.github.com/repos/ceyhunkeklik/unclutter/releases/latest");

    /// <summary>
    /// Returns the latest release when it is newer than <paramref name="currentVersion"/>, or null when there is none.
    /// </summary>
    /// <param name="currentVersion">The running version, such as <c>1.0.0</c>.</param>
    /// <param name="runtimeId">The installer to pick: <c>win-x64</c> or <c>win-arm64</c>.</param>
    /// <exception cref="HttpRequestException">GitHub could not be reached or answered with an error.</exception>
    /// <exception cref="InvalidDataException">GitHub's answer could not be read.</exception>
    public async Task<AppUpdate?> CheckAsync(string currentVersion, string runtimeId, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, LatestRelease);
        request.Headers.Accept.ParseAdd("application/vnd.github+json");
        request.Headers.Add("X-GitHub-Api-Version", "2022-11-28");
        request.Headers.UserAgent.Add(new ProductInfoHeaderValue("Unclutter", ReleaseVersion.Clean(currentVersion)));

        using var response = await http.SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            // No stable release has been published yet.
            return null;
        }

        response.EnsureSuccessStatusCode();

        GitHubRelease? release;
        try
        {
            release = await response.Content.ReadFromJsonAsync<GitHubRelease>(cancellationToken).ConfigureAwait(false);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("GitHub's release could not be read.", ex);
        }

        if (release?.TagName is not { } tag || !IsGitHubPage(release.HtmlUrl, out var page))
        {
            throw new InvalidDataException("GitHub's release has no version or page.");
        }

        if (release.Draft || release.PreRelease || !ReleaseVersion.IsNewer(tag, currentVersion))
        {
            return null;
        }

        return new AppUpdate(ReleaseVersion.Clean(tag), page, FindInstaller(release.Assets, runtimeId));
    }

    /// <summary>
    /// Downloads <paramref name="asset"/> into <paramref name="destination"/> and checks its SHA-256 hash.
    /// </summary>
    /// <exception cref="InvalidDataException">The download does not match the hash GitHub reported.</exception>
    public async Task DownloadAsync(ReleaseAsset asset, Stream destination, CancellationToken cancellationToken)
    {
        using var response = await http.GetAsync(asset.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
            .ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        await using var source = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        var buffer = new byte[81920];
        int read;
        while ((read = await source.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
        {
            hash.AppendData(buffer, 0, read);
            await destination.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
        }

        var actual = Convert.ToHexStringLower(hash.GetHashAndReset());
        if (actual != asset.Sha256)
        {
            throw new InvalidDataException($"{asset.Name} has SHA-256 {actual}, but GitHub reported {asset.Sha256}.");
        }
    }

    private static ReleaseAsset? FindInstaller(IReadOnlyList<GitHubAsset>? assets, string runtimeId)
    {
        foreach (var asset in assets ?? [])
        {
            if (asset.Name is { } name
                && name.EndsWith($"-{runtimeId}-setup.msi", StringComparison.OrdinalIgnoreCase)
                && IsGitHubPage(asset.BrowserDownloadUrl, out var url)
                && asset.Digest is { } digest
                && digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase)
                && digest.Length == "sha256:".Length + 64
                && digest["sha256:".Length..].All(char.IsAsciiHexDigit))
            {
                return new ReleaseAsset(name, url, digest["sha256:".Length..].ToLowerInvariant());
            }
        }

        return null;
    }

    /// <summary>Only https links on github.com are followed or opened.</summary>
    private static bool IsGitHubPage(string? text, [NotNullWhen(true)] out Uri? url)
    {
        if (Uri.TryCreate(text, UriKind.Absolute, out var parsed)
            && parsed.Scheme == Uri.UriSchemeHttps
            && parsed.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase))
        {
            url = parsed;
            return true;
        }

        url = null;
        return false;
    }

    private sealed record GitHubRelease(
        [property: JsonPropertyName("tag_name")] string? TagName,
        [property: JsonPropertyName("html_url")] string? HtmlUrl,
        [property: JsonPropertyName("draft")] bool Draft,
        [property: JsonPropertyName("prerelease")] bool PreRelease,
        [property: JsonPropertyName("assets")] IReadOnlyList<GitHubAsset>? Assets);

    private sealed record GitHubAsset(
        [property: JsonPropertyName("name")] string? Name,
        [property: JsonPropertyName("browser_download_url")] string? BrowserDownloadUrl,
        [property: JsonPropertyName("digest")] string? Digest);
}
