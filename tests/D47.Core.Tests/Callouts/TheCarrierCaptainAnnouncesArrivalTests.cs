using System.Globalization;
using System.Text.Json;
using D47.Core.Audio;
using D47.Core.Callouts;
using D47.Core.Journal;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Callouts;

public class TheCarrierCaptainAnnouncesArrivalTests
{
    private const string CallSign = "K7Q-B4X";

    private const long CarrierId = 3700000000L;

    private static JournalEvent Event(string kind, string time, params (string Key, object? Value)[] fields)
    {
        var payload = new Dictionary<string, object?> { ["timestamp"] = time, ["event"] = kind };

        foreach (var (key, value) in fields)
        {
            payload[key] = value;
        }

        Assert.True(JournalEvent.TryParse(JsonSerializer.Serialize(payload), NullLogger.Instance, out var parsed));
        return parsed!;
    }

    private static CommanderGameState WithCarrier(string frontierId = "F1")
    {
        var state = new CommanderGameState(new CommanderIdentity(frontierId, "Fixture"));

        state.Apply(Event("CarrierStats", "2026-02-10T09:00:00Z",
            ("Callsign", CallSign), ("Name", "Long Way Home"), ("CarrierID", CarrierId), ("FuelLevel", 900)));

        return state;
    }

    private static List<Announcement> Feed(
        CarrierCallout callout, CommanderGameState state, bool priming, params JournalEvent[] events)
    {
        var said = new List<Announcement>();

        foreach (var journalEvent in events)
        {
            state.Apply(journalEvent);

            said.AddRange(callout.Examine(new CalloutContext(
                journalEvent.Timestamp, priming, state, GameStatus.Unknown, NavRoute.None, [journalEvent])));
        }

        return said;
    }

    private static List<Announcement> Tick(CarrierCallout callout, CommanderGameState state, string time) =>
        [.. callout.Examine(new CalloutContext(
            DateTimeOffset.Parse(time, CultureInfo.InvariantCulture), false, state,
            GameStatus.Unknown, NavRoute.None, []))];

    private static JournalEvent Location(string time) => Event("CarrierLocation", time,
        ("CarrierID", CarrierId), ("StarSystem", "LTT 7786"));

    private static JournalEvent Request() => Event("CarrierJumpRequest", "2026-02-10T09:00:00Z",
        ("CarrierID", CarrierId), ("SystemName", "LTT 7786"), ("DepartureTime", "2026-02-10T09:15:00Z"));

    [Fact]
    public void ALocationAtTheDestinationClearsTheBookingAndSaysSoOnceAfterTheWait()
    {
        var callout = new CarrierCallout();
        var state = WithCarrier();

        var said = Feed(callout, state, false,
            Request(),
            Location("2026-02-10T09:15:20Z"),
            Location("2026-02-10T09:15:25Z"));

        Assert.Null(state.Carrier.DestinationSystem);
        Assert.Null(state.Carrier.DestinationBody);
        Assert.Null(state.Carrier.DepartureTime);

        Assert.Equal(CarrierCallout.JumpKey, Assert.Single(said).Key);
        Assert.Empty(Tick(callout, state, "2026-02-10T09:16:34Z"));

        var arrival = Assert.Single(Tick(callout, state, "2026-02-10T09:16:35Z"));
        Assert.Equal(CarrierCallout.ArrivalKey, arrival.Key);
        Assert.Contains("LTT 7786", arrival.Text, StringComparison.Ordinal);
        Assert.Contains("Commander Fixture", arrival.Text, StringComparison.Ordinal);

        Assert.Empty(Tick(callout, state, "2026-02-10T09:16:36Z"));
    }

    [Fact]
    public void AboardTheArrivalIsSaidOnceWhenTheJumpEnds()
    {
        var callout = new CarrierCallout();
        var state = WithCarrier();

        var booked = Feed(callout, state, false, Request(), Location("2026-02-10T09:15:20Z"));
        Assert.Equal(CarrierCallout.JumpKey, Assert.Single(booked).Key);

        var said = Feed(callout, state, false,
            Event("CarrierJump", "2026-02-10T09:16:20Z", ("Docked", false), ("StarSystem", "LTT 7786")));

        Assert.Equal(CarrierCallout.ArrivalKey, Assert.Single(said).Key);
        Assert.Empty(Tick(callout, state, "2026-02-10T09:20:00Z"));
    }

