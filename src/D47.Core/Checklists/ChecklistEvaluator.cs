using System.Globalization;
using D47.Core.Engineers;
using D47.Core.Journal;
using D47.Core.Knowledge;

namespace D47.Core.Checklists;

/// <summary>Where an item stands, and the sentence that says so.</summary>
/// <param name="Reason">
/// What is true of this line: the module, the slot, the grade it is at and the grade it wants.
/// </param>
/// <param name="Measure">
/// The number and target behind the line, where the intent is one that has them — an engineer
/// prerequisite read through <see cref="EngineerAccess.CriteriaFor"/> (#17).
/// </param>
public readonly record struct ChecklistVerdict(ChecklistState State, string Reason, UnlockMeasure? Measure = null)
{
    /// <summary>The whole verdict as one sentence, which is what every surface has always drawn.</summary>
    public string Says => Reason;
}

/// <summary>
/// What the journal says about a derived item (Phase 17, "Per ship build planning/tracking" and "A
/// colonisation plan writes the checklist").
/// </summary>
public static class ChecklistEvaluator
{
    /// <summary>Where an item stands now, or null when nothing can be said.</summary>
    public static ChecklistVerdict? Evaluate(ChecklistItem item, CommanderGameState? state)
    {
        if (item.Kind != ChecklistItemKind.Derived || item.Intent is not { } intent)
        {
            return null;
        }

        if (state is null)
        {
            return null;
        }

        if (item.Scope.Group == ChecklistGroup.Build)
        {
            return Planned(intent, state);
        }

        return intent.Kind switch
        {
            ChecklistIntentKind.Hull => null,
            ChecklistIntentKind.Blueprint => Ship(item, intent, state),
            ChecklistIntentKind.Experimental => Ship(item, intent, state),
            ChecklistIntentKind.Module => Ship(item, intent, state),
            ChecklistIntentKind.EmptySlot => Ship(item, intent, state),
            ChecklistIntentKind.EngineerAccess => Access(intent, state),
            ChecklistIntentKind.EngineerPrerequisite => Prerequisite(intent, state),
            ChecklistIntentKind.Facility => Facility(item, intent, state),
            ChecklistIntentKind.Commodity => Commodity(item, intent, state),
            ChecklistIntentKind.Grade => OnFootGrade(item, intent, state),
            ChecklistIntentKind.Modification => OnFootModification(item, intent, state),
            _ => null,
        };
    }

    // ---------------------------------------------------------------- ships

    private static ChecklistVerdict? Ship(ChecklistItem item, ChecklistIntent intent, CommanderGameState state)
    {
        // Between LoadGame and Loadout the ship aboard has an id and no modules, so it is read like a ship
        // in another dock: from the remembered loadout, or not at all (#452).
        var aboard = IsActive(item.Scope, state.Ship) && state.Ship.IsKnown;

        // A ship in another dock is diffed from the loadout d47 remembers.
        var remembered = aboard ? null : Remembered(item, state);
        var loadout = aboard ? state.Ship : remembered?.Loadout;

        if (loadout is null)
        {
            return null;
        }

        var verdict = Ship(item, intent, state, loadout);

        return verdict is not { } said || remembered is not { } seen
            ? verdict
            : said with { Reason = $"{said.Reason} As last seen, {Seen(seen)}." };
    }

    /// <summary>
    /// The remembered loadout for a ship-scoped item, or null where the ship is not one d47 has been
    /// aboard.
    /// </summary>
    private static RememberedShip? Remembered(ChecklistItem item, CommanderGameState state) =>
        item.Scope.Group == ChecklistGroup.Ship
        && int.TryParse(item.Scope.Key, NumberStyles.Integer, CultureInfo.InvariantCulture, out var shipId)
            ? state.Loadouts.For(shipId)
            : null;

    /// <summary>When the snapshot was taken, off the journal event that carried it.</summary>
    private static string Seen(RememberedShip ship) => Seen(ship.SeenAt);

