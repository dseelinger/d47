using D47.Core.Stories;

namespace D47.App.Tests.Stories;

internal static class StoryReleaseFixture
{
    public static readonly string Id = StoryFixture.Story.Id;

    /// <summary>The story's media file, with one recording and one line's picture.</summary>
    public static readonly byte[] Media = StoryRelease.Media(("a.mp3", [1, 2, 3]), ("door.jpg", [4, 5]));

    /// <summary>The card the release lists.</summary>
    public static readonly StoryCard Card = StoryFixture.Story with { MediaSha256 = StoryRelease.Hash(Media) };

    /// <summary>The story in the release's <c>.sealed</c> file.</summary>
    public static readonly WrittenStory Written = StoryFixture.Written;

    /// <summary>Serves the list and the story's files, with the list already on the install's disk.</summary>
    public static void ServeAll(StoryRelease release)
    {
        release.ServeIndex(Card);
        release.ServeStory(Written, Media);
        release.ListOnDisk(Card);
    }
}
