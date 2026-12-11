using System.Globalization;
using System.Text;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Powerplay;

namespace D47.Core.Capabilities.Builtin;

/// <summary>Says the pledged Power's orders from the last <see cref="PowerplayOrdersSnapshot"/>; fetches nothing.</summary>
public static class PowerplayOrdersAnswer
{
    private const int MaxNamed = 3;

    public static ToolResult Describe(CommanderGameState? state, PowerplayOrdersSnapshot? snapshot, DateTimeOffset now)
    {
        var pledge = state?.Pledge ?? PowerplayPledge.None;

        if (!pledge.IsPledged)
        {
            return ToolResult.Ok(pledge.IsKnown
                ? "You are not pledged to a Power, so there are no Powerplay orders."
                : "I do not know which Power you are pledged to, so there are no Powerplay orders.");
        }

        var power = pledge.Power!;

        if (snapshot is null
            || !string.Equals(snapshot.FrontierId, state!.Identity.FrontierId, StringComparison.Ordinal)
            || !string.Equals(snapshot.Power, power, StringComparison.OrdinalIgnoreCase)
            || snapshot.ListsFetchedAt is not { } fetchedAt)
        {
            return ToolResult.Ok(snapshot?.Failure is { } reason && string.Equals(snapshot.Power, power, StringComparison.OrdinalIgnoreCase)
                ? $"Nothing has been fetched for {power} yet: {reason} D47 tries again later."
                : $"Nothing has been fetched for {power} yet. D47 fetches its systems once it knows the system you are in.");
        }

        var orders = snapshot.Orders;
        var said = orders.Count == 0
            ? $"{power} has no orders from the systems reported this cycle."
            : $"{power} has {Plural(orders.Count, "order")}. "
                + string.Join(" ", orders.Take(MaxNamed).Select(Say))
                + (orders.Count > MaxNamed ? $" And {orders.Count - MaxNamed} more." : "");

        var content = new StringBuilder();

        if (snapshot.Failure is { } failed)
        {
            content.Append(CultureInfo.InvariantCulture, $"The last fetch failed: {failed} {(orders.Count == 0 ? "The older lists were" : "These orders are from the lists")} fetched {AsOf(fetchedAt)}.\n");
        }

        content.Append(orders.Count == 0 ? said : $"{power} has {Plural(orders.Count, "order")}, highest first:");

        for (var i = 0; i < orders.Count; i++)
        {
            var distance = Distance(snapshot, orders[i]) is { } ly ? $" ({ly})" : "";

            content.Append(CultureInfo.InvariantCulture, $"\n{i + 1}. {orders[i].Kind} {orders[i].System}{distance}: {orders[i].Reason}");
        }

        content.Append(CultureInfo.InvariantCulture, $"\nThe orders come from {power}'s {PowerplayNeighbourhood.Limit} most undermined systems and from unoccupied systems within {PowerplayOrdersWatch.AcquisitionReach.ToString(CultureInfo.InvariantCulture)} ly of {snapshot.Around}.");
        content.Append(CultureInfo.InvariantCulture, $"\nLists fetched {AsOf(fetchedAt)}.");

        if (snapshot.ComputedAt is { } computed)
        {
            content.Append(CultureInfo.InvariantCulture, $" Orders ranked {AsOf(computed)}.");
        }

        var spoken = snapshot.Failure is { } failure
            ? $"The last fetch failed: {failure} {(orders.Count == 0 ? "The older lists were" : "These orders are from lists")} fetched {Ago(fetchedAt, now)}. {said}"
            : said;

        return ToolResult.Ok(content.ToString(), spoken);
    }

    private static string Say(PowerplayOrder order) => $"{order.Kind} {order.System}: {order.Reason}";

    private static string? Distance(PowerplayOrdersSnapshot snapshot, PowerplayOrder order)
    {
        var listed = snapshot.Acquiring.Concat(snapshot.Controlled).FirstOrDefault(system =>
            system.Distance is not null
            && (order.SystemAddress != 0 && system.SystemAddress == order.SystemAddress
                || string.Equals(system.Name, order.System, StringComparison.OrdinalIgnoreCase)));

        return listed?.Distance is { } ly
            ? $"{ly.ToString("0.#", CultureInfo.InvariantCulture)} ly from {snapshot.Around}"
            : null;
    }

    private static string AsOf(DateTimeOffset at) =>
        at.UtcDateTime.ToString("yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture);

    private static string Ago(DateTimeOffset at, DateTimeOffset now)
    {
        var elapsed = now - at;

        return elapsed.TotalMinutes < 1 ? "under a minute ago"
            : elapsed.TotalHours < 1 ? $"{Plural((int)elapsed.TotalMinutes, "minute")} ago"
            : elapsed.TotalDays < 1 ? $"{Plural((int)elapsed.TotalHours, "hour")} ago"
            : $"{Plural((int)elapsed.TotalDays, "day")} ago";
    }

    private static string Plural(int count, string noun) => count == 1 ? $"1 {noun}" : $"{count} {noun}s";
}
