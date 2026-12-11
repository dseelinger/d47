using D47.Core.Audio;
using D47.Core.Capabilities.Builtin;
using D47.Core.Journal;
using D47.Core.Powerplay;
using D47.Core.Stories;

namespace D47.Core.Callouts;

/// <summary>
/// The pledged Power's handler: briefs the Powerplay order the Commander takes when the order taken changes, acknowledges
/// the merits earned while in the order's system, says when reinforcement overtakes undermining in a Defend order's system,
/// and reports the cycle when it ends. What is there at startup, or when the Commander changes, is seen and not said. Every
/// beat waits while the Commander is in a fight, in supercruise or a jump, or in an Operation.
/// </summary>
public sealed class PowerplayHandlerCallout(NearbyFight fight) : ICallout
{
    public const string CalloutId = "powerplay-handler";

    public const string Key = "powerplay.handler.briefing";

    public const string MeritsKey = "powerplay.handler.merits";

    public const string StandingKey = "powerplay.handler.standing";

    public const string CycleKey = "powerplay.handler.cycle";

    public const string AssignmentsKey = "powerplay.handler.assignments";

    /// <summary>How long after the last row is recorded the assignments are explained.</summary>
    public static readonly TimeSpan AssignmentsQuiet = TimeSpan.FromSeconds(15);

    /// <summary>The least time between two acknowledgements of merits.</summary>
    public static readonly TimeSpan MeritsGap = TimeSpan.FromMinutes(30);

    public string Id => CalloutId;

    /// <summary>The order taken by the Commander, or null where there is no store.</summary>
    public PowerplayOrderStore? Store { get; set; }

    /// <summary>The Commander's recorded assignments, or null where there is no store.</summary>
    public PowerplayAssignmentStore? Assignments { get; set; }

    /// <summary>The pledged Power's ranked orders, or null.</summary>
    public Func<PowerplayOrdersSnapshot?> Orders { get; set; } = () => null;

    /// <summary>The handler's voice for a Power, or null for the comms role's own.</summary>
    public Func<string, PinnedVoice?> Voice { get; set; } = _ => null;

    private readonly PowerplayStandingWatch _standing = new();

    private string? _commander;
    private (string Power, OrderKind Kind, string System)? _briefed;
    private (string Power, OrderKind Kind, string System)? _pending;
    private long _meritsSaid;
    private DateTimeOffset? _meritsAt;
    private bool _standingPending;
    private TakenOrder? _settled;
    private string? _explained;

    public IEnumerable<Announcement> Examine(CalloutContext context)
    {
        if (Store is null
            || context.State is not { Pledge.IsPledged: true } state
            || state.Identity.FrontierId is not { Length: > 0 } id)
        {
            Forget();
            return [];
        }

        var taken = PowerplayOrderTaking.Current(state, Store, context.Now);
        var identity = taken is null ? ((string, OrderKind, string)?)null : (taken.Power, taken.Kind, taken.System.ToUpperInvariant());

        if (context.IsPriming || !string.Equals(_commander, id, StringComparison.Ordinal))
        {
            Seed(id, taken, identity, state, context.Now);
            return [];
        }

        var held = Held(context);
        var said = new List<Announcement>();

        if (identity != _briefed)
        {
            _briefed = identity;
            _pending = identity;
            _standingPending = false;
            _meritsAt = null;
            _meritsSaid = 0;
            _standing.Clear();

            if (taken is not null)
            {
                var read = Orders()?.Orders.FirstOrDefault(each => PowerplayOrderTaking.Same(each, taken))?.Read;

                _standing.Start(taken, state, Orders(), context.Now, read ?? context.Now);
            }
        }

        if (taken is null)
        {
            _pending = null;
        }
        else
        {
            if (_pending is not null && !held)
            {
                _pending = null;

                if (Orders()?.Orders.FirstOrDefault(each => PowerplayOrderTaking.Same(each, taken)) is { } order)
                {
                    said.Add(Say(Key, PowerplayHandler.Briefing(order, taken.Power), taken.Power));
                }
            }

            _standingPending |= _standing.Overtaken(taken, state, Orders(), context.Now);

            if (_standingPending && !held)
            {
                _standingPending = false;
                said.Add(Say(StandingKey, PowerplayHandler.Standing(taken.Power, taken.System), taken.Power));
            }

            var earned = Earned(state, taken);

            _meritsSaid = Math.Min(_meritsSaid, earned);

            if (earned > _meritsSaid && !held && (_meritsAt is not { } last || context.Now - last >= MeritsGap))
            {
                _meritsSaid = earned;
                _meritsAt = context.Now;
                said.Add(Say(MeritsKey, PowerplayHandler.Merits(taken.Kind, taken.Power, taken.System, earned), taken.Power));
            }
        }

        if (Explain(id, state, taken, context.Now, held) is { } assignments)
        {
            said.Add(assignments);
        }

        if (Report(id, state, context.Now, held) is { } report)
        {
            said.Add(report);
        }

        return said;
    }

