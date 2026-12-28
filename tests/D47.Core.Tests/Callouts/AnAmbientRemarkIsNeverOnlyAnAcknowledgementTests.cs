using D47.Core.Audio;
using D47.Core.Callouts;
using D47.Core.Conversation;
using Xunit;

namespace D47.Core.Tests.Callouts;

public class AnAmbientRemarkIsNeverOnlyAnAcknowledgementTests
{
    private static readonly Announcement Remark =
        new($"{AmbientCallout.KeyPrefix}supercruise", "Nothing out here but us, Commander.");

    private static Task<Announcement?> Vary(Announcement announcement, string reply) =>
        new Rewording(new RewordChance(new Random(1)), null).VaryAsync(
            announcement,
            hasModel: true,
            personalityEnabled: true,
            rewordPercent: 100,
            () => ShipFacts.Unknown,
            "Doug",
            (brief, instruction, token) => Task.FromResult(new FlavourReply(reply, FlavourMiss.None, null)));

    [Theory]
    [InlineData("Aye.")]
    [InlineData("Aye, aye.")]
    [InlineData("Done.")]
    [InlineData("Acknowledged.")]
    [InlineData("Aye, Commander.")]
    [InlineData("[quiet hum] Aye.")]
    [InlineData("Aye… done.")]
    public async Task ABareAcknowledgementReturnsTheInputAnnouncement(string reply) =>
        Assert.Same(Remark, await Vary(Remark, reply));

    [Theory]
    [InlineData("Aye, the scoop is drawing well.")]
    [InlineData("Quiet, Commander.")]
    public async Task ARemarkThatSaysSomethingIsReturnedAsVaried(string reply)
    {
        var said = await Vary(Remark, reply);

        Assert.NotSame(Remark, said);
        Assert.Equal(reply, said?.Text);
    }

    [Fact]
    public async Task ACalloutThatIsNotAmbientMayStillBeAcknowledged()
    {
        var jump = new Announcement("carrier.jump", "Jump complete.") { Voice = VoiceRole.CarrierCaptain };

        Assert.Equal("Aye.", (await Vary(jump, "Aye."))?.Text);
    }
}
