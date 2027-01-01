using System.Text.Json.Serialization;
using D47.Core.Journal;
using D47.Core.Persona;

namespace D47.Core.Knowledge;

/// <summary>A Commander's last optimum route and the work done on it since.</summary>
public sealed record MissionRoute
{
    public string FrontierId { get; init; } = string.Empty;

    /// <summary>The route as it was answered, with its work ticked and without the lines of missions that failed or were abandoned.</summary>
    public MissionRoutePlan Plan { get; init; } = new();

    /// <summary>Whether the missions are no longer the ones the route was worked out for; completing one does not set it.</summary>
    public bool MissionsChanged { get; init; }

    /// <summary>The missions on the route that were completed after it was worked out.</summary>
    public IReadOnlyList<long> Completed { get; init; } = [];

    /// <summary>The time of the last journal event that changed this, or null where none has.</summary>
    public DateTimeOffset? CountedAt { get; init; }

    /// <summary>The index of the first stop not done, or null when all are.</summary>
    [JsonIgnore]
    public int? NextIndex
    {
        get
        {
            for (var index = 0; index < Plan.Stops.Count; index++)
            {
                if (!Plan.Stops[index].IsDone)
                {
                    return index;
                }
            }

            return null;
        }
    }

    /// <summary>The first stop not done, or null when all are.</summary>
    [JsonIgnore]
    public MissionRouteStop? Next => NextIndex is { } index ? Plan.Stops[index] : null;

    /// <summary>Whether the event is of a kind that can change a route.</summary>
    internal static bool Reads(JournalEvent journalEvent) => journalEvent.Kind switch
    {
        "MarketBuy" or "CargoDepot" => true,
        "MissionAccepted" or "MissionRedirected" or "MissionCompleted" or "MissionFailed" or "MissionAbandoned" => true,
        "Missions" => !journalEvent.InOperation,
        "DataScanned" => !journalEvent.InOperation && GuardianCores.IsTouristBeaconScan(journalEvent),
        _ => false,
    };

    /// <summary>The route after the event, or this same instance where the event changes nothing.</summary>
    /// <param name="system">The system the Commander was in, or null when that is not known.</param>
    internal MissionRoute Apply(JournalEvent journalEvent, string? system)
    {
        if (!Reads(journalEvent))
        {
            return this;
        }

        var mission = journalEvent.Long("MissionID");

        var after = journalEvent.Kind switch
        {
            "MarketBuy" => Bought(journalEvent),
            "CargoDepot" when mission is { } id => Moved(journalEvent, id),
            "DataScanned" when system is not null => Seen(system),
            "MissionAccepted" => Changed(),
            "MissionRedirected" when mission is { } id => Redirected(journalEvent, id),
            "MissionCompleted" when mission is { } id => Finished(id),
            "MissionFailed" or "MissionAbandoned" when mission is { } id => Without(id),
            "Missions" => Listed(journalEvent),
            _ => this,
        };

        return ReferenceEquals(after, this)
            ? this
            : after with { CountedAt = CountedAt > journalEvent.Timestamp ? CountedAt : journalEvent.Timestamp };
    }

    private MissionRoute Bought(JournalEvent journalEvent) =>
        JournalJson.Symbol(journalEvent.String("Type")) is { } symbol
            ? Filled(journalEvent.Int("Count") ?? 0, line => line.Kind == MissionWork.Buy && line.Symbol == symbol)
            : this;

    private MissionRoute Moved(JournalEvent journalEvent, long id)
    {
        MissionWork? kind = journalEvent.String("UpdateType") switch
        {
            "Collect" => MissionWork.Load,
            "Deliver" => MissionWork.HandIn,
            _ => null,
        };
        var symbol = JournalJson.Symbol(journalEvent.String("CargoType"));

        return Filled(
            journalEvent.Int("Count") ?? 0,
            line => line.Kind == kind && line.MissionId == id && (symbol is null || line.Symbol == symbol));
    }

    private MissionRoute Seen(string system) => WithLines((stop, line) =>
        line.Kind == MissionWork.See && !line.Done && string.Equals(stop.System, system, StringComparison.OrdinalIgnoreCase)
            ? line with { Done = true }
            : line);

