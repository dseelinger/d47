using System.Globalization;
using D47.Core.Journal;
using D47.Core.Knowledge;

namespace D47.Core.Powerplay;

/// <summary>A kind of order, declared in rank order: the first outranks the rest.</summary>
public enum OrderKind
{
    Defend,
    Contest,
    Acquire,
    Undermine,
}

/// <summary>One thing the pledged Power needs done in one system, with the sentence that says why.</summary>
/// <param name="Rival">The leading other Power in a contest, or null.</param>
/// <param name="Read">When the data the order was read from was reported.</param>
/// <param name="OwnReading">Whether the data came from the Commander's own journal rather than the list.</param>
public sealed record PowerplayOrder(
    OrderKind Kind,
    string System,
    long SystemAddress,
    string Reason,
    string? Rival,
    DateTimeOffset Read,
    bool OwnReading)
{
    /// <summary>The Powerplay state of an Undermine order's system, as <see cref="PowerplayTiers"/> spells it; null for other kinds.</summary>
    public string? State { get; init; }
}

/// <summary>The Commander's own reading of the system they are in and when it was read.</summary>
public sealed record PowerplayReading(JournalLocation Location, DateTimeOffset Read);

/// <summary>Ranks the pledged Power's orders from Spansh's lists and the Commander's own reading.</summary>
public static class PowerplayOrders
{
    private sealed record Candidate(PowerplayOrder Order, double Measure, double? Distance, bool Falls = false);

    /// <summary>
    /// Defend, then Contest, then Acquire; within a kind by the order's own measure, then by system name.
    /// Within Defend, systems that end the cycle a tier lower come first, by reinforcement needed to recover.
    /// Undermine orders are the systems <paramref name="rivals"/> control, by control points that take them below zero.
    /// A record read before <paramref name="cycleStart"/>, or with no time, gives no order.
    /// </summary>
    public static IReadOnlyList<PowerplayOrder> Of(
        string? power,
        IReadOnlyList<PowerSystem> controlled,
        IReadOnlyList<PowerSystem> acquiring,
        PowerplayReading? own,
        DateTimeOffset cycleStart,
        IReadOnlyList<PowerSystem>? rivals = null)
    {
        ArgumentNullException.ThrowIfNull(controlled);
        ArgumentNullException.ThrowIfNull(acquiring);

        if (string.IsNullOrWhiteSpace(power))
        {
            return [];
        }

        var records = new Dictionary<string, (PowerSystem System, DateTimeOffset? Read, bool Own)>(StringComparer.OrdinalIgnoreCase);

        foreach (var system in controlled.Concat(acquiring).Concat(rivals ?? []))
        {
            records.TryAdd(system.Name, (system, system.UpdatedAt, false));
        }

        if (own?.Location.StarSystem is { Length: > 0 } here
            && (!records.TryGetValue(here, out var listed) || listed.Read is null || own.Read > listed.Read))
        {
            records[here] = (Reading(here, own.Location), own.Read, true);
        }

        var candidates = new List<Candidate>();

        foreach (var (system, read, isOwn) in records.Values)
        {
            if (read is not { } stamp || stamp < cycleStart)
            {
                continue;
            }

            var candidate = Defend(power, system, stamp, isOwn) ?? Acquiring(power, system, stamp, isOwn) ?? Undermine(power, system, stamp, isOwn);

            if (candidate is not null)
            {
                candidates.Add(candidate);
            }
        }

        return
        [
            .. candidates
                .OrderBy(entry => entry.Order.Kind)
                .ThenBy(entry => entry.Falls ? 0 : 1)
                .ThenBy(entry => entry.Measure)
                .ThenBy(entry => entry.Distance ?? double.MaxValue)
                .ThenBy(entry => entry.Order.System, StringComparer.OrdinalIgnoreCase)
                .Select(entry => entry.Order),
        ];
    }

    private static PowerSystem Reading(string name, JournalLocation location) => new(
        name,
        location.SystemAddress ?? 0,
        null,
        location.ControllingPower,
        location.PowerplayState,
        location.PowerplayStateControlProgress,
        location.PowerplayStateReinforcement,
        location.PowerplayStateUndermining,
        location.Powers,
        [.. location.PowerplayConflictProgress.Select(c => new PowerConflict(c.Power, c.Progress))],
        null);