    private static string Seen(DateTimeOffset seenAt) =>
        seenAt.UtcDateTime.ToString("d MMM yyyy", CultureInfo.InvariantCulture);

    private static ChecklistVerdict? Ship(
        ChecklistItem item,
        ChecklistIntent intent,
        CommanderGameState state,
        ShipLoadout loadout)
    {

        // A ShipID now reporting a different hull is a ship that is gone: nothing is said, and
        // ShipPlanService.DropGone deletes the line. Compared as hulls, not as strings.
        if (item.Hull is { } hull
            && loadout.Type is { } type
            && !SameHull(hull, type))
        {
            return null;
        }

        if (intent.Kind == ChecklistIntentKind.EmptySlot)
        {
            return Emptied(intent, loadout);
        }

        var module = Fitted(loadout, intent.Subject);

        if (intent.Kind == ChecklistIntentKind.Module && NamesAModule(intent))
        {
            return Bought(intent, module, state, loadout);
        }

        if (module is null)
        {
            return Missing(intent, state, loadout);
        }

        return intent.Kind switch
        {
            ChecklistIntentKind.Module => new ChecklistVerdict(
                ChecklistState.Done,
                $"{Describe(module)} is fitted in {intent.Subject}."),

            // Elite localises the experimental effect's display name but not its symbol, so the comparison
            // below joins on the symbol rather than on what module.Experimental says out loud.
            ChecklistIntentKind.Experimental => Experimental(intent, module),

            _ => Blueprint(intent, module, state),
        };
    }

    /// <summary>
    /// A line on a planned ship's list: a module line is bought once a matching module is in storage, and
    /// nothing else has a ship to be read from.
    /// </summary>
    private static ChecklistVerdict? Planned(ChecklistIntent intent, CommanderGameState state)
    {
        if (intent.Kind != ChecklistIntentKind.Module || !NamesAModule(intent))
        {
            return null;
        }

        if (state.Modules.Modules.FirstOrDefault(module => Meets(intent, module.Symbol)) is { } stored)
        {
            return new ChecklistVerdict(ChecklistState.Done, $"{Describe(stored.Symbol!)} is bought and stored {Where(stored)}.");
        }

        var planned = intent.Variant is { Length: > 0 } variant ? Describe(variant) : PlannedName(intent);

        return new ChecklistVerdict(
            ChecklistState.Open,
            $"{planned} is not bought yet. You can buy it into storage before you buy the ship.");
    }

    /// <summary>Whether a module line names the module it plans, rather than only the slot.</summary>
    private static bool NamesAModule(ChecklistIntent intent) =>
        intent.Variant is { Length: > 0 } || PlannedName(intent) is { Length: > 0 };

    private static string? PlannedName(ChecklistIntent intent) => intent.Module ?? intent.Detail;

    /// <summary>A planned module is bought when it is fitted in the planned slot or a matching one is stored.</summary>
    private static ChecklistVerdict Bought(
        ChecklistIntent intent, ShipModule? fitted, CommanderGameState state, ShipLoadout loadout)
    {
        if (fitted is not null && Meets(intent, fitted.Item))
        {
            return new ChecklistVerdict(ChecklistState.Done, $"{Describe(fitted)} is fitted in {intent.Subject}.");
        }

        if (state.Modules.Modules.FirstOrDefault(module => Meets(intent, module.Symbol)) is { } stored)
        {
            return new ChecklistVerdict(
                ChecklistState.Done, $"{Describe(stored.Symbol!)} is bought and stored {Where(stored)}.");
        }

        var planned = intent.Variant is { Length: > 0 } variant ? Describe(variant) : PlannedName(intent);

        return fitted is not null
            ? new ChecklistVerdict(ChecklistState.Open, $"{Describe(fitted)} is fitted rather than {planned}.")
            : Empty(intent, loadout);
    }

