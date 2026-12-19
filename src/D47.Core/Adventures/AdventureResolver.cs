using D47.Core.Journal;
using D47.Core.Knowledge;

namespace D47.Core.Adventures;

/// <summary>
/// Turns the names a person or a model wrote into the ids the journal will match, through the galaxy
/// service (Phase 47).
/// </summary>
/// <param name="standings">The Commander's own readings of systems, weighed against the galaxy search's for war.</param>
public sealed class AdventureResolver(IGalaxyService galaxy, SystemStandings? standings = null)
{
    private readonly Dictionary<string, (long Address, string Name)> _systems = new(StringComparer.OrdinalIgnoreCase);

    private readonly Dictionary<string, (bool AtWar, DateTimeOffset? ReportedAt)> _wars = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>How long a galaxy call that failed waits before its one retry.</summary>
    public static readonly TimeSpan OutageRetryDelay = TimeSpan.FromSeconds(3);

    /// <summary>The clock <see cref="OutageRetryDelay"/> runs on.</summary>
    public TimeProvider Time { get; init; } = TimeProvider.System;

    /// <summary>The message of the galaxy failure that outlasted its retry, or null while every call has answered.</summary>
    public string? Outage { get; private set; }

    /// <summary>A station whose docks are offline, which a dock beat may not name.</summary>
    public long? ClosedMarketId { get; init; }

