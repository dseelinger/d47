using D47.Core.Adventures;
using D47.Core.Audio;
using D47.Core.Interface;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Messages;
using D47.Core.Persona;
using Microsoft.Extensions.Logging;

namespace D47.Core.Stories;

/// <summary>How a story's chapters are played: in order from its file, with no language model.</summary>
public sealed partial class StoryDirector
{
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

    /// <summary>Why the running story's next chapter did not start, or null; <see cref="WriteNextAsync"/> tries it again.</summary>
    public string? NotStarted(string? frontierId) => Held(_notStarted, frontierId);

    /// <summary>The current story when it is a written one.</summary>
    private Story? CurrentWritten(string? frontierId) => stories.Current(frontierId) is { IsWritten: true } story ? story : null;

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
            Unfinished = written.Unfinished,
            PickedAt = now,
        });
        logger.LogInformation("Picked the story {Title}", card.Title);
        Began?.Invoke();

        return await StartWrittenAsync(frontierId, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// <see cref="Tick"/> for a written story: fires an objective that what is already there does, starts the next chapter once the one before it is done, and pauses the story when
    /// its chapter was abandoned or removed. Once the last chapter is done, an unfinished story waits for more, and any other is
    /// finished when every line is said.
    /// </summary>
    private Task<string?>? TickWritten(string? frontierId, Story story, DateTimeOffset now)
    {
        var standing = story.CurrentChapter is { } key ? book.Standing(frontierId, key) : null;

        if (story.State == StoryState.Paused)
        {
            if (standing is { Adventure.IsActive: true })
            {
                stories.Save(frontierId, story.Resumed());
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
            stories.Save(frontierId, story.Paused());
            return null;
        }

        if (standing is not null)
        {
            RenewClosingLines(frontierId, story, standing.Adventure);
        }

        if (story.IsWithoutOdyssey)
        {
            return null;
        }

        if (standing is { IsDone: false })
        {
            return MeetState(frontierId, standing, now);
        }

        if (story.Chapters.Count < ChaptersOf(story))
        {
            if (story.Waiting)
            {
                SetWaiting(frontierId, story, waiting: false);
            }

            if (story.IsOff)
            {
                return null;
            }

            // A file that has landed since is the one refusal tried again unasked.
            return WriteFailed(frontierId) && (NotStarted(frontierId) != NoStoryFile || catalog().Written(story.Id) is null)
                ? null
                : Task.Run(() => StartWrittenAsync(frontierId, CancellationToken.None));
        }

        if (IsUnfinished(story))
        {
            if (story is not { Waiting: true, Unfinished: true } || story.ChapterCount != ChaptersOf(story))
            {
                SetWaiting(frontierId, story, waiting: true);
            }

            return null;
        }

        if (story.Chapters.Any(chapter => book.Standing(frontierId, chapter)?.Unsaid() is { Count: > 0 }))
        {
            return null;
        }

        stories.Save(frontierId, story with { State = StoryState.Finished, StoppedAt = now, Unfinished = false, Waiting = false });
        logger.LogInformation("{Title} is finished", story.Title);

        return Task.Run(() =>
        {
            ArchiveChapters(frontierId);
            return (string?)null;
        });
    }

    /// <summary>
    /// Gives <paramref name="current"/>, when it began as its story's last chapter, the closing lines its file has now: the
    /// story's <c>ends</c> or <c>unfinished</c> lines leave it when chapters are published after it.
    /// </summary>
    private void RenewClosingLines(string? frontierId, Story story, Adventure current)
    {
        if (story.Chapters.Count == story.ChapterCount
            && catalog().Written(story.Id)?.Chapters.ElementAtOrDefault(story.Chapters.Count - 1) is { } chapter
            && string.Equals(chapter.Title, current.Name, StringComparison.Ordinal)
            && chapter.Objectives.Select(objective => objective.Title).SequenceEqual(current.Beats.Select(beat => beat.Title), StringComparer.Ordinal))
        {
            book.ReplaceClosingLines(frontierId, current.Key, chapter.ClosingLines);
        }
    }

    /// <summary>Records whether the story waits for its next chapter to be published, with what its file says of it.</summary>
    private void SetWaiting(string? frontierId, Story story, bool waiting)
    {
        var count = ChaptersOf(story);
        var unfinished = IsUnfinished(story);

        stories.Update(frontierId, story.Id, saved => saved.PickedAt == story.PickedAt && saved.State == StoryState.Running && saved.Chapters.Count == story.Chapters.Count
            ? saved with { Waiting = waiting, Unfinished = unfinished, ChapterCount = count }
            : saved);
        logger.LogInformation(waiting ? "{Title} waits for its next chapter to be published" : "{Title} has its next chapter", story.Title);
    }

    /// <summary>Whether a written story is unfinished: what its file says, or what the file said last when it is gone.</summary>
    private bool IsUnfinished(Story story) => catalog().Written(story.Id)?.Unfinished ?? story.Unfinished;

    /// <summary>How many chapters a written story has: its file's, or <see cref="Story.ChapterCount"/> when the file is gone.</summary>
    private int ChaptersOf(Story story) => catalog().Written(story.Id)?.Chapters.Count ?? story.ChapterCount;

    /// <summary>
    /// Starts chapter <paramref name="chapter"/>, counted from 0, of the current story at once: the chapters from it on are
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

        var heard = kept
            .Select(key => ChapterStanding(frontierId, story, key))
            .OfType<AdventureStanding>()
            .SelectMany(standing => Enumerable.Range(-1, standing.Fired.Count + 1).SelectMany(beat => HeardLines(standing.Adventure, beat)))
            .Select(line => line.Line.Speaker)
            .ToHashSet(StringComparer.Ordinal);

        var dropped = story with { Chapters = kept, Waiting = false, Introduced = [.. story.Introduced.Where(heard.Contains)] };
        stories.Save(frontierId, story.State == StoryState.Paused ? dropped.Resumed() : dropped);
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
            ? saved with { Chapters = [.. saved.Chapters, key], ChapterCount = written.Chapters.Count, Unfinished = written.Unfinished, Waiting = false }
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
    /// decided now; null for a chapter that is not of a written story.
    /// </summary>
    public StoryLineVoice? LineVoice(string? frontierId, Adventure chapter, int beat, int line)
    {
        ArgumentNullException.ThrowIfNull(chapter);

        return chapter.Scripted ? WrittenVoice(frontierId, chapter, beat, line) : null;
    }

    /// <summary><paramref name="line"/> with the name of the Commander <paramref name="frontierId"/> in it; null without a placeholder or a known name.</summary>
    private string? WithName(string? frontierId, WrittenLine? line) =>
        line?.WithName is { } named
        && Game()?.Identity is { Name: var name } identity
        && !string.IsNullOrWhiteSpace(name)
        && (frontierId is null || string.Equals(identity.FrontierId, frontierId, StringComparison.Ordinal))
            ? CommanderPlaceholders.Shown(named, name)
            : null;

    private StoryLineVoice WrittenVoice(string? frontierId, Adventure chapter, int beat, int line)
    {
        var story = chapter.StoryId ?? string.Empty;
        var written = catalog().Written(story);
        var at = stories.For(frontierId)
            .Where(run => string.Equals(run.Id, story, StringComparison.OrdinalIgnoreCase))
            .Select(run => IndexOf(run.Chapters, chapter.Key))
            .FirstOrDefault(index => index >= 0, 0);
        var source = chapter.LinesAt(beat).ElementAtOrDefault(line) is { } told ? written?.LineOf(at, beat, line, told) : null;

        return SpeakerOf(chapter, written, at, beat, line, source) with { Shown = WithName(frontierId, source) };
    }

    private StoryLineVoice SpeakerOf(Adventure chapter, WrittenStory? written, int at, int beat, int line, WrittenLine? source)
    {
        var story = chapter.StoryId ?? string.Empty;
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

        if (string.Equals(speaker, WrittenStory.CommanderSpeaker, StringComparison.Ordinal))
        {
            return new StoryLineVoice(VoiceRole.Crew, WrittenStory.CommanderName) { IsCommander = true, Recording = recording, Picture = picture };
        }

        if (written?.Member(speaker) is not { } member)
        {
            return new StoryLineVoice(VoiceRole.Narrator, MessageStore.Narrator) { Recording = recording, Picture = picture };
        }

        return new StoryLineVoice(VoiceRole.Crew, member.Name, StorySpeakerShown.Of(written.Id, member))
        {
            Who = member.Who,
            Recording = written.AboardAt(at, beat, line).Contains(member.Id) ? recording : recording with { Link = member.Link },
            Picture = picture,
        };
    }

    /// <summary>
    /// The lines the Commander has heard of the last objective reached in the current story that has any, each with who
    /// speaks it, or of its newest chapter opening while no objective has been reached. Empty with no current story.
    /// </summary>
    public IReadOnlyList<(AdventureLine Line, StoryLineVoice Voice)> LastHeard(string? frontierId)
    {
        if (CurrentWritten(frontierId) is not { } story)
        {
            return [];
        }

        var chapters = story.Chapters.Select(key => ChapterStanding(frontierId, story, key)).OfType<AdventureStanding>().Reverse().ToList();

        IReadOnlyList<(AdventureLine Line, StoryLineVoice Voice)> HeardAt(AdventureStanding chapter, int beat) =>
            [.. HeardLines(chapter.Adventure, beat).Select(heard => (heard.Line, WrittenVoice(frontierId, chapter.Adventure, beat, heard.Index)))];

        return chapters
            .SelectMany(chapter => Enumerable.Range(0, chapter.Fired.Count).Reverse().Select(beat => HeardAt(chapter, beat)))
            .Concat(chapters.Select(chapter => HeardAt(chapter, -1)))
            .FirstOrDefault(lines => lines.Count > 0) ?? [];
    }

    /// <summary>The lines of beat <paramref name="beat"/> of <paramref name="chapter"/> that the Commander has heard, -1 for its opening.</summary>
    private static IEnumerable<(AdventureLine Line, int Index)> HeardLines(Adventure chapter, int beat) =>
        chapter.LinesAt(beat)
            .Select((line, index) => (line, index))
            .Where(at => !new AdventureSaid(beat, at.index).IsAfter(chapter.Said));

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

    /// <summary>The speaker <paramref name="castId"/> of a written story as the panel shows them, or null.</summary>
    private static StorySpeakerShown? Shown(WrittenStory written, string castId) => castId switch
    {
        WrittenStory.CoreSpeaker when written.Core is { } core =>
            new StorySpeakerShown(castId, PersonaCatalog.Resolve(core).Name, SpeakerPictures.Core(core)) { Primary = true },
        WrittenStory.CommanderSpeaker => new StorySpeakerShown(castId, WrittenStory.CommanderName, SpeakerPictures.StoryCommander) { Primary = true },
        _ => written.Member(castId) is { } member ? StorySpeakerShown.Of(written.Id, member) : null,
    };

    /// <summary>The cast member, of any story on this PC, whose <see cref="Configuration.D47Settings.StoryVoices"/> key is <paramref name="key"/>, or null.</summary>
    public StoryCastMember? CastMember(string key)
    {
        foreach (var written in catalog().AllWritten)
        {
            foreach (var member in written.Cast)
            {
                if (string.Equals(StorySpeakerShown.Of(written.Id, member).Picture, key, StringComparison.Ordinal))
                {
                    return Member(written, member);
                }
            }
        }

        return null;
    }

    /// <summary>The current written story and its file, or null.</summary>
    private (Story Story, WrittenStory Written)? WrittenUnderWay(string? frontierId) =>
        CurrentWritten(frontierId) is { } story && catalog().Written(story.Id) is { } written ? (story, written) : null;

    private static IEnumerable<WrittenMember> IntroducedMembers(Story story, WrittenStory written) =>
        story.Introduced.Select(written.Member).OfType<WrittenMember>();

    /// <summary>The current story's cast, in the order introduced.</summary>
    public IReadOnlyList<StoryCastMember> IntroducedCast(string? frontierId) =>
        WrittenUnderWay(frontierId) is var (story, written)
            ? [.. IntroducedMembers(story, written).Select(member => Member(written, member))]
            : [];

    /// <summary>The current story's introduced cast as a voice is paired with it, or null when there is none. A member not introduced is not sent to a model.</summary>
    public CastToPair? CurrentCastToPair(string? frontierId) =>
        WrittenUnderWay(frontierId) is var (story, written)
            ? new CastToPair(written.Id, written.Title, [.. IntroducedMembers(story, written)])
            : null;

    /// <summary>Whether the cast of any story on this PC speaks through <paramref name="providerId"/>.</summary>
    public bool CastUses(string providerId)
    {
        var choices = Choices();
        var ship = Ship();

        return catalog().AllWritten.Any(written => written.Cast.Any(member => string.Equals(
            StoryVoices.Voice(StorySpeakerShown.Of(written.Id, member), member.Link, choices, ship).ProviderId, providerId, StringComparison.OrdinalIgnoreCase)));
    }

    /// <summary>
    /// The voice the current story's member <paramref name="castId"/> answers the Commander in, through their link unless they are
    /// aboard; null for any other speaker, whose lines are recordings.
    /// </summary>
    public StoryLineVoice? ReplyVoice(string? frontierId, string? castId)
    {
        if (WrittenUnderWay(frontierId) is not var (story, written) || written.Member(castId) is not { } member)
        {
            return null;
        }

        var link = IsAboardNow(frontierId, story, member.Id) ? null : member.Link;
        var shown = StorySpeakerShown.Of(written.Id, member);

        return new StoryLineVoice(VoiceRole.Crew, member.Name, shown, StoryVoices.Voice(shown, link, Choices(), Ship())) { Who = member.Who };
    }

    /// <summary>
    /// The current story's cast member <paramref name="castId"/>, for the Commander to answer; null when there is none, or the
    /// member has not been introduced, or the story is not running, is switched off or is without Odyssey.
    /// </summary>
    public AdventureSpeaker? Answering(string? frontierId, string castId) =>
        WrittenUnderWay(frontierId) is var (story, written)
        && story is { State: StoryState.Running, IsOff: false }
        && !WithoutOdyssey(frontierId)
        && IntroducedMembers(story, written).FirstOrDefault(member => string.Equals(member.Id, castId, StringComparison.Ordinal)) is { } member
            ? new AdventureSpeaker(member.Id, member.Name, member.Who)
            {
                Role = member.Role,
                Notes = CastNotes(frontierId, written.Id, member.Id),
            }
            : null;

    /// <summary>
    /// What the Commander has heard and done in each chapter of the current story that the member <paramref name="castId"/>
    /// has spoken in or been aboard for: every line said, as "Name: text", and every objective completed. Null when no story
    /// is current.
    /// </summary>
    public IReadOnlyList<string>? KnownTo(string? frontierId, string castId)
    {
        if (WrittenUnderWay(frontierId) is not var (story, written))
        {
            return null;
        }

        var known = new List<string>();

        foreach (var (key, index) in story.Chapters.Select((key, index) => (key, index)))
        {
            if (ChapterStanding(frontierId, story, key) is not { } chapter || !WasIn(written, index, chapter, castId))
            {
                continue;
            }

            for (var beat = -1; beat < chapter.Fired.Count; beat++)
            {
                if (beat >= 0)
                {
                    known.Add($"Objective completed by the Commander: {chapter.Adventure.Beats[beat].Title}");
                }

                known.AddRange(HeardLines(chapter.Adventure, beat)
                    .Select(heard => $"{(heard.Line.Speaker is { } speaker ? Shown(written, speaker)?.Name : null) ?? Audio.VoiceRoles.Called(Audio.VoiceRole.Narrator)}: {heard.Line.Text.Trim()}"));
            }
        }

        return known;
    }

    /// <summary>Whether a line by <paramref name="castId"/> has been heard in <paramref name="chapter"/>, or they have been aboard at a point it has reached.</summary>
    private static bool WasIn(WrittenStory written, int index, AdventureStanding chapter, string castId)
    {
        var fired = chapter.Fired.Count;
        var opening = HeardLines(chapter.Adventure, -1).Count();

        return Enumerable.Range(-1, fired + 1).Any(beat => HeardLines(chapter.Adventure, beat).Any(heard => string.Equals(heard.Line.Speaker, castId, StringComparison.Ordinal)))
            || Enumerable.Range(0, opening + 1).Any(line => written.AboardAt(index, -1, line).Contains(castId))
            || Enumerable.Range(0, fired).Any(beat => written.AboardAt(index, beat, 0).Contains(castId));
    }

    /// <summary>Whether the current story's member <paramref name="castId"/> is aboard the ship the Commander flies.</summary>
    public bool CastInCockpit(string? frontierId, string castId) =>
        CurrentWritten(frontierId) is { } current && IsAboardNow(frontierId, current, castId);

    /// <summary>Whether <paramref name="castId"/> is aboard at the point the current chapter of <paramref name="story"/> has reached.</summary>
    private bool IsAboardNow(string? frontierId, Story story, string castId) =>
        catalog().Written(story.Id) is { } written
        && story.CurrentChapter is { } key
        && ChapterStanding(frontierId, story, key) is { } chapter
        && written.AboardAt(story.Chapters.Count - 1, chapter.Fired.Count - 1, HeardLines(chapter.Adventure, -1).Count()).Contains(castId);

    /// <summary>
    /// Every line the Commander has heard of the current story, in order: one entry per chapter opening and objective,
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
                var lines = HeardLines(chapter.Adventure, beat)
                    .Select(heard => new RecapLine(written is null || heard.Line.Speaker is null ? null : Shown(written, heard.Line.Speaker)?.Name, heard.Line.Text.Trim()))
                    .ToList();

                if (beat >= 0 || lines.Count > 0)
                {
                    played.Add(new RecapObjective(beat < 0 ? $"Chapter {number}, {chapter.Adventure.Name}" : chapter.Adventure.Beats[beat].Title, lines));
                }
            }
        }

        return played;
    }
}
