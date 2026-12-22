using System.Globalization;
using D47.Core.Audio;
using D47.Core.Callouts;
using D47.Core.Journal;
using D47.Core.Persona;

namespace D47.Core.Stories;

/// <summary>
/// A marker for a clue the running story owes the Commander. The app has the model write the line from the
/// hidden layer; the marker carries only the story and the clue's index, so no hidden text is queued or logged.
/// The next chapter waits for a clue before the finale, so it follows the chapter's last line without waiting for quiet
/// or for supercruise to end; a finale line waits for both.
/// </summary>
public sealed class StoryClueCallout(NearbyFight fight) : ICallout
{
    public string Id => "story-clue";

    public const string KeyPrefix = "story.clue.";

    /// <summary>Who speaks a due clue, or null for the ship. Only the role is put on the marker.</summary>
    public Func<StoryClueDue, StoryLineVoice?> VoiceOf { get; set; } = _ => null;

    /// <summary>The clue owed now, or null.</summary>
    public Func<StoryClueDue?> Due { get; set; } = () => null;

    /// <summary>Whether a line of the story's current chapter is still to be said.</summary>
    public Func<bool> Telling { get; set; } = () => false;

    /// <summary>The least time after the last unprompted line before a finale line.</summary>
    public TimeSpan Quiet { get; set; } = TimeSpan.FromMinutes(2);

    /// <summary>How long a queued clue may go unspoken before it is offered again.</summary>
    public TimeSpan Retry { get; set; } = TimeSpan.FromMinutes(3);

    /// <summary>The clue last queued, and when.</summary>
    private (string Key, DateTimeOffset At)? _offered;

    /// <summary>The clue waiting for its chapter's last line, and since when.</summary>
    private (string Key, DateTimeOffset At)? _following;

    public IEnumerable<Announcement> Examine(CalloutContext context)
    {
        if (context.IsPriming
            || AmbientLines.Situate(context.Status) == AmbientSituation.None
            || fight.On(context.Now, context.Status)
            || context.InOperation)
        {
            yield break;
        }

        if (Due() is not { } due)
        {
            _offered = null;
            _following = null;
            yield break;
        }

        var key = Key(due);

        if (due.Finale
                ? context.Status.Has(StatusFlags.Supercruise) || CalloutEngine.ChatterOwesQuiet(context.LastChatter, context.Now, Quiet)
                : Follows(key, context.Now))
        {
            yield break;
        }

        if (_offered is { } offered && offered.Key == key && context.Now - offered.At < Retry)
        {
            yield break;
        }

        _offered = (key, context.Now);

        yield return new Announcement(key, string.Empty)
        {
            Urgency = CalloutUrgency.Routine,
            Chatter = Quiet,
            WaitsForQuiet = due.Finale,
            Voice = VoiceOf(due)?.Role ?? VoiceRole.ShipAi,
        };
    }

    /// <summary>Whether the clue still waits for its chapter's last line, for as long as a waking waits on one that is never said.</summary>
    private bool Follows(string key, DateTimeOffset now)
    {
        if (!Telling())
        {
            return false;
        }

        if (_following is not { } following || following.Key != key)
        {
            _following = (key, now);
            return true;
        }

        return now - following.At < WakingAfterTheBeat.Longest;
    }

    public static string Key(StoryClueDue due)
    {
        ArgumentNullException.ThrowIfNull(due);

        return CalloutKey.Join(KeyPrefix, due.StoryId, due.Index);
    }

    /// <summary>The clue a key names, or null when it is not a clue key.</summary>
    public static StoryClueDue? Parse(string? key)
    {
        return CalloutKey.Split(key, KeyPrefix, NumberStyles.None) is var (storyId, index)
            ? new StoryClueDue(storyId, index)
            : null;
    }
}