    /// <summary>Takes what is there now as already said.</summary>
    private void Seed(string id, TakenOrder? taken, (string, OrderKind, string)? identity, CommanderGameState state, DateTimeOffset now)
    {
        _commander = id;
        _briefed = identity;
        _pending = null;
        _settled = null;
        _standingPending = false;
        _meritsAt = null;
        _explained = Rows(id, now) is { Count: > 0 } rows ? PowerplayAssignmentFacts.Signature(rows) : null;
        _meritsSaid = taken is null ? 0 : Earned(state, taken);
        _standing.Start(taken, state, Orders(), now);
    }

    private IReadOnlyList<PowerplayAssignment> Rows(string id, DateTimeOffset now) =>
        Assignments?.Assignments(id, PowerplayCapability.CycleStart(now)) ?? [];

    /// <summary>
    /// Explains the assignments once, when 15 seconds have passed since the last row was recorded and the rows differ in
    /// activity or place from the ones last explained. A change in progress alone is not a difference.
    /// </summary>
    private Announcement? Explain(string id, CommanderGameState state, TakenOrder? taken, DateTimeOffset now, bool held)
    {
        var rows = Rows(id, now);

        if (rows.Count == 0)
        {
            _explained = null;

            return null;
        }

        var signature = PowerplayAssignmentFacts.Signature(rows);

        if (signature == _explained || held || now - rows.Max(row => row.Read) < AssignmentsQuiet || state.Pledge.Power is not { } power)
        {
            return null;
        }

        _explained = signature;

        var systems = (PowerplayOrdersAnswer.Usable(state, Orders())?.Orders ?? [])
            .Select(order => order.System)
            .Concat(taken is null ? [] : [taken.System])
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        return Say(AssignmentsKey, PowerplayHandler.Assignments(power, rows, systems.Contains, now), power);
    }

    /// <summary>
    /// Reports the cycle for an order recorded in the cycle before this one, then removes the record. A record from any
    /// earlier cycle, or for another Power than the pledged one, is removed and nothing is said.
    /// </summary>
    private Announcement? Report(string id, CommanderGameState state, DateTimeOffset now, bool held)
    {
        var cycleStart = PowerplayCapability.CycleStart(now);

        if (Store!.Latest(id) is not { } record || record.CycleStart >= cycleStart || record == _settled)
        {
            return null;
        }

        var previous = PowerplayCapability.CycleStart(cycleStart.AddTicks(-1));
        var merits = state.CycleMerits;
        var reportable = record.CycleStart == previous
            && string.Equals(record.Power, state.Pledge.Power, StringComparison.OrdinalIgnoreCase)
            && (merits.Power is null || string.Equals(record.Power, merits.Power, StringComparison.OrdinalIgnoreCase));

        if (reportable && held)
        {
            return null;
        }

        _settled = record;
        _ = Store.Drop(id);

        if (!reportable)
        {
            return null;
        }

        var inSystem = record.SystemAddress == 0 ? 0 : merits.EarnedIn(record.SystemAddress, previous, cycleStart);

        return Say(CycleKey, PowerplayHandler.CycleReport(record.Kind, record.Power, record.System, inSystem, merits.Between(previous, cycleStart)), record.Power);
    }

    private Announcement Say(string key, PowerplayHandlerLine line, string power) =>
        new(key, line.Text)
        {
            Voice = VoiceRole.Comms,
            Speaker = PowerplayHandler.Speaker,
            InRoleVoice = true,
            Pinned = Voice(power),
            Handler = line,
        };

    /// <summary>The merits earned while in the order's system since the order was taken.</summary>
    private static long Earned(CommanderGameState state, TakenOrder taken) =>
        taken.SystemAddress == 0
            ? 0
            : state.CycleMerits.EarnedIn(taken.SystemAddress, taken.Taken, DateTimeOffset.MaxValue);

    private void Forget()
    {
        _commander = null;
        _briefed = null;
        _pending = null;
        _settled = null;
        _standingPending = false;
        _meritsAt = null;
        _meritsSaid = 0;
        _explained = null;
        _standing.Clear();
    }

    /// <summary>Whether the beats wait: in a fight, in supercruise or a jump, or in an Operation.</summary>
    private bool Held(CalloutContext context) =>
        context.Status.Has(StatusFlags.Supercruise)
        || context.Status.Has(StatusFlags.FsdJump)
        || context.Status.Has(StatusFlags.FsdCharging)
        || context.InOperation
        || fight.On(context.Now, context.Status);
}
