using System.Globalization;
using D47.App.Theming;
using D47.Core.Capabilities.Builtin;
using D47.Core.Knowledge;
using D47.Core.Powerplay;

namespace D47.App.Panel;

/// <summary>One ranked order with its place in the ranking and its distance, null when the list gives none.</summary>
public sealed record PowerplayOrderRow(int Rank, PowerplayOrder Order, double? Distance, bool Taken);

/// <summary>The words, figures and columns of Commander › Powerplay.</summary>
public static class PowerplayModel
{
    public const string Dash = "—";

    public const string NotPledgedText = "You are not pledged to a Power, so there are no orders and no assignments.";

    public const string NoAssignmentsText =
        "No assignments read this cycle. Open the Transactions tab and ask D47 to read the assignments.";

    public const string NotAmongOrdersText =
        "This order is not among the current orders. It stays taken until you drop it or take another.";

    public const string FailedLabel = "Powerplay orders not fetched";

    public const string NoMatchText = "No row is in a system with that name.";

    public const string AssignmentsPhrase = "Or say \"what are my powerplay assignments?\"";

    public const string OrderTakenPhrases = "Or say \"next order\", \"drop the order\" or \"what are my powerplay orders?\"";

    public const string OtherActivityText = "An assignment D47 has no entry for";

    /// <summary>The sections under the frame, in order.</summary>
    public static readonly IReadOnlyList<string> Sections = ["ORDERS", "ASSIGNMENTS"];

    public const int OrdersSection = 0;
    public const int AssignmentsSection = 1;

    public static string Summary(string? power, bool headset) =>
        power is null ? "Not pledged to a Power."
        : headset ? $"{power}'s orders and assignments."
        : $"{power}'s orders this cycle, and the week's assignments as last read.";

    public static string NothingFetchedText(string power) =>
        $"D47 has not fetched {power}'s systems yet. It fetches them once it knows the system you are in.";

    public static string FetchingText(string power) => $"Fetching {power}'s systems…";

    public static string NoOrdersText(string power) =>
        $"{power} has no order for you. None of its {PowerplayNeighbourhood.Limit} most undermined systems is losing this cycle, "
        + $"no unoccupied system within {PowerplayOrdersWatch.AcquisitionReach.ToString(CultureInfo.InvariantCulture)} ly has its progress, "
        + "and no system another Power controls within that range has control progress left to undermine.";

    public static string NoPhrases(string? top) =>
        top is null
            ? "Or press TAKE on a row, or say \"take the order\""
            : $"Or press TAKE on a row, or say \"take the order\" or \"take the order in {top}\"";

    /// <summary>The line under the orders table: which lists the orders come from, then when D47 fetches again.</summary>
    public static string OrdersHint(string power, string? around, bool headset)
    {
        var from = $"The orders come from {power}'s {PowerplayNeighbourhood.Limit} most undermined systems, and from the unoccupied systems it is "
            + $"acquiring and the systems other Powers control within {PowerplayOrdersWatch.AcquisitionReach.ToString(CultureInfo.InvariantCulture)} ly "
            + $"of {around ?? "where you were at the fetch"}.";

        return headset
            ? from
            : from + " D47 fetches again each Powerplay cycle, and an hour after the last fetch once you change system.";
    }

    public static string AssignmentsHint(DateTimeOffset read) =>
        $"Progress is as D47 last read it from the screen at {Clock(read)}. To update it, open the Transactions tab and ask D47 to read the assignments.";

