using D47.Core.Callouts;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Storage;
using D47.Core.Tests.Journal;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Callouts;

/// <summary>The station the fuel-reach warning names for a ship with no Fuel Scoop.</summary>
public class AShipWithNoScoopIsToldWhereToRefuelTests
{
    private static readonly DateTimeOffset Start = DateTimeOffset.Parse("3311-01-01T00:00:00Z");

    private const string TodaysLine =
        "Fuel warning. At 2 tonnes a jump there is fuel for 4 jumps, and the route has 9 jumps left. Replot through a station to refuel.";

    private const string Shortfall =
        "Fuel warning. At 2 tonnes a jump there is fuel for 4 jumps, and the route has 9 jumps left. ";

    private sealed class FakeSystems : IStarSystemService
    {
        public Dictionary<long, List<StationProfile>> Stations { get; } = [];

        public HashSet<long> Failing { get; } = [];

        public List<long> Asked { get; } = [];

        public Task<StarSystemProfile?> ProfileAsync(long systemAddress, CancellationToken cancellationToken)
        {
            Asked.Add(systemAddress);

            return Failing.Contains(systemAddress)
                ? throw new HttpRequestException("no answer")
                : Task.FromResult(Stations.TryGetValue(systemAddress, out var stations)
                    ? new StarSystemProfile { Name = $"Hop {systemAddress}", SystemAddress = systemAddress, Stations = stations }
                    : null);
        }