    private static string Where(StoredModule stored) =>
        stored.StationName is { } station ? $"at {station} in {stored.StarSystem}" : $"in {stored.StarSystem}";

    /// <summary>
    /// Whether a module is the one a line plans: the same symbol where the plan has a variant, else the same
    /// module type as the planned name.
    /// </summary>
    private static bool Meets(ChecklistIntent intent, string? symbol)
    {
        if (JournalJson.Symbol(symbol) is not { } held)
        {
            return false;
        }

        if (intent.Variant is { Length: > 0 } variant)
        {
            return string.Equals(held, JournalJson.Symbol(variant), StringComparison.Ordinal);
        }

        return EliteSpecifications.Module(held)?.Type is { } type
               && EliteSpecifications.ModulesNamed(PlannedName(intent), null, null)
                   .Any(module => string.Equals(module.Type, type, StringComparison.OrdinalIgnoreCase));
    }

    private static ChecklistVerdict Experimental(ChecklistIntent intent, ShipModule module)
    {
        if (module.Experimental is not { } applied)
        {
            return new ChecklistVerdict(
                ChecklistState.Open, $"{Describe(module)} has no experimental effect on it.");
        }

        return ChecklistNaming.Confirms(intent.Detail, module.ExperimentalSymbol) switch
        {
            true => new ChecklistVerdict(ChecklistState.Done, $"{applied} is on {Describe(module)}."),
            false => new ChecklistVerdict(
                ChecklistState.Open, $"{Describe(module)} carries {applied} rather than {intent.Detail}."),
            null => new ChecklistVerdict(
                ChecklistState.Unverified,
                $"{Describe(module)} carries {applied}, which I have no recipe under that name to check "
                + $"against \"{intent.Detail}\"."),
        };
    }

    private static ChecklistVerdict Blueprint(ChecklistIntent intent, ShipModule module, CommanderGameState state)
    {
        var rank = RankFor(intent, module, state);

        if (module.Blueprint is not { } blueprint)
        {
            return Unengineered(intent, module, rank);
        }

        var held = module.BlueprintLevel;
        var wanted = intent.Grade;

        // A wildcard grade is met by any engineering at all.
        if (wanted is null)
        {
            return Named(intent, module, blueprint, $"{Describe(module)} carries {ChecklistNaming.Readable(blueprint)}");
        }

        if (held is null)
        {
            return new ChecklistVerdict(
                ChecklistState.Unverified,
                $"{Describe(module)} is engineered and the journal does not say to what grade.");
        }

        if (held < wanted)
        {
            // The gate is checked here rather than earlier, because a Commander part-way up a blueprint has
            // already proved they can reach the grades below.
            if (rank is { } known && EngineeringRules.RollsFor(wanted.Value, known) is null)
            {
                return Gated(intent, wanted.Value, known);
            }

            return new ChecklistVerdict(
                ChecklistState.Open,
                $"{Describe(module)} is at grade {held} of {wanted}."
                + (rank is { } r ? $" {Remaining(wanted.Value, r, 0)}" : string.Empty));
        }

        // Level is the fact — it names the grade the module has — and Quality is progress within it. 0.85 and
        // above is finished, not 1.0: of 994 grades measured, the 45 the game let a Commander move on from
        // all sat at 0.85 or above, and testing for 1.0 would tell them a module they can see is finished is
        // not (EngineeringRules.CompleteAt).
        if (held == wanted && module.Quality is { } quality && quality < EngineeringRules.CompleteAt)
        {
            var left = rank is { } known ? EngineeringRules.RollsRemaining(wanted.Value, known, quality) : null;

            return new ChecklistVerdict(
                ChecklistState.Open,
                $"{Describe(module)} is part-way through grade {wanted}"
                + (left is { } rolls ? $", about {Crafts(rolls)} short." : "."));
        }

        return Named(
            intent,
            module,
            blueprint,
            $"{Describe(module)} is at grade {held} and finished");
    }

