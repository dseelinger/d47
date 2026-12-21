using System.Text.Json;
using D47.Core.Journal;
using D47.Core.Storage;
using Microsoft.Extensions.Logging;

namespace D47.Core.Knowledge;

/// <summary>
/// The expeditions each Commander wrote, in <c>expeditions.json</c>, with the active one's stops ticked on arrival.
/// A stop is named by its index. A change returns the expedition as it is afterwards, or null when the Commander has
/// no expedition by that id or it has no stop at that index.
/// </summary>
/// <param name="shown">The shown Commander's Frontier ID; used where a caller names no Commander.</param>
public sealed class ExpeditionBook(
    string path,
    IFileSystem files,
    ILogger<ExpeditionBook> logger,
    Func<string?>? shown = null)
{
    private static readonly JsonSerializerOptions Json = StoreJson.KeepingNulls;

    private readonly Lock _gate = new();

    /// <summary>Held for the file write; never taken while holding <see cref="_gate"/>.</summary>
    private readonly Lock _writeGate = new();

    private readonly List<Expedition> _expeditions = [];

    /// <summary>The last arrival read for each Commander.</summary>
    private readonly Dictionary<string, Arrival> _lastArrivals = new(StringComparer.Ordinal);

    /// <summary>Whether <see cref="Apply"/> has run since <see cref="Load"/>.</summary>
    private bool _applied;

    /// <summary>Bumped under <see cref="_gate"/> for each change that needs saving.</summary>
    private long _version;

    /// <summary>The newest version on disk, under <see cref="_writeGate"/>.</summary>
    private long _written;

    /// <summary>Raised when an expedition changes, on the caller's thread; for an arrival that is the tick thread.</summary>
    public event Action? Changed;

    /// <summary>Raised after <see cref="Create"/> creates an expedition, with the expedition.</summary>
    public event Action<Expedition>? Created;

    /// <summary>Raised after <see cref="AddStop"/> adds a stop, with the stop as added.</summary>
    public event Action<ExpeditionStop>? StopAdded;

    /// <summary>The expeditions of a Commander (the shown one by default), in the order they were created.</summary>
    public IReadOnlyList<Expedition> For(string? frontierId = null)
    {
        var owner = frontierId ?? shown?.Invoke();

        lock (_gate)
        {
            return [.. _expeditions.Where(expedition => IsOf(expedition, owner))];
        }
    }

    /// <summary>The Commander's active expedition, or null when none is active.</summary>
    public Expedition? Active(string? frontierId = null)
    {
        var owner = frontierId ?? shown?.Invoke();

        lock (_gate)
        {
            return _expeditions.Find(expedition => expedition.Active && IsOf(expedition, owner));
        }
    }

    /// <summary>One of the Commander's expeditions, or null when there is none by that id.</summary>
    public Expedition? Get(string id, string? frontierId = null)
    {
        var owner = frontierId ?? shown?.Invoke();

        lock (_gate)
        {
            return _expeditions.Find(expedition => Is(expedition, id, owner));
        }
    }

    /// <summary>Creates an expedition with no stops and makes it the active one.</summary>
    public Expedition Create(string name, DateTimeOffset at, string? frontierId = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        var owner = frontierId ?? shown?.Invoke();
        var created = new Expedition
        {
            Id = Guid.NewGuid().ToString("N"),
            FrontierId = owner,
            Name = name.Trim(),
            StartedAt = at,
            Active = true,
        };

        Stored snapshot;
        long version;

        lock (_gate)
        {
            Deactivate(owner);
            _expeditions.Add(created);
            (snapshot, version) = Snapshot();
        }

        Save(snapshot, version);
        Created?.Invoke(created);

        return created;
    }

    public Expedition? Rename(string id, string name, string? frontierId = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        return Change(id, frontierId, expedition => expedition with { Name = name.Trim() });
    }

    /// <summary>Removes an expedition; false when there is none by that id. No other becomes active in its place.</summary>
    public bool Delete(string id, string? frontierId = null)
    {
        var owner = frontierId ?? shown?.Invoke();
        Stored snapshot;
        long version;

        lock (_gate)
        {
            if (_expeditions.RemoveAll(expedition => Is(expedition, id, owner)) == 0)
            {
                return false;
            }

            (snapshot, version) = Snapshot();
        }

        Save(snapshot, version);

        return true;
    }

    /// <summary>Makes an expedition the active one and ticks its next stop when the Commander is already there.</summary>
    /// <param name="current">Where the Commander is, or null when that is not known.</param>
    public Expedition? Activate(string id, DateTimeOffset at, JournalLocation? current, string? frontierId = null) =>
        Change(id, frontierId, expedition =>
        {
            Deactivate(expedition.FrontierId);

            return TickedWhereStanding(expedition with { Active = true }, at, current);
        });

    /// <summary>
    /// Adds an open stop at <paramref name="index"/>, or at the end when null. On the active expedition, ticks the
    /// next stop when the Commander is already there.
    /// </summary>
    /// <param name="current">Where the Commander is, or null when that is not known.</param>
    public Expedition? AddStop(
        string id,
        ExpeditionStop stop,
        DateTimeOffset at,
        JournalLocation? current,
        int? index = null,
        string? frontierId = null)
    {
        ArgumentNullException.ThrowIfNull(stop);
        ArgumentException.ThrowIfNullOrWhiteSpace(stop.System);

        var added = stop with
        {
            System = stop.System.Trim(),
            Note = Trimmed(stop.Note),
            ArrivedAt = null,
            Skipped = false,
        };

        var changed = Change(id, frontierId, expedition =>
        {
            var to = index ?? expedition.Stops.Count;

            return to < 0 || to > expedition.Stops.Count
                ? null
                : TickedWhereStanding(
                    expedition with { Stops = [.. expedition.Stops.Take(to), added, .. expedition.Stops.Skip(to)] },
                    at,
                    current);
        });

        if (changed is not null)
        {
            StopAdded?.Invoke(added);
        }

        return changed;
    }

    public Expedition? RemoveStop(string id, int index, string? frontierId = null) =>
        Change(id, frontierId, expedition => Has(expedition, index)
            ? expedition with { Stops = [.. expedition.Stops.Take(index), .. expedition.Stops.Skip(index + 1)] }
            : null);

    /// <summary>Moves a stop so that its index is <paramref name="to"/>.</summary>
    public Expedition? MoveStop(string id, int from, int to, string? frontierId = null) =>
        Change(id, frontierId, expedition =>
        {
            if (!Has(expedition, from) || !Has(expedition, to))
            {
                return null;
            }

            var stops = expedition.Stops.ToList();
            var moved = stops[from];

            stops.RemoveAt(from);
            stops.Insert(to, moved);

            return expedition with { Stops = [.. stops] };
        });

    /// <summary>Sets a stop's note; a blank note clears it.</summary>
    public Expedition? SetNote(string id, int index, string? note, string? frontierId = null) =>
        Change(id, frontierId, expedition => Has(expedition, index)
            ? WithStop(expedition, index, expedition.Stops[index] with { Note = Trimmed(note) })
            : null);

    public Expedition? SetSkipped(string id, int index, bool skipped, string? frontierId = null) =>
        Change(id, frontierId, expedition => Has(expedition, index)
            ? WithStop(expedition, index, expedition.Stops[index] with { Skipped = skipped })
            : null);

    /// <summary>
    /// Opens every stop again and starts the expedition at <paramref name="at"/>. On the active expedition, ticks the
    /// first stop when the Commander is already there.
    /// </summary>
    /// <param name="current">Where the Commander is, or null when that is not known.</param>
    public Expedition? Restart(string id, DateTimeOffset at, JournalLocation? current, string? frontierId = null) =>
        Change(id, frontierId, expedition => TickedWhereStanding(
            expedition with
            {
                StartedAt = at,
                Stops = [.. expedition.Stops.Select(stop => stop with { ArrivedAt = null, Skipped = false })],
            },
            at,
            current));

    /// <summary>
    /// Ticks the stops the events arrive at, on the active expedition of <paramref name="frontierId"/>, the Commander
    /// who wrote the events. Runs inside the journal tick. The first call after <see cref="Load"/> is taken as d47
    /// reading the current journal again, so in it an arrival no later than the last one stored ticks nothing.
    /// </summary>
    public void Apply(IReadOnlyList<JournalEvent> events, string? frontierId)
    {
        ArgumentNullException.ThrowIfNull(events);

        Stored snapshot;
        long version;

        lock (_gate)
        {
            var again = !_applied;

            _applied = true;

            if (frontierId is null)
            {
                return;
            }

            var readTo = again ? _lastArrivals.GetValueOrDefault(frontierId)?.At : null;
            var index = _expeditions.FindIndex(expedition => expedition.Active && IsOf(expedition, frontierId));
            var ticked = false;

            foreach (var journalEvent in events)
            {
                if (journalEvent.Kind is not ("FSDJump" or "CarrierJump" or "Location")
                    || journalEvent.IsOperationLocation
                    || journalEvent.Timestamp <= readTo)
                {
                    continue;
                }

                var before = _lastArrivals.GetValueOrDefault(frontierId);
                var arrival = new Arrival(journalEvent.Timestamp, journalEvent.String("StarSystem"), journalEvent.Long("SystemAddress"));

                _lastArrivals[frontierId] = arrival;

                if (index >= 0 && Arrived(_expeditions[index], journalEvent, arrival, before) is { } arrived)
                {
                    _expeditions[index] = arrived;
                    ticked = true;
                }
            }

            if (!ticked)
            {
                return;
            }

            (snapshot, version) = Snapshot();
        }

        Save(snapshot, version);
    }

    /// <summary>Reads the file, if there is one.</summary>
    public void Load()
    {
        lock (_gate)
        {
            _expeditions.Clear();
            _lastArrivals.Clear();
            _applied = false;

            var text = files.ReadText(path);

            if (text is null)
            {
                return;
            }

            try
            {
                var stored = JsonSerializer.Deserialize<Stored>(text, Json);

                foreach (var expedition in stored?.Expeditions ?? [])
                {
                    if (expedition is { Id.Length: > 0, Stops: not null })
                    {
                        _expeditions.Add(expedition with { Stops = [.. expedition.Stops.Where(stop => stop is { System.Length: > 0 })] });
                    }
                }

                foreach (var (frontierId, arrival) in stored?.LastArrivals ?? [])
                {
                    if (arrival is not null)
                    {
                        _lastArrivals[frontierId] = arrival;
                    }
                }
            }
            catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
            {
                logger.LogWarning(ex, "Could not read {Path}; the next change will rewrite it.", path);
                _expeditions.Clear();
                _lastArrivals.Clear();
            }
        }
    }

    /// <summary>The expedition with the stop <paramref name="arrival"/> is at ticked, or null when it ticks none.</summary>
    /// <param name="before">The Commander's arrival before this one, or null when none was read.</param>
    private static Expedition? Arrived(Expedition expedition, JournalEvent journalEvent, Arrival arrival, Arrival? before)
    {
        if (arrival.At < expedition.StartedAt)
        {
            return null;
        }

        // Elite writes a Location on every login, so one where the Commander already was is not a new arrival.
        var login = journalEvent.Kind == "Location";

        if (login
            && expedition.Stops.Where(stop => stop.ArrivedAt is not null).MaxBy(stop => stop.ArrivedAt) is { } latest
            && IsAt(latest, arrival.System, arrival.SystemAddress))
        {
            return null;
        }

        var next = expedition.NextIndex;

        for (var index = 0; index < expedition.Stops.Count; index++)
        {
            var stop = expedition.Stops[index];

            if (!stop.IsOpen || !IsAt(stop, arrival.System, arrival.SystemAddress))
            {
                continue;
            }

            // Being in a system already ticks it only when it is the next stop, as in Activate.
            return login && index != next && before is not null && IsAt(stop, before.System, before.SystemAddress)
                ? null
                : Ticked(expedition, index, arrival.At, arrival.SystemAddress, StarPosition.Read(journalEvent.Raw));
        }

        return null;
    }

    /// <summary>The expedition with its next stop ticked when it is active and the Commander is there, or else unchanged.</summary>
    private static Expedition TickedWhereStanding(Expedition expedition, DateTimeOffset at, JournalLocation? current) =>
        expedition.Active
        && current is not null
        && expedition.NextIndex is { } next
        && IsAt(expedition.Stops[next], current.StarSystem, current.SystemAddress)
            ? Ticked(expedition, next, at, current.SystemAddress, current.StarPos)
            : expedition;

    private static Expedition Ticked(Expedition expedition, int index, DateTimeOffset at, long? address, StarPosition? position)
    {
        var stop = expedition.Stops[index];

        return WithStop(expedition, index, stop with
        {
            ArrivedAt = at,
            SystemAddress = stop.SystemAddress ?? address,
            Position = stop.Position ?? position,
        });
    }

    /// <summary>Compares addresses when both sides have one, and otherwise names without regard to case.</summary>
    private static bool IsAt(ExpeditionStop stop, string? system, long? address) =>
        stop.SystemAddress is { } known && address is { } there
            ? known == there
            : string.Equals(stop.System, system, StringComparison.OrdinalIgnoreCase);

    private static Expedition WithStop(Expedition expedition, int index, ExpeditionStop stop) =>
        expedition with { Stops = [.. expedition.Stops.Take(index), stop, .. expedition.Stops.Skip(index + 1)] };

    private static bool Has(Expedition expedition, int index) => index >= 0 && index < expedition.Stops.Count;

    private static bool IsOf(Expedition expedition, string? owner) =>
        string.Equals(expedition.FrontierId, owner, StringComparison.Ordinal);

    private static bool Is(Expedition expedition, string id, string? owner) =>
        string.Equals(expedition.Id, id, StringComparison.Ordinal) && IsOf(expedition, owner);

    private static string? Trimmed(string? note) => string.IsNullOrWhiteSpace(note) ? null : note.Trim();

    /// <summary>Call under <see cref="_gate"/>.</summary>
    private void Deactivate(string? owner)
    {
        for (var index = 0; index < _expeditions.Count; index++)
        {
            if (_expeditions[index].Active && IsOf(_expeditions[index], owner))
            {
                _expeditions[index] = _expeditions[index] with { Active = false };
            }
        }
    }

    /// <summary>Replaces one expedition with what <paramref name="change"/> returns, run under <see cref="_gate"/>; null changes nothing.</summary>
    private Expedition? Change(string id, string? frontierId, Func<Expedition, Expedition?> change)
    {
        var owner = frontierId ?? shown?.Invoke();
        Expedition changed;
        Stored snapshot;
        long version;

        lock (_gate)
        {
            var index = _expeditions.FindIndex(expedition => Is(expedition, id, owner));

            if (index < 0 || change(_expeditions[index]) is not { } result)
            {
                return null;
            }

            _expeditions[index] = changed = result;
            (snapshot, version) = Snapshot();
        }

        Save(snapshot, version);

        return changed;
    }

    /// <summary>Call under <see cref="_gate"/>, after a change.</summary>
    private (Stored Snapshot, long Version) Snapshot() =>
        (new Stored { Expeditions = [.. _expeditions], LastArrivals = new(_lastArrivals) }, ++_version);

    /// <summary>
    /// Writes <paramref name="snapshot"/> unless a newer version is already on disk, then raises
    /// <see cref="Changed"/>. Called outside <see cref="_gate"/>.
    /// </summary>
    private void Save(Stored snapshot, long version)
    {
        Write(snapshot, version);
        Changed?.Invoke();
    }

    private void Write(Stored snapshot, long version)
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
                logger.LogWarning(ex, "Could not write {Path}.", path);
            }
        }
    }

    /// <summary>The file's contents.</summary>
    private sealed record Stored
    {
        public IReadOnlyList<Expedition> Expeditions { get; init; } = [];

        /// <summary>By Frontier ID.</summary>
        public Dictionary<string, Arrival> LastArrivals { get; init; } = [];
    }

    /// <summary>A Commander coming to be in a system, by a jump or a login.</summary>
    private sealed record Arrival(DateTimeOffset At, string? System, long? SystemAddress);
}
