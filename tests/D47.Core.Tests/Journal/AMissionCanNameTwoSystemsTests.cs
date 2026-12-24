using System.Globalization;
using System.Text.Json;
using D47.Core.Adventures;
using D47.Core.Callouts;
using D47.Core.Capabilities.Builtin;
using D47.Core.Journal;
using D47.Core.Tests.Knowledge;
using D47.Core.Web;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Journal;

/// <summary>A sightseeing mission whose <c>DestinationSystem</c> joins two systems with a separator token goes to both.</summary>
public sealed class AMissionCanNameTwoSystemsTests
{
    private const string Both = "Alpha$MISSIONUTIL_MULTIPLE_FINAL_SEPARATOR;Beta";

    private const long Id = 7;

    private static readonly DateTimeOffset Now = At("2026-09-30T10:00:00Z");

    [Theory]
    [InlineData(Both, new[] { "Alpha", "Beta" })]
    [InlineData("Alpha$MISSIONUTIL_MULTIPLE_INNER_SEPARATOR;Beta$MISSIONUTIL_MULTIPLE_FINAL_SEPARATOR;Gamma", new[] { "Alpha", "Beta", "Gamma" })]
    [InlineData("Alpha", new[] { "Alpha" })]
    [InlineData("", new string[0])]
    public void TheSystemsAreSplitInOrder(string field, string[] systems)
    {
        Assert.Equal(systems, State(Accept(field)).Missions.For(Id)!.DestinationSystems);
    }

    [Fact]
    public void TheSpokenBoardSaysBothNames()
    {
        var said = MissionsCapability.Describe(State(Accept(Both)), Now);

        Assert.Equal("You have one mission. First, See the sights, to Alpha and Beta, 2 hours left.", said.Split(" No reward")[0]);
    }

    [Fact]
    public void NoTextMadeFromTheMissionCarriesTheToken()
    {
        var state = State(Accept(Both));
        var snapshot = WebSnapshotBuilder.Build(state, new WebSnapshotStores(), "elite", null, TimeZoneInfo.Utc, Now);
        var situation = Situation.Describe(state, now: Now);

        Assert.Equal("Alpha and Beta", Assert.Single(snapshot.Missions!).DestinationSystem);
        Assert.Contains("to Alpha and Beta", situation, StringComparison.Ordinal);
        Assert.DoesNotContain("MISSIONUTIL", situation, StringComparison.Ordinal);
        Assert.DoesNotContain("MISSIONUTIL", JsonSerializer.Serialize(snapshot), StringComparison.Ordinal);
    }

    [Fact]
    public void TheNextSystemIsTheFirstTheCommanderIsNotIn()
    {
        var mission = State(Accept(Both)).Missions.For(Id)!;

        Assert.Equal("Alpha", mission.NextSystemFrom("Sol"));
        Assert.Equal("Beta", mission.NextSystemFrom("Alpha"));
        Assert.Equal("Alpha", mission.NextSystemFrom("Beta"));
    }

    [Fact]
    public void OneMissionIsBoundForTwoSystems()
    {
        Assert.Equal(
            "You have 1 active mission bound for 2 systems.",
            AstrometricsCapability.DescribeMissionDestinations(State(Accept(Both)).Missions));
    }

    [Fact]
    public void ARedirectLeavesTheOneNewDestination()
    {
        var mission = State(
            Accept(Both),
            """{ "timestamp":"2026-09-30T09:50:00Z", "event":"MissionRedirected", "MissionID":7, "NewDestinationSystem":"Home System", "NewDestinationStation":"Home Port" }""")
            .Missions.For(Id)!;

        Assert.Equal(["Home System"], mission.DestinationSystems);
        Assert.Equal("Home Port, Home System", mission.Destination);
    }

    [Fact]
    public void AMissionRecoveredFromOlderJournalsHasBothSystems()
    {
        var live = MissionBoard.Empty.Apply(Event(
            """{ "timestamp":"2026-09-30T09:59:00Z", "event":"Missions", "Active":[ { "MissionID":7, "Name":"Mission_Sightseeing", "PassengerMission":true, "Expires":3600 } ], "Failed":[], "Complete":[] }"""));

        var merged = State(Accept(Both)).Missions.With(live);

        Assert.Equal(["Alpha", "Beta"], merged.For(Id)!.DestinationSystems);
    }

