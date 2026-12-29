using D47.Core.Adventures;

namespace D47.Core.Stories;

/// <summary>What a ship has to be able to do for an objective.</summary>
public enum ShipAbility
{
    Fight,
    Cabins,
    MiningKit,
    SurfaceScanner,
    BuggyBay,
    Cargo,
}

/// <summary>One thing the chapter still needs of a ship.</summary>
/// <param name="IsCurrent">Whether the objective the story waits on now has the need.</param>
/// <param name="After">The system of the objective before the one with the need; null when that has none, or the need is the current objective's.</param>
public sealed record ShipNeed(ShipAbility Ability, bool IsCurrent, string? After);

/// <summary>What ship the rest of a chapter needs, without saying what for. Reads triggers only.</summary>
public static class ShipClues
{
    private static readonly string[] FightFamilies = ["Mission_Massacre", "Mission_Assassinate", "Mission_Piracy"];

    private static readonly HashSet<string> FightEvents = new(StringComparer.Ordinal)
    {
        "Bounty", "FactionKillBond", "CapShipBond", "Interdicted", "EscapeInterdiction", "Interdiction",
    };

    private static readonly (ActivityGate Gate, ShipAbility Ability)[] Gates =
    [
        (ActivityGate.Cabin, ShipAbility.Cabins),
        (ActivityGate.MiningKit, ShipAbility.MiningKit),
        (ActivityGate.SurfaceScanner, ShipAbility.SurfaceScanner),
        (ActivityGate.BuggyBay, ShipAbility.BuggyBay),
        (ActivityGate.Cargo, ShipAbility.Cargo),
    ];

    /// <summary>
    /// The needs of the current objective and those after it, nearest first, each ability once. Empty unless the chapter is
    /// under way. The steps of an option not chosen are left out.
    /// </summary>
    public static IReadOnlyList<ShipNeed> Of(AdventureStanding standing)
    {
        ArgumentNullException.ThrowIfNull(standing);

        if (!standing.Adventure.IsActive || standing.CurrentBeat is null)
        {
            return [];
        }

        var ahead = Ahead(standing);
        var needs = new List<ShipNeed>();

        for (var index = 0; index < ahead.Count; index++)
        {
            foreach (var ability in Abilities(ahead[index], standing))
            {
                if (needs.All(need => need.Ability != ability))
                {
                    var after = index == 0 ? null : ahead[index - 1].System?.Trim();

                    needs.Add(new ShipNeed(ability, index == 0, after is { Length: > 0 } ? after : null));
                }
            }
        }

        return needs;
    }

    /// <summary>The nearest need the ship aboard, which passes the gates in <paramref name="held"/>, lacks; a fight is always lacked.</summary>
    public static ShipNeed? Lacking(IReadOnlyList<ShipNeed> needs, ActivityGate held)
    {
        ArgumentNullException.ThrowIfNull(needs);

        return needs.FirstOrDefault(need =>
            need.Ability == ShipAbility.Fight || !held.HasFlag(Gates.First(row => row.Ability == need.Ability).Gate));
    }

    /// <summary>"Bring a ship that can fight: you need it after NLTT 10259."</summary>
    public static string Said(ShipNeed need)
    {
        ArgumentNullException.ThrowIfNull(need);

        var ship = $"a ship that {Phrase(need.Ability)}";

        return need.IsCurrent
            ? $"This needs {ship}."
            : $"Bring {ship}: you need it {(need.After is { } system ? $"after {system}" : "later in this chapter")}.";
    }

    private static string Phrase(ShipAbility ability) => ability switch
    {
        ShipAbility.Fight => "can fight",
        ShipAbility.Cabins => "has passenger cabins",
        ShipAbility.MiningKit => "has a mining laser and refinery",
        ShipAbility.SurfaceScanner => "has a detailed surface scanner",
        ShipAbility.BuggyBay => "has an SRV bay",
        _ => "has cargo space",
    };

    /// <summary>The triggers from the current step to the chapter's last, stopping at a chosen option that ends the chapter.</summary>
    private static List<AdventureTrigger> Ahead(AdventureStanding standing)
    {
        var ahead = new List<AdventureTrigger>();

        for (var beat = standing.Current; beat < standing.Adventure.Beats.Count; beat++)
        {
            ahead.AddRange(standing.StepsOf(beat).Skip(beat == standing.Current ? standing.CurrentStep : 0).Select(step => step.Trigger));

            if (standing.Adventure.Beats[beat] is { OpensWithChoice: true } choice
                && standing.Chosen.TryGetValue(beat, out var option)
                && choice.Steps[0].Options.ElementAtOrDefault(option)?.Ending is not null)
            {
                break;
            }
        }

        return ahead;
    }

    private static IEnumerable<ShipAbility> Abilities(AdventureTrigger trigger, AdventureStanding standing)
    {
        var family = Family(trigger, standing);

        if (NeedsFight(trigger, family))
        {
            yield return ShipAbility.Fight;
        }

        var gates = GatesOf(trigger, family);

        foreach (var (gate, ability) in Gates)
        {
            if (gates.HasFlag(gate))
            {
                yield return ability;
            }
        }
    }

    private static bool NeedsFight(AdventureTrigger trigger, string? family) => trigger.Kind switch
    {
        TriggerKind.Bounty or TriggerKind.Bond or TriggerKind.Conflict => true,
        TriggerKind.Event => trigger.Event is { } name && FightEvents.Contains(name),
        _ => family is not null && FightFamilies.Any(fight => family.StartsWith(fight, StringComparison.OrdinalIgnoreCase)),
    };

    private static ActivityGate GatesOf(AdventureTrigger trigger, string? family)
    {
        if (CarrierStock.IsSource(trigger))
        {
            return CarrierStock.For(trigger.Commodity)?.Gates ?? ActivityGate.None;
        }

        return trigger.Kind switch
        {
            TriggerKind.Event => ChapterActivities.EventGates(trigger.Event),
            TriggerKind.CarrierLoad => ActivityGate.Cargo,

            // The goods are on the carrier by then.
            TriggerKind.CarrierSell => ActivityGate.None,
            _ => ChapterActivities.Find(family is null ? trigger.Kind : TriggerKind.Mission, family, trigger.Organic)?.Gates ?? ActivityGate.None,
        };
    }

    /// <summary>The mission family of a step that takes, flies to or completes a mission, found by its handle when the step names none.</summary>
    private static string? Family(AdventureTrigger trigger, AdventureStanding standing)
    {
        if (trigger.Kind is not (TriggerKind.Mission or TriggerKind.MissionTaken or TriggerKind.MissionDestination or TriggerKind.MissionComplete))
        {
            return null;
        }

        var family = trigger.MissionFamily;

        if (string.IsNullOrWhiteSpace(family) && trigger.Handle is { } handle)
        {
            family = Enumerable.Range(0, standing.Adventure.Beats.Count)
                .SelectMany(standing.StepsOf)
                .Select(step => step.Trigger)
                .FirstOrDefault(taken => taken.Kind == TriggerKind.MissionTaken && string.Equals(taken.Handle, handle, StringComparison.OrdinalIgnoreCase))
                ?.MissionFamily;
        }

        return string.IsNullOrWhiteSpace(family) ? null : family.Trim();
    }
}
