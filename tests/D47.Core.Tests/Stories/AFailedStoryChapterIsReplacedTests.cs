using D47.Core.Adventures;
using D47.Core.Stories;
using D47.Core.Tests.Conversation;
using Xunit;
using static D47.Core.Tests.Stories.StoryFixtures;

namespace D47.Core.Tests.Stories;

/// <summary>A story chapter whose failsOn trigger matched is stored as failed, archived, and written again in its place.</summary>
public sealed class AFailedStoryChapterIsReplacedTests
{
    private static readonly AdventureTrigger Bounty = new() { Kind = TriggerKind.Bounty };

    private static StoryFixtures Fixtures(params string[] rounds) =>
        new(new RoundScriptedLlmProvider([.. rounds.Select(round => RoundScriptedLlmProvider.Saying(round))]));

    private static D47.Core.Journal.JournalEvent BountyAt(DateTimeOffset at) =>
        D47.Core.Tests.Adventures.AdventureFixtures.Event($$"""{ "timestamp":"{{D47.Core.Tests.Adventures.AdventureFixtures.Stamp(at)}}", "event":"Bounty", "Rewards":[{"Faction":"Federation","Reward":500}], "Target":"sidewinder", "TotalReward":500, "VictimFaction":"Pirates" }""");

    private static void FailOnBounty(StoryFixtures fixtures, string key)
    {
        var chapter = fixtures.Book.Store.Find("F1", key)!;

        Assert.Null(fixtures.Book.Write("F1", chapter with { Beats = [.. chapter.Beats.Select((beat, index) => index == 0 ? beat with { FailsOn = [Bounty] } : beat)] }));
    }

    private static async Task Replace(StoryFixtures fixtures, DateTimeOffset at)
    {
        var storing = fixtures.Director.Tick("F1", at);
        Assert.NotNull(storing);
        Assert.Null(await storing);

        var writing = fixtures.Director.Tick("F1", at);
        Assert.NotNull(writing);
        Assert.Null(await writing);
    }

    [Fact]
    public async Task TheFirstChapterFailsAndAnotherTakesItsPlace()
    {
        using var fixtures = Fixtures(Lines(), NothingObjected, Lines(), NothingObjected);
        Assert.Null(await fixtures.Director.PickAsync("F1", Id, Now, CancellationToken.None));

        var first = Assert.Single(fixtures.Stories.Current("F1")!.Chapters);
        FailOnBounty(fixtures, first);

        fixtures.Book.Observe(BountyAt(Now.AddMinutes(1)), "F1");
        Assert.True(fixtures.Book.Standing("F1", first)!.IsFailed);

        await Replace(fixtures, Now.AddMinutes(2));

        var story = fixtures.Stories.Current("F1")!;
        var replacement = Assert.Single(story.Chapters);
        Assert.NotEqual(first, replacement);
        Assert.True(fixtures.Book.Store.Find("F1", replacement)!.IsActive);
        Assert.Null(fixtures.Book.Store.Find("F1", first));

        var archived = fixtures.Director.Archive.Find("F1", story, first)!;
        Assert.Equal(AdventureEnding.Failed, archived.Adventure.Ending!.Name);
        Assert.Equal(story.PickedAt, archived.PickedAt);

        Assert.Null(fixtures.Director.Tick("F1", Now.AddMinutes(3)));
    }