    /// <summary>A system by name: its address and the service's spelling, or null if it is not one.</summary>
    public async Task<(long Address, string Name)?> SystemAsync(string name, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        var wanted = name.Trim();

        if (_systems.TryGetValue(wanted, out var cached))
        {
            return cached;
        }

        if (!GalaxyQuery.TryParse(
                wanted,
                new Dictionary<string, string>(StringComparer.Ordinal) { ["distance"] = "0-1" },
                size: 5,
                out var query,
                out _))
        {
            return null;
        }

        GalaxySearchResult result;

        try
        {
            result = await CallAsync(() => galaxy.SearchAsync(query, cancellationToken), cancellationToken).ConfigureAwait(false);
        }
        catch (GalaxyUnavailableException ex) when (ex.Message.Contains("no record", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var hit = result.Systems.FirstOrDefault(system =>
            string.Equals(system.Name, wanted, StringComparison.OrdinalIgnoreCase) && system.SystemAddress is not null);

        if (hit?.SystemAddress is not { } address)
        {
            return null;
        }

        _systems[wanted] = (address, hit.Name);
        _wars[wanted] = (hit.AtWar, hit.ReportedAt);
        return (address, hit.Name);
    }

    /// <summary>
    /// Whether a system has a war or civil war, active or pending, by whichever is newer: the Commander's
    /// own journal reading or the galaxy search's record. False where neither knows the system.
    /// </summary>
    public async Task<bool> AtWarAsync(string name, CancellationToken cancellationToken)
    {
        var reading = standings?.Latest(name.Trim());
        var record = (AtWar: false, ReportedAt: (DateTimeOffset?)null);
        var known = await SystemAsync(name, cancellationToken).ConfigureAwait(false) is not null
                    && _wars.TryGetValue(name.Trim(), out record);

        if (reading is not null && (!known || record.ReportedAt is not { } reported || reading.SeenAt >= reported))
        {
            return reading.Conflicts.Any(conflict =>
                conflict.WarType is "war" or "civilwar" && conflict.Status is "active" or "pending");
        }

        return known && record.AtWar;
    }

    /// <summary>The galaxy search's spelling of the on-foot conflict desk.</summary>
    public const string FrontlineSolutions = "Frontline Solutions";

    /// <summary>The search for stations near a system that have Frontline Solutions.</summary>
    public static StationQuery FrontlineNear(string system, double lightYears, int size) =>
        StationQuery.Near(system, lightYears, size) with { Services = [FrontlineSolutions] };

    /// <summary>Whether the galaxy search lists Frontline Solutions at the station.</summary>
    public static bool HasFrontlineSolutions(StationSummary station) =>
        station.Services.Contains(FrontlineSolutions, StringComparer.OrdinalIgnoreCase);

    /// <summary>Whether the station has Frontline Solutions and its system is at war or civil war.</summary>
    public async Task<bool> FrontlineAtWarAsync(StationSummary station, CancellationToken cancellationToken) =>
        HasFrontlineSolutions(station) && await AtWarAsync(station.SystemName, cancellationToken).ConfigureAwait(false);

    /// <summary>The fixed station a dock trigger names, as the galaxy search lists it, or null where it lists none.</summary>
    public async Task<StationSummary?> StationOfAsync(AdventureTrigger dock, CancellationToken cancellationToken)
    {
        if (dock.System is not { Length: > 0 } system || dock.Station is not { Length: > 0 } name)
        {
            return null;
        }

        var found = await CallAsync(() => galaxy.FindStationsAsync(StationQuery.Within(system, name), cancellationToken), cancellationToken).ConfigureAwait(false);

        return found.Stations.FirstOrDefault(station =>
            station.IsFixed
            && string.Equals(station.SystemName, system, StringComparison.OrdinalIgnoreCase)
            && (dock.MarketId is null ? string.Equals(station.Name, name, StringComparison.OrdinalIgnoreCase) : station.MarketId == dock.MarketId));
    }

    private static bool IsSettlement(StationSummary station) =>
        string.Equals(station.Type, "Settlement", StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether a dock beat may not name this station: a settlement in a system at war.</summary>
    public async Task<bool> ClosedByWarAsync(StationSummary station, CancellationToken cancellationToken) =>
        IsSettlement(station) && await AtWarAsync(station.SystemName, cancellationToken).ConfigureAwait(false);

    /// <summary>
    /// A dock at the nearest open fixed station within <paramref name="reach"/> of <paramref name="system"/>, that system included:
    /// not <see cref="ClosedMarketId"/>, with a pad for <paramref name="needsPad"/>, in a system <paramref name="closed"/> does not
    /// shut, and not closed by war. Null when there is none, and when the galaxy search fails, which <see cref="Outage"/> then names.
    /// </summary>
    public async Task<AdventureTrigger?> OpenDockNearAsync(
        string system, double reach, PadSize? needsPad, Func<string?, long?, bool> closed, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(closed);

        try
        {
            var query = StationQuery.Near(system, reach, 20) with
            {
                Size = 50,
                MinPad = needsPad is PadSize.Medium or PadSize.Large ? needsPad : null,
            };

            var found = await galaxy.FindStationsAsync(query, cancellationToken).ConfigureAwait(false);

            foreach (var station in found.Stations)
            {
                if (station.IsFixed
                    && station.MarketId is { } market
                    && market != ClosedMarketId
                    && (needsPad is not { } pad || station.Admits(pad))
                    && !closed(station.SystemName, station.SystemAddress)
                    && !await ClosedByWarAsync(station, cancellationToken).ConfigureAwait(false))
                {
                    return new AdventureTrigger
                    {
                        Kind = TriggerKind.Dock,
                        System = station.SystemName,
                        SystemAddress = station.SystemAddress,
                        Station = station.Name,
                        MarketId = market,
                        LargestPad = station.KnownPads.Count > 0 ? station.KnownPads[^1] : null,
                    };
                }
            }

            return null;
        }
        catch (GalaxyUnavailableException ex)
        {
            Outage = ex.Message;
            return null;
        }
    }

    /// <summary>Light years between two systems, or null where either is unknown.</summary>
    public Task<double?> DistanceAsync(string from, string to, CancellationToken cancellationToken) =>
        CallAsync(() => galaxy.DistanceAsync(from, to, cancellationToken), cancellationToken);

    /// <summary>Runs a galaxy call, once more after <see cref="OutageRetryDelay"/> if it reports the service unavailable; a failure of the retry sets <see cref="Outage"/> and is rethrown.</summary>
    private async Task<T> CallAsync<T>(Func<Task<T>> call, CancellationToken cancellationToken)
    {
        try
        {
            return await call().ConfigureAwait(false);
        }
        catch (GalaxyUnavailableException ex) when (!IsNoRecord(ex))
        {
            await Task.Delay(OutageRetryDelay, Time, cancellationToken).ConfigureAwait(false);

            try
            {
                return await call().ConfigureAwait(false);
            }
            catch (GalaxyUnavailableException again) when (!IsNoRecord(again))
            {
                Outage = again.Message;
                throw;
            }
        }
    }

    private static bool IsNoRecord(GalaxyUnavailableException ex) =>
        ex.Message.Contains("no record", StringComparison.OrdinalIgnoreCase);
}
