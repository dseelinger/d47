using D47.Core.Callouts;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Tests.Journal;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Callouts;

public class TheShipSaysWhenAStationHasNoPadItFitsTests
{
    private const long SystemAddress = 3_700_001;
    private const string SystemName = "Hutton";

    private sealed class FakeSystems : IStarSystemService
    {
        public List<StationProfile> Stations { get; } = [];

        public int ProfileCalls { get; private set; }

        public Task<StarSystemProfile?> ProfileAsync(long systemAddress, CancellationToken cancellationToken)
        {
            ProfileCalls++;

            return Task.FromResult<StarSystemProfile?>(systemAddress == SystemAddress
                ? new StarSystemProfile { Name = SystemName, SystemAddress = SystemAddress, Stations = Stations }
                : null);
        }

        public Task<IReadOnlyList<SystemNameMatch>> MatchNamesAsync(string typed, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<SystemNameMatch>>(
                string.Equals(typed, SystemName, StringComparison.OrdinalIgnoreCase)
                    ? [new SystemNameMatch(SystemName, SystemAddress, default)]
                    : []);

        public Task<IReadOnlyList<SystemNameMatch>> PrefixNamesAsync(string typed, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<PowerplayNeighbourhood> PowerplayNearAsync(string system, double lightYears, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private static StationProfile Station(string name, PadSize? pad, StationKind kind = StationKind.Starport) =>
        new() { Name = name, Kind = kind, LargestPad = pad };

    private static CommanderGameState Flying(string ship, int shipId = 1) => JournalScript.State(
    [
        """{"timestamp":"3311-01-01T00:00:00Z","event":"Commander","FID":"F1","Name":"Jameson"}""",
        $$"""{"timestamp":"3311-01-01T00:00:01Z","event":"Loadout","Ship":"{{ship}}","ShipID":{{shipId}}}""",
    ]);

    private static GameStatus Selecting(string? name, long body = 7) => new()
    {
        Flags = StatusFlags.InMainShip,
        ReadAt = DateTimeOffset.UnixEpoch,
        Destination = name is null ? null : new StatusDestination(SystemAddress, body, name),
    };

    private static PadTooSmallCallout Callout(FakeSystems systems) =>
        new(NullLogger<PadTooSmallCallout>.Instance)
        {
            StarSystems = () => systems,
            Dispatch = work => work().GetAwaiter().GetResult(),
        };

    private static List<string> Tick(PadTooSmallCallout callout, CommanderGameState state, GameStatus status, bool priming = false, params string[] events)
    {
        var said = new List<string>();

        for (var i = 0; i < 4; i++)
        {
            said.AddRange(callout
                .Examine(new CalloutContext(DateTimeOffset.UnixEpoch, priming, state, status, NavRoute.None, i == 0 ? [.. events.Select(JournalScript.Parse)] : []))
                .Select(announcement => announcement.Text));
        }

        return said;
    }

    private static string Accepted(string station, string system = SystemName) =>
        $$"""{"timestamp":"3311-01-01T01:00:00Z","event":"MissionAccepted","MissionID":9,"Name":"Mission_Delivery","DestinationSystem":"{{system}}","DestinationStation":"{{station}}"}""";

    private static FakeSystems WithStations(params StationProfile[] stations)
    {
        var systems = new FakeSystems();
        systems.Stations.AddRange(stations);
        return systems;
    }

    [Fact]
    public void SelectingAStationWithNoLargePadSaysSoForALargeShip()
    {
        var callout = Callout(WithStations(Station("Hutton Orbital", PadSize.Medium)));

        var line = Assert.Single(Tick(callout, Flying("type9"), Selecting("Hutton Orbital")));

        Assert.Equal("Hutton Orbital does not have a landing pad size to accommodate your current ship.", line);
    }

    [Fact]
    public void AMediumShipIsToldWhenOnlySmallPadsExist()
    {
        var callout = Callout(WithStations(Station("Outpost One", PadSize.Small, StationKind.Outpost)));

        var line = Assert.Single(Tick(callout, Flying("python"), Selecting("Outpost One")));

        Assert.Equal("Outpost One does not have a landing pad size to accommodate your current ship.", line);
    }

    [Fact]
    public void AStationThatTakesTheShipIsSilent()
    {
        var callout = Callout(WithStations(Station("Hutton Orbital", PadSize.Large)));

        Assert.Empty(Tick(callout, Flying("type9"), Selecting("Hutton Orbital")));
    }

    [Fact]
    public void AStationWithNoKnownPadsIsSilent()
    {
        var callout = Callout(WithStations(Station("Hutton Orbital", null)));

        Assert.Empty(Tick(callout, Flying("type9"), Selecting("Hutton Orbital")));
    }

    [Fact]
    public void AStationTheRecordDoesNotListIsSilent()
    {
        var callout = Callout(WithStations(Station("Somewhere Else", PadSize.Small)));

        Assert.Empty(Tick(callout, Flying("type9"), Selecting("Hutton Orbital")));
    }

    [Fact]
    public void AShipWhoseHullIsNotKnownIsSilent()
    {
        var callout = Callout(WithStations(Station("Hutton Orbital", PadSize.Small)));

        Assert.Empty(Tick(callout, Flying("a_hull_nobody_has_heard_of"), Selecting("Hutton Orbital")));
    }

    [Fact]
    public void ASystemIsNotAStationAndNothingIsLookedUpForIt()
    {
        var systems = WithStations(Station("Hutton Orbital", PadSize.Small));
        var callout = Callout(systems);

        Assert.Empty(Tick(callout, Flying("type9"), Selecting("Hutton Orbital", body: 0)));
        Assert.Empty(Tick(callout, Flying("type9"), Selecting(null)));
        Assert.Equal(0, systems.ProfileCalls);
    }

    [Theory]
    [InlineData(StationKind.FleetCarrier)]
    [InlineData(StationKind.Settlement)]
    public void ACarrierOrASettlementNeverTriggersTheLine(StationKind kind)
    {
        var callout = Callout(WithStations(Station("Hutton Orbital", PadSize.Small, kind)));

        Assert.Empty(Tick(callout, Flying("type9"), Selecting("Hutton Orbital")));
    }

    [Fact]
    public void TheSameStationIsNotSaidTwiceInARow()
    {
        var callout = Callout(WithStations(Station("Hutton Orbital", PadSize.Medium)));
        var state = Flying("type9");
        var status = Selecting("Hutton Orbital");

        Assert.Single(Tick(callout, state, status));
        Assert.Empty(Tick(callout, state, status));
    }

    [Fact]
    public void SelectingItAgainAfterAnotherTargetSaysItAgain()
    {
        var callout = Callout(WithStations(Station("Hutton Orbital", PadSize.Medium), Station("Big Port", PadSize.Large)));
        var state = Flying("type9");

        Assert.Single(Tick(callout, state, Selecting("Hutton Orbital")));
        Assert.Empty(Tick(callout, state, Selecting("Big Port")));
        Assert.Single(Tick(callout, state, Selecting("Hutton Orbital")));
    }

    [Fact]
    public void SwappingShipsSaysItAgain()
    {
        var callout = Callout(WithStations(Station("Hutton Orbital", PadSize.Medium)));
        var status = Selecting("Hutton Orbital");

        Assert.Single(Tick(callout, Flying("type9", 1), status));
        Assert.Empty(Tick(callout, Flying("sidewinder", 2), status));
        Assert.Single(Tick(callout, Flying("type9", 1), status));
    }

    [Fact]
    public void AStationAlreadySelectedWhenD47StartsIsNotSaid()
    {
        var callout = Callout(WithStations(Station("Hutton Orbital", PadSize.Medium)));
        var state = Flying("type9");
        var status = Selecting("Hutton Orbital");

        Assert.Empty(Tick(callout, state, status, priming: true));
        Assert.Empty(Tick(callout, state, status));
    }

    [Fact]
    public void AcceptingAMissionToAStationWithNoPadItFitsSaysSo()
    {
        var callout = Callout(WithStations(Station("Hutton Orbital", PadSize.Medium)));

        var line = Assert.Single(Tick(callout, Flying("type9"), Selecting(null), events: Accepted("Hutton Orbital")));

        Assert.Equal("Hutton Orbital does not have a landing pad size to accommodate your current ship.", line);
    }

    [Fact]
    public void AMissionToAStationTheShipFitsIsSilent()
    {
        var callout = Callout(WithStations(Station("Hutton Orbital", PadSize.Large)));

        Assert.Empty(Tick(callout, Flying("type9"), Selecting(null), events: Accepted("Hutton Orbital")));
    }

    [Fact]
    public void AMissionToASystemTheRecordDoesNotKnowIsSilent()
    {
        var callout = Callout(WithStations(Station("Hutton Orbital", PadSize.Small)));

        Assert.Empty(Tick(callout, Flying("type9"), Selecting(null), events: Accepted("Hutton Orbital", "Nowhere")));
    }

    [Fact]
    public void AMissionToTheStationJustSelectedDoesNotRepeatTheLine()
    {
        var callout = Callout(WithStations(Station("Hutton Orbital", PadSize.Medium)));
        var state = Flying("type9");

        Assert.Single(Tick(callout, state, Selecting("Hutton Orbital")));
        Assert.Empty(Tick(callout, state, Selecting("Hutton Orbital"), events: Accepted("Hutton Orbital")));
    }

    [Fact]
    public void TheTickNeverWaitsForTheLookup()
    {
        var queued = new List<Func<Task>>();
        var callout = Callout(WithStations(Station("Hutton Orbital", PadSize.Medium)));
        callout.Dispatch = queued.Add;

        var first = callout.Examine(new CalloutContext(DateTimeOffset.UnixEpoch, false, Flying("type9"), Selecting("Hutton Orbital"), NavRoute.None, [])).ToList();

        Assert.Empty(first);
        Assert.NotEmpty(queued);
    }
}
