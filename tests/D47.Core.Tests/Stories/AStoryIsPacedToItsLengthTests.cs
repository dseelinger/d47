using D47.Core.Storage;
using D47.Core.Stories;
using D47.Core.Tests.Conversation;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using static D47.Core.Tests.Stories.StoryFixtures;

namespace D47.Core.Tests.Stories;

/// <summary>A story's clues, finale, stages and beats follow the length it was picked with.</summary>
public sealed class AStoryIsPacedToItsLengthTests
{
    private static readonly Story Week = new()
    {
        Id = Id,
        Title = Card.Title,
        PublicLayer = Card.Describe(),
        Length = StoryPacing.OneWeek.Key,
        PickedAt = Now,
        BeaconScanAt = Now,
        Chapters = ["one"],
        ClueChapter = 1,
    };

    private static readonly Story ThreeDays = Week with { Length = StoryPacing.ThreeDays.Key };

    [Fact]
    public void AFiveChapterStorysCluesComeWithItsSecondAndThirdChapters()
    {
        Assert.Null(StoryClues.Due(Week, chapterDone: true));
        Assert.Equal(new StoryClueDue(Id, 0), StoryClues.Due(Week with { Chapters = ["one", "two"] }, chapterDone: true));

        var oneGiven = Week with { Chapters = ["one", "two"], CluesGiven = 1, ClueChapter = 2 };
        var third = oneGiven with { Chapters = ["one", "two", "three"] };

        Assert.Null(StoryClues.Due(oneGiven, chapterDone: true));
        Assert.Null(StoryClues.Due(third, chapterDone: false));
        Assert.Equal(new StoryClueDue(Id, 1), StoryClues.Due(third, chapterDone: true));
        Assert.False(StoryClues.FinaleDue(third));
        Assert.True(StoryClues.FinaleDue(third with { CluesGiven = 2 }));
        Assert.Null(StoryClues.Due(third with { CluesGiven = 2, Chapters = ["one", "two", "three", "four"] }, chapterDone: true));
    }

    [Fact]
    public void AWeekEndsWithItsSecondFinaleChapter()
    {
        var first = Week with { Chapters = ["one", "two"], FinaleFrom = 2, CluesGiven = 3 };
        var second = first with { Chapters = ["one", "two", "three"], CluesGiven = 4 };

        Assert.False(StoryClues.AtTheEnd(first));
        Assert.Equal(new StoryClueDue(Id, 3, Finale: true), StoryClues.Due(second with { CluesGiven = 3 }, chapterDone: false));
        Assert.Null(StoryClues.Due(second, chapterDone: true));
        Assert.True(StoryClues.AtTheEnd(second));
    }

    [Trait("Category", "Integration")]
    [Fact]
    public async Task AWeekLongStoryFinishesAfterItsSecondFinaleChapter()
    {
        using var fixtures = StoryFixtures.ScriptedWith(Lines());

        Assert.Null(await fixtures.Director.PickAsync("F1", Id, Now, CancellationToken.None));

        var last = fixtures.Stories.Current("F1")!.CurrentChapter!;

        fixtures.Stories.Update("F1", Id, story => story with
        {
            Length = StoryPacing.OneWeek.Key,
            Chapters = ["one", "two", last],
            FinaleFrom = 2,
            CluesGiven = 4,
            BeaconScanAt = Now,
        });

        fixtures.Finish("F1", last, Now);

        Assert.Null(await fixtures.Director.Tick("F1", Now.AddDays(10))!);
        Assert.Equal(StoryState.Finished, fixtures.Stories.Find("F1", Id)!.State);
        Assert.Single(fixtures.Asks);
    }

    [Fact]
    public void AThreeDayStoryGetsOnlyTheShortSheet()
    {
        Assert.Equal(StoryStage.BreakIntoTwo, StoryClues.Stage(ThreeDays));
        Assert.Equal(["breakIntoTwo"], Keys(StoryStage.BreakIntoTwo));

        Assert.Equal(StoryStage.Midpoint, StoryClues.Stage(ThreeDays with { CluesGiven = 1 }));
        Assert.Equal(["midpoint"], Keys(StoryStage.Midpoint));

        Assert.Equal(["openingImage", "catalyst", "breakIntoTwo"], Keys(StoryStage.ActOne));
        Assert.Equal(["finale", "finalImage"], Keys(StoryStage.Finale, finale: 1));
    }