    [Fact]
    public async Task ALaterChapterFailsAndTheFinaleDoesNotAdvance()
    {
        using var fixtures = Fixtures(Lines(), NothingObjected, NextLines, NothingObjected, NextLines, NothingObjected);
        Assert.Null(await fixtures.Director.PickAsync("F1", Id, Now, CancellationToken.None));

        var first = Assert.Single(fixtures.Stories.Current("F1")!.Chapters);
        fixtures.Finish("F1", first, Now);
        Assert.Null(await fixtures.Director.Tick("F1", Now.AddDays(3))!);

        var before = fixtures.Stories.Current("F1")!;
        var failed = before.Chapters[1];
        FailOnBounty(fixtures, failed);

        var failedAt = Now.AddDays(3).AddMinutes(1);
        var failedTitle = fixtures.Book.Store.Find("F1", failed)!.Beats[0].Title;
        var asked = fixtures.Provider.Requests.Count;
        fixtures.Book.Observe(BountyAt(failedAt), "F1");

        await Replace(fixtures, failedAt.AddMinutes(1));

        var story = fixtures.Stories.Current("F1")!;
        Assert.Equal(2, story.Chapters.Count);
        Assert.Equal(first, story.Chapters[0]);
        Assert.NotEqual(failed, story.Chapters[1]);
        Assert.Equal(before.FinaleFrom, story.FinaleFrom);
        Assert.Equal(before.FinaleChapter, story.FinaleChapter);

        var replacement = fixtures.Book.Store.Find("F1", story.Chapters[1])!;
        Assert.Equal(first, replacement.Follows);
        Assert.Contains(failed, fixtures.Director.Archive.For("F1").Where(chapter => chapter.Of(story)).Select(chapter => chapter.Adventure.Key));

        var ask = fixtures.Asks[^1];
        Assert.Equal(first, ask.Chapter!.Previous.Key);
        Assert.Equal(failed, ask.Failed!.Previous.Key);
        Assert.Contains(failedTitle, ask.Failed.Previous.Ending!.Reason);

        var prompts = fixtures.Provider.Requests.Skip(asked).Select(request => request.Prompt.History[0].Text).ToList();
        Assert.Contains(prompts, prompt => prompt.Contains("An earlier attempt at this chapter failed", StringComparison.Ordinal));
        Assert.DoesNotContain(prompts, prompt => prompt.Contains("Write the next chapter, not a retelling", StringComparison.Ordinal));
    }

    public enum Opened
    {
        Narrated,
        Remembered,
        NoBeacon,
    }

    public enum Ended
    {
        Failed,
        Rewritten,
        Detoured,
    }

    /// <summary>A story on chapter one, picked with its beacon scan narrated or remembered, or with no beacon.</summary>
    private static async Task<StoryFixtures> OnChapterOne(Opened opened)
    {
        var fixtures = new StoryFixtures(
            new RoundScriptedLlmProvider([.. Enumerable.Range(0, 3).SelectMany(_ => new[] { Lines(), NothingObjected }).Select(round => RoundScriptedLlmProvider.Saying(round))]),
            Paced(opened == Opened.Narrated ? StoryPacing.OneWeek : StoryPacing.OneYear),
            opened == Opened.NoBeacon ? Card with { Beacon = null } : null);

        if (opened == Opened.Remembered)
        {
            fixtures.Stories.Save("F1", new Story
            {
                Id = Other.Id,
                Title = Other.Title,
                PublicLayer = Other.Describe(),
                ClueCount = StoryPacing.OneYear.Clues,
                State = StoryState.Finished,
                PickedAt = Now.AddDays(-200),
                BeaconScanAt = Now.AddDays(-199),
                BeaconSystems = [BeaconAddress],
                StoppedAt = Now.AddDays(-1),
            });
        }

        Assert.Null(await fixtures.Director.PickAsync("F1", Id, Now, CancellationToken.None));

        var story = fixtures.Stories.Current("F1")!;
        Assert.Equal((opened == Opened.Narrated, opened == Opened.Remembered), (story.BeaconNarrated, story.BeaconsRemembered > 0));

        return fixtures;
    }

    private static async Task ReplaceChapterOne(StoryFixtures fixtures, Ended ended, DateTimeOffset at)
    {
        var first = Assert.Single(fixtures.Stories.Current("F1")!.Chapters);

        switch (ended)
        {
            case Ended.Failed:
                FailOnBounty(fixtures, first);
                fixtures.Book.Observe(BountyAt(at), "F1");
                await Replace(fixtures, at.AddMinutes(1));
                break;

            case Ended.Rewritten:
                Assert.Null(fixtures.Director.RewriteChapter("F1", at));
                Assert.Null(await fixtures.Director.Tick("F1", at.AddMinutes(1))!);
                break;

            default:
                var arrive = new AdventureTrigger { Kind = TriggerKind.Arrive, System = "Detour Star", SystemAddress = 9_900_000_001 };
                Assert.Null(fixtures.Director.SetDetour("F1", arrive, "Fit a scoop", "I need a fuel scoop.", at));
                fixtures.Book.Observe(D47.Core.Tests.Adventures.AdventureFixtures.Jump(9_900_000_001, at.AddMinutes(1), "Detour Star"), "F1");
                Assert.Null(await fixtures.Director.Tick("F1", at.AddMinutes(2))!);
                break;
        }

        Assert.NotEqual(first, Assert.Single(fixtures.Stories.Current("F1")!.Chapters));
    }

