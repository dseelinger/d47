using System.Globalization;
using System.Text.Json;
using D47.Core.Audio;
using D47.Core.Callouts;
using D47.Core.Journal;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Callouts;

/// <summary>The carrier crew's first lines depend on when a session's first event was, and their briefs let ordinary replies through.</summary>
public class TheCarrierExchangeVariesBetweenSessionsTests
{
    private const string CallSign = "K7Q-B4X";

    private static readonly DateTimeOffset Start = new(2026, 2, 10, 9, 0, 0, TimeSpan.Zero);

    /// <summary>Whole minutes apart, so the seconds field alone cannot be what varies the line.</summary>
    private static readonly DateTimeOffset[] Times = [.. Enumerable.Range(0, 60).Select(i => Start.AddMinutes(i * 7))];

    private static JournalEvent Event(DateTimeOffset at, string kind, params (string Key, object? Value)[] fields)
    {
        var payload = new Dictionary<string, object?>
        {
            ["timestamp"] = at.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
            ["event"] = kind,
        };

        foreach (var (key, value) in fields)
        {
            payload[key] = value;
        }

        Assert.True(JournalEvent.TryParse(JsonSerializer.Serialize(payload), NullLogger.Instance, out var parsed));
        return parsed!;
    }

    private static JournalEvent EventFor(string key, DateTimeOffset at) => key switch
    {
        CarrierCallout.SecuredKey or CarrierCallout.HomeKey => Event(at, "Docked", ("StationName", CallSign)),
        CarrierCallout.DepartureKey => Event(at, "Undocked", ("StationName", CallSign)),
        CarrierCallout.JumpKey => Event(at, "CarrierJumpRequest", ("SystemName", "Colonia")),
        CarrierCallout.ArrivalKey => Event(at, "CarrierJump", ("StarSystem", "Colonia")),
        _ => Event(at, "SupercruiseDestinationDrop", ("Type", $"Long Way Home {CallSign}"), ("Threat", 0)),
    };

    private static CommanderGameState WithCarrier()
    {
        var state = new CommanderGameState(new CommanderIdentity("F1", "Fixture"));

        state.Apply(Event(
            Start,
            "CarrierStats",
            ("Callsign", CallSign),
            ("Name", "Long Way Home"),
            ("CarrierID", 3700000000L),
            ("FuelLevel", 900)));

        return state;
    }

    private static Announcement[] Say(CarrierCallout callout, DateTimeOffset now, params JournalEvent[] events) =>
        [.. callout.Examine(new CalloutContext(now, false, WithCarrier(), GameStatus.Unknown, NavRoute.None, events))];

    /// <summary>What a session just started says for its first event, by key.</summary>
    private static Dictionary<string, string> FirstSaid(string key, DateTimeOffset at) =>
        Say(new CarrierCallout(), at, EventFor(key, at)).ToDictionary(line => line.Key, line => line.Text);

    [Theory]
    [InlineData(CarrierCallout.SecuredKey)]
    [InlineData(CarrierCallout.HomeKey)]
    [InlineData(CarrierCallout.DepartureKey)]
    [InlineData(CarrierCallout.JumpKey)]
    [InlineData(CarrierCallout.ArrivalKey)]
    [InlineData(CarrierCallout.InboundKey)]
    [InlineData(CarrierCallout.WelcomeKey)]
    public void ASessionDoesNotAlwaysOpenOnTheSameLine(string key)
    {
        var first = Times.Select(at => FirstSaid(key, at)[key]).Distinct(StringComparer.Ordinal).Count();

        Assert.True(first >= 3, $"{key} opened on {first} different lines");
    }

    [Theory]
    [InlineData(CarrierCallout.InboundKey, CarrierCallout.WelcomeKey)]
    [InlineData(CarrierCallout.SecuredKey, CarrierCallout.HomeKey)]
    public void ATowerLineIsNotAlwaysAnsweredTheSameWay(string tower, string captain)
    {
        var exchanges = Times.Select(at => FirstSaid(tower, at)).GroupBy(said => said[tower], said => said[captain]);

        Assert.All(exchanges, answers => Assert.True(
            answers.Distinct(StringComparer.Ordinal).Count() > 1,
            $"\"{answers.Key}\" has one answer"));
    }

    [Fact]
    public void AReplayedJournalSaysTheSameLines()
    {
        string[] keys =
        [
            CarrierCallout.InboundKey, CarrierCallout.SecuredKey, CarrierCallout.JumpKey,
            CarrierCallout.ArrivalKey, CarrierCallout.DepartureKey, CarrierCallout.InboundKey,
        ];

        string[] Replay()
        {
            var callout = new CarrierCallout();

            return [.. keys.SelectMany((key, i) => Say(callout, Times[i], EventFor(key, Times[i]))).Select(line => line.Text)];
        }

        var first = Replay();

        Assert.Equal(9, first.Length);
        Assert.Equal(first, Replay());
    }

    /// <summary>An arrival spoken after the wait starts from the journal's timestamp, not from the time it is spoken.</summary>
    [Fact]
    public void AnArrivalSpokenLateStartsFromItsEventsTimestamp()
    {
        string Arrive(DateTimeOffset now)
        {
            var callout = new CarrierCallout();

            Say(
                callout,
                now,
                EventFor(CarrierCallout.JumpKey, Start),
                Event(Start, "CarrierLocation", ("CarrierID", 3700000000L), ("StarSystem", "Colonia")));

            return Assert.Single(Say(callout, now.AddMinutes(2))).Text;
        }

        Assert.Single(Times.Select(Arrive).Distinct(StringComparer.Ordinal));
    }

    private static FlavourBrief Brief(string key) => FlavourBriefs.For(
        key == CarrierCallout.InboundKey
            ? new Announcement(key, "Captain, the Commander is inbound now.") { Voice = VoiceRole.TowerControl }
            : new Announcement(key, "Priority routing, Tower Control. Welcome home, Commander Fixture.") { Voice = VoiceRole.CarrierCaptain },
        personalityEnabled: true)!;

    [Theory]
    [InlineData(CarrierCallout.InboundKey, "Captain, the Commander just dropped out of supercruise.")]
    [InlineData(CarrierCallout.InboundKey, "Captain, we have the Commander inbound.")]
    [InlineData(CarrierCallout.InboundKey, "Captain, the Commander is on approach.")]
    [InlineData(CarrierCallout.WelcomeKey, "Copy, tower. Welcome home, Commander.")]
    [InlineData(CarrierCallout.WelcomeKey, "Understood, the Commander is inbound. Welcome home.")]
    public void AnOrdinaryReplyMayBeSpoken(string key, string reply)
    {
        var brief = Brief(key);

        Assert.True(FlavourBriefs.MayBeSpoken(reply, $"{brief.Speaker} {brief.Instruction}"), reply);
    }

    [Theory]
    [InlineData(CarrierCallout.InboundKey)]
    [InlineData(CarrierCallout.WelcomeKey)]
    public void TheBriefAsksForOtherWordsAndNoInventedFacts(string key)
    {
        var instruction = Brief(key).Instruction;

        Assert.Contains("Do not reuse the sample's wording", instruction, StringComparison.Ordinal);
        Assert.Contains("keep only its names and its form of address", instruction, StringComparison.Ordinal);
        Assert.Contains("Invent no facts", instruction, StringComparison.Ordinal);
    }
}
