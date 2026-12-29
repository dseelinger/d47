using D47.Core.Audio;
using D47.Core.Callouts;
using D47.Core.Conversation;
using D47.Core.Journal;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Callouts;

/// <summary>A police line gets the owner's treatment only while the Commander is at their own carrier.</summary>
public class APoliceScanMindsTheCarrierOnlyWhenYouAreAtItTests
{
    private const string Canned = "message.canned.Police";
    private const string Written = "Scan finished. Be about your business.";

    private const string Login = """ "event":"LoadGame","FID":"F1","Commander":"Jameson" """;
    private const string Drop = """ "event":"SupercruiseDestinationDrop","Type":"Ellipsis K7Q-B4W","MarketID":3700000001 """;
    private const string DropElsewhere = """ "event":"SupercruiseDestinationDrop","Type":"Lave Station","MarketID":128000001 """;
    private const string DropNowhere = """ "event":"SupercruiseDestinationDrop","Type":"$USS;" """;
    private const string DropAtAnothers = """ "event":"SupercruiseDestinationDrop","Type":"Wanderer X1X-X1X","MarketID":3700000002 """;
    private const string Exit = """ "event":"SupercruiseExit","StarSystem":"Lave","Body":"Lave 1" """;
    private const string Dock = """ "event":"Docked","StarSystem":"Lave","StationName":"K7Q-B4W","StationType":"FleetCarrier","MarketID":3700000001 """;
    private const string Undock = """ "event":"Undocked","StationName":"K7Q-B4W","StationType":"FleetCarrier","MarketID":3700000001 """;
    private const string DockElsewhere = """ "event":"Docked","StarSystem":"Lave","StationName":"Lave Station","StationType":"Coriolis","MarketID":128000001 """;
    private const string DockAtAnothers = """ "event":"Docked","StarSystem":"Lave","StationName":"X1X-X1X","StationType":"FleetCarrier","MarketID":3700000002 """;
    private const string LoginDocked = """ "event":"Location","StarSystem":"Lave","Docked":true,"StationName":"K7Q-B4W","StationType":"FleetCarrier","MarketID":3700000001 """;
    private const string Supercruise = """ "event":"SupercruiseEntry","StarSystem":"Lave" """;
    private const string Jump = """ "event":"FSDJump","StarSystem":"Lave","JumpDist":1 """;
    private const string CarrierLeaves = """ "event":"CarrierLocation","CarrierType":"FleetCarrier","CarrierID":3700000001,"StarSystem":"Diso" """;

    private static JournalEvent Event(string body)
    {
        Assert.True(JournalEvent.TryParse(
            "{\"timestamp\":\"3311-01-01T00:00:00Z\"," + body + "}", NullLogger.Instance, out var parsed));
        return parsed!;
    }

    /// <summary>The Commander in Lave with their own carrier, away from it, and then these events.</summary>
    private static GameStateStore After(params string[] events)
    {
        var store = new GameStateStore();
        string[] start =
        [
            """ "event":"Commander","FID":"F1","Name":"Jameson" """,
            Login,
            """ "event":"Location","StarSystem":"Lave","Docked":false """,
            """ "event":"CarrierStats","CarrierID":3700000001,"CarrierType":"FleetCarrier","Callsign":"K7Q-B4W","Name":"ELLIPSIS" """,
            """ "event":"CarrierLocation","CarrierType":"FleetCarrier","CarrierID":3700000001,"StarSystem":"Lave" """,
        ];

        foreach (var body in start.Concat(events))
        {
            store.Apply(Event(body));
        }

        return store;
    }

    private static string? KeyOfAScan(GameStateStore store)
    {
        var (engine, settings) = ShippedCatalogue.Build(gameState: store);
        settings.Replace("test", current => current with { Speech = current.Speech with { SpeakIncomingMessages = true, SpeakNpcMessages = true } });
        var reader = engine.Callouts.OfType<IncomingMessages>().Single();

        return reader.Read(Event(
            """ "event":"ReceiveText","From":"$ShipName_Police_Independent;","From_Localised":"System Authority Vessel","Message":"$Police_EndPatrol_Scan01;","Message_Localised":"Scan finished. Be about your business.","Channel":"npc" """))
            ?.Key;
    }

