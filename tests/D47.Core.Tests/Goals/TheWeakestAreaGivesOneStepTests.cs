using D47.Core.Adventures;
using D47.Core.Engineers;
using D47.Core.Goals;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Stories;
using D47.Core.Tests.Adventures;
using Xunit;
using static D47.Core.Tests.Stories.StoryFixtures;

namespace D47.Core.Tests.Goals;

/// <summary>The Goals area with the lowest share done that can give a step gives a chapter exactly one.</summary>
public sealed class TheWeakestAreaGivesOneStepTests
{
    private static readonly Engineer Far = new() { Id = 900001, Name = "Far One", System = "Distant", Position = new StarPosition(-9500, -900, 19800) };

    private static readonly Engineer Near = new() { Id = 900002, Name = "Near One", System = "Close", Position = new StarPosition(40, 0, 30) };

    private const string NoShipsStored =
        """{ "timestamp":"2026-09-30T12:00:00Z", "event":"StoredShips", "StationName":"Oppi Port", "MarketID":5001, "StarSystem":"Oppi", "ShipsHere":[], "ShipsRemote":[] }""";

    /// <summary>Every area at <paramref name="fraction"/> of its whole, with the overrides in <paramref name="set"/>.</summary>
    private static List<GoalStanding> Standings(double fraction, params GoalStanding[] set) =>
    [
        .. GoalCatalogue.Every.Select(arc => set.FirstOrDefault(standing => standing.Arc.Key == arc.Key) ?? At(arc.Key, fraction)),
    ];

    private static GoalStanding At(string key, double fraction) => new()
    {
        Arc = GoalCatalogue.Find(key)!,
        Have = (long)Math.Round(fraction * 1000),
        Need = 1000,
        Source = GoalSource.Live,
    };

    private static GoalStanding Rank(string key, int rank, double rung) => new()
    {
        Arc = GoalCatalogue.Find(key)!,
        Have = rank,
        Need = RankStanding.EliteTop,
        Rung = rung,
        Source = GoalSource.Live,
    };

    private static CommanderGameState State(long credits = 1_000_000_000, params string[] events)
    {
        var state = Loaded(credits);

        foreach (var json in events)
        {
            state.Apply(AdventureFixtures.Event(json));
        }

        return state;
    }

    private static CommanderGameState EngineersKnownAt(StarPosition? at, params string[] standings)
    {
        var state = State(events: $$"""
            { "timestamp":"2026-09-30T12:00:00Z", "event":"EngineerProgress", "Engineers":[{{string.Join(",", standings.Select(engineer => $$"""{ {{engineer}} }"""))}}] }
            """);

        if (at is { } here)
        {
            state.Apply(AdventureFixtures.Event(
                $$"""{ "timestamp":"2026-09-30T12:01:00Z", "event":"FSDJump", "StarSystem":"Here", "SystemAddress":7, "StarPos":[{{here.X}},{{here.Y}},{{here.Z}}] }"""));
        }

        return state;
    }

    private static EngineerReport Route(params Engineer[] engineers) =>
        new() { Route = [.. engineers.Select(engineer => new UnlockCandidate { Engineer = engineer, Chain = UnlockChain.Done })] };

    private static CareerWeights Weights(params (Career Career, int Rating)[] ratings) =>
        CareerWeights.From(ratings.ToDictionary(rating => rating.Career, rating => rating.Rating), CareerStatistics.Empty);

    private static GoalClimbStep? Next(
        IReadOnlyList<GoalStanding> standings,
        CommanderGameState? state = null,
        EngineerReport? engineers = null,
        CareerWeights? weights = null,
        Func<DrawableActivity, bool>? drawable = null,
        string[]? recent = null,
        string[]? refused = null,
        string[]? refusedAreas = null) =>
        GoalClimb.Next(standings, state ?? State(), engineers, weights ?? Weights(), drawable ?? (_ => true), recent, refused, refusedAreas);

    [Fact]
    public void TheLowestShareWins()
    {
        var step = Next(Standings(0.5, At("rank.explore", 0.2)));

        Assert.Equal("rank.explore", step?.Key);
        Assert.Equal("Explore", step?.Draw);
        Assert.Null(step?.Objective);
    }

