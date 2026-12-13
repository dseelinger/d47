using D47.Core.Journal;
using D47.Core.Knowledge;
using Xunit;

namespace D47.Core.Tests.Knowledge;

public class TheRecordCleanerIsSearchableTests
{
    [Fact]
    public void TheUnderworldContactTokenIsNamedRecordCleaner()
    {
        Assert.Equal("Record Cleaner", StationServices.Describe("UnderworldContact").Name);
    }

    [Fact]
    public void TheRecordCleanerSitsWhereInterstellarFactorsDoes()
    {
        Assert.Equal(
            StationServices.Describe("facilitator").Order - 1,
            StationServices.Describe("UnderworldContact").Order);
    }

    [Fact]
    public void TheRecordCleanerQuickSearchAsksForTheService()
    {
        var search = Assert.Single(QuickSearches.All, candidate => candidate.Name == "record cleaner");

        Assert.Equal("search_stations", search.Tool);
        Assert.Equal("Record Cleaner", Assert.Single(search.Arguments).Value);
    }

    [Theory]
    [InlineData("Low Criminal")]
    [InlineData("Medium Criminal")]
    [InlineData("High Criminal")]
    public void ASystemSearchTakesACriminalSecurityLevel(string level)
    {
        Assert.True(GalaxyCriteria.TryParse(
            GalaxySearchKind.Systems,
            new Dictionary<string, string>(StringComparer.Ordinal) { ["security"] = level },
            out var criteria,
            out var failure), failure);
        Assert.Equal(level, Assert.Single(Assert.Single(criteria).Choices));
    }
}
