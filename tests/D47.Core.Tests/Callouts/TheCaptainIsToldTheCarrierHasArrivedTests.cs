using D47.Core.Audio;
using D47.Core.Callouts;
using D47.Core.Conversation;
using D47.Core.Journal;
using Microsoft.Extensions.Logging;
using Xunit;

namespace D47.Core.Tests.Callouts;

/// <summary>The arrival brief states the arrival as fact, and a refusal gives way to the authored line.</summary>
public class TheCaptainIsToldTheCarrierHasArrivedTests
{
    private const string Authored = "We've arrived at LTT 7786, Commander Vane.";

    private static Announcement Arrival() => new(CarrierCallout.ArrivalKey, Authored)
    {
        Voice = VoiceRole.CarrierCaptain,
    };

    private static Task<Announcement?> Vary(string reply, ILogger? logger = null) =>
        new Rewording(new RewordChance(new Random(1)), logger).VaryAsync(
            Arrival(),
            hasModel: true,
            personalityEnabled: true,
            rewordPercent: 100,
            () => ShipFacts.Unknown,
            "Orla Vane",
            (_, _, _) => Task.FromResult(new FlavourReply(reply)));

    [Fact]
    public void TheBriefStatesTheArrivalAsFact()
    {
        var instruction = FlavourBriefs.For(Arrival(), personalityEnabled: true)!.Instruction;

        Assert.Contains("This is a fact: the jump this carrier made is complete", instruction, StringComparison.Ordinal);
        Assert.Contains("it is in the system named in the authored line", instruction, StringComparison.Ordinal);
        Assert.Contains("Keep the system name exactly as given", instruction, StringComparison.Ordinal);
        Assert.Contains("Invent no other facts", instruction, StringComparison.Ordinal);
        Assert.Contains("Address the owner exactly as this authored line does", instruction, StringComparison.Ordinal);
        Assert.Contains("register sample", instruction, StringComparison.Ordinal);
        Assert.Contains(Authored, instruction, StringComparison.Ordinal);
    }

    /// <summary>The brief's own wording must not make an ordinary arrival line look like a restated brief.</summary>
    [Theory]
    [InlineData("The carrier has completed its jump to LTT 7786, Commander Vane.")]
    [InlineData("Jump complete, Commander Vane. The carrier is in LTT 7786.")]
    [InlineData("The jump is complete, Commander Vane. We are now in the LTT 7786 system.")]
    [InlineData("Commander Vane, your carrier has arrived in LTT 7786.")]
    [InlineData("We have reached LTT 7786, Commander Vane.")]
    public async Task AnOrdinaryArrivalLineIsSpoken(string line)
    {
        var spoken = await Vary(line);

        Assert.Equal(line, spoken?.Text);
    }

    [Fact]
    public async Task ARefusalGivesWayToTheAuthoredLine()
    {
        var logger = new RecordingLogger();

        var spoken = await Vary(ARewriteThatTalksAboutItselfIsNotSpokenTests.ArrivalRefusal, logger);

        Assert.Equal(Authored, spoken?.Text);
        var entry = Assert.Single(logger.Entries, e => e.Level == LogLevel.Information);
        Assert.Contains(CarrierCallout.ArrivalKey, entry.Message, StringComparison.Ordinal);
        Assert.Contains("rejected", entry.Message, StringComparison.Ordinal);
    }
}
