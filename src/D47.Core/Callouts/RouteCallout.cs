using D47.Core.Journal;
using Microsoft.Extensions.Logging;

namespace D47.Core.Callouts;

/// <summary>
/// Progress along a plotted route (Phase 8, "Route Progress"): how many jumps are left, what the next
/// system is, and what is hazardous ahead.
/// </summary>
/// <param name="logger">
/// Where to say that neither the journal nor the remembered loadouts can describe the ship (#337).
/// </param>
public sealed class RouteCallout(ILogger? logger = null) : ICallout
{
    public string Id => "route";

    /// <summary>Withdrawn when the Commander plots or clears a route in the game.</summary>
    public Conversation.NeutronOffer? Offer { get; init; }

    /// <summary>Withdrawn with <see cref="Offer"/>.</summary>
    public Conversation.PassengerStopOffer? PassengerStop { get; init; }

    /// <summary>Withdrawn with <see cref="Offer"/>.</summary>
    public Conversation.MissionStopOffer? MissionStop { get; init; }

    /// <summary>How often to say how far there is left to go, in jumps.</summary>
    public int EveryNJumps { get; set; } = 5;

    private static readonly TimeSpan ProgressCooldown = TimeSpan.FromSeconds(20);

    private string? _lastAnnouncedSystem;
    private int _jumpsSinceProgress;

    public IEnumerable<Announcement> Examine(CalloutContext context)
    {
        if (!context.IsPriming && context.Events.Any(e => e.Kind is "NavRoute" or "NavRouteClear"))
        {
            Offer?.Withdraw();
            PassengerStop?.Withdraw();
            MissionStop?.Withdraw();
        }

        if (context.State is not { } state)
        {
            yield break;
        }

        // Counted from the events rather than from the route file's own remaining count: the file is not
        // rewritten as the Commander advances, so it cannot say how far along they are.
        var jumped = context.Events.Any(journalEvent => journalEvent.Kind == "FSDJump");

        if (!jumped)
        {
            yield break;
        }

        _jumpsSinceProgress++;

        if (context.IsPriming)
        {
            yield break;
        }

        var current = state.Location.StarSystem;

        // When Elite's route target no longer matches the route file, only the target is known: the next system
        // and the count.
        if (context.LiveRoute is { Changed: true, Target: { } target })
        {
            _lastAnnouncedSystem = current;

            foreach (var announcement in Speak(state, target.StarSystem, target.StarClass, target.JumpsRemaining))
            {
                yield return announcement;
            }

            yield break;
        }

        var ahead = context.Route.Ahead(current);

        if (ahead.Count == 0)
        {
            // Said once per arrival, and only in the last system of the route.
            if (context.Route.IsAtEnd(current) && !string.Equals(_lastAnnouncedSystem, current, StringComparison.OrdinalIgnoreCase))
            {
                _lastAnnouncedSystem = current;
                _jumpsSinceProgress = 0;

                yield return new Announcement(
                    "route.arrived", $"Route complete. {current}.");
            }

            yield break;
        }

        _lastAnnouncedSystem = current;

        var next = ahead[0];

        foreach (var announcement in Speak(state, next.StarSystem, next.StarClass, ahead.Count))
        {
            yield return announcement;
        }

        // Speak resets the count on a reporting jump.
        if (_jumpsSinceProgress != 0)
        {
            yield break;
        }

        // Hazards further out, so a neutron star four jumps away is not a surprise.
        var upcoming = ahead.Skip(1).Take(EveryNJumps).Where(hop => hop.Hazardous).ToArray();

        if (upcoming.Length > 0)
        {
            var named = string.Join(", ", upcoming.Select(hop => $"{hop.StarSystem} ({StarClasses.Speak(hop.StarClass)})"));

            yield return new Announcement("route.ahead", $"Ahead on the route: {named}.")
            {
                Cooldown = TimeSpan.FromMinutes(2),
            };
        }
    }

    /// <summary>One line: the hazard on the next jump, the jumps left and the next system on a reporting jump, or both together.</summary>
    private IEnumerable<Announcement> Speak(CommanderGameState state, string nextSystem, string? nextClass, int remaining)
    {
        var reporting = EveryNJumps > 0 && _jumpsSinceProgress >= EveryNJumps;
        var left = $"{remaining} jump{(remaining == 1 ? "" : "s")} remaining.";

        if (reporting)
        {
            _jumpsSinceProgress = 0;
        }

        // A hazard on the very next jump is said whether or not this is a reporting jump.
        if (StarClasses.IsHazardous(nextClass))
        {
            yield return new Announcement(
                "route.hazard",
                (reporting
                    ? $"{left} Next is {StarClasses.Speak(nextClass)}, {nextSystem}. "
                    : $"Next jump is {StarClasses.Speak(nextClass)} at {nextSystem}. ")
                + "Throttle down on arrival.",
                CalloutUrgency.Urgent)
            {
                // Shorter on a reporting jump, so a hazard line said just before does not silence the report.
                Cooldown = reporting ? ProgressCooldown : TimeSpan.FromMinutes(1),
            };

            yield break;
        }

        if (!reporting)
        {
            yield break;
        }

        var report = $"{left} Next is {nextSystem}";

        // Scoopability of the next star, stated only when the class is actually known.
        var scoopable = state.Fitted(ShipLoadout.FuelScoop, "FSDJump", logger) is false
            ? null
            : StarClasses.IsScoopable(nextClass);

        report += scoopable switch
        {
            true => ", scoopable.",
            false => $", {StarClasses.Speak(nextClass)} — not scoopable.",
            null => ".",
        };

        yield return new Announcement("route.progress", report)
        {
            Cooldown = ProgressCooldown,
        };
    }
}

/// <summary>
/// Flavour during a longer-than-normal hyperspace jump (Phase 8, "Remark on an unusually long jump").
/// </summary>
public sealed class LongJumpCallout : ICallout
{
    public const string Key = "jump.long";

    public string Id => "hyperspace-tunnel-delay";

    /// <summary>Configurable, defaulting to the 20 seconds the checklist specifies.</summary>
    public TimeSpan Threshold { get; set; } = TimeSpan.FromSeconds(20);

    private DateTimeOffset? _enteredHyperspaceAt;
    private bool _remarked;

    public IEnumerable<Announcement> Examine(CalloutContext context)
    {
        foreach (var journalEvent in context.Events)
        {
            // Hyperspace only.
            if (journalEvent.Kind == "StartJump" && journalEvent.String("JumpType") == "Hyperspace")
            {
                _enteredHyperspaceAt = context.Now;
                _remarked = false;
            }
            else if (journalEvent.Kind == "FSDJump")
            {
                // Arrived.
                _enteredHyperspaceAt = null;
                _remarked = false;
            }
        }

        if (_remarked || context.IsPriming || _enteredHyperspaceAt is not { } entered)
        {
            yield break;
        }

        var elapsed = context.Now - entered;

        if (elapsed < Threshold)
        {
            yield break;
        }

        _remarked = true;

        var destination = context.State?.Location.JumpDestination;

        yield return new Announcement(
            Key,
            destination is null
                ? $"That is a long one. {(int)elapsed.TotalSeconds} seconds in the tunnel so far."
                : $"A long crossing to {destination}. {(int)elapsed.TotalSeconds} seconds so far.");
    }
}
