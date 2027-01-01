using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Configuration;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Tests.Knowledge;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Journal;

/// <summary>Everything one build still needs, and where to buy it.</summary>
public class WhereToBuyTheWholeBuildTests
{
    private sealed class FakeTrade : StubTradePlanService
    {
        public SourcingSearch? Last { get; private set; }

        public SourcingAnswer Answer { get; set; } = SourcingAnswer.Empty;

        public override Task<TradeRoute?> PlanAsync(TradeQuery query, CancellationToken cancellationToken) =>
            Task.FromResult<TradeRoute?>(null);

        public override Task<CommodityAnswer> FindCommodityAsync(
            CommoditySearch search, CancellationToken cancellationToken) =>
            Task.FromResult(CommodityAnswer.Empty);

        public override Task<SourcingAnswer> SourceConstructionAsync(
            SourcingSearch search, CancellationToken cancellationToken)
        {
            Last = search;

            return Task.FromResult(Answer);
        }

        public override Task<StationQuote?> QuoteAsync(
            long marketId,
            string commodity,
            CancellationToken cancellationToken) => Task.FromResult<StationQuote?>(null);

        public override Task<BestCargoAnswer?> BestCargoAsync(
            BestCargoSearch search,
            CancellationToken cancellationToken) => Task.FromResult<BestCargoAnswer?>(null);
    }

    private const string Docked =
        """
        {"timestamp":"2026-08-25T09:30:00Z","event":"Docked","StationName":"Ratraii Construction Site",
         "StarSystem":"Ratraii","MarketID":3960809986}
        """;

    private const string Depot =
        """
        { "timestamp":"2026-08-25T10:00:00Z", "event":"ColonisationConstructionDepot",
          "MarketID":3960809986, "ConstructionProgress":0.25,
          "ConstructionComplete":false, "ConstructionFailed":false,
          "ResourcesRequired":[
            { "Name":"$aluminium_name;", "Name_Localised":"Aluminium",
              "RequiredAmount":500, "ProvidedAmount":100, "Payment":3239 },
            { "Name":"$steel_name;", "Name_Localised":"Steel",
              "RequiredAmount":300, "ProvidedAmount":0, "Payment":5000 } ] }
        """;

    private static GameStateStore Store(string? hull = null)
    {
        var gameState = new GameStateStore();

        string[] lines =
        [
            """{"timestamp":"2026-08-25T09:00:00Z","event":"Commander","FID":"F1","Name":"Fixture"}""",
            Docked.ReplaceLineEndings(" "),
            Depot.ReplaceLineEndings(" "),
        ];

        if (hull is not null)
        {
            lines =
            [
                .. lines,
                $$"""{"timestamp":"2026-08-25T10:01:00Z","event":"Loadout","Ship":"{{hull}}","ShipID":1,"CargoCapacity":400,"Modules":[]}""",
            ];
        }

        foreach (var line in lines)
        {
            Assert.True(JournalEvent.TryParse(line, NullLogger.Instance, out var parsed));
            gameState.Apply(parsed!);
        }

        return gameState;
    }

    private static MarketSnapshot Market(string station, params (string Commodity, int Buy, int Supply)[] quotes) =>
        new()
        {
            Station = station,
            System = station,
            HasLargePad = true,
            UpdatedAt = DateTimeOffset.UnixEpoch,
            Quotes = quotes.ToDictionary(
                quote => quote.Commodity,
                quote => new MarketQuote(quote.Commodity) { BuyPrice = quote.Buy, Supply = quote.Supply },
                StringComparer.OrdinalIgnoreCase),
        };

    private static SettingsService Settings(MemoryInstall install)
    {
        var store = new SettingsStore(install.Paths, install.Files, NullLogger<SettingsStore>.Instance);

        return new SettingsService(
            store,
            new SecretStore(install.Paths, new ReversibleProtector(), install.Files, NullLogger<SecretStore>.Instance),
            store.Load(),
            NullLogger<SettingsService>.Instance);
    }

    private static async Task<(string Said, FakeTrade Trade, SourcingBoard Board)> AskAsync(
        MemoryInstall install,
        SourcingAnswer? answer = null,
        string? hull = null)
    {
        var gameState = Store(hull);
        var trade = new FakeTrade { Answer = answer ?? SourcingAnswer.Empty };
        var board = new SourcingBoard();

        var settings = Settings(install);

        var registry = CapabilityRegistry.Build(
        [
            ColonisationCapability.Create(
                () => gameState.Active,
                null,
                settings,
                trade,
                board,
                () => new DateTimeOffset(2026, 8, 25, 12, 0, 0, TimeSpan.Zero)),
        ]);

        var result = await registry.InvokeAsync(
            "get_construction_needs",
            ToolArguments.FromJson("""{"where_to_buy":true}"""),
            TestContext.Current.CancellationToken);

        return (result.Content, trade, board);
    }

