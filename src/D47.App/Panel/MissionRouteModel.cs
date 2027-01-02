using System.Globalization;
using D47.App.Controls;
using D47.Core.Callouts;
using D47.Core.Journal;
using D47.Core.Knowledge;

namespace D47.App.Panel;

/// <summary>A notice over the stops, with the tile that works the route out again, or none.</summary>
internal sealed record MissionRouteNotice(NoticeLevel Level, string Label, string Text, string? Tile = null);

/// <summary>The words and figures of the optimum route page and of the button's row on the Missions page.</summary>
internal static class MissionRouteModel
{
    public const string Retry = "Retry";

    public const string Again = "Work it out again";

    public const int MostNotices = 2;

    private static readonly string[] Words = ["no", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten"];

    public static int Done(MissionRoute route) => route.Plan.Stops.Count(stop => stop.IsDone);

    /// <summary>The verb of a work line, upper-case in the row.</summary>
    public static string Verb(MissionWork work) => work switch
    {
        MissionWork.Buy => "Buy",
        MissionWork.Load => "Load",
        MissionWork.HandIn => "Hand in",
        _ => "Go to",
    };

    /// <summary>The light years of the stops not done, how many of them have a distance, and how many there are.</summary>
    private static (double Distance, int Known, int Legs) Left(MissionRoute route)
    {
        var open = route.Plan.Stops.Where(stop => !stop.IsDone).ToList();

        return (open.Sum(stop => stop.Distance ?? 0), open.Count(stop => stop.Distance is not null), open.Count);
    }

    /// <summary>The distance left, "at least" where a leg is not known, or a dash where none is.</summary>
    public static string DistanceLeft(MissionRoute route)
    {
        var (distance, known, legs) = Left(route);

        return legs > 0 && known == 0 ? FactionModel.Dash
            : known < legs ? $"at least {ExpeditionPages.LightYears(distance)}"
            : ExpeditionPages.LightYears(distance);
    }

    /// <summary>The header line: the stops, those done, the light years left and the missions expected late.</summary>
    public static string Summary(MissionRoute route)
    {
        var said = $"{ExpeditionPages.Plural(route.Plan.Stops.Count, "stop", "stops")}, {Done(route)} done.";
        var (_, known, legs) = Left(route);

        if (known > 0)
        {
            var left = DistanceLeft(route).Replace(" LY", " ly left.", StringComparison.Ordinal);
            said += " " + (known < legs ? "At" + left[2..] : left);
        }

        if (Late(route).Count is > 0 and var late)
        {
            said += $" {ExpeditionPages.Plural(late, "mission", "missions")} expected late.";
        }

        return said;
    }

    /// <summary>Which visit to its station a stop is, and how many there are; null where there is one or it has no station.</summary>
    public static (int Visit, int Of)? VisitOf(IReadOnlyList<MissionRouteStop> stops, int index)
    {
        var visits = Enumerable.Range(0, stops.Count).Where(other => SameStation(stops[other], stops[index])).ToList();

        return visits.Count > 1 ? (visits.IndexOf(index) + 1, visits.Count) : null;
    }

    private static bool SameStation(MissionRouteStop a, MissionRouteStop b) =>
        a.Station is not null
        && string.Equals(a.Station, b.Station, StringComparison.OrdinalIgnoreCase)
        && string.Equals(a.System, b.System, StringComparison.OrdinalIgnoreCase);

    /// <summary>The index of the stop with the mission's last work line.</summary>
    public static int? Finishes(IReadOnlyList<MissionRouteStop> stops, long mission)
    {
        for (var index = stops.Count - 1; index >= 0; index--)
        {
            if (stops[index].Work.Any(line => line.MissionId == mission))
            {
                return index;
            }
        }

        return null;
    }

    /// <summary>The missions expected late that still have work, each with the index of the stop that finishes it.</summary>
    public static IReadOnlyList<(RoutedMission Mission, int Stop)> Late(MissionRoute route) =>
    [
        .. route.Plan.Late
            .Where(mission => route.Plan.Stops.Any(stop => stop.Work.Any(line => line.MissionId == mission.Id && !line.Done)))
            .Select(mission => (mission, Finishes(route.Plan.Stops, mission.Id)!.Value)),
    ];

    /// <summary>The hint under the title: when and where it was worked out, and what limits the order.</summary>
    public static string Provenance(MissionRoute route, DateTimeOffset now)
    {
        var plan = route.Plan;
        var said = new List<string>();

        if (plan.WorkedOutAt is { } at)
        {
            var local = at.ToLocalTime();
            var time = local.ToString("HH:mm", CultureInfo.InvariantCulture);
            var day = local.Date == now.ToLocalTime().Date ? string.Empty : $" on {local.ToString("d MMM", CultureInfo.InvariantCulture)}";
            said.Add($"Worked out {time}{day}{(plan.From is { } from ? $" from {from}" : string.Empty)}.");
        }

        if (Split(plan) is { } split)
        {
            said.Add(split);
        }

        if (plan.OwnWork.Any(mission => Finishes(plan.Stops, mission.Id) is not null))
        {
            said.Add("Time spent on a mission's own work is not counted.");
        }

        if (plan is { Measured: true, Exact: false })
        {
            said.Add(plan.Stops.Count > MissionOrder.ExactLimit
                ? $"With more than {MissionOrder.ExactLimit} stops, a shorter order may exist."
                : "A shorter order may exist.");
        }

        if (plan is { Measured: true, AllowsForExpiry: false })
        {
            said.Add("D47 doesn't know your ship's jump range, so the order does not allow for expiry.");
        }

        return string.Join(" ", said);
    }

    /// <summary>Why cargo stations are visited more than once, or null where the hold is not the reason.</summary>
    private static string? Split(MissionRoutePlan plan)
    {
        var cargo = plan.Stops.SelectMany(stop => stop.Work).Where(line => line.Kind is MissionWork.Buy or MissionWork.Load).Sum(line => line.Tonnes);

        if (plan.FreeHold is not { } free || cargo <= free)
        {
            return null;
        }

        var visits = plan.Stops
            .Where(stop => stop.Station is not null && stop.Work.Any(line => line.Tonnes > 0))
            .GroupBy(stop => (stop.System.ToUpperInvariant(), stop.Station!.ToUpperInvariant()))
            .Select(station => station.Count())
            .Where(count => count > 1)
            .ToList();

        if (visits.Count == 0)
        {
            return null;
        }

        var stations = visits.Count == 1 ? "one station is" : $"{Word(visits.Count)} stations are";

        return $"Your hold has {Tonnes(free)} free and the cargo is {Tonnes(cargo)}, so {stations} visited {(visits.Max() == 2 ? "twice" : "more than once")}.";
    }

    private static string Word(int count) => count < Words.Length ? Words[count] : count.ToString(CultureInfo.InvariantCulture);

    public static string Tonnes(int tonnes) => $"{tonnes.ToString("N0", CultureInfo.InvariantCulture)} t";

    /// <summary>Whether some of a work line's tonnes are done, and not all.</summary>
    public static bool IsPartDone(MissionWorkLine line) => line is { Done: false, DoneTonnes: > 0 };

    /// <summary>
    /// The tonnes of a work line: those done out of its own where some are, or as part of what is owed where the visit
    /// hands in part; empty where it moves none.
    /// </summary>
    public static string TonnesOf(MissionWorkLine line) =>
        line.Tonnes <= 0 ? string.Empty
        : IsPartDone(line) ? $"{line.DoneTonnes.ToString("N0", CultureInfo.InvariantCulture)} of {Tonnes(line.Tonnes)}"
        : line.Kind == MissionWork.HandIn && line.Owed > line.Tonnes ? $"{line.Tonnes.ToString("N0", CultureInfo.InvariantCulture)} of {Tonnes(line.Owed)}"
        : Tonnes(line.Tonnes);

    /// <summary>The notices over the stops, the most important first and no more than <see cref="MostNotices"/>.</summary>
    public static IReadOnlyList<MissionRouteNotice> Notices(MissionRoute route, MissionBoard board) =>
        [.. AllNotices(route, board).Take(MostNotices)];

    private static IEnumerable<MissionRouteNotice> AllNotices(MissionRoute route, MissionBoard board)
    {
        var plan = route.Plan;
        var unpriced = plan.Short.Where(part => part.Reason == MissionGap.MarketsUnavailable && Live(board, part.Id)).Select(part => part.Id).Distinct().ToList();

        if (unpriced.Count > 0)
        {
            var off = unpriced.Count(id => plan.LeftOut.Any(mission => mission.Id == id));
            var text = off == unpriced.Count
                ? $"so {ExpeditionPages.Plural(off, "mission that needs", "missions that need")} cargo bought {(off == 1 ? "is" : "are")} not on the route."
                : $"so the route does not buy all the cargo for {ExpeditionPages.Plural(unpriced.Count, "mission", "missions")}.";

            yield return new(NoticeLevel.Error, "Purchases missing", "The market search did not answer, " + text, Retry);
        }

        if (!plan.Measured)
        {
            yield return new(
                NoticeLevel.Error, "Not the shortest order", "D47 could not look up where the systems are, so the stops are in order of expiry.", Retry);
        }

        if (route.MissionsChanged)
        {
            yield return new(NoticeLevel.Warning, "Your missions have changed", Changed(route, board), Again);
        }

        if (Late(route) is { Count: > 0 } late)
        {
            yield return new(NoticeLevel.Warning, $"{ExpeditionPages.Plural(late.Count, "mission", "missions")} expected late", LateText(route, late));
        }

        if (!plan.CapacityKnown || !plan.HoldRead)
        {
            yield return new(
                NoticeLevel.Warning,
                "Hold not counted",
                (plan.HoldRead ? "D47 does not know your ship's cargo capacity" : "D47 has not read your cargo yet")
                + ", so the route does not allow for how much your hold takes.");
        }
    }

    private static string Changed(MissionRoute route, MissionBoard board)
    {
        var known = route.Plan.Stops.SelectMany(stop => stop.Work).Select(line => line.MissionId).OfType<long>()
            .Concat(route.Plan.LeftOut.Select(mission => mission.Id))
            .Concat(route.Completed)
            .ToHashSet();

        return board.Missions.Count(mission => !known.Contains(mission.Id)) switch
        {
            0 => "At least one mission ended or was sent somewhere else after this route was worked out.",
            1 => "1 mission was accepted after this route was worked out. It is not on it.",
            var count => $"{count} missions were accepted after this route was worked out. They are not on it.",
        };
    }

    private static string LateText(MissionRoute route, IReadOnlyList<(RoutedMission Mission, int Stop)> late)
    {
        var pace = $"at {MissionCallout.TimePerJump.TotalMinutes.ToString("0", CultureInfo.InvariantCulture)} minutes a jump";

        if (late.Count > 1)
        {
            var named = late.Take(3).Select(entry => $"{entry.Mission.Title} (stop {entry.Stop + 1})").ToList();
            var all = late.Count > 3 ? $"{string.Join(", ", named)} and {late.Count - 3} more"
                : $"{string.Join(", ", named.SkipLast(1))} and {named[^1]}";

            return $"A{pace[1..]}, these expire before the stop that finishes them: {all}. They stay on the route.";
        }

        var (mission, stop) = late[0];
        var trips = route.Plan.Stops.Count(at => at.Work.Any(line => line.Kind == MissionWork.HandIn && line.Tonnes > 0 && line.MissionId == mission.Id));

        return trips > 1
            ? $"{mission.Title} needs {(trips == 2 ? "a second trip" : $"{trips} trips")}, and {pace} it expires before stop {stop + 1}. It stays on the route."
            : $"A{pace[1..]}, {mission.Title} expires before stop {stop + 1}. It stays on the route.";
    }

    /// <summary>The missions on the board that the route leaves out, each with why.</summary>
    public static IReadOnlyList<(string Title, string Reason)> NotOnTheRoute(MissionRoute route, MissionBoard board) =>
    [
        .. route.Plan.LeftOut
            .Where(mission => Live(board, mission.Id))
            .Select(mission => (mission.Title, Reason(mission, route.Plan.Short.FirstOrDefault(part => part.Id == mission.Id)))),
    ];

    private static string Reason(MissionLeftOut mission, MissionShortfall? part)
    {
        var cargo = part?.Commodity ?? "its cargo";
        var missing = part is null ? string.Empty : $" {Tonnes(part.Tonnes)} short.";

        return mission.Reason switch
        {
            MissionGap.NoAccept => "Accepted before the oldest journal D47 has read, so D47 has no destination for it.",
            MissionGap.NoDestination => "The journal names no destination for it.",
            MissionGap.Expired => "It has expired.",
            MissionGap.NoLoadingStation => "The journal has not shown which station to load its cargo at.",
            MissionGap.NotSold => $"No market in range sells {cargo}.{missing}",
            MissionGap.NotEnoughSold => $"The markets in range do not have enough {cargo}.{missing}",
            MissionGap.MarketsUnavailable => $"The market search did not answer, so D47 does not know where to buy {cargo}.{missing}",
            _ => "Your hold is full, so there is no room for its cargo.",
        };
    }

    /// <summary>
    /// What the route leaves out for the mission whose last work line this is: each commodity not covered, unless the
    /// Purchases missing notice accounts for it, then a hand-in station not known. Empty for any other line.
    /// </summary>
    public static IReadOnlyList<string> MissingFrom(MissionRoute route, int index, MissionWorkLine line, MissionBoard board)
    {
        if (line.MissionId is not { } id || !IsLastLine(route, index, line) || board.Missions.FirstOrDefault(entry => entry.Id == id) is not { } mission)
        {
            return [];
        }

        var said = route.Plan.Short
            .Where(part => part.Id == id && part.Reason != MissionGap.MarketsUnavailable)
            .Select(part => $"{Uncovered(part)} {Tonnes(part.Tonnes)} short.");

        // A redirect names the place to return to.
        return !mission.Redirected && route.Plan.NoHandIn.Any(entry => entry.Id == id)
            ? [.. said, "The journal has not shown which station to return to."]
            : [.. said];
    }

    private static string Uncovered(MissionShortfall part) => part.Reason switch
    {
        MissionGap.NotSold => $"No market in range sells {part.Commodity}.",
        MissionGap.NotEnoughSold => $"The markets in range do not have enough {part.Commodity}.",
        MissionGap.NoLoadingStation => $"The journal has not shown which station to load {part.Commodity} at.",
        _ => $"Your hold is full, so there is no room for more {part.Commodity}.",
    };

    /// <summary>Whether the line is the last one on the route for its mission.</summary>
    public static bool IsLastLine(MissionRoute route, int index, MissionWorkLine line) =>
        line.MissionId is { } id
        && Finishes(route.Plan.Stops, id) == index
        && ReferenceEquals(route.Plan.Stops[index].Work.Last(other => other.MissionId == id), line);

    private static bool Live(MissionBoard board, long id) => board.Missions.Any(mission => mission.Id == id);

    /// <summary>Whether any accepted mission has a place to go.</summary>
    public static bool NamesAPlace(MissionBoard board) =>
        board.Missions.Any(mission => mission.HasDetail && mission.DestinationSystems.Count > 0);

    /// <summary>What is done next at a stop, such as "buy at" or "go to".</summary>
    public static string NextDoes(MissionRouteStop stop) =>
        stop.Station is null ? "go to"
        : stop.Work.FirstOrDefault(line => !line.Done)?.Kind switch
        {
            MissionWork.Buy => "buy at",
            MissionWork.Load => "load at",
            MissionWork.HandIn => "hand in at",
            _ => "go to",
        };
}