    [Fact]
    public void ANewBookingDuringTheWaitEndsItWithoutALine()
    {
        var callout = new CarrierCallout();
        var state = WithCarrier();

        var said = Feed(callout, state, false,
            Request(),
            Location("2026-02-10T09:15:20Z"),
            Event("CarrierJumpRequest", "2026-02-10T09:16:00Z",
                ("CarrierID", CarrierId), ("SystemName", "Sol"), ("DepartureTime", "2026-02-10T09:31:00Z")));

        Assert.All(said, line => Assert.Equal(CarrierCallout.JumpKey, line.Key));
        Assert.Empty(Tick(callout, state, "2026-02-10T09:17:00Z"));
    }

    [Fact]
    public void AnotherCommandersCarrierIsNotSaidToHaveArrived()
    {
        var callout = new CarrierCallout();

        Feed(callout, WithCarrier(), false, Request(), Location("2026-02-10T09:15:20Z"));

        Assert.Empty(Tick(callout, WithCarrier("F2"), "2026-02-10T09:17:00Z"));
    }

    [Fact]
    public void ALoginLocationAnHourAfterDepartureClearsTheBookingInSilence()
    {
        var callout = new CarrierCallout();
        var state = WithCarrier();

        var said = Feed(callout, state, false,
            Request(),
            Location("2026-02-10T10:15:00Z"));

        Assert.Null(state.Carrier.DestinationSystem);
        Assert.DoesNotContain(said, line => line.Key == CarrierCallout.ArrivalKey);
        Assert.Empty(Tick(callout, state, "2026-02-10T10:17:00Z"));
    }

    [Fact]
    public void ALocationElsewhereLeavesTheBookingAndSaysNothing()
    {
        var callout = new CarrierCallout();
        var state = WithCarrier();

        var said = Feed(callout, state, false,
            Request(),
            Event("CarrierLocation", "2026-02-10T09:15:20Z", ("CarrierID", CarrierId), ("StarSystem", "Sol")));

        Assert.Equal("LTT 7786", state.Carrier.DestinationSystem);
        Assert.DoesNotContain(said, line => line.Key == CarrierCallout.ArrivalKey);
        Assert.Empty(Tick(callout, state, "2026-02-10T09:17:00Z"));
    }

    [Fact]
    public void ASquadronCarrierArrivingSaysNothing()
    {
        var callout = new CarrierCallout();
        var state = WithCarrier();

        var said = Feed(callout, state, false,
            Request(),
            Event("CarrierLocation", "2026-02-10T09:15:20Z",
                ("CarrierType", "SquadronCarrier"), ("CarrierID", 99L), ("StarSystem", "LTT 7786")));

        Assert.Equal("LTT 7786", state.Carrier.DestinationSystem);
        Assert.DoesNotContain(said, line => line.Key == CarrierCallout.ArrivalKey);
        Assert.Empty(Tick(callout, state, "2026-02-10T09:17:00Z"));
    }

    [Fact]
    public void ACarrierJumpAboardSaysTheArrival()
    {
        var callout = new CarrierCallout();
        var state = WithCarrier();

        var said = Feed(callout, state, false,
            Request(),
            Event("CarrierJump", "2026-02-10T09:15:30Z", ("StarSystem", "LTT 7786")));

        Assert.Single(said, line => line.Key == CarrierCallout.ArrivalKey);
    }

    [Fact]
    public void NothingIsSaidWhilePriming()
    {
        var callout = new CarrierCallout();
        var state = WithCarrier();

        var said = Feed(callout, state, true,
            Request(),
            Location("2026-02-10T09:15:20Z"));

        Assert.Empty(said);
        Assert.Null(state.Carrier.DestinationSystem);
        Assert.Empty(Tick(callout, state, "2026-02-10T09:17:00Z"));
    }
}