    [Fact]
    public void TiesGoInCatalogueOrderAndADoneAreaIsNotWorked()
    {
        Assert.Equal("rank.combat", Next(Standings(0.4))?.Key);
        Assert.Equal("rank.trade", Next(Standings(0.4, At("rank.combat", 0.4) with { IsDone = true }))?.Key);
        Assert.Null(Next([.. Standings(1).Select(standing => standing with { IsDone = true })]));
    }

    [Fact]
    public void AnAreaWhoseProgressIsUnknownIsPassedOver()
    {
        var unknown = new GoalStanding { Arc = GoalCatalogue.Find("rank.trade")!, Source = GoalSource.Unknown };

        Assert.Equal("rank.explore", Next(Standings(0.5, unknown, At("rank.explore", 0.4)))?.Key);
        Assert.Null(Next(GoalClimb.Standings(State(), null)));
    }

    [Fact]
    public void ARecentAreaIsWorkedOnlyWhenNoOtherCanGiveAStep()
    {
        var standings = Standings(0.5, At("rank.explore", 0.1), At("rank.trade", 0.2));

        Assert.Equal("rank.trade", Next(standings, recent: ["rank.explore"])?.Key);
        Assert.Equal("rank.combat", Next(standings, recent: ["rank.explore", "rank.trade"])?.Key);
        Assert.Equal("rank.explore", Next(standings, drawable: row => GoalClimb.Earns("Explore", row), recent: ["rank.explore"])?.Key);
    }

    [Theory]
    [InlineData(Career.Combat, "rank.combat")]
    [InlineData(Career.Combat, "rank.soldier")]
    [InlineData(Career.Trading, "rank.trade")]
    [InlineData(Career.Exploration, "rank.explore")]
    [InlineData(Career.Exobiology, "rank.exobiologist")]
    public void ACareerRatedZeroRulesItsAreaOutEvenNearAPromotion(Career career, string key)
    {
        var standings = Standings(0.9, Rank(key, 0, 0.8));

        Assert.Equal(key, Next(standings)?.Key);
        Assert.NotEqual(key, Next(standings, weights: Weights((career, 0)))?.Key);
    }

    [Fact]
    public void ACareerNearItsNextRankIsAskedForOneRank()
    {
        var career = Next(Standings(0.9, Rank("rank.combat", 5, 0.8)));

        Assert.Null(career?.Draw);
        Assert.True(career?.Objective is { Kind: TriggerKind.Rank, Career: "Combat", Rank: 6 });

        var navy = Next(Standings(0.9, Rank("rank.empire", 3, 0.9) with { Need = GoalCatalogue.NavyTop }));

        Assert.True(navy?.Objective is { Kind: TriggerKind.Rank, Career: Careers.Empire, Rank: 4 });
    }

    [Fact]
    public void ACareerWithNothingToDrawIsPassedOver()
    {
        var standings = Standings(0.5, Rank("rank.explore", 0, 0.1), At("rank.trade", 0.2));

        Assert.Equal("rank.explore", Next(standings)?.Key);
        Assert.Equal("rank.trade", Next(standings, drawable: row => !GoalClimb.Earns("Explore", row))?.Key);
    }

    [Fact]
    public void AnUnpledgedCommanderIsNeverAskedToPledge()
    {
        var unpledged = State(events: """{ "timestamp":"2026-09-30T12:00:00Z", "event":"PowerplayLeave", "Power":"Aisling Duval" }""");

        foreach (var state in new[] { unpledged, State() })
        {
            var standing = GoalEvaluator.Evaluate(GoalCatalogue.Find(GoalCatalogue.Powerplay)!, state, null);

            Assert.Equal("rank.combat", Next(Standings(0.5, standing), state)?.Key);
        }
    }

    [Fact]
    public void APledgedCommanderIsAskedForTheNextPowerplayRank()
    {
        var pledged = State(events: """{ "timestamp":"2026-09-30T12:00:00Z", "event":"Powerplay", "Power":"Aisling Duval", "Rank":20, "Merits":100000 }""");
        var standings = Standings(0.99, GoalEvaluator.Evaluate(GoalCatalogue.Find(GoalCatalogue.Powerplay)!, pledged, null));

        Assert.True(Next(standings, pledged)?.Objective is { Kind: TriggerKind.PowerRank, Rank: 21 });
        Assert.Equal("rank.combat", Next(standings, pledged, refused: ["powerrank"])?.Key);
    }