    [Theory]
    [InlineData("Alpha")]
    [InlineData("Beta")]
    public void AStoryStepToTheDestinationCompletesInEitherSystem(string arrived)
    {
        var accepted = At("2026-09-30T09:00:00Z");
        var route = Adventures.AdventureFixtures.LanternRoute(accepted);
        var steps = new[] { TriggerKind.MissionTaken, TriggerKind.MissionDestination, TriggerKind.MissionComplete }
            .Select(kind => new BeatStep { Trigger = new AdventureTrigger { Kind = kind, Handle = "tour" } });
        var standing = AdventureFold.Start(route with { Beats = [route.Beats[0] with { Steps = [.. steps] }] });

        standing = AdventureFold.Apply(standing, Event(Accept(Both)));
        Assert.Equal(1, standing.CurrentStep);

        standing = AdventureFold.Apply(standing, Jump("Sol"));
        Assert.Equal(1, standing.CurrentStep);

        Assert.Equal(2, AdventureFold.Apply(standing, Jump(arrived)).CurrentStep);
    }

    [Theory]
    [InlineData(100, 400, "Beta is about 40 jumps. That's tight for a 2-hour deadline.")]
    [InlineData(400, 100, "Alpha is about 40 jumps. That's tight for a 2-hour deadline.")]
    [InlineData(400, null, "Alpha is about 40 jumps. That's tight for a 2-hour deadline.")]
    [InlineData(100, 50, null)]
    public async Task TheTripWarningUsesTheFurthestSystem(int alpha, int? beta, string? warning)
    {
        var dispatched = new List<Func<Task>>();
        var galaxy = new Distances(new Dictionary<string, double?> { ["Alpha"] = alpha, ["Beta"] = beta });
        var callout = new MissionCallout { Galaxy = () => galaxy, Dispatch = dispatched.Add };
        var state = State(
            """{ "timestamp":"2026-09-30T09:20:00Z", "event":"Loadout", "Ship":"python", "ShipID":1, "MaxJumpRange":10.0 }""",
            Accept(Both));

        Assert.Empty(Examine(callout, state, Event(Accept(Both))));
        await Assert.Single(dispatched)();

        Assert.Equal(warning, Examine(callout, state).SingleOrDefault()?.Text);
    }

    private sealed class Distances(Dictionary<string, double?> to) : StubGalaxyService
    {
        public override Task<double?> DistanceAsync(string from, string destination, CancellationToken cancellationToken) =>
            Task.FromResult(to[destination]);
    }

    private static List<Announcement> Examine(MissionCallout callout, CommanderGameState state, params JournalEvent[] events) =>
        [.. callout.Examine(new CalloutContext(Now, false, state, GameStatus.Unknown, NavRoute.None, events))];

    private static CommanderGameState State(params string[] lines)
    {
        var store = new GameStateStore();
        store.Apply(Event("""{ "timestamp":"2026-09-30T09:00:00Z", "event":"LoadGame", "FID":"F100", "Commander":"Fixture" }"""));
        store.Apply(Event("""{ "timestamp":"2026-09-30T09:00:05Z", "event":"Location", "StarSystem":"Sol", "Docked":false }"""));

        foreach (var line in lines)
        {
            store.Apply(Event(line));
        }

        return store.Active!;
    }

    private static string Accept(string system) =>
        $$"""{ "timestamp":"2026-09-30T09:30:00Z", "event":"MissionAccepted", "Faction":"Party of Yoru", "Name":"Mission_Sightseeing", "LocalisedName":"See the sights", "DestinationSystem":"{{system}}", "Expiry":"2026-09-30T12:00:00Z", "MissionID":7 }""";

    private static JournalEvent Jump(string system) =>
        Event($$"""{ "timestamp":"2026-09-30T09:40:00Z", "event":"FSDJump", "StarSystem":"{{system}}", "SystemAddress":1 }""");

    private static JournalEvent Event(string line)
    {
        Assert.True(JournalEvent.TryParse(line, NullLogger.Instance, out var journalEvent));
        return journalEvent!;
    }

    private static DateTimeOffset At(string timestamp) => DateTimeOffset.Parse(timestamp, CultureInfo.InvariantCulture);
}
