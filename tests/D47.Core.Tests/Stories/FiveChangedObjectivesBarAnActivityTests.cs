using D47.Core.Adventures;
using D47.Core.Stories;
using D47.Core.Storage;
using D47.Core.Tests.Adventures;
using D47.Core.Tests.Conversation;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using static D47.Core.Tests.Adventures.AdventureFixtures;
using static D47.Core.Tests.Stories.StoryFixtures;

namespace D47.Core.Tests.Stories;

/// <summary>An activity the file counts five changes of is not asked for in any chapter.</summary>
public sealed class FiveChangedObjectivesBarAnActivityTests
{
    private const string Courier = "mission:Mission_Courier";

    private const string BarsPath = "activity-bars.json";

    private readonly MemoryFileSystem _barFiles = new();

    /// <summary>The bars read from a file counting <paramref name="times"/> changes of <paramref name="key"/> for a Commander.</summary>
    private ActivityBars Counted(string commander, string key, int times)
    {
        _barFiles.WriteText(BarsPath, $$$"""{"Changed":{"{{{commander}}}":{"{{{key}}}":{{{times}}} } } }""");

        var bars = new ActivityBars(BarsPath, _barFiles, NullLogger.Instance);
        bars.Load();

        return bars;
    }

    [Fact]
    public void FourChangesBarNothingAndFiveBarTheActivity()
    {
        Assert.Empty(Counted("F1", Courier, 4).Barred("F1"));
        Assert.Equal([Courier], Counted("F1", Courier, 5).Barred("F1"));
    }

    [Fact]
    public void AnotherCommandersCountsAreSeparate()
    {
        var bars = Counted("F1", Courier, 5);

        Assert.Equal([Courier], bars.Barred("F1"));
        Assert.Empty(bars.Barred("F2"));
    }

    [Fact]
    public void ABarOnAMissionFamilyRefusesEveryMissionWhoseFamilyStartsWithIt()
    {
        var bars = Counted("F1", Courier, 5);

        Assert.True(RefusedActivities.Refuses(bars.Barred("F1"), TriggerKind.Mission, "Mission_Courier_Boom"));
        Assert.False(RefusedActivities.Refuses(bars.Barred("F1"), TriggerKind.Mission, "Mission_Delivery"));
    }

    [Fact]
    public async Task ANewStoryChapterIsAskedWithTheBarAndDrawnNothingBarred()
    {
        using var fixtures = new StoryFixtures(new RoundScriptedLlmProvider(RoundScriptedLlmProvider.Saying("x"), RoundScriptedLlmProvider.Saying("x")));
        fixtures.Director.Bars = Counted("F1", "bounty", 5);

        fixtures.Stories.Save("F1", new Story
        {
            Id = Id,
            Title = Card.Title,
            PublicLayer = Card.Describe(),
            PickedAt = Now.AddDays(-30),
            BeaconScanAt = Now.AddDays(-20),
        });

        await fixtures.Director.WriteNextAsync("F1", Now, CancellationToken.None);

        Assert.NotEmpty(fixtures.Asks);
        Assert.All(fixtures.Asks, ask =>
        {
            Assert.Contains("bounty", ask.Story!.Refused!);
            Assert.DoesNotContain(ask.Story.Slots ?? [], slot => slot.Kind == TriggerKind.Bounty);
        });
        Assert.Empty(fixtures.Stories.Current("F1")!.Refused);
    }
}
