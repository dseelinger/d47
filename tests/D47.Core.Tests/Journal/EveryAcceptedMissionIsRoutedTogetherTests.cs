using System.Globalization;
using D47.Core.Callouts;
using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Conversation;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Storage;
using D47.Core.Tests.Knowledge;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Journal;

public class EveryAcceptedMissionIsRoutedTogetherTests
{
    private const string Login = """{"timestamp":"2026-12-01T09:00:00Z","event":"LoadGame","FID":"F1","Commander":"Fixture"}""";

    private const string DockedAtHome = """{"timestamp":"2026-12-01T09:02:00Z","event":"Location","StarSystem":"Home","StarPos":[0,0,0],"Docked":true,"StationName":"Home Port"}""";

    private const string InSpace = """{"timestamp":"2026-12-01T09:50:00Z","event":"Undocked","StationName":"Home Port"}""";

    private const string Later = "2026-12-03T10:00:00Z";

    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-12-01T10:00:00Z", CultureInfo.InvariantCulture);

    private static readonly Dictionary<string, double> Systems = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Home"] = 0, ["Alpha"] = 10, ["Beta"] = 20, ["Gamma"] = 30, ["Delta"] = 40, ["Left"] = -10, ["Omega"] = 90,
    };

    private sealed class FakeSystems(bool fails = false) : IStarSystemService
    {
        public Task<StarSystemProfile?> ProfileAsync(long systemAddress, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<SystemNameMatch>> MatchNamesAsync(string typed, CancellationToken cancellationToken) =>
            fails
                ? throw new GalaxyUnavailableException("No answer.")
                : Task.FromResult<IReadOnlyList<SystemNameMatch>>(
                    Systems.TryGetValue(typed, out var x) ? [new SystemNameMatch(typed, 1, new StarPosition(x, 0, 0))] : []);

        public Task<IReadOnlyList<SystemNameMatch>> PrefixNamesAsync(string typed, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<PowerplayNeighbourhood> PowerplayNearAsync(string system, double lightYears, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private sealed record Shelf(string Commodity, string Station, string System, int Price, int Supply, bool LargePad = true);

    private sealed class FakeTrade(params Shelf[] shelves) : StubTradePlanService
    {
        public bool Fails { get; init; }

        /// <summary>Run at each lookup, before it answers.</summary>
        public Action? OnSearch { get; init; }

        public List<CommoditySearch> Searches { get; } = [];

        public override Task<CommodityAnswer> FindCommodityAsync(CommoditySearch search, CancellationToken cancellationToken)
        {
            Searches.Add(search);
            OnSearch?.Invoke();

            return Fails
                ? throw new GalaxyUnavailableException("No answer.")
                : Task.FromResult(new CommodityAnswer(
                    [
                        .. shelves.Where(shelf => shelf.Commodity == search.Query.Commodity).Select(shelf => new CommodityOffer(
                            new MarketSnapshot { Station = shelf.Station, System = shelf.System, X = Systems[shelf.System], HasLargePad = shelf.LargePad },
                            shelf.Price,
                            shelf.Supply,
                            Math.Abs(Systems[shelf.System] - Systems[search.System]))),
                    ],
                    shelves.Length,
                    0,
                    true));
        }
    }

    private static string Loadout(string hull = "cobramkiii", string capacity = "\"CargoCapacity\":64,", string range = "\"MaxJumpRange\":10.0,") =>
        $$"""{"timestamp":"2026-12-01T09:01:00Z","event":"Loadout","Ship":"{{hull}}","ShipID":1,{{capacity}}{{range}}"Modules":[]}""";

    private static string Accept(int id, string name, string title, string? system, string expiry, string more = "", string? station = null) =>
        $$"""{"timestamp":"2026-12-01T09:30:00Z","event":"MissionAccepted","Faction":"F","Name":"{{name}}","LocalisedName":"{{title}}",{{(system is null ? "" : $"\"DestinationSystem\":\"{system}\",")}}{{(station is null ? "" : $"\"DestinationStation\":\"{station}\",")}}{{more}}"Expiry":"{{expiry}}","MissionID":{{id}}}""";

    private static string Courier(int id, string system, string expiry = Later) =>
        Accept(id, "Mission_Courier", $"Courier {id}", system, expiry, station: $"{system} Port");

    private static string Collect(int id, string commodity, int count, string system, string expiry = Later) =>
        Accept(id, "Mission_Collect", $"Need {commodity}", system, expiry, Goods(commodity, count), $"{system} Port");

    private static string Delivery(int id, string commodity, int count, string system) =>
        Accept(id, "Mission_Delivery", $"Deliver {commodity}", system, Later, Goods(commodity, count), $"{system} Port");

    private static string Goods(string commodity, int count) =>
        $"\"Commodity\":\"${commodity}_Name;\",\"Commodity_Localised\":\"{commodity}\",\"Count\":{count},";

    private static string Massacre(int id, string system) => Accept(id, "Mission_Massacre", $"Massacre {system} Pirates", system, Later);

    private static string Depot(int id, string update, int collected, int delivered, int total) =>
        $$"""{"timestamp":"2026-12-01T09:40:00Z","event":"CargoDepot","MissionID":{{id}},"UpdateType":"{{update}}","ItemsCollected":{{collected}},"ItemsDelivered":{{delivered}},"TotalItemsToDeliver":{{total}}}""";

    private static CommanderGameState State(params string[] lines) => StateIn(Loadout(), [DockedAtHome, .. lines, InSpace]);

    private static CommanderGameState StateIn(string loadout, params string[] lines)
    {
        var state = JournalScript.State([Login, loadout, .. lines]);
        state.Hold = Holding();

        return state;
    }

    private static CargoHold Holding(params (string Symbol, int Tonnes)[] items) => new()
    {
        Vessel = "Ship",
        Items = [.. items.Select(item => new CargoItem(item.Symbol, item.Tonnes))],
        Count = items.Sum(item => item.Tonnes),
        ReadAt = Now,
    };

    private static async Task<string> AskAsync(
        CommanderGameState? state,
        ITradePlanService? trade = null,
        bool systemsFail = false,
        MissionStopOffer? offer = null,
        MissionRouteBook? routes = null)
    {
        var registry = CapabilityRegistry.Build(
            [MissionsCapability.Create(() => state, () => Now, trade ?? new FakeTrade(), starSystems: new FakeSystems(systemsFail), missionStop: offer, missionRoutes: routes)]);

        var result = await registry.InvokeAsync(
            MissionsCapability.Tool,
            ToolArguments.FromJson("""{"route":true}"""),
            TestContext.Current.CancellationToken);

        Assert.False(result.IsError, result.Content);
        return result.Content.ReplaceLineEndings("\n");
    }

    [Fact]
    public async Task ACourierACollectAndAMassacreAreOneRoute()
    {
        var offer = new MissionStopOffer();

        var said = await AskAsync(
            State(Courier(1, "Alpha"), Collect(2, "Tea", 10, "Gamma"), Massacre(3, "Delta")),
            new FakeTrade(new Shelf("Tea", "Trade Dock", "Beta", 1500, 500)),
            offer: offer);

        Assert.Equal(
            """
            You have three missions, 5 stops, 80.0 ly. In flying order:
              1. Hand in at Alpha Port (Alpha), 10.0 ly: Courier 1.
              2. Buy at Trade Dock (Beta), 10.0 ly: 10 tonnes Tea at 1,500 cr.
              3. Hand in at Gamma Port (Gamma), 10.0 ly: 10 tonnes Tea.
              4. Go to Delta, 10.0 ly: Massacre Delta Pirates.
              5. Hand in at Home Port (Home), 40.0 ly: Massacre Delta Pirates.
            The time I allow is 5 minutes a jump, and leaves out the work itself for: Massacre Delta Pirates.
            Say 'plot the first mission stop' to set it in the galaxy map.
            """.ReplaceLineEndings("\n"),
            said);
        Assert.Equal("Alpha", offer.System);
    }

    [Fact]
    public async Task AMissionThatExpiresSoonestIsHandedInFirst()
    {
        // The same distance the other way, with time for one jump.
        var said = await AskAsync(State(Courier(1, "Alpha"), Courier(2, "Left", "2026-12-01T10:07:00Z")));

        Assert.Contains("1. Hand in at Left Port (Left)", said);
        Assert.DoesNotContain("late", said);
    }

    [Fact]
    public async Task AMissionExpectedLateIsStillRoutedAndNamed()
    {
        var said = await AskAsync(State(Courier(1, "Omega", "2026-12-01T10:20:00Z"), Courier(2, "Alpha")));

        Assert.Contains("Hand in at Omega Port (Omega)", said);
        Assert.Contains("Expected late, at 5 minutes a jump: Courier 1.", said);
    }

    [Fact]
    public async Task CargoThatFitsTogetherIsBoughtBeforeEitherMissionIsHandedIn()
    {
        var said = await AskAsync(
            State(Collect(1, "Tea", 30, "Gamma"), Collect(2, "Fish", 30, "Delta")),
            new FakeTrade(new Shelf("Tea", "Tea Shop", "Alpha", 10, 500), new Shelf("Fish", "Fish Shop", "Beta", 20, 500)));

        Assert.Contains("1. Buy at Tea Shop (Alpha), 10.0 ly: 30 tonnes Tea at 10 cr.", said);
        Assert.Contains("2. Buy at Fish Shop (Beta), 10.0 ly: 30 tonnes Fish at 20 cr.", said);
        Assert.Contains("3. Hand in at Gamma Port (Gamma)", said);
    }

    [Fact]
    public async Task CargoOverTheFreeHoldIsSplitAcrossTrips()
    {
        var said = await AskAsync(
            State(Collect(1, "Tea", 48, "Beta"), Collect(2, "Fish", 40, "Beta")),
            new FakeTrade(new Shelf("Tea", "Trade Dock", "Alpha", 1500, 500), new Shelf("Fish", "Trade Dock", "Alpha", 450, 500)));

        Assert.Contains("1. Buy at Trade Dock (Alpha), 10.0 ly: 48 tonnes Tea at 1,500 cr, 16 tonnes Fish at 450 cr.", said);
        Assert.Contains("2. Hand in at Beta Port (Beta), 10.0 ly: 48 tonnes Tea, 16 of 40 tonnes Fish.", said);
        Assert.Contains("3. Buy at Trade Dock (Alpha), 10.0 ly: 24 tonnes Fish at 450 cr.", said);
        Assert.Contains("4. Hand in at Beta Port (Beta), 10.0 ly: 24 tonnes Fish.", said);
    }

    [Fact]
    public async Task LimpetsTakeHoldSpaceAndCargoAboardIsUsedFirst()
    {
        var state = State(Collect(1, "Tea", 40, "Beta"));
        state.Hold = Holding(("drones", 34), ("tea", 20));

        var said = await AskAsync(state, new FakeTrade(new Shelf("Tea", "Trade Dock", "Alpha", 10, 500)));

        // Ten tonnes of space are left for the twenty still to buy.
        Assert.Contains("1. Buy at Trade Dock (Alpha), 10.0 ly: 10 tonnes Tea at 10 cr.", said);
        Assert.Contains("2. Hand in at Beta Port (Beta), 10.0 ly: 30 of 40 tonnes Tea.", said);
        Assert.Contains("4. Hand in at Beta Port (Beta), 10.0 ly: 10 tonnes Tea.", said);
    }

    [Fact]
    public async Task OnlyWhatIsStillOwedIsBought()
    {
        var said = await AskAsync(
            State(Collect(1, "Tea", 50, "Beta"), Depot(1, "Deliver", 0, 38, 50)),
            new FakeTrade(new Shelf("Tea", "Trade Dock", "Alpha", 10, 500)));

        Assert.Contains("12 tonnes Tea at 10 cr.", said);
        Assert.Contains("Hand in at Beta Port (Beta), 10.0 ly: 12 tonnes Tea.", said);
    }

    [Fact]
    public async Task ADearerSellerOnTheWayBeatsACheaperOneThatIsNot()
    {
        var said = await AskAsync(
            State(Collect(1, "Tea", 10, "Beta")),
            new FakeTrade(new Shelf("Tea", "Cheap", "Left", 1, 500), new Shelf("Tea", "Dear", "Alpha", 9_000, 500)));

        Assert.Contains("1. Buy at Dear (Alpha)", said);
        Assert.DoesNotContain("Cheap", said);
    }

    [Theory]
    [InlineData("anaconda", "Roomy")]
    [InlineData("cobramkiii", "Small")]
    public async Task ALargeShipBuysOnlyWhereThereIsALargePad(string hull, string seller)
    {
        var trade = new FakeTrade(new Shelf("Tea", "Small", "Alpha", 1, 500, LargePad: false), new Shelf("Tea", "Roomy", "Left", 9, 500));
        var said = await AskAsync(StateIn(Loadout(hull), DockedAtHome, Collect(1, "Tea", 10, "Beta"), InSpace), trade);

        Assert.Contains($"Buy at {seller}", said);
        Assert.All(trade.Searches, search => Assert.Equal(hull == "anaconda", search.Query.LargePadOnly));
    }

    [Fact]
    public async Task ADeliveryNotAboardIsLoadedWhereItWasIssued()
    {
        var state = JournalScript.State(Login, Loadout(), DockedAtHome, Delivery(1, "Tea", 20, "Beta"), """{"timestamp":"2026-12-01T09:45:00Z","event":"FSDJump","StarSystem":"Alpha","SystemAddress":2,"StarPos":[10,0,0]}""");
        state.Hold = Holding();

        var said = await AskAsync(state);

        Assert.Contains("1. Load at Home Port (Home), 10.0 ly: 20 tonnes Tea.", said);
        Assert.Contains("2. Hand in at Beta Port (Beta), 20.0 ly: 20 tonnes Tea.", said);
    }

    [Fact]
    public async Task ADeliveryAboardGoesStraightToItsHandIn()
    {
        var state = State(Delivery(1, "Tea", 20, "Beta"), Collect(2, "Tea", 20, "Gamma"), Depot(1, "Collect", 20, 0, 20));
        state.Hold = Holding(("tea", 20));

        var said = await AskAsync(state, new FakeTrade(new Shelf("Tea", "Trade Dock", "Alpha", 10, 500)));

        Assert.DoesNotContain("Load at", said);
        Assert.Contains("Hand in at Beta Port (Beta), 10.0 ly: 20 tonnes Tea.", said);

        // The delivery's tea does not fill the collect mission.
        Assert.Contains("20 tonnes Tea at 10 cr", said);
    }

    [Fact]
    public async Task ARedirectedMissionHasOnlyItsNewDestination()
    {
        var said = await AskAsync(State(
            Massacre(1, "Delta"),
            """{"timestamp":"2026-12-01T09:45:00Z","event":"MissionRedirected","MissionID":1,"Name":"Mission_Massacre","NewDestinationStation":"Alpha Port","NewDestinationSystem":"Alpha","OldDestinationStation":"","OldDestinationSystem":"Delta"}"""));

        Assert.Contains("You have one mission, 1 stop, 10.0 ly.", said);
        Assert.Contains("1. Hand in at Alpha Port (Alpha), 10.0 ly: Massacre Delta Pirates.", said);
        Assert.DoesNotContain("work itself", said);
    }

    [Fact]
    public async Task CargoNobodySellsIsNamedAndTheRestIsRouted()
    {
        var said = await AskAsync(
            State(Collect(1, "Tea", 10, "Beta"), Collect(2, "Fish", 30, "Gamma"), Courier(3, "Alpha")),
            new FakeTrade(new Shelf("Fish", "Fish Shop", "Alpha", 20, 12)));

        Assert.Contains("No market in range sells: 10 tonnes Tea for Need Tea.", said);
        Assert.Contains("The markets in range do not have enough, and are short by: 18 tonnes Fish for Need Fish.", said);
        Assert.Contains("12 of 30 tonnes Fish", said);
        Assert.Contains("Courier 3", said);
        Assert.DoesNotContain("large pad", said);
    }

    [Fact]
    public async Task WithNoFreeHoldTheAnswerSaysSoAndRoutesTheRest()
    {
        var state = State(Collect(1, "Tea", 10, "Beta"), Delivery(2, "Gold", 5, "Gamma"), Courier(3, "Alpha"));
        state.Hold = Holding(("drones", 64));
        var trade = new FakeTrade(new Shelf("Tea", "Trade Dock", "Alpha", 10, 500));

        var said = await AskAsync(state, trade);

        Assert.Contains("You have three missions, 1 stop, 10.0 ly.", said);
        Assert.Contains("You have no free hold space, so I left out the cargo you still have to buy or load: 10 tonnes Tea for Need Tea, 5 tonnes Gold for Deliver Gold.", said);
        Assert.Empty(trade.Searches);
    }

    [Fact]
    public async Task AnUnknownHoldIsSaid()
    {
        var trade = new FakeTrade(new Shelf("Tea", "Trade Dock", "Alpha", 10, 500));
        var noCapacity = StateIn(Loadout(capacity: ""), DockedAtHome, Collect(1, "Tea", 400, "Beta"), InSpace);
        var unread = State(Collect(1, "Tea", 400, "Beta"));
        unread.Hold = CargoHold.Empty;

        Assert.Contains("I don't know your ship's cargo capacity", await AskAsync(noCapacity, trade));
        Assert.Contains("I have not read your cargo hold yet", await AskAsync(unread, trade));
        Assert.Contains("400 tonnes Tea at 10 cr", await AskAsync(unread, trade));
    }

    [Fact]
    public async Task MissionsWithNowhereToGoAreNamedAsLeftOut()
    {
        var said = await AskAsync(State(
            """{"timestamp":"2026-12-01T09:20:00Z","event":"Missions","Active":[{"MissionID":9,"Name":"Mission_Assassinate","PassengerMission":false,"Expires":90000}],"Failed":[],"Complete":[]}""",
            Accept(1, "Mission_AltruismCredits", "Donate", null, Later),
            Courier(2, "Alpha"),
            Courier(3, "Beta", "2026-12-01T09:59:00Z")));

        Assert.Contains("1 stop", said);
        Assert.Contains("the journal has not shown the mission being accepted: Mission_Assassinate.", said);
        Assert.Contains("the journal has not shown a destination: Donate.", said);
        Assert.Contains("they have expired: Courier 3.", said);
    }

    [Fact]
    public async Task WhenTheMarketsCannotBeLookedUpTheOtherMissionsAreStillRouted()
    {
        var said = await AskAsync(State(Collect(1, "Tea", 10, "Beta"), Courier(2, "Alpha")), new FakeTrade { Fails = true });

        Assert.Contains("1. Hand in at Alpha Port (Alpha), 10.0 ly: Courier 2.", said);
        Assert.Contains("I could not look the markets up, so these purchases are missing: 10 tonnes Tea for Need Tea.", said);
    }

    [Fact]
    public async Task WhenPositionsCannotBeLookedUpTheStopsAreListedByExpiry()
    {
        var said = await AskAsync(
            State(Courier(1, "Alpha"), Collect(2, "Tea", 10, "Gamma", "2026-12-01T12:00:00Z")),
            new FakeTrade(new Shelf("Tea", "Trade Dock", "Beta", 10, 500)),
            systemsFail: true);

        Assert.Contains("You have two missions, 3 stops. Distances are not available, so the stops are listed by expiry:", said);
        Assert.Contains("1. Buy at Trade Dock (Beta): 10 tonnes Tea at 10 cr.", said);
        Assert.Contains("2. Hand in at Gamma Port (Gamma): 10 tonnes Tea.", said);
        Assert.Contains("3. Hand in at Alpha Port (Alpha): Courier 1.", said);
        Assert.DoesNotContain(" ly", said);
    }

    [Fact]
    public async Task WithoutAJumpRangeTheAnswerSaysExpiryIsNotAllowedFor()
    {
        var said = await AskAsync(StateIn(Loadout(range: ""), DockedAtHome, Courier(1, "Alpha"), InSpace));

        Assert.Contains("I don't know your ship's jump range, so the order does not allow for expiry.", said);
    }

    [Fact]
    public async Task AboveEightStopsTheAnswerSaysAShorterOrderMayExist()
    {
        string[] systems = ["Alpha", "Beta", "Gamma", "Delta", "Left", "Omega"];
        var missions = systems.SelectMany((system, n) => new[]
        {
            Courier((n * 2) + 1, system),
            Accept((n * 2) + 2, "Mission_Courier", $"Courier {(n * 2) + 2}", system, Later, station: $"{system} Hub"),
        });

        var said = await AskAsync(State([.. missions]));

        Assert.Contains("12 stops", said);
        Assert.Contains("With more than 8 stops I do not compare every order, so a shorter one may exist.", said);
    }

    [Fact]
    public async Task WithNoMissionsTheAnswerSaysSoAndWithdrawsTheOffer()
    {
        var offer = new MissionStopOffer();
        offer.Open("Alpha");

        Assert.Equal("There are no missions on your board.", await AskAsync(State(), offer: offer));
        Assert.Null(offer.System);
    }

    private static MissionRouteBook Routes() => new("mission-route.json", new MemoryFileSystem(), NullLogger<MissionRouteBook>.Instance, () => "F1");

    [Fact]
    public async Task TheRouteIsKeptForTheCommanderWithWhatItCouldNotAllowFor()
    {
        var routes = Routes();

        await AskAsync(State(Courier(1, "Alpha"), Collect(2, "Tea", 10, "Beta")), new FakeTrade { Fails = true }, systemsFail: true, routes: routes);

        var plan = routes.For("F1")!.Plan;
        Assert.Equal((Now, "Home", false), (plan.WorkedOutAt, plan.From, plan.Measured));
        Assert.Equal(64, plan.FreeHold);
        Assert.Equal("Alpha", Assert.Single(plan.Stops).System);
        Assert.Equal(MissionGap.MarketsUnavailable, Assert.Single(plan.LeftOut).Reason);
        Assert.Equal(10, Assert.Single(plan.Short).Tonnes);
    }

    [Fact]
    public async Task AskingAgainReplacesTheKeptRouteAndAnAnswerWithNoStopsDoesNot()
    {
        var routes = Routes();

        await AskAsync(State(Courier(1, "Alpha")), routes: routes);
        await AskAsync(State(Courier(2, "Beta")), routes: routes);
        Assert.Equal("Beta", Assert.Single(routes.For()!.Plan.Stops).System);

        var kept = routes.For();
        await AskAsync(State(), routes: routes);
        await AskAsync(State(Collect(3, "Tea", 10, "Gamma")), routes: routes);
        Assert.Same(kept, routes.For());
    }

    [Fact]
    public async Task AKeptRouteNamesItsPageAndAnAnswerWithNoStopsDoesNot()
    {
        var token = TestContext.Current.CancellationToken;
        var routed = await MissionRouting.AnswerAsync(State(Courier(1, "Alpha")), Now, null, new FakeSystems(), null, Routes(), token);
        var unrouted = await MissionRouting.AnswerAsync(State(Collect(2, "Tea", 10, "Gamma")), Now, new FakeTrade(), new FakeSystems(), null, Routes(), token);

        Assert.Equal(PageRef.MissionRoute, routed.Page);
        Assert.Null(unrouted.Page);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AnAnswerThatFailsOrIsCancelledLeavesTheKeptRouteAsItWas(bool cancelled)
    {
        var routes = Routes();
        await AskAsync(State(Courier(1, "Alpha")), routes: routes);
        var kept = routes.For();

        using var turn = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var trade = new FakeTrade(new Shelf("Tea", "Trade Dock", "Beta", 10, 500))
        {
            OnSearch = () =>
            {
                if (!cancelled)
                {
                    throw new InvalidOperationException("No answer.");
                }

                turn.Cancel();
            },
        };

        var failure = await Record.ExceptionAsync(() => MissionRouting.AnswerAsync(
            State(Collect(2, "Tea", 10, "Gamma")), Now, trade, new FakeSystems(), null, routes, turn.Token));

        Assert.Equal(cancelled, failure is OperationCanceledException);
        Assert.NotNull(failure);
        Assert.Same(kept, routes.For());
    }

    [Fact]
    public async Task TheJournalTickMovesTheKeptRoute()
    {
        var fixture = new JournalTickFixture();
        fixture.Write(Login, DockedAtHome);
        fixture.Tick.Fold(fixture.Next());
        await AskAsync(State(Courier(1, "Alpha")), routes: fixture.MissionRoutes);

        fixture.Write("""{"timestamp":"2026-12-01T10:30:00Z","event":"MissionCompleted","Name":"Mission_Courier","MissionID":1}""");
        fixture.Tick.Fold(fixture.Next());

        Assert.True(Assert.Single(fixture.MissionRoutes.For()!.Plan.Stops).IsDone);
    }

    [Theory]
    [InlineData("optimum route for missions", "route")]
    [InlineData("optimum route for my missions", "route")]
    [InlineData("best route for my missions", "route")]
    [InlineData("route my missions", "route")]
    [InlineData("route my passenger missions", "passenger_route")]
    [InlineData("best route for my passenger missions", "passenger_route")]
    [InlineData("where do I source my missions", "where_to_buy")]
    public void EachPhraseReachesItsOwnAnswerWithNoModel(string phrase, string flag)
    {
        var match = new KeywordRouter(TestSurface.For(new MemoryInstall()).Registry).MatchToolCommand(phrase);

        Assert.Equal(MissionsCapability.Tool, match?.ToolName);
        Assert.Equal([flag], new[] { "route", "passenger_route", "where_to_buy" }.Where(name => match!.Arguments.TryGetBoolean(name, out var set) && set));
    }

    [Fact]
    public void TheOfferedPhrasesPlotTheStopUntilTheGamePlotsARoute()
    {
        var offer = new MissionStopOffer();
        var router = new KeywordRouter(TestSurface.For(new MemoryInstall()).Registry, offer.Phrases);

        offer.Open("Alpha");

        foreach (var phrase in MissionStopOffer.EveryPhrase)
        {
            var match = router.MatchToolCommand(phrase);

            Assert.Equal("plot_course", match?.ToolName);
            Assert.True(match!.Arguments.TryGetString("system", out var system));
            Assert.Equal("Alpha", system);
        }

        _ = new RouteCallout { MissionStop = offer }
            .Examine(new CalloutContext(Now, false, null, GameStatus.Unknown, NavRoute.None, [JournalScript.EventOf("NavRoute", Now)]))
            .ToList();

        Assert.Empty(offer.Phrases());
    }
}
