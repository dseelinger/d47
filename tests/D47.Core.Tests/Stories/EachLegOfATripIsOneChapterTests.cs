using D47.Core.Adventures;
using D47.Core.Checklists;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Stories;
using D47.Core.Tests.Knowledge;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using static D47.Core.Tests.Stories.PlannerWorld;

namespace D47.Core.Tests.Stories;

/// <summary>A chapter that travels goes the whole way to its target, however far, with up to three stops on the way as steps (#2994).</summary>
public sealed class EachLegOfATripIsOneChapterTests
{
    private const double R = 3000;

    private static readonly IReadOnlyList<uint> Seeds = [.. Enumerable.Range(1, 40).Select(seed => (uint)seed)];

    private static readonly SpanReach Reach3000 = new(R, null);

    private static readonly StarPosition Start = new(100, 0, 0);

    private static AdventureAsk Asked(AdventureStory story) =>
        new(AdventureReach.Anywhere, Story: story with { Slots = [Bounty], SpanReach = Reach3000 });

    private static AdventureStory Toward(string system, StarPosition? at = null, long? address = null) =>
        PlannedChapterWorld.Story with { InTheBlack = true, Toward = system, TowardAt = at, TowardAddress = address };

    /// <summary>The chapter planned for <paramref name="ask"/> from the places the generator gathers.</summary>
    private static async Task<IReadOnlyList<ChapterPlan>> PlansAsync(AdventureAsk ask, StarPosition? at = null, Galaxy? galaxy = null)
    {
        var state = StateAt(at ?? Start);
        var search = galaxy ?? new Galaxy(at ?? Start);
        var generator = new AdventureGenerator(
            () => null, () => null, () => "You are the ship.", () => "core", () => null, () => state, () => search, () => null, null, null, NullLogger.Instance);
        var places = await generator.ChapterPlacesAsync(ask, TestContext.Current.CancellationToken);

        return [.. Seeds.Select(seed => Planned(ChapterInputs.Of(state, ask), places, seed))];
    }

    private static CommanderGameState StateAt(StarPosition at)
    {
        var state = PlannedChapterWorld.State();

        Assert.True(JournalEvent.TryParse(
            $$"""{ "timestamp":"2026-11-01T12:00:00Z", "event":"FSDJump", "StarSystem":"Fixture Prime", "SystemAddress":1, "StarPos":[{{at.X}},{{at.Y}},{{at.Z}}] }""",
            NullLogger.Instance,
            out var jumped));
        state.Apply(jumped!);

        return state;
    }

    private static PlannedObjective Trip(ChapterPlan plan)
    {
        Assert.Equal(PlannedPurpose.Leg, plan.Objectives[^1].Purpose);

        return plan.Objectives[^1];
    }

    [Theory]
    [InlineData("Colonia", 3238296097059)]
    [InlineData("Sagittarius A*", 20578934)]
    [InlineData("Beagle Point", 81973396946)]
    public async Task AChapterTravellingToAnAuthoredStopEndsOnArrivingThereWithThreeStopsOnTheWay(string system, long address)
    {
        var target = StoryDestinations.PositionOf(system)!.Value;

        foreach (var plan in await PlansAsync(Asked(Toward(system))))
        {
            var steps = Trip(plan).Steps;

            Assert.True(steps[^1] is { Kind: TriggerKind.Arrive } last && last.System == system && last.SystemAddress == address);
            Assert.Equal(ChapterPull.MostStops, steps.Count - 1);

            var left = steps.SkipLast(1).Select(step => Galaxy.PositionOf(step.System!).DistanceTo(target)).ToList();
            Assert.Equal(left.OrderDescending(), left);
            Assert.All(left, away => Assert.True(away < Start.DistanceTo(target)));
        }
    }

    [Fact]
    public async Task AStopWithNoAddressIsLookedUpAndOneTheSearchDoesNotKnowIsEndedNear()
    {
        var at = new StarPosition(100, 0, 8000);

        foreach (var plan in await PlansAsync(Asked(Toward("Known Far", at))))
        {
            Assert.True(Trip(plan).Steps[^1] is { Kind: TriggerKind.Arrive, System: "Known Far", SystemAddress: 4242 });
        }

        foreach (var plan in await PlansAsync(Asked(Toward("Unknown Far", at))))
        {
            Assert.InRange(Galaxy.PositionOf(Trip(plan).Steps[^1].System!).DistanceTo(at), 0, StoryDestinations.Arrived);
        }
    }

    [Fact]
    public async Task AChapterTravellingToTheSystemTheCommanderNamedEndsOnArrivingThere()
    {
        var chosen = new AdventureHeading("Tau Ceti", 1234, new StarPosition(100, 0, 20000));

        foreach (var plan in await PlansAsync(Asked(PlannedChapterWorld.Story with { Chosen = chosen })))
        {
            Assert.True(Trip(plan).Steps[^1] is { Kind: TriggerKind.Arrive, System: "Tau Ceti", SystemAddress: 1234 });
        }
    }

    [Theory]
    [InlineData("Sol", true)]
    [InlineData("Colonia", true)]
    [InlineData("Sol", false)]
    public async Task AChapterHeadingHomeEndsWithinAThousandLightYears(string target, bool turnedDown)
    {
        var home = HomeLeg.PositionOf(target)!.Value;
        var away = new StarPosition(home.X, home.Y, home.Z + 15000);
        var story = turnedDown ? PlannedChapterWorld.Story with { Home = target } : Toward(target);

        foreach (var plan in await PlansAsync(Asked(story), away))
        {
            var last = Trip(plan).Steps[^1];

            Assert.NotEqual("Sol", last.System);
            Assert.InRange(Galaxy.PositionOf(last.System!).DistanceTo(home), 0, HomeLeg.Home);
        }
    }

