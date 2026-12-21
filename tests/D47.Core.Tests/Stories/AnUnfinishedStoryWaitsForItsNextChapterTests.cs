using System.Text.Json;
using D47.Core.Goals;
using D47.Core.Journal;
using D47.Core.Stories;
using Xunit;

namespace D47.Core.Tests.Stories;

/// <summary>A story marked <c>unfinished:</c> is published in parts: a run waits after the last published chapter and goes on when a file has more (#2972).</summary>
public sealed class AnUnfinishedStoryWaitsForItsNextChapterTests
{
    private const string Commander = WrittenStoryWorld.Commander;

    private const string Block = "unfinished:\n\ncore: more to come\n\nends:\n\nnarrator: story ends";

    /// <summary>The sample story's first <paramref name="chapters"/> chapters, 3 or 4 of its 4, with the block and without the last beat's closing line.</summary>
    private static string Part(int chapters)
    {
        var document = WrittenStories.With("ends:\n\nnarrator: story ends", Block)
            .Replace("ends:\n\npat: B2 ends\n\n", string.Empty, StringComparison.Ordinal);

        return chapters == 4 ? document : document[..document.IndexOf("### Chapter: C4", StringComparison.Ordinal)];
    }

    private static WrittenStory Read(string document)
    {
        var read = StoryDocument.Parse(document);
        Assert.Empty(read.Faults);
        return read.Story;
    }

    private static StoryCatalog Published(string document)
    {
        var story = Read(document);
        return new StoryCatalog([WrittenStoryWorld.CardOf(story)], [story]);
    }

    /// <summary>A run that has done all three published chapters, with every line said.</summary>
    private static async Task<WrittenStoryWorld> WaitingAsync()
    {
        var world = new WrittenStoryWorld(Part(3));
        Assert.Null(await world.PickAsync());

        while (!world.Current!.IsWaiting)
        {
            await world.MarkDoneAsync();
        }

        return world;
    }

    private static string? Name(WrittenStoryWorld world) => world.Book.Store.Find(Commander, world.Current!.CurrentChapter!)?.Name;

    [Fact]
    public async Task ItSaysTheBlocksLinesAndStaysRunning()
    {
        var world = await WaitingAsync();
        await world.TickAsync(TimeSpan.FromDays(3));

        Assert.Equal(StoryState.Running, world.Current!.State);
        Assert.Equal(3, world.Current.Chapters.Count);
        Assert.Equal("more to come", world.Said[^1]);
        Assert.DoesNotContain("story ends", world.Said);
        Assert.Equal(ChapterEnd.OfChapter, ChapterEnd.Line(world.Current, world.Current.CurrentChapter!));
        Assert.True(world.Stories.AnyWaiting);
    }

    [Fact]
    public async Task TheNextChapterStartsOnceItsFileLandsAndNoneIsRepeatedOrMissed()
    {
        var world = await WaitingAsync();

        world.Catalog = Published(WrittenStories.Document);
        await world.TickAsync();

        Assert.Equal("C4", Name(world));
        Assert.False(world.Current!.Waiting);
        Assert.False(world.Stories.AnyWaiting);

        await world.PlayOutAsync();

        var run = world.Stories.Runs(Commander).Single();
        Assert.Equal((StoryState.Finished, 4), (run.State, run.Chapters.Count));
        Assert.Equal(ChapterEnd.OfStory, ChapterEnd.Line(run, run.Chapters[^1]));
        Assert.Equal(["B2 starts", "more to come", "O6 ends", "B2 ends", "story ends"], world.Said.SkipWhile(line => line != "B2 starts"));
    }

    [Fact]
    public async Task ItWaitsAgainAfterEachPart()
    {
        var world = await WaitingAsync();
        world.Catalog = Published(Part(4));
        await world.TickAsync();
        Assert.Equal("C4", Name(world));

        await world.MarkDoneAsync();

        Assert.True(world.Current!.IsWaiting);
        Assert.Equal((4, 4), (world.Current.Chapters.Count, world.Current.ChapterCount));
    }

    [Fact]
    public async Task ItStillWaitsAfterARestartAndWhileItsFilesAreMissing()
    {
        var world = await WaitingAsync();
        world.Catalog = new StoryCatalog([world.Card]);
        await world.TickAsync();
        Assert.True(world.Current!.IsWaiting);

        var again = new WrittenStoryWorld(reopening: world);
        Assert.True(again.Stories.AnyWaiting);
        await again.TickAsync();
        await again.TickAsync();

        Assert.True(again.Current!.IsWaiting);
        Assert.Null(again.Director.NotStarted(Commander));

        again.Catalog = Published(WrittenStories.Document);
        await again.TickAsync();
        Assert.Equal("C4", Name(again));
    }

    [Fact]
    public async Task AStoryMarkedUnfinishedDuringItsLastChapterWaitsEvenWithItsFilesMissing()
    {
        var world = new WrittenStoryWorld(Part(3).Replace("unfinished:\n\ncore: more to come\n\n", string.Empty, StringComparison.Ordinal));
        await world.PickAsync();

        while (world.Current is not { Chapters.Count: 3 })
        {
            await world.MarkDoneAsync();
        }

        Assert.False(world.Current!.Unfinished);
        world.Catalog = Published(Part(3));
        await world.MarkDoneAsync();
        Assert.True(world.Current!.IsWaiting);

        world.Catalog = new StoryCatalog([world.Card]);
        await world.TickAsync();
        Assert.True(world.Current!.IsWaiting);
    }

