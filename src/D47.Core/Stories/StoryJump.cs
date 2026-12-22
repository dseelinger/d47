namespace D47.Core.Stories;

/// <summary>The point a story is moved forward to: a clue by its 0-based index, or the finale.</summary>
public readonly record struct StoryJumpTarget(int? Clue)
{
    public static StoryJumpTarget Finale => new(null);

    public static StoryJumpTarget AtClue(int clue) => new(clue);
}

/// <summary>Moves a story forward so the chapter written next leads to a chosen clue, or opens the finale.</summary>
public static class StoryJump
{
    /// <summary>Why a Goals story cannot be moved: its clues and finale wait for Goals progress, which a jump cannot bring.</summary>
    public const string GoalsRefusal = "A Goals story cannot be jumped: its clues and finale wait for your Goals progress.";

    /// <summary>Why the story cannot be moved to the target, or null.</summary>
    public static string? Refusal(Story story, StoryJumpTarget target)
    {
        ArgumentNullException.ThrowIfNull(story);

        var clues = story.Pacing.Clues;

        if (!story.IsCurrent)
        {
            return "No story is running.";
        }

        if (story.FinaleFrom is not null)
        {
            return "The story is already in its finale.";
        }

        if (story.GoalsAtPick is not null)
        {
            return GoalsRefusal;
        }

        if (target.Clue is not { } clue)
        {
            return null;
        }

        if (clue < 0 || clue >= clues)
        {
            return "The story has no such clue.";
        }

        return clue < story.CluesGiven ? "That clue has been given." : null;
    }

    /// <summary>
    /// The story with every clue before the target given and act one behind it, or null when <see cref="Refusal"/> gives a
    /// reason. The chapter written in place of the current one gives the target clue when it is finished, or opens the
    /// finale. A story with no beacon scan yet takes <paramref name="now"/> as its scan.
    /// </summary>
    public static Story? Jump(Story story, StoryJumpTarget target, DateTimeOffset now) =>
        Refusal(story, target) is not null
            ? null
            : story with
            {
                CluesGiven = target.Clue ?? story.Pacing.Clues,
                ClueChapter = Math.Max(0, story.Chapters.Count - 1),
                BeaconScanAt = story.BeaconScanAt ?? now,
            };
}
