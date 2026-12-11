using D47.Core.Capabilities.Builtin;
using D47.Core.Journal;

namespace D47.Core.Powerplay;

/// <summary>
/// Watches readings of a Defend order's system for reinforcement reaching undermining after a reading that showed it
/// below. A reading is the controlled-systems list's entry for the system when it is from this cycle, or the
/// Commander's own reading of the system when it changes while watched. Each reading is used once, in time order.
/// </summary>
public sealed class PowerplayStandingWatch
{
    private bool? _below;
    private DateTimeOffset _readAt = DateTimeOffset.MinValue;
    private (long? Reinforcement, long? Undermining)? _own;

    /// <summary>Forgets every reading.</summary>
    public void Clear()
    {
        _below = null;
        _readAt = DateTimeOffset.MinValue;
        _own = null;
    }

    /// <summary>
    /// Takes the readings there are now as already seen. A Defend order just taken counts as below, since it was ranked
    /// from a reading that showed undermining ahead, read at <paramref name="orderRead"/>.
    /// </summary>
    public void Start(TakenOrder? taken, CommanderGameState state, PowerplayOrdersSnapshot? snapshot, DateTimeOffset now, DateTimeOffset? orderRead = null)
    {
        ArgumentNullException.ThrowIfNull(state);

        Clear();

        if (taken is not { Kind: OrderKind.Defend })
        {
            return;
        }

        _own = Own(taken, state);

        if (orderRead is { } read)
        {
            _below = true;
            _readAt = read;
        }

        if (Listed(taken, snapshot, now) is { } listed && listed.At > _readAt)
        {
            _below = !Leads(listed.Reinforcement, listed.Undermining);
            _readAt = listed.At;
        }
    }

    /// <summary>Whether a reading not yet seen shows reinforcement at or above undermining after one that showed it below.</summary>
    public bool Overtaken(TakenOrder taken, CommanderGameState state, PowerplayOrdersSnapshot? snapshot, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(taken);
        ArgumentNullException.ThrowIfNull(state);

        if (taken.Kind != OrderKind.Defend)
        {
            return false;
        }

        var readings = new List<(DateTimeOffset At, long? Reinforcement, long? Undermining)>();

        if (Listed(taken, snapshot, now) is { } listed && listed.At > _readAt)
        {
            readings.Add(listed);
        }

        var own = Own(taken, state);

        if (own != _own && own is { } reading)
        {
            readings.Add((now, reading.Reinforcement, reading.Undermining));
        }

        _own = own;

        var overtaken = false;

        foreach (var (at, reinforcement, undermining) in readings.OrderBy(entry => entry.At))
        {
            var leads = Leads(reinforcement, undermining);

            overtaken |= leads && _below == true;
            _below = !leads;
            _readAt = at;
        }

        return overtaken;
    }

    private static bool Leads(long? reinforcement, long? undermining) => (reinforcement ?? 0) >= (undermining ?? 0);

    private static (DateTimeOffset At, long? Reinforcement, long? Undermining)? Listed(TakenOrder taken, PowerplayOrdersSnapshot? snapshot, DateTimeOffset now)
    {
        var cycleStart = PowerplayCapability.CycleStart(now);

        var system = snapshot?.Controlled.FirstOrDefault(each =>
            taken.SystemAddress != 0 && each.SystemAddress != 0
                ? each.SystemAddress == taken.SystemAddress
                : string.Equals(each.Name, taken.System, StringComparison.OrdinalIgnoreCase));

        return system is { UpdatedAt: { } at } && at >= cycleStart && (system.Reinforcement is not null || system.Undermining is not null)
            ? (at, system.Reinforcement, system.Undermining)
            : null;
    }

    private static (long? Reinforcement, long? Undermining)? Own(TakenOrder taken, CommanderGameState state)
    {
        var location = state.Location;

        var here = taken.SystemAddress != 0 && location.SystemAddress is not null
            ? location.SystemAddress == taken.SystemAddress
            : string.Equals(location.StarSystem, taken.System, StringComparison.OrdinalIgnoreCase);

        return here && (location.PowerplayStateReinforcement is not null || location.PowerplayStateUndermining is not null)
            ? (location.PowerplayStateReinforcement, location.PowerplayStateUndermining)
            : null;
    }
}
