using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Powerplay;
using Xunit;

namespace D47.Core.Tests.Powerplay;

public class PowerplayOrdersAreRankedTests
{
    private const string Me = "Edmund Mahon";
    private const string Rival = "Aisling Duval";
    private static readonly DateTimeOffset Cycle = new(3311, 1, 1, 7, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Fresh = Cycle.AddHours(5);

    private static PowerSystem Held(string name, long undermining, long reinforcement, DateTimeOffset? at = null, string power = Me) =>
        new(name, name.Length, null, power, "Fortified", null, reinforcement, undermining, [power], [], at ?? Fresh);

    private static PowerSystem Figured(string name, string state, double? progress, long undermining = 900, long reinforcement = 0) =>
        Held(name, undermining, reinforcement) with { State = state, ControlProgress = progress };

    private static PowerSystem Open(string name, double distance, DateTimeOffset? at, params (string Power, double Progress)[] progress) =>
        new(name, name.Length, distance, null, "Unoccupied", null, null, null, [.. progress.Select(p => p.Power)], [.. progress.Select(p => new PowerConflict(p.Power, p.Progress))], at);

    private static IReadOnlyList<PowerplayOrder> Of(IReadOnlyList<PowerSystem> controlled, IReadOnlyList<PowerSystem> acquiring, PowerplayReading? own = null, string? power = Me) =>
        PowerplayOrders.Of(power, controlled, acquiring, own, Cycle);

    [Fact]
    public void ARecordReadBeforeTheCycleOrWithNoTimeGivesNoOrder()
    {
        var orders = Of([Held("Old", 900, 0, Cycle.AddSeconds(-1)), Held("Timeless", 900, 0) with { UpdatedAt = null }], [Open("Cold", 5, null, (Me, 0.3))]);

        Assert.Empty(orders);
    }

    [Fact]
    public void TheCommandersNewerReadingReplacesTheListedRecord()
    {
        var own = new PowerplayReading(JournalLocation.Unknown with { StarSystem = "Deciat", PowerplayStateUndermining = 0, PowerplayStateReinforcement = 10, ControllingPower = Me }, Fresh.AddHours(1));

        var replaced = Of([Held("Deciat", 900, 0)], [], own);
        var kept = Of([Held("Deciat", 900, 0, Fresh.AddHours(2))], [], own);

        Assert.Empty(replaced);
        Assert.False(Assert.Single(kept).OwnReading);
    }

    [Fact]
    public void TheCommandersOwnReadingCanBeTheOnlySource()
    {
        var own = new PowerplayReading(JournalLocation.Unknown with { StarSystem = "Deciat", SystemAddress = 42, PowerplayStateUndermining = 500, PowerplayStateReinforcement = 100, ControllingPower = Me }, Fresh);

        var order = Assert.Single(Of([], [], own));

        Assert.True(order.OwnReading);
        Assert.Equal(42, order.SystemAddress);
        Assert.Equal("Undermining leads reinforcement by 400 this cycle.", order.Reason);
    }

    [Fact]
    public void ReinforcementEqualToOrAboveUnderminingGivesNoOrder()
    {
        Assert.Empty(Of([Held("Level", 500, 500), Held("Ahead", 500, 900)], []));
    }

    [Fact]
    public void DefendStatesTheFigureAndRanksTheLargestLeadFirst()
    {
        var orders = Of([Held("Small", 100, 0), Held("Large", 1300, 100)], []);

        Assert.Equal(["Large", "Small"], orders.Select(o => o.System));
        Assert.Equal("Undermining leads reinforcement by 1,200 this cycle.", orders[0].Reason);
        Assert.All(orders, o => Assert.Equal(OrderKind.Defend, o.Kind));
    }

    [Fact]
    public void ASystemAnotherPowerControlsIsNotDefended()
    {
        Assert.Empty(Of([Held("Theirs", 900, 0, power: Rival)], []));
    }

    [Fact]
    public void ContestRanksTheSmallestGapFirstAndNamesTheLeader()
    {
        var orders = Of([], [Open("Wide", 1, Fresh, (Me, 0.5), (Rival, 0.1)), Open("Behind", 2, Fresh, (Me, 0.1), (Rival, 0.4)), Open("Level", 3, Fresh, (Me, 0.2), (Rival, 0.2))]);

        Assert.Equal(["Behind", "Level", "Wide"], orders.Select(o => o.System));
        Assert.Equal("Aisling Duval is ahead of Edmund Mahon here.", orders[0].Reason);
        Assert.Equal("Edmund Mahon and Aisling Duval are level here.", orders[1].Reason);
        Assert.Equal("Edmund Mahon is ahead of Aisling Duval here.", orders[2].Reason);
        Assert.All(orders, o => Assert.Equal(Rival, o.Rival));
        Assert.All(orders, o => Assert.DoesNotContain("%", o.Reason));
    }

    [Fact]
    public void AcquireNeedsThePowerAloneAndRanksProgressThenDistance()
    {
        var orders = Of([], [Open("Far", 9, Fresh, (Me, 0.4)), Open("Near", 2, Fresh, (Me, 0.4), (Rival, 0)), Open("Best", 7, Fresh, (Me, 0.8)), Open("None", 1, Fresh, (Rival, 0.3)), Open("Zero", 1, Fresh, (Me, 0))]);

        Assert.Equal(["Best", "Near", "Far"], orders.Select(o => o.System));
        Assert.All(orders, o => Assert.Equal(OrderKind.Acquire, o.Kind));
        Assert.All(orders, o => Assert.Null(o.Rival));
        Assert.Equal("Edmund Mahon is the only Power with progress here.", orders[0].Reason);
    }

    [Fact]
    public void KindsRankDefendThenContestThenAcquire()
    {
        var orders = Of([Held("D", 10, 0)], [Open("A", 1, Fresh, (Me, 0.9)), Open("C", 1, Fresh, (Me, 0.1), (Rival, 0.1))]);

        Assert.Equal([OrderKind.Defend, OrderKind.Contest, OrderKind.Acquire], orders.Select(o => o.Kind));
    }

    [Fact]
    public void TiesRankBySystemName()
    {
        var orders = Of([Held("Beta", 100, 0), Held("Alpha", 100, 0)], []);

        Assert.Equal(["Alpha", "Beta"], orders.Select(o => o.System));
    }

    [Fact]
    public void ContestAndAcquireNeverUseControlProgress()
    {
        var open = Open("Open", 1, Fresh, (Me, 0.4), (Rival, 0.2)) with { State = "Fortified", ControlProgress = 0.97 };
        var alone = Open("Alone", 1, Fresh, (Me, 0.4)) with { State = "Fortified", ControlProgress = 0.97 };
        var orders = Of([], [open, alone]);

        Assert.Equal(2, orders.Count);
        Assert.All(orders, o => Assert.DoesNotContain("At these figures", o.Reason));
        Assert.All(orders, o => Assert.DoesNotContain("97", o.Reason));
    }

    [Fact]
    public void ADefendOrderWithNoStateOrProgressReadsAsBefore()
    {
        var orders = Of([Held("Plain", 300, 100), Figured("NoProgress", "Fortified", null, 300, 100), Figured("NoState", "Fortified", 0.4, 300, 100) with { State = null }], []);

        Assert.All(orders, o => Assert.Equal("Undermining leads reinforcement by 200 this cycle.", o.Reason));
    }

    [Fact]
    public void AFallingSystemSaysWhatKeepsItAndRoundsUp()
    {
        var order = Assert.Single(Of([Figured("Falling", "Fortified", -0.019)], []));

        Assert.Equal("Undermining leads reinforcement by 900 this cycle. At these figures it falls from Fortified to Exploited at the cycle end. About 13,000 control points of reinforcement keep it Fortified.", order.Reason);
    }

    [Fact]
    public void AFallingExploitedSystemIsLostByTheControllingPower()
    {
        var order = Assert.Single(Of([Figured("Last", "Exploited", -0.0357)], []));

        Assert.EndsWith("At these figures Edmund Mahon loses it at the cycle end. About 13,000 control points of reinforcement keep it.", order.Reason);
    }

    [Fact]
    public void ASystemThatStaysSaysWhatWouldDropIt()
    {
        var order = Assert.Single(Of([Figured("Steady", "Fortified", 0.4769)], []));

        Assert.EndsWith(" At these figures it stays Fortified; about 310,000 more control points of undermining would drop it.", order.Reason);
    }

    [Fact]
    public void FallingSystemsRankFirstBySmallestRecoveryThenTheRest()
    {
        var orders = Of(
            [
                Figured("Steady", "Fortified", 0.5, 5000),
                Figured("FarBelow", "Fortified", -0.1, 100),
                Figured("JustBelow", "Fortified", -0.01, 100),
                Figured("Unknown", "Fortified", null, 9000),
            ],
            []);

        Assert.Equal(["JustBelow", "FarBelow", "Unknown", "Steady"], orders.Select(o => o.System));
    }

    [Fact]
    public void AJournalReadingWrittenUnsignedRanksLikeASpanshRecordWrittenSigned()
    {
        const double Wrap = 4294967296.0;
        var written = Wrap / 650_000 - 0.02;
        var fromJournal = new PowerplayReading(
            JournalLocation.Unknown with { StarSystem = "Deciat", SystemAddress = 42, ControllingPower = Me, PowerplayState = "Fortified", PowerplayStateControlProgress = written, PowerplayStateUndermining = 900, PowerplayStateReinforcement = 0 },
            Fresh);

        var journal = Assert.Single(Of([], [], fromJournal));
        var spansh = Assert.Single(Of([Figured("Deciat", "Fortified", -0.02)], []));

        Assert.Equal(spansh.Reason, journal.Reason);
        Assert.Contains("falls from Fortified to Exploited", journal.Reason);
    }

    [Fact]
    public void NoSentenceAboutTheCycleEndPromisesAStateChange()
    {
        var orders = Of([Figured("A", "Fortified", -0.1), Figured("B", "Exploited", -0.1), Figured("C", "Fortified", 0.4)], []);

        Assert.All(orders, o => Assert.Contains("At these figures", o.Reason));
        Assert.All(orders, o => Assert.DoesNotContain("will", o.Reason));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void AnUnpledgedCommanderGetsNoOrders(string? power)
    {
        Assert.Empty(Of([Held("Held", 900, 0)], [Open("Open", 1, Fresh, (Me, 0.4))], power: power));
    }
}
