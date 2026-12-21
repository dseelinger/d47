using D47.Core.Adventures;
using D47.Core.Stories;

namespace D47.Core.Goals;

/// <summary>The Goals page's entry for a stock story, read from the story's own state.</summary>
public static class StoryGoal
{
    public const string KeyPrefix = "story.";

    /// <summary>What follows the chapter count while the story waits for more to be published.</summary>
    private const string NotPublished = " so far. The next chapter is not published yet.";

    /// <summary>
    /// The goal for the Commander's current story, else their last finished one; null for a story that was abandoned or
    /// switched. <paramref name="chapter"/> is the standing of the story's current chapter.
    /// </summary>
    public static GoalStanding? Of(IReadOnlyList<Story> stories, Func<string, AdventureStanding?> chapter)
    {
        ArgumentNullException.ThrowIfNull(stories);
        ArgumentNullException.ThrowIfNull(chapter);

        var story = stories.FirstOrDefault(story => story.IsCurrent)
            ?? stories.Where(story => story.State == StoryState.Finished).OrderBy(story => story.StoppedAt).LastOrDefault();

        if (story is null)
        {
            return null;
        }

        var finished = story.State == StoryState.Finished;

        var current = story.CurrentChapter is { } at ? chapter(at) : null;
        var total = Math.Max(story.ChapterCount, story.Chapters.Count);
        var done = finished ? total : Math.Max(0, story.Chapters.Count - (current is { IsDone: true } ? 0 : 1));

        return new GoalStanding
        {
            Arc = Arc(story),
            Have = done,
            Need = total,
            Source = GoalSource.Live,
            Started = story.PickedAt,
            Note = finished ? null : Note(story, $"Chapter {Math.Max(1, story.Chapters.Count)} of {total}{(story.IsWaiting ? NotPublished : string.Empty)}", current),
            Track = GoalTrack.Written(story.IsWaiting ? total + 1 : total, done),
            IsDone = finished,
        };
    }

    private static GoalArc Arc(Story story) => new()
    {
        Key = KeyPrefix + story.Id,
        Name = story.Title,
        Done = "Its last chapter is finished.",
        Kind = GoalKind.Story,
        Unit = "chapters",
    };

    private static string Note(Story story, string place, AdventureStanding? chapter)
    {
        var note = story.State == StoryState.Paused
            ? $"Paused at {place}"
            : story.IsOff ? $"Switched off at {place}" : place;

        var now = story.State == StoryState.Running && chapter is { Adventure.IsActive: true, CurrentTrigger: { } trigger }
            ? trigger.Progress(chapter.Counted)?.Replace(": ", ", ", StringComparison.Ordinal) ?? trigger.Describe()
            : null;

        return now is null ? note : $"{note}. Now: {Lower(now)}";
    }

    private static string Lower(string text) => char.ToLowerInvariant(text[0]) + text[1..];
}
