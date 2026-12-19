using D47.Core.Interface;
using D47.Core.Storage;
using D47.Core.Stories;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Stories;

/// <summary>A story built in the author's folder is played before it is published, from the files in its build folder (#2941).</summary>
public sealed class AnUnpublishedStoryPlaysFromItsFolderTests
{
    private const string Commander = WrittenStoryWorld.Commander;

    private static readonly string Folder = Path.Combine(MemoryInstall.FakeRoot, "d47-story-folder", "sample-title");

    private static readonly string Build = Path.Combine(Folder, StoryFolder.BuildFolder);

    private static MemoryFileSystem Built(string? document = null)
    {
        var files = new MemoryFileSystem();
        var story = StoryDocument.Parse(document ?? WrittenStories.Document).Story;

        files.WriteText(Path.Combine(Build, StoryFolder.CardFile), StoryDocument.CardJson(story));
        files.WriteText(Path.Combine(Build, StoryFolder.StoryFile), StoryDocument.StoryJson(story));
        return files;
    }

    private static UnpublishedStory Read(string? document = null) => StoryFolder.Read(Built(document), Folder).Story!;

    private static IReadOnlyList<StoryCard> OtherCards() =>
    [
        WrittenStoryWorld.CardOf(StoryDocument.Parse(WrittenStories.Document).Story) with { Id = "other", Title = "Other" },
    ];

    private static StoryBench BenchOf(WrittenStoryWorld world, Func<string?>? readFolder = null) =>
        new(
            world.Folder,
            world.Files,
            world.Stories,
            world.Book.Store,
            world.Director.Archive!,
            NullLogger<StoryBench>.Instance,
            readFolder)
        {
            Director = world.Director,
        };

    private static async Task Until(Func<bool> done)
    {
        for (var tries = 0; tries < 500 && !done(); tries++)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        Assert.True(done());
    }

    [Fact]
    public void ABuiltFolderGivesAnUnpublishedCardAndTheStory()
    {
        var read = StoryFolder.Read(Built(), Folder);

        Assert.Null(read.Refusal);
        Assert.True(read.Story!.Card.Unpublished);
        Assert.True(read.Story.Card.IsWritten);
        Assert.Equal("sample-title", read.Story.Card.Id);
        Assert.Equal(["sample-title.pat"], read.Story.Card.CastPictures);
        Assert.Equal(4, read.Story.Story.Chapters.Count);
        Assert.Equal(Build, read.Story.Build);
    }

    [Fact]
    public void AFolderWithNothingBuiltSaysSo()
    {
        var read = StoryFolder.Read(new MemoryFileSystem(), Folder);

        Assert.Null(read.Story);
        Assert.Equal(StoryFolder.NotBuilt, read.Refusal);
    }

    [Theory]
    [InlineData("card.json", "not json")]
    [InlineData("story.json", "{ \"id\": \"other\" }")]
    [InlineData("story.json", "{ \"id\": \"sample-title\", \"chapters\": [] }")]
    public void AFileThatCannotBePlayedIsRefused(string file, string text)
    {
        var files = Built();
        files.WriteText(Path.Combine(Build, file), text);

        var read = StoryFolder.Read(files, Folder);

        Assert.Null(read.Story);
        Assert.NotNull(read.Refusal);
    }

    [Fact]
    public void TheCatalogListsItMarkedUnpublishedAndHoldsItWithNoMediaFile()
    {
        var catalog = new StoryCatalog(OtherCards(), () => []).With(Read());

        Assert.Equal(["other", "sample-title"], catalog.Cards.Select(card => card.Id));
        Assert.True(catalog.Find("sample-title")!.Unpublished);
        Assert.False(catalog.Find("other")!.Unpublished);
        Assert.True(catalog.Holds("sample-title"));
        Assert.NotNull(catalog.Unpublished("SAMPLE-TITLE"));
        Assert.Null(catalog.Unpublished("other"));
    }

    [Fact]
    public void ItReplacesAPublishedStoryOfTheSameId()
    {
        var old = OtherCards()[0] with { Id = "sample-title", Title = "Published" };
        var catalog = new StoryCatalog([old], () => []).With(Read());

        Assert.Equal("Sample Title", Assert.Single(catalog.Cards).Title);
        Assert.True(catalog.Cards[0].Unpublished);
    }

