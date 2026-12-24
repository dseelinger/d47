using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Journal;
using D47.Core.Knowledge;
using Xunit;

namespace D47.Core.Tests.Knowledge;

/// <summary>A Stronghold carrier search that names a Power says who can dock, and a Stronghold search points to it (#3026).</summary>
public class ANamedPowersStrongholdCarrierIsFoundTests
{
    private const string NeedsArcher = "You need to be pledged to Jerome Archer to dock there.";

    private const string SeveralPowers = "You can dock only at the carriers of the Power you are pledged to.";

    private const string NotEveryStronghold = "A Stronghold does not always have a Stronghold Carrier; search_stations finds them.";

    private sealed class FakeGalaxy(params StationSummary[] stations) : StubGalaxyService
    {
        public override Task<GalaxySearchResult> SearchAsync(GalaxyQuery query, CancellationToken cancellationToken) =>
            Task.FromResult(new GalaxySearchResult("Sol", 0, []));

        public override Task<StationSearchResult> FindStationsAsync(StationQuery query, CancellationToken cancellationToken) =>
            Task.FromResult(new StationSearchResult("Sol", stations.Length, stations));
    }

    private static readonly StationSummary Carrier = new()
    {
        Name = "Stronghold Carrier",
        SystemName = "TZ Arietis",
        ControllingPower = "Jerome Archer",
        PowerState = "Stronghold",
    };

    private static async Task<(ToolResult Result, GalaxySearchPosting Posting)> Run(
        string tool, string? pledge, StationSummary[] stations, params (string Name, string Value)[] values)
    {
        var board = new GalaxySearchBoard();
        var galaxy = new StationPowerFilter(
            new FakeGalaxy(stations), () => pledge is null ? PowerplayPledge.Unpledged : new PowerplayPledge(pledge));

        var registry = CapabilityRegistry.Build(
            [GalaxyCapability.Create(galaxy, () => "Sol", TestSurface.For(new MemoryInstall()).Settings, searches: board)]);

        var result = await registry.InvokeAsync(
            tool,
            new ToolArguments(values.ToDictionary(v => v.Name, v => v.Value, StringComparer.Ordinal)),
            TestContext.Current.CancellationToken);

        Assert.False(result.IsError, result.Content);

        return (result, board.Last(tool == "search_systems" ? GalaxySearchKind.Systems : GalaxySearchKind.Stations)!);
    }

    private static Task<(ToolResult Result, GalaxySearchPosting Posting)> Carriers(
        string? pledge, string power, params StationSummary[] stations) =>
        Run("search_stations", pledge, stations, ("station_type", "Stronghold carrier"), ("power", power));

    [Theory]
    [InlineData(null)]
    [InlineData("Zemina Torval")]
    public async Task TheAnswerEndsWithThePledgeDockingNeeds(string? pledge)
    {
        var (result, posting) = await Carriers(pledge, "Jerome Archer", Carrier);

        Assert.Contains("TZ Arietis", result.Content, StringComparison.Ordinal);
        Assert.EndsWith(" " + NeedsArcher, result.Content, StringComparison.Ordinal);
        Assert.Equal(NeedsArcher, posting.Notes);
    }

    [Fact]
    public async Task ThePledgedPowersOwnCarriersSayNothingAboutDocking()
    {
        var (result, posting) = await Carriers("Jerome Archer", "Jerome Archer", Carrier);

        Assert.Contains("TZ Arietis", result.Content, StringComparison.Ordinal);
        Assert.DoesNotContain("dock", result.Content, StringComparison.Ordinal);
        Assert.Empty(posting.Notes);
    }

    [Fact]
    public async Task NoCarrierFoundSaysNothingAboutDocking()
    {
        var (result, posting) = await Carriers(null, "Jerome Archer");

        Assert.DoesNotContain("dock", result.Content, StringComparison.Ordinal);
        Assert.Empty(posting.Notes);
    }

    [Fact]
    public async Task SeveralNamedPowersGetTheirOwnSentence()
    {
        // The tool's power argument accepts one name, so several are asked of the filter directly.
        var filter = new StationPowerFilter(new FakeGalaxy(Carrier), () => new PowerplayPledge("Jerome Archer"));

        Assert.True(StationQuery.TryParse(
            new StationSearch
            {
                ReferenceSystem = "Sol",
                StationTypes = "Stronghold carrier",
                Filters = new Dictionary<string, string> { ["power"] = "Jerome Archer, Zemina Torval" },
            },
            out var query,
            out var failure), failure);

        Assert.Equal(SeveralPowers, (await filter.FindStationsAsync(query, TestContext.Current.CancellationToken)).Docking);
    }

    [Fact]
    public async Task AStrongholdSystemSearchTellsOnlyTheModelThatACarrierMayBeMissing()
    {
        var (result, posting) = await Run("search_systems", null, [], ("power", "Jerome Archer"), ("power_state", "Stronghold"));

        Assert.EndsWith(NotEveryStronghold, result.Content, StringComparison.Ordinal);
        Assert.DoesNotContain("Stronghold Carrier", result.Spoken, StringComparison.Ordinal);
        Assert.DoesNotContain("Stronghold Carrier", posting.Answer, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Exploited")]
    [InlineData("Fortified")]
    [InlineData("Unoccupied")]
    public async Task OtherPowerplayStatesDoNotMentionCarriers(string state)
    {
        var (result, _) = await Run("search_systems", null, [], ("power_state", state));

        Assert.DoesNotContain("Stronghold Carrier", result.Content, StringComparison.Ordinal);
    }
}
