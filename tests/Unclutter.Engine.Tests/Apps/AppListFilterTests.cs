using Unclutter.Core.Apps;

namespace Unclutter.Engine.Tests.Apps;

public class AppListFilterTests
{
    private static readonly InstalledApp Alpha = new()
    {
        Id = "a", KeyName = "a", DisplayName = "Alpha Notes", Publisher = "Contoso",
        EstimatedSizeBytes = 100, InstallDate = new DateOnly(2022, 1, 1),
    };

    private static readonly InstalledApp Beta = new()
    {
        Id = "b", KeyName = "b", DisplayName = "beta Player", Publisher = "Fabrikam",
        EstimatedSizeBytes = 300, InstallDate = new DateOnly(2024, 6, 1),
    };

    private static readonly InstalledApp Gamma = new()
    {
        Id = "g", KeyName = "g", DisplayName = "Gamma Tool", Publisher = null,
    };

    private static readonly InstalledApp Runtime = new()
    {
        Id = "r", KeyName = "r", DisplayName = "Contoso Runtime", Publisher = "Contoso",
        EstimatedSizeBytes = 900, IsProtected = true,
    };

    private static readonly InstalledApp[] All = [Gamma, Runtime, Beta, Alpha];

    private static IEnumerable<string> Names(IReadOnlyList<InstalledApp> apps) => apps.Select(a => a.DisplayName);

    [Fact]
    public void Sorts_by_name_ignoring_case_and_hides_protected_apps()
    {
        Names(AppListFilter.Apply(All, null, AppSortOrder.Name, includeProtected: false))
            .Should().Equal("Alpha Notes", "beta Player", "Gamma Tool");
    }

    [Fact]
    public void Includes_protected_apps_when_asked()
    {
        AppListFilter.Apply(All, null, AppSortOrder.Name, includeProtected: true)
            .Should().Contain(Runtime);
    }

    [Fact]
    public void Sorts_by_size_largest_first_with_unknown_sizes_last()
    {
        Names(AppListFilter.Apply(All, "", AppSortOrder.Size, includeProtected: true))
            .Should().Equal("Contoso Runtime", "beta Player", "Alpha Notes", "Gamma Tool");
    }

    [Fact]
    public void Sorts_by_install_date_newest_first_with_unknown_dates_last()
    {
        Names(AppListFilter.Apply(All, null, AppSortOrder.InstallDate, includeProtected: false))
            .Should().Equal("beta Player", "Alpha Notes", "Gamma Tool");
    }

    [Theory]
    [InlineData("PLAYER", "beta Player")]
    [InlineData("  fabri ", "beta Player")]
    [InlineData("tool", "Gamma Tool")]
    public void Searches_name_and_publisher(string search, string expected)
    {
        Names(AppListFilter.Apply(All, search, AppSortOrder.Name, includeProtected: false))
            .Should().Equal(expected);
    }

    [Fact]
    public void Returns_nothing_when_search_has_no_match()
    {
        AppListFilter.Apply(All, "zzz", AppSortOrder.Name, includeProtected: true).Should().BeEmpty();
    }
}
