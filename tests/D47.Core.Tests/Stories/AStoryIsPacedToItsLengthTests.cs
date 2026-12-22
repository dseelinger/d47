using D47.Core.Storage;
using D47.Core.Stories;
using D47.Core.Tests.Conversation;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using static D47.Core.Tests.Stories.StoryFixtures;

namespace D47.Core.Tests.Stories;

/// <summary>A story's clues, finale, stages and beats follow the number of clues in its hidden entry when it was picked.</summary>
public sealed class AStoryIsPacedToItsLengthTests
{
    private static readonly Story Week = new()
    {
        Id = Id,
        Title = Card.Title,
        PublicLayer = Card.Describe(),
        ClueCount = StoryPacing.OneWeek.Clues,
        PickedAt = Now,
        BeaconScanAt = Now,
        Chapters = ["one"],
        ClueChapter = 1,
    };

    private static readonly Story ThreeDays = Week with { ClueCount = StoryPacing.ThreeDays.Clues };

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
            ClueCount = StoryPacing.OneWeek.Clues,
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
    [InlineData(1, 0, StoryStage.BreakIntoTwo)]
    [InlineData(1, 1, StoryStage.Midpoint)]
    [InlineData(2, 2, StoryStage.AllIsLost)]
    [InlineData(4, 1, StoryStage.FunAndGames)]
    [InlineData(4, 4, StoryStage.AllIsLost)]
    [InlineData(5, 3, StoryStage.Midpoint)]
    [InlineData(5, 5, StoryStage.AllIsLost)]
    [InlineData(7, 3, StoryStage.FunAndGames)]
    [InlineData(7, 5, StoryStage.BadGuysCloseIn)]
    [InlineData(7, 7, StoryStage.DarkNightOfTheSoul)]
    [InlineData(8, 4, StoryStage.FunAndGames)]
    [InlineData(8, 8, StoryStage.DarkNightOfTheSoul)]
    public void EachClueCountHasItsOwnStages(int clues, int given, StoryStage stage) =>
        Assert.Equal(stage, StoryClues.Stage(Week with { ClueCount = clues, CluesGiven = given }));

    [Fact]
    public void EveryPacingHasAStageForEachNumberOfCluesGiven() =>
        Assert.All(StoryPacing.All, pacing => Assert.Equal(pacing.Clues + 1, pacing.Stages.Count));

    [Theory]
    [InlineData(1, 2, 1, "3 chapters")]
    [InlineData(2, 4, 2, "5 chapters")]
    [InlineData(4, 6, 2, "7 chapters")]
    [InlineData(5, 8, 3, "9 chapters")]
    [InlineData(7, 10, 3, "11 chapters")]
    [InlineData(8, 12, 4, "13 chapters")]
    [InlineData(14, 18, 4, "19 chapters")]
    public void EachClueCountHasItsLinesFinaleAndName(int clues, int lines, int finaleChapters, string name)
    {
        var pacing = StoryPacing.ForClues(clues)!;

        Assert.Equal(lines, pacing.Lines);
        Assert.Equal(name, pacing.Name);
        Assert.Equal(finaleChapters, pacing.FinaleChapters);
    }

    [Theory]
    [InlineData(4, "one play session")]
    [InlineData(5, "one play session")]
    [InlineData(7, "one to three play sessions")]
    public void AChapterOfAStoryShorterThanElevenChaptersIsOnePlaySession(int clues, string size) =>
        Assert.Equal(size, ChapterFit.Size(StoryPacing.ForClues(clues)!));

    [Fact]
    public void TheFullSheetHasAllFifteenBeats() =>
        Assert.Equal(15, StoryPacing.ThreeMonths.BeatKeys.Count);

    [Trait("Category", "Integration")]
    [Fact]
    public async Task APickedStorySavesTheClueCountOfItsHiddenEntry()
    {
        using var fixtures = new StoryFixtures(new RoundScriptedLlmProvider(RoundScriptedLlmProvider.Saying(Lines())), Paced(StoryPacing.TwoWeeks));

        Assert.Null(await fixtures.Director.PickAsync("F1", Id, Now, CancellationToken.None));

        var story = fixtures.Stories.Current("F1")!;

        Assert.Equal(4, story.ClueCount);
        Assert.Same(StoryPacing.TwoWeeks, story.Pacing);
        Assert.DoesNotContain("Length", story.PublicLayer, StringComparison.Ordinal);
        Assert.DoesNotContain("Written for", story.PublicLayer, StringComparison.Ordinal);

        var saved = fixtures.Files.ReadText(fixtures.StoryPath)!;

        Assert.Contains("\"clueCount\": 4", saved, StringComparison.Ordinal);
        Assert.DoesNotContain("\"length\"", saved, StringComparison.Ordinal);
        Assert.Same(StoryPacing.TwoWeeks, StoryStore.Open(fixtures.StoryPath, fixtures.Files, NullLogger<StoryStore>.Instance).Current("F1")!.Pacing);
    }

