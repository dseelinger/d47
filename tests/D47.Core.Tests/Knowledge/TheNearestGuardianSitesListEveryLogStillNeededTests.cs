using System.Globalization;
using D47.Core.Journal;
using D47.Core.Knowledge;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Knowledge;

/// <summary>What the Guardian logs page reads: the nearest sites with every log needed, and the last site of each kind (#2829).</summary>
public sealed class TheNearestGuardianSitesListEveryLogStillNeededTests
{
    private static readonly GuardianSite Start = GuardianSites.All.First(site => site.Body == "HIP 39768 A 14 f");

    private static CommanderGameState After(params string[] lines)
    {
        var state = new CommanderGameState(new CommanderIdentity("F735466", "John Deparagon"));

        foreach (var line in lines)
        {
            Assert.True(JournalEvent.TryParse(line, NullLogger.Instance, out var parsed));
            state.Apply(parsed!);
        }

        return state;
    }

    private static string Approach(string name, string body) =>
        $$"""{"timestamp":"2026-12-11T10:00:00Z","event":"ApproachSettlement","Name":"{{name}}","SystemAddress":1,"BodyName":"{{body}}","Latitude":1.5,"Longitude":2.5}""";

    [Theory]
    [InlineData(GuardianSiteKind.Ruin)]
    [InlineData(GuardianSiteKind.Structure)]
    public void EveryCategoryIsInTheListedOrder(GuardianSiteKind kind)
    {
        Assert.Equal(
            GuardianLogs.All.Where(log => log.Kind == kind).Select(log => log.Category).Distinct().Order(StringComparer.Ordinal),
            GuardianLogs.Categories(kind).Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData(GuardianSiteKind.Ruin)]
    [InlineData(GuardianSiteKind.Structure)]
    public void TheFiveNearestSitesOfTheKindAreListedNearestFirst(GuardianSiteKind kind)
    {
        var found = GuardianLogsNearby.Nearest(Start.At, kind, new HashSet<GuardianLogName>(), 5);

        Assert.Equal(5, found.Count);
        Assert.All(found, site => Assert.Equal(kind, site.Site.Kind));
        Assert.Equal(0, found[0].LightYears);
        Assert.Equal(found.Select(site => site.LightYears).Order(), found.Select(site => site.LightYears));
    }

    [Fact]
    public void ASiteListsEveryLogItGivesThatIsNotDecodedByCategoryThenNumber()
    {
        var all = GuardianLogsNearby.Nearest(Start.At, GuardianSiteKind.Ruin, new HashSet<GuardianLogName>(), 1)[0];
        var marked = GuardianLogName.Of(all.Logs[0]);

        var left = GuardianLogsNearby.Nearest(Start.At, GuardianSiteKind.Ruin, new HashSet<GuardianLogName> { marked }, 5)
            .Single(found => ReferenceEquals(found.Site, all.Site));

        Assert.Equal(all.Logs.Skip(1), left.Logs);
        Assert.True(left.Logs.Count > 3, string.Create(CultureInfo.InvariantCulture, $"Only {left.Logs.Count} logs listed."));
        Assert.Equal(
            all.Logs.OrderBy(log => GuardianLogs.Categories(log.Kind).ToList().IndexOf(log.Category)).ThenBy(log => log.Number),
            all.Logs);
    }

    [Fact]
    public void ASiteWithNothingLeftIsNotListed()
    {
        var first = GuardianLogsNearby.Nearest(Start.At, GuardianSiteKind.Ruin, new HashSet<GuardianLogName>(), 1)[0];
        var decoded = first.Logs.Select(GuardianLogName.Of).ToHashSet();

        Assert.DoesNotContain(
            GuardianLogsNearby.Nearest(Start.At, GuardianSiteKind.Ruin, decoded, 5), found => ReferenceEquals(found.Site, first.Site));

        Assert.Empty(GuardianLogsNearby.Nearest(
            Start.At, GuardianSiteKind.Ruin, GuardianLogs.All.Select(GuardianLogName.Of).ToHashSet(), 5));
    }

    [Fact]
    public void ApproachingAStructureLeavesTheLastRuinInPlace()
    {
        var state = After(Approach("$Ancient:#index=1;", "Sol 1 b"), Approach("$Ancient_Tiny_002:#index=1;", "Sol 2"));

        Assert.Equal("Sol 1 b", state.GuardianRuin?.Body);
        Assert.Equal("Sol 2", state.GuardianStructure?.Body);
        Assert.Equal("Sol 2", state.GuardianSite?.Body);
    }

    [Fact]
    public void NoSiteOfAKindIsGivenUntilOneIsApproached()
    {
        var state = After(Approach("$Ancient_Tiny_002:#index=1;", "Sol 2"));

        Assert.Null(state.GuardianRuin);
        Assert.NotNull(state.GuardianStructure);
    }
}
