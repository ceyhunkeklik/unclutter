using AwesomeAssertions;
using Unclutter.Core.Localization;

namespace Unclutter.Engine.Tests.Localization;

public sealed class AppLanguagesTests
{
    [Theory]
    [InlineData("tr-TR", "tr-TR")]
    [InlineData("de-AT", "de-DE")]
    [InlineData("fr-CA", "fr-FR")]
    [InlineData("pt-PT", "pt-BR")]
    [InlineData("es-MX", "es-ES")]
    [InlineData("zh-CN", "zh-Hans")]
    [InlineData("zh-Hans-CN", "zh-Hans")]
    [InlineData("ZH-HANS", "zh-Hans")]
    [InlineData("en-GB", "en-US")]
    [InlineData("zh-TW", "zh-Hant")]
    [InlineData("zh-HK", "zh-Hant")]
    [InlineData("zh-Hant-TW", "zh-Hant")]
    [InlineData("zh-SG", "zh-Hans")]
    [InlineData("nl-BE", "nl-NL")]
    [InlineData("ar-EG", "ar-SA")]
    [InlineData("he", "he-IL")]
    [InlineData("nn-NO", "nb-NO")]
    [InlineData("no", "nb-NO")]
    [InlineData("ko", "ko-KR")]
    [InlineData("sk-SK", "en-US")]
    [InlineData("", "en-US")]
    [InlineData(null, "en-US")]
    public void Matches_the_windows_language_to_a_translation(string? windows, string expected) =>
        AppLanguages.Match(windows).Should().Be(expected);
}