    [Theory]
    [InlineData("3-days", 0, StoryStage.BreakIntoTwo)]
    [InlineData("3-days", 1, StoryStage.Midpoint)]
    [InlineData("1-week", 2, StoryStage.AllIsLost)]
    [InlineData("2-weeks", 1, StoryStage.FunAndGames)]
    [InlineData("2-weeks", 4, StoryStage.AllIsLost)]
    [InlineData("1-month", 3, StoryStage.Midpoint)]
    [InlineData("1-month", 5, StoryStage.AllIsLost)]
    [InlineData("3-months", 3, StoryStage.FunAndGames)]
    [InlineData("3-months", 5, StoryStage.BadGuysCloseIn)]
    [InlineData("3-months", 7, StoryStage.DarkNightOfTheSoul)]
    [InlineData("6-months", 4, StoryStage.FunAndGames)]
    [InlineData("6-months", 8, StoryStage.DarkNightOfTheSoul)]
    public void EachLengthHasItsOwnStages(string length, int given, StoryStage stage) =>
        Assert.Equal(stage, StoryClues.Stage(Week with { Length = length, CluesGiven = given }));

    [Fact]
    public void EveryLengthHasAStageForEachNumberOfCluesGiven() =>
        Assert.All(StoryPacing.All, pacing => Assert.Equal(pacing.Clues + 1, pacing.Stages.Count));

    [Theory]
    [InlineData("3-days", 2, 1, "3 chapters")]
    [InlineData("1-week", 4, 2, "5 chapters")]
    [InlineData("2-weeks", 6, 2, "7 chapters")]
    [InlineData("1-month", 8, 3, "9 chapters")]
    [InlineData("3-months", 10, 3, "11 chapters")]
    [InlineData("6-months", 12, 4, "13 chapters")]
    [InlineData("1-year", 18, 4, "19 chapters")]
    public void EachLengthHasItsLinesFinaleAndName(string length, int lines, int finaleChapters, string name)
    {
        var pacing = StoryPacing.Find(length)!;

        Assert.Equal(lines, pacing.Lines);
        Assert.Equal(name, pacing.Name);
        Assert.Equal(finaleChapters, pacing.FinaleChapters);
    }

    [Theory]
    [InlineData("2-weeks", "one play session")]
    [InlineData("1-month", "one play session")]
    [InlineData("3-months", "one to three play sessions")]
    public void AChapterOfAStoryShorterThanElevenChaptersIsOnePlaySession(string length, string size) =>
        Assert.Equal(size, ChapterFit.Size(StoryPacing.Find(length)!));

    [Fact]
    public void TheFullSheetHasAllFifteenBeats() =>
        Assert.Equal(15, StoryPacing.ThreeMonths.BeatKeys.Count);

    [Trait("Category", "Integration")]
    [Fact]
    public async Task APickedStoryKeepsItsCardsLength()
    {
        using var fixtures = StoryFixtures.ScriptedWith(Lines());

        Assert.Null(await fixtures.Director.PickAsync("F1", Id, Now, CancellationToken.None));

        var story = fixtures.Stories.Current("F1")!;

        Assert.Equal(StoryPacing.OneYear.Key, story.Length);
        Assert.Contains("Length: 19 chapters", story.PublicLayer, StringComparison.Ordinal);
    }

    [Fact]
    public void AStorySavedWithoutALengthIsAYear()
    {
        var files = new MemoryFileSystem();
        var path = Path.Combine(@"C:\d47-test", "story.json");

        files.WriteText(
            path,
            """{"commanders":[{"frontierId":"F1","stories":[{"id":"old","title":"Old","publicLayer":"Old.","pickedAt":"2026-09-30T12:00:00+00:00"}]}]}""");

        var story = StoryStore.Open(path, files, NullLogger<StoryStore>.Instance).Current("F1")!;

        Assert.Equal(StoryPacing.OneYear.Key, story.Length);
        Assert.Same(StoryPacing.OneYear, story.Pacing);
    }

    private static string[] Keys(StoryStage stage, int? finale = null) =>
        [.. StoryClues.BeatKeys(StoryPacing.ThreeDays, stage, true, finale)];
}
