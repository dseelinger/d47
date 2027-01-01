using D47.Core.Callouts;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Tests.Journal;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Callouts;

public class AScoopableCompanionIsNamedAtANeutronStarTests
{
    private const long Here = 4_100_001;
    private const long Elsewhere = 4_100_002;
    private const string Scoop = "int_fuelscoop_size6_class5";
    private const string Line = "You can refuel here: the B star is scoopable, 420 light seconds out.";

    private sealed class FakeSystems : IStarSystemService
    {
        public List<BodyProfile> Bodies { get; } = [];

        public bool OnRecord { get; set; } = true;

        public bool Failing { get; set; }

        public int Calls { get; private set; }

        public Task<StarSystemProfile?> ProfileAsync(long systemAddress, CancellationToken cancellationToken)
        {
            Calls++;

            return Failing
                ? throw new HttpRequestException("no answer")
                : Task.FromResult(OnRecord
                    ? new StarSystemProfile { Name = "Kaurukas", SystemAddress = systemAddress, Bodies = Bodies }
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

        public Rig(params BodyProfile[] bodies)
        {
            Systems.Bodies.Add(Star("Kaurukas A", "N0", 0));
            Systems.Bodies.AddRange(bodies);
            Callout = new CompanionStarCallout(NullLogger<CompanionStarCallout>.Instance)
            {
                StarSystems = () => Systems,
                Dispatch = _work.Add,
            };
        }

        public FakeSystems Systems { get; } = new();

        public CompanionStarCallout Callout { get; }

        public void Answer()
        {
            foreach (var work in _work.ToList())
            {
                Assert.True(work().IsCompletedSuccessfully);
            }

            _work.Clear();
        }

        public string[] Tick(CommanderGameState state, string[]? events = null, bool priming = false, StatusFlags2 flags2 = default) =>
        [
            .. Callout.Examine(new CalloutContext(
                DateTimeOffset.UnixEpoch,
                priming,
                state,
                new GameStatus { Flags = StatusFlags.InMainShip, Flags2 = (uint)flags2, ReadAt = DateTimeOffset.UnixEpoch },
                NavRoute.None,
                [.. (events ?? []).Select(JournalScript.Parse)])).Select(announcement => announcement.Text),
        ];

        /// <summary>Everything said from the arrival until the lookup has answered.</summary>
        public string[] Arrive(CommanderGameState state, StatusFlags2 flags2 = default)
        {
            var said = Tick(state, [Arrival()], flags2: flags2);
            Answer();

            return [.. said, .. Tick(state), .. Tick(state)];
        }
    }

    private static BodyProfile Star(string name, string? spectralClass, double? distance) =>
        new() { BodyId = 1, Name = name, Type = "Star", SpectralClass = spectralClass, DistanceToArrival = distance };

    private static string Charging(string starClass, long address = Here) =>
        $$"""{"timestamp":"3311-01-01T00:00:02Z","event":"StartJump","JumpType":"Hyperspace","StarSystem":"System {{address}}","SystemAddress":{{address}},"StarClass":"{{starClass}}"}""";

    private static string Arrival(long address = Here, double fuel = 16) =>
        $$"""{"timestamp":"3311-01-01T00:00:20Z","event":"FSDJump","StarSystem":"System {{address}}","SystemAddress":{{address}},"JumpDist":40,"FuelUsed":5,"FuelLevel":{{fuel}}}""";

    private static string Loadout(string module) =>
        $$"""{"timestamp":"3311-01-01T00:00:01Z","event":"Loadout","Ship":"anaconda","ShipID":1,"FuelCapacity":{"Main":32},"Modules":[{"Slot":"Slot03_Size6","Item":"{{module}}","On":true,"Health":1.0}]}""";

    private static CommanderGameState At(string starClass, string? module = Scoop, double fuel = 16, long address = Here) => JournalScript.State(
    [
        """{"timestamp":"3311-01-01T00:00:00Z","event":"Commander","FID":"F1","Name":"Jameson"}""",
        .. module is null ? Array.Empty<string>() : [Loadout(module)],
        Charging(starClass, address),
        Arrival(address, fuel),
    ]);

    [Theory]
    [InlineData("N")]
    [InlineData("D")]
    [InlineData("DA")]
    public void TheCompanionIsNamedOnceOnArrival(string starClass)
    {
        var rig = new Rig(Star("Kaurukas B", "K7", 420.3));

        Assert.Equal([Line], rig.Arrive(At(starClass)));
    }

    [Theory]
    [InlineData("K")]
    [InlineData("H")]
    [InlineData("L")]
    public void NothingIsAskedAtAnyOtherStar(string starClass)
    {
        var rig = new Rig(Star("Kaurukas B", "K7", 420));

        Assert.Empty(rig.Arrive(At(starClass)));
        Assert.Equal(0, rig.Systems.Calls);
    }

    [Fact]
    public void TheNearestScoopableStarIsTheOneNamed()
    {
        var rig = new Rig(
            Star("Kaurukas D", "G2", 900),
            Star("Kaurukas B", "K7", 420),
            Star("Kaurukas C", "L3", 12));

        Assert.Equal([Line], rig.Arrive(At("N")));
    }

    [Fact]
    public void AStarNotNamedAfterTheSystemIsSaidByItsOwnName()
    {
        var rig = new Rig(Star("Ogma", "M1", 1));

        Assert.Equal(["You can refuel here: Ogma is scoopable, 1 light second out."], rig.Arrive(At("N")));
    }

    [Fact]
    public void TheLimitIsAThousandLightSeconds()
    {
        Assert.Equal(
            ["You can refuel here: the B star is scoopable, 1,000 light seconds out."],
            new Rig(Star("Kaurukas B", "K7", 1_000)).Arrive(At("N")));
        Assert.Empty(new Rig(Star("Kaurukas B", "K7", 1_000.5)).Arrive(At("N")));
    }

    [Theory]
    [InlineData("K", 420.0)]
    [InlineData(null, 420.0)]
    [InlineData("L3", 420.0)]
    [InlineData("AeBe5", 420.0)]
    [InlineData("K7", null)]
    public void AStarThatMayNotBeScoopableOrHasNoDistanceIsNotNamed(string? spectralClass, double? distance)
    {
        var rig = new Rig(Star("Kaurukas B", spectralClass, distance));

        Assert.Empty(rig.Arrive(At("N")));
    }

    [Fact]
    public void ASystemNotOnRecordIsSilent()
    {
        var rig = new Rig { Systems = { OnRecord = false } };

        Assert.Empty(rig.Arrive(At("N")));
        Assert.Equal(1, rig.Systems.Calls);
    }

    [Fact]
    public void AFailedLookupIsSilent()
    {
        var rig = new Rig(Star("Kaurukas B", "K7", 420)) { Systems = { Failing = true } };

        Assert.Empty(rig.Arrive(At("N")));
        Assert.Equal(1, rig.Systems.Calls);
    }

    [Theory]
    [InlineData(28.7, true)]
    [InlineData(28.9, false)]
    public void ANearlyFullTankIsSilent(double fuel, bool said)
    {
        var rig = new Rig(Star("Kaurukas B", "K7", 420));

        Assert.Equal(said ? [Line] : [], rig.Arrive(At("N", fuel: fuel)));
    }

    [Theory]
    [InlineData("int_cargorack_size6_class1")]
    [InlineData(null)]
    public void AShipWithNoScoopOrAnUnknownLoadoutIsSilent(string? module)
    {
        var rig = new Rig(Star("Kaurukas B", "K7", 420));

        Assert.Empty(rig.Arrive(At("N", module)));
        Assert.Equal(0, rig.Systems.Calls);
    }

    [Theory]
    [InlineData(StatusFlags2.InTaxi)]
    [InlineData(StatusFlags2.InMulticrew)]
    public void AnotherPilotsShipIsSilent(StatusFlags2 flags2)
    {
        var rig = new Rig(Star("Kaurukas B", "K7", 420));

        Assert.Empty(rig.Arrive(At("N"), flags2));
    }

    [Fact]
    public void AnAnswerAfterTheNextJumpStartsIsDropped()
    {
        var rig = new Rig(Star("Kaurukas B", "K7", 420));
        var state = At("N");

        Assert.Empty(rig.Tick(state, [Arrival()]));
        Assert.Empty(rig.Tick(state, [Charging("K", Elsewhere)]));
        rig.Answer();

        Assert.Empty(rig.Tick(state));
    }

    [Fact]
    public void AnAnswerAfterArrivingElsewhereIsDropped()
    {
        var rig = new Rig(Star("Kaurukas B", "K7", 420));

        Assert.Empty(rig.Tick(At("N"), [Arrival()]));
        rig.Answer();

        Assert.Empty(rig.Tick(At("K", address: Elsewhere)));
    }

    [Fact]
    public void AnArrivalReadFromTheBacklogIsSilent()
    {
        var rig = new Rig(Star("Kaurukas B", "K7", 420));
        var state = At("N");

        Assert.Empty(rig.Tick(state, [Arrival()], priming: true));
        rig.Answer();

        Assert.Empty(rig.Tick(state));
        Assert.Equal(0, rig.Systems.Calls);
    }

    [Fact]
    public void ArrivingAgainSaysItAgain()
    {
        var rig = new Rig(Star("Kaurukas B", "K7", 420));

        Assert.Equal([Line], rig.Arrive(At("N")));
        Assert.Equal([Line], rig.Arrive(At("N")));
    }

    [Fact]
    public void TheRouteSwitchCoversItAndItIsExaminedAfterTheHazardWarnings()
    {
        var (engine, _) = ShippedCatalogue.Build();
        var order = engine.Callouts.Select(callout => callout.GetType()).ToList();

        Assert.Equal(new RouteCallout().Id, engine.Callouts.OfType<CompanionStarCallout>().Single().Id);
        Assert.True(order.IndexOf(typeof(CompanionStarCallout)) > order.IndexOf(typeof(RouteCallout)));
        Assert.True(order.IndexOf(typeof(CompanionStarCallout)) > order.IndexOf(typeof(FuelReachCallout)));
    }
}
