using D47.Core.Callouts;
using D47.Core.Campaigns;
using D47.Core.Conversation;
using D47.Core.Knowledge;
using Xunit;

namespace D47.Core.Tests.Callouts;

public sealed class AConflictsBriefingRewriteNamesItsSystemsAndThePageTests
{
    private static readonly CampaignLiaisonLine Line = CampaignLiaison.Conflicts(
        [Fight("Diso"), Fight("Lave"), Fight("Leesti"), Fight("Zaonce")], "Kestrel Reach Compact", null);

    private static FactionConflict Fight(string system) =>
        new(system, "War", true, OpponentKind.Named, "Alpha Gang", [], false, 0, 0, string.Empty, string.Empty);

    private static async Task<string?> Vary(string reply) =>
        (await new Rewording(new RewordChance(new Random(1)), null).VaryAsync(
            new Announcement(CampaignLiaisonCallout.KeyPrefix + "conflicts", Line.Text) { Liaison = Line },
            hasModel: true,
            personalityEnabled: true,
            rewordPercent: 100,
            () => ShipFacts.Unknown,
            "Fixture",
            (brief, instruction, token) => Task.FromResult(new FlavourReply(reply, FlavourMiss.None, null))))?.Text;

    [Fact]
    public async Task ARewriteWithTheThreeSystemsAndThePageIsSpoken()
    {
        const string Reply = "Kestrel Reach Compact is in 4 conflicts, Commander. Diso, Lave and Leesti come first. The rest are on the BGS page of the Commander tab, under Fronts.";

        Assert.Equal(Reply, await Vary(Reply));
    }

    [Theory]
    [InlineData("Four wars, Commander: Diso and Lave come first. The BGS page of your Commander tab has them all, under Fronts.")]
    [InlineData("Four wars, Commander: Diso, Lave and Leesti come first.")]
    public async Task ARewriteWithoutOneOfThemIsReplacedByTheLineAsWritten(string reply) =>
        Assert.Equal(Line.Text, await Vary(reply));
}