    /// <summary>The last check, and the one d47 cannot always make.</summary>
    private static ChecklistVerdict Named(
        ChecklistIntent intent,
        ShipModule module,
        string blueprint,
        string sentence)
    {
        _ = module;

        return ChecklistNaming.Confirms(intent.Detail, blueprint) == true
            ? new ChecklistVerdict(ChecklistState.Done, sentence + ".")
            : new ChecklistVerdict(
                ChecklistState.Unverified,
                sentence + ". " + ChecklistNaming.CannotConfirm(intent.Detail ?? "that", blueprint));
    }

    private static ChecklistVerdict Unengineered(ChecklistIntent intent, ShipModule module, int? rank)
    {
        if (intent.Grade is { } grade && rank is { } known && EngineeringRules.RollsFor(grade, known) is null)
        {
            return Gated(intent, grade, known);
        }

        var total = intent.Grade is { } wanted && rank is { } reachable
            ? EngineeringRules.RollsFor(wanted, reachable)
            : null;

        return new ChecklistVerdict(
            ChecklistState.Open,
            // "is not currently engineered", because this verdict is a reading taken at a moment and not a
            // property of the module.
            $"{Describe(module)} is not currently engineered."
            + (total is { } rolls ? $" Grade {intent.Grade} is {Crafts(rolls)} from here." : string.Empty));
    }

    /// <summary>
    /// A rank gate, which is not a slow route but no route at all — and the block has a published
    /// price, so this says what it costs to clear rather than naming a blocker and shrugging at it.
    /// </summary>
    private static ChecklistVerdict Gated(ChecklistIntent intent, int grade, int rank)
    {
        var who = intent.Engineer is { } engineer ? $" with {engineer}" : string.Empty;

        return new ChecklistVerdict(
            ChecklistState.Blocked,
            $"Grade {grade} cannot be crafted at rank {rank}{who} at all — no amount of gathering fixes that.");
    }

    /// <summary>Nothing in the slot.</summary>
    /// <param name="loadout">
    /// The ship this slot is on, so the slot can be named as a Commander says it rather than as the
    /// journal spells it (asked for 2026-08-24).
    /// </param>
    private static ChecklistVerdict Missing(
        ChecklistIntent intent, CommanderGameState state, ShipLoadout loadout)
    {
        var wanted = intent.Detail ?? intent.Subject;

        var stored = state.Modules.Matching(wanted).FirstOrDefault(module => module.IsEngineered)
                     ?? state.Modules.Matching(wanted).FirstOrDefault();

        if (stored is not null)
        {
            var cost = stored.TransferCost is { } credits
                ? $", and moving it costs {credits.ToString("N0", CultureInfo.InvariantCulture)} credits"
                : string.Empty;

            return new ChecklistVerdict(
                ChecklistState.Elsewhere,
                $"You already own {stored.Name} — it is in {stored.StarSystem}{cost}.");
        }

        return Empty(intent, loadout);
    }

    private static ChecklistVerdict Empty(ChecklistIntent intent, ShipLoadout loadout) =>
        new(ChecklistState.Open, $"Nothing is fitted in {Place(intent, loadout)}.");

    private static string Place(ChecklistIntent intent, ShipLoadout loadout) =>
        EliteSpecifications.Slot(loadout.Type, intent.Subject)?.Describe() ?? intent.Subject;

    /// <summary>
    /// A slot to leave empty is done when the loadout has nothing in that exact slot; a loadout with no modules at all
    /// says nothing.
    /// </summary>
    private static ChecklistVerdict? Emptied(ChecklistIntent intent, ShipLoadout loadout)
    {
        if (loadout.Modules.Count == 0)
        {
            return null;
        }

        var module = loadout.Modules.FirstOrDefault(candidate =>
            string.Equals(candidate.Slot, intent.Subject, StringComparison.OrdinalIgnoreCase));

        return module is null
            ? new ChecklistVerdict(ChecklistState.Done, $"Nothing is fitted in {Place(intent, loadout)}.")
            : new ChecklistVerdict(ChecklistState.Open, $"{Describe(module)} is fitted in {Place(intent, loadout)}.");
    }

