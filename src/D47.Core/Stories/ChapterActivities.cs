using D47.Core.Adventures;
using D47.Core.Journal;
using D47.Core.Knowledge;

namespace D47.Core.Stories;

/// <summary>The Commander's careers, as the <c>Statistics</c> event groups them with Smuggling folded into Crime.</summary>
public enum Career
{
    Combat,
    Trading,
    Mining,
    Exploration,
    Exobiology,
    Passengers,
    SearchAndRescue,
    Crime,
}

/// <summary>What the Commander and the ship aboard must have for an activity to be drawn.</summary>
[Flags]
public enum ActivityGate
{
    None = 0,
    MiningKit = 1,
    SurfaceScanner = 2,
    BuggyBay = 4,
    Cabin = 8,
    Cargo = 16,
    Odyssey = 32,
    Danger = 64,
    SoldierDanger = 128,
}

/// <summary>One drawable activity: a trigger kind, the mission family for a mission, its career, gates and count range.</summary>
public sealed record DrawableActivity(
    TriggerKind Kind,
    string? Family,
    Career Career,
    ActivityGate Gates,
    int Min,
    int Max,
    bool PlaceBefore = false,
    bool? Organic = null)
{
    /// <summary>The key the activity is refused and remembered under.</summary>
    public string? Key => RefusedActivities.Key(Kind, Family);

    /// <summary>Whether the count is tons capped at the cargo capacity.</summary>
    public bool IsTons => Kind is TriggerKind.Sell or TriggerKind.Mine or TriggerKind.CarrierSell;

    /// <summary>Whether the count is credits, in steps of <see cref="ChapterActivities.CreditStep"/>.</summary>
    public bool IsCredits => Kind == TriggerKind.DataSale;
}

/// <summary>The table <see cref="ChapterDraw"/> draws from, and the gates it applies.</summary>
public static class ChapterActivities
{
    public const int CreditStep = 100_000;

    public const int CombatRankNeeded = 3;

    public const int EngineeredModulesNeeded = 3;

    public const int SoldierRankNeeded = 2;

    private static readonly string[] MiningWeapons = ["hpt_mininglaser", "hpt_mining_", "hpt_miningtoolv2"];

    private static readonly string[] CargoMissions = ["Mission_Delivery", "Mission_Collect", "Mission_Mining", "Mission_Smuggle", "Mission_Piracy"];

    private static readonly string[] CombatMissions = ["Mission_Massacre", "Mission_Assassinate"];

    private static readonly string[] OnFootCombat = ["Massacre", "Onslaught", "Assassination", "Defence"];

    private static readonly string[] Passenger = ["Mission_PassengerBulk", "Mission_PassengerVIP", "Mission_Sightseeing", "Mission_LongDistanceExpedition"];

    /// <summary>Every drawable activity, in table order.</summary>
    public static IReadOnlyList<DrawableActivity> All { get; } = Build();

    /// <summary>The gates the Commander and <paramref name="ship"/> pass.</summary>
    public static ActivityGate Held(RankState ranks, ShipLoadout ship, bool odyssey)
    {
        ArgumentNullException.ThrowIfNull(ranks);
        ArgumentNullException.ThrowIfNull(ship);

        var held = ActivityGate.None;

        if (ship.Modules.Any(module => MiningWeapons.Any(weapon => Fitted(module, weapon))) && ship.Modules.Any(module => Fitted(module, "int_refinery")))
        {
            held |= ActivityGate.MiningKit;
        }

        if (ship.Modules.Any(module => Fitted(module, "int_detailedsurfacescanner")))
        {
            held |= ActivityGate.SurfaceScanner;
        }

        if (ship.Modules.Any(module => Fitted(module, "int_buggybay")))
        {
            held |= ActivityGate.BuggyBay;
        }

        if (ship.Modules.Any(module => Fitted(module, "int_passengercabin") || Fitted(module, "int_mkii_passengercabin")))
        {
            held |= ActivityGate.Cabin;
        }

        if (ship.CargoCapacity > 0)
        {
            held |= ActivityGate.Cargo;
        }

        if (odyssey)
        {
            held |= ActivityGate.Odyssey;
        }

        if ((ranks.For("Combat")?.Rank ?? 0) >= CombatRankNeeded && ship.Modules.Count(module => module.Blueprint is not null) >= EngineeredModulesNeeded)
        {
            held |= ActivityGate.Danger;
        }

        if ((ranks.For("Soldier")?.Rank ?? 0) >= SoldierRankNeeded)
        {
            held |= ActivityGate.SoldierDanger;
        }

        return held;
    }

