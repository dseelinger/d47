namespace D47.Core.Adventures;

/// <summary>A medium playing on this tick: the minutes activity it does, its subject, the item playing and how far it has played.</summary>
/// <param name="Item">The episode, title, sentence or track, so a change of item is not read as a seek.</param>
public sealed record MediaPlaying(StoryActivity Activity, string? Subject, string Item, TimeSpan Position);

/// <summary>
/// Adds up the time each medium plays and says when another whole minute of an activity and subject has played. Only
/// the playing position counts, never more than the time that has passed while it played, so paused, stalled, held and
/// loading time does not, and a seek forward counts at most <see cref="MostOwed"/> more. Minutes add up across pauses.
/// Does no I/O; called on the tick.
/// </summary>
public sealed class MediaMinutes
{
    public static readonly TimeSpan Minute = TimeSpan.FromMinutes(1);

    /// <summary>The longest time between two ticks that is counted.</summary>
    public static readonly TimeSpan MostBetweenTicks = TimeSpan.FromSeconds(5);

    /// <summary>The most time passed that the position may make up later, as a position that moves in steps does.</summary>
    public static readonly TimeSpan MostOwed = TimeSpan.FromSeconds(1);

    /// <summary>
    /// The last item and position of each activity playing on the last tick, and the time passed since the item started
    /// that its position has not made up, by activity name.
    /// </summary>
    private readonly Dictionary<string, (string Item, TimeSpan Position, TimeSpan Owed)> _last = new(StringComparer.Ordinal);

    /// <summary>The part of a minute heard so far, by activity name and subject.</summary>
    private readonly Dictionary<(string Activity, string Subject), TimeSpan> _heard = [];

    private DateTimeOffset? _at;

    /// <summary>The activity and subject of each whole minute completed since the last tick, given what plays at <paramref name="now"/>.</summary>
    public IReadOnlyList<(StoryActivity Activity, string? Subject)> Tick(DateTimeOffset now, IEnumerable<MediaPlaying> playing)
    {
        ArgumentNullException.ThrowIfNull(playing);

        var since = _at is { } at ? now - at : TimeSpan.Zero;
        _at = now;
        since = since < TimeSpan.Zero ? TimeSpan.Zero : since > MostBetweenTicks ? MostBetweenTicks : since;

        List<(StoryActivity, string?)> minutes = [];
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var play in playing)
        {
            var name = play.Activity.Name;

            if (!seen.Add(name))
            {
                continue;
            }

            var same = _last.TryGetValue(name, out var last) && string.Equals(last.Item, play.Item, StringComparison.Ordinal);
            var advanced = same ? play.Position - last.Position : play.Position;
            var budget = (same ? last.Owed : TimeSpan.Zero) + since;
            var heard = advanced < TimeSpan.Zero ? TimeSpan.Zero : advanced > budget ? budget : advanced;
            var owed = budget - heard;
            _last[name] = (play.Item, play.Position, owed > MostOwed ? MostOwed : owed);

            if (heard <= TimeSpan.Zero)
            {
                continue;
            }

            var subject = string.IsNullOrWhiteSpace(play.Subject) ? null : play.Subject.Trim();
            var key = (name, subject ?? string.Empty);
            var total = _heard.GetValueOrDefault(key) + heard;

            while (total >= Minute)
            {
                total -= Minute;
                minutes.Add((play.Activity, subject));
            }

            _heard[key] = total;
        }

        foreach (var stopped in _last.Keys.Where(name => !seen.Contains(name)).ToList())
        {
            _last.Remove(stopped);
        }

        return minutes;
    }
}
