using D47.Core.Adventures;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Persona;
using Microsoft.Extensions.Logging;

namespace D47.Core.Stories;

/// <summary>An objective <see cref="StoryDirector.CurrentObjective"/> returns: its standing, its story's name, and whether the stock story is paused.</summary>
public sealed record ShownObjective(AdventureStanding Standing, string StoryName, bool Paused);

/// <summary>Runs a stock story as a chain of adventures: Pick begins chapter one, and a finished chapter has the next begun.</summary>
/// <param name="setBackstory">Sets the Commander's Backstory. Called only when a run that had replaced it is ended or deleted.</param>
public sealed partial class StoryDirector(
    StoryStore stories,
    AdventureBook book,
    Func<StoryCatalog> catalog,
    Action<string, string> setBackstory,
    ILogger logger)
{
    private readonly Lock _gate = new();

    /// <summary>The galaxy search, or null while it is off; with none, a chapter that docks at the nearest station does not start.</summary>
    public Func<IGalaxyService?>? Galaxy { get; set; }

    /// <summary>Commanders with a chapter being started.</summary>
    private readonly HashSet<string> _writing = new(StringComparer.Ordinal);

    /// <summary>Failed chapters whose ending is being stored on the pool, by commander and key.</summary>
    private readonly HashSet<string> _failing = new(StringComparer.Ordinal);

    /// <summary>Commanders whose next chapter did not start; the tick does not retry until WriteNextAsync is called.</summary>
    private readonly HashSet<string> _failed = new(StringComparer.Ordinal);

    /// <summary>When each Commander's objective met by what is there may next be fired, <see cref="DateTimeOffset.MaxValue"/> while it is being fired on the pool.</summary>
    private readonly Dictionary<string, DateTimeOffset> _stateDue = new(StringComparer.Ordinal);

    /// <summary>How long an objective met by what is there that could not be fired waits before it is tried again.</summary>
    private static readonly TimeSpan StateRetry = TimeSpan.FromSeconds(10);

    /// <summary>How long after an activity's subject was found not yet there, or not yet gone, it is looked up again.</summary>
    private static readonly TimeSpan SubjectRecheck = TimeSpan.FromSeconds(2);

    /// <summary>Whether the story files are being swapped; the tick and journal events are skipped and every write is refused.</summary>
    private bool _switching;

    private bool? _odyssey;

    /// <summary>Why stories are off when the game runs without Odyssey: shown on the Stories page and returned as the refusal.</summary>
    public const string NeedsOdyssey =
        "Stories need Elite Dangerous: Odyssey. Most chapters use it: on-foot missions, settlements, exobiology and suits. "
        + "Your last session ran without it, so stories are off. Odyssey is a low-cost expansion from the Frontier Store, "
        + "Steam or Epic, and stories start working at the next session after it is installed.";

    /// <summary>Why no chapter starts while the story files are swapped.</summary>
    public const string Swapping = "The story files are being swapped. Try again in a moment.";

    /// <summary>Why a story cannot be shelved, or its objective marked done, while a chapter is being started.</summary>
    public const string Starting = "A chapter is being started. Try again in a moment.";

    public StoryStore Stories => stories;

    /// <summary>Where a story's chapters go once they are neither the current chapter nor the one before it.</summary>
    public StoryChapterArchive Archive { get; set; } = StoryChapterArchive.InMemory();

    /// <summary>Each run's own record of its lines and clips, or null when none is kept.</summary>
    public StoryRunRecord? Records { get; set; }

    /// <summary>The core aboard, which speaks a story's core lines when it is the story's core.</summary>
    public Func<Persona.Persona?> Aboard { get; set; } = () => null;

    /// <summary>Raised with a story's title and <see cref="WithdrawnSentence"/> when the story that was current is ended as withdrawn.</summary>
    public event Action<string, string>? Withdrew;

    /// <summary>Raised when a story starts, resumes or is switched on. A handler runs on the caller's thread and must not block.</summary>
    public event Action? Began;

    /// <summary>Raised when a cast member of the current story is introduced. A handler runs on the caller's thread and must not block.</summary>
    public event Action? CastIntroduced;

    /// <summary>The provider the ship speaks through and the voices paired with the cast on it; null leaves every member in the story's voice.</summary>
    public Func<ShipSpeech?> Ship { get; set; } = () => null;

    /// <summary>The voices the Commander chose for story characters, keyed as <see cref="Configuration.D47Settings.StoryVoices"/>.</summary>
    public Func<IReadOnlyDictionary<string, Configuration.StoryVoiceChoice>> Choices { get; set; } =
        () => new Dictionary<string, Configuration.StoryVoiceChoice>();

    private StoryCastMember Member(WrittenStory written, WrittenMember member)
    {
        var shown = StorySpeakerShown.Of(written.Id, member);
        var choices = Choices();
        var ship = Ship();

        return new StoryCastMember(
            written.Id, written.Title, shown, StoryVoices.Own(shown, member.Link, ship), StoryVoices.Voice(shown, member.Link, choices, ship))
        {
            Role = member.Role,
            SpeaksName = (choices.GetValueOrDefault(shown.Picture) ?? ship?.Pairings?.GetValueOrDefault(shown.Picture))?.VoiceName,
        };
    }

    /// <summary>The Commander's notes on a story's cast member, by Frontier ID, story id and cast id; null for none.</summary>
    public Func<string?, string, string, string?> CastNotes { get; set; } = (_, _, _) => null;

    /// <summary>Records that cast member <paramref name="castId"/> of story <paramref name="storyId"/> has been introduced.</summary>
    public void Introduced(string? frontierId, string storyId, string castId)
    {
        var added = false;

        stories.Update(frontierId, storyId, story =>
        {
            added = story.IsCurrent && !story.Introduced.Contains(castId, StringComparer.Ordinal);

            return added ? story with { Introduced = [.. story.Introduced, castId] } : story;
        });

        if (added)
        {
            CastIntroduced?.Invoke();
        }
    }

    /// <summary>A speaker of story <paramref name="storyId"/>, current or not, or null.</summary>
    public StorySpeakerShown? Speaker(string storyId, string castId) =>
        catalog().Written(storyId) is { } written ? Shown(written, castId) : null;

    public StoryCatalog Catalog => catalog();

    /// <summary>The Commander's game state, for where they are and the ship they fly.</summary>
    public Func<CommanderGameState?> Game { get; set; } = () => null;

    /// <summary>Whether d47's settings are this Commander's now and the setting of this key has the value, or, for a null value, is not at its default. Read on the tick.</summary>
    public Func<string?, string, string?, bool> HasSetting { get; set; } = (_, _, _) => false;

    /// <summary>
    /// Whether the named subject of an add or remove activity is there now for this Commander, given its name and, for a system,
    /// its address when known; null when d47 cannot tell. Called on the pool.
    /// </summary>
    public Func<string?, StoryActivity, string, long?, bool?> SubjectIsThere { get; set; } = (_, _, _, _) => null;

    /// <summary>Raised as the start of a chapter begins and ends, on the thread doing it.</summary>
    public event Action? WritingChanged;

    internal AdventureBook Book => book;

    /// <summary>Whether a chapter is being started for this Commander.</summary>
    public bool IsWriting(string? frontierId) => Holds(_writing, frontierId);

    /// <summary>The time a chapter begins: after its station is found, so events during the search do not count toward it.</summary>
    public Func<DateTimeOffset> Clock { get; set; } = () => DateTimeOffset.UtcNow;

    /// <summary>The clock a station search runs on.</summary>
    public TimeProvider Time { get; init; } = TimeProvider.System;

    /// <summary>Raised when a LoadGame changes whether the game runs with Odyssey.</summary>
    public event Action? OdysseyChanged;

    /// <summary>
    /// Whether stories are off for want of Odyssey: the last LoadGame seen ran without it, or the current story's
    /// last one did. False before any LoadGame is seen.
    /// </summary>
    public bool WithoutOdyssey(string? frontierId)
    {
        lock (_gate)
        {
            if (_odyssey == false)
            {
                return true;
            }
        }

        return stories.Current(frontierId) is { IsWithoutOdyssey: true };
    }

    /// <summary>
    /// While the story files are swapped, skips the tick and journal events and refuses every chapter start. False, and nothing
    /// stopped, while a chapter is being started for any Commander or another swap is under way.
    /// </summary>
    public bool HoldForSwitch()
    {
        lock (_gate)
        {
            if (_switching || _writing.Count > 0)
            {
                return false;
            }

            _switching = true;
            return true;
        }
    }

    /// <summary>Forgets the failed starts and standings of the files swapped out, and ends the swap.</summary>
    public void ReleaseSwitch()
    {
        book.WalkAgain();

        lock (_gate)
        {
            _failed.Clear();
            _notStarted.Clear();
            _switching = false;
        }
    }

    private bool Switching
    {
        get
        {
            lock (_gate)
            {
                return _switching;
            }
        }
    }

    /// <summary>Whether the next chapter did not start and waits for <see cref="WriteNextAsync"/>.</summary>
    public bool WriteFailed(string? frontierId) => Holds(_failed, frontierId);

    /// <summary>Starts a story's chapter one when none is current, or goes on where its shelved run was. Returns a refusal or null.</summary>
    public Task<string?> PickAsync(string? frontierId, string id, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (catalog().Find(id) is not { } card)
        {
            return Task.FromResult<string?>("There is no story by that name.");
        }

        if (WithoutOdyssey(frontierId))
        {
            return Task.FromResult<string?>(NeedsOdyssey);
        }

        if (stories.Current(frontierId) is { } current)
        {
            return Task.FromResult<string?>(string.Equals(current.Id, card.Id, StringComparison.OrdinalIgnoreCase)
                ? $"{current.Title} is already your story."
                : $"{current.Title} is your story. Switch to change it.");
        }

        if (stories.Find(frontierId, card.Id) is { State: StoryState.Shelved, IsWritten: true } shelved)
        {
            Unshelve(frontierId, shelved, now);
            return Task.FromResult<string?>(null);
        }

        return PickWrittenAsync(frontierId, card, now, cancellationToken);
    }

    /// <summary>Shelves the current story and picks another, or makes the other's shelved run active again.</summary>
    public Task<string?> SwitchAsync(string? frontierId, string id, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (WithoutOdyssey(frontierId))
        {
            return Task.FromResult<string?>(NeedsOdyssey);
        }

        if (stories.Current(frontierId) is { } current)
        {
            if (string.Equals(current.Id, id, StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult<string?>($"{current.Title} is already your story.");
            }

            if (catalog().Find(id) is null)
            {
                return Task.FromResult<string?>("There is no story by that name.");
            }

            if (ShelveRefusal(frontierId) is { } refusal)
            {
                return Task.FromResult<string?>(refusal);
            }

            Shelve(frontierId, current, now);
        }

        return PickAsync(frontierId, id, now, cancellationToken);
    }

    /// <summary>No story: shelves the current story and leaves none active. Writes files, so it never runs on the tick. Returns a refusal or null.</summary>
    public string? ShelveCurrent(string? frontierId, DateTimeOffset now)
    {
        if (stories.Current(frontierId) is not { } current)
        {
            return "No story is running.";
        }

        if (ShelveRefusal(frontierId) is { } refusal)
        {
            return refusal;
        }

        Shelve(frontierId, current, now);
        return null;
    }

    /// <summary>Raised after a story is shelved, by a switch or by <see cref="ShelveCurrent"/>.</summary>
    public event Action? Shelved;

    private string? ShelveRefusal(string? frontierId) =>
        Switching ? Swapping
        : IsWriting(frontierId) ? Starting
        : null;

    /// <summary>Shelves the story: it keeps its chapter, silent while it is off.</summary>
    private void Shelve(string? frontierId, Story story, DateTimeOffset now)
    {
        stories.Update(frontierId, story.Id, saved => saved.PickedAt == story.PickedAt && saved.IsCurrent ? saved.Shelved(now) : saved);
        logger.LogInformation("{Title} is shelved", story.Title);
        Shelved?.Invoke();
    }

    /// <summary>Makes a shelved run active again, running at once.</summary>
    private void Unshelve(string? frontierId, Story shelved, DateTimeOffset now)
    {
        stories.Update(frontierId, shelved.Id, saved => saved.PickedAt == shelved.PickedAt && saved.State == StoryState.Shelved
            ? saved.Unshelved(now)
            : saved);
        logger.LogInformation("{Title} is active again", shelved.Title);
        Began?.Invoke();
    }

    /// <summary>Ends the current story and moves its chapters to the archive.</summary>
    public string? Abandon(string? frontierId, DateTimeOffset now)
    {
        if (stories.Current(frontierId) is not { } current)
        {
            return "No story is running.";
        }

        Stop(frontierId, current, StoryState.Ended, now);
        return null;
    }

    /// <summary>What a run ended as withdrawn says on its page and in its message.</summary>
    public const string WithdrawnSentence = "This story was withdrawn, so it has ended.";

    /// <summary>
    /// Ends every Commander's run that is running, paused, shelved or switched off and is not of a written story. The words of
    /// such a run replaced its Commander's Backstory while it was current, so each Commander's own, kept beside their stories,
    /// is put back first. Writes files, so it never runs on the tick. Returns how many it ended.
    /// </summary>
    public int EndUnwritten(DateTimeOffset now)
    {
        foreach (var (frontierId, _) in stories.All().Where(pair => ReplacedBackstory(pair.Story)))
        {
            setBackstory(frontierId, stories.DefaultBackstory(frontierId) ?? "");
        }

        return EndWithdrawn(story => !story.IsWritten, now);
    }

    /// <summary>Whether the Backstory has this run's words in place of the Commander's own.</summary>
    private static bool ReplacedBackstory(Story story) => story is { IsWritten: false, IsCurrent: true, IsOff: false };

    /// <summary>
    /// Ends every Commander's playable run whose story is not in <paramref name="listed"/>, the ids on a list fetched
    /// this session, unless the catalog's card for it is <see cref="StoryCard.Unpublished"/>. Writes files, so it never
    /// runs on the tick. Returns how many it ended.
    /// </summary>
    public int EndUnlisted(IReadOnlyCollection<string> listed, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(listed);

        return EndWithdrawn(
            story => !listed.Contains(story.Id, StringComparer.OrdinalIgnoreCase) && catalog().Find(story.Id) is not { Unpublished: true },
            now);
    }

    private int EndWithdrawn(Func<Story, bool> withdrawn, DateTimeOffset now)
    {
        var ended = 0;

        foreach (var (frontierId, run) in stories.All().Where(pair => pair.Story.IsCurrentOrShelved && withdrawn(pair.Story)).ToList())
        {
            Stop(frontierId, run with { Withdrawn = true }, StoryState.Ended, now);
            ended++;

            if (run.IsCurrent)
            {
                Withdrew?.Invoke(run.Title, WithdrawnSentence);
            }
        }

        return ended;
    }

    /// <summary>The refusal for deleting the active run.</summary>
    public const string ActiveRunRefusal = "The active story's run cannot be deleted.";

    /// <summary>The refusal for deleting a shelved run.</summary>
    public const string ShelvedRunRefusal = "A shelved story can come back, so its run cannot be deleted. Abandon it first.";

    /// <summary>
    /// Deletes a finished or stopped run: its record in the story file, its folder of lines and clips, and its archived chapters.
    /// Refuses the active run and a shelved one. Writes files, so it never runs on the tick. Returns a refusal or null.
    /// </summary>
    public string? DeleteRun(string? frontierId, Story run)
    {
        ArgumentNullException.ThrowIfNull(run);

        if (stories.For(frontierId).FirstOrDefault(saved => saved.Id == run.Id && saved.PickedAt == run.PickedAt) is not { } saved)
        {
            return "That story run is no longer on file.";
        }

        if (saved.IsCurrent)
        {
            return ActiveRunRefusal;
        }

        if (saved.State == StoryState.Shelved)
        {
            return ShelvedRunRefusal;
        }

        stories.Remove(frontierId, saved);
        Records?.Delete(frontierId, saved);
        Archive.RemoveWhere(frontierId, chapter => chapter.Of(saved));
        book.Store.RemoveWhere(frontierId, adventure => saved.Chapters.Contains(adventure.Key, StringComparer.OrdinalIgnoreCase));
        logger.LogInformation("Deleted the run of {Title} picked {PickedAt}", saved.Title, saved.PickedAt);
        return null;
    }

    /// <summary>Ends a shelved run. Writes files, so it never runs on the tick. Returns a refusal or null.</summary>
    public string? AbandonShelved(string? frontierId, Story run, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(run);

        if (stories.For(frontierId).FirstOrDefault(saved => saved.Id == run.Id && saved.PickedAt == run.PickedAt) is not { State: StoryState.Shelved } shelved)
        {
            return "That story run is not shelved.";
        }

        Stop(frontierId, shelved, StoryState.Abandoned, now);
        return null;
    }

    /// <summary>
    /// Deletes what the Commander had before erasing their pilot data at <paramref name="erasedAt"/>: stories picked at or
    /// before it, their chapters filed and archived, and adventures accepted or written at or before it. An archived
    /// chapter with no run on record goes by its own time. Writes files,
    /// so it never runs on the tick; running it again changes nothing.
    /// </summary>
    public void ForgetErased(string frontierId, DateTimeOffset erasedAt)
    {
        ArgumentNullException.ThrowIfNull(frontierId);

        var defaultBackstory = stories.DefaultBackstory(frontierId);
        var stopped = stories.RemovePickedBy(frontierId, erasedAt);
        var kept = stories.For(frontierId);

        foreach (var run in stopped)
        {
            Records?.Delete(frontierId, run);
        }

        var adventures = book.Store.RemoveWhere(frontierId, adventure =>
            (adventure.AcceptedAt ?? adventure.Written) is not { } at
            || at <= erasedAt
            || (adventure.StoryId is { } id && !kept.Any(story => string.Equals(story.Id, id, StringComparison.OrdinalIgnoreCase))));

        var chapters = Archive.RemoveWhere(frontierId, chapter =>
            (chapter.PickedAt ?? chapter.Adventure.AcceptedAt ?? chapter.Adventure.Written) is not { } at || at <= erasedAt);

        if (stopped.Any(ReplacedBackstory))
        {
            setBackstory(frontierId, defaultBackstory ?? "");
        }

        if (stopped.Count + adventures + chapters > 0)
        {
            logger.LogInformation(
                "Erased pilot data deleted {Stories} stories, {Adventures} adventures and {Chapters} archived chapters",
                stopped.Count,
                adventures,
                chapters);
        }
    }

    /// <summary>Begins a paused story's chapter again, or starts it again from the story's file when it is no longer on file.</summary>
    public async Task<string?> ResumeAsync(string? frontierId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (stories.Current(frontierId) is not { State: StoryState.Paused } paused)
        {
            return "No story is paused.";
        }

        if (paused.CurrentChapter is { } doneKey && book.Standing(frontierId, doneKey) is { IsDone: true, Adventure.IsActive: true })
        {
            stories.Save(frontierId, paused.Resumed());
            Began?.Invoke();
            return null;
        }

        if (paused.CurrentChapter is { } key && book.Store.Find(frontierId, key) is not null)
        {
            if (book.Begin(frontierId, key, now) is { } refusal)
            {
                return refusal;
            }

            stories.Save(frontierId, paused.Resumed());
            Began?.Invoke();
            return null;
        }

        stories.Save(frontierId, paused.Resumed() with { Chapters = [.. paused.Chapters.SkipLast(1)], Waiting = false });
        Began?.Invoke();
        return await StartWrittenAsync(frontierId, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Starts the chapter the running story is owed, after a failure.</summary>
    public Task<string?> WriteNextAsync(string? frontierId, CancellationToken cancellationToken) =>
        stories.Current(frontierId) is { State: StoryState.Running }
            ? StartWrittenAsync(frontierId, cancellationToken)
            : Task.FromResult<string?>("No story is running.");

    /// <summary>
    /// Fires the beat the running story's chapter is waiting on as if the journal had shown it. Returns a refusal or null.
    /// </summary>
    public string? MarkObjectiveDone(string? frontierId, DateTimeOffset now)
    {
        var (key, refusal) = ObjectiveKey(frontierId);

        return key is null ? refusal : MarkObjectiveDone(frontierId, key, now);
    }

    /// <summary>
    /// The system the objective <see cref="MarkObjectiveDone(string?, DateTimeOffset)"/> would mark is in, or a refusal:
    /// no story, a paused story, or an objective with no place.
    /// </summary>
    public (string? System, string? Refusal) ObjectiveSystem(string? frontierId)
    {
        var (key, refusal) = ObjectiveKey(frontierId);

        if (key is null)
        {
            return (null, refusal);
        }

        return book.Standing(frontierId, key) is { } standing && standing.Destination is { } system
            ? (system, null)
            : (null, "That objective has no system to go to.");
    }

    /// <summary>
    /// The objective <see cref="MarkObjectiveDone(string?, DateTimeOffset)"/> selects, but a paused story is returned and
    /// flagged. Null with no story or with nothing active.
    /// </summary>
    public ShownObjective? CurrentObjective(string? frontierId) =>
        stories.Current(frontierId) is { } story
        && story.CurrentChapter is { } chapter
        && book.Standing(frontierId, chapter) is { Adventure.IsActive: true, IsDone: false } standing
            ? new ShownObjective(standing, story.Title, !IsRunning(frontierId))
            : null;

    private (string? Key, string? Refusal) ObjectiveKey(string? frontierId)
    {
        if (stories.Current(frontierId) is { } story
            && story.CurrentChapter is { } chapter
            && book.Standing(frontierId, chapter) is { Adventure.IsActive: true, IsDone: false })
        {
            return IsRunning(frontierId) ? (chapter, null) : (null, "Your story is paused. Resume it first.");
        }

        return (null, stories.Current(frontierId) is not { CurrentChapter: not null }
            ? "No story is under way."
            : IsRunning(frontierId) ? "The story is not waiting on an objective." : "Resume the story first.");
    }

    /// <summary>
    /// Fires the beat the chapter <paramref name="key"/> is waiting on as if the journal had shown it. With
    /// <paramref name="beat"/>, refuses when the story is no longer waiting on that beat. Returns a refusal or null.
    /// </summary>
    public string? MarkObjectiveDone(string? frontierId, string key, DateTimeOffset now, int? beat = null)
    {
        if (MarkDoneRefusal(frontierId, key) is { } refusal)
        {
            return refusal;
        }

        if (book.Standing(frontierId, key) is not { } standing)
        {
            return "There is no such story.";
        }

        if (beat is { } expected && standing.Current != expected)
        {
            return "The story has moved on from that objective.";
        }

        if (book.Step(frontierId, key, now, AdventureFold.CommanderSource) is { } stepped)
        {
            return stepped;
        }

        logger.LogInformation("{Adventure}: beat {Beat} was marked done by the Commander", standing.Adventure.Name, standing.Current + 1);
        return null;
    }

    /// <summary>
    /// Fires the objective <paramref name="standing"/> waits on, on the pool, once what is already there does it (a setting with
    /// its value, or the named subject of an add or remove activity there or gone) and the story is not being told. Returns the
    /// work it started, or null. Does not block.
    /// </summary>
    private Task<string?>? MeetState(string? frontierId, AdventureStanding standing, DateTimeOffset now)
    {
        var key = standing.Adventure.Key;

        if (standing.CurrentTrigger is not { } trigger)
        {
            return null;
        }

        var bySetting = trigger is { Kind: TriggerKind.Setting, Setting: not null };

        if ((!bySetting && !StoryActivities.IsJudgedByState(trigger))
            || book.IsCatchingUp
            || book.IsStirring(frontierId, key)
            || MarkDoneRefusal(frontierId, key) is not null
            || (bySetting && !HasSetting(frontierId, trigger.Setting!, trigger.Value)))
        {
            return null;
        }

        var commander = frontierId ?? AdventureStore.NoCommander;

        lock (_gate)
        {
            if (_stateDue.GetValueOrDefault(commander) > now)
            {
                return null;
            }

            _stateDue[commander] = DateTimeOffset.MaxValue;
        }

        var what = bySetting ? $"the setting {trigger.Setting}" : $"\"{trigger.Activity}\" for {StoryActivities.SubjectOf(trigger)}";

        return Task.Run(() =>
        {
            var due = now + SubjectRecheck;

            try
            {
                if (!bySetting && !SubjectHolds(frontierId, trigger))
                {
                    return null;
                }

                due = now + StateRetry;

                var refusal = MarkDoneRefusal(frontierId, key)
                    ?? book.Step(frontierId, key, now, bySetting ? AdventureFold.SettingSource : AdventureFold.AlreadyDoneSource, (standing.Current, standing.CurrentStep));

                if (refusal is not null)
                {
                    logger.LogWarning("{Adventure}: {What} did not finish beat {Beat}: {Refusal}", standing.Adventure.Name, what, standing.Current + 1, refusal);
                }
                else
                {
                    due = now;
                    logger.LogInformation("{Adventure}: {What} finished beat {Beat}", standing.Adventure.Name, what, standing.Current + 1);
                }
            }
            finally
            {
                lock (_gate)
                {
                    _stateDue[commander] = due;
                }
            }

            return (string?)null;
        });
    }

    /// <summary>Whether the subject of an activity judged by state is there, or gone, as its activity leaves it. Runs on the pool.</summary>
    private bool SubjectHolds(string? frontierId, AdventureTrigger trigger)
    {
        if (StoryActivities.Find(trigger.Activity) is not { } activity || StoryActivities.SubjectOf(trigger) is not { } subject)
        {
            return false;
        }

        bool? there;

        try
        {
            there = SubjectIsThere(frontierId, activity, subject, trigger.SystemAddress);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not tell whether {Subject} is there for \"{Activity}\"", subject, activity.Name);
            return false;
        }

        return activity.Leaves == ActivityLeaves.Subject ? there == true : there == false;
    }

    /// <summary>Why the objective of the chapter <paramref name="key"/> cannot be marked done now, or null.</summary>
    public string? MarkDoneRefusal(string? frontierId, string key)
    {
        if (book.Standing(frontierId, key) is not { } standing)
        {
            return "There is no such story.";
        }

        if (!standing.Adventure.IsActive || standing.CurrentBeat is null)
        {
            return "That story is not waiting on an objective.";
        }

        if (stories.Current(frontierId) is not { } story || !string.Equals(story.CurrentChapter, key, StringComparison.Ordinal))
        {
            return "That chapter is not the one your story is on.";
        }

        if (!IsRunning(frontierId))
        {
            return "Resume the story first.";
        }

        if (WithoutOdyssey(frontierId))
        {
            return NeedsOdyssey;
        }

        if (Switching)
        {
            return Swapping;
        }

        return IsWriting(frontierId) ? Starting : null;
    }

    private readonly HashSet<(string Key, int Step, string Hull)> _padWarned = [];

    /// <summary>
    /// Says once per adventure, step and hull when the ship aboard cannot use a pad at the station of a current dock
    /// objective of the running chapter. Reads stored state only; does not block.
    /// </summary>
    public void WarnPadMismatch(string? frontierId, string? hull)
    {
        if (EliteSpecifications.Ship(hull) is not { Pad: { } pad } ship
            || !Enum.TryParse<PadSize>(pad, ignoreCase: true, out var needed))
        {
            return;
        }

        if (Stories.Current(frontierId) is not { State: StoryState.Running, CurrentChapter: { } chapter }
            || book.Active(frontierId).FirstOrDefault(active => active.Adventure.Key == chapter) is not { } standing
            || standing is not { IsDone: false, CurrentTrigger: { Kind: TriggerKind.Dock, LargestPad: { } largest } trigger }
            || largest >= needed
            || !_padWarned.Add((standing.Adventure.Key, standing.CurrentStep, ship.Symbol)))
        {
            return;
        }

        Says?.Invoke(
            $"{trigger.Station ?? "That station"} has {largest.ToString().ToLowerInvariant()} pads at most, and your {ship.Name} needs a {needed.ToString().ToLowerInvariant()} one. "
            + $"Swap to a ship that fits, or say \"{Capabilities.Builtin.AdventureCapability.MarkDonePhrase}\" to move on.");
    }

    /// <summary>Raised with a line to say unprompted.</summary>
    public event Action<string>? Says;

    private static string AdventureClaim(string? frontierId, string key) => $"{frontierId ?? AdventureStore.NoCommander}\n{key}";

    /// <summary>
    /// Pauses a story whose chapter was abandoned or removed, starts the next chapter on the pool when one finishes,
    /// and archives a finished story's chapters on the pool. Returns the work it started, or null. Does not block.
    /// </summary>
    public Task<string?>? Tick(string? frontierId, DateTimeOffset now)
    {
        if (Switching)
        {
            return null;
        }

        return StoreFailures(frontierId) ?? (CurrentWritten(frontierId) is { } story ? TickWritten(frontierId, story, now) : null);
    }

    /// <summary>Hands each chapter the fold failed, and no ending is stored for, to the pool once; null when there is none.</summary>
    private Task<string?>? StoreFailures(string? frontierId)
    {
        var commander = frontierId ?? AdventureStore.NoCommander;
        var failing = book.Unstored(frontierId);
        List<string> keys = [];

        lock (_gate)
        {
            foreach (var standing in failing)
            {
                if (_failing.Add(AdventureClaim(frontierId, standing.Adventure.Key)))
                {
                    keys.Add(standing.Adventure.Key);
                }
            }
        }

        if (keys.Count == 0)
        {
            return null;
        }

        return Task.Run(() =>
        {
            foreach (var key in keys)
            {
                try
                {
                    if (book.StoreEnding(frontierId, key) is { } refusal)
                    {
                        logger.LogWarning("The ending of {Key} was not stored for {Commander}: {Refusal}", key, commander, refusal);
                    }
                }
                finally
                {
                    lock (_gate)
                    {
                        _failing.Remove(AdventureClaim(frontierId, key));
                    }
                }
            }

            return (string?)null;
        });
    }

    /// <summary>Counts the current story's play sessions and records the stretches the game runs without Odyssey.</summary>
    public void Observe(JournalEvent journalEvent, string? frontierId)
    {
        ArgumentNullException.ThrowIfNull(journalEvent);

        if (Switching)
        {
            return;
        }

        bool? odyssey = null;

        if (journalEvent.Kind == "LoadGame")
        {
            odyssey = SessionSummary.OdysseyOf(journalEvent);
            bool changed;

            lock (_gate)
            {
                changed = _odyssey != odyssey;
                _odyssey = odyssey;
            }

            if (changed)
            {
                OdysseyChanged?.Invoke();
            }
        }

        if (journalEvent.StartsSession
            && stories.Current(frontierId) is { } playing
            && journalEvent.Timestamp >= playing.PickedAt)
        {
            stories.Update(frontierId, playing.Id, story =>
            {
                if (story.LastSessionAt is { } last && journalEvent.Timestamp <= last)
                {
                    return story;
                }

                var counted = story with { Sessions = story.Sessions + 1, LastSessionAt = journalEvent.Timestamp };
                return odyssey is { } flag ? counted.Loaded(flag, journalEvent.Timestamp) : counted;
            });
        }
    }

    /// <summary>Switches the current story on or off. Returns a refusal or null.</summary>
    public string? SetOn(string? frontierId, bool on, DateTimeOffset now)
    {
        if (stories.Current(frontierId) is not { } current)
        {
            return "No story is running.";
        }

        stories.Update(frontierId, current.Id, story => on ? story.SwitchedOn(now) : story.SwitchedOff(now));
        logger.LogInformation("{Title} is switched {State}", current.Title, on ? "on" : "off");

        if (on)
        {
            Began?.Invoke();
        }

        return null;
    }

    /// <summary>Whether the current story is running and switched on.</summary>
    public bool IsRunning(string? frontierId) => stories.Current(frontierId) is { State: StoryState.Running, IsOff: false };

    private void Stop(string? frontierId, Story story, StoryState state, DateTimeOffset now)
    {
        if (story.CurrentChapter is { } key && book.Standing(frontierId, key) is { Adventure.IsActive: true, IsDone: false })
        {
            book.Abandon(frontierId, key, now);
        }

        stories.Save(frontierId, story with { State = state, StoppedAt = now, Waiting = false });
        logger.LogInformation("{Title} is {State}", story.Title, state);
        ArchiveChapters(frontierId);
    }

    /// <summary>
    /// Moves every story chapter in the adventure file to the archive except the last two of the current story and of each
    /// shelved one, and those with lines still to be said, with when each beat fired. Writes both files, so it never runs on the tick.
    /// </summary>
    public void ArchiveChapters(string? frontierId)
    {
        var commander = frontierId ?? AdventureStore.NoCommander;
        var kept = stories.For(frontierId)
            .Where(story => story.IsCurrentOrShelved)
            .SelectMany(story => story.Chapters.TakeLast(2)
                .Concat(story.Chapters.Where(chapter => book.Standing(frontierId, chapter)?.Unsaid() is { Count: > 0 })))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var moving = book.Store.For(frontierId).Where(adventure => adventure.StoryId is not null && !kept.Contains(adventure.Key)).ToList();

        foreach (var adventure in moving)
        {
            var run = stories.For(frontierId).FirstOrDefault(story =>
                string.Equals(story.Id, adventure.StoryId, StringComparison.OrdinalIgnoreCase)
                && story.Chapters.Contains(adventure.Key, StringComparer.OrdinalIgnoreCase));
            var standing = book.Standing(frontierId, adventure.Key);

            Archive.Append(new ArchivedChapter(commander, adventure.StoryId!, run?.PickedAt, adventure, standing?.Fired ?? [], standing?.FiredBy ?? []));
            book.Remove(frontierId, adventure.Key);
        }

        if (moving.Count > 0)
        {
            logger.LogInformation("Moved {Count} story chapters to the archive", moving.Count);
        }
    }

    /// <summary><see cref="ArchiveChapters(string?)"/> for every Commander with adventures on file.</summary>
    public void ArchiveChapters()
    {
        foreach (var commander in book.Store.Commanders)
        {
            ArchiveChapters(commander);
        }
    }

    /// <summary>The standing of a chapter of this run of the story, from the adventure file or the archive.</summary>
    private AdventureStanding? ChapterStanding(string? frontierId, Story story, string key) =>
        book.Standing(frontierId, key) ?? Archive.Find(frontierId, story, key)?.Standing;

    /// <summary>A key used by no adventure on file, no chapter of any run of the Commander's stories and no archived chapter of the story.</summary>
    private string UniqueKey(string? frontierId, Story story, string wanted)
    {
        var existing = book.Store.For(frontierId).Select(adventure => adventure.Key)
            .Concat(story.Chapters)
            .Concat(stories.For(frontierId).SelectMany(run => run.Chapters))
            .Concat(Archive.For(frontierId)
                .Where(chapter => string.Equals(chapter.StoryId, story.Id, StringComparison.OrdinalIgnoreCase))
                .Select(chapter => chapter.Adventure.Key))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        return AdventureKeys.Unique(wanted, "chapter", existing.Contains);
    }

    /// <summary>Whether <paramref name="set"/> holds this Commander, read under the gate.</summary>
    private bool Holds(HashSet<string> set, string? frontierId)
    {
        lock (_gate)
        {
            return set.Contains(frontierId ?? AdventureStore.NoCommander);
        }
    }

    /// <summary>This Commander's entry in <paramref name="map"/>, read under the gate; null for none.</summary>
    private T? Held<T>(Dictionary<string, T> map, string? frontierId)
        where T : class
    {
        lock (_gate)
        {
            return map.GetValueOrDefault(frontierId ?? AdventureStore.NoCommander);
        }
    }
}
