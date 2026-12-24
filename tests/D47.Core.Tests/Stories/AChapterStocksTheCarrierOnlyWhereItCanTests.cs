using D47.Core.Adventures;
using D47.Core.Goals;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Stories;
using D47.Core.Tests.Adventures;
using D47.Core.Tests.Knowledge;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using static D47.Core.Tests.Stories.StoryFixtures;

namespace D47.Core.Tests.Stories;

/// <summary>The objective that stocks the fleet carrier is drawn only with the setting on, a carrier that can reach the engineer, and goods in reach.</summary>
public sealed class AChapterStocksTheCarrierOnlyWhereItCanTests
{
    private const string Laser = """{"Slot":"SmallHardpoint1","Item":"hpt_mininglaser_fixed_small","On":true}""";

    private const string Refinery = """{"Slot":"Slot01_Size2","Item":"int_refinery_size2_class1","On":true}""";

    private static readonly IReadOnlyList<StockGood> Brandy = [CarrierStock.For("lavianbrandy")!];

    /// <summary>A Commander in Lave with a carrier in <paramref name="parked"/>, or in no known system.</summary>
    private static CommanderGameState InLave(string? parked = "Lave", bool owned = true, bool decommissioning = false, int cargo = 16, string here = "75.75,48.75,70.75")
    {
        var game = Loaded(1_000_000, "python", modules: $"{Laser},{Refinery}", cargo: cargo);
        var at = AdventureFixtures.Stamp(Now);

        game.Apply(AdventureFixtures.Event($$"""{ "timestamp":"{{at}}", "event":"Location", "StarSystem":"Lave", "StarPos":[{{here}}], "SystemAddress":633742594786, "Docked":false }"""));

        if (owned)
        {
            game.Apply(AdventureFixtures.Event($$"""{ "timestamp":"{{at}}", "event":"CarrierStats", "CarrierID":1, "CarrierType":"FleetCarrier", "Callsign":"X9X-9XX", "Name":"TEST", "PendingDecommission":{{(decommissioning ? "true" : "false")}} }"""));
        }

        if (parked is not null)
        {
            game.Apply(AdventureFixtures.Event($$"""{ "timestamp":"{{at}}", "event":"CarrierLocation", "CarrierID":1, "CarrierType":"FleetCarrier", "StarSystem":"{{parked}}", "SystemAddress":9 }"""));
        }

        return game;
    }

    private static async Task<IReadOnlyList<string>> InReach(CommanderGameState game, Galaxy? galaxy) =>
        [.. (await DrawGates.StockInReachAsync(galaxy, game, NullLogger.Instance, TestContext.Current.CancellationToken)).Select(good => good.Symbol)];

    [Fact]
    public async Task EveryGoodIsInReachFromTheBubbleWithACarrierThere()
    {
        Assert.Equal(CarrierStock.Goods.Select(good => good.Symbol), await InReach(InLave(here: "0,0,-50"), new Galaxy()));
        Assert.Equal(CarrierStock.Goods.Select(good => good.Symbol), await InReach(InLave("Elsewhere", here: "0,0,-50"), new Galaxy { CarrierAt = new StarPosition(0, 0, 0) }));
    }

    [Fact]
    public async Task NoGoodIsInReachWithoutACarrierThatCanJumpToTheEngineer()
    {
        Assert.Empty(await InReach(InLave(owned: false, parked: null), new Galaxy()));
        Assert.Empty(await InReach(InLave(parked: null), new Galaxy()));
        Assert.Empty(await InReach(InLave(decommissioning: true), new Galaxy()));
        Assert.Empty(await InReach(InLave("Elsewhere"), new Galaxy { CarrierAt = new StarPosition(5000, 0, 0) }));
        Assert.Empty(await InReach(InLave("Elsewhere"), new Galaxy()));
        Assert.Empty(await InReach(InLave("Elsewhere"), new Galaxy { Fails = true }));
        Assert.Empty(await InReach(InLave(), null));
    }

    [Fact]
    public async Task AGoodWhoseSourceIsBeyondTheChaptersReachIsLeftOut()
    {
        Assert.DoesNotContain("painite", await InReach(InLave(), new Galaxy { Rings = false }));

        // The carrier is in the bubble and the Commander is far from it: no rare good's station is near.
        var away = await InReach(InLave("Elsewhere", here: "3000,0,0"), new Galaxy { CarrierAt = new StarPosition(0, 0, 0) });

        Assert.Equal(["painite"], away);
    }

