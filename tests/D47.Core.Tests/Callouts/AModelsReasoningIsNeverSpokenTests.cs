using D47.Core.Callouts;
using D47.Core.Audio;
using D47.Core.Conversation;
using D47.Core.Stories;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Callouts;

public class AModelsReasoningIsNeverSpokenTests
{
    private const string Reasoning =
        "Starport traffic control, reading a routine notice: the line is \"No fire zone entered.\" It's a notice, "
        + "so I'll keep it flat and procedural, with no threat or plea added. [deadpan] Nobody's been cleared into "
        + "the fire zone, so nobody has entered it.";

    private const string GreetingReasoning =
        "I'm keeping the greeting as given, since nothing new is aboard and no session ended on anything I can name. "
        + "The first sentence keeps its time of day, and the second is kept as is. Good evening, Commander. Good to have you back.";

    private static Task<Announcement?> Vary(string key, string text, string reply) =>
        new Rewording(new RewordChance(new Random(1)), NullLogger.Instance).VaryAsync(
            new Announcement(key, text) { Voice = VoiceRole.TowerControl },
            hasModel: true,
            personalityEnabled: true,
            rewordPercent: 100,
            () => ShipFacts.Unknown,
            "Doug",
            (brief, instruction, token) => Task.FromResult(new FlavourReply(reply, FlavourMiss.None, null)));

    private static string Prompt(string key, string text)
    {
        var brief = FlavourBriefs.For(new Announcement(key, text), personalityEnabled: true)!;
        return $"{brief.Speaker} {brief.Instruction}";
    }

    [Fact]
    public async Task AStationNoticeAnsweredWithReasoningIsSpokenAsWritten()
    {
        var said = await Vary("message.canned.STATION", "No fire zone entered.", Reasoning);

        Assert.Equal("No fire zone entered.", said?.Text);
    }

    [Fact]
    public void TheGreetingReplyIsRejectedWithoutAKeyForTheGreeting()
    {
        const string text = "Good evening, Commander. Good to have you back.";

        Assert.False(FlavourBriefs.MayBeSpoken(GreetingReasoning, Prompt(ContinuityCallout.Key, text)));
    }

    [Fact]
    public void AReplyThatQuotesTheLineItWasGivenIsRejected()
    {
        Assert.False(FlavourBriefs.MayBeSpoken(
            "Here it is: \"No fire zone entered.\"", Prompt("message.canned.STATION", "No fire zone entered.")));
    }

    [Theory]
    [InlineData("Rendering it in my own words, same notice, nothing added: \"Your entry into the fire zone is not permitted.\"")]
    [InlineData("Reworded, same meaning, same threat: \"I'd really think twice before you go and do that.\"")]
    [InlineData("Reworded:   “Keep out of the fire zone.”")]
    public void ARewordedLineThatIntroducesAQuotationIsRejected(string reply)
    {
        Assert.False(FlavourBriefs.MayBeSpoken(reply, Prompt("message.canned.STATION", "No fire zone entered.")));
    }

    [Fact]
    public void AColonNotBeforeAQuotationIsAllowedWithAPrompt()
    {
        Assert.True(FlavourBriefs.MayBeSpoken(
            "Traffic control notice: you have left the no-fire zone.", Prompt("message.canned.STATION", "No fire zone entered.")));
    }

    [Fact]
    public void AColonBeforeAQuotationIsAllowedWithoutAPrompt()
    {
        Assert.True(FlavourBriefs.MayBeSpoken("The sign read: \"Keep out.\""));
    }

    [Fact]
    public void CommentaryAheadOfADeliveryTagIsRejectedWithoutAPrompt()
    {
        Assert.False(FlavourBriefs.MayBeSpoken(Reasoning));
    }

    [Fact]
    public void ADeliveryTagInsideALineIsSaid()
    {
        Assert.True(FlavourBriefs.MayBeSpoken("Hold on, Commander. [sighs] Fine, you may dock."));
    }

    [Theory]
    [InlineData("cast")]
    [InlineData("narrated")]
    [InlineData("crew")]
    public void AClueLineThatEchoesTheClueIsSaid(string speaker)
    {
        const string clue = "Bay four was never empty.";

        var brief = speaker switch
        {
            "cast" => StoryClues.Speaking(clue, "Ren", "A tired dock hand."),
            "narrated" => StoryClues.Speaking(clue, narrated: true),
            _ => StoryClues.Speaking(clue, narrated: false),
        };

        Assert.True(FlavourBriefs.MayBeSpoken("Bay four was never empty, you know.", brief.Instruction));
    }

