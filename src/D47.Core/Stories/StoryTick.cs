using D47.Core.Journal;

namespace D47.Core.Stories;

/// <summary>The story's part of the adventures tick: what it counts in the journal, the pad warning, and the chapter that is due.</summary>
/// <param name="sayAside">Says why a chapter did not start. Runs on the pool.</param>
public sealed class StoryTick(StoryDirector storyDirector, GameStateStore gameState, Action<string> sayAside)
{
    /// <summary>Runs once a tick, after the callouts, with the journal events that arrived on it.</summary>
    public void Tick(IReadOnlyList<JournalEvent> arrived, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(arrived);

        var inGame = gameState.InGame?.Identity.FrontierId;

        foreach (var journalEvent in arrived)
        {
            storyDirector.Observe(journalEvent, inGame);
        }

        // A dock objective the ship aboard cannot use is said once per ship.
        storyDirector.WarnPadMismatch(inGame, gameState.InGame?.Ship.Type);

        // A finished chapter's successor is started on the pool; the tick does not wait for it. A refusal is said.
        if (storyDirector.Tick(gameState.Active?.Identity.FrontierId, now) is { } starting)
        {
            _ = starting.ContinueWith(
                started =>
                {
                    if (started.Result is { } refusal)
                    {
                        sayAside(refusal);
                    }
                },
                CancellationToken.None,
                TaskContinuationOptions.OnlyOnRanToCompletion,
                TaskScheduler.Default);
        }
    }
}
