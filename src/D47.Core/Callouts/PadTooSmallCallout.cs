using System.Collections.Concurrent;
using D47.Core.Journal;
using D47.Core.Knowledge;
using Microsoft.Extensions.Logging;

namespace D47.Core.Callouts;

/// <summary>
/// Says once that a station the Commander is heading for, selected or named by an accepted mission, has no
/// pad the ship fits. Says nothing where the station's pads or the ship's pad size are not known.
/// </summary>
public sealed class PadTooSmallCallout(ILogger<PadTooSmallCallout> logger) : ICallout
{
    private sealed record Pending(
        bool FromSelection,
        long? SystemAddress,
        string? SystemName,
        string Station,
        PadSize Needed,
        string ShipKey,
        string ShipName);

    // Tick thread only.
    private readonly List<Pending> _waiting = [];
    private readonly HashSet<long> _profilesAsked = [];
    private readonly HashSet<string> _namesAsked = [];
    private (long System, string Name, string Ship)? _selected;
    private (string Station, string Ship)? _announced;

    // Written by the lookups, read on the tick; a null value is a record the service does not have.
    private readonly ConcurrentDictionary<long, StarSystemProfile?> _profiles = new();
    private readonly ConcurrentDictionary<string, long?> _addresses = new(StringComparer.OrdinalIgnoreCase);

    public string Id => "pad-too-small";

    public const string Key = "docking.padTooSmall";

    /// <summary>The service to ask, or null when there is none.</summary>
    public Func<IStarSystemService?> StarSystems { get; set; } = () => null;

    /// <summary>Starts the lookup off the tick thread; must return without waiting for it.</summary>
    public Action<Func<Task>> Dispatch { get; set; } = work => _ = Task.Run(work);

    public IEnumerable<Announcement> Examine(CalloutContext context)
    {
        var selected = SelectedStation(context.Status);

        if (context.IsPriming)
        {
            _waiting.Clear();
            _selected = Combine(selected, ShipKey(context.State));
            yield break;
        }

        if (context.State is not { } state
            || context.Status.Has2(StatusFlags2.InMulticrew)
            || context.Status.Has2(StatusFlags2.InTaxi))
        {
            yield break;
        }

        var shipKey = ShipKey(state);
        var needed = state.Ship.IsKnown ? NeededPad(state.Ship.Type) : null;
        var shipName = state.Ship.Type is { Length: > 0 } type ? EliteSpecifications.HullSaid(type) : null;

        var current = Combine(selected, shipKey);

        if (current != _selected)
        {
            _selected = current;
            _waiting.RemoveAll(entry => entry.FromSelection);

            if (_announced is { } said
                && (selected is not { } station
                    || !string.Equals(said.Station, station.Name, StringComparison.OrdinalIgnoreCase)
                    || said.Ship != shipKey))
            {
                _announced = null;
            }

            if (selected is { } target && needed is { } size && shipKey is not null && shipName is not null)
            {
                _waiting.Add(new Pending(true, target.System, null, target.Name, size, shipKey, shipName));
            }
        }

        if (needed is { } missionPad && shipKey is not null && shipName is not null)
        {
            foreach (var journalEvent in context.Events)
            {
                if (journalEvent.Kind == "MissionAccepted"
                    && Mission.Of(journalEvent) is { DestinationStation: { Length: > 0 } station, DestinationSystem: { Length: > 0 } system })
                {
                    _waiting.Add(new Pending(false, null, system, station, missionPad, shipKey, shipName));
                }
            }
        }

        _waiting.RemoveAll(entry => entry.ShipKey != shipKey);

        if (_waiting.Count == 0 || StarSystems() is not { } service)
        {
            yield break;
        }

        for (var i = 0; i < _waiting.Count; i++)
        {
            var entry = _waiting[i];

            if (entry.SystemAddress is null && entry.SystemName is { } name)
            {
                if (!_addresses.TryGetValue(name, out var found))
                {
                    if (_namesAsked.Add(name))
                    {
                        Dispatch(() => LookUpAddress(service, name));
                    }

                    continue;
                }

                if (found is null)
                {
                    _waiting.RemoveAt(i--);
                    continue;
                }

                entry = entry with { SystemAddress = found };
                _waiting[i] = entry;
            }

            var address = entry.SystemAddress!.Value;

            if (!_profiles.TryGetValue(address, out var profile))
            {
                if (_profilesAsked.Add(address))
                {
                    Dispatch(() => LookUpProfile(service, address));
                }

                continue;
            }

            _waiting.RemoveAt(i--);

            if (WarningFor(profile, entry) is { } text
                && _announced != (entry.Station.ToLowerInvariant(), entry.ShipKey))
            {
                _announced = (entry.Station.ToLowerInvariant(), entry.ShipKey);

                yield return new Announcement(Key, text);
            }
        }
    }

    /// <summary>The line for a ship needing <paramref name="needed"/>, or null where the station has a pad it fits or is not known to lack one.</summary>
    internal static string? Warning(StarSystemProfile? profile, string station, PadSize needed, string shipName)
    {
        var found = profile?.Stations.FirstOrDefault(candidate =>
            string.Equals(candidate.Name, station, StringComparison.OrdinalIgnoreCase)
            && candidate.Kind is not (StationKind.FleetCarrier or StationKind.Settlement));

        return found?.LargestPad is { } largest && largest < needed
            ? $"{found.Name} has no {needed.ToString().ToLowerInvariant()} pad. The {shipName} needs one."
            : null;
    }

    private static string? WarningFor(StarSystemProfile? profile, Pending entry) =>
        Warning(profile, entry.Station, entry.Needed, entry.ShipName);

    private static (long System, string Name)? SelectedStation(GameStatus status) =>
        status.IsKnown && status.Destination is { Body: not 0, Name: { Length: > 0 } name } destination
            ? (destination.System, name)
            : null;

    private static (long System, string Name, string Ship)? Combine((long System, string Name)? selected, string? ship) =>
        selected is { } target ? (target.System, target.Name, ship ?? string.Empty) : null;

    private static string? ShipKey(CommanderGameState? state) =>
        state is { Ship: { IsKnown: true } ship } ? ship.ShipId?.ToString() ?? ship.Type : null;

    private static PadSize? NeededPad(string? type) =>
        Enum.TryParse<PadSize>(EliteSpecifications.Ship(type)?.Pad, ignoreCase: true, out var size) ? size : null;

    private async Task LookUpAddress(IStarSystemService service, string name)
    {
        try
        {
            var matches = await service.MatchNamesAsync(name, CancellationToken.None).ConfigureAwait(false);
            _addresses[name] = matches.FirstOrDefault(match => string.Equals(match.Name, name, StringComparison.OrdinalIgnoreCase))?.SystemAddress;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not find the system {System} to check a mission station's pads", name);
            _addresses[name] = null;
        }
    }

    private async Task LookUpProfile(IStarSystemService service, long address)
    {
        try
        {
            _profiles[address] = await service.ProfileAsync(address, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not read the galaxy record of system {SystemAddress} to check a station's pads", address);
            _profiles[address] = null;
        }
    }
}
