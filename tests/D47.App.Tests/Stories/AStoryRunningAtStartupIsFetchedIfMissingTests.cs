using D47.Core.Stories;
using Xunit;

namespace D47.App.Tests.Stories;

[Trait("Category", "Integration")]
public sealed class AStoryRunningAtStartupIsFetchedIfMissingTests
{
    [Fact]
    public async Task AStoryWithNoFileOnDiskIsFetched()
    {
        using var release = new StoryRelease();
        StoryReleaseFixture.ServeAll(release);
        var downloader = release.Downloader();

        await downloader.FetchMissing([StoryReleaseFixture.Id]);

        Assert.True(downloader.IsOnDisk(StoryReleaseFixture.Id));
    }

    [Fact]
    public async Task AStoryTheOldListCouldNotFetchIsFetchedOnceTheNewListIsThere()
    {
        using var release = new StoryRelease();
        StoryReleaseFixture.ServeAll(release);
        release.ListOnDisk(StoryReleaseFixture.Card with { MediaSha256 = null });
        var downloader = release.Downloader();

        await downloader.FetchMissing([StoryReleaseFixture.Id]);
        Assert.False(downloader.IsOnDisk(StoryReleaseFixture.Id));

        await downloader.AskForList();

        Assert.True(downloader.IsOnDisk(StoryReleaseFixture.Id));
    }

    [Fact]
    public async Task AStoryOpenedWhileTheListIsOnItsWayIsFetchedFromTheNewList()
    {
        using var release = new StoryRelease();
        StoryReleaseFixture.ServeAll(release);
        release.ListOnDisk(StoryReleaseFixture.Card with { MediaSha256 = StoryRelease.Hash([9]) });
        var arrives = new TaskCompletionSource();
        release.Hold = (StoryCatalog.IndexFile, arrives.Task);
        var downloader = release.Downloader();

        var list = downloader.AskForList();
        var story = downloader.FetchStory(StoryReleaseFixture.Id);
        await Task.Delay(300, TestContext.Current.CancellationToken);
        Assert.False(story.IsCompleted);
        arrives.SetResult();

        Assert.True(await story);
        await list;
        Assert.True(downloader.IsOnDisk(StoryReleaseFixture.Id));
    }

    [Fact]
    public async Task AStoryOpenedWhileTheListCannotBeFetchedFails()
    {
        using var release = new StoryRelease();
        StoryReleaseFixture.ServeAll(release);
        release.ListOnDisk(StoryReleaseFixture.Card with { MediaSha256 = null });
        release.Fail(StoryCatalog.IndexFile);
        var downloader = release.Downloader();

        var list = downloader.AskForList();

        Assert.False(await downloader.FetchStory(StoryReleaseFixture.Id));
        await list;
    }

    [Fact]
    public async Task AStoryAlreadyOnDiskIsNotAskedFor()
    {
        using var release = new StoryRelease();
        StoryReleaseFixture.ServeAll(release);
        var downloader = release.Downloader();
        await downloader.FetchMissing([StoryReleaseFixture.Id]);
        var before = release.Asked.Count;

        await downloader.FetchMissing([StoryReleaseFixture.Id]);

        Assert.Equal(before, release.Asked.Count);
    }
}
