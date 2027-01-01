using System.Text.Json;
using System.Text.Json.Serialization;
using D47.Core.Journal;
using D47.Core.Storage;
using Microsoft.Extensions.Logging;

namespace D47.Core.Knowledge;

/// <summary>Which planner produced a plan.</summary>
public enum RoutePlanKind
{
    /// <summary>A jump route between two systems.</summary>
    Jump,

    /// <summary>A Road to Riches loop.</summary>
    Riches,

    /// <summary>A chain of buy-and-sell stops.</summary>
    Trade,

    /// <summary>A circuit of systems with surveyed biology.</summary>
    Exobiology,

    /// <summary>A fleet carrier's jumps and the tritium they burn.</summary>
    Carrier,

    /// <summary>The stations that sell what a ship plan still needs.</summary>
    Outfitting,
}

/// <summary>The last plan of one kind, as it was answered (Phase 37, "One last plan").</summary>
public sealed record StoredRoutePlan
{
    public RoutePlanKind Kind { get; init; }

    /// <summary>The Commander the plan belongs to; null on a plan saved before plans were per Commander.</summary>
    public string? FrontierId { get; init; }

    /// <summary>When it was worked out.</summary>
    public DateTimeOffset PlottedAt { get; init; }

    /// <summary>When the plan was copied from a saved route to be followed; null on any other plan.</summary>
    public DateTimeOffset? FollowedAt { get; init; }

    /// <summary>When this became the live plan of its kind; journal events before it do not move the plan.</summary>
    [JsonIgnore]
    public DateTimeOffset LiveSince => FollowedAt ?? PlottedAt;

    /// <summary>
    /// What the Commander asked for, in their terms — "Sol to Colonia", "50,000,000 credits over 5
    /// hops".
    /// </summary>
    public string Headline { get; init; } = string.Empty;

    public PlottedRoute? Jump { get; init; }

    public RichesRoute? Riches { get; init; }

    public TradeRoute? Trade { get; init; }

    public ExobiologyRoute? Exobiology { get; init; }

    public CarrierRoute? Carrier { get; init; }

    public OutfittingRoute? Outfitting { get; init; }

    /// <summary>The carrier a <see cref="RoutePlanKind.Carrier"/> plan was plotted for.</summary>
    public long? CarrierId { get; init; }

    /// <summary>When the carrier management reading a <see cref="RoutePlanKind.Carrier"/> plan used was taken.</summary>
    public DateTimeOffset? CarrierStatsSeenAt { get; init; }

    /// <summary>The furthest stop the Commander has reached, as an index into the plan's own stop list.</summary>
    public int? Reached { get; init; }

    /// <summary>The item texts of an <see cref="RoutePlanKind.Outfitting"/> plan that the Commander has bought.</summary>
    public IReadOnlyList<string> Bought { get; init; } = [];
}

