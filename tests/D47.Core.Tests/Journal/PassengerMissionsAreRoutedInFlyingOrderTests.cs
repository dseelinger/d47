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

public class PassengerMissionsAreRoutedInFlyingOrderTests
{
    private const string Root = @"C:\d47-test\passengers";

    private const string Login = """{"timestamp":"2026-12-01T09:00:00Z","event":"LoadGame","FID":"F1","Commander":"Fixture"}""";

    private const string Loadout = """{"timestamp":"2026-12-01T09:01:00Z","event":"Loadout","Ship":"dolphin","ShipID":1,"MaxJumpRange":10.0,"Modules":[]}""";

    private const string DockedAtHome = """{"timestamp":"2026-12-01T09:02:00Z","event":"Location","StarSystem":"Home","StarPos":[0,0,0],"Docked":true,"StationName":"Home Port"}""";

    private static readonly DateTimeOffset Now = At("2026-12-01T10:00:00Z");

    private sealed class FakeSystems : IStarSystemService
    {
        private readonly Dictionary<string, double> _known = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Home"] = 0, ["Alpha"] = 10, ["Beta"] = 20, ["Gamma"] = 30, ["Left"] = -10, ["Omega"] = 40,
        };

        public bool Fails { get; init; }

        public Task<StarSystemProfile?> ProfileAsync(long systemAddress, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<SystemNameMatch>> MatchNamesAsync(string typed, CancellationToken cancellationToken) =>
            Fails
                ? throw new GalaxyUnavailableException("No answer.")
                : Task.FromResult<IReadOnlyList<SystemNameMatch>>(_known.TryGetValue(typed, out var x)
                    ? [new SystemNameMatch(typed, 1, new StarPosition(x, 0, 0))]
                    : [new SystemNameMatch(typed + " Sector", 2, new StarPosition(1, 0, 0))]);

        public Task<IReadOnlyList<SystemNameMatch>> PrefixNamesAsync(string typed, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<PowerplayNeighbourhood> PowerplayNearAsync(string system, double lightYears, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private static DateTimeOffset At(string timestamp) => DateTimeOffset.Parse(timestamp, CultureInfo.InvariantCulture);

    private static string Transport(int id, string title, string system, string expiry = "2026-12-02T10:00:00Z") =>
        $$"""{"timestamp":"2026-12-01T09:30:00Z","event":"MissionAccepted","Faction":"F","Name":"Mission_PassengerBulk","LocalisedName":"{{title}}","DestinationSystem":"{{system}}","DestinationStation":"{{system}} Port","PassengerCount":4,"Expiry":"{{expiry}}","MissionID":{{id}}}""";

    private static string Sightseeing(int id, string title, params string[] systems) =>
        $$"""{"timestamp":"2026-12-01T09:30:00Z","event":"MissionAccepted","Faction":"F","Name":"Mission_Sightseeing","LocalisedName":"{{title}}","DestinationSystem":"{{string.Join("$MISSIONUTIL_MULTIPLE_FINAL_SEPARATOR;", systems)}}","PassengerCount":4,"Expiry":"2026-12-02T10:00:00Z","MissionID":{{id}}}""";

    private static string Jump(string system, double x, string time = "09:40:00") =>
        $$"""{"timestamp":"2026-12-01T{{time}}Z","event":"FSDJump","StarSystem":"{{system}}","SystemAddress":{{x + 100}},"StarPos":[{{x}},0,0]}""";

    private static string BeaconScan(string time = "09:45:00", string type = "$Datascan_TouristBeacon;") =>
        $$"""{"timestamp":"2026-12-01T{{time}}Z","event":"DataScanned","Type":"{{type}}"}""";

    private static CommanderGameState State(params string[] lines) => JournalScript.State([Login, Loadout, DockedAtHome, .. lines]);

    private static async Task<string> AskAsync(
        CommanderGameState? state,
        IStarSystemService? systems = null,
        PassengerStopOffer? offer = null)
    {
        var registry = CapabilityRegistry.Build(
            [MissionsCapability.Create(() => state, () => Now, starSystems: systems ?? new FakeSystems(), passengerStop: offer)]);

        var result = await registry.InvokeAsync(
            MissionsCapability.Tool,
            ToolArguments.FromJson("""{"passenger_route":true}"""),
            TestContext.Current.CancellationToken);

        Assert.False(result.IsError, result.Content);
        return result.Content.ReplaceLineEndings("\n");
    }

    [Fact]
    public async Task TheStopsAreInTheShortestOrderAndTheFirstIsOfferedForPlotting()
    {
        var offer = new PassengerStopOffer();

        var said = await AskAsync(
            State(Transport(1, "Six Tourists", "Gamma"), Transport(2, "Two Pilgrims", "Alpha"), Transport(3, "One Refugee", "Beta")),
            offer: offer);

        Assert.Equal(
            """
            You have three passenger missions, 3 stops, 30.0 ly. In flying order:
              1. Hand in at Alpha Port (Alpha), 10.0 ly: Two Pilgrims.
              2. Hand in at Beta Port (Beta), 10.0 ly: One Refugee.
              3. Hand in at Gamma Port (Gamma), 10.0 ly: Six Tourists.
            Say 'plot the first passenger stop' to set it in the galaxy map.
            """.ReplaceLineEndings("\n"),
            said);
        Assert.Equal("Alpha", offer.System);
    }

    [Fact]
    public async Task TwoMissionsToOneStationAreOneStop()
    {
        var said = await AskAsync(State(Transport(1, "Six Tourists", "Alpha"), Transport(2, "Two Pilgrims", "Alpha")));

        Assert.Contains("You have two passenger missions, 1 stop, 10.0 ly.", said);
        Assert.Contains("1. Hand in at Alpha Port (Alpha), 10.0 ly: Six Tourists, Two Pilgrims.", said);
    }

    [Fact]
    public async Task ASightseeingMissionVisitsBothSystemsThenReturnsToTheStationThatIssuedIt()
    {
        // Issued at the far end of the line, so only one order is the shortest.
        var said = await AskAsync(State(
            Jump("Omega", 40, "09:10:00"),
            """{"timestamp":"2026-12-01T09:20:00Z","event":"Docked","StationName":"Omega Port","StarSystem":"Omega"}""",
            Sightseeing(1, "Mira's Tour", "Gamma", "Alpha"),
            Transport(2, "Two Pilgrims", "Beta"),
            """{"timestamp":"2026-12-01T09:35:00Z","event":"Undocked","StationName":"Omega Port"}""",
            Jump("Home", 0)));

        Assert.Contains("1. See the sights at Alpha, 10.0 ly: Mira's Tour.", said);
        Assert.Contains("2. Hand in at Beta Port (Beta), 10.0 ly: Two Pilgrims.", said);
        Assert.Contains("3. See the sights at Gamma, 10.0 ly: Mira's Tour.", said);
        Assert.Contains("4. Hand in at Omega Port (Omega), 10.0 ly: Mira's Tour.", said);
    }

    [Fact]
    public async Task AScannedSightIsLeftOutAndEverySightReturnsOnceAllAreScanned()
    {
        string[] first = [Sightseeing(1, "Mira's Tour", "Alpha", "Beta"), Jump("Alpha", 10), BeaconScan()];

        var one = await AskAsync(State(first));

        Assert.DoesNotContain("sights at Alpha", one);
        Assert.Contains("1. See the sights at Beta, 10.0 ly: Mira's Tour.", one);
        Assert.Contains("2. Hand in at Home Port (Home), 20.0 ly: Mira's Tour.", one);

        var both = await AskAsync(State([.. first, Jump("Beta", 20, "09:50:00"), BeaconScan("09:55:00")]));

        Assert.Contains("See the sights at Alpha", both);
        Assert.Contains("See the sights at Beta", both);
    }

    [Fact]
    public async Task AScanBeforeTheAcceptOrOfAnotherKindLeavesTheSight()
    {
        var before = await AskAsync(State(Jump("Alpha", 10, "09:10:00"), BeaconScan("09:15:00"), DockedAtHome, Sightseeing(1, "Mira's Tour", "Alpha")));

        Assert.Contains("See the sights at Alpha", before);

        var other = State(Sightseeing(1, "Mira's Tour", "Alpha", "Beta"), Jump("Alpha", 10), BeaconScan(type: "$Datascan_ShipUplink;"));

        Assert.Equal(["Alpha", "Beta"], other.Missions.SightsLeft(other.Missions.For(1)!));
    }

    [Fact]
    public async Task ARedirectedMissionHasOnlyItsNewDestination()
    {
        var said = await AskAsync(State(
            Sightseeing(1, "Mira's Tour", "Alpha", "Beta"),
            """{"timestamp":"2026-12-01T09:46:00Z","event":"MissionRedirected","MissionID":1,"Name":"Mission_Sightseeing","NewDestinationStation":"Gamma Port","NewDestinationSystem":"Gamma","OldDestinationStation":"","OldDestinationSystem":"Alpha"}"""));

        Assert.Contains("1 stop, 30.0 ly.", said);
        Assert.Contains("1. Hand in at Gamma Port (Gamma), 30.0 ly: Mira's Tour.", said);
        Assert.DoesNotContain("sights", said);
    }

    [Fact]
    public async Task AMissionThatWouldBeLateIsMovedEarlier()
    {
        // At ten light years and five minutes a jump, Beta is ten minutes away directly and twenty by way of Left.
        var said = await AskAsync(State(Transport(1, "Six Tourists", "Left"), Transport(2, "Two Pilgrims", "Beta", "2026-12-01T10:12:00Z")));

        Assert.Contains("1. Hand in at Beta Port (Beta), 20.0 ly: Two Pilgrims.", said);
        Assert.Contains("2. Hand in at Left Port (Left), 30.0 ly: Six Tourists.", said);
        Assert.DoesNotContain("late", said);
    }

    [Fact]
    public async Task AMissionNoOrderDeliversInTimeIsRoutedAndNamed()
    {
        var said = await AskAsync(State(Transport(1, "Six Tourists", "Alpha"), Transport(2, "Two Pilgrims", "Gamma", "2026-12-01T10:05:00Z")));

        Assert.Contains("Hand in at Gamma Port", said);
        Assert.Contains("Expected late, at 5 minutes a jump: Two Pilgrims.", said);
    }

    [Fact]
    public async Task WithNoJumpRangeTheAnswerSaysExpiryIsIgnored()
    {
        var state = JournalScript.State(Login, DockedAtHome, Transport(1, "Six Tourists", "Alpha", "2026-12-01T10:01:00Z"));

        var said = await AskAsync(state);

        Assert.Contains("I don't know your ship's jump range, so the order does not allow for expiry.", said);
        Assert.DoesNotContain("Expected late", said);
    }

    [Fact]
    public async Task AnUnknownSystemGoesLastWithItsDistanceUnknown()
    {
        var said = await AskAsync(State(Transport(1, "Six Tourists", "Nowhere"), Transport(2, "Two Pilgrims", "Alpha")));

        Assert.Contains("2 stops, at least 10.0 ly.", said);
        Assert.Contains("2. Hand in at Nowhere Port (Nowhere), distance unknown: Six Tourists.", said);
    }

    [Fact]
    public async Task AMissionWithNoAcceptIsNamedAsLeftOut()
    {
        var said = await AskAsync(State(
            """{"timestamp":"2026-12-01T09:20:00Z","event":"Missions","Active":[{"MissionID":9,"Name":"Mission_PassengerVIP","PassengerMission":true,"Expires":90000}],"Failed":[],"Complete":[]}""",
            Transport(1, "Six Tourists", "Alpha")));

        Assert.Contains("You have two passenger missions, 1 stop", said);
        Assert.Contains("Left out, because the journal has not shown a destination: Mission_PassengerVIP.", said);
    }

    [Fact]
    public async Task ASightseeingMissionWithNoKnownIssuerSaysTheHandInIsMissing()
    {
        var said = await AskAsync(State(Jump("Left", -10, "09:10:00"), Sightseeing(1, "Mira's Tour", "Alpha")));

        Assert.Contains("1. See the sights at Alpha", said);
        Assert.Contains("The journal has not shown which station to return to, so the hand-in is left out for: Mira's Tour.", said);
    }

    [Fact]
    public async Task WithNoLivePassengerMissionsTheAnswerSaysSo()
    {
        const string None = "You have no passenger missions on your board.";
        var offer = new PassengerStopOffer();
        offer.Open("Alpha");

        Assert.Equal(None, await AskAsync(null, offer: offer));
        Assert.Null(offer.System);
        Assert.Equal(None, await AskAsync(State(Transport(1, "Six Tourists", "Alpha", "2026-12-01T09:59:00Z"))));
    }

    [Fact]
    public async Task WhenTheLookupFailsTheStopsAreListedByExpiry()
    {
        var said = await AskAsync(
            State(Transport(1, "Six Tourists", "Alpha"), Transport(2, "Two Pilgrims", "Gamma", "2026-12-01T11:00:00Z")),
            new FakeSystems { Fails = true });

        Assert.Contains("You have two passenger missions, 2 stops. Distances are not available, so the stops are listed by expiry:", said);
        Assert.Contains("1. Hand in at Gamma Port (Gamma): Two Pilgrims.", said);
        Assert.Contains("2. Hand in at Alpha Port (Alpha): Six Tourists.", said);
        Assert.DoesNotContain(" ly", said);
    }

    [Fact]
    public async Task AFirstStopInThisSystemIsNotOfferedForPlotting()
    {
        var offer = new PassengerStopOffer();

        var said = await AskAsync(State(Transport(1, "Six Tourists", "Home")), offer: offer);

        Assert.Contains("1. Hand in at Home Port (Home), 0.0 ly: Six Tourists.", said);
        Assert.Null(offer.System);
        Assert.DoesNotContain("plot the first", said);
    }

    [Theory]
    [InlineData("route my passenger missions")]
    [InlineData("best route for my passenger missions")]
    public void ThePhrasesReachTheRouteWithNoModel(string phrase)
    {
        var match = new KeywordRouter(TestSurface.For(new MemoryInstall()).Registry).MatchToolCommand(phrase);

        Assert.NotNull(match);
        Assert.Equal(MissionsCapability.Tool, match.ToolName);
        Assert.True(match.Arguments.TryGetBoolean("passenger_route", out var routing) && routing);
    }

    [Fact]
    public void TheOfferedPhrasesPlotTheStopUntilTheGamePlotsARoute()
    {
        var offer = new PassengerStopOffer();
        var router = new KeywordRouter(TestSurface.For(new MemoryInstall()).Registry, offer.Phrases);

        Assert.Empty(offer.Phrases());

        offer.Open("Alpha");

        foreach (var phrase in PassengerStopOffer.EveryPhrase)
        {
            var match = router.MatchToolCommand(phrase);

            Assert.Equal("plot_course", match?.ToolName);
            Assert.True(match!.Arguments.TryGetString("system", out var system));
            Assert.Equal("Alpha", system);
        }

        _ = new RouteCallout { PassengerStop = offer }
            .Examine(new CalloutContext(Now, false, null, GameStatus.Unknown, NavRoute.None, [JournalScript.EventOf("NavRoute", Now)]))
            .ToList();

        Assert.Null(offer.System);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AfterARestartTheScannedSightAndTheIssuingStationAreStillKnown(bool scanInALaterFile)
    {
        var state = Restarted(
            [Login, DockedAtHome, Sightseeing(1, "Mira's Tour", "Alpha", "Beta"), .. scanInALaterFile ? [] : new[] { Jump("Alpha", 10), BeaconScan() }],
            [Login, Jump("Alpha", 10, "09:42:00"), .. scanInALaterFile ? new[] { BeaconScan() } : []],
            [Login, Loadout, Jump("Alpha", 10, "09:50:00"), Snapshot]);

        Assert.Equal(new StationPlace("Home Port", "Home"), state.Missions.For(1)!.IssuedAt);

        var said = await AskAsync(state);

        Assert.DoesNotContain("sights at Alpha", said);
        Assert.Contains("1. See the sights at Beta, 10.0 ly: Mira's Tour.", said);
        Assert.Contains("2. Hand in at Home Port (Home), 20.0 ly: Mira's Tour.", said);
    }

    [Fact]
    public void AnotherCommandersScanDoesNotCountAfterARestart()
    {
        var state = Restarted(
            [Login, DockedAtHome, Sightseeing(1, "Mira's Tour", "Alpha", "Beta")],
            [Login.Replace("F1", "F2", StringComparison.Ordinal), Jump("Alpha", 10), BeaconScan()],
            [Login, Snapshot]);

        Assert.Equal(["Alpha", "Beta"], state.Missions.SightsLeft(state.Missions.For(1)!));
    }

    [Fact]
    public void AScanMadeBeforeTheOlderJournalsAreReadIsKept()
    {
        var state = Restarted(
            [Login, DockedAtHome, Sightseeing(1, "Mira's Tour", "Alpha", "Beta")],
            [Login, Snapshot, Jump("Beta", 20, "09:52:00"), BeaconScan("09:55:00")]);

        Assert.Equal(["Alpha"], state.Missions.SightsLeft(state.Missions.For(1)!));
    }

    [Fact]
    public void AnUndockedOrLaterStationIsNotTheIssuer()
    {
        var state = Restarted(
            [
                Login,
                DockedAtHome,
                """{"timestamp":"2026-12-01T09:10:00Z","event":"Undocked","StationName":"Home Port"}""",
                Jump("Gamma", 30, "09:15:00"),
                """{"timestamp":"2026-12-01T09:20:00Z","event":"Docked","StationName":"Gamma Port","StarSystem":"Gamma"}""",
                Sightseeing(1, "Mira's Tour", "Alpha", "Beta"),
                """{"timestamp":"2026-12-01T09:35:00Z","event":"Undocked","StationName":"Gamma Port"}""",
            ],
            [Login, Snapshot]);

        Assert.Equal(new StationPlace("Gamma Port", "Gamma"), state.Missions.For(1)!.IssuedAt);
    }

    private const string Snapshot = """{"timestamp":"2026-12-01T09:51:00Z","event":"Missions","Active":[{"MissionID":1,"Name":"Mission_Sightseeing","PassengerMission":true,"Expires":86400}],"Failed":[],"Complete":[]}""";

    /// <summary>The last session replayed live with the walk over every session offered late.</summary>
    private static CommanderGameState Restarted(params string[][] sessions)
    {
        var files = new MemoryFileSystem();
        var paths = new List<string>();

        for (var index = 0; index < sessions.Length; index++)
        {
            paths.Add(Path.Combine(Root, $"Journal.2026-12-01T09000{index}.01.log"));
            files.WriteText(paths[^1], string.Join('\n', sessions[index]) + "\n");
        }

        var recovered = MissionBackfill.FromHistory(
            paths, NullLogger.Instance, path => files.ReadText(path)?.Split('\n'), TestContext.Current.CancellationToken);

        var store = new GameStateStore { RestoreMissions = recovered.GetValueOrDefault };

        // The live journal has been read before the walk ends.
        foreach (var line in sessions[^1])
        {
            store.Apply(JournalScript.Parse(line));
        }

        store.RestoreLate();

        return store.Active!;
    }
}
