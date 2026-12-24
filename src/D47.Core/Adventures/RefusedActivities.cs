namespace D47.Core.Adventures;

/// <summary>
/// The activities a Commander has refused in a story, kept as keys: a counted or engineer kind in lower case, and for a
/// mission with a family <c>mission:</c> and the family, and for an event step <c>event:</c>, the event and for a tool run the tool.
/// Place kinds are never refused.
/// </summary>
public static class RefusedActivities
{
    private const string MissionKey = "mission";
    private const string EventKey = "event";

    /// <summary>The key a beat of this kind and mission family is refused under, or null for a place kind.</summary>
    public static string? Key(TriggerKind kind, string? family, string? eventName = null, string? tool = null)
    {
        if (kind < TriggerKind.Bounty)
        {
            return null;
        }

        if (kind == TriggerKind.Event && !string.IsNullOrWhiteSpace(eventName))
        {
            return string.IsNullOrWhiteSpace(tool) ? $"{EventKey}:{eventName.Trim()}" : $"{EventKey}:{eventName.Trim()}:{tool.Trim()}";
        }

        return kind == TriggerKind.Mission && !string.IsNullOrWhiteSpace(family)
            ? $"{MissionKey}:{family.Trim()}"
            : kind.ToString().ToLowerInvariant();
    }

    /// <summary>The key a step is refused under; every step of a stock objective has the key of its sell step.</summary>
    public static string? Key(AdventureTrigger trigger)
    {
        ArgumentNullException.ThrowIfNull(trigger);

        return Stories.CarrierStock.IsStep(trigger)
            ? Key(TriggerKind.CarrierSell, null)
            : Key(trigger.Kind, trigger.MissionFamily, trigger.Event, ToolOf(trigger.Where));
    }

    /// <summary>The <c>Tool</c> value among an event step's field tests, or null.</summary>
    public static string? ToolOf(EventFilter where) => where.FirstOrDefault(pair => pair.Field == "Tool")?.Value;

    /// <summary>Whether a beat of this kind and mission family is one of the refused activities.</summary>
    public static bool Refuses(IReadOnlyList<string>? refused, TriggerKind kind, string? family, string? eventName = null, string? tool = null)
    {
        if (refused is null || kind < TriggerKind.Bounty)
        {
            return false;
        }

        var eventKey = Key(kind, family, eventName, tool);

        foreach (var key in refused)
        {
            if (key.StartsWith(EventKey + ":", StringComparison.Ordinal))
            {
                if (kind == TriggerKind.Event && string.Equals(key, eventKey, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                continue;
            }

            if (key.StartsWith(MissionKey + ":", StringComparison.Ordinal))
            {
                if (kind == TriggerKind.Mission
                    && !string.IsNullOrWhiteSpace(family)
                    && family.Trim().StartsWith(key[(MissionKey.Length + 1)..], StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            else if (string.Equals(key, kind.ToString(), StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>What a refused activity is, as something the Commander does: "collect bounties", "complete courier missions".</summary>
    public static string Phrase(string key)
    {
        ArgumentNullException.ThrowIfNull(key);

        if (key.StartsWith(MissionKey + ":", StringComparison.Ordinal))
        {
            return $"complete {MissionFamilies.Word(key[(MissionKey.Length + 1)..])} missions";
        }

        if (key.StartsWith(EventKey + ":", StringComparison.Ordinal))
        {
            var parts = key.Split(':');

            return parts.Length > 2 ? $"say the command for the {parts[2]} tool" : $"do what the {parts[1]} event step asks";
        }

        return Enum.TryParse<TriggerKind>(key, ignoreCase: true, out var kind) ? Phrase(kind) : key;
    }

    /// <summary>The activity a beat of this kind asks for, or null for a place kind.</summary>
    public static string? Phrase(TriggerKind kind, string? family) => Key(kind, family) is { } key ? Phrase(key) : null;

    private static string Phrase(TriggerKind kind) => kind switch
    {
        TriggerKind.Bounty => "collect bounties",
        TriggerKind.Bond => "earn combat kill bonds",
        TriggerKind.OnFootBond => "earn kill bonds on foot",
        TriggerKind.Mission => "complete missions",
        TriggerKind.Sell => "sell cargo",
        TriggerKind.Mine => "mine and refine",
        TriggerKind.OnFoot => "step out on foot onto planets",
        TriggerKind.Collect => "collect items on foot",
        TriggerKind.Organic => "analyse organic samples",
        TriggerKind.Map => "map bodies with the surface mapper",
        TriggerKind.Signal => "survey bodies with signals",
        TriggerKind.Wreck => "touch down at crashed ships",
        TriggerKind.Codex => "log codex entries",
        TriggerKind.CodexPicture => "save your own picture for a codex entry",
        TriggerKind.NewCodexPicture => "log a new codex entry and save your own picture for it",
        TriggerKind.DataSale => "sell exploration data",
        TriggerKind.Salvage => "pick up cargo canisters",
        TriggerKind.Uss => "drop into signal sources",
        TriggerKind.Rescue => "hand in rescue items",
        TriggerKind.Engineer => "work toward an engineer",
        TriggerKind.Srv => "launch the SRV",
        TriggerKind.Crew => "hire crew",
        TriggerKind.SuitMod => "apply suit mods",
        TriggerKind.Livery => "change your ship's livery",
        TriggerKind.CarrierBuy => "buy a fleet carrier",
        TriggerKind.CarrierJump => "jump a fleet carrier",
        TriggerKind.Wing => "join a wing",
        TriggerKind.Multicrew => "join another Commander's crew",
        TriggerKind.Squadron => "join a squadron",
        TriggerKind.SquadronFound => "found a squadron",
        TriggerKind.Conflict => "take part in wars and elections",
        TriggerKind.Faction => "work for a faction",
        TriggerKind.Reach => "fit out a ship that can reach the beacon",
        TriggerKind.Boost => "boost off jet cones",
        TriggerKind.Footfall => "walk where no one has walked",
        TriggerKind.Discover => "scan bodies no one has discovered",
        TriggerKind.Contribute => "deliver cargo to colonisation construction sites",
        TriggerKind.Claim => "claim a system for colonisation",
        TriggerKind.Unlock => "unlock technology at a tech broker",
        TriggerKind.Pledge => "pledge to a Power",
        TriggerKind.PowerRank => "rise through a Power's ranks",
        TriggerKind.MissionTaken => "take missions",
        TriggerKind.MissionDestination => "fly a mission to its destination",
        TriggerKind.MissionComplete => "complete a mission they took",
        TriggerKind.MissionAbandon => "abandon a mission they took",
        TriggerKind.Choice => "choose between options",
        TriggerKind.Event => "do what an event step asks",
        TriggerKind.CarrierLoad => "load cargo on your fleet carrier",
        TriggerKind.CarrierPark => "park your fleet carrier in a system",
        TriggerKind.CarrierSell => "stock your fleet carrier for other Commanders",
        _ => kind.ToString().ToLowerInvariant(),
    };
}
