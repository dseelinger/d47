using D47.Core.Journal;
using D47.Core.Powerplay;

namespace D47.Core.Capabilities.Builtin;

/// <summary>Takes, advances and drops the one Powerplay order the Commander is working.</summary>
public static class PowerplayOrderTaking
{
    /// <summary>Whether <paramref name="taken"/> is <paramref name="order"/>: by system address when both have one, else by name.</summary>
    public static bool Same(PowerplayOrder order, TakenOrder taken) =>
        order.SystemAddress != 0 && taken.SystemAddress != 0
            ? order.SystemAddress == taken.SystemAddress
            : string.Equals(order.System, taken.System, StringComparison.OrdinalIgnoreCase);

    /// <summary>The order taken this cycle for the pledged Power, or null.</summary>
    public static TakenOrder? Current(CommanderGameState? state, PowerplayOrderStore? store, DateTimeOffset now) =>
        store?.Taken(state?.Identity.FrontierId, state?.Pledge.Power, PowerplayCapability.CycleStart(now));

    public static ToolResult Take(
        CommanderGameState? state,
        PowerplayOrdersSnapshot? snapshot,
        PowerplayOrderStore? store,
        DateTimeOffset now,
        ToolArguments arguments)
    {
        if (Unavailable(state, store) is { } refusal)
        {
            return refusal;
        }

        var orders = PowerplayOrdersAnswer.Usable(state, snapshot)?.Orders ?? [];

        if (orders.Count == 0)
        {
            return ToolResult.Ok("There are no Powerplay orders to take.");
        }

        if (arguments.TryGetString("system", out var system) && system.Trim().Length > 0)
        {
            var named = orders.FirstOrDefault(order => string.Equals(order.System, system.Trim(), StringComparison.OrdinalIgnoreCase));

            return named is null
                ? ToolResult.Ok($"There is no Powerplay order in {system.Trim()}, so nothing is taken.")
                : Record(state!, store!, named, now);
        }

        return Record(state!, store!, orders[0], now);
    }

    public static ToolResult Next(
        CommanderGameState? state,
        PowerplayOrdersSnapshot? snapshot,
        PowerplayOrderStore? store,
        DateTimeOffset now)
    {
        if (Unavailable(state, store) is { } refusal)
        {
            return refusal;
        }

        var orders = PowerplayOrdersAnswer.Usable(state, snapshot)?.Orders ?? [];

        if (orders.Count == 0)
        {
            return ToolResult.Ok("There are no Powerplay orders to take.");
        }

        var taken = Current(state, store, now);
        var at = taken is null ? -1 : orders.ToList().FindIndex(order => Same(order, taken));

        return Record(state!, store!, orders[(at + 1) % orders.Count], now);
    }

    public static ToolResult Drop(CommanderGameState? state, PowerplayOrderStore? store, DateTimeOffset now)
    {
        if (store is null || state?.Identity.FrontierId is not { Length: > 0 } frontierId)
        {
            return ToolResult.Error("No Elite Dangerous journal has been detected yet, so no Powerplay order is taken.");
        }

        var taken = Current(state, store, now);

        if (!store.Drop(frontierId))
        {
            return ToolResult.Error("The taken order could not be saved, so nothing was changed.");
        }

        return ToolResult.Ok(taken is null
            ? "No Powerplay order is taken."
            : $"Dropped the {taken.Kind} order in {taken.System}.");
    }

    private static ToolResult? Unavailable(CommanderGameState? state, PowerplayOrderStore? store)
    {
        if (store is null || state?.Identity.FrontierId is not { Length: > 0 })
        {
            return ToolResult.Error("No Elite Dangerous journal has been detected yet, so no Powerplay order can be taken.");
        }

        return state.Pledge.IsPledged
            ? null
            : ToolResult.Ok(state.Pledge.IsKnown
                ? "You are not pledged to a Power, so there are no Powerplay orders."
                : "I do not know which Power you are pledged to, so there are no Powerplay orders.");
    }

    private static ToolResult Record(CommanderGameState state, PowerplayOrderStore store, PowerplayOrder order, DateTimeOffset now)
    {
        var taken = new TakenOrder(
            state.Pledge.Power!,
            order.Kind,
            order.System,
            order.SystemAddress,
            now,
            PowerplayCapability.CycleStart(now));

        return store.Take(state.Identity.FrontierId!, taken)
            ? ToolResult.Ok($"Taken: {order.Kind} {order.System}. {order.Reason}")
            : ToolResult.Error("The order could not be saved, so nothing was taken.");
    }
}
