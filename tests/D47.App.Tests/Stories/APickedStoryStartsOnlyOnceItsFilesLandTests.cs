using D47.Core.Stories;
using Xunit;

namespace D47.App.Tests.Stories;

/// <summary>A story is on disk once its text and its media file are both there and match the list (#2940).</summary>
[Trait("Category", "Integration")]
public sealed class APickedStoryStartsOnlyOnceItsFilesLandTests
{
    [Theory]
    [InlineData(StoryCatalog.SealedExtension)]
    [InlineData(StoryMedia.Extension)]
    public async Task TheStoryIsNotReadyUntilBothItsFilesAreWritten(string held)
    {
        using var release = new StoryRelease();
        StoryReleaseFixture.ServeAll(release);
        var gate = new TaskCompletionSource();
        release.Hold = (held, gate.Task);
        var downloader = release.Downloader();
        var landed = 0;
        downloader.Landed += () => Interlocked.Increment(ref landed);

        var fetch = downloader.FetchStory(StoryReleaseFixture.Id);
        await Task.Delay(200, TestContext.Current.CancellationToken);

        Assert.False(fetch.IsCompleted);
        Assert.False(downloader.IsOnDisk(StoryReleaseFixture.Id));
        Assert.Equal(0, landed);

        gate.SetResult();

        Assert.True(await fetch);
        Assert.True(downloader.IsOnDisk(StoryReleaseFixture.Id));
        Assert.Equal(1, landed);

        Assert.Empty(Directory.GetFiles(release.Folder, "*.part"));
    }

    [Fact]
    public async Task AFileThatHoldsNoStoryIsNotKept()
    {
        using var release = new StoryRelease();
        StoryReleaseFixture.ServeAll(release);
        release.Serve(StoryReleaseFixture.Id + StoryCatalog.SealedExtension, "not a story"u8.ToArray());
        var downloader = release.Downloader();

        Assert.False(await downloader.FetchStory(StoryReleaseFixture.Id));
        Assert.False(downloader.IsOnDisk(StoryReleaseFixture.Id));
        Assert.Empty(Directory.GetFiles(release.Folder, "*.part"));
    }

    [Fact]
    public async Task TheSameStoryPickedTwiceIsFetchedOnce()
    {
        using var release = new StoryRelease();
        StoryReleaseFixture.ServeAll(release);
        var gate = new TaskCompletionSource();
        release.Hold = (StoryCatalog.SealedExtension, gate.Task);
        var downloader = release.Downloader();

        var first = downloader.FetchStory(StoryReleaseFixture.Id);
        var second = downloader.FetchStory(StoryReleaseFixture.Id);
        gate.SetResult();

        Assert.True(await first);
        Assert.True(await second);
        Assert.Equal(1, release.Asked.Count(file => file == StoryReleaseFixture.Id + StoryCatalog.SealedExtension));
    }

    [Fact]
    public async Task ALinesPicturesLandBesideTheStory()
    {
        using var release = new StoryRelease();
        StoryReleaseFixture.ServeAll(release);

        Assert.True(await release.Downloader().FetchStory(StoryReleaseFixture.Id));

        var picture = Path.Combine(release.Folder, StoryMedia.PictureName(StoryReleaseFixture.Id, "door") + ".jpg");
        Assert.Equal([4, 5], await File.ReadAllBytesAsync(picture, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task AnEntryThatWouldLeaveTheFolderIsNotWritten()
    {
        using var release = new StoryRelease();
        var media = StoryRelease.Media(("../outside.jpg", [1]), ("in/side.jpg", [2]));
        var card = StoryReleaseFixture.Card with { MediaSha256 = StoryRelease.Hash(media) };
        release.ListOnDisk(card);
        release.ServeStory(StoryReleaseFixture.Written, media);

        Assert.True(await release.Downloader().FetchStory(card.Id));
        Assert.Empty(Directory.GetFiles(release.Folder, "*.jpg", SearchOption.AllDirectories));
        Assert.False(File.Exists(Path.Combine(Path.GetDirectoryName(release.Folder)!, "outside.jpg")));
    }

    [Fact]
    public async Task AMediaFileThatDoesNotMatchItsCardIsNotKept()
    {
        using var release = new StoryRelease();
        StoryReleaseFixture.ServeAll(release);
        release.Serve(StoryReleaseFixture.Id + StoryMedia.Extension, StoryRelease.Media(("b.mp3", [9])));
        var downloader = release.Downloader();

        Assert.False(await downloader.FetchStory(StoryReleaseFixture.Id));
        Assert.False(downloader.IsOnDisk(StoryReleaseFixture.Id));
        Assert.Equal([StoryCatalog.IndexFile], Directory.GetFiles(release.Folder).Select(Path.GetFileName));
    }

    [Fact]
    public async Task ACardWithNoMediaHashCannotBePicked()
    {
        using var release = new StoryRelease();
        StoryReleaseFixture.ServeAll(release);
        release.ListOnDisk(StoryReleaseFixture.Card with { MediaSha256 = null });

        Assert.False(await release.Downloader().FetchStory(StoryReleaseFixture.Id));
        Assert.Empty(release.Asked);
    }

    [Fact]
    public async Task TheShareOfTheMediaFileReceivedIsReported()
    {
        using var release = new StoryRelease();
        StoryReleaseFixture.ServeAll(release);
        var downloader = release.Downloader();
        var shown = new System.Collections.Concurrent.ConcurrentQueue<(bool Fetching, int? Percent)>();
        downloader.Progressed += id => shown.Enqueue((downloader.IsFetching(id), downloader.Percent(id)));

        Assert.True(await downloader.FetchStory(StoryReleaseFixture.Id));

        Assert.Contains((true, 100), shown);
        Assert.Equal((false, null), shown.Last());
    }

    [Fact]
    public async Task AnIdThatIsNotAFileNameIsNeverRequested()
    {
        using var release = new StoryRelease();
        var downloader = release.Downloader();

        Assert.False(await downloader.FetchStory("../outside"));
        Assert.Empty(release.Asked);
    }
}
