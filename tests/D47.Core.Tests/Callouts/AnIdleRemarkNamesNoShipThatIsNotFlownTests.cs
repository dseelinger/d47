using D47.Core.Callouts;
using D47.Core.Conversation;
using Microsoft.Extensions.Logging;
using Xunit;

namespace D47.Core.Tests.Callouts;

public class AnIdleRemarkNamesNoShipThatIsNotFlownTests
{
    private const string Authored = "Quiet out here, Commander.";
    private const string Eagle = "The Eagle is holding its line through it.";

    private static readonly Announcement Remark = new($"{AmbientCallout.KeyPrefix}supercruise", Authored);

    private static ShipFacts Flying(string? hull) => new() { FlownHull = hull };

    private static async Task<(Announcement? Said, List<string> Instructions, RecordingLogger Log)> Vary(
        Announcement announcement,
        ShipFacts facts,
        params string[] replies)
    {
        var instructions = new List<string>();
        var log = new RecordingLogger();

        var said = await new Rewording(new RewordChance(new Random(1)), log).VaryAsync(
            announcement,
            hasModel: true,
            personalityEnabled: true,
            rewordPercent: 100,
            () => facts,
            "Doug",
            (brief, instruction, token) =>
            {
                instructions.Add(instruction);
                return Task.FromResult(new FlavourReply(replies[Math.Min(instructions.Count - 1, replies.Length - 1)]));
            });

        return (said, instructions, log);
    }

    [Fact]
    public async Task AnotherHullIsAskedAgainWithTheFlownHullNamed()
    {
        var (said, instructions, log) = await Vary(
            Remark, Flying("Sidewinder"), Eagle, "Steady as she goes, Commander. Nothing on the scope.");

        Assert.Equal("Steady as she goes, Commander. Nothing on the scope.", said?.Text);
        Assert.Equal(2, instructions.Count);
        Assert.Contains("Sidewinder", instructions[1], StringComparison.Ordinal);
        Assert.Contains("no other ship", instructions[1], StringComparison.Ordinal);
        Assert.Contains(log.Entries, entry => entry.Level == LogLevel.Warning && entry.Message.Contains("another ship", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ARetryThatNamesAnotherHullFallsBackToTheAuthoredLine()
    {
        var (said, instructions, _) = await Vary(
            Remark, Flying("Sidewinder"), Eagle, "The Cobra Mk III would never have managed it.");

        Assert.Equal(2, instructions.Count);
        Assert.Equal(Authored, said?.Text);
    }

    [Theory]
    [InlineData("Eagle")]
    [InlineData("Imperial Eagle")]
    public async Task TheFlownHullMayBeNamed(string hull)
    {
        var (said, instructions, _) = await Vary(Remark, Flying(hull), Eagle);

        Assert.Equal(Eagle, said?.Text);
        Assert.Single(instructions);
    }

    [Fact]
    public async Task NoKnownHullRejectsNothing()
    {
        var (said, instructions, _) = await Vary(Remark, Flying(null), Eagle);

        Assert.Equal(Eagle, said?.Text);
        Assert.Single(instructions);
    }

    [Theory]
    [InlineData("An eagle-eyed watch on the scope, Commander.")]
    [InlineData("Quiet as a courier on a long haul.")]
    [InlineData("Like the hauler said, nothing out here.")]
    [InlineData("Even a Scout would find this dull.")]
    public async Task OnlyWholeCapitalisedHullNamesCount(string line)
    {
        var (said, instructions, _) = await Vary(Remark, Flying("Sidewinder"), line);

        Assert.Equal(line, said?.Text);
        Assert.Single(instructions);
    }

    [Fact]
    public async Task AKillLineThatNamesTheDestroyedHullIsStillSpoken()
    {
        const string Line = "That Eagle will not be back, Commander.";
        var kill = new Announcement(KillCallout.FirstKey, "First kill.");

        var (said, instructions, _) = await Vary(kill, Flying("Sidewinder"), Line);

        Assert.Equal(Line, said?.Text);
        Assert.Single(instructions);
    }

    [Fact]
    public void FlownHullComesFromTheShipTheStateFlies()
    {
        Assert.Null(ShipFacts.Of(null).FlownHull);
        Assert.Null(ShipFacts.Unknown.FlownHull);
    }
}
