using System.Globalization;
using D47.Core.Activities;
using D47.Core.Knowledge;

namespace D47.Core.Powerplay;

/// <summary>
/// The facts of the handler's account of the week's assignments, built from the stored fields and the activities table
/// only: what each involves, where it counts, why, and its progress.
/// </summary>
public static class PowerplayAssignmentFacts
{
    /// <summary>The most assignments the account names.</summary>
    public const int MostNamed = 3;

    /// <summary>The activity whose target is in credits rather than a count.</summary>
    public const string InCredits = "bounty-hunting";

    /// <summary>The handler's part when it explains assignments.</summary>
    public const string Part = "operations coordinator";

    /// <summary>The rows the account names: unfinished first, each group in row order.</summary>
    public static IReadOnlyList<PowerplayAssignment> Named(IReadOnlyList<PowerplayAssignment> rows) =>
        [.. rows.OrderBy(row => row.Progress >= row.Target).ThenBy(row => row.Row).Take(MostNamed)];

    /// <summary>What decides whether the account is said again: each row's activity and place, never its progress.</summary>
    public static string Signature(IReadOnlyList<PowerplayAssignment> rows) =>
        string.Join('|', rows.OrderBy(row => row.Row).Select(row => $"{row.Row}:{row.Activity}:{row.SystemType}:{row.System}"));

    /// <summary>The account of <paramref name="rows"/> for the pledged <paramref name="power"/>.</summary>
    public static IReadOnlyList<string> Of(
        string power,
        IReadOnlyList<PowerplayAssignment> rows,
        Func<string, bool> onOrders,
        DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(power);
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(onOrders);

        var count = rows.Count.ToString(CultureInfo.InvariantCulture);
        var facts = new List<string>
        {
            rows.Count == 1
                ? "There is 1 Powerplay assignment this cycle."
                : $"There are {count} Powerplay assignments this cycle.",
        };

        var named = Named(rows);

        facts.AddRange(named.Select(row => One(power, row, onOrders, now)));

        if (rows.Count > named.Count)
        {
            facts.Add($"{(rows.Count - named.Count).ToString(CultureInfo.InvariantCulture)} more are not covered here.");
        }

        return facts;
    }

    private enum Place
    {
        None,
        Type,
        Unread,
        Own,
        Rival,
        Unoccupied,
    }

    private static string One(string power, PowerplayAssignment row, Func<string, bool> onOrders, DateTimeOffset now)
    {
        var progress = Progress(row);

        if (row.Activity == PowerplayAssignmentStore.Other)
        {
            return $"An assignment D47 has no entry for, {progress}.";
        }

        var place = row.System is { Length: > 0 }
            ? row.Standing is null ? Place.Unread
                : row.Standing.ControllingPower is not { Length: > 0 } ? Place.Unoccupied
                : string.Equals(row.Standing.ControllingPower, power, StringComparison.OrdinalIgnoreCase) ? Place.Own : Place.Rival
            : row.SystemType is not null ? Place.Type : Place.None;

        var target = place switch
        {
            Place.Own => PowerplayTarget.Reinforcement,
            Place.Rival => PowerplayTarget.Undermining,
            Place.Unoccupied => PowerplayTarget.Acquisition,
            Place.Type => row.SystemType!.Value,
            _ => (PowerplayTarget?)null,
        };

        var entry = PowerplayActivities.All.FirstOrDefault(each => each.Id == row.Activity && each.Target == target)
            ?? PowerplayActivities.All.First(each => each.Id == row.Activity);

        var parts = new List<string> { $"{entry.Name}: {entry.Does}" };

        if (Where(power, row, place, now) is { } where)
        {
            parts.Add(where);
        }

        if (Why(power, row, place) is { } why)
        {
            parts.Add(why);
        }

        if (row.System is { Length: > 0 } system && onOrders(system))
        {
            parts.Add("That system is also on your orders.");
        }

        parts.Add($"Progress is {progress}.");

        return string.Join(' ', parts);
    }

    private static string? Where(string power, PowerplayAssignment row, Place place, DateTimeOffset now)
    {
        switch (place)
        {
            case Place.Type:
                return row.SystemType switch
                {
                    PowerplayTarget.Reinforcement => $"It counts in any system {power} is reinforcing.",
                    PowerplayTarget.Acquisition => $"It counts in any system {power} is acquiring.",
                    _ => "It counts in any system a rival controls.",
                };

            case Place.Unread:
                return $"It counts in {row.System}.";

            case Place.None:
                return null;
        }

        var standing = row.Standing!;
        var age = ActivityAge.Say(standing.Read, now);
        var state = standing.State is { Length: > 0 } named ? named : null;
        var described = standing.ControllingPower is { Length: > 0 } controller
            ? state is null ? $"which {controller} controls" : $"which is {state} and controlled by {controller}"
            : state is null ? "which no Power controls" : $"which is {state} with no controlling Power";

        return $"It counts in {row.System}, {described}, as read {age}.";
    }

    private static string? Why(string power, PowerplayAssignment row, Place place) => place switch
    {
        Place.Own => $"That strengthens {power}'s control.",
        Place.Rival => $"That weakens {row.Standing!.ControllingPower}'s control of it.",
        Place.Unoccupied => $"That builds {power}'s claim.",
        Place.Type => row.SystemType switch
        {
            PowerplayTarget.Reinforcement => $"That strengthens {power}'s control.",
            PowerplayTarget.Acquisition => $"That builds {power}'s claim.",
            _ => "That weakens a rival's control of it.",
        },
        _ => null,
    };

    private static string Progress(PowerplayAssignment row)
    {
        var unit = row.Activity == InCredits ? " credits" : string.Empty;

        return string.Create(CultureInfo.InvariantCulture, $"{row.Progress:N0} of {row.Target:N0}{unit}");
    }
}