    [Fact]
    public void SharingASystemWithTheCarrierIsNotEnough() => Assert.Equal(Canned, KeyOfAScan(After()));

    [Theory]
    [InlineData(Drop, Exit)]
    [InlineData(Dock, Undock)]
    [InlineData(LoginDocked, Undock)]
    public void AtTheCarrierTheLineGetsTheOwnersTreatment(string first, string second)
    {
        Assert.Equal(IncomingMessages.AuthorityCannedKey, KeyOfAScan(After(first)));
        Assert.Equal(IncomingMessages.AuthorityCannedKey, KeyOfAScan(After(first, second)));
    }

    [Theory]
    [InlineData(Supercruise)]
    [InlineData(Jump)]
    [InlineData(Login)]
    [InlineData(DockElsewhere)]
    [InlineData(DropElsewhere)]
    [InlineData(DropNowhere)]
    [InlineData(DockAtAnothers)]
    [InlineData(CarrierLeaves)]
    public void LeavingTheCarrierEndsIt(string leaving) =>
        Assert.Equal(Canned, KeyOfAScan(After(Drop, Exit, leaving)));

    [Theory]
    [InlineData(DropAtAnothers)]
    [InlineData(DockAtAnothers)]
    public void AnotherCommandersCarrierNeverCounts(string arriving) =>
        Assert.Equal(Canned, KeyOfAScan(After(arriving)));

    [Fact]
    public void ASquadronCarrierNeverCounts()
    {
        var squadron = CarrierState.NoSquadron with { CallSign = "K7Q-B4W", CarrierId = 3700000001 };

        Assert.False(squadron.Apply(Event(Drop)).AtOwnCarrier);
        Assert.False(squadron.Apply(Event(Dock)).AtOwnCarrier);
    }

    [Fact]
    public void ADropWithNoMarketIsNotACarrierOfUnknownId() =>
        Assert.False(CarrierState.None.Apply(Event(DropNowhere)).AtOwnCarrier);

    [Fact]
    public void ARestoredCarrierDoesNotSayWhereTheCommanderIs()
    {
        var earlier = After(Drop).Active!.Carrier;
        Assert.True(earlier.AtOwnCarrier);

        var store = new GameStateStore { RestoreCarrier = _ => earlier };
        store.Pick(new CommanderIdentity("F1", "Jameson"));

        Assert.True(store.Active!.Carrier.Owned);
        Assert.False(store.Active.Carrier.AtOwnCarrier);
        Assert.False(earlier.With(CarrierState.None).AtOwnCarrier);
    }

    private static Task<Announcement?> Vary(string written, string reply) =>
        new Rewording(new RewordChance(new Random(1)), null).VaryAsync(
            new Announcement(IncomingMessages.AuthorityCannedKey, written) { Voice = VoiceRole.Comms, CommsChannel = "npc" },
            hasModel: true,
            personalityEnabled: true,
            rewordPercent: 100,
            () => ShipFacts.Unknown,
            "Jameson",
            (brief, instruction, token) => Task.FromResult(new FlavourReply(reply, FlavourMiss.None, null)));

    [Theory]
    [InlineData("Understood. Your fleet carrier, your patrol, and I have no name for you beyond that. The scan is complete and it found nothing amiss. Be about your business, Commander.")]
    [InlineData("Scan done. Your carrier is safe.")]
    [InlineData("Scan done. We are patrolling here.")]
    [InlineData("Scan done. I was given no names.")]
    public async Task ARewordingThatRepeatsTheBriefIsDropped(string reply) =>
        Assert.Equal(Written, (await Vary(Written, reply))?.Text);

    [Theory]
    [InlineData(Written, "Your scan is complete, pilot. Carry on.")]
    [InlineData("Patrol vessel on station.", "This patrol vessel is on station, pilot.")]
    public async Task ARewordingThatKeepsToTheLineIsSpoken(string written, string reply) =>
        Assert.Equal(reply, (await Vary(written, reply))?.Text);
}