    [Fact]
    public void AStorySavedWithoutALengthOrAClueCountHasFourteenClues()
    {
        var files = new MemoryFileSystem();
        var path = Path.Combine(@"C:\d47-test", "story.json");

        files.WriteText(
            path,
            """{"commanders":[{"frontierId":"F1","stories":[{"id":"old","title":"Old","publicLayer":"Old.","pickedAt":"2026-09-30T12:00:00+00:00"}]}]}""");

        var story = StoryStore.Open(path, files, NullLogger<StoryStore>.Instance).Current("F1")!;

        Assert.Equal(14, story.ClueCount);
        Assert.Same(StoryPacing.OneYear, story.Pacing);
    }

    /// <summary>A format 3 run as v1.93.3 saved it.</summary>
    [Theory]
    [InlineData("3-days", 1)]
    [InlineData("1-week", 2)]
    [InlineData("2-weeks", 4)]
    [InlineData("1-month", 5)]
    [InlineData("3-months", 7)]
    [InlineData("6-months", 8)]
    [InlineData("1-year", 14)]
    public void ARunSavedWithALengthKeepsItsChapterAndItsPacing(string length, int clues)
    {
        var files = new MemoryFileSystem();
        var path = Path.Combine(@"C:\d47-test", "story.json");
        var layer = "The Test Story \u2014 Quiet test.\\r\\nGenre: Whydunit\\r\\nLength: 9 chapters\\r\\nWritten for: For a mid-range commander: some ship engineering done.\\r\\n"
            + "The core aboard once the beacon is scanned: Archivist\\r\\nIn the Commander's words: \\\"Length: 9 chapters of my life.\\\"";

        files.WriteText(
            path,
            $$"""{"commanders":[{"frontierId":"F1","stories":[{"id":"old","format":3,"title":"Old","publicLayer":"{{layer}}","length":"{{length}}","chapters":["one","two"],"cluesGiven":1,"clueChapter":1,"beaconScanAt":"2026-09-30T12:00:00+00:00","pickedAt":"2026-09-30T12:00:00+00:00"}]}]}""");

        var store = StoryStore.Open(path, files, NullLogger<StoryStore>.Instance);
        var story = store.Current("F1")!;

        Assert.Equal(clues, story.ClueCount);
        Assert.Same(StoryPacing.Find(length), story.Pacing);
        Assert.Equal("two", story.CurrentChapter);
        Assert.Equal(1, story.CluesGiven);
        Assert.Equal(
            "The Test Story \u2014 Quiet test.\r\nGenre: Whydunit\r\nThe core aboard once the beacon is scanned: Archivist\r\nIn the Commander's words: \"Length: 9 chapters of my life.\"",
            story.PublicLayer);

        store.Update("F1", "old", saved => saved with { Sessions = 2 });

        Assert.DoesNotContain("\"length\"", files.ReadText(path)!, StringComparison.Ordinal);
        Assert.Same(StoryPacing.Find(length), StoryStore.Open(path, files, NullLogger<StoryStore>.Instance).Current("F1")!.Pacing);
    }

    [Trait("Category", "Integration")]
    [Fact]
    public async Task TheChapterWriterIsToldNoLevelAndThatWhatIsTrueNowWins()
    {
        using var fixtures = StoryFixtures.ScriptedWith(Lines());

        Assert.Null(await fixtures.Director.PickAsync("F1", Id, Now, CancellationToken.None));

        var prompt = fixtures.Provider.Requests[0].Prompt.History[0].Text;

        Assert.Contains("about ships, credits or ranks, what is true right now wins", prompt, StringComparison.Ordinal);
        Assert.DoesNotContain("The story was written for", prompt, StringComparison.Ordinal);
        Assert.DoesNotContain("Written for:", prompt, StringComparison.Ordinal);
        Assert.DoesNotContain("Length:", prompt, StringComparison.Ordinal);
    }

    [Fact]
    public async Task APickIsRefusedWhileTheHiddenEntryIsNotOnDisk()
    {
        using var fixtures = new StoryFixtures(new RoundScriptedLlmProvider(), Secret with { Id = "another-story" });

        Assert.False(fixtures.Director.Remembers("F1", Card));
        Assert.Equal("The hidden layer of The Test Story is missing from this build.", await fixtures.Director.PickAsync("F1", Id, Now, CancellationToken.None));
        Assert.Null(fixtures.Stories.Current("F1"));
        Assert.Null(fixtures.Backstory);

        fixtures.Stories.Save("F1", Week with { Id = Other.Id, Title = Other.Title });

        Assert.Equal("The hidden layer of The Test Story is missing from this build.", await fixtures.Director.SwitchAsync("F1", Id, Now, CancellationToken.None));
        Assert.Equal(Other.Id, fixtures.Stories.Current("F1")!.Id);
    }

    private static string[] Keys(StoryStage stage, int? finale = null) =>
        [.. StoryClues.BeatKeys(StoryPacing.ThreeDays, stage, true, finale)];
}
