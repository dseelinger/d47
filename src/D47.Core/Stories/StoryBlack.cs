using D47.Core.Journal;
namespace D47.Core.Stories;

/// <summary>How much of a story's length takes place in the black.</summary>
public enum StoryBlackAmount
{
    None,
    Part,
    Most,
}

/// <summary>Which chapters of a story take place in the black, by the spans its hidden entry marks.</summary>
public static class StoryBlack
{
    /// <summary>The card values of <see cref="StoryBlackAmount"/>.</summary>
    public static readonly IReadOnlyList<string> Values = ["none", "part", "most"];

    /// <summary>The amount a card's <c>black</c> names; a missing or unknown value is none.</summary>
    public static StoryBlackAmount Parse(string? value)
    {
        var at = Values.ToList().FindIndex(known => string.Equals(known, value, StringComparison.Ordinal));

        return at < 0 ? StoryBlackAmount.None : (StoryBlackAmount)at;
    }

    /// <summary>None when no beat of <paramref name="pacing"/>'s sheet lies in a span, most when more than half do, otherwise part.</summary>
    public static StoryBlackAmount Amount(StorySecret secret, StoryPacing pacing)
    {
        ArgumentNullException.ThrowIfNull(secret);
        ArgumentNullException.ThrowIfNull(pacing);

        var spans = Spans(secret).ToList();
        var sheet = pacing.BeatKeys.Select(StoryAboard.Order).Where(at => at >= 0).ToList();
        var covered = sheet.Count(at => spans.Any(span => span.From <= at && at < span.To));

        return covered == 0 ? StoryBlackAmount.None : covered * 2 > sheet.Count ? StoryBlackAmount.Most : StoryBlackAmount.Part;
    }

    /// <summary>Whether any of <paramref name="stageBeats"/>, the beats a chapter's stage hands out, lies in one of the entry's spans.</summary>
    public static bool Covers(StorySecret secret, IReadOnlyList<string> stageBeats)
    {
        ArgumentNullException.ThrowIfNull(secret);
        ArgumentNullException.ThrowIfNull(stageBeats);

        var spans = Spans(secret).ToList();

        return stageBeats
            .Select(StoryAboard.Order)
            .Where(at => at >= 0)
            .Any(at => spans.Any(span => span.From <= at && at < span.To));
    }

    /// <summary>The entry's spans as story-order ranges, from included and to not, leaving out any span naming a key that is not a beat.</summary>
    public static IEnumerable<(int From, int To)> Spans(StorySecret secret)
    {
        ArgumentNullException.ThrowIfNull(secret);

        foreach (var span in (secret.Black ?? []).OfType<StoryBlackSpan>())
        {
            var from = span.From is null ? 0 : StoryAboard.Order(span.From);
            var to = span.To is null ? StoryBeats.Keys.Count : StoryAboard.Order(span.To);

            if (from >= 0 && to >= 0)
            {
                yield return (from, to);
            }
        }
    }

    /// <summary>
    /// The stop the span covering the latest of <paramref name="stageBeats"/> that any span covers travels to, or null. <paramref name="legs"/>
    /// holds, by span, the stop the last chapter went to, which is reached within <see cref="StoryDestinations.Arrived"/> light years unless
    /// <paramref name="replacing"/> that chapter. The stop after it is a chapter of its own unless the Commander is already there.
    /// </summary>
    public static StoryLeg? Leg(StorySecret secret, IReadOnlyList<string> stageBeats, IReadOnlyDictionary<int, int> legs, StarPosition? at, bool replacing = false)
    {
        ArgumentNullException.ThrowIfNull(secret);
        ArgumentNullException.ThrowIfNull(stageBeats);
        ArgumentNullException.ThrowIfNull(legs);

        var latest = -1;
        var found = -1;

        foreach (var (span, index) in (secret.Black ?? []).Select((span, index) => (span, index)))
        {
            var from = span?.From is null ? 0 : StoryAboard.Order(span.From);
            var to = span?.To is null ? StoryBeats.Keys.Count : StoryAboard.Order(span.To);

            if (span is null || from < 0 || to < 0)
            {
                continue;
            }

            foreach (var beat in stageBeats.Select(StoryAboard.Order).Where(beat => beat > latest && from <= beat && beat < to))
            {
                latest = beat;
                found = index;
            }
        }

        if (found < 0 || secret.Black![found].Toward is not { } toward)
        {
            return null;
        }

        var places = toward.Stops.Select(stop => stop.Place()).OfType<StoryTowardPlace>().ToList();

        if (places.Count == 0)
        {
            return null;
        }

        var leg = Math.Clamp(legs.GetValueOrDefault(found), 0, places.Count);

        if (at is { } here)
        {
            if (!replacing && legs.ContainsKey(found) && leg < places.Count && here.DistanceTo(places[leg].Position) <= StoryDestinations.Arrived)
            {
                leg++;
            }

            while (leg < places.Count && StoryDestinations.IsAt(places[leg].System, places[leg].Position, here))
            {
                leg++;
            }
        }

        return new StoryLeg(found, leg, places[Math.Min(leg, places.Count - 1)]) { Reached = leg == places.Count };
    }
}

/// <summary>
/// The stop a span is travelling to: the span's index in the hidden entry's <c>black</c>, the stop's index in its <c>toward</c> list, and
/// the stop. Once the last stop is reached the index is the length of the list, and the stop is the last.
/// </summary>
public sealed record StoryLeg(int Span, int Leg, StoryTowardPlace To)
{
    /// <summary>Whether the Commander has reached every stop.</summary>
    public bool Reached { get; init; }
}