    [Fact]
    public void TheShipsAreaAsksForTheCheapestHullTheCreditsCover()
    {
        var standings = Standings(0.6, At(GoalCatalogue.Ships, 0.1), At("rank.trade", 0.3));
        var rich = State(events: NoShipsStored);

        Assert.True(Next(standings, rich)?.Objective is { Kind: TriggerKind.Board } board && board.ShipType == GoalBook.NextHull(rich)!.Symbol);
        Assert.Equal("rank.trade", Next(standings, State(1_000, NoShipsStored))?.Key);

        // The fleet has not been listed this session.
        Assert.Equal("rank.trade", Next(standings, State())?.Key);
    }

    [Fact]
    public void AnAreaRefusedInTheStoryIsPassedOver()
    {
        var standings = Standings(0.9, Rank("rank.combat", 5, 0.8), At("rank.trade", 0.95));

        Assert.Equal("rank.combat", Next(standings)?.Key);
        Assert.NotEqual("rank.combat", Next(standings, refusedAreas: ["rank.combat"])?.Key);
    }

    [Fact]
    public void TheEngineersAreaAsksForOneStageOfTheFirstEngineerWithOneLeft()
    {
        var standings = Standings(0.5, At(GoalCatalogue.Engineers, 0.1));
        var state = EngineersKnownAt(null, "\"Engineer\":\"Near One\", \"EngineerID\":900002, \"Progress\":\"Invited\"");
        var other = Near with { Id = 900003, Name = "Other One" };

        Assert.True(Next(standings, state, Route(Near, other))?.Objective is { Kind: TriggerKind.Engineer, Engineer: "Near One", Stage: "Unlocked" });
        Assert.True(Next(standings, state, Route(other))?.Objective is { Engineer: "Other One", Stage: "Invited" });

        var unlocked = EngineersKnownAt(null, "\"Engineer\":\"Near One\", \"EngineerID\":900002, \"Progress\":\"Unlocked\", \"Rank\":1");

        Assert.True(Next(standings, unlocked, Route(Near, other))?.Objective is { Engineer: "Other One" });
        Assert.Equal("rank.combat", Next(standings, state, Route(Near), refused: ["engineer"])?.Key);
        Assert.Equal("rank.combat", Next(standings, state)?.Key);
        Assert.Equal("rank.combat", Next(standings, State(), Route(Near))?.Key);
    }

    [Fact]
    public void AnEngineerOutAtColoniaIsSkippedUnlessWithinAThousandLightYears()
    {
        var standings = Standings(0.5, At(GoalCatalogue.Engineers, 0.1));
        const string Another = "\"Engineer\":\"Another One\", \"EngineerID\":900009, \"Progress\":\"Known\"";
        var bubble = EngineersKnownAt(new StarPosition(0, 0, 100), Another);

        Assert.Equal("rank.combat", Next(standings, bubble, Route(Far))?.Key);
        Assert.Equal("Near One", Next(standings, bubble, Route(Far, Near))?.Objective?.Engineer);
        Assert.Equal("rank.combat", Next(standings, EngineersKnownAt(null, Another), Route(Far))?.Key);
        Assert.Equal("Far One", Next(standings, EngineersKnownAt(new StarPosition(-9500, -900, 19500), Another), Route(Far))?.Objective?.Engineer);
    }

    [Theory]
    [InlineData("Combat", TriggerKind.Bounty, null, null, true)]
    [InlineData("Combat", TriggerKind.Mission, "Mission_Massacre", null, true)]
    [InlineData("Combat", TriggerKind.Mission, "Mission_OnFoot_Massacre", null, false)]
    [InlineData("Combat", TriggerKind.OnFootBond, null, null, false)]
    [InlineData("Soldier", TriggerKind.Mission, "Mission_OnFoot_Massacre", null, true)]
    [InlineData("Soldier", TriggerKind.OnFootBond, null, null, true)]
    [InlineData("Soldier", TriggerKind.Bond, null, null, false)]
    [InlineData("Trade", TriggerKind.Sell, null, null, true)]
    [InlineData("Trade", TriggerKind.Mission, "Mission_Courier", null, true)]
    [InlineData("Trade", TriggerKind.Mine, null, null, true)]
    [InlineData("Trade", TriggerKind.Mission, "Mission_Mining", null, true)]
    [InlineData("Trade", TriggerKind.Mission, "Mission_PassengerBulk", null, true)]
    [InlineData("Trade", TriggerKind.Mission, "Mission_Rescue", null, true)]
    [InlineData("Trade", TriggerKind.Rescue, null, null, true)]
    [InlineData("Trade", TriggerKind.Bounty, null, null, false)]
    [InlineData("Explore", TriggerKind.Signal, null, null, false)]
    [InlineData("Explore", TriggerKind.DataSale, null, false, true)]
    [InlineData("Explore", TriggerKind.DataSale, null, true, false)]
    [InlineData("Exobiologist", TriggerKind.DataSale, null, true, true)]
    [InlineData("Federation", TriggerKind.Mission, "Mission_Courier", null, true)]
    [InlineData("Federation", TriggerKind.Bounty, null, null, false)]
    public void EachLadderEarnsFromItsOwnRows(string ladder, TriggerKind kind, string? family, bool? organic, bool earns) =>
        Assert.Equal(earns, GoalClimb.Earns(ladder, ChapterActivities.Find(kind, family, organic)!));

