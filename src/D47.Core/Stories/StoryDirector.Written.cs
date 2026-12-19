using D47.Core.Adventures;
using D47.Core.Audio;
using D47.Core.Interface;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Messages;
using D47.Core.Persona;
using Microsoft.Extensions.Logging;

namespace D47.Core.Stories;

/// <summary>A written story: its chapters are played in order from its file, with no language model and no change to the Commander's Backstory.</summary>
public sealed partial class StoryDirector
{
    /// <summary>The refusal of every request to change an objective of a written story.</summary>
    public const string FixedObjectives = "This story's objectives are fixed. Say mark this objective done to move on.";

    /// <summary>Why a chapter cannot start while its story's files are missing.</summary>
    public const string NoStoryFile = "This story's files are not on this PC. d47 downloads them when the story's page opens.";

    /// <summary>Why a chapter that docks at the nearest station cannot start with no galaxy search.</summary>
    public const string NoStationSearch = "This chapter needs galaxy search to find a station. Turn it on, then try again.";

    /// <summary>Why a chapter that docks at the nearest station cannot start before the Commander's system is known.</summary>
    public const string NowhereKnown = "This chapter needs to find a station near you, and the journal has not said which system you are in. Start Elite, then try again.";

    /// <summary>How far from the Commander a chapter's station is searched for, in light years.</summary>
    private const double StationReach = 500;

    /// <summary>Whether the Commander has visited a system, for a permit its entry proves.</summary>
    public Func<long, bool> Visited { get; set; } = _ => false;

    /// <summary>Why each Commander's next chapter did not start.</summary>
    private readonly Dictionary<string, string> _notStarted = new(StringComparer.Ordinal);

    /// <summary>Why the running written story's next chapter did not start, or null; <see cref="WriteNextAsync"/> tries it again.</summary>
    public string? NotStarted(string? frontierId) => Held(_notStarted, frontierId);

    /// <summary>The current story when it is a written one.</summary>
    private Story? CurrentWritten(string? frontierId) => stories.Current(frontierId) is { IsWritten: true } story ? story : null;

    /// <summary>Whether the current story is a written one, whose objectives cannot be changed and whose chapters are not written again.</summary>
    public bool IsWrittenStory(string? frontierId) => CurrentWritten(frontierId) is not null;

