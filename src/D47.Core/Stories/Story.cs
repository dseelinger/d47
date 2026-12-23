using System.Text.Json.Serialization;
using D47.Core.Adventures;
using D47.Core.Persona;

namespace D47.Core.Stories;

/// <summary>Where a picked story stands.</summary>
public enum StoryState
{
    /// <summary>A chapter is under way or being written.</summary>
    Running,

    /// <summary>The current chapter was abandoned on the Adventures page; Resume begins it again.</summary>
    Paused,

    /// <summary>Stopped by Switch, for another story; read in a saved story, never written.</summary>
    Abandoned,

    /// <summary>Stopped by Abandon.</summary>
    Ended,

    /// <summary>Its last finale chapter is done.</summary>
    Finished,

    /// <summary>Set aside by Switch or No story: switched off, with the chapter under way dropped, until it is made active again.</summary>
    Shelved,
}

/// <summary>A stretch during which the Commander had the story switched off; <see cref="To"/> is null while it is still off.</summary>
public sealed record StoryOffSpan(DateTimeOffset From, DateTimeOffset? To);

/// <summary>
/// One objective the Commander asked for, held outside the chapter count. <see cref="Key"/> is its one-step adventure,
/// <see cref="Chapter"/> the chapter it interrupted, <see cref="Words"/> the Commander's reason, and <see cref="Done"/> the
/// titles of that chapter's objectives already done.
/// </summary>
public sealed record StoryDetour(string Key, string Chapter, string Words, DateTimeOffset At, IReadOnlyList<string> Done);

/// <summary>
/// The Commander's request to write the current chapter again from where they are: <see cref="Chapter"/> is the chapter set
/// aside, and <see cref="Done"/> the titles of its objectives already done.
/// </summary>
public sealed record StoryRewrite(string Chapter, DateTimeOffset At, IReadOnlyList<string> Done);

/// <summary>A stock story the Commander picked: a chain of chapters, each an adventure written as they play.</summary>
public sealed record Story
{
    public required string Id { get; init; }

    public required string Title { get; init; }

    /// <summary>The card's public layer as it read when the story was picked.</summary>
    public required string PublicLayer { get; init; }

    /// <summary>The <see cref="Format"/> of a run of a written story, which v1.92.0 to v1.93.2 saved.</summary>
    public const int WrittenFormat = 2;

    /// <summary>The format this build plays: the <see cref="Format"/> of a new run, and the <see cref="StoryCard.Format"/> of a card that is listed.</summary>
    public const int CurrentFormat = 3;

    /// <summary>The story format the run was picked in; 0 for a run saved without one.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int Format { get; init; }

    /// <summary>The number of clues in the hidden entry when the story was picked; a story saved without one has fourteen.</summary>
    public int ClueCount { get; init; } = StoryPacing.OneYear.Clues;

    /// <summary>Read from older files only: the <see cref="StoryPacing.Key"/> that <see cref="StoryStore"/> replaces with <see cref="ClueCount"/> on load.</summary>
    [JsonPropertyName("length")]
    public string? PacingKeyBefore { get; init; }

    /// <summary>How the story is paced: by its <see cref="ClueCount"/>, or as fourteen clues for a count this build does not know.</summary>
    [JsonIgnore]
    public StoryPacing Pacing => StoryPacing.ForClues(ClueCount) ?? StoryPacing.OneYear;

    /// <summary>The chapters' adventure keys, oldest first.</summary>
    public IReadOnlyList<string> Chapters { get; init; } = [];

    public StoryState State { get; init; } = StoryState.Running;

    public DateTimeOffset PickedAt { get; init; }

    /// <summary>Whether the card had no beacon when the story was picked: it waits for no scan, brings no core aboard and holds none back.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool NoBeacon { get; init; }

    /// <summary>
    /// When the Commander first scanned a Guardian beacon while this story ran, or the pick for a narrated scan; always null
    /// for a story with <see cref="NoBeacon"/>.
    /// </summary>
    public DateTimeOffset? BeaconScanAt { get; init; }

    /// <summary>When the story stopped waiting for its beacon scan: the scan, or the pick with <see cref="NoBeacon"/>; null while it waits.</summary>
    [JsonIgnore]
    public DateTimeOffset? BeaconSettledAt => NoBeacon ? PickedAt : BeaconScanAt;

