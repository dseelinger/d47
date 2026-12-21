using System.Text.Json.Serialization;

namespace D47.Core.Stories;

/// <summary>Where a picked story stands.</summary>
public enum StoryState
{
    /// <summary>A chapter is under way or being started, or the story waits for its next chapter to be published.</summary>
    Running,

    /// <summary>The current chapter was abandoned on the Adventures page; Resume begins it again.</summary>
    Paused,

    /// <summary>A shelved run stopped by Abandon.</summary>
    Abandoned,

    /// <summary>Stopped by Abandon while current, or withdrawn.</summary>
    Ended,

    /// <summary>Its last chapter is done, and its author has finished it.</summary>
    Finished,

    /// <summary>Set aside by Switch or No story: switched off until it is made active again.</summary>
    Shelved,
}

/// <summary>A stretch during which the Commander had the story switched off; <see cref="To"/> is null while it is still off.</summary>
public sealed record StoryOffSpan(DateTimeOffset From, DateTimeOffset? To);

/// <summary>A stock story the Commander picked: a chain of chapters, each an adventure.</summary>
public sealed record Story
{
    public required string Id { get; init; }

    public required string Title { get; init; }

    /// <summary>The card's public layer as it read when the story was picked.</summary>
    public required string PublicLayer { get; init; }

    /// <summary>The card's <see cref="StoryCard.Format"/> when the story was picked; 0 for a run from before written stories.</summary>
    public int Format { get; init; }

    /// <summary>Whether every chapter is played as its author wrote it. A run that is not is on file only for its log.</summary>
    [JsonIgnore]
    public bool IsWritten => Format == StoryCard.WrittenFormat;

    /// <summary>Whether the run was ended because its story was withdrawn.</summary>
    public bool Withdrawn { get; init; }

    /// <summary>How many chapters the story had when its current chapter began, or since then when it began or stopped waiting for one; 0 for a run that is not of a written story.</summary>
    public int ChapterCount { get; init; }

    /// <summary>Whether the story's file was <see cref="WrittenStory.Unfinished"/> when <see cref="ChapterCount"/> was read from it.</summary>
    public bool Unfinished { get; init; }

    /// <summary>Whether the last published chapter of an unfinished story is done and no later one is published.</summary>
    public bool Waiting { get; init; }

    /// <summary>Whether the story runs with nothing to play until its author publishes the next chapter.</summary>
    [JsonIgnore]
    public bool IsWaiting => Waiting && State == StoryState.Running;

    /// <summary>The chapters' adventure keys, oldest first.</summary>
    public IReadOnlyList<string> Chapters { get; init; } = [];

    public StoryState State { get; init; } = StoryState.Running;

    public DateTimeOffset PickedAt { get; init; }

    /// <summary>Read from older files only: the Commander's default Backstory, which <see cref="StoryStore"/> moves to the Commander on load.</summary>
    public string? BackstoryBefore { get; init; }

    /// <summary>When it was abandoned, ended or finished.</summary>
    public DateTimeOffset? StoppedAt { get; init; }

    /// <summary>Play sessions, counted by <c>LoadGame</c>, since the story was picked.</summary>
    public int Sessions { get; init; }

    /// <summary>The timestamp of the last <c>LoadGame</c> counted in <see cref="Sessions"/>, so a replayed one is not counted again.</summary>
    public DateTimeOffset? LastSessionAt { get; init; }

    /// <summary>The cast ids who have been introduced to the Commander in this story.</summary>
    public IReadOnlyList<string> Introduced { get; init; } = [];

    /// <summary>The Commander's own vote for this story, 1 to 5, or null.</summary>
    public int? Rating { get; init; }

    /// <summary>Whether a vote or a withdrawal has not yet reached the ratings Worker.</summary>
    public bool RatingPending { get; init; }

    /// <summary>The stretches the Commander had the story switched off, oldest first. The last is open while it is off.</summary>
    public IReadOnlyList<StoryOffSpan> OffSpans { get; init; } = [];

    /// <summary>The stretches the game ran without Odyssey, oldest first. The last is open until a LoadGame says it is back.</summary>
    public IReadOnlyList<StoryOffSpan> WithoutOdyssey { get; init; } = [];

    /// <summary>Whether the last LoadGame since the story was picked ran without Odyssey.</summary>
    [JsonIgnore]
    public bool IsWithoutOdyssey => WithoutOdyssey.Count > 0 && WithoutOdyssey[^1].To is null;

    /// <summary>Whether the Commander has the story switched off.</summary>
    [JsonIgnore]
    public bool IsOff => OffSpans.Count > 0 && OffSpans[^1].To is null;

    /// <summary>Running or paused: the Commander's current story. A Commander has at most one.</summary>
    [JsonIgnore]
    public bool IsCurrent => State is StoryState.Running or StoryState.Paused;

    /// <summary>Current or shelved: a run that can still be played.</summary>
    [JsonIgnore]
    public bool IsCurrentOrShelved => IsCurrent || State == StoryState.Shelved;

    [JsonIgnore]
    public string? CurrentChapter => Chapters.Count > 0 ? Chapters[^1] : null;

    public Story Paused() => this with { State = StoryState.Paused };

    public Story Resumed() => this with { State = StoryState.Running };

    /// <summary>Shelves the story: it is switched off, with its chapter kept.</summary>
    public Story Shelved(DateTimeOffset now) => SwitchedOff(now) with { State = StoryState.Shelved };

    /// <summary>Makes a shelved story active again, running and switched on.</summary>
    public Story Unshelved(DateTimeOffset now) => SwitchedOn(now).Resumed();

    /// <summary>Whether the story was switched off at this moment.</summary>
    public bool WasOffAt(DateTimeOffset at) => OffSpans.Any(span => at >= span.From && (span.To is not { } end || at < end));

    public Story SwitchedOff(DateTimeOffset now) => IsOff ? this : this with { OffSpans = [.. OffSpans, new StoryOffSpan(now, null)] };

    public Story SwitchedOn(DateTimeOffset now) =>
        IsOff ? this with { OffSpans = [.. OffSpans.SkipLast(1), OffSpans[^1] with { To = now }] } : this;

    /// <summary>Records a LoadGame: opens a without-Odyssey stretch when it ran without, and closes one when it ran with.</summary>
    public Story Loaded(bool odyssey, DateTimeOffset at) => (odyssey, IsWithoutOdyssey) switch
    {
        (false, false) => this with { WithoutOdyssey = [.. WithoutOdyssey, new StoryOffSpan(at, null)] },
        (true, true) when at >= WithoutOdyssey[^1].From => this with { WithoutOdyssey = [.. WithoutOdyssey.SkipLast(1), WithoutOdyssey[^1] with { To = at }] },
        _ => this,
    };
}
