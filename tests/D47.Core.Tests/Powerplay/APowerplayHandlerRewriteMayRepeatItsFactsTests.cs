using D47.Core.Callouts;
using D47.Core.Conversation;
using D47.Core.Knowledge;
using D47.Core.Powerplay;
using Xunit;

namespace D47.Core.Tests.Powerplay;

/// <summary>A handler line reworded by the model may repeat its facts and the Power's name, and not the rest of its brief.</summary>
public sealed class APowerplayHandlerRewriteMayRepeatItsFactsTests
{
    private const string Me = "Jerome Archer";

    private static readonly PowerplayHandlerLine Line = PowerplayHandler.CycleReport(OrderKind.Defend, Me, "Deciat", 40, 90);

    private static async Task<string?> Vary(string reply, PowerplayHandlerLine? line = null) =>
        (await new Rewording(new RewordChance(new Random(1)), null).VaryAsync(
            new Announcement(PowerplayHandlerCallout.Key, (line ?? Line).Text) { Handler = line ?? Line },
            hasModel: true,
            personalityEnabled: true,
            rewordPercent: 100,
            () => ShipFacts.Unknown,
            "Fixture",
            (brief, instruction, token) => Task.FromResult(new FlavourReply(reply, FlavourMiss.None, null))))?.Text;

    [Theory]
    [InlineData("The week is done, Commander. You earned 40 merits in Deciat and 90 merits overall.")]
    [InlineData("The Powerplay cycle has ended, Commander. Deciat gave you 40 merits.")]
    [InlineData("A tidy week's work for Jerome Archer, Commander. Forty merits of it came from Deciat.")]
    public async Task ARewriteThatRepeatsAFactOrThePowerIsSpoken(string reply) =>
        Assert.Equal(reply, await Vary(reply));

    [Fact]
    public async Task AMeritsRewriteMaySayTheyCameSinceTakingTheOrder()
    {
        const string Reply = "You have earned 40 merits since taking this order, Commander. Good work in Deciat.";

        Assert.Equal(Reply, await Vary(Reply, PowerplayHandler.Merits(OrderKind.Defend, Me, "Deciat", 40)));
    }

    [Fact]
    public async Task AnAssignmentsRewriteMayNameTheWeeksPowerplayAssignments()
    {
        const string Reply = "This week's Powerplay assignments are simple, Commander: there is only one.";
        var now = new DateTimeOffset(2026, 12, 11, 12, 0, 0, TimeSpan.Zero);

        Assert.Equal(Reply, await Vary(Reply, PowerplayHandler.Assignments(Me, [], _ => false, now)));
    }

    [Fact]
    public async Task ARewriteThatRepeatsItsInstructionsIsReplacedByTheLineAsWritten() =>
        Assert.Equal(Line.Text, await Vary("In two or three short sentences: 40 merits in Deciat, Commander."));

    [Theory]
    [InlineData(OrderKind.Defend)]
    [InlineData(OrderKind.Contest)]
    [InlineData(OrderKind.Undermine)]
    [InlineData(OrderKind.Acquire)]
    public void NoBriefingFactHoldsAQuotationMark(OrderKind kind)
    {
        var order = new PowerplayOrder(kind, "Deciat", 1, "Why.", null, new DateTimeOffset(2026, 12, 11, 12, 0, 0, TimeSpan.Zero), false);

        Assert.All(PowerplayRanks.Powers, power => Assert.DoesNotContain('"', PowerplayHandler.Briefing(order, power).Text));
        Assert.All(PowerplayActivities.All, activity => Assert.DoesNotContain('"', activity.Name + activity.Does));
    }
}
