using D47.Core.Audio;
using D47.Core.Callouts;
using D47.Core.Configuration;
using D47.Core.Journal;
using D47.Core.Messages;
using D47.Core.Persona;
using D47.Core.Stories;
using Microsoft.Extensions.Logging;

namespace D47.App.Voice;

/// <summary>Says a story's openings, narrated beacon scan and ending, and the answer to the ending.</summary>
public sealed class StoryNarration
{
    private readonly Announcer _announcer;
    private readonly LineWriter _writer;
    private readonly StoryRecords _records;
    private readonly VoicePairer _pairing;
    private readonly StoryDirector _stories;
    private readonly MessageStore _messages;
    private readonly PersonaHost _personas;
    private readonly GameStateStore _gameState;
    private readonly SettingsService _settings;
    private readonly D47.Core.Interface.SpeakerPictures _pictures;
    private readonly ILogger _logger;

    private int _endingBusy;
    private int _narratingScans;
    private int _sayingOpenings;
    private int _recapBusy;

    internal StoryNarration(
        Announcer announcer,
        LineWriter writer,
        StoryRecords records,
        VoicePairer pairing,
        StoryDirector stories,
        MessageStore messages,
        PersonaHost personas,
        GameStateStore gameState,
        SettingsService settings,
        D47.Core.Interface.SpeakerPictures pictures,
        ILogger logger)
    {
        _announcer = announcer;
        _writer = writer;
        _records = records;
        _pairing = pairing;
        _stories = stories;
        _messages = messages;
        _personas = personas;
        _gameState = gameState;
        _settings = settings;
        _pictures = pictures;
        _logger = logger;
    }

    private const string RecapKey = "story.recap";

    /// <summary>Said when a written story's recap is asked for before any of its lines.</summary>
    internal const string NothingHeard = "The story has not said anything yet.";

    /// <summary>The ship's answer to a spoken request for a written story's recap, said before the lines play.</summary>
    internal const string Replaying = "Here is the last of it again.";

    /// <summary>How long <see cref="Replay"/> waits for the ship's answer to be over.</summary>
    private static readonly TimeSpan MostWait = TimeSpan.FromSeconds(30);

    /// <summary>Whether a narrated scan line is waiting to be said.</summary>
    internal bool IsNarratingScan => Volatile.Read(ref _narratingScans) > 0;

    /// <summary>Whether a story's opening is still being said, which holds back the beats of its chapter one.</summary>
    internal bool IsSayingOpening => Volatile.Read(ref _sayingOpenings) > 0;