    /// <summary>Whether the story still waits for its beacon scan.</summary>
    [JsonIgnore]
    public bool AwaitsBeacon => BeaconSettledAt is null;

    /// <summary>Whether the first beacon scan was narrated at the pick; it counts as one beacon, in no system.</summary>
    public bool BeaconNarrated { get; init; }

    /// <summary>The beacon systems the Commander scanned while this story was current, by <c>SystemAddress</c>, in order.</summary>
    public IReadOnlyList<long> BeaconSystems { get; init; } = [];

    /// <summary>The beacon scans carried over at the pick from the Commander's earlier stories, in no system; 0 when the story flies to its own beacon.</summary>
    public int BeaconsRemembered { get; init; }

    /// <summary>The Backstory in force when the story was shelved or switched off; null until then, when the card's words apply.</summary>
    public string? Backstory { get; init; }

    /// <summary>Read from older files only: the Commander's default Backstory, which <see cref="StoryStore"/> moves to the Commander on load.</summary>
    public string? BackstoryBefore { get; init; }

    /// <summary>When it was abandoned, ended or finished.</summary>
    public DateTimeOffset? StoppedAt { get; init; }

    /// <summary>When the current pause began, while <see cref="State"/> is paused.</summary>
    public DateTimeOffset? PausedAt { get; init; }

    /// <summary>Play sessions, counted by <c>LoadGame</c>, since the story was picked.</summary>
    public int Sessions { get; init; }

    /// <summary>The timestamp of the last <c>LoadGame</c> counted in <see cref="Sessions"/>, so a replayed one is not counted again.</summary>
    public DateTimeOffset? LastSessionAt { get; init; }

    /// <summary>How many of the hidden layer's clues have been spoken.</summary>
    public int CluesGiven { get; init; }

    /// <summary>
    /// The number of the last chapter that gives no further clue: the one that ends act one, then the one the last clue
    /// before the finale was given for. Each chapter after it gives one. 0 when a jump has passed act one.
    /// </summary>
    public int? ClueChapter { get; init; }

    /// <summary>The cast ids whose introduction the narrator has said or posted in this story.</summary>
    public IReadOnlyList<string> Introduced { get; init; } = [];

    /// <summary>
    /// Each boarding and leaving of the cast's spans that has happened: folded in from the chapters before the current one, or
    /// applied at a chapter's opening as passed.
    /// </summary>
    public IReadOnlyList<StorySwitch> Switched { get; init; } = [];

    /// <summary>In a story saved before <see cref="Switched"/>, the cast ids whose first-span boarding has happened; read, never written.</summary>
    public IReadOnlyList<string>? Boarded { get; init; }

    /// <summary>In a story saved before <see cref="Switched"/>, the cast ids whose first-span leaving has happened; read, never written.</summary>
    public IReadOnlyList<string>? Left { get; init; }

    /// <summary>The cast ids whose boarding beat has passed while the ship had no seat for them, handed to the next chapter drawn with a free seat.</summary>
    public IReadOnlyList<string> AwaitingSeat { get; init; } = [];

    /// <summary>The value of <see cref="Sessions"/> when a cast member last reacted to what the Commander did.</summary>
    public int? ReactionSession { get; init; }

    /// <summary>When the ending message was posted, once it has been.</summary>
    public DateTimeOffset? EndingPostedAt { get; init; }

    /// <summary>The id of the ending option the Commander chose, once they have.</summary>
    public string? EndingChoice { get; init; }

    /// <summary>The number of the first finale chapter, once the finale has begun.</summary>
    public int? FinaleFrom { get; init; }

    /// <summary>The landable body the finale ends on, named by finale chapter 1.</summary>
    public AdventureDestination? FinaleDestination { get; init; }

    /// <summary>Which finale chapter, counted from 1, is the current one, or null outside the finale.</summary>
    [JsonIgnore]
    public int? FinaleChapter => FinaleFrom is { } from && Chapters.Count >= from ? Chapters.Count - from + 1 : null;

    /// <summary>The Commander's own vote for this story, 1 to 5, or null.</summary>
    public int? Rating { get; init; }

    /// <summary>Whether a vote or a withdrawal has not yet reached the ratings Worker.</summary>
    public bool RatingPending { get; init; }

    /// <summary>The activities the Commander refused, as <see cref="RefusedActivities"/> keys. No later beat of this story asks for one.</summary>
    public IReadOnlyList<string> Refused { get; init; } = [];