    // ------------------------------------------------------------ engineers

    private static ChecklistVerdict? Access(ChecklistIntent intent, CommanderGameState state)
    {
        if (EngineerDirectory.ByName(intent.Detail ?? intent.Subject) is not { } engineer)
        {
            return null;
        }

        if (state.Engineers.For(engineer.Id) is not { } standing)
        {
            return new ChecklistVerdict(
                ChecklistState.Open, $"{engineer.Name} is not in your engineer progress yet.");
        }

        if (!standing.IsUnlocked)
        {
            return new ChecklistVerdict(ChecklistState.Open, $"{engineer.Name}: {standing.Describe()}");
        }

        var wanted = intent.Grade ?? 1;
        var rank = standing.Rank ?? 0;

        if (wanted <= 1)
        {
            // Unlocked is enough; on-foot engineers stay at rank 0 once unlocked.
            return new ChecklistVerdict(ChecklistState.Done, $"{engineer.Name} is unlocked.");
        }

        if (rank >= wanted)
        {
            return new ChecklistVerdict(ChecklistState.Done, $"{engineer.Name} is at rank {rank}.");
        }

        return new ChecklistVerdict(ChecklistState.Open, $"{engineer.Name} is at rank {rank} of {wanted}.");
    }

    /// <summary>
    /// An engineer's invitation or tribute, read from <see cref="EngineerAccess.CriteriaFor"/> by role
    /// rather than by re-deriving the test — the same overrides for an untested line reaching
    /// <c>Invited</c> or <c>Unlocked</c> apply here because they live in <c>CriteriaFor</c> itself
    /// (#257).
    /// </summary>
    private static ChecklistVerdict? Prerequisite(ChecklistIntent intent, CommanderGameState state)
    {
        if (EngineerDirectory.ByName(intent.Subject) is not { } engineer)
        {
            return null;
        }

        var criteria = EngineerAccess.CriteriaFor(engineer, D47.Core.Engineers.UnlockEvidence.From(state));

        var wanted = intent.Detail == EngineerAccess.InvitationRole
            ? criteria.FirstOrDefault(criterion => criterion.Text == engineer.Meeting)
            : criteria.FirstOrDefault(criterion => criterion.Text == engineer.Unlock);

        if (wanted is not { } criterion)
        {
            return null;
        }

        return criterion.Met switch
        {
            true => new ChecklistVerdict(ChecklistState.Done, "Done.", criterion.Measure),
            false => new ChecklistVerdict(ChecklistState.Open, criterion.Reading ?? criterion.Text, criterion.Measure),
            null => new ChecklistVerdict(
                ChecklistState.Open,
                criterion.Reading ?? "Nothing in the journal has reported this yet.",
                criterion.Measure),
        };
    }

    // ----------------------------------------------------------- colonising

    private static ChecklistVerdict? Commodity(ChecklistItem item, ChecklistIntent intent, CommanderGameState state)
    {
        if (SiteFor(item, intent, state) is not { } site)
        {
            return new ChecklistVerdict(
                ChecklistState.Open,
                $"I have not seen a depot for {intent.Subject}. That event only arrives while you are docked there.");
        }

        var wanted = ChecklistKeys.Compact(intent.Detail);

        var row = site.Resources.FirstOrDefault(resource => ChecklistKeys.Compact(resource.Name) == wanted);

        if (row is null)
        {
            return new ChecklistVerdict(
                ChecklistState.Open,
                $"{site.Where} is not asking for {intent.Detail} as of your last visit.");
        }

        var seen = $" As of your last visit, {site.SeenAt:yyyy-MM-dd}.";

        return row.IsMet
            ? new ChecklistVerdict(ChecklistState.Done, $"{row.Name} is delivered at {site.Where}.{seen}")
            : new ChecklistVerdict(
                ChecklistState.Open,
                $"{row.Name}: {row.Remaining} of {row.Required} still to deliver to {site.Where}.{seen}");
    }

