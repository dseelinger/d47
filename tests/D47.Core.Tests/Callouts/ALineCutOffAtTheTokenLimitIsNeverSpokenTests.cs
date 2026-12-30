using D47.Core.Callouts;
using D47.Core.Conversation;
using D47.Core.Tests.Conversation;
using Xunit;

namespace D47.Core.Tests.Callouts;

/// <summary>
/// A reply that stopped at its token ceiling: a chatter script loses its last line, a reworded callout is said as
/// written, and a narration keeps its complete sentences.
/// </summary>
public class ALineCutOffAtTheTokenLimitIsNeverSpokenTests
{
    private const string Notice = "No fire zone entered.";

    private static Task<FlavourReply> Reply(string text, bool cut, string instruction = "Say something.") =>
        FlavourTurn.AskForAsync(
            new FakeLlmProvider(
                new LlmStreamEvent.TextDelta(text),
                new LlmStreamEvent.Completed(LlmUsage.None, cut ? LlmStopReason.MaxTokens : LlmStopReason.Completed)),
            model: null,
            persona: null,
            aboutMe: null,
            instruction,
            gameState: null,
            spend: null,
            prices: null,
            logger: null,
            purpose: SpendPurposes.NpcChatter,
            cancellationToken: TestContext.Current.CancellationToken);

    private static Task<Announcement?> Vary(string key, string authored, string reply, bool cut) =>
        new Rewording(new RewordChance(new Random(1)), null).VaryAsync(
            new Announcement(key, authored),
            hasModel: true,
            personalityEnabled: true,
            rewordPercent: 100,
            () => ShipFacts.Unknown,
            "Jameson",
            (brief, instruction, token) => Reply(reply, cut, instruction));

    private static async Task<IEnumerable<string>> Chatter(string script, bool cut, NpcChatterKind kind = NpcChatterKind.Passersby) =>
        NpcChatter.Parse((await Reply(script, cut)).FullLines, kind).Select(line => line.Text);

    [Fact]
    public async Task ACutOffExchangeLosesItsLastLine() =>
        Assert.Equal(
            ["Morning, Voss.", "Morning. Busy lane."],
            await Chatter("Marsh: Morning, Voss.\nVoss: Morning. Busy lane.\nMarsh: Thanks. Could the hangar f", cut: true));

    [Fact]
    public async Task ACutOffExchangeLeftWithOneLineIsNotSpoken() =>
        Assert.Empty(await Chatter("Marsh: Morning, Voss.\nVoss: Did I ever tell you", cut: true));

    [Fact]
    public async Task ACutOffHailKeepsACompleteLineAndIsSilentWithoutOne()
    {
        Assert.Equal(["Nice paint."], await Chatter("Marsh: Nice paint.\nMarsh: Did I ev", cut: true, NpcChatterKind.Hail));
        Assert.Empty(await Chatter("Marsh: Did I ever tell you", cut: true, NpcChatterKind.Hail));
    }

    [Fact]
    public async Task AnUncutExchangeKeepsEveryLine() =>
        Assert.Equal(["Morning, Voss.", "Morning"], await Chatter("Marsh: Morning, Voss.\nVoss: Morning", cut: false));

    [Fact]
    public async Task ACutOffRewordingIsSaidAsWritten() =>
        Assert.Equal(Notice, (await Vary("message.canned.STATION", Notice, "No fire zone entered. Weapons st", cut: true))?.Text);

    [Fact]
    public async Task AnUncutRewordingIsSaid()
    {
        const string Reworded = "No fire zone entered. Weapons stowed";

        Assert.Equal(Reworded, (await Vary("message.canned.STATION", Notice, Reworded, cut: false))?.Text);
    }

    [Theory]
    [InlineData("The dock went quiet. Nobody spoke. The Command", "The dock went quiet. Nobody spoke.")]
    [InlineData("The dock went quiet. Nobody spoke.", "The dock went quiet. Nobody spoke.")]
    [InlineData("The dock went quiet. It was run by Dr. Hale and", "The dock went quiet.")]
    [InlineData("The dock went quiet. It was run by Dr.", "The dock went quiet.")]
    public async Task ACutOffNarrationKeepsItsCompleteSentences(string reply, string expected) =>
        Assert.Equal(expected, (await Vary(NarratorCallout.Key, string.Empty, reply, cut: true))?.Text);

    [Theory]
    [InlineData(NarratorCallout.Key, "")]
    [InlineData(NarratorCallout.NudgePrefix + "some-story", "The next step is at Lave.")]
    public async Task ACutOffNarrationWithNoCompleteSentenceIsDropped(string key, string authored) =>
        Assert.Null(await Vary(key, authored, "S", cut: true));

    [Fact]
    public async Task AnUncutNarrationIsUnchanged() =>
        Assert.Equal("The dock went quiet, and then", (await Vary(NarratorCallout.Key, string.Empty, "The dock went quiet, and then", cut: false))?.Text);
}
