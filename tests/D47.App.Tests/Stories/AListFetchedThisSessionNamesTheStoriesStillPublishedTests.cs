using D47.Core.Stories;
using Xunit;

namespace D47.App.Tests.Stories;

[Trait("Category", "Integration")]
public sealed class AListFetchedThisSessionNamesTheStoriesStillPublishedTests
{
    [Fact]
    public async Task AFetchedListNamesTheWrittenStoriesOnIt()
    {
        using var release = new StoryRelease();
        release.ServeIndex(StoryReleaseFixture.Card, StoryFixture.Story with { Id = "an-old-one", Format = 0 });
        var downloader = release.Downloader();
        var named = new List<string>();
        downloader.ListFetched += listed => named.AddRange(listed);

        await downloader.AskForList();

        Assert.Equal([StoryReleaseFixture.Id], named);
    }

    [Fact]
    public async Task AMissingReleaseIsNotAFetchedList()
    {
        using var release = new StoryRelease();
        var downloader = release.Downloader();
        var raised = 0;
        downloader.ListFetched += _ => raised++;

        await downloader.AskForList();

        Assert.Equal(0, raised);
    }

    [Fact]
    public async Task AFailedOrUnreadableListIsNotAFetchedList()
    {
        using var release = new StoryRelease();
        release.Fail(StoryCatalog.IndexFile);
        var raised = 0;
        var failed = release.Downloader();
        failed.ListFetched += _ => raised++;
        await failed.AskForList();

        release.Serve(StoryCatalog.IndexFile, "not a list"u8.ToArray());
        var unreadable = release.Downloader();
        unreadable.ListFetched += _ => raised++;
        await unreadable.AskForList();

        Assert.Equal(0, raised);
    }
}
