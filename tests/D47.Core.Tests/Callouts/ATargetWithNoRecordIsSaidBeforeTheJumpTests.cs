using D47.Core.Audio;
using D47.Core.Callouts;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Tests.Journal;
using Microsoft.Extensions.Logging;
using Xunit;

namespace D47.Core.Tests.Callouts;

/// <summary>A targeted system Spansh has no record of is said before the jump, once per session (#2917).</summary>
public class ATargetWithNoRecordIsSaidBeforeTheJumpTests
{
    private const long Here = 1_000_100;
    private const long Target = 2_000_200;
    private const long Other = 3_000_300;

    private const string Location = """
        {"timestamp":"3311-04-02T08:00:00Z","event":"Location","StarSystem":"Outback","SystemAddress":1000100,"Population":0}
        """;

    private const string PopulatedLocation = """
        {"timestamp":"3311-04-02T08:00:00Z","event":"Location","StarSystem":"Outback","SystemAddress":1000100,"Population":25000}
        """;

    private const string TargetEvent = """
        {"timestamp":"3311-04-02T09:00:00Z","event":"FSDTarget","Name":"Faraway","SystemAddress":2000200,"StarClass":"M","RemainingJumpsInRoute":2}
        """;

    private const string OtherTarget = """
        {"timestamp":"3311-04-02T09:01:00Z","event":"FSDTarget","Name":"Elsewhere","SystemAddress":3000300,"StarClass":"K","RemainingJumpsInRoute":1}
        """;

    private const string JumpToTarget = """
        {"timestamp":"3311-04-02T09:02:00Z","event":"StartJump","JumpType":"Hyperspace","StarSystem":"Faraway","SystemAddress":2000200,"StarClass":"M"}
        """;

    private const string JumpToOther = """
        {"timestamp":"3311-04-02T09:02:00Z","event":"StartJump","JumpType":"Hyperspace","StarSystem":"Elsewhere","SystemAddress":3000300,"StarClass":"K"}
        """;

    private sealed class FakeSystems : IStarSystemService
    {
        public HashSet<long> Recorded { get; } = [];

        public Dictionary<long, SystemSurvey> Surveys { get; } = [];

        public List<long> Asked { get; } = [];

        public Exception? Throws { get; init; }

        public Task<SystemSurvey?> SurveyAsync(long systemAddress, CancellationToken cancellationToken)
        {
            Asked.Add(systemAddress);
            if (Throws is { } ex)
            {
                throw ex;
            }

            if (Surveys.TryGetValue(systemAddress, out var survey))
            {
                return Task.FromResult<SystemSurvey?>(survey);
            }

            return Task.FromResult(Recorded.Contains(systemAddress) ? new SystemSurvey("Faraway", 12, 12, 0) : null);
        }