    private static ChecklistVerdict? Facility(ChecklistItem item, ChecklistIntent intent, CommanderGameState state)
    {
        if (SiteFor(item, intent, state) is not { } site)
        {
            // No cost table exists for facilities, licence-clean or otherwise
            // (docs/spikes/colonisation-sources.md), so d47 has nothing to predict from and says what it
            // knows: that it has not seen this one.
            return new ChecklistVerdict(
                ChecklistState.Open,
                $"I have not seen a depot for {intent.Subject} yet.");
        }

        if (site.Failed)
        {
            return new ChecklistVerdict(ChecklistState.Blocked, $"{site.Where} reports the construction failed.");
        }

        var seen = $" As of your last visit, {site.SeenAt:yyyy-MM-dd}.";

        // The flag says finished, never "the events stopped" — a completed site keeps reporting.
        return site.Complete
            ? new ChecklistVerdict(ChecklistState.Done, $"{site.Where} is complete.{seen}")
            : new ChecklistVerdict(
                ChecklistState.Open,
                $"{site.Where} is {(site.Progress * 100).ToString("0.#", CultureInfo.InvariantCulture)}% built, "
                + $"{site.Outstanding.Count} commodities outstanding.{seen}");
    }

    private static ConstructionSite? SiteFor(ChecklistItem item, ChecklistIntent intent, CommanderGameState state)
    {
        if (state.Colonisation.Named(intent.Subject) is { } named)
        {
            return named;
        }

        var inSystem = state.Colonisation.InSystem(item.Scope.Key);

        return inSystem.Count == 1 ? inSystem[0] : null;
    }

    // ---------------------------------------------------------------- parts

    // ------------------------------------------------------------- on foot

    /// <summary>A grade on a suit or a hand weapon.</summary>
    private static ChecklistVerdict? OnFootGrade(
        ChecklistItem item, ChecklistIntent intent, CommanderGameState state)
    {
        if (Worn(item, state) is not { } current || intent.Grade is not { } wanted)
        {
            return null;
        }

        return AsLastSeen(OnFootGrade(current, wanted), current);
    }

    private static ChecklistVerdict OnFootGrade(OnFootSubject current, int wanted)
    {
        if (current.Grade is not { } grade)
        {
            // The flight suit, which has no class at all and cannot be upgraded.
            return new ChecklistVerdict(
                ChecklistState.Blocked,
                $"{current.Name} has no grade and cannot be upgraded.");
        }

        return grade >= wanted
            ? new ChecklistVerdict(ChecklistState.Done, $"{current.Name} is at grade {grade}.")
            : new ChecklistVerdict(
                ChecklistState.Open,
                $"{current.Name} is at grade {grade} of {wanted}, "
                + $"{wanted - grade} step{(wanted - grade == 1 ? "" : "s")} to go at Pioneer Supplies.");
    }

    /// <summary>A modification on a suit or a hand weapon.</summary>
    private static ChecklistVerdict? OnFootModification(
        ChecklistItem item, ChecklistIntent intent, CommanderGameState state)
    {
        if (Worn(item, state) is not { } current)
        {
            return null;
        }

        return AsLastSeen(OnFootModification(current, intent), current);
    }

