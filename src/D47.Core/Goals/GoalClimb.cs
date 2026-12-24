using D47.Core.Adventures;
using D47.Core.Engineers;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Stories;

namespace D47.Core.Goals;

/// <summary>
/// What a story chapter does for one Goals area: an objective it must hold, or the ladder one of its drawn activities
/// earns. Exactly one of <see cref="Objective"/> and <see cref="Draw"/> is set.
/// </summary>
public sealed record GoalClimbStep(string Key)
{
    /// <summary>The objective the chapter must hold, or null for a drawn activity.</summary>
    public AdventureTrigger? Objective { get; init; }

    /// <summary>The journal key of the ladder one drawn activity must earn, or null for an objective.</summary>
    public string? Draw { get; init; }

    /// <summary>The area as the chapter writer is told it: "Combat rank", "ship collection".</summary>
    public string Area => (GoalCatalogue.CareerOf(Key) ?? GoalCatalogue.NavyOf(Key)) is { } ladder
        ? $"{Careers.Word(ladder)} rank"
        : Key switch
        {
            GoalCatalogue.Powerplay => "Powerplay rank",
            GoalCatalogue.Engineers => "standing with the engineers",
            GoalCatalogue.Ships => "ship collection",
            _ => Key,
        };

    /// <summary>Whether a drawn row earns this step's ladder; false for an objective step.</summary>
    public bool Earns(DrawableActivity row) => Draw is { } ladder && GoalClimb.Earns(ladder, row);
}

/// <summary>Picks the unfinished Goals area that is furthest behind and can give a chapter one step.</summary>
public static class GoalClimb
{
    /// <summary>The share of a rank from which a chapter asks for the promotion rather than an activity that earns it.</summary>
    public const double PromotionNear = 0.75;

    /// <summary>How many chapters an area waits after one worked it, while another area can give a step.</summary>
    public const int RecentChapters = 3;

    /// <summary>The light years from an engineer out at Colonia beyond which a chapter does not ask for them.</summary>
    public const double FarAway = 1000;

    private static readonly string[] CombatMissions = ["Mission_Massacre", "Mission_Assassinate"];

    private static readonly string[] SoldierMissions =
        ["Mission_OnFoot_Massacre", "Mission_OnFoot_Onslaught", "Mission_OnFoot_Assassination", "Mission_OnFoot_Defence"];

    /// <summary>Every arc in <see cref="GoalCatalogue.Every"/>, evaluated, in catalogue order.</summary>
    public static IReadOnlyList<GoalStanding> Standings(CommanderGameState? state, GoalMine? mine) =>
        [.. GoalCatalogue.Every.Select(arc => GoalEvaluator.Evaluate(arc, state, mine))];

    /// <summary>
    /// The step for the unfinished area with the lowest share done, or null when none can give one. An area in
    /// <paramref name="recent"/> comes after every other. An area is passed over when its progress is unknown, when it is in
    /// <paramref name="refusedAreas"/>, when its objective is in <paramref name="refused"/>, the <see cref="RefusedActivities"/>
    /// keys, or when its career weighs 0. <paramref name="drawable"/> says which rows the chapter's draw may use.
    /// </summary>
    public static GoalClimbStep? Next(
        IReadOnlyList<GoalStanding> standings,
        CommanderGameState? state,
        EngineerReport? engineers,
        CareerWeights weights,
        Func<DrawableActivity, bool> drawable,
        IReadOnlyCollection<string>? recent = null,
        IReadOnlyList<string>? refused = null,
        IReadOnlyCollection<string>? refusedAreas = null)
    {
        ArgumentNullException.ThrowIfNull(standings);
        ArgumentNullException.ThrowIfNull(weights);
        ArgumentNullException.ThrowIfNull(drawable);

        return standings
            .Where(standing => standing is { IsDone: false, Fraction: not null } && standing.Source != GoalSource.Unknown)
            .Where(standing => refusedAreas?.Contains(standing.Arc.Key) != true && !(CareerOf(standing.Arc.Key) is { } career && weights.Weight(career) <= 0))
            .OrderBy(standing => recent?.Contains(standing.Arc.Key) == true)
            .ThenBy(standing => standing.Fraction)
            .Select(standing => Step(standing, state, engineers, row => weights.Weight(row.Career) > 0 && drawable(row)))
            .FirstOrDefault(step => step is not null && !(step.Objective is { } objective && RefusedActivities.Refuses(refused, objective.Kind, null)));
    }

    /// <summary>The area an objective of this kind raises, or null for a kind no step asks for.</summary>
    public static string? AreaOf(AdventureTrigger objective)
    {
        ArgumentNullException.ThrowIfNull(objective);

        return objective.Kind switch
        {
            TriggerKind.Rank when objective.Career is { } ladder => GoalCatalogue.Find(GoalCatalogue.RankPrefix + ladder)?.Key,
            TriggerKind.PowerRank => GoalCatalogue.Powerplay,
            TriggerKind.Engineer => GoalCatalogue.Engineers,
            TriggerKind.Board => GoalCatalogue.Ships,
            _ => null,
        };
    }

    /// <summary>How many activities a chapter with this step draws: <see cref="ChapterDraw.Slots"/>, less one for an objective.</summary>
    public static int Slots(GoalClimbStep? step) => ChapterDraw.Slots - (step?.Objective is null ? 0 : 1);

