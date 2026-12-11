using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Powerplay;
using Xunit;

namespace D47.Core.Tests.Powerplay;

public class UndermineOrdersAreRankedTests
{
    private const string Me = "Edmund Mahon";
    private const string Rival = "Li Yong-Rui";
    private static readonly DateTimeOffset Cycle = new(3311, 1, 1, 7, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Fresh = Cycle.AddHours(5);

    private static PowerSystem Theirs(string name, string state, double? progress, double? distance = null, DateTimeOffset? at = null, string power = Rival, IReadOnlyList<string>? present = null) =>
        new(name, name.Length, distance, power, state, progress, null, null, present ?? [power], [], at ?? Fresh);

    private static IReadOnlyList<PowerplayOrder> Of(IReadOnlyList<PowerSystem> rivals, IReadOnlyList<PowerSystem>? controlled = null, IReadOnlyList<PowerSystem>? acquiring = null, PowerplayReading? own = null, string? power = Me) =>
        PowerplayOrders.Of(power, controlled ?? [], acquiring ?? [], own, Cycle, rivals);

    [Fact]
    public void ARivalFortifiedSystemSaysWhatItDropsToAndHowManyPointsDropIt()
    {
        var order = Assert.Single(Of([Theirs("Deciat", "Fortified", 0.063)]));

        Assert.Equal(OrderKind.Undermine, order.Kind);
        Assert.Equal(Rival, order.Rival);
        Assert.Equal("Li Yong-Rui controls it as a Fortified system. At these figures about 41,000 control points of undermining drop it to Exploited at the cycle end.", order.Reason);
    }

    [Fact]
    public void ARivalExploitedSystemSaysItLeavesThePower()
    {
        var order = Assert.Single(Of([Theirs("Deciat", "Exploited", 0.117)]));

        Assert.Equal("Li Yong-Rui controls it as an Exploited system. At these figures about 41,000 control points of undermining take it from Li Yong-Rui at the cycle end.", order.Reason);
    }

    [Fact]
    public void EveryUndermineOrderRanksAfterEveryOtherKind()
    {
        var controlled = new PowerSystem("Held", 1, null, Me, "Fortified", null, 0, 900, [Me], [], Fresh);
        var acquiring = new PowerSystem("Open", 2, 1, null, "Unoccupied", null, null, null, [Me], [new PowerConflict(Me, 0.4)], Fresh);

        var orders = Of([Theirs("Aaa", "Exploited", 0.001)], [controlled], [acquiring]);

        Assert.Equal([OrderKind.Defend, OrderKind.Acquire, OrderKind.Undermine], orders.Select(o => o.Kind));
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-0.1)]
    public void ARivalSystemAtOrBelowZeroGivesNoOrder(double progress)
    {
        Assert.Empty(Of([Theirs("Deciat", "Fortified", progress)]));
    }

    [Fact]
    public void ARecordWithNoStateOrProgressOrReadBeforeTheCycleGivesNoOrder()
    {
        var orders = Of(
        [
            Theirs("NoState", "Fortified", 0.3) with { State = null },
            Theirs("NoProgress", "Fortified", null),
            Theirs("Old", "Fortified", 0.3, at: Cycle.AddSeconds(-1)),
            Theirs("Timeless", "Fortified", 0.3) with { UpdatedAt = null },
        ]);

        Assert.Empty(orders);
    }

    [Fact]
    public void TheCommandersNewerReadingReplacesTheListedRecord()
    {
        var own = new PowerplayReading(JournalLocation.Unknown with { StarSystem = "Deciat", SystemAddress = 5, ControllingPower = Rival, PowerplayState = "Fortified", PowerplayStateControlProgress = 0.5 }, Fresh.AddHours(1));

        var replaced = Assert.Single(Of([Theirs("Deciat", "Fortified", 0.1)], own: own));
        var kept = Assert.Single(Of([Theirs("Deciat", "Fortified", 0.1, at: Fresh.AddHours(2))], own: own));

        Assert.True(replaced.OwnReading);
        Assert.Contains("about 330,000 control points", replaced.Reason);
        Assert.False(kept.OwnReading);
    }

    [Fact]
    public void TheCommandersOwnReadingOfARivalSystemIsACandidateWithNoList()
    {
        var own = new PowerplayReading(JournalLocation.Unknown with { StarSystem = "Deciat", SystemAddress = 5, ControllingPower = Rival, PowerplayState = "Stronghold", PowerplayStateControlProgress = 0.5 }, Fresh);

        var order = Assert.Single(Of([], own: own));

        Assert.True(order.OwnReading);
        Assert.Equal(Rival, order.Rival);
    }

    [Fact]
    public void ASystemWhereThePledgedPowerIsNotPresentStillGivesAnOrder()
    {
        var order = Assert.Single(Of([Theirs("Deciat", "Fortified", 0.2, present: [Rival, "Aisling Duval"])]));

        Assert.Equal(OrderKind.Undermine, order.Kind);
    }

    [Fact]
    public void FewerPointsRankFirstThenDistanceThenName()
    {
        var orders = Of(
        [
            Theirs("Far", "Fortified", 0.5, 20),
            Theirs("Near", "Fortified", 0.5, 5),
            Theirs("Alpha", "Fortified", 0.5, 5),
            Theirs("Small", "Exploited", 0.1, 50),
        ]);

        Assert.Equal(["Small", "Alpha", "Near", "Far"], orders.Select(o => o.System));
    }

    [Fact]
    public void ASystemThePledgedPowerControlsIsNotUndermined()
    {
        Assert.Empty(Of([Theirs("Mine", "Fortified", 0.5, power: Me)]));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void AnUnpledgedCommanderGetsNoOrders(string? power)
    {
        Assert.Empty(Of([Theirs("Deciat", "Fortified", 0.5)], power: power));
    }
}
