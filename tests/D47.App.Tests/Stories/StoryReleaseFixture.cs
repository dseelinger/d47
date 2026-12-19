using D47.Core.Adventures;
using D47.Core.Stories;

namespace D47.App.Tests.Stories;

internal static class StoryReleaseFixture
{
    public static readonly string Id = StoryFixture.Story.Id;

    /// <summary>The test story with one cast member who has a picture, and one in two versions.</summary>
    public static readonly StorySecret Secret = StoryFixture.Secret with
    {
        Cast =
        [
            new StorySpeaker { Id = "ren", Name = "Ren", Who = "A dock hand.", Provider = StorySpeaker.Kokoro, Voice = "bm_george" },
            new StorySpeaker
            {
                Id = "cray",
                Who = "A test engineer.",
                Provider = StorySpeaker.Kokoro,
                Versions = new StorySpeakerVersions
                {
                    ForMan = new StorySpeakerVersion { Name = "Ellie", Voice = "af_heart" },
                    ForWoman = new StorySpeakerVersion { Name = "Ellis", Voice = "am_michael" },
                },
            },
        ],
    };

    /// <summary>The story's media file, with one recording and one line's picture.</summary>
    public static readonly byte[] Media = StoryRelease.Media(("a.mp3", [1, 2, 3]), ("door.jpg", [4, 5]));

    /// <summary>The card the release lists.</summary>
    public static readonly StoryCard Card = StoryFixture.Story with { Format = StoryCard.WrittenFormat, MediaSha256 = StoryRelease.Hash(Media) };

    /// <summary>The story in the release's <c>.sealed</c> file.</summary>
    public static readonly WrittenStory Written = new()
    {
        Id = Id,
        Title = StoryFixture.Story.Title,
        Genre = StoryFixture.Story.Genre,
        Blurb = StoryFixture.Story.Blurb,
        Chapters =
        [
            new WrittenChapter
            {
                Title = "C1",
                Objectives =
                [
                    new WrittenObjective
                    {
                        Title = "O1",
                        Steps = [new WrittenStep { Trigger = new AdventureTrigger { Kind = TriggerKind.Bounty, Count = 1 }, Reason = "O1 why" }],
                    },
                ],
            },
        ],
    };

    /// <summary>Serves the list and the story's files, with the list already on the install's disk.</summary>
    public static void ServeAll(StoryRelease release)
    {
        release.ServeIndex(Card);
        release.ServeStory(Written, Media);
        release.ListOnDisk(Card);
    }
}
