using System.Collections.Concurrent;
using D47.Core.Journal;
using D47.Core.Knowledge;
using Microsoft.Extensions.Logging;

namespace D47.Core.Callouts;

/// <summary>
/// Whether the fuel in the tank reaches the end of the plotted route or a place to refuel on it, for a
/// ship with a Fuel Scoop and a ship without one. For a ship without one, the line names a station to refuel
/// at when the star-system service knows one in reach.
/// </summary>
/// <param name="logger">
/// Where to say that neither the journal nor the remembered loadouts can describe the ship (#337).
/// </param>
public sealed class FuelReachCallout(ILogger? logger = null) : ICallout
{
    public const string Key = "fuel.reach";

    /// <summary>Shares the fuel toggle with <see cref="FuelCallout"/>.</summary>
    public string Id => "fuel";

    /// <summary>Shorter than a jump, so the warning on the last jump is not dropped by the engine.</summary>
    private static readonly TimeSpan ReachCooldown = TimeSpan.FromSeconds(20);

    /// <summary>The longest the warning waits for the station lookups.</summary>
    internal static readonly TimeSpan LookupWait = TimeSpan.FromSeconds(4);

    private const int LookupsAtOnce = 4;

    /// <summary>Spansh's name for refuelling in a station's services.</summary>
    private const string RefuelService = "Refuel";

    private const string Replot = "Replot through a station to refuel";

    /// <summary>The service to ask, or null when there is none.</summary>
    public Func<IStarSystemService?> StarSystems { get; set; } = () => null;

    /// <summary>Starts the lookup off the tick thread; must return without waiting for it.</summary>
    public Action<Func<Task>> Dispatch { get; set; } = work => _ = Task.Run(work);

    /// <summary>A system the fuel reaches and the jumps to it.</summary>
    private sealed record Candidate(RouteHop Hop, int Jumps);

    /// <summary>One system's answer: its nearest usable station, or null when it has none or the lookup failed.</summary>
    private sealed record Answer(string? Station, bool Failed);

    /// <summary>The systems asked about for one route and ship. <see cref="Answers"/> is written by the lookups and read on the tick.</summary>
    private sealed record Lookup(IReadOnlyList<RouteHop> Hops, int? Ship, PadSize Pad)
    {
        private volatile bool _abandoned;

        /// <summary>Set once another route or ship is looked up; the systems not yet requested are then skipped.</summary>
        public bool Abandoned
        {
            get => _abandoned;
            set => _abandoned = value;
        }

        public HashSet<long> Asked { get; } = [];

        public ConcurrentDictionary<long, Answer> Answers { get; } = new();
    }

    /// <summary>A warning waiting for its lookups, said only while the system, route, ship and jumps left are unchanged.</summary>
    private sealed record Pending(
        string System,
        int JumpsLeft,
        string Shortfall,
        IReadOnlyList<Candidate> Candidates,
        Lookup Lookup,
        DateTimeOffset Deadline);

    private Lookup? _lookup;

    private Pending? _pending;

    /// <summary>Fuel actually burned on the jumps seen this session in the ship being flown.</summary>
    private double _fuelBurned;

    private int _jumpsBurned;

    private int? _burnedBy;

    /// <summary>The system, destination and ship last evaluated, so the answer is worked out once for each.</summary>
    private (string System, string Destination, int? Ship)? _evaluated;

    /// <summary>The route and ship last warned about, and the jumps left when it was said; null once the shortfall clears.</summary>
    private (string Destination, int? Ship, int JumpsLeft)? _warned;

