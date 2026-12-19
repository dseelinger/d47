using D47.Core.Stories;
using Xunit;

namespace D47.App.Tests.Stories;

[Trait("Category", "Integration")]
public sealed class TheStoryListFetchesTheCastPicturesItNamesTests
{
    private static readonly StoryCard Card = StoryFixture.Story with
    {
        CastPictures = ["the-test-story.ren", "the-test-story.cray.for-man", "the-test-story.cray.for-woman", "the-test-story.missing", "../escape"],
    };

    [Fact]
    public async Task OnlyTheNamedPicturesAreFetchedAndNotTheHiddenLayer()
    {
        using var release = new StoryRelease();
        release.ServeIndex(Card);
        release.Serve("the-test-story.ren.jpg", [1]);
        release.Serve("the-test-story.cray.for-man.jpg", [2]);
        release.Serve("the-test-story.cray.for-woman.jpg", [3]);
        var downloader = release.Downloader();
        var landed = 0;
        downloader.Landed += () => Interlocked.Increment(ref landed);

        await downloader.AskForList();

        Assert.Equal(1, landed);
        Assert.True(File.Exists(Path.Combine(release.Folder, "the-test-story.ren.jpg")));
        Assert.True(File.Exists(Path.Combine(release.Folder, "the-test-story.cray.for-man.jpg")));
        Assert.True(File.Exists(Path.Combine(release.Folder, "the-test-story.cray.for-woman.jpg")));
        Assert.False(File.Exists(Path.Combine(release.Folder, "the-test-story.missing.jpg")));
        Assert.DoesNotContain("the-test-story.sealed", release.Asked);
        Assert.DoesNotContain(release.Asked, file => file.Contains("escape", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("the-test-story.cover")]
    [InlineData("the-test-story.ren")]
    public async Task ACoverOrPortraitPublishedAgainIsFetchedAgain(string picture)
    {
        using var release = new StoryRelease();
        release.ServeIndex(Card with
        {
            Cover = "the-test-story.cover",
            PictureSha256 = new Dictionary<string, string> { [picture] = StoryRelease.Hash([2]) },
        });
        release.Serve(picture + ".jpg", [2]);
        var file = Path.Combine(release.Folder, picture + ".jpg");
        await File.WriteAllBytesAsync(file, [1], TestContext.Current.CancellationToken);

        await release.Downloader().AskForList();
        Assert.Equal([2], await File.ReadAllBytesAsync(file, TestContext.Current.CancellationToken));

        await release.Downloader().AskForList();
        Assert.Single(release.Asked, asked => asked == picture + ".jpg");
    }

    [Fact]
    public async Task APictureThatDoesNotMatchItsHashIsNotKept()
    {
        using var release = new StoryRelease();
        release.ServeIndex(Card with { PictureSha256 = new Dictionary<string, string> { ["the-test-story.ren"] = StoryRelease.Hash([2]) } });
        release.Serve("the-test-story.ren.jpg", [3]);
        var file = Path.Combine(release.Folder, "the-test-story.ren.jpg");
        await File.WriteAllBytesAsync(file, [1], TestContext.Current.CancellationToken);

        await release.Downloader().AskForList();

        Assert.Equal([1], await File.ReadAllBytesAsync(file, TestContext.Current.CancellationToken));
        Assert.Empty(Directory.GetFiles(release.Folder, "*.part"));
    }

    [Fact]
    public async Task APictureAlreadyOnDiskIsNotAskedForAgain()
    {
        using var release = new StoryRelease();
        release.ServeIndex(Card);
        release.Serve("the-test-story.ren.jpg", [1]);
        await File.WriteAllBytesAsync(Path.Combine(release.Folder, "the-test-story.ren.jpg"), [9], TestContext.Current.CancellationToken);

        await release.Downloader().AskForList();

        Assert.DoesNotContain("the-test-story.ren.jpg", release.Asked);
    }
}