    [Fact]
    public void ItsPicturesAreFoundInTheBuildFolderAndNowhereElse()
    {
        var files = new MemoryFileSystem();
        var catalog = new StoryCatalog([], () => []).With(Read());
        var pictures = new SpeakerPictures(files, Path.Combine(Folder, "chosen"), Path.Combine(Folder, "shipped"), Path.Combine(Folder, "stories"))
        {
            UnpublishedFiles = catalog.UnpublishedPictureFiles,
        };

        Assert.Null(pictures.Find("sample-title.pat"));

        files.WriteBytes(Path.Combine(Build, StoryFolder.CastFolder, "pat.jpg"), [1]);
        files.WriteBytes(Path.Combine(Build, StoryFolder.MediaFolder, "door.jpg"), [1]);

        Assert.Equal(Path.Combine(Build, StoryFolder.CastFolder, "pat.jpg"), pictures.Find("sample-title.pat"));
        Assert.Equal(Path.Combine(Build, StoryFolder.MediaFolder, "door.jpg"), pictures.Find("sample-title.door"));

        Assert.Equal("sample-title.cover", catalog.Find("sample-title")!.Cover);
        Assert.Null(pictures.Find("sample-title.cover"));
        files.WriteBytes(Path.Combine(Build, StoryFolder.CoverFile), [1]);
        Assert.Equal(Path.Combine(Build, StoryFolder.CoverFile), pictures.Find("sample-title.cover"));
        Assert.Empty(catalog.UnpublishedPictureFiles("other.pat"));
        Assert.Empty(catalog.UnpublishedPictureFiles("sample-title..x"));
        Assert.Empty(catalog.UnpublishedPictureFiles("sample-title.a/b"));
    }

    [Fact]
    public void ItsRecordingsAreReadFromTheBuildFolderByLineId()
    {
        var files = new MemoryFileSystem();
        var story = Read();
        files.WriteBytes(story.RecordingFile("abc123"), [7, 7]);

        Assert.Equal([7, 7], StoryMedia.Read(files, story, new StoryRecording("sample-title", "abc123")));
        Assert.Null(StoryMedia.Read(files, story, new StoryRecording("sample-title", "later")));
        Assert.Null(StoryMedia.Read(files, story, new StoryRecording("sample-title", "..\\abc123")));
        Assert.Null(StoryMedia.Read(files, story, new StoryRecording("sample-title", string.Empty)));
    }

    [Fact]
    public async Task AListFetchedFromTheReleaseDoesNotEndItsRun()
    {
        var world = new WrittenStoryWorld();
        world.Catalog = world.Catalog.With(Read());
        await world.PickAsync();

        Assert.Equal(0, world.Director.EndUnlisted(["another"], world.Now));
        Assert.Equal(StoryState.Running, world.Current!.State);

        world.Catalog = new StoryCatalog([WrittenStoryWorld.CardOf(world.Written)], () => [], [world.Written]);

        Assert.Equal(1, world.Director.EndUnlisted(["another"], world.Now));
    }

    [Fact]
    public async Task AChapterIsStartedAtOnceAndTheOnesBeforeItCountAsSkipped()
    {
        var world = new WrittenStoryWorld();
        await world.PickAsync();
        await world.TickAsync();

        Assert.Null(await world.Director.JumpToChapterAsync(Commander, 2, world.Now, CancellationToken.None));

        Assert.Equal(3, world.Current!.Chapters.Count);
        Assert.Equal("C3", world.Chapter.Adventure.Name);
        Assert.True(world.Chapter.Adventure.IsActive);
        Assert.Null(world.Book.Standing(Commander, world.Current.Chapters[0]));
        Assert.Null(world.Book.Standing(Commander, world.Current.Chapters[1]));
        Assert.Equal(StoryState.Running, world.Current.State);

        await world.TickAsync();
        Assert.Contains("B2 starts", world.Said);
        Assert.Equal(StoryState.Running, world.Current.State);
    }

    [Fact]
    public async Task AChapterBeforeTheOneUnderWayIsStartedAgain()
    {
        var world = new WrittenStoryWorld();
        await world.PickAsync();
        await world.MarkDoneAsync();
        await world.MarkDoneAsync();
        Assert.Equal(2, world.Current!.Chapters.Count);
        var second = world.Current.Chapters[1];

        Assert.Null(await world.Director.JumpToChapterAsync(Commander, 0, world.Now, CancellationToken.None));

        Assert.Single(world.Current!.Chapters);
        Assert.Equal("C1", world.Chapter.Adventure.Name);
        Assert.Null(world.Book.Standing(Commander, second));
    }

    [Fact]
    public async Task AJumpToAChapterTheStoryDoesNotHaveIsRefused()
    {
        var world = new WrittenStoryWorld();
        await world.PickAsync();

        Assert.Equal("The story has no such chapter.", await world.Director.JumpToChapterAsync(Commander, 4, world.Now, CancellationToken.None));
        Assert.Equal("The story has no such chapter.", await world.Director.JumpToChapterAsync(Commander, -1, world.Now, CancellationToken.None));
        Assert.Single(world.Current!.Chapters);
    }