    public IEnumerable<Announcement> Examine(CalloutContext context)
    {
        var shipId = context.State?.FlownShip.ShipId;

        // A different ship burns fuel at a different rate.
        if (shipId is not null && shipId != _burnedBy)
        {
            _burnedBy = shipId;
            _fuelBurned = 0;
            _jumpsBurned = 0;
        }

        // Folded even while priming.
        foreach (var journalEvent in context.Events)
        {
            if (journalEvent.Kind == "FSDJump" && journalEvent.Double("FuelUsed") is { } used and > 0)
            {
                _fuelBurned += used;
                _jumpsBurned++;
            }
        }

        if (context.IsPriming ||
            _jumpsBurned == 0 ||
            context.State is not { } state ||
            state.Location.StarSystem is not { } current ||
            !context.Route.IsPlotted ||
            context.LiveRoute is { Changed: true })
        {
            DropPending();
            yield break;
        }

        var status = context.Status;

        if (!status.IsKnown || !status.InShip || status.FuelMain is not { } fuel)
        {
            DropPending();
            yield break;
        }

        var destination = context.Route.Hops[^1].StarSystem;
        var perJump = _fuelBurned / _jumpsBurned;
        var jumpsLeft = (int)Math.Floor(fuel / perJump);

        if (_pending is { } pending)
        {
            if (string.Equals(pending.System, current, StringComparison.OrdinalIgnoreCase) &&
                pending.Lookup.Ship == shipId &&
                pending.JumpsLeft == jumpsLeft &&
                SameRoute(pending.Lookup.Hops, context.Route.Hops))
            {
                if (Advice(pending, context.Now) is { } advice)
                {
                    _pending = null;
                    _warned = (destination, shipId, pending.JumpsLeft);

                    yield return Warning($"{pending.Shortfall}. {advice}.");
                }

                yield break;
            }

            DropPending();
        }

        if (_evaluated is { } done &&
            string.Equals(done.System, current, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(done.Destination, destination, StringComparison.OrdinalIgnoreCase) &&
            done.Ship == shipId)
        {
            yield break;
        }

        _evaluated = (current, destination, shipId);

        var ahead = context.Route.Ahead(current);

        // Positive evidence only: an unread loadout is spoken to as a ship that can scoop.
        var scoopless = ahead.Count > jumpsLeft &&
            state.Fitted(ShipLoadout.FuelScoop, FlownShipLoadout.Asked(context.Events, "the plotted route"), logger) is false;
        var scoopableAt = FirstScoopable(ahead);

        // Reaching the hop at index i takes i + 1 jumps.
        var refuelInReach = ahead.Count <= jumpsLeft || (!scoopless && scoopableAt >= 0 && scoopableAt < jumpsLeft);

        if (refuelInReach)
        {
            _warned = null;
            yield break;
        }

        // Once per route and ship, and again for the last jump the fuel covers.
        if (_warned is { } warned &&
            string.Equals(warned.Destination, destination, StringComparison.OrdinalIgnoreCase) &&
            warned.Ship == shipId &&
            !(jumpsLeft < warned.JumpsLeft && jumpsLeft <= 1))
        {
            yield break;
        }

        var reach = jumpsLeft == 0
            ? "there is not enough fuel for another jump"
            : $"there is fuel for {Jumps(jumpsLeft)}";

        var spent = $"Fuel warning. At {perJump:0.##} tonnes a jump {reach}";

        if (scoopless)
        {
            var shortfall = $"{spent}, and the route has {Jumps(ahead.Count)} left";

            if (jumpsLeft > 0 &&
                StarSystems() is { } service &&
                PadTooSmallCallout.NeededPad(state.FlownShip.Type) is { } pad)
            {
                var candidates = InOrderOfPreference(ahead, jumpsLeft);

                _pending = new Pending(
                    current,
                    jumpsLeft,
                    shortfall,
                    candidates,
                    Ask(service, candidates, context.Route.Hops, shipId, pad),
                    context.Now + LookupWait);

                yield break;
            }

            _warned = (destination, shipId, jumpsLeft);

            yield return Warning($"{shortfall}. {Replot}.");
            yield break;
        }

        _warned = (destination, shipId, jumpsLeft);

        var refuel = scoopableAt >= 0
            ? $"the nearest scoopable star on the route is {Jumps(scoopableAt + 1)} away. Refuel or replot"
            : "no star on the rest of the route is known to be scoopable. Refuel or replot";

        yield return Warning($"{spent}, and {refuel}.");
    }

    private static Announcement Warning(string text) =>
        new(Key, text, CalloutUrgency.Urgent) { Cooldown = ReachCooldown };

    /// <summary>Forgets the waiting warning, so the shortfall is worked out again on the next tick that allows it.</summary>
    private void DropPending()
    {
        if (_pending is not null)
        {
            _pending = null;
            _evaluated = null;
        }
    }

    private static bool SameRoute(IReadOnlyList<RouteHop> left, IReadOnlyList<RouteHop> right) =>
        ReferenceEquals(left, right) ||
        left.Select(hop => hop.StarSystem).SequenceEqual(right.Select(hop => hop.StarSystem), StringComparer.OrdinalIgnoreCase);

    /// <summary>The systems the fuel reaches: furthest first with a jump in reserve, then the one at the limit of the fuel.</summary>
    private static List<Candidate> InOrderOfPreference(IReadOnlyList<RouteHop> ahead, int jumpsLeft)
    {
        var inReach = ahead.Take(jumpsLeft).Select((hop, index) => new Candidate(hop, index + 1)).ToList();

        return
        [
            .. inReach.Where(candidate => candidate.Jumps < jumpsLeft).OrderByDescending(candidate => candidate.Jumps),
            .. inReach.Where(candidate => candidate.Jumps == jumpsLeft),
        ];
    }

    /// <summary>What to do about the shortfall, or null while an answer that decides it is still to come.</summary>
    private static string? Advice(Pending pending, DateTimeOffset now)
    {
        foreach (var candidate in pending.Candidates)
        {
            if (candidate.Hop.SystemAddress is not { } address)
            {
                return Replot;
            }

            if (!pending.Lookup.Answers.TryGetValue(address, out var answer))
            {
                return now >= pending.Deadline ? Replot : null;
            }

            if (answer.Failed)
            {
                return Replot;
            }

            if (answer.Station is { } station)
            {
                var spare = candidate.Jumps == pending.JumpsLeft ? ", with no fuel to spare" : string.Empty;

                return $"Refuel at {station} in {candidate.Hop.StarSystem}, {Jumps(candidate.Jumps)} ahead{spare}";
            }
        }

        return $"No station ahead on the route within reach is known to refuel. {Replot}";
    }

    /// <summary>Looks up each candidate not yet asked about for this route and ship.</summary>
    private Lookup Ask(
        IStarSystemService service,
        IReadOnlyList<Candidate> candidates,
        IReadOnlyList<RouteHop> hops,
        int? ship,
        PadSize pad)
    {
        if (_lookup is not { } lookup || lookup.Ship != ship || lookup.Pad != pad || !SameRoute(lookup.Hops, hops))
        {
            _lookup?.Abandoned = true;
            lookup = _lookup = new Lookup(hops, ship, pad);
        }

        var addresses = new ConcurrentQueue<long>(
            candidates.Select(candidate => candidate.Hop.SystemAddress).OfType<long>().Where(lookup.Asked.Add));

        if (!addresses.IsEmpty)
        {
            Dispatch(() => Task.WhenAll(Enumerable.Range(0, LookupsAtOnce).Select(_ => LookUpEach(service, lookup, addresses))));
        }

        return lookup;
    }

    private async Task LookUpEach(IStarSystemService service, Lookup lookup, ConcurrentQueue<long> addresses)
    {
        while (!lookup.Abandoned && addresses.TryDequeue(out var address))
        {
            await LookUp(service, lookup, address).ConfigureAwait(false);
        }
    }

    private async Task LookUp(IStarSystemService service, Lookup lookup, long address)
    {
        try
        {
            var profile = await service.ProfileAsync(address, CancellationToken.None).ConfigureAwait(false);
            lookup.Answers[address] = new Answer(NearestRefuel(profile, lookup.Pad), Failed: false);
        }
        catch (Exception ex)
        {
            logger?.LogWarning(ex, "Could not read the galaxy record of system {SystemAddress} to find a station to refuel at", address);
            lookup.Answers[address] = new Answer(null, Failed: true);
        }
    }

    /// <summary>The station nearest the arrival star that refuels and has a pad the ship fits, fleet carriers left out.</summary>
    private static string? NearestRefuel(StarSystemProfile? profile, PadSize pad) =>
        profile?.Stations
            .Where(station => station.Kind != StationKind.FleetCarrier &&
                station.LargestPad >= pad &&
                station.Services.Contains(RefuelService, StringComparer.OrdinalIgnoreCase))
            .OrderBy(station => station.DistanceToArrival ?? double.MaxValue)
            .FirstOrDefault()?.Name;

    private static int FirstScoopable(IReadOnlyList<RouteHop> ahead)
    {
        for (var index = 0; index < ahead.Count; index++)
        {
            if (ahead[index].Scoopable is true)
            {
                return index;
            }
        }

        return -1;
    }

    private static string Jumps(int count) => count == 1 ? "1 jump" : $"{count} jumps";
}