    /// <summary>
    /// The limit of each drawn slot, by index, for <see cref="ChapterDraw.Draw"/>: one slot for a draw step. With
    /// <paramref name="exploring"/>, for a chapter in an open drawn span, the first slot is limited to exploration, which an
    /// exploration step's own slot already is. The slots past the list are unlimited.
    /// </summary>
    public static IReadOnlyList<Func<DrawableActivity, bool>> Limits(GoalClimbStep? step, bool exploring = false)
    {
        Func<DrawableActivity, bool>[] own = step?.Draw is null ? [] : [step.Earns];

        return !exploring || step?.Draw is "Explore" or "Exobiologist" ? own : [DrawnSpans.FirstSlot, .. own];
    }

    /// <summary>The step when the drawn slots work it: an objective step always, a draw step when one slot earns its ladder; otherwise null.</summary>
    public static GoalClimbStep? Worked(GoalClimbStep? step, IReadOnlyList<DrawnActivity>? slots) =>
        step?.Draw is null || Earning(step, slots).Any() ? step : null;

    /// <summary>The drawn slots that earn the step's ladder; none for an objective step.</summary>
    public static IEnumerable<DrawnActivity> Earning(GoalClimbStep step, IReadOnlyList<DrawnActivity>? slots)
    {
        ArgumentNullException.ThrowIfNull(step);

        return (slots ?? []).Where(slot => ChapterActivities.Find(slot.Kind, slot.Family, slot.Organic) is { } row && step.Earns(row));
    }

    /// <summary>Whether a drawn row earns rank on the ladder with this journal key.</summary>
    public static bool Earns(string ladder, DrawableActivity row)
    {
        ArgumentNullException.ThrowIfNull(row);

        return ladder switch
        {
            "Combat" => row.Kind is TriggerKind.Bounty or TriggerKind.Bond or TriggerKind.Conflict || IsMission(row, CombatMissions),
            "Trade" => row.Career is Career.Trading or Career.Mining or Career.Passengers or Career.SearchAndRescue && !ChapterActivities.StocksCarrier(row),
            "Explore" => row.Kind is TriggerKind.Discover or TriggerKind.Map or TriggerKind.Footfall || row is { Kind: TriggerKind.DataSale, Organic: false },
            "Exobiologist" => row.Kind == TriggerKind.Organic || row is { Kind: TriggerKind.DataSale, Organic: true },
            "Soldier" => row.Kind == TriggerKind.OnFootBond || IsMission(row, SoldierMissions),
            Careers.Empire or Careers.Federation => row.Kind == TriggerKind.Mission,
            _ => false,
        };
    }

    private static bool IsMission(DrawableActivity row, string[] families) =>
        row.Kind == TriggerKind.Mission && families.Contains(row.Family, StringComparer.Ordinal);

    /// <summary>The career whose rating of 0 rules the area out, or null for an area no rating covers.</summary>
    private static Career? CareerOf(string key) => GoalCatalogue.CareerOf(key) switch
    {
        "Combat" or "Soldier" => Career.Combat,
        "Trade" => Career.Trading,
        "Explore" => Career.Exploration,
        "Exobiologist" => Career.Exobiology,
        _ => null,
    };

    private static GoalClimbStep? Step(GoalStanding standing, CommanderGameState? state, EngineerReport? engineers, Func<DrawableActivity, bool> drawable)
    {
        var step = new GoalClimbStep(standing.Arc.Key);

        if ((GoalCatalogue.CareerOf(step.Key) ?? GoalCatalogue.NavyOf(step.Key)) is { } ladder)
        {
            if (standing is { Rung: >= PromotionNear, Have: { } rank })
            {
                return step with { Objective = new AdventureTrigger { Kind = TriggerKind.Rank, Career = ladder, Rank = (int)rank + 1 } };
            }

            return ChapterActivities.All.Any(row => Earns(ladder, row) && drawable(row))
                ? step with { Draw = ladder }
                : null;
        }

        return Objective(standing, state, engineers) is { } objective ? step with { Objective = objective } : null;
    }

    /// <summary>
    /// The next Powerplay rank, engineer stage or hull. The engineers and the ships are read only from what the game has said
    /// this session: without it the stage could be one already reached and the hull one already owned.
    /// </summary>
    private static AdventureTrigger? Objective(GoalStanding standing, CommanderGameState? state, EngineerReport? engineers) => standing.Arc.Key switch
    {
        GoalCatalogue.Powerplay when state?.Pledge is { IsPledged: true } pledge =>
            new AdventureTrigger { Kind = TriggerKind.PowerRank, Rank = pledge.Rank + 1 },

        GoalCatalogue.Engineers when state?.Engineers is { IsKnown: true } =>
            (engineers?.Route ?? []).Select(candidate => Stage(candidate.Engineer, state)).FirstOrDefault(stage => stage is not null),

        GoalCatalogue.Ships when state?.Fleet is { IsKnown: true } =>
            GoalBook.NextHull(state) is { } hull && ChapterFit.BoardWhy(hull.Symbol, owned: false, state.Session.Balance) is null
                ? new AdventureTrigger { Kind = TriggerKind.Board, ShipType = hull.Symbol }
                : null,

        _ => null,
    };

    /// <summary>The objective for the engineer's next stage; null for one unlocked, or out at Colonia and not known to be within <see cref="FarAway"/>.</summary>
    private static AdventureTrigger? Stage(Engineer engineer, CommanderGameState state)
    {
        if (engineer.IsFarFromTheBubble == true && !(engineer.DistanceFrom(state.Location.StarPos) <= FarAway))
        {
            return null;
        }

        return state.Engineers.For(engineer.Id) switch
        {
            { IsUnlocked: true } => null,
            { IsInvited: true } => new AdventureTrigger { Kind = TriggerKind.Engineer, Engineer = engineer.Name, Stage = "Unlocked" },
            _ => new AdventureTrigger { Kind = TriggerKind.Engineer, Engineer = engineer.Name, Stage = "Invited" },
        };
    }
}
