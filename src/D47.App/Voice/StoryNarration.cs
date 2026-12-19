using D47.Core.Audio;
using D47.Core.Callouts;
using D47.Core.Capabilities.Builtin;
using D47.Core.Configuration;
using D47.Core.Journal;
using D47.Core.Messages;
using D47.Core.Persona;
using D47.Core.Stories;
using Microsoft.Extensions.Logging;

namespace D47.App.Voice;

/// <summary>Says a story's opening, and plays a written story's last lines again.</summary>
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

    /// <summary>Whether a story's opening is still being said, which holds back the beats of its chapter one.</summary>
    internal bool IsSayingOpening => Volatile.Read(ref _sayingOpenings) > 0;

    /// <summary>
    /// Says a picked story's opening lines in order, each posted to Messages from its speaker and said word for word: the ship in the voice aboard, a cast member in theirs, anyone else in the
    /// Narrator's. Called on the tick thread; the speaking runs on the pool.
    /// </summary>
    internal void NarrateStart(StoryOpeningDue opening, string? commander)
    {
        if (opening.Lines.Count == 0)
        {
            return;
        }

        Interlocked.Increment(ref _sayingOpenings);

        _ = Task.Run(() => _announcer.InTurnAsync(async () =>
        {
            try
            {
                foreach (var line in opening.Lines)
                {
                    try
                    {
                        await NarrateLineAsync(opening.StoryId, opening.Title, line, commander).ConfigureAwait(false);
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
        }));
    }

    /// <summary>Posts one fixed story line to Messages and says it, with its Commander tokens resolved now. Call holding the speaking turn.</summary>
    private async Task NarrateLineAsync(string storyId, string title, StoryLine line, string? commander)
    {
        var voice = _stories.LineVoice(commander, line.Speaker)
            ?? new StoryLineVoice(VoiceRole.Narrator, MessageStore.Narrator);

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

        var announcement = new Announcement($"story.opening.{storyId}", text);

        if (!SpokenLanguage.IsEnglish(voice.Language) && english is not null)
        {
            announcement = announcement with { Language = voice.Language, Translation = english };
        }

        _records.Keep(posted, await _announcer.SayAsync(_writer.Voiced(announcement, voice)).ConfigureAwait(false));
    }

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
    /// Plays the last lines heard of the current written story again and returns null; returns the refusal when there is no
    /// such story or none of it has been heard. A press while they are still playing does nothing.
    /// </summary>
    public string? Recap() =>
        _gameState.Active?.Identity.FrontierId is var commander && _stories.IsWrittenStory(commander)
            ? PlayAgain(commander, afterAnswer: false)
            : AdventureCapability.NothingUnderWay;
}
