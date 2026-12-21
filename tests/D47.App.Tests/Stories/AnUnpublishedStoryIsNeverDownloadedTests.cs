using D47.App.Panel;
using D47.Core.Stories;
using Xunit;

namespace D47.App.Tests.Stories;

/// <summary>A story read from the maintainer's folder is not on the release: it is never fetched, and the bench and Catalogue name it (#2941).</summary>
[Trait("Category", "Integration")]
public sealed class AnUnpublishedStoryIsNeverDownloadedTests
{
    [Fact]
    public async Task ALocalStoryAsksTheReleaseForNothing()
    {
        using var release = new StoryRelease();
        var downloader = release.Downloader();
        downloader.IsLocal = id => id == StoryReleaseFixture.Id;

        Assert.True(await downloader.FetchStory(StoryReleaseFixture.Id));
        await downloader.FetchMissing([StoryReleaseFixture.Id]);

        Assert.Empty(release.Asked);
    }

    [Fact]
    public void TheCatalogueRowNamesAnUnpublishedStory()
    {
        var card = StoryReleaseFixture.Card;

        Assert.DoesNotContain(StoriesView.UnpublishedMark, StoriesView.RowFacts(card), StringComparison.Ordinal);
        Assert.EndsWith(" · Unpublished", StoriesView.RowFacts(card with { Unpublished = true }), StringComparison.Ordinal);
    }

    [Fact]
    public void TheCatalogueRowNamesAnUnfinishedStory()
    {
        var card = StoryReleaseFixture.Card;

        Assert.DoesNotContain(StoriesView.UnfinishedMark, StoriesView.RowFacts(card), StringComparison.Ordinal);
        Assert.EndsWith(" · Unfinished", StoriesView.RowFacts(card with { Unfinished = true }), StringComparison.Ordinal);
        Assert.EndsWith(" · Unfinished · Unpublished", StoriesView.RowFacts(card with { Unfinished = true, Unpublished = true }), StringComparison.Ordinal);
    }

    [Fact]
    public void TheJumpListNamesEveryChapterWithItsBeat()
    {
        var written = StoryReleaseFixture.Written with
        {
            Chapters =
            [
                StoryReleaseFixture.Written.Chapters[0] with { Title = "Arrival", Beat = "catalyst" },
                StoryReleaseFixture.Written.Chapters[0] with { Title = "No beat", Beat = string.Empty },
            ],
        };

        Assert.Equal(["Chapter 1 · Arrival · Catalyst", "Chapter 2 · No beat"], StoryBenchPage.ChapterChoices(written));
    }
}
