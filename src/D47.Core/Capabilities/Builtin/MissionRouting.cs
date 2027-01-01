using System.Globalization;
using System.Text;
using D47.Core.Callouts;
using D47.Core.Conversation;
using D47.Core.Journal;
using D47.Core.Knowledge;

namespace D47.Core.Capabilities.Builtin;

/// <summary>The route for every accepted mission, in words.</summary>
internal static class MissionRouting
{
    /// <summary>Works the route out, keeps it in <paramref name="routes"/> and describes it. The result names the route's page when one was kept.</summary>
    /// <param name="now">The time, or null to ignore expiry.</param>
    public static async Task<ToolResult> AnswerAsync(
        CommanderGameState? state,
        DateTimeOffset? now,
        ITradePlanService? trade,
        IStarSystemService? systems,
        MissionStopOffer? offer,
        MissionRouteBook? routes,
        CancellationToken cancellationToken)
    {
        offer?.Withdraw();

        if (await MissionRoutePlanner.PlanAsync(state, now, trade, systems, cancellationToken).ConfigureAwait(false) is not { } plan)
        {
            return ToolResult.Ok("There are no missions on your board.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        routes?.Record(plan, state!.Identity.FrontierId);

        var said = Describe(plan);

        if (offer is not null
            && plan.Stops.Count > 0
            && plan.Stops[0].System is var first
            && !string.Equals(first, plan.From, StringComparison.OrdinalIgnoreCase))
        {
            offer.Open(first);
            said += $"\nSay '{MissionStopOffer.FirstPhrase}' to set it in the galaxy map.";
        }

        var kept = routes is not null && plan.Stops.Count > 0 && plan.WorkedOutAt is not null;

        return ToolResult.Ok(said) with { Page = kept ? PageRef.MissionRoute : null };
    }

    public static string Describe(MissionRoutePlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);

        var said = new StringBuilder($"You have {MissionsCapability.Number(plan.Missions)} mission{(plan.Missions == 1 ? string.Empty : "s")}");

        if (plan.Stops.Count == 0)
        {
            said.AppendLine(", and no stop I can put on a route.");
        }
        else
        {
            said.Append($", {plan.Stops.Count} stop{(plan.Stops.Count == 1 ? string.Empty : "s")}");
            said.AppendLine(plan.Measured
                ? $", {Total(plan.Stops)}. In flying order:"
                : ". Distances are not available, so the stops are listed by expiry:");
        }

        for (var index = 0; index < plan.Stops.Count; index++)
        {
            said.AppendLine($"  {index + 1}. {Stop(plan.Stops[index], plan.Measured)}.");
        }

        if (plan.Late.Count > 0)
        {
            said.AppendLine($"Expected late, at {MinutesPerJump} minutes a jump: {Titles(plan.Late.Select(mission => mission.Title))}.");
        }

        if (plan.Measured && !plan.Exact)
        {
            said.AppendLine(plan.Stops.Count > MissionOrder.ExactLimit
                ? $"With more than {MissionOrder.ExactLimit} stops I do not compare every order, so a shorter one may exist."
                : "There were too many orders to compare them all, so a shorter one may exist.");
        }

        if (plan.Measured && !plan.AllowsForExpiry)
        {
            said.AppendLine("I don't know your ship's jump range, so the order does not allow for expiry.");
        }

        if (plan.Measured && plan.AllowsForExpiry && plan.OwnWork.Count > 0)
        {
            said.AppendLine($"The time I allow is {MinutesPerJump} minutes a jump, and leaves out the work itself for: {Titles(plan.OwnWork.Select(mission => mission.Title))}.");
        }

        DescribeHold(said, plan);
        DescribeMissing(said, plan);

        return said.ToString().TrimEnd();
    }

    private static string MinutesPerJump => MissionCallout.TimePerJump.TotalMinutes.ToString("0", CultureInfo.InvariantCulture);

    private static void DescribeHold(StringBuilder said, MissionRoutePlan plan)
    {
        if (!plan.CapacityKnown)
        {
            said.AppendLine("I don't know your ship's cargo capacity, so the route does not allow for the size of your hold.");
        }

        if (!plan.HoldRead)
        {
            said.AppendLine("I have not read your cargo hold yet, so the route does not allow for the space in it or for cargo you already have.");
        }

        if (Gaps(plan, MissionGap.NoFreeHold) is { Count: > 0 } cramped)
        {
            said.AppendLine($"You have no free hold space, so I left out the cargo you still have to buy or load: {Cargo(cramped)}. Ask again when there is room.");
        }
    }

    private static void DescribeMissing(StringBuilder said, MissionRoutePlan plan)
    {
        if (Gaps(plan, MissionGap.MarketsUnavailable) is { Count: > 0 } unpriced)
        {
            said.AppendLine($"I could not look the markets up, so these purchases are missing: {Cargo(unpriced)}.");
        }

        var unsold = Gaps(plan, MissionGap.NotSold);
        var scarce = Gaps(plan, MissionGap.NotEnoughSold);

        if (unsold.Count > 0)
        {
            said.AppendLine($"No market in range sells: {Cargo(unsold)}.");
        }

        if (scarce.Count > 0)
        {
            said.AppendLine($"The markets in range do not have enough, and are short by: {Cargo(scarce)}.");
        }

        if (plan.LargePadOnly && unsold.Count + scarce.Count > 0)
        {
            said.AppendLine("I only counted stations with a large pad, which your ship needs.");
        }

        if (Gaps(plan, MissionGap.NoLoadingStation) is { Count: > 0 } unloaded)
        {
            said.AppendLine($"The journal has not shown which station to load at, so I left out: {Cargo(unloaded)}.");
        }

        if (plan.NoHandIn.Count > 0)
        {
            said.AppendLine($"The journal has not shown which station to return to, so the hand-in is left out for: {Titles(plan.NoHandIn.Select(mission => mission.Title))}.");
        }

        LeftOut(MissionGap.NoAccept, "Left out, because the journal has not shown the mission being accepted");
        LeftOut(MissionGap.NoDestination, "Left out, because the journal has not shown a destination");
        LeftOut(MissionGap.Expired, "Left out, because they have expired");

        void LeftOut(MissionGap reason, string because)
        {
            if (plan.LeftOut.Where(mission => mission.Reason == reason).ToList() is { Count: > 0 } missions)
            {
                said.AppendLine($"{because}: {Titles(missions.Select(mission => mission.Title))}.");
            }
        }
    }

    private static List<MissionShortfall> Gaps(MissionRoutePlan plan, MissionGap reason) => [.. plan.Short.Where(part => part.Reason == reason)];

    /// <summary>The tonnes of each commodity with the missions they are for.</summary>
    private static string Cargo(IEnumerable<MissionShortfall> parts) =>
        string.Join(", ", parts.Select(part => $"{Tonnes(part.Tonnes)} {part.Commodity} for {part.Title}"));

    private static string Stop(MissionRouteStop stop, bool measured)
    {
        var place = stop.Station is { } station ? $"{station} ({stop.System})" : stop.System;
        var distance = !measured ? string.Empty : stop.Distance is { } ly ? $", {LightYears(ly)}" : ", distance unknown";
        var work = stop.Work.GroupBy(line => line.Kind).ToList();

        if (work.Count == 1)
        {
            var heading = work[0].Key switch
            {
                MissionWork.GoTo => "Go to",
                MissionWork.See => "See the sights at",
                MissionWork.HandIn => stop.Station is null ? "Go to" : "Hand in at",
                MissionWork.Load => "Load at",
                _ => "Buy at",
            };

            return $"{heading} {place}{distance}: {string.Join(", ", Items(work[0]))}";
        }

        return $"Stop at {place}{distance}: " + string.Join("; ", work.Select(lines => lines.Key switch
        {
            MissionWork.GoTo => "do the work for",
            MissionWork.See => "see the sights for",
            MissionWork.HandIn => "hand in",
            MissionWork.Load => "load",
            _ => "buy",
        }
        + $" {string.Join(", ", Items(lines))}"));
    }

    /// <summary>The missions by title, then the cargo with the lines of one commodity added together.</summary>
    private static IEnumerable<string> Items(IEnumerable<MissionWorkLine> lines)
    {
        var all = lines.ToList();

        return all
            .Where(line => line.Commodity is null)
            .Select(line => line.Title!)
            .Concat(all
                .Where(line => line.Commodity is not null)
                .GroupBy(line => (line.Symbol, line.UnitPrice))
                .Select(group => (group.First().Commodity, group.Key.UnitPrice, group.First().Kind, Tonnes: group.Sum(line => line.Tonnes), Owed: group.Sum(line => line.Owed)))
                .Select(cargo => cargo.Kind switch
                {
                    MissionWork.Buy => $"{Tonnes(cargo.Tonnes)} {cargo.Commodity} at {cargo.UnitPrice.ToString("N0", CultureInfo.InvariantCulture)} cr",
                    MissionWork.HandIn when cargo.Owed > cargo.Tonnes => $"{cargo.Tonnes.ToString("N0", CultureInfo.InvariantCulture)} of {Tonnes(cargo.Owed)} {cargo.Commodity}",
                    _ => $"{Tonnes(cargo.Tonnes)} {cargo.Commodity}",
                }));
    }

    private static string Titles(IEnumerable<string> titles) => string.Join(", ", titles);

    private static string Tonnes(int value) => $"{value.ToString("N0", CultureInfo.InvariantCulture)} tonne{(value == 1 ? string.Empty : "s")}";

    private static string Total(IReadOnlyList<MissionRouteStop> stops)
    {
        var known = stops.Sum(stop => stop.Distance ?? 0);

        return stops.All(stop => stop.Distance is not null) ? LightYears(known)
            : stops.All(stop => stop.Distance is null) ? "distance unknown"
            : $"at least {LightYears(known)}";
    }

    private static string LightYears(double distance) => $"{distance.ToString("N1", CultureInfo.InvariantCulture)} ly";
}
