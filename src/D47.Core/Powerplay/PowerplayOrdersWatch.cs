using System.Collections.Concurrent;
using D47.Core.Capabilities.Builtin;
using D47.Core.Journal;
using D47.Core.Knowledge;
using Microsoft.Extensions.Logging;

namespace D47.Core.Powerplay;

/// <summary>
/// The pledged Power's last fetched system lists and the orders ranked from them, for one Commander. A failed fetch
/// keeps the lists and orders from before it.
/// </summary>
/// <param name="Around">The system the acquisition and rival searches were centred on, or null before the first fetch succeeds.</param>
/// <param name="ListsFetchedAt">When the lists were fetched, or null before the first fetch succeeds.</param>
/// <param name="ComputedAt">When <paramref name="Orders"/> were last ranked, or null when they never were.</param>
/// <param name="Failure">Why the last fetch failed, or null when it did not.</param>
public sealed record PowerplayOrdersSnapshot(
    string FrontierId,
    string Power,
    string? Around,
    IReadOnlyList<PowerSystem> Controlled,
    IReadOnlyList<PowerSystem> Acquiring,
    DateTimeOffset? ListsFetchedAt,
    IReadOnlyList<PowerplayOrder> Orders,
    DateTimeOffset? ComputedAt,
    string? Failure,
    DateTimeOffset? FailedAt)
{
    /// <summary>The systems other Powers control near <see cref="Around"/>.</summary>
    public IReadOnlyList<PowerSystem> Rivals { get; init; } = [];
}

/// <summary>
/// Keeps <see cref="Snapshot"/> current: fetches the pledged Power's controlled systems, the systems it is acquiring near
/// the Commander and the systems other Powers control near the Commander once the Power and the current system are known, again when the Commander or the Power changes,
/// at each new Powerplay cycle, <see cref="RefreshAfter"/> after the last fetch once the Commander has changed system,
/// and <see cref="RetryAfter"/> after a failure. Ranks again when the lists or the Commander's own reading of the
/// current system change. The fetch runs on the pool; everything else on the tick thread.
/// </summary>
public sealed class PowerplayOrdersWatch
{
    /// <summary>Light years from the Commander's system that the acquisition and rival searches reach.</summary>
    public const double AcquisitionReach = 100;

    public static readonly TimeSpan RefreshAfter = TimeSpan.FromHours(1);

    public static readonly TimeSpan RetryAfter = TimeSpan.FromMinutes(30);

    private readonly Func<string, DateTimeOffset, CancellationToken, Task<IReadOnlyList<PowerSystem>>> _controlled;
    private readonly Func<string, string, double, DateTimeOffset, CancellationToken, Task<IReadOnlyList<PowerSystem>>> _acquiring;
    private readonly Func<string, string, double, DateTimeOffset, CancellationToken, Task<IReadOnlyList<PowerSystem>>> _rivals;
    private readonly Func<CommanderGameState?> _gameState;
    private readonly ILogger<PowerplayOrdersWatch> _logger;

    private readonly ConcurrentQueue<Answer> _answers = new();

    private volatile PowerplayOrdersSnapshot? _snapshot;

    private bool _fetching;
    private DateTimeOffset? _lastFetchAt;
    private string? _lastFetchSystem;
    private DateTimeOffset? _lastFetchCycle;
    private DateTimeOffset? _listsCycle;
    private DateTimeOffset? _failedAt;
    private bool _rank;
    private JournalLocation? _readingKey;
    private PowerplayReading? _reading;

    /// <param name="controlled">The systems a Power controls, as <see cref="IStarSystemService.ControlledSystemsAsync"/> gives them.</param>
    /// <param name="acquiring">The systems a Power is acquiring near a system, as <see cref="IStarSystemService.AcquiredNearAsync"/> gives them.</param>
    /// <param name="rivals">The systems other Powers control near a system, as <see cref="IStarSystemService.RivalSystemsNearAsync"/> gives them.</param>
    public PowerplayOrdersWatch(
        Func<string, DateTimeOffset, CancellationToken, Task<IReadOnlyList<PowerSystem>>> controlled,
        Func<string, string, double, DateTimeOffset, CancellationToken, Task<IReadOnlyList<PowerSystem>>> acquiring,
        Func<string, string, double, DateTimeOffset, CancellationToken, Task<IReadOnlyList<PowerSystem>>> rivals,
        Func<CommanderGameState?> gameState,
        ILogger<PowerplayOrdersWatch> logger)
    {
        _controlled = controlled;
        _acquiring = acquiring;
        _rivals = rivals;
        _gameState = gameState;
        _logger = logger;
    }

    /// <summary>Starts the fetch off the tick thread; must return without waiting for it.</summary>
    public Action<Func<Task>> Dispatch { get; set; } = work => _ = Task.Run(work);

    /// <summary>The current Commander's lists and orders, or null when the Commander is not pledged. Any thread.</summary>
    public PowerplayOrdersSnapshot? Snapshot => _snapshot;

