using D47.Core.Adventures;
using D47.Core.Stories;
using Xunit;

namespace D47.Core.Tests.Stories;

/// <summary>Puts a running story into the state a saved detour left it in: the detour under way and its chapter set aside.</summary>
internal static class DetourFixtures
{
    public static void Detour(
        StoryFixtures fixtures, string frontierId, AdventureTrigger trigger, string title, string words, DateTimeOffset now)
    {
        var story = fixtures.Stories.Current(frontierId)!;
        var standing = fixtures.Book.Standing(frontierId, story.CurrentChapter!)!;
        var chapter = standing.Adventure;
        const string Key = "detour";

        Assert.Null(fixtures.Book.Write(frontierId, new Adventure
        {
            Key = Key,
            Name = title,
            Source = AdventureSource.Generated,
            Written = now,
            StoryId = story.Id,
            Detour = true,
            Beats = [new AdventureBeat { Title = title, Steps = [new BeatStep { Trigger = trigger, Reason = words }] }],
        }));
        Assert.Null(fixtures.Book.Begin(frontierId, Key, now));

        fixtures.Stories.Save(frontierId, story with
        {
            Detour = new StoryDetour(Key, chapter.Key, words, now, [.. chapter.Beats.Take(standing.Current).Select(beat => beat.Title)]),
            ChangedChapters = [.. story.ChangedChapters, chapter.Key],
        });

        Assert.Null(fixtures.Book.Store.Save(frontierId, chapter with { Ending = new AdventureEnding(AdventureEnding.SetAside, now, words) }));
        fixtures.Book.Store.Poll();
    }
}
