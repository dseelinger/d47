using D47.Core.Callouts;
using D47.Core.Campaigns;
using D47.Core.Capabilities.Builtin;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Powerplay;
using D47.Core.Storage;
using D47.Core.Tests.Journal;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Powerplay;

/// <summary>The handler states the merits earned in the order's system beside what moved, and reports the cycle.</summary>
public sealed class ThePowerplayHandlerAcknowledgesTheWorkAndReportsTheCycleTests
{
    private const string Me = "Li Yong-Rui";

    private const long Deciat = 6;

    private const long Sol = 3;

    private static readonly DateTimeOffset Now = new(2026, 12, 11, 12, 0, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset ThisCycle = new(2026, 12, 10, 7, 0, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset LastCycle = ThisCycle.AddDays(-7);

    private readonly PowerplayOrderStore _store =
        new("powerplay-order.json", new MemoryFileSystem(), NullLogger<PowerplayOrderStore>.Instance);

    private readonly PowerplayHandlerCallout _handler;

    private readonly CommanderGameState _state = JournalScript.Commander(
        "F7",
        "Fixture",
        $$"""{"timestamp":"2026-11-20T09:00:00Z","event":"Powerplay","Power":"{{Me}}","Rank":8,"Merits":100}""");

    private PowerplayOrdersSnapshot _snapshot = Snapshot([]);

    private DateTimeOffset _clock = Now;

    public ThePowerplayHandlerAcknowledgesTheWorkAndReportsTheCycleTests()
    {
        _handler = new PowerplayHandlerCallout(new NearbyFight()) { Store = _store, Orders = () => _snapshot };
    }

    private static PowerplayOrdersSnapshot Snapshot(IReadOnlyList<PowerSystem> controlled, params PowerplayOrder[] orders) =>
        new("F7", Me, "Sol", controlled, [], Now, orders, Now, null, null);

    private static PowerSystem Listed(long reinforcement, long undermining, DateTimeOffset at) =>
        new("Deciat", Deciat, null, Me, "Fortified", 0.5, reinforcement, undermining, [Me], [], at);

    private void Jump(DateTimeOffset at, string system, long address, long? reinforcement = null, long? undermining = null)
    {
        var reading = reinforcement is null
            ? string.Empty
            : $$""","PowerplayStateReinforcement":{{reinforcement}},"PowerplayStateUndermining":{{undermining}}""";

        _state.Apply(JournalScript.Parse(
            $$"""{"timestamp":"{{at:O}}","event":"FSDJump","StarSystem":"{{system}}","SystemAddress":{{address}}{{reading}}}"""));
    }

    private void Gain(DateTimeOffset at, long merits) =>
        _state.Apply(JournalScript.Parse(
            $$"""{"timestamp":"{{at:O}}","event":"PowerplayMerits","Power":"{{Me}}","MeritsGained":{{merits}},"TotalMerits":500}"""));

    private void Take(OrderKind kind, string system, long address, DateTimeOffset? at = null, DateTimeOffset? cycle = null) =>
        Assert.True(_store.Take(
            "F7",
            new TakenOrder(Me, kind, system, address, at ?? _clock, cycle ?? PowerplayCapability.CycleStart(_clock))));

    private List<Announcement> Examine(bool priming = false, StatusFlags flags = StatusFlags.Docked) =>
        [.. _handler.Examine(new CalloutContext(_clock, priming, _state, new GameStatus { Flags = flags }, NavRoute.None, []))];

    private void Started()
    {
        Examine(priming: true);
        Assert.Empty(Examine());
    }

    private void TakeAfterStart(OrderKind kind = OrderKind.Contest, string system = "Deciat", long address = Deciat)
    {
        Started();
        _snapshot = Snapshot([], new PowerplayOrder(kind, system, address, "Why.", null, Now.AddHours(-1), false));
        Take(kind, system, address);
        Assert.Single(Examine());
    }

    [Fact]
    public void MeritsEarnedWhileInTheOrdersSystemAreAcknowledgedSayingWhileIn()
    {
        _clock = Now.AddHours(-2);
        Jump(_clock, "Deciat", Deciat);
        TakeAfterStart();

        _clock = Now.AddHours(-1);
        Gain(_clock, 120);

        var said = Assert.Single(Examine());

        Assert.Equal(PowerplayHandlerCallout.MeritsKey, said.Key);
        Assert.Equal("You have earned 120 merits while in Deciat since you took the order.", said.Text);
        Assert.Equal(HandlerBeat.Merits, said.Handler!.Beat);
        Assert.DoesNotContain("for Deciat", said.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("moved", said.Text, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(Examine());
    }

    [Fact]
    public void MeritsEarnedBeforeTheOrderWasTakenOrInAnotherSystemAreNotCounted()
    {
        Jump(Now.AddHours(-5), "Deciat", Deciat);
        Gain(Now.AddHours(-4), 900);
        Jump(Now.AddHours(-3), "Sol", Sol);

        _clock = Now.AddHours(-2);
        TakeAfterStart();

        Gain(_clock.AddMinutes(10), 40);
        _clock = _clock.AddMinutes(20);

        Assert.Empty(Examine());

        Jump(_clock, "Deciat", Deciat);
        Gain(_clock.AddMinutes(1), 7);
        _clock = _clock.AddMinutes(5);

        Assert.Equal("You have earned 7 merits while in Deciat since you took the order.", Assert.Single(Examine()).Text);
    }

    [Fact]
    public void MeritsAlreadyEarnedWhenD47StartsAreSeenAndNotSaid()
    {
        Jump(Now.AddHours(-3), "Deciat", Deciat);
        Take(OrderKind.Contest, "Deciat", Deciat, Now.AddHours(-4));
        Gain(Now.AddHours(-2), 60);

        Assert.Empty(Examine(priming: true));
        Assert.Empty(Examine());

        Gain(Now.AddMinutes(-1), 5);

        Assert.Equal("You have earned 65 merits while in Deciat since you took the order.", Assert.Single(Examine()).Text);
    }

    [Fact]
    public void MeritsAreAcknowledgedAtMostOnceEveryThirtyMinutes()
    {
        Jump(Now.AddHours(-3), "Deciat", Deciat);
        _clock = Now.AddHours(-2);
        TakeAfterStart();

        Gain(_clock.AddMinutes(1), 10);
        _clock = _clock.AddMinutes(2);
        Assert.Single(Examine());

        Gain(_clock.AddMinutes(1), 15);
        _clock = _clock.AddMinutes(10);
        Assert.Empty(Examine());

        _clock = _clock.AddMinutes(19);
        Assert.Empty(Examine());

        _clock = _clock.AddMinutes(1);
        Assert.Equal("You have earned 25 merits while in Deciat since you took the order.", Assert.Single(Examine()).Text);
        Assert.Empty(Examine());
    }

    [Fact]
    public void MeritsAreAcknowledgedAfterAFightRatherThanDuringIt()
    {
        Jump(Now.AddHours(-3), "Deciat", Deciat);
        _clock = Now.AddHours(-2);
        TakeAfterStart();

        Gain(_clock.AddMinutes(1), 10);
        _clock = _clock.AddMinutes(2);

        Assert.Empty(Examine(flags: StatusFlags.Supercruise));
        Assert.Single(Examine());
    }

    [Fact]
    public void ReinforcementOvertakingUndermininginADefendOrdersSystemIsSaidOnce()
    {
        _clock = Now.AddHours(-3);
        Jump(_clock, "Deciat", Deciat, reinforcement: 100, undermining: 400);
        TakeAfterStart(OrderKind.Defend);

        Jump(_clock.AddMinutes(30), "Sol", Sol);
        Jump(_clock.AddMinutes(60), "Deciat", Deciat, reinforcement: 300, undermining: 400);
        _clock = _clock.AddMinutes(61);
        Assert.Empty(Examine());

        Jump(_clock.AddMinutes(30), "Sol", Sol);
        Jump(_clock.AddMinutes(60), "Deciat", Deciat, reinforcement: 450, undermining: 400);
        _clock = _clock.AddMinutes(61);

        var said = Assert.Single(Examine());

        Assert.Equal(PowerplayHandlerCallout.StandingKey, said.Key);
        Assert.Equal("Reinforcement now leads undermining in Deciat.", said.Text);
        Assert.Equal(HandlerBeat.Standing, said.Handler!.Beat);
        Assert.Empty(Examine());
    }

    [Fact]
    public void AListedReadingFromThisCycleAlsoShowsTheStanding()
    {
        TakeAfterStart(OrderKind.Defend);

        _snapshot = Snapshot([Listed(900, 400, _clock.AddMinutes(10))]);
        _clock = _clock.AddMinutes(15);

        Assert.Equal("Reinforcement now leads undermining in Deciat.", Assert.Single(Examine()).Text);
    }

    [Fact]
    public void AReadingFromBeforeTheCycleStartedOrOneThatNeverShowedUndermininginFrontIsNotAStanding()
    {
        TakeAfterStart(OrderKind.Defend);

        _snapshot = Snapshot([Listed(900, 400, ThisCycle.AddHours(-1))]);
        _clock = _clock.AddMinutes(5);
        Assert.Empty(Examine());

        _snapshot = Snapshot([Listed(900, 400, _clock.AddMinutes(1))]);
        _clock = _clock.AddMinutes(5);
        Assert.Single(Examine());

        _snapshot = Snapshot([Listed(950, 400, _clock.AddMinutes(1))]);
        _clock = _clock.AddMinutes(5);
        Assert.Empty(Examine());
    }

    [Fact]
    public void OnlyADefendOrderHasAStanding()
    {
        TakeAfterStart(OrderKind.Contest);

        _snapshot = Snapshot([Listed(900, 400, _clock.AddMinutes(10))]);
        _clock = _clock.AddMinutes(15);

        Assert.Empty(Examine());
    }

    [Fact]
    public void TheMeritsAndStandingBriefsKeepTheWorkAndTheMovementApartAndTheBriefingDoesNotNeedTheRule()
    {
        var merits = PowerplayHandler.Brief(PowerplayHandler.Merits(OrderKind.Defend, Me, "Deciat", 40));
        var standing = PowerplayHandler.Brief(PowerplayHandler.Standing(Me, "Deciat"));
        var report = PowerplayHandler.Brief(PowerplayHandler.CycleReport(OrderKind.Defend, Me, "Deciat", 40, 90));
        var briefing = PowerplayHandler.Brief(PowerplayHandler.Briefing(
            new PowerplayOrder(OrderKind.Defend, "Deciat", Deciat, "Why.", null, Now, false),
            Me));

        Assert.Contains(CampaignLiaison.NoShareRule, merits.Instruction, StringComparison.Ordinal);
        Assert.Contains(CampaignLiaison.NoShareRule, standing.Instruction, StringComparison.Ordinal);
        Assert.Contains(CampaignLiaison.NoShareRule, report.Instruction, StringComparison.Ordinal);
        Assert.DoesNotContain(CampaignLiaison.NoShareRule, briefing.Instruction, StringComparison.Ordinal);
        Assert.Contains("You have earned 40 merits while in Deciat since you took the order.", merits.Instruction, StringComparison.Ordinal);
    }

    [Fact]
    public void AnOrderFromTheCycleBeforeIsReportedOnceAfterTheJournalIsReadEvenWhenD47StartsAfterTheBoundary()
    {
        Jump(LastCycle.AddDays(1), "Deciat", Deciat);
        Gain(LastCycle.AddDays(1).AddHours(1), 300);
        Jump(LastCycle.AddDays(2), "Sol", Sol);
        Gain(LastCycle.AddDays(2).AddHours(1), 50);
        Jump(ThisCycle.AddHours(2), "Deciat", Deciat);
        Gain(ThisCycle.AddHours(3), 9999);
        Take(OrderKind.Defend, "Deciat", Deciat, LastCycle.AddHours(5), LastCycle);

        Assert.Empty(Examine(priming: true));

        var said = Assert.Single(Examine());

        Assert.Equal(PowerplayHandlerCallout.CycleKey, said.Key);
        Assert.Equal(HandlerBeat.CycleReport, said.Handler!.Beat);
        Assert.Contains("While in Deciat that cycle you earned 300 merits.", said.Text, StringComparison.Ordinal);
        Assert.Contains($"In all you earned 350 merits for {Me} that cycle.", said.Text, StringComparison.Ordinal);
        Assert.Null(_store.Latest("F7"));
        Assert.Empty(Examine());
    }

    [Fact]
    public void TheReportIsSaidWhenTheBoundaryPassesWhileD47IsRunning()
    {
        _clock = ThisCycle.AddHours(-1);
        Jump(_clock.AddDays(-2), "Deciat", Deciat);
        Gain(_clock.AddDays(-1), 80);
        Started();
        Take(OrderKind.Defend, "Deciat", Deciat, _clock.AddDays(-2), LastCycle);
        Examine();

        _clock = ThisCycle.AddMinutes(1);

        var said = Assert.Single(Examine());

        Assert.Contains("While in Deciat that cycle you earned 80 merits.", said.Text, StringComparison.Ordinal);
        Assert.Null(_store.Latest("F7"));
    }

    [Fact]
    public void ARecordFromTwoOrMoreCyclesBackIsRemovedAndNothingIsSaid()
    {
        Take(OrderKind.Defend, "Deciat", Deciat, LastCycle.AddDays(-6), LastCycle.AddDays(-7));
        Started();

        Assert.Null(_store.Latest("F7"));
    }

    [Fact]
    public void ARecordFromThisCycleIsNotReportedAndStaysUntilTheCycleEnds()
    {
        Started();
        Take(OrderKind.Defend, "Deciat", Deciat, ThisCycle.AddHours(1), ThisCycle);

        Examine();

        Assert.NotNull(_store.Latest("F7"));
    }

    [Fact]
    public void TheReportWaitsInAFightAndKeepsTheRecordUntilItIsSaid()
    {
        Jump(LastCycle.AddDays(1), "Deciat", Deciat);
        Gain(LastCycle.AddDays(1).AddHours(1), 300);
        Take(OrderKind.Defend, "Deciat", Deciat, LastCycle.AddHours(5), LastCycle);
        Examine(priming: true);

        Assert.Empty(Examine(flags: StatusFlags.Supercruise));
        Assert.NotNull(_store.Latest("F7"));
        Assert.Single(Examine());
        Assert.Null(_store.Latest("F7"));
    }

    [Fact]
    public void AReportWithNoMeritsSaysSo()
    {
        Take(OrderKind.Acquire, "Deciat", Deciat, LastCycle.AddHours(5), LastCycle);
        Examine(priming: true);

        var said = Assert.Single(Examine());

        Assert.Contains("While in Deciat that cycle you earned no merits.", said.Text, StringComparison.Ordinal);
        Assert.Contains($"In all you earned no merits for {Me} that cycle.", said.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void ARecordForAnotherPowerIsRemovedAndNothingIsSaid()
    {
        Assert.True(_store.Take("F7", new TakenOrder("Yuri Grom", OrderKind.Defend, "Deciat", Deciat, LastCycle.AddHours(5), LastCycle)));
        Examine(priming: true);

        Assert.Empty(Examine());
        Assert.Null(_store.Latest("F7"));
    }

    [Fact]
    public void TheCycleReportDoesNotChangeWhatTheCycleCalloutSays()
    {
        Gain(Now.AddHours(-2), 40);

        Assert.Equal(40, _state.CycleMerits.Since(ThisCycle));
    }
}