    [Fact]
    public void ADrawStepTakesOneOfTheThreeActivities()
    {
        var step = new GoalClimbStep("rank.combat") { Draw = "Combat" };

        Assert.Equal(ChapterDraw.Slots, GoalClimb.Slots(step));
        Assert.Single(GoalClimb.Limits(step));

        foreach (var chapter in Enumerable.Range(1, 40))
        {
            var drawn = Draw(step, ChapterDraw.Seed("the-test-story", chapter));

            Assert.Equal(ChapterDraw.Slots, drawn.Count);
            Assert.True(step.Earns(ChapterActivities.Find(drawn[0].Kind, drawn[0].Family, drawn[0].Organic)!), $"chapter {chapter}");
            Assert.Single(GoalClimb.Earning(step, drawn));
            Assert.Equal(step, GoalClimb.Worked(step, drawn));
        }
    }

    [Fact]
    public void AnObjectiveStepTakesThePlaceOfOneActivityAndLimitsNone()
    {
        var step = new GoalClimbStep("rank.combat") { Objective = new AdventureTrigger { Kind = TriggerKind.Rank, Career = "Combat", Rank = 2 } };

        Assert.Equal(ChapterDraw.Slots - 1, Draw(step, 7u).Count);
        Assert.Empty(GoalClimb.Limits(step));
        Assert.Equal(step, GoalClimb.Worked(step, []));
    }

    [Fact]
    public void AChapterOfADrawnSpanKeepsItsFirstSlotForExploration()
    {
        Assert.Single(GoalClimb.Limits(null, exploring: true));
        Assert.Single(GoalClimb.Limits(new GoalClimbStep("rank.explore") { Draw = "Explore" }, exploring: true));
        Assert.Equal(2, GoalClimb.Limits(new GoalClimbStep("rank.combat") { Draw = "Combat" }, exploring: true).Count);
    }

    [Fact]
    public void AStepNoDrawnActivityEarnsIsDropped()
    {
        var nowhere = new GoalClimbStep("rank.trade") { Draw = "Nowhere" };

        Assert.Equal(Draw(null, 9u), Draw(nowhere, 9u));
        Assert.Null(GoalClimb.Worked(nowhere, Draw(nowhere, 9u)));
        Assert.Null(GoalClimb.Worked(null, []));
    }

    [Theory]
    [InlineData(TriggerKind.PowerRank, null, "powerplay")]
    [InlineData(TriggerKind.Engineer, null, "engineers")]
    [InlineData(TriggerKind.Board, null, "ships")]
    [InlineData(TriggerKind.Rank, "Combat", "rank.combat")]
    [InlineData(TriggerKind.Rank, "Empire", "rank.empire")]
    [InlineData(TriggerKind.Bounty, null, null)]
    public void AnObjectiveNamesTheAreaItRaises(TriggerKind kind, string? career, string? area) =>
        Assert.Equal(area, GoalClimb.AreaOf(new AdventureTrigger { Kind = kind, Career = career }));

    private static IReadOnlyList<DrawnActivity> Draw(GoalClimbStep? step, uint seed) =>
        ChapterDraw.Draw(
            Weights(), RankState.Empty, ShipLoadout.Unknown, odyssey: true, [], null, comfort: false, CareerStatistics.Empty, 0, seed,
            slots: GoalClimb.Slots(step), limits: GoalClimb.Limits(step));
}
