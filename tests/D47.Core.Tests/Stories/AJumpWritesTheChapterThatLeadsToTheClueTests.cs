using D47.Core.Stories;
using D47.Core.Tests.Conversation;
using Xunit;
using static D47.Core.Tests.Stories.StoryFixtures;

namespace D47.Core.Tests.Stories;

/// <summary>A story can be moved forward: the chapter written in place of the current one gives the chosen clue, or opens the finale.</summary>
public sealed class AJumpWritesTheChapterThatLeadsToTheClueTests
{
    private static Story Running(StoryPacing pacing) => new()
    {
        Id = Id,
        Title = Card.Title,
        PublicLayer = Card.Describe(),
        ClueCount = pacing.Clues,
        PickedAt = Now,
        BeaconScanAt = Now,
        ClueChapter = 1,
        Chapters = ["one", "two"],
    };

    public static TheoryData<string, int> EveryClue()
    {
        var data = new TheoryData<string, int>();

        foreach (var pacing in StoryPacing.All)
        {
            for (var clue = 0; clue < pacing.Clues; clue++)
            {
                data.Add(pacing.Key, clue);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(EveryClue))]
    public void TheChosenClueIsDueWhenTheChapterIsFinishedAndTheNextIsNot(string key, int clue)
    {
        var pacing = StoryPacing.Find(key)!;
        var jumped = StoryJump.Jump(Running(pacing), StoryJumpTarget.AtClue(clue), Now)!;

        Assert.Equal(pacing.Stages[clue], StoryClues.Stage(jumped));
        Assert.Null(StoryClues.Due(jumped, chapterDone: false));
        Assert.Equal(new StoryClueDue(Id, clue), StoryClues.Due(jumped, chapterDone: true));
        Assert.Null(StoryClues.Due(jumped with { CluesGiven = clue + 1, ClueChapter = 2 }, chapterDone: true));
    }

    [Fact]
    public void TheFinaleIsDueAfterAJumpToItForEveryLength() =>
        Assert.All(StoryPacing.All, pacing => Assert.True(StoryClues.FinaleDue(StoryJump.Jump(Running(pacing), StoryJumpTarget.Finale, Now)!), pacing.Key));

    [Fact]
    public void AStoryWithNoBeaconScanGetsOneAndAnotherKeepsItsOwn()
    {
        var before = Running(StoryPacing.OneYear) with { BeaconScanAt = null, ClueChapter = null };

        Assert.Equal(Now.AddDays(2), StoryJump.Jump(before, StoryJumpTarget.AtClue(0), Now.AddDays(2))!.BeaconScanAt);
        Assert.Equal(Now, StoryJump.Jump(Running(StoryPacing.OneYear), StoryJumpTarget.AtClue(0), Now.AddDays(2))!.BeaconScanAt);
    }

    [Fact]
    public void AJumpFromChapterOneOfAStoryOpenedAfterItsScanLeavesActOne()
    {
        var opened = Running(StoryPacing.OneWeek) with { BeaconNarrated = true, Chapters = [] };

        Assert.Equal(StoryStage.ActOne, StoryClues.Stage(opened));
        Assert.Equal(StoryStage.Midpoint, StoryClues.Stage(StoryJump.Jump(opened, StoryJumpTarget.AtClue(1), Now)!));
    }

    [Fact]
    public void AJumpBehindTheCluesGivenIsRefused()
    {
        var story = Running(StoryPacing.OneYear) with { CluesGiven = 3 };

        Assert.NotNull(StoryJump.Refusal(story, StoryJumpTarget.AtClue(2)));
        Assert.Null(StoryJump.Jump(story, StoryJumpTarget.AtClue(2), Now));
        Assert.Null(StoryJump.Refusal(story, StoryJumpTarget.AtClue(3)));
    }

    [Fact]
    public void AJumpPastTheLastClueIsRefused() =>
        Assert.NotNull(StoryJump.Refusal(Running(StoryPacing.OneYear), StoryJumpTarget.AtClue(StoryPacing.OneYear.Clues)));

    [Fact]
    public void AStoryInItsFinaleIsNotJumped()
    {
        var story = Running(StoryPacing.OneYear) with { FinaleFrom = 1 };

        Assert.NotNull(StoryJump.Refusal(story, StoryJumpTarget.Finale));
        Assert.Null(StoryJump.Jump(story, StoryJumpTarget.Finale, Now));
    }

    [Fact]
    public void AStoryThatIsNotCurrentIsNotJumped()
    {
        foreach (var state in new[] { StoryState.Abandoned, StoryState.Ended, StoryState.Finished })
        {
            Assert.NotNull(StoryJump.Refusal(Running(StoryPacing.OneYear) with { State = state }, StoryJumpTarget.AtClue(0)));
        }
    }

    [Trait("Category", "Integration")]
    [Fact]
    public async Task TheDirectorWritesTheChapterInPlaceOfTheCurrentOneAndItGivesTheClue()
    {
        using var fixtures = new StoryFixtures(new RoundScriptedLlmProvider(
            RoundScriptedLlmProvider.Saying(Lines()),
            RoundScriptedLlmProvider.Saying(NothingObjected),
            RoundScriptedLlmProvider.Saying(NextLines),
            RoundScriptedLlmProvider.Saying(NothingObjected)));

        Assert.Null(await fixtures.Director.PickAsync("F1", Id, Now, CancellationToken.None));

        var first = Assert.Single(fixtures.Stories.Current("F1")!.Chapters);

        Assert.Null(await fixtures.Director.JumpAsync("F1", StoryJumpTarget.AtClue(1), Now.AddDays(1), CancellationToken.None));

        var story = fixtures.Stories.Current("F1")!;
        var chapter = Assert.Single(story.Chapters);

        Assert.Equal(StoryState.Running, story.State);
        Assert.NotEqual(first, chapter);
        Assert.Null(fixtures.Book.Store.Find("F1", first));
        Assert.True(fixtures.Book.Store.Find("F1", chapter)!.IsActive);
        Assert.Equal("Fun and Games", fixtures.Asks[^1].Story!.Stage);
        Assert.Null(fixtures.Director.ClueDue("F1"));

        fixtures.Finish("F1", chapter, Now.AddDays(1));

        Assert.Equal(new StoryClueDue(Id, 1), fixtures.Director.ClueDue("F1"));
    }
}
