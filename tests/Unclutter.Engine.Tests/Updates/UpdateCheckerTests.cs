using System.Net;
using System.Security.Cryptography;
using System.Text;
using Unclutter.Core.Updates;
using Unclutter.Engine.Updates;

namespace Unclutter.Engine.Tests.Updates;

public class UpdateCheckerTests
{
    private static readonly byte[] Msi = Encoding.ASCII.GetBytes("pretend installer");
    private static readonly string MsiHash = Convert.ToHexStringLower(SHA256.HashData(Msi));

    private static string Release(string tag, bool prerelease = false, string? digest = null, string page = "https://github.com/ceyhunkeklik/unclutter/releases/tag/v1.2.0") => $$"""
        {
          "tag_name": "{{tag}}",
          "html_url": "{{page}}",
          "draft": false,
          "prerelease": {{(prerelease ? "true" : "false")}},
          "assets": [
            { "name": "Unclutter-1.2.0-win-x64-portable.zip", "browser_download_url": "https://github.com/x/zip", "digest": "sha256:{{MsiHash}}" },
            { "name": "Unclutter-1.2.0-win-arm64-setup.msi", "browser_download_url": "https://github.com/x/arm64.msi", "digest": "sha256:{{MsiHash}}" },
            { "name": "Unclutter-1.2.0-win-x64-setup.msi", "browser_download_url": "https://github.com/x/x64.msi", "digest": {{(digest is null ? $"\"sha256:{MsiHash.ToUpperInvariant()}\"" : digest)}} }
          ]
        }
        """;

    private static UpdateChecker Checker(FakeHandler handler) => new(new HttpClient(handler));

    [Fact]
    public async Task Offers_a_newer_release_with_the_installer_for_this_architecture()
    {
        var handler = new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Release("v1.2.0")) });

        var update = await Checker(handler).CheckAsync("1.1.0+abc123", "win-x64", CancellationToken.None);

        update.Should().NotBeNull();
        update!.Version.Should().Be("1.2.0");
        update.ReleasePage.Should().Be(new Uri("https://github.com/ceyhunkeklik/unclutter/releases/tag/v1.2.0"));
        update.Installer.Should().Be(new ReleaseAsset("Unclutter-1.2.0-win-x64-setup.msi", new Uri("https://github.com/x/x64.msi"), MsiHash));
        handler.Requests.Single().Headers.UserAgent.ToString().Should().Be("Unclutter/1.1.0");
    }

    [Theory]
    [InlineData("v1.1.0")]
    [InlineData("v1.0.9")]
    [InlineData("not a version")]
    public async Task Offers_nothing_when_the_release_is_not_newer(string tag)
    {
        var handler = new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Release(tag)) });

        (await Checker(handler).CheckAsync("1.1.0", "win-x64", CancellationToken.None)).Should().BeNull();
    }

    [Fact]
    public async Task Offers_nothing_for_a_pre_release()
    {
        var handler = new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Release("v2.0.0-rc.1", prerelease: true)) });

        (await Checker(handler).CheckAsync("1.1.0", "win-x64", CancellationToken.None)).Should().BeNull();
    }

    [Fact]
    public async Task Offers_nothing_when_no_release_was_published()
    {
        var handler = new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound));

        (await Checker(handler).CheckAsync("1.1.0", "win-x64", CancellationToken.None)).Should().BeNull();
    }

    [Theory]
    [InlineData("null")]
    [InlineData("\"sha1:abc\"")]
    [InlineData("\"sha256:not-hex\"")]
    public async Task Offers_no_installer_without_a_sha256_digest(string digest)
    {
        var handler = new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Release("v1.2.0", digest: digest)) });

        var update = await Checker(handler).CheckAsync("1.1.0", "win-x64", CancellationToken.None);

        update!.Installer.Should().BeNull();
    }

    [Theory]
    [InlineData("http://github.com/ceyhunkeklik/unclutter/releases/tag/v1.2.0")]
    [InlineData("https://example.com/releases/tag/v1.2.0")]
    public async Task Rejects_a_release_page_outside_github(string page)
    {
        var handler = new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Release("v1.2.0", page: page)) });

        var check = () => Checker(handler).CheckAsync("1.1.0", "win-x64", CancellationToken.None);

        await check.Should().ThrowAsync<InvalidDataException>();
    }

    [Fact]
    public async Task Reports_an_unreadable_answer()
    {
        var handler = new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("<html>") });

        var check = () => Checker(handler).CheckAsync("1.1.0", "win-x64", CancellationToken.None);

        await check.Should().ThrowAsync<InvalidDataException>();
    }

    [Fact]
    public async Task Reports_a_server_error()
    {
        var handler = new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.Forbidden));

        var check = () => Checker(handler).CheckAsync("1.1.0", "win-x64", CancellationToken.None);

        await check.Should().ThrowAsync<HttpRequestException>();
    }

    [Fact]
    public async Task Downloads_an_installer_that_matches_its_hash()
    {
        var handler = new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Msi) });
        using var target = new MemoryStream();

        await Checker(handler).DownloadAsync(new ReleaseAsset("setup.msi", new Uri("https://github.com/x/x64.msi"), MsiHash), target, CancellationToken.None);

        target.ToArray().Should().Equal(Msi);
        handler.Requests.Single().RequestUri.Should().Be(new Uri("https://github.com/x/x64.msi"));
    }

    [Fact]
    public async Task Rejects_a_download_that_does_not_match_its_hash()
    {
        var handler = new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([1, 2, 3]) });
        using var target = new MemoryStream();

        var download = () => Checker(handler).DownloadAsync(new ReleaseAsset("setup.msi", new Uri("https://github.com/x/x64.msi"), MsiHash), target, CancellationToken.None);

        await download.Should().ThrowAsync<InvalidDataException>();
    }

    private sealed class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            return Task.FromResult(respond(request));
        }
    }
}