    [Theory]
    [InlineData(Opened.Narrated, Ended.Failed)]
    [InlineData(Opened.Narrated, Ended.Rewritten)]
    [InlineData(Opened.Narrated, Ended.Detoured)]
    [InlineData(Opened.Remembered, Ended.Failed)]
    [InlineData(Opened.Remembered, Ended.Rewritten)]
    [InlineData(Opened.Remembered, Ended.Detoured)]
    [InlineData(Opened.NoBeacon, Ended.Failed)]
    [InlineData(Opened.NoBeacon, Ended.Rewritten)]
    [InlineData(Opened.NoBeacon, Ended.Detoured)]
    public async Task AReplacementForChapterOneIsWrittenAtActOneAndGivesNoClue(Opened opened, Ended ended)
    {
        using var fixtures = await OnChapterOne(opened);
        var original = Assert.Single(fixtures.Asks).Story!;

        await ReplaceChapterOne(fixtures, ended, Now.AddMinutes(1));

        var replacement = fixtures.Asks[^1].Story!;
        Assert.Equal(2, fixtures.Asks.Count);
        Assert.Equal(1, replacement.Chapter);
        Assert.Equal("Act one", replacement.Stage);
        Assert.Equal(original.StageBeats, replacement.StageBeats);
        Assert.Equal(
            opened == Opened.Narrated
                ? ["openingImage", "catalyst", "breakIntoTwo"]
                : ["openingImage", "themeStated", "setUp", "catalyst", "debate", "breakIntoTwo"],
            replacement.StageBeats!.Select(beat => beat.Key));

        var key = fixtures.Stories.Current("F1")!.CurrentChapter!;
        fixtures.Finish("F1", key, Now.AddHours(1));

        Assert.True(fixtures.Book.Standing("F1", key)!.IsDone);
        Assert.Null(fixtures.Director.ClueDue("F1"));
    }

    [Theory]
    [InlineData(Opened.Narrated)]
    [InlineData(Opened.Remembered)]
    [InlineData(Opened.NoBeacon)]
    public async Task AReplacementForChapterOneAfterAJumpStaysPastActOne(Opened opened)
    {
        using var fixtures = await OnChapterOne(opened);

        Assert.Null(await fixtures.Director.JumpAsync("F1", StoryJumpTarget.AtClue(1), Now.AddMinutes(1), CancellationToken.None));

        var jumped = fixtures.Asks[^1].Story!;
        Assert.Equal(StoryClues.StageName(fixtures.Stories.Current("F1")!.Pacing.Stages[1]), jumped.Stage);

        await ReplaceChapterOne(fixtures, Ended.Failed, Now.AddMinutes(5));

        var replacement = fixtures.Asks[^1].Story!;
        Assert.Equal(3, fixtures.Asks.Count);
        Assert.Equal(1, replacement.Chapter);
        Assert.Equal(jumped.Stage, replacement.Stage);
        Assert.Equal(jumped.StageBeats, replacement.StageBeats);
    }

    [Fact]
    public async Task AReplacementForChapterTwoKeepsItsStage()
    {
        using var fixtures = await OnChapterOne(Opened.Narrated);
        fixtures.Finish("F1", fixtures.Stories.Current("F1")!.CurrentChapter!, Now);
        Assert.Null(await fixtures.Director.Tick("F1", Now.AddHours(1))!);

        var original = fixtures.Asks[^1].Story!;
        Assert.Equal("Break into Two", original.Stage);

        FailOnBounty(fixtures, fixtures.Stories.Current("F1")!.Chapters[1]);
        fixtures.Book.Observe(BountyAt(Now.AddHours(2)), "F1");
        await Replace(fixtures, Now.AddHours(3));

        var replacement = fixtures.Asks[^1].Story!;
        Assert.Equal(3, fixtures.Asks.Count);
        Assert.Equal(2, replacement.Chapter);
        Assert.Equal(original.Stage, replacement.Stage);
        Assert.Equal(original.StageBeats, replacement.StageBeats);
    }
}