    /// <summary>The <see cref="Goals.GoalCatalogue"/> area each of the last chapters worked, by chapter number; a chapter that worked none is absent.</summary>
    public IReadOnlyDictionary<int, string> AreasWorked { get; init; } = new Dictionary<int, string>();

    /// <summary>The areas whose objective the Commander refused in this story; no later chapter works one.</summary>
    public IReadOnlyList<string> AreasRefused { get; init; } = [];

    /// <summary>The chapters, by key, in which the Commander applied a Change objective replacement.</summary>
    public IReadOnlyList<string> ChangedChapters { get; init; } = [];

    /// <summary>The open detour; the chapter it interrupted is written again once it fires. Null when none.</summary>
    public StoryDetour? Detour { get; init; }

    /// <summary>The chapter set aside to be written again from where the Commander is; the tick writes it. Null when none.</summary>
    public StoryRewrite? Rewrite { get; init; }

    /// <summary>How many times the current chapter number has been written again; writing a new number resets it.</summary>
    public int Rewrites { get; init; }

    /// <summary>The system, Sol or Colonia, the story's chapters head for after changed chapters in the black; null when none.</summary>
    public string? HomeTarget { get; init; }

    /// <summary>The span in the black the draw opened, while it is open; null when none.</summary>
    [JsonConverter(typeof(DrawnSpanConverter))]
    public DrawnSpan? DrawnSpan { get; init; }

    /// <summary>The number of the last chapter of the last drawn span to close; null before one has.</summary>
    public int? SpanClosedAt { get; init; }

    /// <summary>The system the Commander named when changing an objective, which later chapters travel toward until they arrive; null when none.</summary>
    public AdventureHeading? ChosenDestination { get; init; }

    /// <summary>For each span of the hidden entry's <c>black</c>, by index, the stop of its <c>toward</c> list it has reached.</summary>
    public IReadOnlyDictionary<int, int> TowardLegs { get; init; } = new Dictionary<int, int>();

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

    /// <summary>
    /// The beacons scanned: a narrated scan and then each system, the remembered scans and then each system, or the
    /// systems, counting a scan stamped in <see cref="BeaconScanAt"/> before the systems were recorded.
    /// </summary>
    [JsonIgnore]
    public int BeaconsScanned => BeaconNarrated
        ? BeaconSystems.Count + 1
        : BeaconsRemembered > 0
            ? BeaconsRemembered + BeaconSystems.Count
            : Math.Max(BeaconSystems.Count, BeaconScanAt is null ? 0 : 1);

    /// <summary>
    /// The Guardian cores this story holds back: all of them until its first beacon scan, the Heretic until a
    /// second beacon's, and none while it is paused, switched off, without Odyssey or stopped, or with <see cref="NoBeacon"/>.
    /// </summary>
    [JsonIgnore]
    public HeldCores HeldCores => NoBeacon || State != StoryState.Running || IsOff || IsWithoutOdyssey
        ? HeldCores.None
        : BeaconsScanned switch
        {
            0 => HeldCores.All,
            1 => HeldCores.Heretic,
            _ => HeldCores.None,
        };

    /// <summary>Whether the story opened with a beacon scan behind it, narrated or remembered, rather than flying to one.</summary>
    [JsonIgnore]
    public bool OpenedAfterScan => BeaconNarrated || BeaconsRemembered > 0;

    /// <summary><see cref="HeldCores"/> with this story's title.</summary>
    [JsonIgnore]
    public CoreHold CoreHold => HeldCores == HeldCores.None ? CoreHold.None : new CoreHold(HeldCores, Title, OpenedAfterScan);

    [JsonIgnore]
    public string? CurrentChapter => Chapters.Count > 0 ? Chapters[^1] : null;

    public Story Paused(DateTimeOffset now) => this with { State = StoryState.Paused, PausedAt = now };

    public Story Resumed() => this with { State = StoryState.Running, PausedAt = null };

    /// <summary>Shelves the story: an open pause ends and an off span opens.</summary>
    public Story Shelved(DateTimeOffset now) => (State == StoryState.Paused ? Resumed() : this).SwitchedOff(now) with { State = StoryState.Shelved };

    /// <summary>Makes a shelved story active again, paused: the off span closes and a pause opens.</summary>
    public Story Unshelved(DateTimeOffset now) => SwitchedOn(now).Paused(now);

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