        public Task<IReadOnlyList<SystemNameMatch>> MatchNamesAsync(string typed, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<SystemNameMatch>> PrefixNamesAsync(string typed, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<PowerplayNeighbourhood> PowerplayNearAsync(string system, double lightYears, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    /// <summary>A callout whose lookups run when the test calls <see cref="Answer"/>.</summary>
    private sealed class Rig
    {
        private readonly List<Func<Task>> _work = [];

        public Rig()
        {
            Callout = new FuelReachCallout { StarSystems = () => Systems, Dispatch = _work.Add };
        }

        public FakeSystems Systems { get; } = new();

        public FuelReachCallout Callout { get; }

        public Rig With(int hop, params StationProfile[] stations)
        {
            Systems.Stations[hop] = [.. stations];
            return this;
        }

        public void Answer()
        {
            foreach (var work in _work.ToList())
            {
                Assert.True(work().IsCompletedSuccessfully);
            }

            _work.Clear();
        }

        public string[] Tick(
            CommanderGameState state,
            NavRoute route,
            double fuel = 8,
            double atSecond = 0,
            LiveRoute? live = null,
            params string[] events) =>
            [
                .. Callout.Examine(new CalloutContext(
                    Start.AddSeconds(atSecond),
                    IsPriming: false,
                    state,
                    new GameStatus { Flags = StatusFlags.InMainShip, FuelMain = fuel, ReadAt = Start },
                    route,
                    [.. events.Select(JournalScript.Parse)])
                {
                    LiveRoute = live,
                }).Select(announcement => announcement.Text),
            ];

        /// <summary>The line said once every lookup has answered.</summary>
        public string Said(string ship = "Anaconda", string module = "int_cargorack_size6_class1")
        {
            var state = Flying("Here", ship, module);

            Assert.Empty(Tick(state, Route(), events: Jump("Here")));
            Answer();

            return Assert.Single(Tick(state, Route(), atSecond: 1));
        }
    }

    private static string Jump(string system) =>
        $$"""{"timestamp":"3311-01-01T00:00:02Z","event":"FSDJump","StarSystem":"{{system}}","JumpDist":40,"FuelUsed":2}""";

    private static CommanderGameState Flying(
        string system,
        string ship = "Anaconda",
        string module = "int_cargorack_size6_class1",
        int shipId = 1) => JournalScript.State(
    [
        """{"timestamp":"3311-01-01T00:00:00Z","event":"Commander","FID":"F1","Name":"Jameson"}""",
        $$"""{"timestamp":"3311-01-01T00:00:01Z","event":"Loadout","Ship":"{{ship}}","ShipID":{{shipId}},"MaxJumpRange":50,"FuelCapacity":{"Main":32},"Modules":[{"Slot":"Slot03_Size6","Item":"{{module}}","On":true,"Health":1.0}]}""",
        Jump(system),
    ]);

    /// <summary>Nine jumps from Here; the system at hop N has address N.</summary>
    private static NavRoute Route(string prefix = "Hop") => new()
    {
        Hops =
        [
            new RouteHop("Here", "K") { SystemAddress = 100 },
            .. Enumerable.Range(1, 8).Select(hop => new RouteHop($"{prefix} {hop}", "K") { SystemAddress = hop }),
            new RouteHop("Journey's End", "K") { SystemAddress = 9 },
        ],
        ReadAt = Start,
    };

    private static StationProfile Station(
        string name,
        PadSize? pad = PadSize.Large,
        double? distance = 100,
        StationKind kind = StationKind.Starport,
        params string[] services) =>
        new()
        {
            Name = name,
            Kind = kind,
            LargestPad = pad,
            DistanceToArrival = distance,
            Services = services.Length == 0 ? ["Dock", "Refuel"] : services,
        };

    [Fact]
    public void TheFurthestStationWithAJumpInReserveIsNamed()
    {
        var rig = new Rig()
            .With(1, Station("Near"))
            .With(3, Station("Ray Gateway"))
            .With(4, Station("At The Limit"))
            .With(5, Station("Too Far"));

        Assert.Equal($"{Shortfall}Refuel at Ray Gateway in Hop 3, 3 jumps ahead.", rig.Said());
        Assert.Equal([3L, 2, 1, 4], rig.Systems.Asked);
    }

    [Fact]
    public void AStationOneJumpAheadIsSaidInTheSingular() =>
        Assert.Equal($"{Shortfall}Refuel at Near in Hop 1, 1 jump ahead.", new Rig().With(1, Station("Near")).Said());

    [Fact]
    public void AStationAtTheLimitOfTheFuelIsNamedWithNoFuelToSpare() =>
        Assert.Equal(
            $"{Shortfall}Refuel at At The Limit in Hop 4, 4 jumps ahead, with no fuel to spare.",
            new Rig().With(4, Station("At The Limit")).Said());

    [Fact]
    public void TheStationNearestTheArrivalStarIsChosenAndAnUnknownDistanceComesLast()
    {
        var rig = new Rig().With(2, Station("Unknown", distance: null), Station("Far", distance: 9000), Station("Close", distance: 12));

        Assert.Contains("Refuel at Close in Hop 2", rig.Said(), StringComparison.Ordinal);
    }

    [Fact]
    public void AStationTheShipCannotUseIsPassedOver()
    {
        var rig = new Rig().With(
            3,
            Station("Carrier", kind: StationKind.FleetCarrier),
            Station("Small", PadSize.Medium),
            Station("Unknown Pads", pad: null),
            Station("No Fuel", services: ["Dock", "Repair"]));

        Assert.Equal(
            $"{Shortfall}No station ahead on the route within reach is known to refuel. Replot through a station to refuel.",
            rig.Said());
    }

    [Fact]
    public void AMediumShipIsSentToAMediumPad() =>
        Assert.Contains(
            "Refuel at Outpost in Hop 3",
            new Rig().With(3, Station("Outpost", PadSize.Medium)).Said(ship: "python"),
            StringComparison.Ordinal);

    [Fact]
    public void AFailedLookupLeavesTodaysLine()
    {
        var rig = new Rig().With(1, Station("Near"));
        rig.Systems.Failing.Add(3);

        Assert.Equal(TodaysLine, rig.Said());
    }

    [Fact]
    public void ASlowLookupLeavesTodaysLineAfterAFewSecondsAndIsSaidOnce()
    {
        var rig = new Rig().With(3, Station("Ray Gateway"));
        var state = Flying("Here");

        Assert.Empty(rig.Tick(state, Route(), events: Jump("Here")));
        Assert.Empty(rig.Tick(state, Route(), atSecond: 3.9));
        Assert.Equal(TodaysLine, Assert.Single(rig.Tick(state, Route(), atSecond: 4)));

        rig.Answer();
        Assert.Empty(rig.Tick(state, Route(), atSecond: 5));
    }

    [Fact]
    public void WithNoServiceTodaysLineIsSaidAtOnce()
    {
        var rig = new Rig();
        rig.Callout.StarSystems = () => null;

        Assert.Equal(TodaysLine, Assert.Single(rig.Tick(Flying("Here"), Route(), events: Jump("Here"))));
    }

    [Theory]
    [InlineData("int_fuelscoop_size6_class5")]
    [InlineData(null)]
    public void AShipWithAScoopOrAnUnknownLoadoutAsksNothing(string? module)
    {
        var rig = new Rig().With(3, Station("Ray Gateway"));
        var state = module is null
            ? JournalScript.State(["""{"timestamp":"3311-01-01T00:00:00Z","event":"Commander","FID":"F1","Name":"Jameson"}""", Jump("Here")])
            : Flying("Here", module: module);
        var route = Route() with { Hops = [.. Route().Hops.Select(hop => hop with { StarClass = "T" })] };

        Assert.Contains("known to be scoopable", Assert.Single(rig.Tick(state, route, events: Jump("Here"))), StringComparison.Ordinal);

        rig.Answer();
        Assert.Empty(rig.Systems.Asked);
    }

    [Fact]
    public void AnAnswerForAnotherRouteIsDroppedAndTheNewRouteIsLookedUp()
    {
        var rig = new Rig().With(3, Station("Ray Gateway"));
        var state = Flying("Here");

        Assert.Empty(rig.Tick(state, Route(), events: Jump("Here")));
        rig.Answer();

        Assert.Empty(rig.Tick(state, Route("Other"), atSecond: 1));
        rig.Answer();

        Assert.Contains("Refuel at Ray Gateway in Other 3", Assert.Single(rig.Tick(state, Route("Other"), atSecond: 2)), StringComparison.Ordinal);
    }

    [Fact]
    public void AnAnswerAfterEliteChangedOrClearedTheRouteIsDropped()
    {
        var rig = new Rig().With(3, Station("Ray Gateway"));
        var state = Flying("Here");

        Assert.Empty(rig.Tick(state, Route(), events: Jump("Here")));
        rig.Answer();

        Assert.Empty(rig.Tick(state, NavRoute.None, atSecond: 1));
    }

    [Fact]
    public void ARouteReplacedBeforeItsLookupsRanIsNotAskedAbout()
    {
        var rig = new Rig();
        var state = Flying("Here");
        var other = Route("Other");

        Assert.Empty(rig.Tick(state, Route(), events: Jump("Here")));
        Assert.Empty(rig.Tick(state, other with { Hops = [.. other.Hops.Select(hop => hop with { SystemAddress = hop.SystemAddress + 1000 })] }, atSecond: 1));
        rig.Answer();

        Assert.Equal([1003L, 1002, 1001, 1004], rig.Systems.Asked);
    }

    [Fact]
    public void RefuellingWhileTheLookupRunsSilencesTheWarning()
    {
        var rig = new Rig().With(3, Station("Ray Gateway"));
        var state = Flying("Here");

        Assert.Empty(rig.Tick(state, Route(), events: Jump("Here")));
        rig.Answer();

        Assert.Empty(rig.Tick(state, Route(), fuel: 32, atSecond: 1));
        Assert.Empty(rig.Tick(state, Route(), fuel: 32, atSecond: 10));
    }

    [Fact]
    public void AnAnswerForAnotherShipIsDropped()
    {
        var rig = new Rig().With(3, Station("Ray Gateway"));

        Assert.Empty(rig.Tick(Flying("Here"), Route(), events: Jump("Here")));
        rig.Answer();

        Assert.Empty(rig.Tick(Flying("Here", shipId: 2), Route(), atSecond: 1));
    }

    [Fact]
    public void AfterAJumpTheJumpsAreCountedFromTheNewSystemWithoutAskingAgain()
    {
        var rig = new Rig().With(3, Station("Ray Gateway"));

        Assert.Empty(rig.Tick(Flying("Here"), Route(), events: Jump("Here")));
        rig.Answer();

        var moved = Flying("Hop 1");
        Assert.Empty(rig.Tick(moved, Route(), fuel: 6, atSecond: 1, events: Jump("Hop 1")));
        rig.Answer();

        Assert.Equal(
            "Fuel warning. At 2 tonnes a jump there is fuel for 3 jumps, and the route has 8 jumps left. Refuel at Ray Gateway in Hop 3, 2 jumps ahead.",
            Assert.Single(rig.Tick(moved, Route(), fuel: 6, atSecond: 2)));
        Assert.Equal([1L, 2, 3, 4], rig.Systems.Asked.Order());
    }

    [Fact]
    public void TheRouteFileGivesEachSystemsAddress()
    {
        var files = new MemoryFileSystem();
        files.WriteText(
            Path.Combine("journals", NavRouteReader.FileName),
            """{"timestamp":"3311-01-01T00:00:00Z","event":"NavRoute","Route":[{"StarSystem":"Sol","SystemAddress":10477373803,"StarPos":[0,0,0],"StarClass":"G"}]}""");
        var reader = new NavRouteReader("journals", files, NullLogger.Instance);

        Assert.True(reader.Poll());
        Assert.Equal(10477373803, Assert.Single(reader.Current.Hops).SystemAddress);
    }
}