    private static IReadOnlyList<DrawnActivity> Draw(uint seed, IReadOnlyList<StockGood>? stock, bool kit = true, int cargo = 16, IReadOnlyList<string>? refused = null, bool srv = true) =>
        ChapterDraw.Draw(
            CareerWeights.From(null, CareerStatistics.Empty),
            RankState.Empty,
            new ShipLoadout
            {
                Type = "python",
                CargoCapacity = cargo,
                Modules =
                [
                    .. kit ? [new ShipModule("Slot", "hpt_mininglaser_fixed_small", true, 100, 1), new ShipModule("Slot", "int_refinery_size1_class1", true, 100, 1)] : Array.Empty<ShipModule>(),
                    .. srv ? [new ShipModule("Slot", "int_buggybay_size2_class1", true, 100, 1)] : Array.Empty<ShipModule>(),
                ],
            },
            odyssey: true, [], refused, false, CareerStatistics.Empty, 0, seed, stock: stock);

    private static List<DrawnActivity> Stocked(IReadOnlyList<StockGood>? stock, bool kit = true, int cargo = 16, IReadOnlyList<string>? refused = null, bool srv = true) =>
        [.. Enumerable.Range(0, 1500).SelectMany(seed => Draw((uint)seed, stock, kit, cargo, refused, srv)).Where(slot => slot.Kind == TriggerKind.CarrierSell)];

    [Fact]
    public void WithNoGoodsTheDrawIsTheSameForTheSameSeed()
    {
        for (uint seed = 0; seed < 300; seed++)
        {
            Assert.Equal(Draw(seed, null), Draw(seed, []));
        }

        Assert.Empty(Stocked(null));
    }

    [Fact]
    public void AStockActivityNamesAGoodTheFleetCanGetAndNoMoreThanTheShipCarries()
    {
        var drawn = Stocked(CarrierStock.Goods);

        Assert.Equal(CarrierStock.Goods.Select(good => good.Symbol).Order(), drawn.Select(slot => slot.Commodity!).Distinct().Order());
        Assert.All(drawn.Where(slot => slot.Commodity != "metaalloys"), slot => Assert.InRange(slot.Count, 10, 16));
        Assert.All(Stocked(CarrierStock.Goods, cargo: 200).Where(slot => slot.Commodity != "metaalloys"), slot => Assert.InRange(slot.Count, 10, 20));
        Assert.All(Stocked(CarrierStock.Goods, cargo: 4), slot => Assert.Equal(4, slot.Count));

        Assert.DoesNotContain(Stocked(CarrierStock.Goods, kit: false), slot => slot.Commodity == "painite");
        Assert.DoesNotContain(Stocked(CarrierStock.Goods, refused: ["mine"]), slot => slot.Commodity == "painite");
        Assert.Empty(Stocked(CarrierStock.Goods, cargo: 0));
        Assert.Empty(Stocked(CarrierStock.Goods, refused: ["carriersell"]));
    }

    [Fact]
    public void MetaAlloysAreFourTonsAndNeedAnSrvBayAndCargoSpaceOnOneShip()
    {
        IReadOnlyList<StockGood> alloys = [CarrierStock.For("metaalloys")!];

        Assert.All(Stocked(alloys, cargo: 200), slot => Assert.Equal(("metaalloys", 4), (slot.Commodity, slot.Count)));
        Assert.All(Stocked(alloys, cargo: 2), slot => Assert.Equal(2, slot.Count));
        Assert.NotEmpty(Stocked(alloys, kit: false));
        Assert.Empty(Stocked(alloys, srv: false));
        Assert.Empty(Stocked(alloys, cargo: 0));
        Assert.Empty(Stocked(alloys, refused: ["srv"]));
        Assert.Empty(CarrierStock.Drawable(alloys, [ActivityGate.BuggyBay, ActivityGate.Cargo], null));
        Assert.Single(CarrierStock.Drawable(alloys, [ActivityGate.None, ActivityGate.BuggyBay | ActivityGate.Cargo], null));
    }

    [Fact]
    public async Task TheReachOfMetaAlloysIsMeasuredToTheForestsSystem()
    {
        // The carrier is in the bubble; the Commander is near the forest and far from every station, then the other way about.
        var galaxy = new Galaxy { CarrierAt = new StarPosition(0, 0, 0), Rings = false };

        Assert.Equal(["metaalloys"], await InReach(InLave("Elsewhere", here: "-83,-82,-500"), galaxy));
        Assert.DoesNotContain("metaalloys", await InReach(InLave("Elsewhere", here: "75,48,200"), galaxy));
        Assert.DoesNotContain("metaalloys", await InReach(InLave("Elsewhere", here: "-83,-82,-244"), new Galaxy { CarrierAt = new StarPosition(5000, 0, 0) }));
    }

