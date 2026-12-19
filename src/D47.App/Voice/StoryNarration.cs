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

/// <summary>Plays a written story's last lines again.</summary>
public sealed class StoryNarration
{
    private readonly Announcer _announcer;
    private readonly LineWriter _writer;
    private readonly StoryDirector _stories;
    private readonly GameStateStore _gameState;
    private readonly ILogger _logger;

    private int _recapBusy;

    internal StoryNarration(
        Announcer announcer,
        LineWriter writer,
        StoryDirector stories,
        GameStateStore gameState,
        ILogger logger)
    {
        _announcer = announcer;
        _writer = writer;
        _stories = stories;
        _gameState = gameState;
        _logger = logger;
    }

    private const string RecapKey = "story.recap";

    /// <summary>Said when a written story's recap is asked for before any of its lines.</summary>
    internal const string NothingHeard = "The story has not said anything yet.";

    /// <summary>The ship's answer to a spoken request for a written story's recap, said before the lines play.</summary>
    internal const string Replaying = "Here is the last of it again.";

    /// <summary>How long <see cref="Replay"/> waits for the ship's answer to be over.</summary>
    private static readonly TimeSpan MostWait = TimeSpan.FromSeconds(30);

    private bool HasStory(string? commander) => _stories.Stories.Current(commander) is { IsWritten: true };

    /// <summary>
    /// For a spoken request: starts a written story's last lines playing again once the ship has answered, and returns that
    /// answer; null when the story under way is not a written one.
    /// </summary>
    public string? Replay()
    {
        var commander = _gameState.Active?.Identity.FrontierId;

        return HasStory(commander) ? PlayAgain(commander, afterAnswer: true) ?? Replaying : null;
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
        _gameState.Active?.Identity.FrontierId is var commander && HasStory(commander)
            ? PlayAgain(commander, afterAnswer: false)
            : AdventureCapability.NothingUnderWay;
}