    /// <summary>A run on the third and last chapter of <paramref name="document"/>, with none of its objectives done.</summary>
    private static async Task<WrittenStoryWorld> OnTheLastChapterAsync(string document)
    {
        var world = new WrittenStoryWorld(document);
        Assert.Null(await world.PickAsync());

        while (world.Current is not { Chapters.Count: 3 })
        {
            await world.MarkDoneAsync();
        }

        return world;
    }

    [Fact]
    public async Task TheBlocksLinesAreNotSaidOnceMoreChaptersArePublished()
    {
        var world = await OnTheLastChapterAsync(Part(3));

        world.Catalog = Published(WrittenStories.Document);
        await world.TickAsync();
        await world.PlayOutAsync();

        Assert.Equal(["B2 starts", "O6 ends", "B2 ends", "story ends"], world.Said.SkipWhile(line => line != "B2 starts"));
        Assert.Equal(StoryState.Finished, world.Stories.Runs(Commander).Single().State);
    }

    [Fact]
    public async Task TheStorysEndsAreNotSaidOnceMoreChaptersArePublished()
    {
        var world = await OnTheLastChapterAsync(Part(3).Replace("unfinished:\n\ncore: more to come\n\n", string.Empty, StringComparison.Ordinal));

        world.Catalog = Published(WrittenStories.Document);
        await world.TickAsync();
        await world.PlayOutAsync();

        Assert.Equal(["B2 starts", "O6 ends", "B2 ends", "story ends"], world.Said.SkipWhile(line => line != "B2 starts"));
    }

    [Fact]
    public async Task TheBlocksLinesAreNotSaidWhenTheyWereStillOwedAsMoreChaptersArrived()
    {
        var world = await OnTheLastChapterAsync(Part(3));

        while (world.Book.IsStirring(Commander, world.Current!.CurrentChapter!))
        {
            await world.TickAsync();
        }

        // In danger, so the lines wait.
        world.Status = new GameStatus { Flags = StatusFlags.InDanger, ReadAt = world.Now };
        Assert.Null(world.Director.MarkObjectiveDone(Commander, world.Now));
        await world.TickAsync();
        Assert.True(world.Current!.IsWaiting);
        var third = world.Current.CurrentChapter!;

        world.Catalog = Published(WrittenStories.Document);
        await world.TickAsync();
        Assert.False(world.Book.IsStirring(Commander, third));

        world.Status = GameStatus.Unknown;
        await world.PlayOutAsync();

        Assert.DoesNotContain("more to come", world.Said);
        Assert.Equal("story ends", world.Said[^1]);
    }

    [Fact]
    public async Task AWaitingRunKeepsTheBlocksLinesItHasSaid()
    {
        var world = await WaitingAsync();
        var third = world.Current!.CurrentChapter!;

        world.Catalog = Published(WrittenStories.Document);
        await world.TickAsync();

        Assert.Equal("more to come", world.Book.Store.Find(Commander, third)!.Beats[^1].Lines[^1].Text);
    }

    [Fact]
    public async Task WithTheBlockGoneAndNoNewChapterTheRunIsFinished()
    {
        var world = await WaitingAsync();
        world.Catalog = Published(Part(3).Replace("unfinished:\n\ncore: more to come\n\n", string.Empty, StringComparison.Ordinal));

        await world.TickAsync();

        Assert.Null(world.Current);
        var run = world.Stories.Runs(Commander).Single();
        Assert.Equal(StoryState.Finished, run.State);
        Assert.False(run.Waiting);
    }

    [Fact]
    public async Task AShelvedOneStartsItsNewChapterWhenItIsActiveAgain()
    {
        var world = await WaitingAsync();
        Assert.Null(world.Director.ShelveCurrent(Commander, world.Now));
        Assert.False(world.Stories.AnyWaiting);

        world.Catalog = Published(WrittenStories.Document);
        await world.TickAsync();
        Assert.Equal(3, world.Stories.Runs(Commander).Single().Chapters.Count);

        Assert.Null(await world.PickAsync());
        await world.TickAsync();
        Assert.Equal("C4", Name(world));
    }

    [Fact]
    public async Task OneSwitchedOffStartsItsNewChapterWhenItIsSwitchedOn()
    {
        var world = await WaitingAsync();
        Assert.Null(world.Director.SetOn(Commander, on: false, world.Now));

        world.Catalog = Published(WrittenStories.Document);
        await world.TickAsync();
        await world.TickAsync();
        Assert.Equal((3, false), (world.Current!.Chapters.Count, world.Current.Waiting));

        Assert.Null(world.Director.SetOn(Commander, on: true, world.Now));
        await world.TickAsync();
        Assert.Equal("C4", Name(world));
    }

