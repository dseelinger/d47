using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Stories;

namespace D47.Core.Adventures;

/// <summary>Where a travelling chapter is going: a span's destination, the way home, or a place the Commander asked for.</summary>
/// <param name="Target">The system's name.</param>
/// <param name="There">The target's position.</param>
/// <param name="Home">Whether the leg is the way home to Sol or Colonia.</param>
/// <param name="Arrived">Whether the chapter starts at the target, so it makes no trip.</param>
public sealed record ChapterLeg(string Target, StarPosition There, bool Home, bool Arrived)
{
    /// <summary>Light years from the target the chapter's last stop lies within, where the chapter does not end on arriving in the target's system.</summary>
    public double Within { get; init; } = Home ? HomeLeg.Home : StoryDestinations.Arrived;

    /// <summary>Whether the chapter ends on arriving in the target's system.</summary>
    public bool Arrives { get; init; }

    /// <summary>The target's system address; null for a point, or where it has to be looked up.</summary>
    public long? Address { get; init; }

    /// <summary>Whether the leg is a changed objective's, toward a place the Commander asked for.</summary>
    public bool Asked { get; init; }

    /// <summary>Whether the leg is a place the Commander asked for in an earlier chapter, still not reached.</summary>
    public bool Chosen { get; init; }

    /// <summary>Whether the leg is a drawn span's, toward its target or back to where it opened.</summary>
    public bool Drawn { get; init; }

    /// <summary>Whether the leg is the drawn span's way back to where it opened.</summary>
    public bool Back { get; init; }

    /// <summary>Whether the leg travels at the story's <see cref="AdventureStory.SpanReach"/>: a drawn span's, an authored span's toward its destination, or the way home.</summary>
    public bool AtSpanReach => !Asked && !Chosen;
}

/// <summary>The one rule for a chapter that travels to a target: where it goes, the stops it makes on the way and where its places are searched.</summary>
public static class ChapterPull
{
    /// <summary>Most stops a chapter makes on the way to its target.</summary>
    public const int MostStops = 3;

    /// <summary>What a drawn span's leg out calls its target, which is a point rather than a place.</summary>
    public const string SpanTarget = "the span's target";

    /// <summary>What a drawn span's leg back calls where the span opened.</summary>
    public const string SpanStart = "where the span set out";

    /// <summary>How far along the line to the finale's destination or a sight, as a share of the reach, places are searched for.</summary>
    public const double WaypointAt = 0.85;

    /// <summary>The share of the reach around a waypoint or a stop on the way within which places are searched for.</summary>
    public const double PlacesWithin = 0.1;

    /// <summary>The most stations, and the most landable bodies, searched for around one point.</summary>
    public const int PlacesPerKind = 20;

    /// <summary>How far short of the target the last stop is searched for, as a share of <see cref="ChapterLeg.Within"/>: the systems nearest Sol need permits.</summary>
    private const double EndShort = 0.15;

    /// <summary>The share of <see cref="ChapterLeg.Within"/> around that point the last stop is searched for in.</summary>
    private const double EndRadius = 0.5;

    /// <summary>The leg <paramref name="ask"/> travels from <paramref name="start"/>, or null where it travels none.</summary>
    public static ChapterLeg? Of(AdventureAsk ask, StarPosition? start)
    {
        ArgumentNullException.ThrowIfNull(ask);

        if (ask.Rewrite?.Heading is { } heading)
        {
            return start is { } from ? Toward(heading, from) : null;
        }

        if (ask is not { Story: { Beacon: null, FinaleChapter: null } story, Rewrite: null, Length: not AdventureLength.Short } || start is not { } at)
        {
            return null;
        }

        if (story.Chosen is { } chosen)
        {
            return Toward(chosen, at) with { Asked = false, Chosen = true };
        }

        if (story.Span is { } span)
        {
            return Drawn(span, at);
        }

        if (HomeLeg.Of(ask) is { } home && HomeLeg.PositionOf(home) is { } homeAt)
        {
            return new ChapterLeg(home, homeAt, true, at.DistanceTo(homeAt) <= HomeLeg.Home);
        }

        return story is { InTheBlack: true, Toward: { } toward } && (story.TowardAt ?? StoryDestinations.PositionOf(toward)) is { } there
            ? new ChapterLeg(toward, there, false, story.TowardReached || StoryDestinations.IsAt(toward, there, at))
            {
                Address = story.TowardAddress ?? StoryDestinations.AddressOf(toward),
                Arrives = !PermitSystemTable.Locked(toward),
            }
            : null;
    }