    /// <summary>
    /// The unit is this station covers six of your twenty, because that is the sentence a Commander
    /// acts on.
    /// </summary>
    [Fact]
    public async Task TheAnswerNamesTheStationsAndWhatEachOneCovers()
    {
        var install = new MemoryInstall();

        var market = Market("Hutton Orbital", ("Aluminium", 300, 1000), ("Steel", 200, 1000));

        var (said, _, _) = await AskAsync(
            install,
            answer: new SourcingAnswer(
                new SourcingPlan(
                    [
                        new SourcingStop(
                            market,
                            [
                                new SourcingLot("Aluminium", "aluminium", 400, 300),
                                new SourcingLot("Steel", "steel", 300, 200),
                            ],
                            14.5),
                    ],
                    [],
                    new Dictionary<string, int>(StringComparer.Ordinal)),
                12,
                0,
                true));

        Assert.Contains("Hutton Orbital", said, StringComparison.Ordinal);
        Assert.Contains("covers 2", said, StringComparison.Ordinal);
        Assert.Contains("400 tonnes Aluminium", said, StringComparison.Ordinal);
        Assert.Contains("14.5 ly", said, StringComparison.Ordinal);
    }

    /// <summary>Nothing is dropped in silence.</summary>
    [Fact]
    public async Task WhatCouldNotBePricedAndWhatRanShortAreSaidSeparately()
    {
        var install = new MemoryInstall();

        var (said, _, _) = await AskAsync(
            install,
            answer: new SourcingAnswer(
                new SourcingPlan(
                    [],
                    ["Aluminium"],
                    new Dictionary<string, int>(StringComparer.Ordinal) { ["Steel"] = 120 }),
                12,
                3,
                true));

        Assert.Contains("Nothing in range prices: Aluminium", said, StringComparison.Ordinal);
        Assert.Contains("Stocked but not enough: Steel by 120 tonnes", said, StringComparison.Ordinal);

        // And markets left out for age are counted rather than swallowed.
        Assert.Contains("3 markets were left out", said, StringComparison.Ordinal);
    }

    private const string LargePadNote = "I only counted stations with a large pad, which your ship needs.";

    [Theory]
    [InlineData("anaconda", true)]
    [InlineData("python", false)]
    [InlineData("cobramkiii", false)]
    [InlineData("not_a_known_hull", false)]
    [InlineData(null, false)]
    public async Task OnlyAShipThatNeedsALargePadIsKeptToStationsWithOne(string? hull, bool largePadOnly)
    {
        var unpriced = new SourcingAnswer(
            new SourcingPlan([], ["Aluminium"], new Dictionary<string, int>(StringComparer.Ordinal)), 12, 0, true);

        var (said, trade, _) = await AskAsync(new MemoryInstall(), unpriced, hull);

        Assert.Equal(largePadOnly, trade.Last!.LargePadOnly);
        Assert.Equal(largePadOnly, said.Contains(LargePadNote, StringComparison.Ordinal));
    }

    [Fact]
    public async Task ThePadLimitIsNotMentionedWhenEverythingWasFound()
    {
        var covered = new SourcingAnswer(
            new SourcingPlan(
                [
                    new SourcingStop(
                        Market("Hutton Orbital", ("Aluminium", 300, 1000)),
                        [new SourcingLot("Aluminium", "aluminium", 400, 300)],
                        14.5),
                ],
                [],
                new Dictionary<string, int>(StringComparer.Ordinal)),
            12,
            0,
            true);

        var (said, _, _) = await AskAsync(new MemoryInstall(), covered, "anaconda");

        Assert.DoesNotContain(LargePadNote, said, StringComparison.Ordinal);
    }

    /// <summary>
    /// The search is asked for the depot's own outstanding figure and nothing else. The depot event is a
    /// snapshot rather than a delta, so what a site owes is never recomputed.
    /// </summary>
    [Fact]
    public async Task TheSearchIsAskedForWhatTheDepotSaysIsOutstanding()
    {
        var install = new MemoryInstall();

        var (said, trade, _) = await AskAsync(install);

        Assert.NotNull(trade.Last);
        Assert.Equal(400, trade.Last.Outstanding.Single(row => row.Name == "Aluminium").Tonnes);
        Assert.Equal(300, trade.Last.Outstanding.Single(row => row.Name == "Steel").Tonnes);

        Assert.Contains("400 tonnes left", said, StringComparison.Ordinal);
        Assert.Contains("300 tonnes left", said, StringComparison.Ordinal);
    }

    /// <summary>
    /// Posted on the way out, so the Checklist tab draws the answer the Commander was just given rather
    /// than running a second search that could disagree with it.
    /// </summary>
    [Fact]
    public async Task TheAnswerIsPostedForThePanel()
    {
        var install = new MemoryInstall();

        var (_, _, board) = await AskAsync(install);

        Assert.NotNull(board.Last);
        Assert.Equal("Ratraii", board.Last.Near);
        Assert.Contains("Ratraii", board.Last.Site, StringComparison.Ordinal);
    }

    /// <summary>And without the parameter, the tool answers exactly as it did before.</summary>
    [Fact]
    public async Task WithoutTheParameterNothingIsSearched()
    {
        var install = new MemoryInstall();

        var gameState = Store();
        var trade = new FakeTrade();

        var registry = CapabilityRegistry.Build(
            [ColonisationCapability.Create(
                () => gameState.Active,
                null,
                Settings(install),
                trade,
                null,
                () => new DateTimeOffset(2026, 8, 25, 12, 0, 0, TimeSpan.Zero))]);

        var result = await registry.InvokeAsync(
            "get_construction_needs", ToolArguments.FromJson("{}"), TestContext.Current.CancellationToken);

        Assert.Null(trade.Last);
        Assert.DoesNotContain("shopping", result.Content, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Aluminium", result.Content, StringComparison.Ordinal);
    }
}