    [Fact]
    public async Task ADrawnExplorationTripTakesOneChapterOutAndOneBack()
    {
        var open = new DrawnSpanGates { ExplorationWeight = 100, Reach = Reach3000, At = Start };
        var span = Enumerable.Range(1, 60).Select(chapter => DrawnSpans.Open("story", chapter, StoryPacing.OneYear, open, previousClosed: false)).OfType<DrawnSpan>().First() with { ThereLeft = 0 };

        foreach (var plan in await PlansAsync(Asked(PlannedChapterWorld.Story with { InTheBlack = true, Span = span })))
        {
            var end = Galaxy.PositionOf(Trip(plan).Steps[^1].System!);
            var back = DrawnSpans.Next(span, end, ["a"], [], 100)!;

            Assert.Equal(DrawnSpanPhase.Back, back.Phase);

            foreach (var returning in (await PlansAsync(Asked(PlannedChapterWorld.Story with { InTheBlack = true, Span = back }), end)).Take(3))
            {
                Assert.Null(DrawnSpans.Next(back, Galaxy.PositionOf(Trip(returning).Steps[^1].System!), ["a", "b"], [], 100));
            }
        }
    }

    [Theory]
    [InlineData(2000)]
    [InlineData(9000)]
    public async Task ASightsTripEndsAtTheSight(double lightYears)
    {
        var at = new StarPosition(100, 0, lightYears);
        var sight = new NotablePlace("Veil", "Nebulae", "Fixture Nebula", 77, at);
        var span = DrawnSpans.OpenSight("story", 3, StoryPacing.OneYear, sight, Start);

        foreach (var plan in await PlansAsync(Asked(PlannedChapterWorld.Story with { InTheBlack = true, Span = span, Sights = [sight] })))
        {
            Assert.Equal(PlannedPurpose.Sight, plan.Objectives[^1].Purpose);
            Assert.Equal("Fixture Nebula", plan.Objectives[^1].Steps[^1].System);
            Assert.DoesNotContain(plan.Objectives, objective => objective.Purpose == PlannedPurpose.Leg);
        }
    }

    [Theory]
    [InlineData(2999, 0)]
    [InlineData(3001, 1)]
    [InlineData(6001, 2)]
    [InlineData(9001, 3)]
    [InlineData(65000, 3)]
    public void AStopIsMadeForEachFurtherReachUpToThree(double lightYears, int stops) =>
        Assert.Equal(stops, ChapterPull.Stops(StarPosition.Origin, new StarPosition(0, 0, lightYears), R).Count);

    [Fact]
    public void AStopWithNoPlaceNearItIsPassedBy()
    {
        var leg = new ChapterLeg("Fixture Target", new StarPosition(100, 0, 9000), false, false) { Arrives = true, Address = 99 };
        var plan = Planned(Inputs(Bounty) with { Leg = leg }, Places());

        Assert.Equal("Fixture Target", Assert.Single(Trip(plan).Steps).System);
    }

    /// <summary>Stations within 30 light years of the Commander, and a station and a landable body at every point searched around, each system named for its position.</summary>
    private sealed class Galaxy(StarPosition here) : StubGalaxyService, IGalaxyService
    {
        private static readonly StarPosition KnownFar = new(100, 0, 8000);

        private static string Name(StarPosition at) => FormattableString.Invariant($"At {at.X:R} {at.Y:R} {at.Z:R}");

        public static StarPosition PositionOf(string system)
        {
            var parts = system.Split(' ').Skip(1).Select(part => double.Parse(part, System.Globalization.CultureInfo.InvariantCulture)).ToArray();

            return new StarPosition(parts[0], parts[1], parts[2]);
        }

        private static StationSummary Port(StarPosition at) => new()
        {
            Name = "Port", SystemName = Name(at), SystemAddress = Name(at).GetHashCode(StringComparison.Ordinal), MarketId = Name(at).GetHashCode(StringComparison.Ordinal),
            Position = at, Type = "Coriolis Starport", LargePads = 2,
        };

        public Task<StarPosition?> PositionAsync(string system, CancellationToken cancellationToken) =>
            Task.FromResult<StarPosition?>(system == "Known Far" ? KnownFar : null);

        public override Task<GalaxySearchResult> SearchAsync(GalaxyQuery query, CancellationToken cancellationToken)
        {
            IReadOnlyList<SystemSummary> found = query.ReferenceSystem == "Known Far" ? [new SystemSummary { Name = "Known Far", SystemAddress = 4242, Distance = 0 }] : [];

            return Task.FromResult(new GalaxySearchResult(query.ReferenceSystem, found.Count, found));
        }

        public override Task<StationSearchResult> FindStationsAsync(StationQuery query, CancellationToken cancellationToken)
        {
            IReadOnlyList<StationSummary> found = query.ReferencePosition is { } centre
                ? [Port(centre)]
                : [.. Enumerable.Range(1, 3).Select(index => Port(new StarPosition(here.X + (index * 10), here.Y, here.Z)))];

            return Task.FromResult(new StationSearchResult(query.ReferenceSystem, found.Count, found));
        }

        public override Task<BodySearchResult> FindBodiesAsync(BodyQuery query, CancellationToken cancellationToken)
        {
            IReadOnlyList<BodySummary> found = query.ReferencePosition is { } centre
                ? [new BodySummary { Name = Name(centre) + " 1", SystemName = Name(centre), SystemAddress = Name(centre).GetHashCode(StringComparison.Ordinal), BodyId = 1, Position = centre, IsLandable = true }]
                : [];

            return Task.FromResult(new BodySearchResult(query.ReferenceSystem, found.Count, found));
        }
    }
}