    private static ChecklistVerdict OnFootModification(OnFootSubject current, ChecklistIntent intent)
    {
        var fitted = current.Modifications;

        if (fitted.Any(modification =>
                modification.Name is { } name
                && ChecklistKeys.Compact(name) == ChecklistKeys.Compact(intent.Detail)))
        {
            return new ChecklistVerdict(ChecklistState.Done, $"{intent.Detail} is fitted to {current.Name}.");
        }

        if (current.Grade is null or < Knowledge.OnFootRules.ModifiableFrom)
        {
            return new ChecklistVerdict(
                ChecklistState.Blocked,
                $"{current.Name} is grade {current.Grade?.ToString(CultureInfo.InvariantCulture) ?? "none"} "
                + "and carries no modification slots. Upgrade it at Pioneer Supplies first — an "
                + "engineer's base has none.");
        }

        // Every slot spent and this one not among them.
        if (fitted.Count >= Knowledge.OnFootRules.SlotsAt(current.Grade.Value))
        {
            return new ChecklistVerdict(
                ChecklistState.Blocked,
                $"{current.Name} has all {fitted.Count} of its slots filled and modifications cannot "
                + "be removed. This needs a fresh item, bought and re-upgraded.");
        }

        // A symbol nothing joins is not evidence of absence.
        var unnamed = fitted.Where(modification => !modification.IsNamed).ToArray();

        if (unnamed.Length > 0)
        {
            return new ChecklistVerdict(
                ChecklistState.Unverified,
                $"I cannot confirm whether {intent.Detail} is fitted: {current.Name} carries "
                + $"{string.Join(", ", unnamed.Select(modification => modification.Speak()))}, which "
                + "Elite writes as symbols my table does not name.");
        }

        return new ChecklistVerdict(
            ChecklistState.Open,
            $"{intent.Detail} is not fitted to {current.Name}; "
            + $"{Knowledge.OnFootRules.SlotsAt(current.Grade.Value) - fitted.Count} slot"
            + $"{(Knowledge.OnFootRules.SlotsAt(current.Grade.Value) - fitted.Count == 1 ? "" : "s")} free.");
    }

    /// <summary>
    /// The suit or weapon an item is about: what Elite says the Commander is wearing right now, or what
    /// the ledger last saw of it when they are not — null for an id in neither.
    /// </summary>
    private static OnFootSubject? Worn(ChecklistItem item, CommanderGameState state)
    {
        if (item.Scope.Key is not { Length: > 0 } key)
        {
            return null;
        }

        var loadout = state.OnFoot;

        if (item.Scope.Group == ChecklistGroup.Suit)
        {
            if (loadout.IsKnown && loadout.SuitId?.ToString(CultureInfo.InvariantCulture) == key)
            {
                return new OnFootSubject(loadout.Speak(), loadout.Grade, loadout.SuitModifications);
            }

            return long.TryParse(key, NumberStyles.Integer, CultureInfo.InvariantCulture, out var suitId)
                && state.Kit.Suits.TryGetValue(suitId, out var suit)
                ? new OnFootSubject(
                    OnFootCatalogue.Find(suit.Symbol)?.Name ?? ModuleNames.Readable(suit.Symbol),
                    suit.Grade,
                    suit.Modifications,
                    suit.SeenAt)
                : null;
        }

        if (item.Scope.Group != ChecklistGroup.Weapon)
        {
            return null;
        }

        var worn = loadout.IsKnown
            ? loadout.Weapons.FirstOrDefault(
                carried => carried.ModuleId?.ToString(CultureInfo.InvariantCulture) == key)
            : null;

        if (worn is not null)
        {
            return new OnFootSubject(worn.Speak(), worn.Grade, worn.Modifications);
        }

        return long.TryParse(key, NumberStyles.Integer, CultureInfo.InvariantCulture, out var moduleId)
            && state.Kit.Weapons.TryGetValue(moduleId, out var weapon)
            ? new OnFootSubject(
                OnFootCatalogue.Find(weapon.Symbol)?.Name ?? ModuleNames.Readable(weapon.Symbol),
                weapon.Grade,
                weapon.Modifications,
                weapon.SeenAt)
            : null;
    }

