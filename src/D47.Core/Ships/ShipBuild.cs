using D47.Core.Loadout;
using System.Globalization;
using D47.Core.Checklists;
using D47.Core.Knowledge;

namespace D47.Core.Ships;

/// <summary>What the Commander wants in one slot (Phase 26, "What is fitted and what you want").</summary>
/// <param name="Slot">
/// The slot as the journal names it — <c>MainEngines</c>, <c>Hardpoint1</c>.
/// </param>
/// <param name="Blueprint">
/// The blueprint by name, or null for "something here, I don't mind what".
/// </param>
/// <param name="Grade">1 to 5, or null for wildcard — never "unknown".</param>
/// <param name="Experimental">
/// An experimental effect, which is its own item on the same slot.
/// </param>
/// <param name="Module">The module itself, where the plan is to fit one at all.</param>
/// <param name="Grade">
/// The grade wanted, and an <c>int</c> rather than an <c>int?</c> (remediation.md 15, item 4).
/// </param>
public sealed record SlotPlan(
    string Slot,
    string? Blueprint = null,
    int Grade = 0,
    string? Experimental = null,
    string? Module = null)
{
    /// <summary>
    /// The exact module, as the journal's symbol, where the Commander picked a size and a mount
    /// (remediation.md 13, item 8).
    /// </summary>
    public string? Variant { get; init; }

    /// <summary>
    /// The priority group the planned module should sit in, 1 to 5, defaulting to 1 so a build saved
    /// before this existed reads as group 1 rather than as none (#253).
    /// </summary>
    public int Priority { get; init; } = 1;

    /// <summary>
    /// Whether the plan is to take the module out and fit nothing. Unlike <see cref="IsEmpty"/>, this is a plan. It
    /// names no module and no engineering.
    /// </summary>
    public bool LeaveEmpty { get; init; }

    /// <summary>Whether anything is actually wanted here, or the line is an empty shell.</summary>
    public bool IsEmpty =>
        !LeaveEmpty && !HasEngineering && Module is null;

    /// <summary>What a plan to leave the slot empty is called where another plan names its module.</summary>
    public const string LeaveEmptyWords = "leave empty";

    /// <summary>The plan that leaves a slot empty.</summary>
    public static SlotPlan ToLeaveEmpty(string slot) => new(slot) { LeaveEmpty = true };

    /// <summary>Whether a blueprint, a grade or an experimental effect is planned.</summary>
    public bool HasEngineering => Blueprint is not null || Grade != 0 || Experimental is not null;

    /// <summary>The name of the planned module where the game no longer has it, else null.</summary>
    public string? RemovedModule()
    {
        if (EliteSpecifications.Module(Variant) is { } exact)
        {
            return exact.IsRemoved ? exact.Name : null;
        }

        return EliteSpecifications.ModulesNamed(Module, null, null) is { Count: > 0 } rows && rows.All(row => row.IsRemoved)
            ? rows[0].Name
            : null;
    }

    /// <summary>Every grade of a named blueprint for this plan's module: by its type when the plan has a variant, else by name.</summary>
    public IReadOnlyList<Blueprint> Recipes(string? name) =>
        Variant is { Length: > 0 } variant && EliteSpecifications.Module(variant) is { } specification
            ? BlueprintCatalogue.Named(name, specification)
            : BlueprintCatalogue.Named(name, Module);

    /// <summary>The grades the planned blueprint offers, highest first.</summary>
    public IReadOnlyList<int> GradesOffered() =>
    [
        .. Recipes(Blueprint)
            .Where(recipe => recipe.Grade is not null)
            .Select(recipe => recipe.Grade!.Value)
            .Distinct()
            .OrderDescending(),
    ];

    /// <summary>Whether the planned blueprint offers exactly one grade.</summary>
    public bool HasOneGrade() => GradesOffered().Count == 1;

    /// <summary>What this plan asks <see cref="EngineeringPlan"/> for.</summary>
    /// <param name="withModule">
    /// Whether the module travels with the request (asked for 2026-08-24).
    /// </param>
    public BuildRequest ToRequest() =>
        new(Slot, Blueprint, Grade > 0 ? Grade : null, Experimental, Module, Variant) { LeaveEmpty = LeaveEmpty };

    /// <summary>One line, as the slot index shows it and as d47 says it.</summary>
    /// <param name="withGrade">
    /// Whether the grade belongs in the sentence (remediation.md 17, item 11).
    /// </param>
    public string Describe(bool withGrade = true)
    {
        var (module, blueprint, experimental) = Parts(withGrade);
        var parts = new[] { module, blueprint, experimental }.OfType<string>().ToList();

        return parts.Count == 0 ? "nothing planned" : string.Join(", ", parts);
    }

    /// <summary>The module, blueprint and experimental as <see cref="Describe"/> words them; null for a part the plan lacks.</summary>
    public (string? Module, string? Blueprint, string? Experimental) Parts(bool withGrade = true)
    {
        if (LeaveEmpty)
        {
            return (LeaveEmptyWords, null, null);
        }

        string? module = null;

        if (Variant is { Length: > 0 } variant
            && Knowledge.EliteSpecifications.ModuleName(variant) is { Length: > 0 } exact)
        {
            module = exact;
        }
        else if (Module is { Length: > 0 } named)
        {
            module = named;
        }

        string? blueprint = null;

        if (Blueprint is { Length: > 0 } rolled)
        {
            // The grade is not printed where the blueprint has only one grade.
            blueprint = withGrade
                        && Grade > 0
                        && !HasOneGrade()
                ? $"grade {Grade.ToString(CultureInfo.InvariantCulture)} {rolled}"
                : rolled;
        }

        return (module, blueprint, Experimental is { Length: > 0 } effect ? effect : null);
    }
}