    [Fact]
    public async Task AWaitingOneCanBeAbandoned()
    {
        var world = await WaitingAsync();

        Assert.Null(world.Director.Abandon(Commander, world.Now));

        var run = world.Stories.Runs(Commander).Single();
        Assert.Equal((StoryState.Ended, false), (run.State, run.Waiting));
    }

    [Fact]
    public async Task ItsGoalIsNotDoneAndSaysTheNextChapterIsNotPublished()
    {
        var world = await WaitingAsync();

        var goal = StoryGoal.Of(world.Stories.Runs(Commander), key => world.Book.Standing(Commander, key))!;

        Assert.False(goal.IsDone);
        Assert.False(goal.Track!.IsDone);
        Assert.Equal("Chapter 3 of 3 so far. The next chapter is not published yet.", goal.Note);
        Assert.StartsWith("Sample Title: Chapter 3 of 3 so far. The next chapter is not published yet.", goal.Describe(world.Now), StringComparison.Ordinal);
        Assert.DoesNotContain("..", goal.Describe(world.Now), StringComparison.Ordinal);
    }

    [Fact]
    public void TheBlocksLinesTakeThePlaceOfTheStorysEnds()
    {
        var story = Read(WrittenStories.With("ends:\n\nnarrator: story ends", Block + "\nimage: a sample sunset"));

        Assert.True(story.Unfinished);
        Assert.Equal(["O6 ends", "B2 ends", "more to come"], story.Chapters[3].Objectives[0].Lines.Select(line => line.Text));

        foreach (var json in new[] { StoryDocument.StoryJson(story), StoryDocument.LinesJson(story) })
        {
            Assert.Contains("more to come", json, StringComparison.Ordinal);
            Assert.DoesNotContain("story ends", json, StringComparison.Ordinal);
        }

        Assert.DoesNotContain("a sample sunset", StoryDocument.AssetsJson(story), StringComparison.Ordinal);

        using var assets = JsonDocument.Parse(StoryDocument.AssetsJson(story));
        Assert.Equal(StoryDocument.LinesOf(story).Select(line => line.Id), assets.RootElement.GetProperty("recordings").EnumerateArray().Select(line => line.GetString()));
    }

    [Fact]
    public void TheBlockMayHaveNoLines()
    {
        var story = Read(WrittenStories.With("ends:\n\nnarrator: story ends", "unfinished:"));

        Assert.True(story.Unfinished);
        Assert.Equal(["O6 ends", "B2 ends"], story.Chapters[3].Objectives[0].Lines.Select(line => line.Text));
    }

    [Fact]
    public void TheCardAndTheStoryFileSayItAndAFinishedStorysDoNotChange()
    {
        var story = Read(Part(3));

        Assert.True(WrittenStoryWorld.CardOf(story).Unfinished);
        Assert.True(WrittenStory.Read(StoryDocument.StoryJson(story))!.Unfinished);

        var finished = Read(WrittenStories.Document);
        Assert.False(WrittenStoryWorld.CardOf(finished).Unfinished);
        Assert.DoesNotContain("unfinished", StoryDocument.CardJson(finished) + StoryDocument.StoryJson(finished), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("pat: B1 starts", "unfinished:\n\npat: B1 starts", "unfinished:", "goes under the story alone")]
    [InlineData("core: C1 starts", "unfinished:\n\ncore: C1 starts", "unfinished:", "goes under the story alone")]
    [InlineData("narrator: O1 starts", "unfinished:\n\nnarrator: O1 starts", "unfinished:", "goes under the story alone")]
    [InlineData("why: O4 first why", "why: O4 first why\n\nunfinished:", "unfinished:", "goes under the story alone")]
    [InlineData("link: 0.6", "link: 0.6\n\nunfinished:", "unfinished:", "goes under the story alone")]
    [InlineData("narrator: story ends", "narrator: story ends\n\nunfinished: soon", "unfinished: soon", "\"unfinished:\" stands alone")]
    [InlineData("narrator: story ends", "narrator: story ends\n\nunfinished:\n\nsam: more", "sam: more", "\"sam\" is not a speaker")]
    [InlineData("narrator: story ends", "sam: story ends\n\nunfinished:", "sam: story ends", "\"sam\" is not a speaker")]
    [InlineData("## Beat: B1", "### unfinished\n\nname: N\nrole: r\nwho: w\n\n## Beat: B1", "### unfinished", "\"unfinished\" cannot be a cast id")]
    public void OneFaultIsReportedOnItsLine(string old, string replacement, string line, string words)
    {
        var document = WrittenStories.With(old, replacement);

        var fault = Assert.Single(StoryDocument.Parse(document).Faults);

        Assert.Contains(words, fault.Text, StringComparison.Ordinal);
        Assert.Equal(WrittenStories.LineOf(document, line), fault.Line);
    }

    [Fact]
    public void TheBlockIsThereOnce()
    {
        var fault = Assert.Single(StoryDocument.Parse(WrittenStories.With("narrator: story ends", "narrator: story ends\n\nunfinished:\n\nunfinished:")).Faults);

        Assert.Contains("\"unfinished\" is given twice here", fault.Text, StringComparison.Ordinal);
    }
}
