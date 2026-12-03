using D47.Core.Adventures;
using Xunit;
using static D47.Core.Tests.Adventures.AdventureFixtures;

namespace D47.Core.Tests.Adventures;

/// <summary>A step with no reason of its own carries the reason of the nearest earlier step in its beat.</summary>
public sealed class ALaterStepKeepsItsObjectivesReasonTests
{
    private const string Reason = "The Commander goes to Ossen's Lantern and then Maren Anchorage to collect the sheet.";

    private static readonly AdventureTrigger Dock = new() { Kind = TriggerKind.Dock, MarketId = Anchorage, System = "Dyson's Hollow", Station = "Maren Anchorage" };

    private static AdventureStanding Standing(string? secondReason, bool arrived)
    {
        var route = LanternRoute(Accepted);
        var adventure = route with
        {
            Beats =
            [
                route.Beats[0] with { Steps = [new BeatStep { Trigger = ToLantern, Reason = Reason }, new BeatStep { Trigger = Dock, Reason = secondReason }] },
                .. route.Beats.Skip(1),
            ],
        };

        var standing = AdventureFold.Start(adventure);

        return arrived ? AdventureFold.Apply(standing, Jump(Lantern, Accepted.AddMinutes(1))) : standing;
    }

    [Fact]
    public void TheFirstStepShowsItsOwnReason()
    {
        var standing = Standing(null, arrived: false);

        Assert.Equal(0, standing.CurrentStep);
        Assert.EndsWith($"Reason: {Reason}", AdventureContext.NowLine(standing), StringComparison.Ordinal);
    }

    [Fact]
    public void TheSecondStepShowsTheFirstStepsReasonWhenItHasNone()
    {
        var standing = Standing(null, arrived: true);

        Assert.Equal(1, standing.CurrentStep);
        var line = AdventureContext.NowLine(standing);
        Assert.Contains("waiting to dock at Maren Anchorage", line, StringComparison.Ordinal);
        Assert.EndsWith($"Reason: {Reason}", line, StringComparison.Ordinal);
    }

    [Fact]
    public void ASecondStepWithAReasonOfItsOwnShowsThatOne()
    {
        const string Own = "The sheet is filed at Maren Anchorage.";

        var standing = Standing(Own, arrived: true);

        Assert.Equal(1, standing.CurrentStep);
        var line = AdventureContext.NowLine(standing);
        Assert.EndsWith($"Reason: {Own}", line, StringComparison.Ordinal);
        Assert.DoesNotContain(Reason, line, StringComparison.Ordinal);
    }
}