    [Fact]
    public void ThePlannerSendsTheCommanderToTheForestFirst()
    {
        var slot = new DrawnActivity(TriggerKind.CarrierSell, null, 4) { Commodity = "metaalloys" };
        var inputs = PlannerWorld.Inputs(PlannerWorld.Bounty, slot) with { Position = new StarPosition(-83, -82, -240) };
        var places = new ChapterPlaces
        {
            Systems =
            [
                new ChapterSystem("Fixture Alpha", 2, new StarPosition(-80, -82, -240)),
                new ChapterSystem("Fixture Beta", 3, new StarPosition(-83, -78, -240)),
                new ChapterSystem("Fixture Gamma", 4, new StarPosition(-83, -82, -230)),
            ],
        };
        var result = ChapterPlanner.Plan(inputs, places, 7);
        var plan = result.Plan ?? throw new InvalidOperationException(result.Refusal?.Text);

        Assert.Equal(CarrierStock.Steps(CarrierStock.For("metaalloys")!, 4, null), plan.Objectives[0].Steps);
        Assert.DoesNotContain(
            ChapterPlanner.Plan(inputs with { Position = new StarPosition(100, 48, 70) }, NearLave(), 7).Plan?.Objectives.SelectMany(objective => objective.Steps) ?? [],
            CarrierStock.IsStep);
    }

    [Fact]
    public void ItEarnsNoTradeRank() =>
        Assert.False(GoalClimb.Earns("Trade", ChapterActivities.All.Single(ChapterActivities.StocksCarrier)));

    [Fact]
    public void ThePlannerPutsTheFourStepsInOneObjectiveBeforeTheOtherActivities()
    {
        var slot = new DrawnActivity(TriggerKind.CarrierSell, null, 12) { Commodity = "lavianbrandy" };
        var inputs = PlannerWorld.Inputs(PlannerWorld.Bounty, slot) with { Position = new StarPosition(100, 48, 70) };

        for (uint seed = 0; seed < 40; seed++)
        {
            var result = ChapterPlanner.Plan(inputs, NearLave(), seed);
            var plan = result.Plan ?? throw new InvalidOperationException(result.Refusal?.Text);

            Assert.Equal([TriggerKind.Dock, TriggerKind.CarrierLoad, TriggerKind.CarrierPark, TriggerKind.CarrierSell], plan.Objectives[0].Steps.Select(step => step.Kind));
            Assert.Equal(12, plan.Objectives[0].Steps[1].Count);
            Assert.All(plan.Objectives.Skip(1).SelectMany(objective => objective.Steps), step => Assert.False(CarrierStock.IsStep(step)));
        }
    }

    [Fact]
    public void AStationThatIsClosedOrOutOfReachGivesWayToAStop()
    {
        var slot = new DrawnActivity(TriggerKind.CarrierSell, null, 12) { Commodity = "lavianbrandy" };
        var near = PlannerWorld.Inputs(PlannerWorld.Bounty, slot) with { Position = new StarPosition(100, 48, 70) };

        foreach (var inputs in new[] { near with { ClosedMarketId = Brandy[0].Rare!.MarketId }, near with { Reach = 5 } })
        {
            var result = ChapterPlanner.Plan(inputs, NearLave(), 7);

            Assert.DoesNotContain(result.Plan?.Objectives.SelectMany(objective => objective.Steps) ?? [], CarrierStock.IsStep);
        }
    }

    private static ChapterPlaces NearLave() => new()
    {
        Systems =
        [
            new ChapterSystem("Fixture Alpha", 2, new StarPosition(90, 48, 70)),
            new ChapterSystem("Fixture Beta", 3, new StarPosition(101, 48, 70)),
            new ChapterSystem("Fixture Gamma", 4, new StarPosition(80, 48, 70)),
        ],
    };

    private const string ChapterKey = "the-hard-way";