    private async Task<string?> PickWrittenAsync(string? frontierId, StoryCard card, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (catalog().Written(card.Id) is not { } written)
        {
            return NoStoryFile;
        }

        stories.Save(frontierId, new Story
        {
            Id = card.Id,
            Title = card.Title,
            PublicLayer = $"{card.Title}\n{card.Genre}\n{card.Tagline}\n\n{card.Blurb}",
            Format = card.Format,
            ChapterCount = written.Chapters.Count,
            PickedAt = now,
        });
        logger.LogInformation("Picked the story {Title}", card.Title);
        Began?.Invoke();

        return await StartWrittenAsync(frontierId, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// <see cref="Tick"/> for a written story: starts the next chapter once the one before it is done, finishes the story once
    /// its last chapter is done and every line is said, and pauses it when its chapter was abandoned or removed.
    /// </summary>
    private Task<string?>? TickWritten(string? frontierId, Story story, DateTimeOffset now)
    {
        var standing = story.CurrentChapter is { } key ? book.Standing(frontierId, key) : null;

        if (story.State == StoryState.Paused)
        {
            if (standing is { Adventure.IsActive: true })
            {
                stories.Save(frontierId, story.Resumed(now));
                Began?.Invoke();
            }

            return null;
        }

        if (IsWriting(frontierId))
        {
            return null;
        }

        if (story.CurrentChapter is not null && standing is null or { Adventure.IsAbandoned: true })
        {
            stories.Save(frontierId, story.Paused(now));
            return null;
        }

        if (story.IsWithoutOdyssey || standing is { IsDone: false })
        {
            return null;
        }

        if (story.Chapters.Count < ChaptersOf(story))
        {
            // A file that has landed since is the one refusal tried again unasked.
            return WriteFailed(frontierId) && (NotStarted(frontierId) != NoStoryFile || catalog().Written(story.Id) is null)
                ? null
                : Task.Run(() => StartWrittenAsync(frontierId, CancellationToken.None));
        }

        if (story.Chapters.Any(chapter => book.Standing(frontierId, chapter)?.Unsaid() is { Count: > 0 }))
        {
            return null;
        }

        stories.Save(frontierId, story with { State = StoryState.Finished, StoppedAt = now });
        logger.LogInformation("{Title} is finished", story.Title);

        return Task.Run(() =>
        {
            ArchiveChapters(frontierId);
            return (string?)null;
        });
    }

    /// <summary>How many chapters a written story has: its file's, or the count its current chapter began with when the file is gone.</summary>
    private int ChaptersOf(Story story) => catalog().Written(story.Id)?.Chapters.Count ?? story.ChapterCount;

    /// <summary>
    /// Starts chapter <paramref name="chapter"/>, counted from 0, of the current written story at once: the chapters from it on are
    /// dropped, and one before the story's last stand in as skipped. Writes files, so it never runs on the tick. Returns a refusal or null.
    /// </summary>
    public async Task<string?> JumpToChapterAsync(string? frontierId, int chapter, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (CurrentWritten(frontierId) is not { } story)
        {
            return "No story is running.";
        }

        if (story.IsOff)
        {
            return "The story is switched off.";
        }

        if (chapter < 0 || chapter >= ChaptersOf(story))
        {
            return "The story has no such chapter.";
        }

        return await StartWrittenAsync(frontierId, cancellationToken, () => DropChaptersFrom(frontierId, chapter, now)).ConfigureAwait(false);
    }

    /// <summary>Removes the adventures of the chapters from <paramref name="chapter"/> on and sets the story's chapters to the ones before it, then resumes it.</summary>
    private string? DropChaptersFrom(string? frontierId, int chapter, DateTimeOffset now)
    {
        if (CurrentWritten(frontierId) is not { } story)
        {
            return "No story is running.";
        }

        foreach (var key in story.Chapters.Skip(chapter))
        {
            book.Remove(frontierId, key);
        }

        var kept = story.Chapters.Take(chapter).ToList();

        for (var at = 0; at < kept.Count; at++)
        {
            if (book.Standing(frontierId, kept[at]) is { IsDone: false })
            {
                book.Remove(frontierId, kept[at]);
                kept[at] = UniqueKey(frontierId, story with { Chapters = kept }, $"skipped {(at + 1).ToString(System.Globalization.CultureInfo.InvariantCulture)}");
            }
        }

        while (kept.Count < chapter)
        {
            kept.Add(UniqueKey(frontierId, story with { Chapters = kept }, $"skipped {(kept.Count + 1).ToString(System.Globalization.CultureInfo.InvariantCulture)}"));
        }

        var dropped = story with { Chapters = kept };
        stories.Save(frontierId, story.State == StoryState.Paused ? dropped.Resumed(now) : dropped);
        Began?.Invoke();
        return null;
    }

    /// <summary>
    /// Starts the running written story's next chapter, after <paramref name="prepare"/> has changed the story while the chapter is
    /// claimed. Returns why it did not start, which <see cref="NotStarted"/> keeps, or null.
    /// </summary>
    private async Task<string?> StartWrittenAsync(string? frontierId, CancellationToken cancellationToken, Func<string?>? prepare = null)
    {
        var commander = frontierId ?? AdventureStore.NoCommander;

        if (WithoutOdyssey(frontierId))
        {
            return NeedsOdyssey;
        }

        lock (_gate)
        {
            if (_switching)
            {
                return Swapping;
            }

            if (!_writing.Add(commander))
            {
                return "A chapter is already being started.";
            }

            _failed.Remove(commander);
            _notStarted.Remove(commander);
        }

        WritingChanged?.Invoke();
        string? refusal = null;

        try
        {
            refusal = prepare?.Invoke() ?? await BeginWrittenAsync(frontierId, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Starting a chapter failed");
            refusal = "The chapter could not be started.";
        }
        finally
        {
            lock (_gate)
            {
                _writing.Remove(commander);

                if (refusal is not null)
                {
                    _failed.Add(commander);
                    _notStarted[commander] = refusal;
                }
            }

            if (refusal is not null)
            {
                logger.LogWarning("A story chapter did not start: {Refusal}", refusal);
            }

            WritingChanged?.Invoke();
        }

        return refusal;
    }

    private async Task<string?> BeginWrittenAsync(string? frontierId, CancellationToken cancellationToken)
    {
        if (CurrentWritten(frontierId) is not { State: StoryState.Running } story)
        {
            return "No story is running.";
        }

        if (story.CurrentChapter is { } last && book.Standing(frontierId, last) is { IsDone: false })
        {
            return "The chapter under way is not done.";
        }

        if (catalog().Written(story.Id) is not { } written)
        {
            return NoStoryFile;
        }

        if (written.Chapters.ElementAtOrDefault(story.Chapters.Count) is not { } chapter)
        {
            return null;
        }

        AdventureTrigger? station = null;

        if (chapter.FindsStation)
        {
            (station, var refusal) = await FindStationAsync(cancellationToken).ConfigureAwait(false);

            if (station is null)
            {
                return refusal;
            }
        }

        if (stories.Current(frontierId) is not { State: StoryState.Running } still || still.PickedAt != story.PickedAt || still.Chapters.Count != story.Chapters.Count)
        {
            return "The story changed while its chapter was being started.";
        }

        var now = Clock();
        var key = UniqueKey(frontierId, still, chapter.Title);

        if ((book.Write(frontierId, chapter.ToAdventure(still.Id, key, now, station)) ?? book.Begin(frontierId, key, now)) is { } unsaved)
        {
            book.Remove(frontierId, key);
            return unsaved;
        }

        stories.Update(frontierId, still.Id, saved => saved.PickedAt == still.PickedAt && saved.IsCurrent
            ? saved with { Chapters = [.. saved.Chapters, key], ChapterCount = written.Chapters.Count }
            : saved);
        logger.LogInformation("{Title}: chapter {Number}, {Name}, begins", still.Title, still.Chapters.Count + 1, chapter.Title);
        ArchiveChapters(frontierId);
        return null;
    }

    /// <summary>The nearest open station the ship flown can dock at, or why there is none.</summary>
    private async Task<(AdventureTrigger? Station, string? Refusal)> FindStationAsync(CancellationToken cancellationToken)
    {
        if (Galaxy?.Invoke() is not { } galaxy)
        {
            return (null, NoStationSearch);
        }

        var game = Game();

        if (game?.Location.StarSystem is not { Length: > 0 } system)
        {
            return (null, NowhereKnown);
        }

        var resolver = new AdventureResolver(galaxy, game.Standings) { Time = Time };
        var pad = Enum.TryParse<PadSize>(EliteSpecifications.Ship(game.Ship.Type)?.Pad, ignoreCase: true, out var size) ? size : (PadSize?)null;
        var found = await resolver.OpenDockNearAsync(
            system,
            StationReach,
            pad,
            (name, address) => PermitSystemTable.ClosedTo(name, game.Ranks, () => address is { } id && Visited(id)),
            cancellationToken).ConfigureAwait(false);

        return found is not null ? (found, null)
            : resolver.Outage is { } outage ? (null, $"The search for a station near {system} failed: {outage.Trim().TrimEnd('.')}.")
            : (null, $"No open station within {StationReach:0} light years of {system} takes the ship you are in.");
    }

    /// <summary>
    /// Who speaks line <paramref name="line"/> of beat <paramref name="beat"/> of <paramref name="chapter"/>, -1 for its opening,
    /// decided now; null when its story is not current.
    /// </summary>
    public StoryLineVoice? LineVoice(string? frontierId, Adventure chapter, int beat, int line)
    {
        ArgumentNullException.ThrowIfNull(chapter);

        return chapter.Scripted
            ? WrittenVoice(frontierId, chapter, beat, line)
            : LineVoice(frontierId, chapter.SpeakerOf(beat, line), beat);
    }

    private StoryLineVoice WrittenVoice(string? frontierId, Adventure chapter, int beat, int line)
    {
        var story = chapter.StoryId ?? string.Empty;
        var written = catalog().Written(story);
        var at = stories.For(frontierId)
            .Where(run => string.Equals(run.Id, story, StringComparison.OrdinalIgnoreCase))
            .Select(run => IndexOf(run.Chapters, chapter.Key))
            .FirstOrDefault(index => index >= 0, 0);
        var source = chapter.LinesAt(beat).ElementAtOrDefault(line) is { } told ? written?.LineOf(at, beat, line, told) : null;
        var speaker = chapter.SpeakerOf(beat, line);
        var recording = new StoryRecording(story, source?.Id ?? string.Empty);
        var picture = source?.Picture is { } own ? StoryMedia.PictureName(story, own) : null;

        if (written?.Core is { } core && string.Equals(speaker, WrittenStory.CoreSpeaker, StringComparison.Ordinal))
        {
            var aboard = string.Equals(Aboard()?.Id, core, StringComparison.OrdinalIgnoreCase);

            return new StoryLineVoice(aboard ? VoiceRole.ShipAi : VoiceRole.Crew, core)
            {
                Core = PersonaCatalog.Resolve(core),
                Recording = recording,
                Picture = picture,
            };
        }

        if (written?.Member(speaker) is not { } member)
        {
            return new StoryLineVoice(VoiceRole.Narrator, MessageStore.Narrator) { Recording = recording, Picture = picture };
        }

        return new StoryLineVoice(VoiceRole.Crew, member.Name, AsSpeaker(member).Shown(written.Id, null))
        {
            Who = member.Who,
            Recording = written.AboardAt(at, beat, line).Contains(member.Id) ? recording : recording with { Link = member.Link },
            Picture = picture,
        };
    }

    /// <summary>
    /// The lines the Commander has heard of the last objective reached in the current written story that has any, each with who
    /// speaks it, or of its newest chapter opening while no objective has been reached. Empty for any other story.
    /// </summary>
    public IReadOnlyList<(AdventureLine Line, StoryLineVoice Voice)> LastHeard(string? frontierId)
    {
        if (CurrentWritten(frontierId) is not { } story)
        {
            return [];
        }

        var chapters = story.Chapters.Select(key => ChapterStanding(frontierId, story, key)).OfType<AdventureStanding>().Reverse().ToList();

        IReadOnlyList<(AdventureLine Line, StoryLineVoice Voice)> HeardAt(AdventureStanding chapter, int beat) =>
        [
            .. chapter.Adventure.LinesAt(beat)
                .Select((line, index) => (line, index))
                .Where(at => !new AdventureSaid(beat, at.index).IsAfter(chapter.Adventure.Said))
                .Select(at => (at.line, WrittenVoice(frontierId, chapter.Adventure, beat, at.index))),
        ];

        return chapters
            .SelectMany(chapter => Enumerable.Range(0, chapter.Fired.Count).Reverse().Select(beat => HeardAt(chapter, beat)))
            .Concat(chapters.Select(chapter => HeardAt(chapter, -1)))
            .FirstOrDefault(lines => lines.Count > 0) ?? [];
    }

    private static int IndexOf(IReadOnlyList<string> keys, string key)
    {
        for (var index = 0; index < keys.Count; index++)
        {
            if (string.Equals(keys[index], key, StringComparison.OrdinalIgnoreCase))
            {
                return index;
            }
        }

        return -1;
    }

    /// <summary>A written story's cast member as the voices read one: not pinned, so it speaks through the ship's provider.</summary>
    private static StorySpeaker AsSpeaker(WrittenMember member) => new()
    {
        Id = member.Id,
        Name = member.Name,
        Who = member.Who,
        Role = member.Role,
        Provider = string.Empty,
        Link = member.Link,
    };

    /// <summary>The speaker <paramref name="castId"/> of a written story as the panel shows them, or null.</summary>
    private static StorySpeakerShown? Shown(WrittenStory written, string castId) =>
        castId == WrittenStory.CoreSpeaker && written.Core is { } core
            ? new StorySpeakerShown(castId, PersonaCatalog.Resolve(core).Name, string.Empty, string.Empty, SpeakerPictures.Core(core)) { Primary = true }
            : written.Member(castId) is { } member ? AsSpeaker(member).Shown(written.Id, null) : null;

    /// <summary>The written stories' cast member whose <see cref="Configuration.D47Settings.StoryVoices"/> key is <paramref name="key"/>, or null.</summary>
    private StoryCastMember? WrittenCastMember(string key)
    {
        foreach (var written in catalog().AllWritten)
        {
            foreach (var member in written.Cast.Select(AsSpeaker))
            {
                if (string.Equals(member.Shown(written.Id, null).Picture, key, StringComparison.Ordinal))
                {
                    return Member(written.Title, written.Id, member, null);
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Every line the Commander has heard of the current written story, in order: one entry per chapter opening and objective,
    /// each line with its speaker's name, null for the narrator. Empty for any other story.
    /// </summary>
    public IReadOnlyList<RecapObjective> Played(string? frontierId)
    {
        if (CurrentWritten(frontierId) is not { } story)
        {
            return [];
        }

        var written = catalog().Written(story.Id);
        var played = new List<RecapObjective>();

        foreach (var (key, number) in story.Chapters.Select((key, index) => (key, index + 1)))
        {
            if (ChapterStanding(frontierId, story, key) is not { } chapter)
            {
                continue;
            }

            for (var beat = -1; beat < chapter.Fired.Count; beat++)
            {
                var at = beat;
                var lines = chapter.Adventure.LinesAt(beat)
                    .Where((_, line) => !new AdventureSaid(at, line).IsAfter(chapter.Adventure.Said))
                    .Select(line => new RecapLine(written is null || line.Speaker is null ? null : Shown(written, line.Speaker)?.Name, line.Text.Trim()))
                    .ToList();

                if (beat >= 0 || lines.Count > 0)
                {
                    played.Add(new RecapObjective(beat < 0 ? $"Chapter {number}, {chapter.Adventure.Name}" : chapter.Adventure.Beats[beat].Title, lines));
                }
            }
        }

        return played;
    }

    private RecapFacts WrittenRecap(string? frontierId, Story story)
    {
        var current = story.CurrentChapter is { } at ? book.Standing(frontierId, at) : null;

        return new RecapFacts
        {
            Title = story.Title,
            Fired = Played(frontierId),
            HandOff = current is { Adventure.IsAbandoned: false, CurrentTrigger: { } trigger } ? StoryRecap.HandOff(trigger, current.Counted) : null,
            Paused = story.State == StoryState.Paused,
        };
    }
}
