using D47.Core.Callouts;
using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Powerplay;
using D47.Core.Storage;
using D47.Core.Tests.Journal;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Powerplay;

/// <summary>The handler explains the recorded assignments once after a reading, from stored fields and the activities table.</summary>
public sealed class ThePowerplayHandlerExplainsTheWeeksAssignmentsTests
{
    private const string Me = "Li Yong-Rui";

    private static readonly DateTimeOffset Now = new(2026, 12, 11, 12, 0, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset ThisCycle = new(2026, 12, 10, 7, 0, 0, TimeSpan.Zero);

    private readonly PowerplayAssignmentStore _assignments =
        new("powerplay-assignments.json", new MemoryFileSystem(), NullLogger<PowerplayAssignmentStore>.Instance);

    private readonly PowerplayOrderStore _orders =
        new("powerplay-order.json", new MemoryFileSystem(), NullLogger<PowerplayOrderStore>.Instance);

    private readonly PowerplayHandlerCallout _handler;

    private readonly CommanderGameState _state = JournalScript.Commander(
        "F7",
        "Fixture",
        $$"""{"timestamp":"2026-11-20T09:00:00Z","event":"Powerplay","Power":"{{Me}}","Rank":8,"Merits":100}""");

    private PowerplayOrdersSnapshot? _snapshot;

    private DateTimeOffset _clock = Now;

    public ThePowerplayHandlerExplainsTheWeeksAssignmentsTests()
    {
        _handler = new PowerplayHandlerCallout(new NearbyFight())
        {
            Store = _orders,
            Assignments = _assignments,
            Orders = () => _snapshot,
        };
    }

    private List<Announcement> Examine(bool priming = false, StatusFlags flags = StatusFlags.Docked) =>
        [.. _handler.Examine(new CalloutContext(_clock, priming, _state, new GameStatus { Flags = flags }, NavRoute.None, []))];

    private void Started()
    {
        Examine(priming: true);
        Assert.Empty(Examine());
    }

    private void Record(
        int row,
        string activity,
        long target,
        long progress,
        PowerplayTarget? type = null,
        string? system = null,
        PowerplaySystemReading? standing = null,
        DateTimeOffset? at = null) =>
        Assert.True(_assignments.Record(
            "F7",
            PowerplayCapability.CycleStart(at ?? _clock),
            new PowerplayAssignment(row, activity, type, system, target, progress, at ?? _clock, standing)));

    private Announcement Explained()
    {
        _clock = _clock.AddSeconds(15);

        return Assert.Single(Examine());
    }

    [Fact]
    public void AReadingIsExplainedOnceFifteenSecondsAfterTheLastRow()
    {
        Started();
        Record(1, "exobiology-data", 10, 3, PowerplayTarget.Reinforcement);
        _clock = _clock.AddSeconds(10);
        Record(2, "power-kills", 20, 20, PowerplayTarget.Undermining);
        _clock = _clock.AddSeconds(14);

        Assert.Empty(Examine());

        _clock = _clock.AddSeconds(1);

        var said = Assert.Single(Examine());

        Assert.Equal(PowerplayHandlerCallout.AssignmentsKey, said.Key);
        Assert.Equal(HandlerBeat.Assignments, said.Handler!.Beat);
        Assert.Equal(
            [
                "There are 2 Powerplay assignments this cycle.",
                "Sell exobiology data: Sell exobiology data at Vista Genomics in the system. "
                    + "It counts in any system Li Yong-Rui is reinforcing. That strengthens Li Yong-Rui's control. Progress is 3 of 10.",
                "Power kills: " + PowerplayActivities.All.First(a => a.Id == "power-kills" && a.Target == PowerplayTarget.Undermining).Does
                    + " It counts in any system a rival controls. That weakens a rival's control of it. Progress is 20 of 20.",
            ],
            said.Handler.Facts);
        Assert.Empty(Examine());

        _clock = _clock.AddMinutes(5);

        Assert.Empty(Examine());
    }

    [Fact]
    public void UnfinishedAssignmentsComeFirstThreeAreNamedAndTheRestCounted()
    {
        Started();
        Record(1, "exobiology-data", 10, 10, PowerplayTarget.Reinforcement);
        Record(2, "bounty-hunting", 5_000_000, 100, PowerplayTarget.Undermining);
        Record(3, "salvage", 8, 8, PowerplayTarget.Reinforcement);
        Record(4, "sell-mined", 40, 1, PowerplayTarget.Acquisition);
        Record(5, "cartography-data", 6, 0, PowerplayTarget.Reinforcement);

        var facts = Explained().Handler!.Facts;

        Assert.Equal("There are 5 Powerplay assignments this cycle.", facts[0]);
        Assert.StartsWith("Bounty hunting:", facts[1], StringComparison.Ordinal);
        Assert.EndsWith("Progress is 100 of 5,000,000 credits.", facts[1], StringComparison.Ordinal);
        Assert.StartsWith("Sell mined commodities:", facts[2], StringComparison.Ordinal);
        Assert.StartsWith("Sell cartography data:", facts[3], StringComparison.Ordinal);
        Assert.Equal("2 more are not covered here.", facts[4]);
    }

    [Fact]
    public void AChangeInProgressAloneDoesNotRepeatButAChangeOfActivityOrPlaceDoes()
    {
        Started();
        Record(1, "exobiology-data", 10, 3, PowerplayTarget.Reinforcement);
        Record(2, "salvage", 8, 1, system: "Sol");
        Explained();

        _clock = _clock.AddMinutes(10);
        Record(1, "exobiology-data", 10, 7, PowerplayTarget.Reinforcement);
        Record(2, "salvage", 8, 5, system: "Sol");
        _clock = _clock.AddSeconds(20);

        Assert.Empty(Examine());

        Record(2, "salvage", 8, 5, system: "Alpha Centauri");
        Assert.Single(Explained().Handler!.Facts, fact => fact.Contains("Alpha Centauri", StringComparison.Ordinal));

        Record(1, "cartography-data", 10, 7, PowerplayTarget.Reinforcement);
        Assert.Contains(Explained().Handler!.Facts, fact => fact.StartsWith("Sell cartography data:", StringComparison.Ordinal));

        Record(1, "cartography-data", 10, 7, PowerplayTarget.Acquisition);
        Explained();
    }

    [Fact]
    public void ANamedSystemIsSaidWithItsStateControllerAndAgeAndWhyFollowsFromWhoControlsIt()
    {
        Started();
        Record(1, "exobiology-data", 10, 3, system: "Sol", standing: new PowerplaySystemReading(Me, "Fortified", Now.AddHours(-2)));
        Record(2, "power-kills", 10, 3, system: "Lave", standing: new PowerplaySystemReading("Zemina Torval", "Exploited", Now.AddHours(-2)));
        Record(3, "sell-mined", 10, 3, system: "Deciat", standing: new PowerplaySystemReading(null, null, Now.AddHours(-2)));

        var facts = Explained().Handler!.Facts;

        Assert.Contains("It counts in Sol, which is Fortified and controlled by Li Yong-Rui, as read today. That strengthens Li Yong-Rui's control.", facts[1], StringComparison.Ordinal);
        Assert.Contains("It counts in Lave, which is Exploited and controlled by Zemina Torval, as read today. That weakens Zemina Torval's control of it.", facts[2], StringComparison.Ordinal);
        Assert.Contains("It counts in Deciat, which no Power controls, as read today. That builds Li Yong-Rui's claim.", facts[3], StringComparison.Ordinal);
    }

    [Fact]
    public void ASystemWhoseStateCouldNotBeReadIsSaidByNameAloneWithNoWhy()
    {
        Started();
        Record(1, "exobiology-data", 10, 3, system: "Sol");

        var fact = Explained().Handler!.Facts[1];

        Assert.Contains("It counts in Sol.", fact, StringComparison.Ordinal);
        Assert.DoesNotContain("That ", fact, StringComparison.Ordinal);
    }

    [Fact]
    public void ARowWithNoEntryIsSaidAsOneWithItsProgress()
    {
        Started();
        Record(1, PowerplayAssignmentStore.Other, 12, 4, PowerplayTarget.Reinforcement);

        Assert.Equal("An assignment D47 has no entry for, 4 of 12.", Explained().Handler!.Facts[1]);
    }

    [Fact]
    public void AnAssignmentInTheSystemOfAnOrderAddsThatItIsOnYourOrders()
    {
        Started();
        _snapshot = new PowerplayOrdersSnapshot(
            "F7",
            Me,
            "Sol",
            [],
            [],
            Now,
            [new PowerplayOrder(OrderKind.Defend, "Sol", 3, "Why.", null, Now, false)],
            Now,
            null,
            null);
        Record(1, "exobiology-data", 10, 3, system: "Sol", standing: new PowerplaySystemReading(Me, "Fortified", Now));
        Record(2, "salvage", 10, 3, system: "Lave", standing: new PowerplaySystemReading(Me, "Fortified", Now));

        var facts = Explained().Handler!.Facts;

        Assert.Contains("That system is also on your orders.", facts[1], StringComparison.Ordinal);
        Assert.DoesNotContain("on your orders", facts[2], StringComparison.Ordinal);
    }

    [Fact]
    public void NoTextFromThePictureReachesTheBrief()
    {
        Started();
        Record(1, "exobiology-data", 10, 3, system: "Sol", standing: new PowerplaySystemReading(Me, "Fortified", Now));

        var brief = PowerplayHandler.Brief(Explained().Handler!);

        Assert.Contains("Sell exobiology data at Vista Genomics in the system.", brief.Instruction, StringComparison.Ordinal);
        Assert.Contains("Explain them", brief.Instruction, StringComparison.Ordinal);
    }

    [Fact]
    public void RowsFromAnEarlierCycleOrAlreadyThereAtStartAreNotExplained()
    {
        Record(1, "exobiology-data", 10, 3, PowerplayTarget.Reinforcement, at: ThisCycle.AddDays(-3));
        Assert.Empty(Examine(priming: true));
        Assert.Empty(Examine());

        Record(2, "salvage", 10, 3, PowerplayTarget.Reinforcement, at: ThisCycle.AddHours(1));

        _clock = Now.AddMinutes(1);

        var facts = Assert.Single(Examine()).Handler!.Facts;

        Assert.Equal("There is 1 Powerplay assignment this cycle.", facts[0]);
        Assert.StartsWith("Salvage:", facts[1], StringComparison.Ordinal);
    }

    [Fact]
    public void TheAccountWaitsInASupercruiseAndIsSaidOnceItEnds()
    {
        Started();
        Record(1, "exobiology-data", 10, 3, PowerplayTarget.Reinforcement);
        _clock = _clock.AddMinutes(1);

        Assert.Empty(Examine(flags: StatusFlags.Supercruise));
        Assert.Single(Examine());
        Assert.Empty(Examine());
    }

    [Fact]
    public async Task RecordingANamedSystemKeepsItsControllingPowerAndStateWithTheTimeItWasRead()
    {
        var systems = new Systems();
        var registry = CapabilityRegistry.Build(
            [PowerplayCapability.Create(() => _state, null, null, systems, _assignments, () => Now)]);

        var result = await registry.InvokeAsync(
            PowerplayCapability.RecordAssignmentTool,
            new ToolArguments(new Dictionary<string, string>
            {
                ["row"] = "1",
                ["activity"] = "salvage",
                ["target"] = "8",
                ["progress"] = "2",
                ["system"] = "Sol",
            }),
            TestContext.Current.CancellationToken,
            ToolCaller.Model);

        Assert.False(result.IsError);

        var row = Assert.Single(_assignments.Assignments("F7", ThisCycle));

        Assert.Equal(new PowerplaySystemReading(Me, "Fortified", Now), row.Standing);
    }

    [Fact]
    public async Task AProfileThatCannotBeReadLeavesTheSystemNamedAndUnread()
    {
        var systems = new Systems { Fails = true };
        var registry = CapabilityRegistry.Build(
            [PowerplayCapability.Create(() => _state, null, null, systems, _assignments, () => Now)]);

        await registry.InvokeAsync(
            PowerplayCapability.RecordAssignmentTool,
            new ToolArguments(new Dictionary<string, string>
            {
                ["row"] = "1",
                ["activity"] = "salvage",
                ["target"] = "8",
                ["progress"] = "2",
                ["system"] = "Sol",
            }),
            TestContext.Current.CancellationToken,
            ToolCaller.Model);

        var row = Assert.Single(_assignments.Assignments("F7", ThisCycle));

        Assert.Equal("Sol", row.System);
        Assert.Null(row.Standing);
    }

    [Fact]
    public void ReadingTheScreenTellsTheModelToAnswerWithTheCountAndNothingElse()
    {
        Assert.Contains("answer with the number of rows you recorded and nothing else", PowerplayAssignmentAnswer.Instructions, StringComparison.Ordinal);
    }

    private sealed class Systems : IStarSystemService
    {
        public bool Fails { get; init; }

        public Task<IReadOnlyList<SystemNameMatch>> MatchNamesAsync(string typed, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<SystemNameMatch>>([new SystemNameMatch("Sol", 3, new StarPosition(0, 0, 0))]);

        public Task<StarSystemProfile?> ProfileAsync(long systemAddress, CancellationToken cancellationToken) =>
            Fails
                ? throw new InvalidOperationException("No profile.")
                : Task.FromResult<StarSystemProfile?>(new StarSystemProfile
                {
                    Name = "Sol",
                    SystemAddress = systemAddress,
                    Powerplay = new PowerplayStanding { ControllingPower = Me, State = "Fortified" },
                });

        public Task<IReadOnlyList<SystemNameMatch>> PrefixNamesAsync(string typed, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<PowerplayNeighbourhood> PowerplayNearAsync(string system, double lightYears, CancellationToken cancellationToken) => throw new NotSupportedException();
    }
}
