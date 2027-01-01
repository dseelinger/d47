using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Conversation;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Tests.Journal;
using Xunit;

namespace D47.Core.Tests.Knowledge;

/// <summary><c>find_stolen_cargo_buyer</c>: one black market the current ship can land at, with its caveats.</summary>
public sealed class StolenCargoGoesToTheNearestBlackMarketTheShipFitsTests
{
    private const string Caveats =
        " A listed black market does not prove the station takes your cargo."
        + " Stations run by criminal factions may also buy stolen goods on the open market.";

    private static readonly DateTimeOffset Now = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);

    private static readonly StarPosition Here = new(1, 2, 3);

    private sealed class FakeGalaxy : StubGalaxyService
    {
        public List<StationSummary> Stations { get; } = [];

        public string? Fails { get; set; }

        public StationQuery? Asked { get; private set; }

        public override Task<StationSearchResult> FindStationsAsync(StationQuery query, CancellationToken cancellationToken)
        {
            Asked = query;

            return Fails is { } reason
                ? throw new GalaxyUnavailableException(reason)
                : Task.FromResult(new StationSearchResult("Sol", Stations.Count, Stations));
        }
    }

    private readonly FakeGalaxy _galaxy = new();

    private readonly LastFoundSystem _lastFound = new();

    private static StationSummary Station(string name, int? small, int? medium, int? large) => new()
    {
        Name = name,
        SystemName = $"{name} System",
        Distance = 12.43,
        SmallPads = small,
        MediumPads = medium,
        LargePads = large,
        UpdatedAt = Now.AddHours(-5),
    };

    private async Task<ToolResult> AskAsync(string? ship, string? near = null, string? current = "Sol")
    {
        string[] lines = ship is null
            ? []
            : [$$"""{"timestamp":"2026-12-20T11:00:00Z","event":"Loadout","Ship":"{{ship}}","ShipID":1,"Modules":[]}"""];

        var state = JournalScript.Commander("F1", "Example", lines);

        var arguments = near is null
            ? ToolArguments.Empty
            : new ToolArguments(new Dictionary<string, string>(StringComparer.Ordinal) { ["near"] = near });

        return await GalaxyCapability.Create(
                _galaxy,
                () => current,
                TestSurface.For(new MemoryInstall()).Settings,
                now: () => Now,
                lastFound: _lastFound,
                gameState: () => state,
                currentPosition: () => Here)
            .Tools.Single(tool => tool.Name == "find_stolen_cargo_buyer")
            .Handler(arguments, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task ALargeShipIsSentToALargePad()
    {
        _galaxy.Stations.AddRange([Station("Outpost", 2, 1, 0), Station("Port", 4, 4, 2)]);

        var result = await AskAsync("cutter");

        Assert.False(result.IsError, result.Content);
        Assert.Equal(
            "The nearest black market is Port in Port System, 12.4 light years away, with a large pad. Reported 5 hours ago."
            + Caveats,
            result.Content);
        Assert.Equal(PadSize.Large, _galaxy.Asked!.MinPad);
        Assert.Equal("Port System", _lastFound.System);
        Assert.Equal("Port", _lastFound.Station);
    }

    [Fact]
    public async Task AMediumShipIsSentToAStationWithOnlyLargePads()
    {
        _galaxy.Stations.AddRange([Station("Tiny", 2, 0, 0), Station("Big", 0, 0, 1), Station("Later", 2, 2, 2)]);

        var result = await AskAsync("python_nx");

        Assert.StartsWith(
            "The nearest black market is Big in Big System, 12.4 light years away, with a large pad. Reported",
            result.Content,
            StringComparison.Ordinal);
        Assert.Null(_galaxy.Asked!.MinPad);
    }

    [Fact]
    public async Task TheSearchIsForRecentBlackMarketsOffCarriersFromTheCommandersPosition()
    {
        await AskAsync("python_nx");

        var asked = _galaxy.Asked!;
        Assert.Equal(["Black Market"], asked.Services);
        Assert.Equal(72, asked.MaxReportAgeHours);
        Assert.DoesNotContain(StationKind.FleetCarrier, asked.Kinds!);
        Assert.Null(asked.ReferenceSystem);
        Assert.Equal(Here, asked.ReferencePosition);
    }

    [Fact]
    public async Task ANamedSystemIsSearchedFrom()
    {
        await AskAsync("python_nx", near: "Lave");

        Assert.Equal("Lave", _galaxy.Asked!.ReferenceSystem);
        Assert.Null(_galaxy.Asked.ReferencePosition);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("a_hull_with_no_row")]
    public async Task WithTheShipUnknownTheNearestIsNamedAndThePadIsSaidToBeUnchecked(string? ship)
    {
        _galaxy.Stations.AddRange([Station("Outpost", 2, 0, 0), Station("Port", 4, 4, 2)]);

        var result = await AskAsync(ship);

        Assert.Equal(
            "The nearest black market is Outpost in Outpost System, 12.4 light years away, with a small pad."
            + " I don't know what pad your ship needs, so I did not check that it fits. Reported 5 hours ago."
            + Caveats,
            result.Content);
    }

    [Fact]
    public async Task WithNoPadCountsThePadsAreSaidToBeUnknown()
    {
        _galaxy.Stations.Add(Station("Port", null, null, null));

        var result = await AskAsync("cutter");

        Assert.Equal(
            "The nearest black market is Port in Port System, 12.4 light years away. Its landing pads are not known."
            + " Reported 5 hours ago."
            + Caveats,
            result.Content);
    }

    [Fact]
    public async Task WhenNoneFitsNoStationIsNamed()
    {
        _lastFound.Remember("Older System");
        _galaxy.Stations.Add(Station("Outpost", 2, 0, 0));

        var result = await AskAsync("python_nx");

        Assert.False(result.IsError, result.Content);
        Assert.Equal(
            "None of the black markets I found has a pad your ship fits. Only reports from the last 3 days were considered.",
            result.Content);
        Assert.Null(_lastFound.System);
    }

    [Theory]
    [InlineData("python_nx", "I found no black market within 500 light years.")]
    [InlineData("cutter", "I found no black market with a large pad within 500 light years.")]
    public async Task WhenNoneIsFoundItSaysSo(string ship, string said)
    {
        _lastFound.Remember("Older System");

        var result = await AskAsync(ship);

        Assert.False(result.IsError, result.Content);
        Assert.Equal($"{said} Only reports from the last 3 days were considered.", result.Content);
        Assert.Null(_lastFound.System);
    }

    [Fact]
    public async Task WithNoSystemNothingIsSearched()
    {
        Assert.True((await AskAsync("cutter", current: null)).IsError);
        Assert.Null(_galaxy.Asked);
    }

    [Fact]
    public async Task AFailedSearchIsSaid()
    {
        _galaxy.Fails = "The galaxy search reported a server error.";

        var result = await AskAsync("cutter");

        Assert.True(result.IsError);
        Assert.Equal("The galaxy search reported a server error.", result.Content);
    }

    [Theory]
    [InlineData("where can i sell this stolen cargo")]
    [InlineData("where can i sell stolen cargo")]
    [InlineData("where can i sell stolen goods")]
    [InlineData("where do i sell stolen cargo")]
    public void EachPhraseReachesTheToolWithoutAModel(string said)
    {
        var router = new KeywordRouter(TestSurface.For(new MemoryInstall()).Registry);

        Assert.Equal("find_stolen_cargo_buyer", router.MatchToolCommand(said)?.ToolName);
    }
}
