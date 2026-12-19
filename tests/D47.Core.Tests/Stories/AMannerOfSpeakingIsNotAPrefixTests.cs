using D47.Core.Adventures;
using D47.Core.Persona;
using D47.Core.Stories;
using Xunit;

namespace D47.Core.Tests.Stories;

/// <summary>Every prompt that passes a cast member's description to a writer says a manner in it is not a set phrase.</summary>
public sealed class AMannerOfSpeakingIsNotAPrefixTests
{
    private const string Who = "Speaks in clipped file notes.";

    [Fact]
    public async Task TheReplyToTheCommandersAnswerCarriesTheRule()
    {
        var line = new CastLine(_ => new AdventureSpeaker("rowan", "Rowan", Who));

        line.Heard("rowan", "For the file.");
        var decision = await line.RouteAsync(D47.Core.Tests.Conversation.OnComms.Cast("rowan", "Rowan"), "Who are you?", CancellationToken.None);

        var taken = Assert.IsType<LineDecision.Taken>(decision);
        Assert.Contains(Who, taken.Speaker.Brief);
        Assert.Contains(StorySpeaker.MannerRule, taken.Speaker.Brief);
    }
}