    private MissionRoute Redirected(JournalEvent journalEvent, long id)
    {
        if (!IsOnRoute(id))
        {
            return this;
        }

        var after = WithLines((_, line) =>
            line.MissionId == id && !line.Done && line.Kind is (MissionWork.GoTo or MissionWork.See)
                ? line with { Done = true }
                : line);
        var system = Mission.SystemsIn(journalEvent.String("NewDestinationSystem")).FirstOrDefault();
        var station = journalEvent.String("NewDestinationStation") is { Length: > 0 } named ? named : null;

        return Plan.Stops.Any(stop => IsAt(stop, system, station) && stop.Work.Any(line => line.Kind == MissionWork.HandIn && line.MissionId == id))
            ? after
            : after.Changed();
    }

    private MissionRoute Finished(long id) =>
        !IsOnRoute(id) || Completed.Contains(id)
            ? this
            : WithLines((_, line) => line.MissionId == id && !line.Done ? line with { Done = true } : line) with
            {
                Completed = [.. Completed, id],
            };

    private MissionRoute Without(long id)
    {
        if (!IsOnRoute(id))
        {
            return this;
        }

        var stops = new List<MissionRouteStop>();
        var removed = false;

        foreach (var stop in Plan.Stops)
        {
            List<MissionWorkLine> work = [.. stop.Work.Where(line => line.MissionId != id)];

            if (work.Count > 0)
            {
                // The distance was measured from a stop that is no longer before this one.
                stops.Add(stop with { Work = work, Distance = removed ? null : stop.Distance });
            }

            removed = work.Count == 0;
        }

        return Changed() with { Plan = Plan with { Stops = stops } };
    }

    /// <summary>Compares the live missions listed at login with the ones this was worked out for.</summary>
    private MissionRoute Listed(JournalEvent journalEvent)
    {
        var live = journalEvent.Items("Active").Select(entry => entry.Long("MissionID")).OfType<long>().ToHashSet();
        var routed = Plan.Stops.SelectMany(stop => stop.Work).Select(line => line.MissionId).OfType<long>().ToHashSet();
        var known = routed.Concat(Plan.LeftOut.Select(mission => mission.Id)).Concat(Completed).ToHashSet();

        return routed.Except(Completed).All(live.Contains) && live.All(known.Contains) ? this : Changed();
    }

    private MissionRoute Changed() => MissionsChanged ? this : this with { MissionsChanged = true };

    private bool IsOnRoute(long id) => Plan.Stops.Any(stop => stop.Work.Any(line => line.MissionId == id));

    private static bool IsAt(MissionRouteStop stop, string? system, string? station) =>
        (system is null || string.Equals(stop.System, system, StringComparison.OrdinalIgnoreCase))
        && (station is null || string.Equals(stop.Station, station, StringComparison.OrdinalIgnoreCase));

    /// <summary>Shares tonnes out over the open cargo lines that take them, in stop order.</summary>
    private MissionRoute Filled(int tonnes, Func<MissionWorkLine, bool> takes) => WithLines((_, line) =>
    {
        if (tonnes <= 0 || line.Done || line.Tonnes <= 0 || !takes(line))
        {
            return line;
        }

        var taken = Math.Min(tonnes, line.Tonnes - line.DoneTonnes);
        tonnes -= taken;

        return line with { DoneTonnes = line.DoneTonnes + taken, Done = line.DoneTonnes + taken >= line.Tonnes };
    });

    /// <summary>This with each line replaced, called in stop order; this same instance where every line came back unchanged.</summary>
    private MissionRoute WithLines(Func<MissionRouteStop, MissionWorkLine, MissionWorkLine> change)
    {
        var changed = false;
        var stops = Plan.Stops.Select(stop => stop with { Work = [.. stop.Work.Select(line => Replace(stop, line))] }).ToList();

        return changed ? this with { Plan = Plan with { Stops = stops } } : this;

        MissionWorkLine Replace(MissionRouteStop stop, MissionWorkLine line)
        {
            var after = change(stop, line);
            changed |= !ReferenceEquals(after, line);

            return after;
        }
    }
}