        public Task<StarSystemProfile?> ProfileAsync(long systemAddress, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<SystemNameMatch>> MatchNamesAsync(string typed, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<SystemNameMatch>> PrefixNamesAsync(string typed, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<PowerplayNeighbourhood> PowerplayNearAsync(string system, double lightYears, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private sealed class ListLogger : ILogger<UnrecordedTargetCallout>
    {
        public List<LogLevel> Levels { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Levels.Add(logLevel);
    }

    private static UnrecordedTargetCallout Callout(IStarSystemService systems, bool noRecord, bool unscanned)
    {
        var callout = Callout(systems);
        callout.SaysNoRecord = () => noRecord;
        callout.SaysUnscanned = () => unscanned;
        return callout;
    }

    private static CommanderGameState Commander(string location = Location) => JournalScript.State(
    [
        """{"timestamp":"2026-08-16T09:00:00Z","event":"Commander","FID":"F1","Name":"Fixture"}""",
        location,
    ]);

    private static UnrecordedTargetCallout Callout(IStarSystemService? systems, ILogger<UnrecordedTargetCallout>? logger = null, params long[] visited) =>
        new(logger ?? new ListLogger())
        {
            StarSystems = () => systems,
            Visited = address => visited.Contains(address),
            Dispatch = work => work().GetAwaiter().GetResult(),
        };

    private static List<Announcement> Tick(UnrecordedTargetCallout callout, CommanderGameState state, bool priming, params string[] events) =>
        [.. callout.Examine(new CalloutContext(
            DateTimeOffset.UnixEpoch, priming, state, GameStatus.Unknown, NavRoute.None, [.. events.Select(JournalScript.Parse)]))];

    private static List<Announcement> Tick(UnrecordedTargetCallout callout, CommanderGameState state, params string[] events) =>
        Tick(callout, state, false, events);

    [Fact]
    public void ATargetWithNoRecordIsSaidWithTheCue()
    {
        var callout = Callout(new FakeSystems());

        var said = Assert.Single(Tick(callout, Commander(), TargetEvent));

        Assert.Equal("Next jump: undiscovered system.", said.Text);
        Assert.Equal($"unrecorded-target.{Target}", said.Key);
        Assert.Equal(AlertCue.NoRecord, said.Cue);
        Assert.Equal(CalloutUrgency.Routine, said.Urgency);
    }

    [Fact]
    public void ATargetOnRecordIsSilent()
    {
        var systems = new FakeSystems();
        systems.Recorded.Add(Target);

        Assert.Empty(Tick(Callout(systems), Commander(), TargetEvent));
        Assert.Equal([Target], systems.Asked);
    }

    [Fact]
    public void TheSameTargetTwiceIsAskedOnce()
    {
        var systems = new FakeSystems();
        var callout = Callout(systems);
        var state = Commander();

        Assert.Single(Tick(callout, state, TargetEvent));
        Assert.Empty(Tick(callout, state, TargetEvent));
        Assert.Equal([Target], systems.Asked);
    }

    [Fact]
    public void ATargetFromAPopulatedSystemIsNotAsked()
    {
        var systems = new FakeSystems();

        Assert.Empty(Tick(Callout(systems), Commander(PopulatedLocation), TargetEvent));
        Assert.Empty(systems.Asked);
    }

    [Fact]
    public void ATargetInTheVisitedStarsFileIsNotAskedAboutOnSpansh()
    {
        var systems = new FakeSystems();

        Assert.Empty(Tick(Callout(systems, visited: Target), Commander(), TargetEvent));
        Assert.Empty(systems.Asked);
    }

    [Fact]
    public void ATargetJumpedToThisSessionIsNotAsked()
    {
        var systems = new FakeSystems();
        var callout = Callout(systems);
        const string arrived = """{"timestamp":"3311-04-02T07:00:00Z","event":"FSDJump","StarSystem":"Faraway","SystemAddress":2000200}""";

        Tick(callout, Commander(), true, arrived);

        Assert.Empty(Tick(callout, Commander(), TargetEvent));
        Assert.Empty(systems.Asked);
    }

    [Fact]
    public async Task AnAnswerAfterTheTargetChangedIsDropped()
    {
        var systems = new FakeSystems();
        systems.Recorded.Add(Other);
        var callout = Callout(systems);
        var queued = new List<Func<Task>>();
        callout.Dispatch = queued.Add;
        var state = Commander();

        Assert.Empty(Tick(callout, state, TargetEvent));
        Assert.Empty(Tick(callout, state, OtherTarget));

        foreach (var work in queued)
        {
            await work();
        }

        Assert.Empty(Tick(callout, state));
        Assert.Empty(Tick(callout, state, TargetEvent));
        Assert.Equal([Target, Other], systems.Asked);
    }

    [Fact]
    public async Task AnAnswerAfterTheJumpBeganIsDropped()
    {
        var callout = Callout(new FakeSystems());
        var queued = new List<Func<Task>>();
        callout.Dispatch = queued.Add;
        var state = Commander();

        Assert.Empty(Tick(callout, state, TargetEvent));
        Assert.Empty(Tick(callout, state, JumpToTarget));
        await queued[0]();

        Assert.Empty(Tick(callout, state));
    }

    [Fact]
    public void ATargetWrittenInTheTunnelIsTheHopAfterThisJump()
    {
        var callout = Callout(new FakeSystems());

        var said = Assert.Single(Tick(callout, Commander(), JumpToOther, TargetEvent));

        Assert.Equal("After this jump: undiscovered system.", said.Text);
    }

    [Fact]
    public void ATargetSeenWhilePrimingIsNotAsked()
    {
        var systems = new FakeSystems();
        var callout = Callout(systems);

        Assert.Empty(Tick(callout, Commander(), true, TargetEvent));
        Assert.Empty(Tick(callout, Commander()));
        Assert.Empty(systems.Asked);
    }

    [Fact]
    public void ALookupThatThrowsSaysNothingAndLogsAWarning()
    {
        var logger = new ListLogger();
        var callout = Callout(new FakeSystems { Throws = new HttpRequestException("down") }, logger);
        var state = Commander();

        Assert.Empty(Tick(callout, state, TargetEvent));
        Assert.Empty(Tick(callout, state));
        Assert.Contains(LogLevel.Warning, logger.Levels);
    }

    [Fact]
    public void WithoutAStarSystemServiceNothingIsAsked()
    {
        Assert.Empty(Tick(Callout(null), Commander(), TargetEvent));
    }

    private static FakeSystems Holding(SystemSurvey survey)
    {
        var systems = new FakeSystems();
        systems.Surveys[Target] = survey;
        return systems;
    }

    [Theory]
    [InlineData(0, null, "Next system has unscanned bodies.")]
    [InlineData(0, 28, "Next system has 28 unscanned bodies.")]
    [InlineData(5, null, "Next system has unscanned bodies.")]
    [InlineData(3, 28, "Next system has 25 unscanned bodies.")]
    [InlineData(27, 28, "Next system has 1 unscanned body.")]
    public void ARecordWithoutAFullScanIsSaidWithNoCue(int known, int? count, string line)
    {
        var callout = Callout(Holding(new SystemSurvey("Faraway", count, known, 0)), noRecord: true, unscanned: true);

        var said = Assert.Single(Tick(callout, Commander(), TargetEvent));

        Assert.Equal(line, said.Text);
        Assert.Equal($"unscanned-target.{Target}", said.Key);
        Assert.Null(said.Cue);
        Assert.Equal(CalloutUrgency.Routine, said.Urgency);
    }

    [Fact]
    public void ARecordWhoseKnownBodiesReachTheCountIsSilent()
    {
        var callout = Callout(Holding(new SystemSurvey("Faraway", 28, 28, 0)), noRecord: true, unscanned: true);

        Assert.Empty(Tick(callout, Commander(), TargetEvent));
    }

    [Fact]
    public void APopulatedRecordIsSilent()
    {
        var callout = Callout(Holding(new SystemSurvey("Faraway", null, 2, 5000)), noRecord: true, unscanned: true);

        Assert.Empty(Tick(callout, Commander(), TargetEvent));
    }

    [Fact]
    public void ARecordWithoutAFullScanIsSaidWhileAJumpIsUnderWay()
    {
        var callout = Callout(Holding(new SystemSurvey("Faraway", 28, 3, 0)), noRecord: true, unscanned: true);

        var said = Assert.Single(Tick(callout, Commander(), JumpToOther, TargetEvent));

        Assert.Equal("The system after this jump has 25 unscanned bodies.", said.Text);
    }

    [Fact]
    public void ARecordWithoutAFullScanIsSaidOnceWhenBothRowsAreOn()
    {
        var systems = Holding(new SystemSurvey("Faraway", null, 2, 0));
        var callout = Callout(systems, noRecord: true, unscanned: true);
        var state = Commander();

        Assert.Single(Tick(callout, state, TargetEvent));
        Assert.Empty(Tick(callout, state, TargetEvent));
        Assert.Equal([Target], systems.Asked);
    }

    [Fact]
    public void WithTheUnscannedRowOffARecordWithoutAFullScanIsSilentAndNoRecordIsStillSaid()
    {
        var partial = Holding(new SystemSurvey("Faraway", 28, 3, 0));

        Assert.Empty(Tick(Callout(partial, noRecord: true, unscanned: false), Commander(), TargetEvent));

        var said = Assert.Single(Tick(Callout(new FakeSystems(), noRecord: true, unscanned: false), Commander(), TargetEvent));
        Assert.Equal("Next jump: undiscovered system.", said.Text);
    }

    [Fact]
    public void WithTheNoRecordRowOffNoRecordIsSilentAndAPartialRecordIsStillSaid()
    {
        Assert.Empty(Tick(Callout(new FakeSystems(), noRecord: false, unscanned: true), Commander(), TargetEvent));

        var said = Assert.Single(Tick(Callout(Holding(new SystemSurvey("Faraway", 28, 3, 0)), noRecord: false, unscanned: true), Commander(), TargetEvent));
        Assert.Equal("Next system has 25 unscanned bodies.", said.Text);
    }

    [Fact]
    public void WithBothRowsOffNothingIsAsked()
    {
        var systems = new FakeSystems();

        Assert.Empty(Tick(Callout(systems, noRecord: false, unscanned: false), Commander(), TargetEvent));
        Assert.Empty(systems.Asked);
    }
}