    /// <summary>The row an objective of this kind, mission family and organic flag is drawn from, or null for a place or milestone objective.</summary>
    public static DrawableActivity? Find(TriggerKind kind, string? family, bool? organic) =>
        All.FirstOrDefault(row =>
            row.Kind == kind
            && !NeedsFront(row)
            && (row.Family is null || string.Equals(row.Family, family?.Trim(), StringComparison.OrdinalIgnoreCase))
            && (row.Organic is null || organic is null || row.Organic == organic));

    /// <summary>Whether the row can only be done at a station or in a populated system: bounty, both bonds, conflict, sell, data sale, rescue and every mission.</summary>
    public static bool NeedsStation(DrawableActivity activity) =>
        activity.Kind is TriggerKind.Bounty or TriggerKind.Bond or TriggerKind.OnFootBond or TriggerKind.Conflict or TriggerKind.Sell
            or TriggerKind.DataSale or TriggerKind.Rescue or TriggerKind.Mission;

    /// <summary>Whether the row works for the campaign's chosen front: the faction objective, drawn only while a front is in reach and never matched back to a step.</summary>
    public static bool NeedsFront(DrawableActivity activity) => activity.Kind == TriggerKind.Faction;

    /// <summary>Whether the row stocks the Commander's fleet carrier with a <see cref="StockGood"/>: drawn only with one in reach, and never asked for by name.</summary>
    public static bool StocksCarrier(DrawableActivity activity) => activity.Kind == TriggerKind.CarrierSell;

    /// <summary>
    /// The activities the objectives of <paramref name="beats"/> hold, each with its step's trigger, its objective's index and the slot
    /// it was drawn as. A stock objective is one activity, on its sell step.
    /// </summary>
    public static IReadOnlyList<(AdventureTrigger Trigger, int Index, DrawnActivity Slot)> Drawn(IReadOnlyList<AdventureBeat> beats)
    {
        ArgumentNullException.ThrowIfNull(beats);

        return
        [
            .. beats
                .SelectMany((beat, index) => beat.Steps.Select(step => (step.Trigger, Index: index, Beat: beat)))
                .Where(step => step.Trigger.Kind == TriggerKind.CarrierSell || !CarrierStock.IsStep(step.Trigger))
                .Select(step => (step.Trigger, step.Index, step.Beat, Row: Find(step.Trigger.Kind, step.Trigger.MissionFamily, step.Trigger.Organic)))
                .Where(step => step.Row is not null)
                .Select(step => (step.Trigger, step.Index, StocksCarrier(step.Row!)
                    ? CarrierStock.Slot(step.Row!, step.Trigger, step.Beat)
                    : new DrawnActivity(step.Row!.Kind, step.Row.Family, step.Trigger.Count ?? step.Row.Min)
                    {
                        Organic = step.Trigger.Organic,
                        PlaceBefore = step.Row.PlaceBefore,
                        Ship = step.Trigger.Ship,
                    })),
        ];
    }

    /// <summary>Whether the row can only be done after docking at a station with Frontline Solutions in a system at war: the on-foot bond.</summary>
    public static bool NeedsFrontline(DrawableActivity activity) => activity.Kind == TriggerKind.OnFootBond;

    /// <summary>Whether the row can only be done in a conflict zone, which needs a system at war or in civil war: the space kill bond.</summary>
    public static bool NeedsWar(DrawableActivity activity) => activity.Kind == TriggerKind.Bond;

