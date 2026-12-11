using D47.Core.Knowledge;
using D47.Core.Powerplay;
using Xunit;

namespace D47.Core.Tests.Powerplay;

public class AnAcquisitionOrderSaysWhoTakesTheSystemTests
{
    private const string Me = "Felicia Winters";
    private const string Rival = "Li Yong-Rui";
    private static readonly DateTimeOffset Cycle = new(3311, 1, 1, 7, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Fresh = Cycle.AddHours(5);

    private static PowerSystem Open(string name, double distance, params (string Power, double Progress)[] progress) =>
        new(name, name.Length, distance, null, "Unoccupied", null, null, null, [.. progress.Select(p => p.Power)], [.. progress.Select(p => new PowerConflict(p.Power, p.Progress))], Fresh);

    private static IReadOnlyList<PowerplayOrder> Of(params PowerSystem[] systems) => PowerplayOrders.Of(Me, [], systems, null, Cycle);

    private static string Reason(params (string Power, double Progress)[] progress) => Assert.Single(Of(Open("S", 1, progress))).Reason;

    [Fact]
    public void AnAcquireBelowOneSaysHowFarAndThatItStaysUnoccupied()
    {
        Assert.Equal(
            "Felicia Winters is 62% of the way to taking it. At these figures it stays Unoccupied at the cycle end, and the progress carries into the next cycle.",
            Reason((Me, 0.62)));
    }

    [Fact]
    public void AnAcquireAtOneOrMoreSaysTheLeaderTakesItAsExploited()
    {
        Assert.Equal("At these figures Felicia Winters takes it as Exploited at the cycle end.", Reason((Me, 1.12)));
    }

    [Fact]
    public void ContestWithThePledgedPowerLeadingStatesBothFiguresThenTheCycleEnd()
    {
        Assert.Equal(
            "Felicia Winters leads Li Yong-Rui, 62% to 41%. At these figures it stays Unoccupied at the cycle end, and the progress carries into the next cycle.",
            Reason((Me, 0.62), (Rival, 0.41)));
        Assert.Equal(
            "Felicia Winters leads Li Yong-Rui, 112% to 41%. At these figures Felicia Winters takes it as Exploited at the cycle end.",
            Reason((Me, 1.12), (Rival, 0.41)));
    }

    [Fact]
    public void ContestWithARivalAtOneOrMoreSaysTheRivalTakesIt()
    {
        Assert.Equal("At these figures Li Yong-Rui takes it at the cycle end. Felicia Winters is at 62%.", Reason((Me, 0.62), (Rival, 1.0)));
    }

    [Fact]
    public void ContestWithARivalBelowOneSaysItStaysUnoccupied()
    {
        Assert.Equal("Li Yong-Rui leads Felicia Winters, 41% to 22%. At these figures it stays Unoccupied at the cycle end.", Reason((Me, 0.22), (Rival, 0.41)));
    }

    [Fact]
    public void TwoPowersAtOneOrMoreGiveBothFiguresAndNoCycleEnd()
    {
        var reason = Reason((Me, 1.05), (Rival, 1.12));

        Assert.Equal("Felicia Winters is at 105% and Li Yong-Rui is at 112%.", reason);
        Assert.DoesNotContain("cycle end", reason);
    }

    [Fact]
    public void ATieAtTheTopGivesNoCycleEnd()
    {
        var reason = Reason((Me, 0.4), (Rival, 0.4));

        Assert.Equal("Felicia Winters and Li Yong-Rui are level at 40%.", reason);
        Assert.Equal(ConflictOutcome.Unknown, PowerConflictOutlook.Of([new PowerConflict(Me, 0.4), new PowerConflict(Rival, 0.4)])!.Outcome);
    }

    [Fact]
    public void PercentagesAreRoundedDown()
    {
        Assert.Equal("29%", PowerConflictOutlook.Percent(0.29));
        Assert.Equal("62%", PowerConflictOutlook.Percent(0.629));
        Assert.Equal("112%", PowerConflictOutlook.Percent(1.12));
    }

    [Fact]
    public void TheOutlookNamesLeaderRunnerUpAndOutcome()
    {
        var stays = PowerConflictOutlook.Of([new PowerConflict(Me, 0.62), new PowerConflict(Rival, 0.41)])!;
        var taken = PowerConflictOutlook.Of([new PowerConflict(Me, 0.62), new PowerConflict(Rival, 1.0)])!;
        var both = PowerConflictOutlook.Of([new PowerConflict(Me, 1.0), new PowerConflict(Rival, 1.3)])!;

        Assert.Equal((Me, 0.62, Rival, 0.41, ConflictOutcome.StaysUnoccupied), (stays.Leader, stays.LeaderProgress, stays.RunnerUp, stays.RunnerUpProgress, stays.Outcome));
        Assert.Equal((Rival, ConflictOutcome.TakenByLeader), (taken.Leader, taken.Outcome));
        Assert.Equal(ConflictOutcome.Unknown, both.Outcome);
        Assert.Null(PowerConflictOutlook.Of([]));
    }

    [Fact]
    public void AnAcquireAloneAtOneOrMoreRanksLastAmongAcquireOrders()
    {
        var orders = Of(Open("Done", 1, (Me, 1.2)), Open("Far", 9, (Me, 0.1)), Open("Near", 2, (Me, 0.3)));

        Assert.Equal(["Near", "Far", "Done"], orders.Select(o => o.System));
    }

    [Fact]
    public void NoSentenceStatesControlPointsOrPromisesAChange()
    {
        var orders = Of(
            Open("A", 1, (Me, 0.2)),
            Open("B", 1, (Me, 1.2)),
            Open("C", 1, (Me, 0.5), (Rival, 0.3)),
            Open("D", 1, (Me, 0.5), (Rival, 1.0)),
            Open("E", 1, (Me, 1.1), (Rival, 1.2)));

        Assert.Equal(5, orders.Count);
        Assert.All(orders, o => Assert.DoesNotContain("control points", o.Reason));
        Assert.All(orders, o => Assert.DoesNotContain("will", o.Reason));
        Assert.All(orders.Where(o => o.Reason.Contains("cycle end")), o => Assert.Contains("At these figures", o.Reason));
    }
}
