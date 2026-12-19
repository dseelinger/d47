using D47.Core.Adventures;
using D47.Core.Stories;

namespace D47.App.Tests;

/// <summary>Invented stock stories, two of them, each with its text.</summary>
internal static class StoryFixture
{
    public static readonly StoryCard Story = new()
    {
        Format = StoryCard.WrittenFormat,
        Id = "the-test-story",
        Number = 1,
        Title = "The Test Story",
        Genre = "Whydunit",
        Core = "archivist",
        Blurb = "A voice in the cockpit knows a song it should not.",
    };

    public static readonly StoryCard Other = Story with
    {
        Id = "the-other-story",
        Number = 2,
        Title = "The Other Story",
        Genre = "Buddy Love",
        Blurb = "Two pilots, one hull, and a debt neither will name.",
    };

    /// <summary>The test story's text: one chapter that waits on a bounty.</summary>
    public static readonly WrittenStory Written = new()
    {
        Id = Story.Id,
        Title = Story.Title,
        Genre = Story.Genre,
        Blurb = Story.Blurb,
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

    public static readonly StoryCatalog Catalog = new([Story, Other], [Written, Written with { Id = Other.Id, Title = Other.Title }]);

    public static readonly StoryCatalog Empty = new([]);
}