    /// <summary>The mission families whose names require faction states.</summary>
    public static IReadOnlySet<string> StateGatedFamilies { get; } =
        MissionCatalogue.All.Where(name => name.RequiredStates.Count > 0).Select(name => name.Family).ToHashSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>Whether the row is a mission of a family that requires faction states.</summary>
    public static bool NeedsStateInReach(DrawableActivity activity) =>
        activity.Kind == TriggerKind.Mission && activity.Family is { } family && StateGatedFamilies.Contains(family);

    /// <summary>Whether every gate named in a step event row's <c>needs</c> is in <paramref name="held"/>; a name that is no gate is never held.</summary>
    public static bool Passes(IReadOnlyList<string> needs, ActivityGate held) =>
        needs.All(name => Enum.TryParse<ActivityGate>(name, out var gate) && gate != ActivityGate.None && Enum.IsDefined(gate) && (gate & ~held) == ActivityGate.None);

    /// <summary>Whether the row's gates are all in <paramref name="held"/>.</summary>
    public static bool Passes(DrawableActivity activity, ActivityGate held) => (activity.Gates & ~held) == ActivityGate.None;

    /// <summary>The gates a ship has to pass itself: the ones <see cref="Held"/> reads from the loadout.</summary>
    public const ActivityGate ShipGates = ActivityGate.MiningKit | ActivityGate.SurfaceScanner | ActivityGate.BuggyBay | ActivityGate.Cabin | ActivityGate.Cargo | ActivityGate.Danger;

    /// <summary>What a ship has for the ship gates in <paramref name="gates"/>, as a list a sentence can name — "passenger cabins and cargo space"; null when none is a ship gate.</summary>
    public static string? ShipHas(ActivityGate gates)
    {
        var names = new List<string>();

        if (gates.HasFlag(ActivityGate.Cabin))
        {
            names.Add("passenger cabins");
        }

        if (gates.HasFlag(ActivityGate.MiningKit))
        {
            names.Add("mining laser and refinery");
        }

        if (gates.HasFlag(ActivityGate.SurfaceScanner))
        {
            names.Add("detailed surface scanner");
        }

        if (gates.HasFlag(ActivityGate.BuggyBay))
        {
            names.Add("SRV bay");
        }

        if (gates.HasFlag(ActivityGate.Cargo))
        {
            names.Add("cargo space");
        }

        if (gates.HasFlag(ActivityGate.Danger))
        {
            names.Add("engineered modules");
        }

        return names.Count switch
        {
            0 => null,
            1 => names[0],
            _ => $"{string.Join(", ", names.SkipLast(1))} and {names[^1]}",
        };
    }

    /// <summary>The ship gates of the step event row named <paramref name="name"/>, or none.</summary>
    public static ActivityGate EventGates(string? name) =>
        StepEventCatalogue.Default.Drawable.FirstOrDefault(row => string.Equals(row.Event, name, StringComparison.Ordinal)) is { } found
            ? found.Needs.Aggregate(ActivityGate.None, (all, need) => Enum.TryParse<ActivityGate>(need, out var gate) && Enum.IsDefined(gate) ? all | gate : all) & ShipGates
            : ActivityGate.None;

