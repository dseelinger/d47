using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Conversation;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Powerplay;
using D47.Core.Tests.Journal;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Powerplay;

/// <summary>
/// The pledged Power's lists are fetched on the pool once the Power and system are known, again at a new cycle, after
/// moving an hour on, and after a failure; get_powerplay_orders answers from the snapshot without fetching.
/// </summary>
public sealed class PowerplayOrdersAreFetchedOffTheTickTests
{
    private const string Me = "Edmund Mahon";

    private const string Rival = "Aisling Duval";

    /// <summary>A Friday; the cycle started Thursday December 10, 2026 at 07:00 UTC.</summary>
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 12, 0, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset NextCycle = new(2026, 12, 17, 8, 0, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset Listed = Now.AddHours(-2);

    private readonly Queue<Func<Task>> _dispatched = new();

    private readonly List<string> _controlledAsked = [];
    private readonly List<DateTimeOffset> _since = [];

    private readonly List<(string Power, string System, double Reach)> _acquiringAsked = [];

    private readonly List<(string Power, string System, double Reach)> _rivalsAsked = [];

    private CommanderGameState? _state = JournalScript.Commander("F7", "Fixture", Pledge(Me), Jump("Sol", Now.AddHours(-1)));

    private IReadOnlyList<PowerSystem> _controlled = [Held("Deciat", 900, 100), Held("Ross 128", 50, 900)];

    private IReadOnlyList<PowerSystem> _acquiring = [Open("Wolf 359", 7.8, (Me, 0.4), (Rival, 0.2))];

    private IReadOnlyList<PowerSystem> _rivals = [];

    private bool _fail;

    private bool _rivalsFail;

    private static string Pledge(string power) =>
        $$"""{"timestamp":"2026-12-11T09:00:00Z","event":"Powerplay","Power":"{{power}}","Rank":8,"Merits":100}""";

    private static string Jump(string system, DateTimeOffset at, string extra = "") =>
        $$"""{"timestamp":"{{at.UtcDateTime:yyyy-MM-ddTHH:mm:ssZ}}","event":"FSDJump","StarSystem":"{{system}}","SystemAddress":{{system.Length}}{{extra}}}""";

    private static PowerSystem Held(string name, long undermining, long reinforcement) =>
        new(name, name.Length, null, Me, "Fortified", null, reinforcement, undermining, [Me], [], Listed);

    private static PowerSystem Open(string name, double distance, params (string Power, double Progress)[] progress) =>
        new(name, name.Length, distance, null, "Unoccupied", null, null, null, [.. progress.Select(p => p.Power)], [.. progress.Select(p => new PowerConflict(p.Power, p.Progress))], Listed);

    private static PowerSystem Theirs(string name, string state, double progress, double distance) =>
        new(name, name.Length, distance, Rival, state, progress, null, null, [Rival], [], Listed);

    private PowerplayOrdersWatch Watch() =>
        new(
            (power, since, _) =>
            {
                _controlledAsked.Add(power);
                _since.Add(since);

                return _fail ? throw new GalaxyUnavailableException("The Powerplay search did not answer.") : Task.FromResult(_controlled);
            },
            (power, system, reach, since, _) =>
            {
                _acquiringAsked.Add((power, system, reach));
                _since.Add(since);

                return Task.FromResult(_acquiring);
            },
            (power, system, reach, since, _) =>
            {
                _rivalsAsked.Add((power, system, reach));
                _since.Add(since);

                return _rivalsFail
                    ? Task.FromException<IReadOnlyList<PowerSystem>>(new GalaxyUnavailableException("The rival search did not answer."))
                    : Task.FromResult(_rivals);
            },
            () => _state,
            NullLogger<PowerplayOrdersWatch>.Instance)
        {
            Dispatch = _dispatched.Enqueue,
        };

    private void RunDispatched()
    {
        while (_dispatched.TryDequeue(out var work))
        {
            work().GetAwaiter().GetResult();
        }
    }

    private PowerplayOrdersWatch Fetched()
    {
        var watch = Watch();

        watch.Poll(Now);
        RunDispatched();
        watch.Poll(Now.AddSeconds(1));

        return watch;
    }

    private CapabilityRegistry Registry(PowerplayOrdersWatch? watch, DateTimeOffset now) =>
        CapabilityRegistry.Build([PowerplayCapability.Create(() => _state, now: () => now, orders: () => watch?.Snapshot)]);

    private ToolResult Ask(PowerplayOrdersWatch? watch, DateTimeOffset now) =>
        Registry(watch, now)
            .InvokeAsync(PowerplayCapability.OrdersTool, ToolArguments.Empty, TestContext.Current.CancellationToken, ToolCaller.Model)
            .GetAwaiter().GetResult();

    [Fact]
    public void TheFirstPollStartsAFetchAndReturnsWithoutIt()
    {
        var watch = Watch();

        watch.Poll(Now);

        Assert.Single(_dispatched);
        Assert.Empty(_controlledAsked);
        Assert.Empty(_acquiringAsked);
        Assert.Empty(_rivalsAsked);
        Assert.Null(watch.Snapshot!.ListsFetchedAt);
    }

    [Fact]
    public void TheRivalSearchRunsInTheDispatchedFetchCentredWhereTheAcquisitionSearchIs()
    {
        _rivals = [Theirs("Wyrd", "Fortified", 0.063, 12.5)];

        var watch = Fetched();
        var snapshot = watch.Snapshot!;

        Assert.Equal([(Me, "Sol", 100d)], _rivalsAsked);
        Assert.Equal(_rivals, snapshot.Rivals);
        Assert.Equal(
            [(OrderKind.Defend, "Deciat"), (OrderKind.Contest, "Wolf 359"), (OrderKind.Undermine, "Wyrd")],
            snapshot.Orders.Select(order => (order.Kind, order.System)));
    }

    [Fact]
    public void ARivalSearchThatFailsIsAFailedFetchThatKeepsTheOrdersFromBeforeIt()
    {
        _rivals = [Theirs("Wyrd", "Fortified", 0.063, 12.5)];

        var watch = Fetched();

        _rivals = [];
        _rivalsFail = true;
        watch.Poll(NextCycle);
        RunDispatched();
        watch.Poll(NextCycle.AddSeconds(1));

        var snapshot = watch.Snapshot!;

        Assert.Equal("The rival search did not answer.", snapshot.Failure);
        Assert.Equal(Now, snapshot.ListsFetchedAt);
        Assert.Equal("Wyrd", Assert.Single(snapshot.Rivals).Name);
        Assert.Equal(3, snapshot.Orders.Count);

        _rivalsFail = false;
        watch.Poll(NextCycle.AddMinutes(31));
        RunDispatched();
        watch.Poll(NextCycle.AddMinutes(32));

        Assert.Null(watch.Snapshot!.Failure);
        Assert.Empty(watch.Snapshot.Rivals);
        Assert.Equal(3, _rivalsAsked.Count);
    }

    [Fact]
    public void EachSearchAsksOnlyForRecordsSinceTheCycleStart()
    {
        Fetched();

        Assert.Equal(3, _since.Count);
        Assert.All(_since, since => Assert.Equal(PowerplayCapability.CycleStart(Now), since));
    }

    [Fact]
    public void TheFetchedListsAreRankedIntoOrders()
    {
        var watch = Fetched();
        var snapshot = watch.Snapshot!;

        Assert.Equal([Me], _controlledAsked);
        Assert.Equal([(Me, "Sol", 100d)], _acquiringAsked);
        Assert.Equal("Sol", snapshot.Around);
        Assert.Equal(Now, snapshot.ListsFetchedAt);
        Assert.Equal(Now.AddSeconds(1), snapshot.ComputedAt);
        Assert.Equal(
            [(OrderKind.Defend, "Deciat"), (OrderKind.Contest, "Wolf 359")],
            snapshot.Orders.Select(order => (order.Kind, order.System)));
    }

    [Fact]
    public void InOneSystemWithNoNewCycleAFetchFollowsAnHourAfterTheLastAndNotBefore()
    {
        var watch = Fetched();

        watch.Poll(Now.AddMinutes(59));

        Assert.Empty(_dispatched);

        watch.Poll(Now.AddHours(1));

        Assert.Single(_dispatched);
        RunDispatched();
        Assert.Equal(2, _controlledAsked.Count);
        Assert.Equal([(Me, "Sol", 100d), (Me, "Sol", 100d)], _acquiringAsked);
    }

    [Fact]
    public void ANewCycleFetchesAgain()
    {
        var watch = Fetched();

        watch.Poll(NextCycle);
        RunDispatched();

        Assert.Equal(2, _controlledAsked.Count);
    }

    [Fact]
    public void AChangedSystemFetchesAgainAnHourAfterTheLastFetchCentredOnTheNewSystem()
    {
        var watch = Fetched();

        _state!.Apply(JournalScript.Parse(Jump("Lave", Now.AddMinutes(10))));
        watch.Poll(Now.AddMinutes(30));

        Assert.Empty(_dispatched);

        watch.Poll(Now.AddHours(1));
        RunDispatched();
        watch.Poll(Now.AddHours(1).AddSeconds(1));

        Assert.Equal([(Me, "Sol", 100d), (Me, "Lave", 100d)], _acquiringAsked);
        Assert.Equal([(Me, "Sol", 100d), (Me, "Lave", 100d)], _rivalsAsked);
        Assert.Equal("Lave", watch.Snapshot!.Around);
    }

    [Fact]
    public void TheCommandersOwnReadingRanksAgainWithoutFetching()
    {
        var watch = Fetched();

        _state!.Apply(JournalScript.Parse(Jump(
            "Deciat",
            Now.AddMinutes(10),
            $$""","ControllingPower":"{{Me}}","PowerplayState":"Fortified","PowerplayStateReinforcement":2000,"PowerplayStateUndermining":900""")));
        watch.Poll(Now.AddMinutes(10));

        Assert.Empty(_dispatched);
        Assert.Single(_controlledAsked);
        Assert.Equal("Wolf 359", Assert.Single(watch.Snapshot!.Orders).System);
        Assert.Equal(Now.AddMinutes(10), watch.Snapshot.ComputedAt);
    }

    [Fact]
    public void AFailedFetchKeepsTheOrdersFromBeforeItAndRecordsTheReason()
    {
        var watch = Fetched();

        _fail = true;
        watch.Poll(NextCycle);
        RunDispatched();
        watch.Poll(NextCycle.AddSeconds(1));

        var snapshot = watch.Snapshot!;

        Assert.Equal(2, snapshot.Orders.Count);
        Assert.Equal(Now, snapshot.ListsFetchedAt);
        Assert.Equal("The Powerplay search did not answer.", snapshot.Failure);

        watch.Poll(NextCycle.AddMinutes(29));
        Assert.Empty(_dispatched);

        _fail = false;
        watch.Poll(NextCycle.AddMinutes(31));
        RunDispatched();
        watch.Poll(NextCycle.AddMinutes(32));

        Assert.Equal(3, _controlledAsked.Count);
        Assert.Null(watch.Snapshot!.Failure);
    }

    [Fact]
    public void AnAnswerForAPowerNoLongerCurrentIsDiscarded()
    {
        var watch = Watch();

        watch.Poll(Now);
        _state!.Apply(JournalScript.Parse(Pledge(Rival)));
        RunDispatched();
        watch.Poll(Now.AddSeconds(1));

        Assert.Equal(Rival, watch.Snapshot!.Power);
        Assert.Null(watch.Snapshot.ListsFetchedAt);
        Assert.Empty(watch.Snapshot.Orders);
    }

    [Fact]
    public void AnAnswerForACommanderNoLongerCurrentIsDiscarded()
    {
        var watch = Watch();

        watch.Poll(Now);
        _state = JournalScript.Commander("F8", "Other", Pledge(Me), Jump("Sol", Now.AddHours(-1)));
        RunDispatched();
        watch.Poll(Now.AddSeconds(1));

        Assert.Equal("F8", watch.Snapshot!.FrontierId);
        Assert.Null(watch.Snapshot.ListsFetchedAt);
    }

    [Fact]
    public void WithNoPledgeTheSnapshotIsNullAndNothingIsFetched()
    {
        _state = JournalScript.Commander("F7", "Fixture", Jump("Sol", Now.AddHours(-1)));
        var watch = Watch();

        watch.Poll(Now);
        watch.Poll(NextCycle);

        Assert.Null(watch.Snapshot);
        Assert.Empty(_dispatched);
    }

    [Fact]
    public void TheToolSaysWhenTheCommanderIsNotPledged()
    {
        _state = JournalScript.Commander("F7", "Fixture", Pledge(Me), """{"timestamp":"2026-12-11T09:30:00Z","event":"PowerplayLeave","Power":"Edmund Mahon"}""");

        var answer = Ask(null, Now);

        Assert.Contains("no Powerplay orders", answer.Content, StringComparison.Ordinal);
    }

    [Fact]
    public void TheToolSaysWhenNothingHasBeenFetchedYet()
    {
        var watch = Watch();

        watch.Poll(Now);

        Assert.Equal(
            $"Nothing has been fetched for {Me} yet. D47 fetches its systems once it knows the system you are in.",
            Ask(watch, Now).Content);
    }

    [Fact]
    public void TheToolSaysWhenThereIsNoOrder()
    {
        _controlled = [];
        _acquiring = [];

        var answer = Ask(Fetched(), Now);

        Assert.Equal($"{Me} has no orders from the systems reported this cycle.", answer.Spoken);
    }

    [Fact]
    public void TheReadingFoundAtTheFirstPollGivesNoOrderBecauseItsTimeIsUnknown()
    {
        _state = JournalScript.Commander(
            "F7",
            "Fixture",
            Pledge(Me),
            Jump("Deciat", Now.AddDays(-3), $$""","ControllingPower":"{{Me}}","PowerplayState":"Fortified","PowerplayStateReinforcement":900,"PowerplayStateUndermining":2000"""),
            """{"timestamp":"2026-12-11T11:59:00Z","event":"Music","MusicTrack":"Exploration"}""");
        _controlled = [];
        _acquiring = [];

        Assert.Empty(Fetched().Snapshot!.Orders);
    }

    [Fact]
    public void ThreeOrdersAreNamedAloudAndTheContentListsThemAllWithDistance()
    {
        _controlled = [Held("Deciat", 900, 100), Held("Ross 128", 800, 100), Held("Wyrd", 700, 100), Held("Alioth", 600, 100)];
        _acquiring = [Open("Wolf 359", 7.8, (Me, 0.4), (Rival, 0.2))];

        var answer = Ask(Fetched(), Now);

        Assert.Equal(
            $"{Me} has 5 orders. Defend Deciat: Undermining leads reinforcement by 800 this cycle. "
            + "Defend Ross 128: Undermining leads reinforcement by 700 this cycle. "
            + "Defend Wyrd: Undermining leads reinforcement by 600 this cycle. And 2 more.",
            answer.Spoken);
        Assert.Contains("4. Defend Alioth: Undermining leads reinforcement by 500 this cycle.", answer.Content, StringComparison.Ordinal);
        Assert.Contains($"5. Contest Wolf 359 (7.8 ly from Sol): {Me} leads {Rival}, 40% to 20%. At these figures it stays Unoccupied at the cycle end, and the progress carries into the next cycle.", answer.Content, StringComparison.Ordinal);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(answer.Content, "most undermined systems"));
        Assert.Contains(
            $"The orders come from {Me}'s 100 most undermined systems, and from the unoccupied systems it is acquiring and the systems other Powers control within 100 ly of Sol.",
            answer.Content,
            StringComparison.Ordinal);
    }