    [Fact]
    public async Task AJumpWithNoStoryRunningIsRefused()
    {
        var world = new WrittenStoryWorld();

        Assert.Equal("No story is running.", await world.Director.JumpToChapterAsync(Commander, 0, world.Now, CancellationToken.None));
    }

    [Fact]
    public async Task AJumpFromAPausedStoryResumesIt()
    {
        var world = new WrittenStoryWorld();
        await world.PickAsync();
        world.Stories.Update(Commander, world.Written.Id, story => story.Paused(world.Now));

        Assert.Null(await world.Director.JumpToChapterAsync(Commander, 1, world.Now, CancellationToken.None));

        Assert.Equal(StoryState.Running, world.Current!.State);
        Assert.Equal("C2", world.Chapter.Adventure.Name);
    }

    [Fact]
    public async Task NextObjectiveFiresTheWaitingObjectiveOfAWrittenChapter()
    {
        var world = new WrittenStoryWorld();
        var bench = BenchOf(world);
        await world.PickAsync();
        await world.TickAsync();
        var key = world.Current!.CurrentChapter!;

        Assert.Null(bench.Step(Commander, key, world.Now));

        Assert.Single(world.Chapter.Fired);
    }

    [Fact]
    public async Task ACheckpointNamesTheChaptersBeatAndRewindingAWrittenStoryBeginsItsChapterAgain()
    {
        var world = new WrittenStoryWorld();
        var bench = BenchOf(world);
        await world.PickAsync();
        await world.TickAsync();

        await Until(() => bench.Checkpoints(Commander).Count == 1);
        Assert.Equal("B1", bench.Checkpoints(Commander).Single().Stage);

        Assert.Null(world.Director.MarkObjectiveDone(Commander, world.Now));
        Assert.Null(bench.Rewind(1, world.Now));
        Assert.Equal(StoryState.Paused, world.Current!.State);

        Assert.Null(await world.Director.ResumeAsync(Commander, world.Now, CancellationToken.None));

        Assert.Equal(StoryState.Running, world.Current!.State);
        Assert.Equal("C1", world.Chapter.Adventure.Name);
        Assert.True(world.Chapter.Adventure.IsActive);
    }

    [Fact]
    public async Task ReloadStartsTheChapterAgainWhenItsTextChanged()
    {
        var world = new WrittenStoryWorld();
        world.Catalog = world.Catalog.With(Read());
        var changed = Read(WrittenStories.With("core: C1 starts", "core: C1 starts again"));
        var bench = BenchOf(world, () =>
        {
            world.Catalog = world.Catalog.With(changed);
            return null;
        });
        await world.PickAsync();
        Assert.DoesNotContain(world.Chapter.Adventure.OpeningLines, line => line.Text.Contains("again", StringComparison.Ordinal));

        Assert.Null(await bench.ReloadAsync(Commander, world.Now, CancellationToken.None));

        Assert.Single(world.Current!.Chapters);
        Assert.Contains(world.Chapter.Adventure.OpeningLines, line => line.Text.Contains("C1 starts again", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ReloadLeavesTheChapterAloneWhenItsTextIsTheSame()
    {
        var world = new WrittenStoryWorld();
        world.Catalog = world.Catalog.With(Read());
        var bench = BenchOf(world, () =>
        {
            world.Catalog = world.Catalog.With(Read());
            return null;
        });
        await world.PickAsync();
        var before = world.Current!.CurrentChapter;

        Assert.Null(await bench.ReloadAsync(Commander, world.Now, CancellationToken.None));

        Assert.Equal(before, world.Current!.CurrentChapter);
        Assert.Single(world.Current.Chapters);
    }

    [Fact]
    public async Task ReloadOfAFolderThatCannotBeReadSaysWhyAndChangesNothing()
    {
        var world = new WrittenStoryWorld();
        world.Catalog = world.Catalog.With(Read());
        var bench = BenchOf(world, () => StoryFolder.NotBuilt);
        await world.PickAsync();
        var before = world.Current!.CurrentChapter;

        Assert.Equal(StoryFolder.NotBuilt, await bench.ReloadAsync(Commander, world.Now, CancellationToken.None));

        Assert.Equal(before, world.Current!.CurrentChapter);
    }

    [Fact]
    public async Task ReloadWithNoFolderSetSaysSo()
    {
        var world = new WrittenStoryWorld();
        var bench = BenchOf(world);

        Assert.False(bench.HasFolder);
        Assert.Equal(StoryBench.NoFolder, await bench.ReloadAsync(Commander, world.Now, CancellationToken.None));
    }
}