    private static bool Fitted(ShipModule module, string prefix) => module.Item.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);

    private static List<DrawableActivity> Build()
    {
        List<DrawableActivity> rows =
        [
            new(TriggerKind.Bounty, null, Career.Combat, ActivityGate.None, 3, 8),
            new(TriggerKind.Bond, null, Career.Combat, ActivityGate.Danger, 5, 15),
            new(TriggerKind.OnFootBond, null, Career.Combat, ActivityGate.Odyssey, 5, 15, PlaceBefore: true),
            new(TriggerKind.Conflict, null, Career.Combat, ActivityGate.Danger, 1, 2, PlaceBefore: true),
            new(TriggerKind.Faction, null, Career.Combat, ActivityGate.None, 1, 3),
            new(TriggerKind.Sell, null, Career.Trading, ActivityGate.Cargo, 10, 40),
            new(TriggerKind.CarrierSell, null, Career.Trading, ActivityGate.Cargo, 10, 20),
            new(TriggerKind.Mine, null, Career.Mining, ActivityGate.MiningKit | ActivityGate.Cargo, 10, 40),
            new(TriggerKind.Map, null, Career.Exploration, ActivityGate.SurfaceScanner, 2, 5),
            new(TriggerKind.Signal, null, Career.Exploration, ActivityGate.SurfaceScanner, 2, 4),
            new(TriggerKind.Codex, null, Career.Exploration, ActivityGate.None, 3, 6),
            new(TriggerKind.NewCodexPicture, null, Career.Exploration, ActivityGate.None, 1, 1),
            new(TriggerKind.CodexPicture, null, Career.Exploration, ActivityGate.None, 1, 1),
            new(TriggerKind.Wreck, null, Career.Exploration, ActivityGate.None, 1, 2),
            new(TriggerKind.Uss, null, Career.Exploration, ActivityGate.None, 2, 4),
            new(TriggerKind.Srv, null, Career.Exploration, ActivityGate.BuggyBay, 1, 3),
            new(TriggerKind.Boost, null, Career.Exploration, ActivityGate.None, 1, 2),
            new(TriggerKind.Discover, null, Career.Exploration, ActivityGate.None, 3, 8),
            new(TriggerKind.Footfall, null, Career.Exploration, ActivityGate.Odyssey, 1, 3),
            new(TriggerKind.DataSale, null, Career.Exploration, ActivityGate.None, 1_000_000, 5_000_000, Organic: false),
            new(TriggerKind.Organic, null, Career.Exobiology, ActivityGate.Odyssey, 3, 6),
            new(TriggerKind.DataSale, null, Career.Exobiology, ActivityGate.Odyssey, 1_000_000, 5_000_000, Organic: true),
            new(TriggerKind.Rescue, null, Career.SearchAndRescue, ActivityGate.None, 1, 4),
            new(TriggerKind.Salvage, null, Career.SearchAndRescue, ActivityGate.Cargo, 2, 6),
        ];

        foreach (var family in CombatMissions)
        {
            rows.Add(Mission(family, Career.Combat));
        }

        foreach (var family in OnFootCombat)
        {
            rows.Add(Mission("Mission_OnFoot_" + family, Career.Combat));
        }

        foreach (var family in new[] { "Mission_Courier", "Mission_Delivery", "Mission_Collect", "Mission_OnFoot_Delivery", "Mission_OnFoot_Collect" })
        {
            rows.Add(Mission(family, Career.Trading));
        }

        rows.Add(Mission("Mission_Mining", Career.Mining));

        foreach (var family in Passenger)
        {
            rows.Add(Mission(family, Career.Passengers));
        }

        foreach (var family in new[] { "Mission_Rescue", "Mission_Salvage", "Mission_OnFoot_Salvage", "Mission_OnFoot_Reboot", "Mission_OnFoot_RebootRestore" })
        {
            rows.Add(Mission(family, Career.SearchAndRescue));
        }

        foreach (var family in CrimeObjectives.Families.Concat(MissionFamilies.Offered.Where(MissionFamilies.IsIllegal)).Distinct(StringComparer.Ordinal))
        {
            rows.Add(Mission(family, Career.Crime));
        }

        return rows;
    }

    private static DrawableActivity Mission(string family, Career career)
    {
        var gates = ActivityGate.None;
        var onFoot = family.StartsWith("Mission_OnFoot_", StringComparison.Ordinal);

        if (family == "Mission_Mining")
        {
            gates |= ActivityGate.MiningKit;
        }

        if (Passenger.Contains(family))
        {
            gates |= ActivityGate.Cabin;
        }

        if (CargoMissions.Contains(family))
        {
            gates |= ActivityGate.Cargo;
        }

        if (onFoot)
        {
            gates |= ActivityGate.Odyssey;
        }

        if (CombatMissions.Contains(family))
        {
            gates |= ActivityGate.Danger;
        }
        else if (onFoot && OnFootCombat.Any(word => family.Contains(word, StringComparison.Ordinal)))
        {
            gates |= ActivityGate.SoldierDanger;
        }

        return new DrawableActivity(TriggerKind.Mission, family, career, gates, 2, 4, PlaceBefore: career == Career.Crime);
    }
}
