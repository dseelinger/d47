using D47.Core.Stories;
using Xunit;

namespace D47.App.Tests.Stories;

/// <summary>
/// A story on disk is fetched again when the list's card carries a <c>sealedSha256</c> or a <c>mediaSha256</c> that its
/// file does not match, and only then (#1600, #2940). Only the file that differs is fetched.
/// </summary>
[Trait("Category", "Integration")]
public sealed class ARepublishedStoryReachesAnInstallThatHasItTests
{
    private static readonly string Id = StoryReleaseFixture.Id;

    private static readonly string SealedFile = Id + StoryCatalog.SealedExtension;

    private static readonly string MediaFile = Id + StoryMedia.Extension;

    private static readonly byte[] Old = StoryRelease.Sealed(StoryReleaseFixture.Written with { Blurb = "The first telling." });

    private static readonly byte[] New = StoryRelease.Sealed(StoryReleaseFixture.Written);

    [Fact]
    public async Task AStoryWhoseCardHashDiffersIsReplaced()
    {
        using var release = Holding(StoryRelease.Hash(New));
        var landed = 0;
        var downloader = release.Downloader();
        downloader.Landed += () => Interlocked.Increment(ref landed);

        await downloader.AskForList();

        Assert.Equal(New, File.ReadAllBytes(Path.Combine(release.Folder, SealedFile)));
        Assert.Contains(SealedFile, release.Asked);
        Assert.DoesNotContain(MediaFile, release.Asked);
        Assert.DoesNotContain(release.Asked, file => file.EndsWith(".jpg", StringComparison.Ordinal));
        Assert.True(landed >= 1);
    }

    [Fact]
    public async Task AMediaFileWhoseCardHashDiffersIsReplacedOnItsOwn()
    {
        var media = StoryRelease.Media(("a.mp3", [7]), ("gate.jpg", [8]));
        using var release = Holding(StoryRelease.Hash(Old), StoryRelease.Hash(media));
        release.Serve(MediaFile, media);

        await release.Downloader().AskForList();

        Assert.Equal(media, File.ReadAllBytes(Path.Combine(release.Folder, MediaFile)));
        Assert.Equal([8], File.ReadAllBytes(Path.Combine(release.Folder, Id + ".gate.jpg")));
        Assert.DoesNotContain(SealedFile, release.Asked);
    }

    [Fact]
    public async Task NeitherFileChangesUntilBothHaveArrived()
    {
        var media = StoryRelease.Media(("a.mp3", [7]));
        using var release = Holding(StoryRelease.Hash(New), StoryRelease.Hash(media));
        release.Fail(MediaFile);

        await release.Downloader().AskForList();

        Assert.Equal(Old, File.ReadAllBytes(Path.Combine(release.Folder, SealedFile)));
        Assert.Equal(StoryReleaseFixture.Media, File.ReadAllBytes(Path.Combine(release.Folder, MediaFile)));
        Assert.Empty(Directory.GetFiles(release.Folder, "*.part"));
    }

    [Fact]
    public async Task AStoryWhoseHashMatchesIsNotFetched()
    {
        using var release = Holding(StoryRelease.Hash(Old));

        await release.Downloader().AskForList();

        Assert.DoesNotContain(SealedFile, release.Asked);
        Assert.Equal(Old, File.ReadAllBytes(Path.Combine(release.Folder, SealedFile)));
    }

    [Fact]
    public async Task AStoryWhoseCardHasNoHashIsNotFetched()
    {
        using var release = Holding(null);

        await release.Downloader().AskForList();

        Assert.DoesNotContain(SealedFile, release.Asked);
        Assert.Equal(Old, File.ReadAllBytes(Path.Combine(release.Folder, SealedFile)));
    }

    [Fact]
    public async Task AFailedFetchLeavesTheOldFileInPlace()
    {
        using var release = Holding(StoryRelease.Hash(New));
        release.Fail(SealedFile);

        await release.Downloader().AskForList();

        Assert.Contains(SealedFile, release.Asked);
        Assert.Equal(Old, File.ReadAllBytes(Path.Combine(release.Folder, SealedFile)));
        Assert.False(File.Exists(Path.Combine(release.Folder, SealedFile + ".part")));
    }

    /// <summary>A release serving the new story under a card with <paramref name="hash"/>, and an install holding the old one with the media file it still has.</summary>
    private static StoryRelease Holding(string? hash, string? media = null)
    {
        var release = new StoryRelease();
        release.ServeIndex(StoryReleaseFixture.Card with { SealedSha256 = hash, MediaSha256 = media ?? StoryReleaseFixture.Card.MediaSha256 });
        release.Serve(SealedFile, New);

        File.WriteAllBytes(Path.Combine(release.Folder, SealedFile), Old);
        File.WriteAllBytes(Path.Combine(release.Folder, MediaFile), StoryReleaseFixture.Media);

        return release;
    }
}