    private static string ZonePrompt(string key, string text)
    {
        var brief = FlavourBriefs.For(
            new Announcement("message.canned.STATION", text) { MessageKey = key + ";", CommsChannel = "npc" },
            personalityEnabled: true)!;

        return $"{brief.Speaker} {brief.Instruction}";
    }

    private static string AmbientPrompt() => Prompt(AmbientCallout.KeyPrefix + "Supercruise", "Long way between lights out here.");

    [Theory]
    [InlineData("\"You've cleared the no-fire zone, pilot.\" Freshly worded, no instruction given.")]
    [InlineData("You have left the no-fire zone, pilot. Notice only, no instruction.")]
    public void AZoneNoticeThatDescribesItselfIsRejected(string reply)
    {
        Assert.False(FlavourBriefs.MayBeSpoken(reply, ZonePrompt(StationNotices.Exited, "You have left the no-fire zone, pilot.")));
    }

    [Theory]
    [InlineData("Fills the silence with an idle remark, in the Witness's voice. Frame shift is doing the work.")]
    [InlineData("Filling the quiet while we cross. Everything we have is quieter than it was, Commander.")]
    [InlineData("*[Klaxon fading, a long low tick from the hull] Hull temperature has settled. We can breathe again.*")]
    [InlineData("Aye, but there is nothing said to answer. Let us go on.")]
    public void AnIdleRemarkThatDescribesItselfIsRejected(string reply)
    {
        Assert.False(FlavourBriefs.MayBeSpoken(reply, AmbientPrompt()));
    }

    [Theory]
    [InlineData("sighs quietly Traffic control has us logged.")]
    [InlineData("sighs. Traffic control has us logged.")]
    [InlineData("chuckles Traffic control has us logged.")]
    [InlineData("quietly Traffic control has us logged.")]
    [InlineData("clears throat Traffic control has us logged.")]
    [InlineData("*Traffic control has us logged.*")]
    public void AnUnbracketedStageDirectionIsRejected(string reply)
    {
        Assert.False(FlavourBriefs.MayBeSpoken(reply, AmbientPrompt()));
        Assert.False(FlavourBriefs.MayBeSpoken(reply));
    }

    [Theory]
    [InlineData("*sighs* Traffic control has us logged.")]
    [InlineData("(quietly) Traffic control has us logged.")]
    [InlineData("\"Traffic control has us logged.\" Short and dry.")]
    [InlineData("“Traffic control has us logged” Short and dry.")]
    public void ADirectionOrCommentaryAroundARewordedLineIsRejected(string reply)
    {
        Assert.False(FlavourBriefs.MayBeSpoken(reply, AmbientPrompt()));
    }

    [Theory]
    [InlineData("Quietly does it, Commander.")]
    [InlineData("\"Rust Bucket\" is running well tonight, Commander.")]
    [InlineData("The scoop is quiet, and so is the silence behind it.")]
    [InlineData("We have nothing to answer for out here.")]
    [InlineData("[sighs] Traffic control has us logged.")]
    [InlineData("I *never* liked this star.")]
    public void AnOrdinaryLineNearADirectionIsSaid(string reply)
    {
        Assert.True(FlavourBriefs.MayBeSpoken(reply, AmbientPrompt()));
    }

    [Theory]
    [InlineData("\"Request granted, you're cleared to dock.\"", "Request granted, you're cleared to dock.")]
    [InlineData("“Request granted, you're cleared to dock.”", "Request granted, you're cleared to dock.")]
    [InlineData("[flat] \"Request granted, you're cleared to dock.\"", "[flat] Request granted, you're cleared to dock.")]
    public async Task AReplyThatIsOnlyAQuotedSentenceIsSpokenWithoutItsQuotationMarks(string reply, string spoken)
    {
        var said = await Vary("message.canned.STATION", "Docking request granted.", reply);

        Assert.Equal(spoken, said?.Text);
    }

    [Fact]
    public async Task ACleanStationRewordingIsSpokenUnchanged()
    {
        var said = await Vary("message.canned.STATION", "Docking request granted.", "Request granted, you're cleared to dock.");

        Assert.Equal("Request granted, you're cleared to dock.", said?.Text);
    }

    [Fact]
    public async Task ACleanCarrierRewordingIsSpokenUnchanged()
    {
        var said = await Vary("carrier.comms", "Docking request granted.", "Docking granted, Commander.");

        Assert.Equal("Docking granted, Commander.", said?.Text);
    }
}