/// <summary>One ship's build (Phase 26, "The fleet, and the fleet you intend").</summary>
/// <param name="CommanderFid">
/// Whose plan this is — the Frontier id, inside the document rather than in a path, which is <see
/// cref="Checklists.ChecklistDocument"/>'s rule for the same untrusted input.
/// </param>
/// <param name="Id">
/// This build's own identity, stable from the moment it is created and independent of <see
/// cref="ShipId"/>.
/// </param>
/// <param name="Hull">
/// The hull symbol as the journal writes it — <c>python</c>, <c>federation_corvette</c>.
/// </param>
/// <param name="ShipId">The journal's id once the Commander owns it, and null until then.</param>
/// <param name="Name">What the Commander calls it, where they have said.</param>
/// <param name="Slots">One entry per slot they have an opinion about, in the order stated.</param>
public sealed record ShipBuild(
    string CommanderFid,
    string Id,
    string Hull,
    int? ShipId = null,
    string? Name = null,
    IReadOnlyList<SlotPlan>? Slots = null)
{
    public IReadOnlyList<SlotPlan> Slots { get; init; } = Slots ?? [];

    /// <summary>
    /// The Commander's name at the time of writing, for a person reading a file two Commanders now
    /// share.
    /// </summary>
    public string? CommanderName { get; init; }

    /// <summary>
    /// Priority groups the Commander has moved slots to, 1 to 5, keyed by slot. Remembered and counted
    /// by the power gauge; not a <see cref="SlotPlan"/>, so it plans nothing and is never enforced.
    /// </summary>
    public IReadOnlyDictionary<string, int> PriorityMoves { get; init; } =
        new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Whether the Commander owns this hull, or merely intends to.</summary>
    public bool IsOwned => ShipId is not null;

    /// <summary>
    /// Which checklist list this build's items belong in: the ship's own once it is owned, and the
    /// build's planned-ship list until then.
    /// </summary>
    public ChecklistScope Scope => ShipId is { } id ? ChecklistScope.Ship(id) : ChecklistScope.Build(Id);

    /// <summary>The plan for one slot, or null where there is none.</summary>
    public SlotPlan? For(string slot) =>
        Slots.FirstOrDefault(plan => string.Equals(plan.Slot, slot, StringComparison.OrdinalIgnoreCase));

    /// <summary>The build with one slot planned, replacing whatever was there.</summary>
    public ShipBuild With(SlotPlan plan) => this with { Slots = PlanLists.WithSlot(Slots, plan, p => p.Slot) };

    /// <summary>The build with one slot's plan taken out.</summary>
    public ShipBuild Without(string slot) => this with { Slots = PlanLists.WithoutSlot(Slots, slot, p => p.Slot) };

    /// <summary>The build with one slot moved to a priority group.</summary>
    public ShipBuild Move(string slot, int priority) => this with
    {
        PriorityMoves = new Dictionary<string, int>(PriorityMoves, StringComparer.OrdinalIgnoreCase)
        {
            [slot] = priority,
        },
    };

    /// <summary>
    /// The hull as a person says it, through the shipped table — so a build stored against
    /// <c>krait_mkii</c> reads as "Krait Mk II" wherever it is shown.
    /// </summary>
    public string HullName => Knowledge.EliteSpecifications.HullSaid(Hull);

    /// <summary>How a Commander hears it — "Bad Idea (Python)", "Corsair, intended".</summary>
    public string Describe()
    {
        var said = Name is { Length: > 0 } name ? $"{name} ({HullName})" : HullName;

        return IsOwned ? said : $"{said}, intended";
    }
}