    /// <summary>The verdict's reason with the ledger's date appended, for something not currently worn.</summary>
    private static ChecklistVerdict AsLastSeen(ChecklistVerdict verdict, OnFootSubject current) =>
        current.SeenAt is not { } seen
            ? verdict
            : verdict with { Reason = $"{verdict.Reason} As last seen, {Seen(seen)}." };

    /// <summary>
    /// A suit and a hand weapon answer the same questions, so they share a shape. <see cref="SeenAt"/> is
    /// null for what the Commander is wearing right now, and set for what the ledger last saw of
    /// something they are not.
    /// </summary>
    private readonly record struct OnFootSubject(
        string Name,
        int? Grade,
        IReadOnlyList<FittedModification> Modifications,
        DateTimeOffset? SeenAt = null);

    /// <summary>Whether two hull spellings name the same ship.</summary>
    internal static bool SameHull(string planned, string flying) =>
        string.Equals(planned, flying, StringComparison.OrdinalIgnoreCase)
        || (EliteSpecifications.Ship(planned) is { } was
            && EliteSpecifications.Ship(flying) is { } now
            && string.Equals(was.Symbol, now.Symbol, StringComparison.OrdinalIgnoreCase));

    // Internal rather than private since Phase 42: the ordering asks the same question — is this ship-scoped
    // line about the ship being flown — and two answers to it would drift.
    internal static bool IsActive(ChecklistScope scope, ShipLoadout loadout) =>
        scope.Group == ChecklistGroup.Ship
        && loadout.ShipId is { } id
        && string.Equals(scope.Key, id.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);

    /// <summary>
    /// The module an intent's subject names — the slot first, then the fitted item, because a Commander
    /// says "thrusters" and a plan built from the ship says "MainEngines".
    /// </summary>
    internal static ShipModule? Fitted(ShipLoadout loadout, string subject)
    {
        var wanted = ChecklistKeys.Compact(subject);

        if (wanted.Length == 0)
        {
            return null;
        }

        var bySlot = loadout.Modules.Where(module => ChecklistKeys.Compact(module.Slot) == wanted).ToList();

        if (bySlot.Count == 1)
        {
            return bySlot[0];
        }

        var byItem = loadout.Modules
            .Where(module => ChecklistKeys.Compact(ModuleNames.Readable(module.Item))
                .Contains(wanted, StringComparison.Ordinal))
            .ToList();

        // One match or nothing.
        return byItem.Count == 1 ? byItem[0] : null;
    }

    /// <summary>
    /// The module as a Commander says it: the size and rating in front of the name, which is the order
    /// outfitting lists it in.
    /// </summary>
    internal static string Describe(ShipModule module) => Describe(module.Item);

    private static string Describe(string symbol)
    {
        if (EliteSpecifications.Module(symbol) is not { } specification)
        {
            return ModuleNames.Readable(symbol);
        }

        return specification.IsBulkhead
            ? specification.Name
            : $"{specification.Size} {specification.Name}";
    }

    /// <summary>
    /// The Commander's rank with whoever would roll this: the engineer the plan names, or the one who
    /// rolled the module already.
    /// </summary>
    private static int? RankFor(ChecklistIntent intent, ShipModule module, CommanderGameState state)
    {
        var engineer = EngineerDirectory.ByName(intent.Engineer)
                       ?? (module.Engineer is { } rolled ? EngineerDirectory.ByName(rolled) : null);

        return engineer is null ? null : state.Engineers.For(engineer.Id)?.Rank;
    }

    private static string Remaining(int grade, int rank, double quality) =>
        EngineeringRules.RollsRemaining(grade, rank, quality) is { } rolls
            ? $"About {Crafts(rolls)} at your rank."
            : string.Empty;

    private static string Crafts(int count) => count == 1 ? "1 craft" : $"{count} crafts";
}