    /// <summary>Takes any finished fetch, ranks the orders again when their inputs changed, then starts a fetch when one is due.</summary>
    public void Poll(DateTimeOffset now)
    {
        var state = _gameState();
        var frontierId = state?.Identity.FrontierId;
        var power = state?.Pledge is { IsPledged: true } pledge ? pledge.Power : null;

        if (frontierId is not { Length: > 0 } || power is null)
        {
            _snapshot = null;
            Drain();
            return;
        }

        var snapshot = _snapshot;

        if (snapshot is null
            || !string.Equals(snapshot.FrontierId, frontierId, StringComparison.Ordinal)
            || !string.Equals(snapshot.Power, power, StringComparison.OrdinalIgnoreCase))
        {
            snapshot = new PowerplayOrdersSnapshot(frontierId, power, null, [], [], null, [], null, null, null);
            _lastFetchAt = null;
            _lastFetchSystem = null;
            _lastFetchCycle = null;
            _listsCycle = null;
            _failedAt = null;
            _readingKey = null;
            _reading = null;
            _rank = false;
        }

        while (_answers.TryDequeue(out var answer))
        {
            _fetching = false;

            if (!string.Equals(answer.FrontierId, frontierId, StringComparison.Ordinal)
                || !string.Equals(answer.Power, power, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (answer.Failure is { } failure)
            {
                _failedAt = answer.At;
                snapshot = snapshot with { Failure = failure, FailedAt = answer.At };
            }
            else
            {
                _failedAt = null;
                _listsCycle = answer.Cycle;
                _rank = true;
                snapshot = snapshot with
                {
                    Around = answer.Around,
                    Controlled = answer.Controlled,
                    Acquiring = answer.Acquiring,
                    Rivals = answer.Rivals,
                    ListsFetchedAt = answer.At,
                    Failure = null,
                    FailedAt = null,
                };
            }
        }

        var location = state!.Location;
        var key = ReadingKey(location);

        // The reading found at the first poll has no known time, so only one that changes while watched is used.
        if (key != _readingKey)
        {
            _reading = _readingKey is not null && key.StarSystem is { Length: > 0 }
                ? new PowerplayReading(location, state.Session.LastEventAt ?? now)
                : null;
            _readingKey = key;
            _rank = true;
        }

        if (_rank && _listsCycle is { } cycle)
        {
            _rank = false;
            snapshot = snapshot with
            {
                Orders = PowerplayOrders.Of(power, snapshot.Controlled, snapshot.Acquiring, _reading, cycle, snapshot.Rivals),
                ComputedAt = now,
            };
        }

        _snapshot = snapshot;

        if (_fetching || location.StarSystem is not { Length: > 0 } system)
        {
            return;
        }

        var cycleStart = PowerplayCapability.CycleStart(now);
        var first = _lastFetchAt is null;
        var newCycle = !first && cycleStart != _lastFetchCycle;
        var moved = _lastFetchAt is { } last
            && now - last >= RefreshAfter
            && !string.Equals(system, _lastFetchSystem, StringComparison.OrdinalIgnoreCase);
        var retry = _failedAt is { } failed && now - failed >= RetryAfter;

        if (!first && !newCycle && !moved && !retry)
        {
            return;
        }

        _fetching = true;
        _lastFetchAt = now;
        _lastFetchSystem = system;
        _lastFetchCycle = cycleStart;
        _failedAt = null;
        Dispatch(() => Fetch(frontierId, power, system, cycleStart, now));
    }

    /// <summary>The fields of a location that make the Commander's own Powerplay reading.</summary>
    private static JournalLocation ReadingKey(JournalLocation location) => JournalLocation.Unknown with
    {
        StarSystem = location.StarSystem,
        SystemAddress = location.SystemAddress,
        ControllingPower = location.ControllingPower,
        PowerplayState = location.PowerplayState,
        PowerplayStateControlProgress = location.PowerplayStateControlProgress,
        PowerplayStateReinforcement = location.PowerplayStateReinforcement,
        PowerplayStateUndermining = location.PowerplayStateUndermining,
        Powers = location.Powers,
        PowerplayConflictProgress = location.PowerplayConflictProgress,
    };

    private void Drain()
    {
        while (_answers.TryDequeue(out _))
        {
            _fetching = false;
        }
    }

    private async Task Fetch(string frontierId, string power, string around, DateTimeOffset cycle, DateTimeOffset at)
    {
        IReadOnlyList<PowerSystem> controlled = [];
        IReadOnlyList<PowerSystem> acquiring = [];
        IReadOnlyList<PowerSystem> rivals = [];
        string? failure = null;

        try
        {
            var controlling = _controlled(power, cycle, CancellationToken.None);
            var nearby = _acquiring(power, around, AcquisitionReach, cycle, CancellationToken.None);
            var others = _rivals(power, around, AcquisitionReach, cycle, CancellationToken.None);

            await Task.WhenAll(controlling, nearby, others).ConfigureAwait(false);

            controlled = await controlling.ConfigureAwait(false);
            acquiring = await nearby.ConfigureAwait(false);
            rivals = await others.ConfigureAwait(false);
        }
        catch (GalaxyUnavailableException ex)
        {
            failure = ex.Message;
        }
        catch (Exception ex)
        {
            failure = "The Powerplay lists could not be fetched.";
            _logger.LogInformation("Powerplay orders fetch failed: {Reason}", ex.GetType().Name);
        }
        finally
        {
            _answers.Enqueue(new Answer(frontierId, power, around, cycle, controlled, acquiring, rivals, failure, at));
        }
    }

    private sealed record Answer(
        string FrontierId,
        string Power,
        string Around,
        DateTimeOffset Cycle,
        IReadOnlyList<PowerSystem> Controlled,
        IReadOnlyList<PowerSystem> Acquiring,
        IReadOnlyList<PowerSystem> Rivals,
        string? Failure,
        DateTimeOffset At);
}