    /// <summary>A drawn span's leg from <paramref name="start"/>: to its target while Out, arriving in its system where it is one, back to where it opened within 1,000 light years while Back, none while There.</summary>
    public static ChapterLeg? Drawn(DrawnSpan span, StarPosition start)
    {
        ArgumentNullException.ThrowIfNull(span);

        return span.Phase switch
        {
            DrawnSpanPhase.Out => new ChapterLeg(span.Target ?? SpanTarget, span.TargetAt, false, start.DistanceTo(span.TargetAt) <= span.Within)
            {
                Within = span.Within,
                Drawn = true,
                Address = span.TargetAddress,
                Arrives = span.Target is { } system && !PermitSystemTable.Locked(system),
            },
            DrawnSpanPhase.Back => new ChapterLeg(SpanStart, span.StartAt, false, start.DistanceTo(span.StartAt) <= HomeLeg.Home) { Within = HomeLeg.Home, Drawn = true, Back = true },
            _ => null,
        };
    }

    /// <summary>The leg from <paramref name="start"/> toward a changed objective's heading: arrived within 1,000 light years of Sol or Colonia on the way home, otherwise only in the system itself.</summary>
    public static ChapterLeg Toward(AdventureHeading heading, StarPosition start)
    {
        ArgumentNullException.ThrowIfNull(heading);

        var within = heading.Home ? HomeLeg.Home : 0;

        return new ChapterLeg(heading.System, heading.Position, heading.Home, start.DistanceTo(heading.Position) <= within)
        {
            Within = within,
            Asked = true,
            Address = heading.SystemAddress,
            Arrives = !heading.Home,
        };
    }

    /// <summary>Whether a changed objective in <paramref name="story"/> may travel toward a place the Commander names: not in a beacon or finale chapter, nor in a span in the black with its own destination.</summary>
    public static bool MayHead(AdventureStory? story) =>
        story is null or { Beacon: null, FinaleChapter: null } and not { InTheBlack: true, Toward: not null };

    /// <summary>The point <see cref="WaypointAt"/> of <paramref name="reach"/> from <paramref name="start"/> along the line to <paramref name="target"/>, or the target when that is nearer.</summary>
    public static StarPosition Waypoint(StarPosition start, StarPosition target, double reach)
    {
        var distance = start.DistanceTo(target);
        var along = WaypointAt * reach;

        if (distance <= along)
        {
            return target;
        }

        return Along(start, target, along / distance);
    }

    /// <summary>
    /// The points a chapter stops near on the way from <paramref name="start"/> to <paramref name="target"/>, evenly spaced: none where the
    /// target is within <paramref name="reach"/>, otherwise one for each further reach, up to <see cref="MostStops"/>.
    /// </summary>
    public static IReadOnlyList<StarPosition> Stops(StarPosition start, StarPosition target, double reach)
    {
        var stops = (int)Math.Clamp(Math.Ceiling(start.DistanceTo(target) / reach) - 1, 0, MostStops);

        return [.. Enumerable.Range(1, stops).Select(stop => Along(start, target, (double)stop / (stops + 1)))];
    }

    /// <summary>Where a chapter from <paramref name="start"/> that ends within <paramref name="within"/> light years of <paramref name="target"/> searches for its last stop.</summary>
    public static (StarPosition Centre, double Radius) End(StarPosition start, StarPosition target, double within)
    {
        var distance = start.DistanceTo(target);
        var before = EndShort * within;

        return (distance <= before ? target : Along(start, target, 1 - (before / distance)), EndRadius * within);
    }

    /// <summary>
    /// The points notable places are gathered around for <paramref name="leg"/>: its stops on the way, or halfway where it makes none, and
    /// where the last stop is searched for when the chapter does not end on arriving in one system.
    /// </summary>
    public static IReadOnlyList<StarPosition> Around(StarPosition start, ChapterLeg leg, double reach)
    {
        ArgumentNullException.ThrowIfNull(leg);

        var stops = Stops(start, leg.There, reach);

        return
        [
            .. stops.Count > 0 ? stops : [Along(start, leg.There, 0.5)],
            .. leg.Arrives ? Array.Empty<StarPosition>() : [End(start, leg.There, leg.Within).Centre],
        ];
    }

    private static StarPosition Along(StarPosition start, StarPosition target, double share) =>
        new(start.X + ((target.X - start.X) * share), start.Y + ((target.Y - start.Y) * share), start.Z + ((target.Z - start.Z) * share));
}