    /// <summary>A chapter of a bounty, then the objective that stocks the carrier, then an arrival, begun with the Commander in Lave.</summary>
    private static StoryFixtures Begun(bool setting, params JournalEvent[] flown)
    {
        var fixtures = StoryFixtures.ScriptedWith();
        var steps = CarrierStock.Steps(Brandy[0], 12, null);
        var game = InLave();

        fixtures.Galaxy.Positioned = true;
        fixtures.Director.Game = () => game;
        fixtures.Director.Galaxy = () => new Galaxy();
        fixtures.Director.StockCarrier = () => setting;
        fixtures.Director.Clock = () => Now.AddHours(1);
        fixtures.Answers = ask => new AdventureOutcome(ask.Rewrite!.Chapter, "ok", null, []);
        fixtures.SaveRunning(["chapter-one", ChapterKey], 2);

        Assert.Null(fixtures.Book.Write("F1", GeneratedChapter(
            ChapterKey, "The Hard Way", Id, DebtSpine,
            AdventureFixtures.Beat("First Blood", "setup", new AdventureTrigger { Kind = TriggerKind.Bounty, Count = 1 }, "One."),
            AdventureFixtures.Beat("The Carrier", "turn", steps[0], "Two.") with { Steps = [.. steps.Select(step => new BeatStep { Trigger = step, Reason = "They need it." })] },
            AdventureFixtures.Beat("Home", "resolution", new AdventureTrigger { Kind = TriggerKind.Arrive, SystemAddress = 5, System = "Tavell's Reach" }, "End."))));
        Assert.Null(fixtures.Book.Begin("F1", ChapterKey, Now));

        foreach (var journalEvent in flown)
        {
            fixtures.Book.Observe(journalEvent, "F1");
        }

        return fixtures;
    }

    private static JournalEvent BountyAt(int minute) =>
        AdventureFixtures.Event($$"""{ "timestamp":"{{AdventureFixtures.Stamp(Now.AddMinutes(minute))}}", "event":"Bounty", "TotalReward":100 }""");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RefusingAnyStepRefusesTheWholeObjectiveForTheStory(bool docked)
    {
        JournalEvent[] flown = docked ? [BountyAt(1), AdventureFixtures.Docked(Brandy[0].Rare!.MarketId, Now.AddMinutes(2))] : [BountyAt(1)];
        using var fixtures = Begun(setting: true, flown);

        Assert.Equal(docked ? TriggerKind.CarrierLoad : TriggerKind.Dock, fixtures.Director.RefusableBeat("F1")!.Trigger.Kind);

        await fixtures.Director.RefuseBeatAsync("F1", TestContext.Current.CancellationToken);

        Assert.Equal(["carriersell"], Assert.Single(fixtures.Asks).Story!.Refused);
        Assert.DoesNotContain(fixtures.Asks[0].Story!.Slots ?? [], slot => slot.Kind is TriggerKind.CarrierSell or TriggerKind.CarrierLoad);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ARewriteBeforeItKeepsItAsOneActivityWhileItCanStillBeDone(bool setting)
    {
        using var fixtures = Begun(setting);

        await fixtures.Director.RefuseBeatAsync("F1", TestContext.Current.CancellationToken);

        var slots = Assert.Single(fixtures.Asks).Story!.Slots ?? [];

        Assert.DoesNotContain(slots, slot => slot.Kind is TriggerKind.CarrierLoad or TriggerKind.Mine);

        if (setting)
        {
            Assert.Equal(new DrawnActivity(TriggerKind.CarrierSell, null, 12) { Commodity = "lavianbrandy" }, Assert.Single(slots, slot => slot.Kind == TriggerKind.CarrierSell));
        }
        else
        {
            Assert.DoesNotContain(slots, slot => slot.Kind == TriggerKind.CarrierSell);
        }
    }

    /// <summary>A galaxy with stations nowhere, a ringed body when <see cref="Rings"/>, and the carrier's system at <see cref="CarrierAt"/>.</summary>
    private sealed class Galaxy : StubGalaxyService, IGalaxyService
    {
        public bool Rings { get; init; } = true;

        public bool Fails { get; init; }

        public StarPosition? CarrierAt { get; init; }

        public Task<StarPosition?> PositionAsync(string system, CancellationToken cancellationToken) =>
            Fails ? throw new GalaxyUnavailableException("The search is down.") : Task.FromResult(CarrierAt);

        public override Task<BodySearchResult> FindBodiesAsync(BodyQuery query, CancellationToken cancellationToken) =>
            Task.FromResult(new BodySearchResult(query.ReferenceSystem, Rings ? 1 : 0, Rings ? [new BodySummary { Name = "Fixture 1", SystemName = "Fixture" }] : []));

        public override Task<StationSearchResult> FindStationsAsync(StationQuery query, CancellationToken cancellationToken) =>
            throw new GalaxyUnavailableException("Not asked for here.");

        public override Task<GalaxySearchResult> SearchAsync(GalaxyQuery query, CancellationToken cancellationToken) =>
            throw new GalaxyUnavailableException("Not asked for here.");

        public override Task<MissionStationScan> FindMissionStationsAsync(MissionStationQuery query, CancellationToken cancellationToken) =>
            throw new GalaxyUnavailableException("Not asked for here.");
    }
}