    [Fact]
    public void AfterAFailedFetchTheToolGivesTheReasonThenTheOlderOrders()
    {
        var watch = Fetched();

        _fail = true;
        watch.Poll(NextCycle);
        RunDispatched();
        watch.Poll(NextCycle.AddSeconds(1));

        var answer = Ask(watch, NextCycle.AddMinutes(1));

        Assert.StartsWith(
            "The last fetch failed: The Powerplay search did not answer. These orders are from the lists fetched 2026-12-11 12:00 UTC.\n",
            answer.Content,
            StringComparison.Ordinal);
        Assert.Contains("Defend Deciat", answer.Content, StringComparison.Ordinal);
        Assert.StartsWith("The last fetch failed: The Powerplay search did not answer. These orders are from lists fetched 5 days ago.", answer.Spoken, StringComparison.Ordinal);
    }

    [Fact]
    public void AnUndermineOrderIsSaidWithItsDistanceFromTheRivalList()
    {
        _controlled = [];
        _acquiring = [];
        _rivals = [Theirs("Wyrd", "Fortified", 0.063, 12.5)];

        var answer = Ask(Fetched(), Now);

        Assert.StartsWith($"{Me} has 1 order. Undermine Wyrd: {Rival} controls it as a Fortified system.", answer.Spoken, StringComparison.Ordinal);
        Assert.Contains($"1. Undermine Wyrd (12.5 ly from Sol): {Rival} controls it", answer.Content, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("what are my powerplay orders")]
    [InlineData("powerplay orders")]
    [InlineData("what does my power need")]
    public void TheQuestionReachesTheToolWithoutTheModel(string said)
    {
        var match = new KeywordRouter(Registry(null, Now)).MatchToolCommand(said);

        Assert.NotNull(match);
        Assert.Equal(PowerplayCapability.OrdersTool, match.ToolName);
    }
}