    private static Candidate? Defend(string power, PowerSystem system, DateTimeOffset read, bool own)
    {
        if (!string.Equals(system.ControllingPower, power, StringComparison.OrdinalIgnoreCase)
            || system.Undermining is not { } undermining
            || undermining <= (system.Reinforcement ?? 0))
        {
            return null;
        }

        var lead = undermining - (system.Reinforcement ?? 0);
        var reason = $"Undermining leads reinforcement by {lead.ToString("N0", CultureInfo.InvariantCulture)} this cycle.";
        var outlook = PowerplayTiers.Outlook(system.State, system.ControlProgress);

        if (outlook is { Signed: < 0 })
        {
            var keep = $"About {Rounded(outlook.ReinforcementToZero)} control points of reinforcement keep it";
            var fall = outlook.State == PowerplayTiers.Exploited
                ? $"At these figures {power} loses it at the cycle end. {keep}."
                : $"At these figures it falls from {outlook.State} to {outlook.CycleEndState} at the cycle end. {keep} {outlook.State}.";

            return new Candidate(new PowerplayOrder(OrderKind.Defend, system.Name, system.SystemAddress, $"{reason} {fall}", null, read, own), outlook.ReinforcementToZero, system.Distance, true);
        }

        if (outlook is { UnderminingBelowZero: > 0 } && outlook.CycleEndState == outlook.State)
        {
            reason += $" At these figures it stays {outlook.State}; about {Rounded(outlook.UnderminingBelowZero)} more control points of undermining would drop it.";
        }

        return new Candidate(new PowerplayOrder(OrderKind.Defend, system.Name, system.SystemAddress, reason, null, read, own), -lead, system.Distance);
    }

    private static Candidate? Undermine(string power, PowerSystem system, DateTimeOffset read, bool own)
    {
        if (string.IsNullOrEmpty(system.ControllingPower)
            || string.Equals(system.ControllingPower, power, StringComparison.OrdinalIgnoreCase)
            || PowerplayTiers.Outlook(system.State, system.ControlProgress) is not { Signed: > 0 } outlook)
        {
            return null;
        }

        var rival = system.ControllingPower;
        var points = Rounded(outlook.UnderminingBelowZero);
        var reason = outlook.State == PowerplayTiers.Exploited
            ? $"{rival} controls it as an Exploited system. At these figures about {points} control points of undermining take it from {rival} at the cycle end."
            : $"{rival} controls it as a {outlook.State} system. At these figures about {points} control points of undermining drop it to {PowerplayTiers.Lower(outlook.State)} at the cycle end.";

        return new Candidate(new PowerplayOrder(OrderKind.Undermine, system.Name, system.SystemAddress, reason, rival, read, own) { State = outlook.State }, outlook.UnderminingBelowZero, system.Distance);
    }

    private static string Rounded(long points)
    {
        var unit = 1L;

        while (points / unit >= 100)
        {
            unit *= 10;
        }

        return ((points + unit - 1) / unit * unit).ToString("N0", CultureInfo.InvariantCulture);
    }

    private static Candidate? Acquiring(string power, PowerSystem system, DateTimeOffset read, bool own)
    {
        if (!string.IsNullOrEmpty(system.ControllingPower))
        {
            return null;
        }

        var ours = system.Conflicts
            .Where(c => string.Equals(c.Power, power, StringComparison.OrdinalIgnoreCase))
            .Select(c => c.Progress)
            .DefaultIfEmpty(0)
            .Max();

        if (ours <= 0)
        {
            return null;
        }

        var rival = system.Conflicts
            .Where(c => !string.Equals(c.Power, power, StringComparison.OrdinalIgnoreCase) && c.Progress > 0)
            .OrderByDescending(c => c.Progress)
            .ThenBy(c => c.Power, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault();

        var outlook = PowerConflictOutlook.Of(system.Conflicts.Where(c => c.Progress > 0))!;
        var mine = PowerConflictOutlook.Percent(ours);

        if (rival is null)
        {
            var alone = outlook.Outcome == ConflictOutcome.TakenByLeader
                ? PowerConflictOutlook.CycleEnd(outlook, false, true)
                : $"{power} is {mine} of the way to taking it. {PowerConflictOutlook.CycleEnd(outlook, false, true)}";
            var measure = ours >= 1 ? double.MaxValue : -ours;

            return new Candidate(new PowerplayOrder(OrderKind.Acquire, system.Name, system.SystemAddress, alone, null, read, own), measure, system.Distance);
        }

        var theirs = PowerConflictOutlook.Percent(rival.Progress);
        var gap = ours - rival.Progress;
        var reason = outlook.Outcome switch
        {
            ConflictOutcome.Unknown when gap == 0 && ours < 1 => $"{power} and {rival.Power} are level at {mine}.",
            ConflictOutcome.Unknown => $"{power} is at {mine} and {rival.Power} is at {theirs}.",
            ConflictOutcome.TakenByLeader when gap < 0 => $"{PowerConflictOutlook.CycleEnd(outlook, true, false)} {power} is at {mine}.",
            _ when gap > 0 => $"{power} leads {rival.Power}, {mine} to {theirs}. {PowerConflictOutlook.CycleEnd(outlook, false, true)}",
            _ => $"{rival.Power} leads {power}, {theirs} to {mine}. {PowerConflictOutlook.CycleEnd(outlook, false, false)}",
        };

        return new Candidate(new PowerplayOrder(OrderKind.Contest, system.Name, system.SystemAddress, reason, rival.Power, read, own), gap, system.Distance);
    }
}
