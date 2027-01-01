using System.Text.Json;
using D47.Core.Journal;
using D47.Core.Storage;
using Microsoft.Extensions.Logging;

namespace D47.Core.Knowledge;

/// <summary>Each Commander's last optimum route, in <c>mission-route.json</c>, with its work ticked off from the journal.</summary>
/// <param name="shown">The shown Commander's Frontier ID; used where a caller names no Commander.</param>
public sealed class MissionRouteBook(
    string path,
    IFileSystem files,
    ILogger<MissionRouteBook> logger,
    Func<string?>? shown = null)
{
    private static readonly JsonSerializerOptions Json = StoreJson.KeepingNulls;

    /// <summary>How long an event is kept, for a route that was still being worked out when it was read.</summary>
    private static readonly TimeSpan Kept = TimeSpan.FromMinutes(10);

    private readonly Lock _gate = new();

    /// <summary>Taken for the file write, and never while holding <see cref="_gate"/>.</summary>
    private readonly Lock _writeGate = new();

    /// <summary>By Frontier ID.</summary>
    private readonly Dictionary<string, MissionRoute> _routes = new(StringComparer.Ordinal);

    /// <summary>Where each Commander is, by Frontier ID.</summary>
    private readonly Dictionary<string, SystemVisit> _visits = new(StringComparer.Ordinal);

    private readonly List<Read> _recent = [];

    /// <summary>The Commander in the game after the last events read.</summary>
    private string? _writer;

    /// <summary>Whether <see cref="Apply"/> has read events since <see cref="Load"/>.</summary>
    private bool _applied;

    /// <summary>Bumped under <see cref="_gate"/> for each change that needs saving.</summary>
    private long _version;

    /// <summary>The newest version on disk, under <see cref="_writeGate"/>.</summary>
    private long _written;

    /// <summary>Raised when a route changes, on the caller's thread; for a journal event that is the tick thread.</summary>
    public event Action? Changed;

    /// <summary>The last route of a Commander (the shown one by default), or null when there is none.</summary>
    public MissionRoute? For(string? frontierId = null)
    {
        var owner = frontierId ?? shown?.Invoke();

        lock (_gate)
        {
            return owner is null ? null : _routes.GetValueOrDefault(owner);
        }
    }

    /// <summary>
    /// Replaces the Commander's route, and counts the events already read that came after it was worked out. A plan
    /// with no stops or no time changes nothing.
    /// </summary>
    public void Record(MissionRoutePlan plan, string frontierId)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentException.ThrowIfNullOrEmpty(frontierId);

        if (plan.Stops.Count == 0 || plan.WorkedOutAt is null)
        {
            return;
        }

        IReadOnlyList<MissionRoute> snapshot;
        long version;

        lock (_gate)
        {
            _routes[frontierId] = new MissionRoute { FrontierId = frontierId, Plan = plan };

            foreach (var read in _recent.Where(read => read.FrontierId == frontierId))
            {
                Count(read, countedTo: null);
            }

            (snapshot, version) = Snapshot();
        }

        Save(snapshot, version);
    }

    /// <summary>
    /// Ticks off the work the events did, on the route of the Commander who wrote each. Runs inside the journal tick.
    /// The first events after <see cref="Load"/> are taken as d47 reading the current journal again, so those no later
    /// than the last one counted change nothing.
    /// </summary>
    /// <param name="frontierId">The Commander in the game after the events.</param>
    public void Apply(IReadOnlyList<JournalEvent> events, string? frontierId)
    {
        ArgumentNullException.ThrowIfNull(events);

        if (events.Count == 0)
        {
            return;
        }

        IReadOnlyList<MissionRoute> snapshot;
        long version;

        lock (_gate)
        {
            var countedTo = new Dictionary<string, DateTimeOffset?>(StringComparer.Ordinal);
            var changed = false;

            if (!_applied)
            {
                _applied = true;

                foreach (var (owner, route) in _routes)
                {
                    countedTo[owner] = route.CountedAt;
                }
            }

            // Events before a login in the same batch belong to whoever was in the game before it.
            var writer = events.Any(journalEvent => CommanderIdentity.From(journalEvent) is not null) ? _writer : frontierId;

            foreach (var journalEvent in events)
            {
                writer = CommanderIdentity.From(journalEvent)?.FrontierId ?? writer;

                if (writer is null)
                {
                    continue;
                }

                var visit = _visits.GetValueOrDefault(writer, SystemVisit.None);

                if (!journalEvent.InOperation)
                {
                    _visits[writer] = visit = visit.Apply(journalEvent);
                }

                if (MissionRoute.Reads(journalEvent))
                {
                    var read = new Read(writer, journalEvent, visit.System);

                    _recent.RemoveAll(older => older.Event.Timestamp < journalEvent.Timestamp - Kept);
                    _recent.Add(read);
                    changed |= Count(read, countedTo.GetValueOrDefault(writer));
                }
            }

            _writer = frontierId;

            if (!changed)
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
            _routes.Clear();
            _visits.Clear();
            _recent.Clear();
            _writer = null;
            _applied = false;

            try
            {
                if (files.ReadText(path) is not { } text)
                {
                    return;
                }

                foreach (var route in JsonSerializer.Deserialize<Stored>(text, Json)?.Routes ?? [])
                {
                    if (route is { FrontierId.Length: > 0, Completed: not null, Plan: { WorkedOutAt: not null, Stops: not null, LeftOut: not null } plan }
                        && plan.LeftOut.All(mission => mission is not null)
                        && plan.Stops.All(stop => stop is { Work: not null } && stop.Work.All(line => line is not null)))
                    {
                        _routes[route.FrontierId] = route;
                    }
                }
            }
            catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
            {
                logger.LogWarning(ex, "Could not read {Path}; the next route will rewrite it.", path);
                _routes.Clear();
            }
        }
    }

    /// <summary>Applies an event to its Commander's route and returns whether that changed it. Call under <see cref="_gate"/>.</summary>
    /// <param name="countedTo">The time up to which events are already counted, or null for none.</param>
    private bool Count(Read read, DateTimeOffset? countedTo)
    {
        var at = read.Event.Timestamp;

        if (!_routes.TryGetValue(read.FrontierId, out var route) || at <= route.Plan.WorkedOutAt || at <= countedTo)
        {
            return false;
        }

        var after = route.Apply(read.Event, read.System);
        _routes[read.FrontierId] = after;

        return !ReferenceEquals(after, route);
    }

    /// <summary>Call under <see cref="_gate"/>, after a change.</summary>
    private (IReadOnlyList<MissionRoute> Snapshot, long Version) Snapshot() => ([.. _routes.Values], ++_version);

    /// <summary>
    /// Writes <paramref name="snapshot"/> unless a newer version is already on disk, then raises
    /// <see cref="Changed"/>. Called outside <see cref="_gate"/>.
    /// </summary>
    private void Save(IReadOnlyList<MissionRoute> snapshot, long version)
    {
        Write(snapshot, version);
        Changed?.Invoke();
    }

    private void Write(IReadOnlyList<MissionRoute> snapshot, long version)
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
                files.WriteText(path, JsonSerializer.Serialize(new Stored { Routes = snapshot }, Json));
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
        public IReadOnlyList<MissionRoute> Routes { get; init; } = [];
    }

    /// <summary>An event that can change a route, the Commander who wrote it, and the system they were in.</summary>
    private sealed record Read(string FrontierId, JournalEvent Event, string? System);
}
