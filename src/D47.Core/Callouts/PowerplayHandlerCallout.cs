using D47.Core.Audio;
using D47.Core.Capabilities.Builtin;
using D47.Core.Journal;
using D47.Core.Powerplay;
using D47.Core.Stories;

namespace D47.Core.Callouts;

/// <summary>
/// The pledged Power's handler: briefs the Powerplay order the Commander takes when the order taken changes. The order
/// already taken at startup, or when the Commander changes, is seen and not said. The briefing waits while the Commander
/// is in a fight, in supercruise or a jump, or in an Operation.
/// </summary>
public sealed class PowerplayHandlerCallout(NearbyFight fight) : ICallout
{
    public const string CalloutId = "powerplay-handler";

    public const string Key = "powerplay.handler.briefing";

    public string Id => CalloutId;

    /// <summary>The order taken by the Commander, or null where there is no store.</summary>
    public PowerplayOrderStore? Store { get; set; }

    /// <summary>The pledged Power's ranked orders, or null.</summary>
    public Func<PowerplayOrdersSnapshot?> Orders { get; set; } = () => null;

    /// <summary>The handler's voice for a Power, or null for the comms role's own.</summary>
    public Func<string, PinnedVoice?> Voice { get; set; } = _ => null;

    private string? _commander;
    private (string Power, OrderKind Kind, string System)? _briefed;
    private (string Power, OrderKind Kind, string System)? _pending;

    public IEnumerable<Announcement> Examine(CalloutContext context)
    {
        if (Store is null
            || context.State is not { Pledge.IsPledged: true } state
            || state.Identity.FrontierId is not { Length: > 0 } id)
        {
            _commander = null;
            _briefed = null;
            _pending = null;
            return [];
        }

        var taken = PowerplayOrderTaking.Current(state, Store, context.Now);
        var identity = taken is null ? ((string, OrderKind, string)?)null : (taken.Power, taken.Kind, taken.System.ToUpperInvariant());

        if (context.IsPriming || !string.Equals(_commander, id, StringComparison.Ordinal))
        {
            _commander = id;
            _briefed = identity;
            _pending = null;
            return [];
        }

        if (identity != _briefed)
        {
            _briefed = identity;
            _pending = identity;
        }

        if (_pending is null || taken is null || Held(context))
        {
            return [];
        }

        _pending = null;

        var order = Orders()?.Orders.FirstOrDefault(each => PowerplayOrderTaking.Same(each, taken));

        if (order is null)
        {
            return [];
        }

        var line = PowerplayHandler.Briefing(order, taken.Power);

        return
        [
            new Announcement(Key, line.Text)
            {
                Voice = VoiceRole.Comms,
                Speaker = PowerplayHandler.Speaker,
                InRoleVoice = true,
                Pinned = Voice(taken.Power),
                Handler = line,
            },
        ];
    }

    /// <summary>Whether the briefing waits: in a fight, in supercruise or a jump, or in an Operation.</summary>
    private bool Held(CalloutContext context) =>
        context.Status.Has(StatusFlags.Supercruise)
        || context.Status.Has(StatusFlags.FsdJump)
        || context.Status.Has(StatusFlags.FsdCharging)
        || context.InOperation
        || fight.On(context.Now, context.Status);
}