/// <summary>
/// The last plan each planner produced for each Commander, shared by every path that can ask for one
/// (Phase 37, "One last plan, shared by the voice and the panel").
/// </summary>
/// <param name="shown">The shown Commander's Frontier ID; used where a caller names no Commander.</param>
public sealed class RoutePlanBook(
    string path,
    IFileSystem files,
    ILogger<RoutePlanBook> logger,
    Func<string?>? shown = null)
{
    private static readonly JsonSerializerOptions Json = StoreJson.KeepingNulls;

    private readonly Lock _gate = new();

    /// <summary>Held for the file write; never taken while holding <see cref="_gate"/>.</summary>
    private readonly Lock _writeGate = new();

    private readonly Dictionary<(string? FrontierId, RoutePlanKind Kind), StoredRoutePlan> _plans = [];

    /// <summary>Bumped under <see cref="_gate"/> for each change that needs saving.</summary>
    private long _version;

    /// <summary>The newest version on disk, under <see cref="_writeGate"/>.</summary>
    private long _written;

    /// <summary>Raised when a plan is recorded, whoever recorded it — the model's path or a panel.</summary>
    public event Action? Changed;

    /// <summary>The last plan of a kind for a Commander (the shown one by default), or null if none has been made.</summary>
    public StoredRoutePlan? Last(RoutePlanKind kind, string? frontierId = null)
    {
        var owner = frontierId ?? shown?.Invoke();
        StoredRoutePlan? plan;
        StoredRoutePlan[] snapshot = [];
        long version = 0;
        var claimed = false;

        lock (_gate)
        {
            if (Claim(owner))
            {
                snapshot = [.. _plans.Values];
                version = ++_version;
                claimed = true;
            }

            plan = _plans.GetValueOrDefault((owner, kind));
        }

        if (claimed)
        {
            Save(snapshot, version);
        }

        return plan;
    }

    /// <summary>
    /// The last plan of each kind stored under <paramref name="frontierId"/>, in kind order. Claims nothing
    /// and writes nothing, unlike <see cref="Last"/>.
    /// </summary>
    public IReadOnlyList<StoredRoutePlan> PlansOf(string frontierId)
    {
        lock (_gate)
        {
            return
            [
                .. _plans
                    .Where(entry => string.Equals(entry.Key.FrontierId, frontierId, StringComparison.Ordinal))
                    .OrderBy(entry => entry.Key.Kind)
                    .Select(entry => entry.Value),
            ];
        }
    }

    /// <summary>The systems named by each kind's last plan: a jump's ends and waypoints, then the riches and trade stops.</summary>
    public IEnumerable<string?> Systems()
    {
        foreach (var kind in Enum.GetValues<RoutePlanKind>())
        {
            if (Last(kind) is not { } plan)
            {
                continue;
            }

            if (plan.Jump is { } jump)
            {
                yield return jump.Origin;
                yield return jump.Destination;

                foreach (var waypoint in jump.Waypoints)
                {
                    yield return waypoint.System;
                }
            }

            foreach (var stop in plan.Riches?.Stops ?? [])
            {
                yield return stop.System;
            }

            foreach (var stop in plan.Trade?.Stops ?? [])
            {
                yield return stop.System;
            }
        }
    }

    /// <summary>
    /// Gives plans saved without a Frontier ID to <paramref name="owner"/>, the first Commander to ask.
    /// Call under <see cref="_gate"/>; true when anything moved.
    /// </summary>
    private bool Claim(string? owner)
    {
        if (owner is null)
        {
            return false;
        }

        var moved = false;

        foreach (var key in _plans.Keys.Where(key => key.FrontierId is null).ToArray())
        {
            var plan = _plans[key];

            _plans.Remove(key);
            moved = true;

            _plans.TryAdd((owner, key.Kind), plan with { FrontierId = owner });
        }

        return moved;
    }

    public void Record(PlottedRoute route, string headline, DateTimeOffset at, string? frontierId = null) =>
        Keep(new StoredRoutePlan
        {
            Kind = RoutePlanKind.Jump,
            FrontierId = frontierId,
            PlottedAt = at,
            Headline = headline,
            Jump = route,
        });

    public void Record(RichesRoute route, string headline, DateTimeOffset at, string? frontierId = null) =>
        Keep(new StoredRoutePlan
        {
            Kind = RoutePlanKind.Riches,
            FrontierId = frontierId,
            PlottedAt = at,
            Headline = headline,
            Riches = route,
        });

    public void Record(ExobiologyRoute route, string headline, DateTimeOffset at, string? frontierId = null) =>
        Keep(new StoredRoutePlan
        {
            Kind = RoutePlanKind.Exobiology,
            FrontierId = frontierId,
            PlottedAt = at,
            Headline = headline,
            Exobiology = route,
        });

    public void Record(
        OutfittingRoute route,
        string headline,
        DateTimeOffset at,
        string? currentSystem = null,
        string? frontierId = null) =>
        Keep(new StoredRoutePlan
        {
            Kind = RoutePlanKind.Outfitting,
            FrontierId = frontierId,
            PlottedAt = at,
            Headline = headline,
            Outfitting = route,
            Reached = route.Stops.Count > 0 &&
                      string.Equals(route.Stops[0].System, currentSystem, StringComparison.OrdinalIgnoreCase)
                ? 0
                : null,
        });

    public void Record(
        CarrierRoute route,
        long? carrierId,
        string headline,
        DateTimeOffset at,
        DateTimeOffset? statsSeenAt = null,
        string? frontierId = null) =>
        Keep(new StoredRoutePlan
        {
            Kind = RoutePlanKind.Carrier,
            FrontierId = frontierId,
            PlottedAt = at,
            Headline = headline,
            Carrier = route,
            CarrierId = carrierId,
            CarrierStatsSeenAt = statsSeenAt,
        });

    /// <summary>
    /// <paramref name="currentSystem"/> is the Commander's system as the plan was made: the first stop of a
    /// trade route is the station they were already standing on, so no arrival event follows it (#199).
    /// </summary>
    public void Record(TradeRoute route, string headline, DateTimeOffset at, string? currentSystem = null,
        string? frontierId = null) =>
        Keep(new StoredRoutePlan
        {
            Kind = RoutePlanKind.Trade,
            FrontierId = frontierId,
            PlottedAt = at,
            Headline = headline,
            Trade = route,
            Reached = route.Stops.Count > 0 &&
                      string.Equals(route.Stops[0].System, currentSystem, StringComparison.OrdinalIgnoreCase)
                ? 0
                : null,
        });

    /// <summary>Makes a copy of a saved route's plan the live plan of its kind, with no stop reached and nothing bought.</summary>
    public void Follow(StoredRoutePlan plan, DateTimeOffset at) =>
        Keep(plan with { Reached = null, Bought = [], FollowedAt = at });

    /// <summary>
    /// Moves a stored plan's reached stop forward on arrival, one plan and one kind at a time (#199), and marks outfitting items bought on a purchase.
    /// Only the plans of <paramref name="frontierId"/>, the Commander who wrote the events, move.
    /// </summary>
    public void Apply(IReadOnlyList<JournalEvent> events, string? frontierId = null)
    {
        var moved = false;
        StoredRoutePlan[] snapshot = [];
        long version = 0;

        lock (_gate)
        {
            var claimed = Claim(shown?.Invoke());

            moved = claimed;

            foreach (var journalEvent in events)
            {
                if (journalEvent.Kind is "ModuleBuy" or "ModuleBuyAndStore" or "ShipyardBuy")
                {
                    if (_plans.TryGetValue((frontierId, RoutePlanKind.Outfitting), out var outfitting)
                        && journalEvent.Timestamp >= outfitting.LiveSince
                        && outfitting.Outfitting is { } route
                        && OutfittingBought.Ticked(route, outfitting.Bought, journalEvent) is { } text)
                    {
                        _plans[(frontierId, RoutePlanKind.Outfitting)] = outfitting with { Bought = [.. outfitting.Bought, text] };
                        moved = true;
                    }

                    continue;
                }

                if (journalEvent.Kind is not ("FSDJump" or "CarrierJump" or "Location" or "CarrierLocation") || journalEvent.IsOperationLocation)
                {
                    continue;
                }

                if (journalEvent.String("StarSystem") is not { Length: > 0 } system)
                {
                    continue;
                }

                foreach (var key in _plans.Keys.Where(key => key.FrontierId == frontierId).ToArray())
                {
                    var plan = _plans[key];

                    if (journalEvent.Timestamp < plan.LiveSince)
                    {
                        continue;
                    }

                    if (plan.Kind == RoutePlanKind.Carrier && !IsPlanCarrier(plan, journalEvent))
                    {
                        continue;
                    }

                    if (plan.Kind != RoutePlanKind.Carrier && journalEvent.Kind == "CarrierLocation")
                    {
                        continue;
                    }

                    if (Stops(plan) is not { } stops)
                    {
                        continue;
                    }

                    var from = plan.Reached is { } reached ? reached + 1 : 0;
                    var found = -1;

                    for (var i = from; i < stops.Count; i++)
                    {
                        if (string.Equals(stops[i], system, StringComparison.OrdinalIgnoreCase))
                        {
                            found = i;
                            break;
                        }
                    }

                    if (found < 0)
                    {
                        continue;
                    }

                    _plans[key] = plan with { Reached = found };
                    moved = true;
                }
            }

            if (moved)
            {
                snapshot = [.. _plans.Values];
                version = ++_version;
            }
        }

        if (moved)
        {
            Save(snapshot, version);
            Changed?.Invoke();
        }
    }

    /// <summary>The systems a plan visits in order, or null for a kind with no plan recorded.</summary>
    private static IReadOnlyList<string>? Stops(StoredRoutePlan plan) => plan.Kind switch
    {
        RoutePlanKind.Jump => plan.Jump?.Waypoints.Select(waypoint => waypoint.System).ToArray(),
        RoutePlanKind.Riches => plan.Riches?.Stops.Select(stop => stop.System).ToArray(),
        RoutePlanKind.Trade => plan.Trade?.Stops.Select(stop => stop.System).ToArray(),
        RoutePlanKind.Exobiology => plan.Exobiology?.Stops.Select(stop => stop.System).ToArray(),
        RoutePlanKind.Carrier => plan.Carrier?.Waypoints.Select(waypoint => waypoint.Name).ToArray(),
        RoutePlanKind.Outfitting => plan.Outfitting?.Stops.Select(stop => stop.System).ToArray(),
        _ => null,
    };

    /// <summary>A carrier plan follows only its own carrier: a CarrierLocation by CarrierID, a CarrierJump by MarketID.</summary>
    private static bool IsPlanCarrier(StoredRoutePlan plan, JournalEvent journalEvent) =>
        plan.CarrierId is { } id && journalEvent.Kind switch
        {
            "CarrierLocation" => journalEvent.Long("CarrierID") == id,
            "CarrierJump" => journalEvent.Long("MarketID") == id,
            _ => false,
        };

    private void Keep(StoredRoutePlan plan)
    {
        StoredRoutePlan[] snapshot;
        long version;

        lock (_gate)
        {
            var owned = plan with { FrontierId = plan.FrontierId ?? shown?.Invoke() };

            Claim(owned.FrontierId);
            _plans[(owned.FrontierId, owned.Kind)] = owned;
            snapshot = [.. _plans.Values];
            version = ++_version;
        }

        Save(snapshot, version);
        Changed?.Invoke();
    }

    /// <summary>Reads the file, if there is one.</summary>
    public void Load()
    {
        lock (_gate)
        {
            _plans.Clear();

            var text = files.ReadText(path);

            if (text is null)
            {
                return;
            }

            try
            {
                var stored = JsonSerializer.Deserialize<StoredRoutePlan[]>(text, Json) ?? [];

                foreach (var plan in stored)
                {
                    _plans[(plan.FrontierId, plan.Kind)] = plan;
                }
            }
            catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
            {
                logger.LogWarning(ex, "Could not read {Path}; the next plot will rewrite it.", path);
                _plans.Clear();
            }
        }
    }

    /// <summary>Writes <paramref name="snapshot"/> unless a newer version is already on disk. Called outside <see cref="_gate"/>.</summary>
    private void Save(StoredRoutePlan[] snapshot, long version)
    {
        lock (_writeGate)
        {
            if (version <= _written)
            {
                return;
            }

            _written = version;

            try
            {
                files.WriteText(path, JsonSerializer.Serialize(snapshot, Json));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // A plan that cannot be written is still a plan that was answered.
                logger.LogWarning(ex, "Could not write {Path}.", path);
            }
        }
    }
}