    public static string Clock(DateTimeOffset at) => at.ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture);

    /// <summary>"13:05 · 5 minutes ago" in capitals.</summary>
    public static string TimeAndAge(DateTimeOffset? at, DateTimeOffset now) =>
        at is { } when ? $"{Clock(when)} · {FactionModel.Ago(now - when)}".ToUpperInvariant() : Dash;

    public static string TakenAside(TakenOrder taken) => $"TAKEN {Clock(taken.Taken)} · THIS CYCLE";

    public static string OrdersCount(int count) => count == 0 ? "no orders" : count == 1 ? "1 order" : $"{count} orders";

    public static string AssignmentsCount(int count) => count == 0 ? "none read" : count == 1 ? "1 assignment" : $"{count} assignments";

    public static string FailedText(PowerplayOrdersSnapshot snapshot, DateTimeOffset now)
    {
        var again = snapshot.FailedAt is { } failed ? failed + PowerplayOrdersWatch.RetryAfter : (DateTimeOffset?)null;
        var retry = again is { } at && at > now ? $"D47 tries again at {Clock(at)}." : "D47 tries again soon.";
        var held = snapshot.ListsFetchedAt is { } fetched
            ? $" The orders below are from lists fetched at {Clock(fetched)}."
            : string.Empty;

        return $"D47 could not fetch {snapshot.Power}'s systems. {retry}{held}";
    }

    /// <summary>The orders in rank order, each with its distance; the one taken is marked.</summary>
    public static IReadOnlyList<PowerplayOrderRow> OrderRows(PowerplayOrdersSnapshot snapshot, TakenOrder? taken) =>
    [
        .. snapshot.Orders.Select((order, index) => new PowerplayOrderRow(
            index + 1,
            order,
            PowerplayOrdersAnswer.DistanceOf(snapshot, order),
            taken is not null && PowerplayOrderTaking.Same(order, taken))),
    ];

    /// <summary>The age of an order's reading: grey, or cyan in the Commander's own words when it is their own.</summary>
    public static string AgeText(PowerplayOrder order, DateTimeOffset now) =>
        order.OwnReading ? $"you saw it {FactionModel.Ago(now - order.Read)}" : FactionModel.Ago(now - order.Read);

    public static IReadOnlyList<SortColumn<PowerplayOrderRow>> OrderHeads() =>
    [
        SortColumn<PowerplayOrderRow>.Figure("Rank", row => (int?)row.Rank, SortDirection.Ascending),
        SortColumn<PowerplayOrderRow>.Figure("Kind", row => (int?)row.Order.Kind, SortDirection.Ascending),
        SortColumn<PowerplayOrderRow>.Text("System", row => row.Order.System),
        SortColumn<PowerplayOrderRow>.Figure("Distance", row => row.Distance, SortDirection.Ascending),
        SortColumn<PowerplayOrderRow>.Text("Reason", row => row.Order.Reason),
        SortColumn<PowerplayOrderRow>.Figure("Data age", row => (DateTimeOffset?)row.Order.Read, SortDirection.Descending),
    ];

    public static string ActivityName(string id) =>
        id == PowerplayAssignmentStore.Other
            ? OtherActivityText
            : PowerplayActivities.All.FirstOrDefault(activity => activity.Id == id)?.Name ?? id;

    /// <summary>The place a row names: the system, or "in reinforcement systems"; null when it names none.</summary>
    public static string? PlaceText(PowerplayAssignment row) =>
        row.System is { Length: > 0 } system ? system
        : row.SystemType is { } type ? $"in {type.ToString().ToLowerInvariant()} systems"
        : null;

    public static string ProgressText(PowerplayAssignment row)
    {
        var unit = row.Activity == PowerplayAssignmentFacts.InCredits ? " CR" : string.Empty;

        return string.Create(CultureInfo.InvariantCulture, $"{row.Progress:N0} OF {row.Target:N0}{unit}");
    }

    public static IReadOnlyList<SortColumn<PowerplayAssignment>> AssignmentHeads() =>
    [
        SortColumn<PowerplayAssignment>.Figure("Row", row => (int?)row.Row, SortDirection.Ascending),
        SortColumn<PowerplayAssignment>.Text("Activity", row => ActivityName(row.Activity)),
        SortColumn<PowerplayAssignment>.Text("Place", PlaceText),
        SortColumn<PowerplayAssignment>.Figure("Progress", row => (long?)row.Progress, SortDirection.Descending) with { Second = "done of target" },
    ];
}