    /// <summary>
    /// Says a picked story's opening lines in order, then its narrated beacon scan, each posted to Messages from its
    /// speaker and said word for word: the ship in the voice aboard, a cast member in theirs, anyone else in the
    /// Narrator's. Called on the tick thread; the speaking runs on the pool.
    /// </summary>
    internal void NarrateStart(StoryOpeningDue? opening, StoryScanDue? scan, string? commander)
    {
        var openingLines = opening?.Lines ?? [];
        var scanLine = scan?.Line;

        if (openingLines.Count == 0 && scanLine is null)
        {
            return;
        }

        if (openingLines.Count > 0)
        {
            Interlocked.Increment(ref _sayingOpenings);
        }

        if (scanLine is not null)
        {
            Interlocked.Increment(ref _narratingScans);
        }

        _ = Task.Run(() => _announcer.InTurnAsync(async () =>
        {
            if (opening is not null && openingLines.Count > 0)
            {
                try
                {
                    foreach (var line in openingLines)
                    {
                        try
                        {
                            await NarrateLineAsync(StoryWaking.OpeningKey, opening.StoryId, opening.Title, line, commander).ConfigureAwait(false);
                        }
                        catch (Exception ex)
                        {
                            _logger.LogError(ex, "A line of the story opening could not be spoken");
                        }
                    }
                }
                finally
                {
                    Interlocked.Decrement(ref _sayingOpenings);
                }
            }

            if (scan is not null && scanLine is not null)
            {
                try
                {
                    await NarrateLineAsync(StoryWaking.NarratedScanKey, scan.StoryId, scan.Title, scanLine, commander).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "The narrated beacon scan could not be spoken");
                }
                finally
                {
                    Interlocked.Decrement(ref _narratingScans);
                }
            }
        }));
    }

    /// <summary>Posts one fixed story line to Messages and says it, with its Commander tokens resolved now. Call holding the speaking turn.</summary>
    private async Task NarrateLineAsync(string key, string storyId, string title, StoryLine line, string? commander)
    {
        var voice = _stories.LineVoice(commander, line.Speaker)
            ?? new StoryLineVoice(VoiceRole.Narrator, MessageStore.Narrator);

        if (voice.Cast is { } cast && _stories.Introduction(commander, cast.Id) is { } introduction)
        {
            await NarrateLineAsync(key, storyId, title, new StoryLine(introduction, StorySpeaker.Narrator), commander).ConfigureAwait(false);
            _stories.Introduced(commander, storyId, cast.Id);
        }

        var text = StorySecret.ForCommander(line.Text, _gameState.Active?.Identity.Name, _stories.Gender());
        var english = line.Translation is { Length: > 0 } translation
            ? StorySecret.ForCommander(translation, _gameState.Active?.Identity.Name, _stories.Gender())
            : null;

        var posted = _messages.Post(
            voice.From,
            title,
            english is null || SpokenLanguage.IsEnglish(voice.Language) ? text : $"{text}\n\n{english}",
            DateTimeOffset.Now,
            StoryLines.Key(storyId),
            picture: _pictures.For(voice.Cast),
            cast: voice.Cast?.Picture);

        if (voice.Role == VoiceRole.ShipAi)
        {
            await _pairing.EnsureVoiceForCurrentPersonaAsync().ConfigureAwait(false);
        }

        var announcement = new Announcement($"{key}.{storyId}", text);

        if (!SpokenLanguage.IsEnglish(voice.Language) && english is not null)
        {
            announcement = announcement with { Language = voice.Language, Translation = english };
        }

        _records.Keep(posted, await _announcer.SayAsync(_writer.Voiced(announcement, voice)).ConfigureAwait(false));
    }

    /// <summary>
    /// When a story has finished, has the model write its ending, posts it to Messages with the options as
    /// answers, says it, and records that it was posted. Starts on the pool; a failed write is tried again later.
    /// </summary>
    public void PostEndingIfDue(string? commander)
    {
        if (_stories.EndingDue(commander) is not { } due
            || Interlocked.CompareExchange(ref _endingBusy, 1, 0) != 0)
        {
            return;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                var voice = StoryClues.Narrated(_personas.Current, _settings.Current.Callouts is { Narrator: true, NarratorSeconds: > 0 })
                    ? VoiceRole.Narrator
                    : VoiceRole.ShipAi;
                var key = StoryEnding.Key(due.StoryId);

                if (await _writer.ComposeStoryLineAsync(StoryEnding.Speaking(due.End, voice == VoiceRole.Narrator), voice, null, key).ConfigureAwait(false) is not { } said
                    || _stories.EndingDue(commander)?.StoryId != due.StoryId)
                {
                    return;
                }

                var options = due.Options.Select(option => new MessageAnswer(option.Id, option.Label)).ToList();

                var posted = _messages.Post(
                    voice == VoiceRole.Narrator ? MessageStore.Narrator : _personas.Current.Id,
                    due.Title,
                    said,
                    DateTimeOffset.Now,
                    key,
                    options);

                _stories.EndingPosted(commander, due.StoryId, DateTimeOffset.Now);
                await SpeakStoryLinesAsync(key, voice, [(said, posted)]).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "The story ending could not be posted");
            }
            finally
            {
                Interlocked.Exchange(ref _endingBusy, 0);
            }
        });
    }

    /// <summary>
    /// Answers the waiting ending with the option at this position, from one: posts the story's last line and each
    /// added core's waking line to Messages and says them. Only the Commander reaches this.
    /// </summary>
    public StoryAnswer AnswerEnding(int? option)
    {
        var commander = _gameState.Active?.Identity.FrontierId;

        if (_stories.EndingTitle(commander) is not { } title
            || _stories.EndingStoryId(commander) is not { } storyId)
        {
            return StoryAnswer.Refused("No ending is waiting for an answer.");
        }

        var answer = _stories.Answer(commander, option);

        if (answer.Refusal is not null)
        {
            return answer;
        }

        var lines = new List<string> { answer.After };
        lines.AddRange(answer.Wakings);

        var posted = lines
            .Select(line => (line, (D47Message?)_messages.Post(_personas.Current.Id, title, line, DateTimeOffset.Now, StoryEnding.Key(storyId))))
            .ToList();

        _ = Task.Run(() => SpeakStoryLinesAsync("story.end.answer", VoiceRole.ShipAi, posted));
        return answer;
    }

    /// <summary>
    /// The Narrator's recap of the story under way, or of the active short story at <paramref name="adventureKey"/>: the
    /// model's, or the fixed text. Null when there is no such story.
    /// </summary>
    public async Task<string?> WriteRecapAsync(string? adventureKey, CancellationToken cancellationToken) =>
        _stories.Recap(_gameState.Active?.Identity.FrontierId, adventureKey) is { } facts
            ? await WriteRecapAsync(facts, cancellationToken).ConfigureAwait(false)
            : null;

    private async Task<string> WriteRecapAsync(RecapFacts facts, CancellationToken cancellationToken) =>
        StoryRecap.Sayable(await _writer.ComposeRecapAsync(facts, cancellationToken).ConfigureAwait(false), facts);

    /// <summary>
    /// For a spoken request: starts a written story's last lines playing again once the ship has answered, and returns that
    /// answer; null when the story under way is not a written one.
    /// </summary>
    public string? Replay()
    {
        var commander = _gameState.Active?.Identity.FrontierId;

        return _stories.IsWrittenStory(commander) ? PlayAgain(commander, afterAnswer: true) ?? Replaying : null;
    }

    /// <summary>
    /// Plays the recordings of the lines last heard in the current written story, in order, and returns null; returns the
    /// refusal when none has been heard. Starts on the pool, asks no model, and posts nothing to Messages.
    /// </summary>
    private string? PlayAgain(string? commander, bool afterAnswer)
    {
        var lines = _stories.LastHeard(commander);

        if (lines.Count == 0)
        {
            return NothingHeard;
        }

        if (Interlocked.CompareExchange(ref _recapBusy, 1, 0) != 0)
        {
            return null;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                if (afterAnswer)
                {
                    await _announcer.AnsweredAsync(MostWait).ConfigureAwait(false);
                }

                await _announcer.InTurnAsync(async () =>
                {
                    foreach (var (line, voice) in lines)
                    {
                        await _announcer.SayAsync(_writer.Voiced(new Announcement(RecapKey, line.Text) { AsWritten = true }, voice)).ConfigureAwait(false);
                    }
                }).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "The story's last lines could not be played again");
            }
            finally
            {
                Interlocked.Exchange(ref _recapBusy, 0);
            }
        });

        return null;
    }

    /// <summary>
    /// Has the Narrator say the recap <see cref="WriteRecapAsync(string?, CancellationToken)"/> writes, or plays a written
    /// story's last lines again, and returns null; returns the refusal when there is no such story. Starts on the pool, and
    /// posts nothing to Messages. A press while a recap is still being written or said does nothing.
    /// </summary>
    public string? Recap(string? adventureKey = null)
    {
        if (adventureKey is null && _gameState.Active?.Identity.FrontierId is var commander && _stories.IsWrittenStory(commander))
        {
            return PlayAgain(commander, afterAnswer: false);
        }

        if (_stories.Recap(_gameState.Active?.Identity.FrontierId, adventureKey) is not { } facts)
        {
            return StoryRecap.NoStory;
        }

        if (Interlocked.CompareExchange(ref _recapBusy, 1, 0) != 0)
        {
            return null;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                var said = await WriteRecapAsync(facts, CancellationToken.None).ConfigureAwait(false);

                await _announcer.InTurnAsync(async () =>
                    await _announcer.SayAsync(new Announcement(RecapKey, said) { Voice = VoiceRole.Narrator }).ConfigureAwait(false)).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "The story recap could not be spoken");
            }
            finally
            {
                Interlocked.Exchange(ref _recapBusy, 0);
            }
        });

        return null;
    }

    /// <summary>Says each line in the given voice, keeping each clip on the message posted for it.</summary>
    private async Task SpeakStoryLinesAsync(string key, VoiceRole voice, IReadOnlyList<(string Line, D47Message? Posted)> lines)
    {
        await _announcer.InTurnAsync(async () =>
        {
            try
            {
                if (voice == VoiceRole.ShipAi)
                {
                    await _pairing.EnsureVoiceForCurrentPersonaAsync().ConfigureAwait(false);
                }

                foreach (var (line, posted) in lines)
                {
                    _records.Keep(posted, await _announcer.SayAsync(new Announcement(key, line) { Voice = voice }).ConfigureAwait(false));
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "A story line could not be spoken");
            }
        }).ConfigureAwait(false);
    }
}
