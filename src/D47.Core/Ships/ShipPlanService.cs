using D47.Core.Loadout;
using System.Globalization;
using D47.Core.Checklists;
using D47.Core.Journal;
using D47.Core.Knowledge;

namespace D47.Core.Ships;

/// <summary>
/// One line of the fleet page: a hull, whatever is planned for it, and where it is (Phase 26, "The
/// fleet, and the fleet you intend").
/// </summary>
/// <param name="Build">
/// The build, or null for a ship the Commander owns and has planned nothing for.
/// </param>
/// <param name="Stored">
/// The journal's record of it, or null for a hull that is only intended.
/// </param>
/// <param name="IsActive">Whether this is the ship the Commander is sitting in.</param>
public sealed record FleetEntry(
    ShipBuild? Build,
    StoredShip? Stored,
    bool IsActive,
    bool LastFlown = false,
    int? Outstanding = null,
    bool Sold = false)
{
    /// <summary>
    /// Owned is derived and intended is authored, which is the same rule the checklist already draws
    /// between a line the journal settles and a line a person does — so it should look like the same
    /// rule.
    /// </summary>
    public bool IsOwned => Stored is not null || IsActive;

    public string Hull => Stored?.Type ?? Build?.Hull ?? "unknown";

    public string HullName => EliteSpecifications.HullSaid(Hull);

    public string? Name => Stored?.Name ?? Build?.Name;

    /// <summary>How many slots still have work outstanding; every non-empty plan where the fleet did not check.</summary>
    public int Planned => Outstanding ?? Build?.Slots.Count(slot => !slot.IsEmpty) ?? 0;

    /// <summary>Where it is, in one phrase, or what it is waiting on.</summary>
    public string Where()
    {
        if (IsActive)
        {
            // Named for the ship under the Commander too.
            return Stored is { HasSystem: true } flown
                ? $"you are flying it — {flown.StarSystem}"
                : "you are flying it";
        }

        if (Stored is null)
        {
            return Sold ? "sold" : "not bought yet";
        }

        if (Stored.InTransit)
        {
            return "in transit";
        }

        // **The system is named either way** (asked for 2026-08-20: "print in the ship list what system the
        // ship is in"). "here" alone answered a different question from the one the list is for — a Commander
        // scanning the fleet is working out where to fly, and a row that says "here" makes them select the
        // ship to find out where "here" is.
        return Stored.Here && Stored.HasSystem
            ? $"here — {Stored.StarSystem}"
            : Stored.StarSystem;
    }

    /// <summary>The line as the index shows it and as d47 says it.</summary>
    public string Describe()
    {
        var said = Name is { Length: > 0 } name ? $"{name} ({HullName})" : HullName;

        return $"{said} — {Where()}";
    }
}

/// <summary>The Commander's ship builds, joined to the fleet the journal reports (Phase 26, "Ships").</summary>
public sealed class ShipPlanService(
    ShipBuildStore store,
    ChecklistService checklists,
    Func<CommanderGameState?> state)
{
    public ShipBuildStore Store => store;

    /// <summary>Whose plans are being read and written.</summary>
    private string Fid => state()?.Identity.FrontierId ?? string.Empty;

    private string? CommanderName => state()?.Identity.Name;

    /// <summary>This Commander's builds — every read here goes through this, never the whole file.</summary>
    public IReadOnlyList<ShipBuild> Mine => store.BuildsFor(Fid);

    /// <summary>This Commander's build for a journal ship id, or null when nothing is planned.</summary>
    public ShipBuild? ForShip(int shipId) => store.ForShip(Fid, shipId);

    /// <summary>
    /// The fleet as the page shows it: every ship the Commander owns, and every hull they intend, in
    /// one list.
    /// </summary>
    public IReadOnlyList<FleetEntry> Fleet()
    {
        var live = state();
        var active = live?.Ship;
        var builds = Mine;
        var entries = new List<FleetEntry>();
        var claimed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // The ship being flown, which the fleet snapshot does not list: StoredShips is what is in the racks,
        // and the one under the Commander is by definition not.
        if (active is { IsKnown: true, ShipId: { } activeId })
        {
            var build = builds.FirstOrDefault(candidate => candidate.ShipId == activeId);

            entries.Add(new FleetEntry(
                build,
                // "unknown" rather than "here" when the location is not known yet: it is the word every other
                // path writes for a system nothing has named, and StoredShip.HasSystem is what asks. "here"
                // read as a system name to anything that did not know better — including the glyph that
                // copies one onto the clipboard.
                new StoredShip(activeId, active.Type ?? "unknown", active.Name, live?.Location.StarSystem ?? "unknown")
                {
                    Here = true,
                },
                IsActive: true,
                Outstanding: OutstandingFor(build)));

            if (build is not null)
            {
                claimed.Add(build.Id);
            }
        }

        else if (live?.LastFlownShip is { ShipId: { } lastId } last)
        {
            var build = builds.FirstOrDefault(candidate => candidate.ShipId == lastId);

            entries.Add(new FleetEntry(
                build,
                new StoredShip(lastId, last.Type ?? "unknown", last.Name, live.Location.StarSystem ?? "unknown")
                {
                    Here = true,
                },
                IsActive: true,
                LastFlown: true,
                Outstanding: OutstandingFor(build)));

            if (build is not null)
            {
                claimed.Add(build.Id);
            }
        }

        foreach (var ship in live?.Fleet.Ships ?? [])
        {
            if (active is { ShipId: { } flying } && ship.ShipId == flying)
            {
                continue;
            }

            var build = builds.FirstOrDefault(candidate => candidate.ShipId == ship.ShipId);

            entries.Add(new FleetEntry(build, ship, IsActive: false, Outstanding: OutstandingFor(build)));

            if (build is not null)
            {
                claimed.Add(build.Id);
            }
        }

        // Everything else the Commander has planned.
        var fleetKnown = live?.Fleet.IsKnown == true;

        foreach (var build in builds)
        {
            if (!claimed.Contains(build.Id))
            {
                entries.Add(new FleetEntry(
                    build,
                    Stored: null,
                    IsActive: false,
                    Outstanding: OutstandingFor(build),
                    Sold: fleetKnown && build.ShipId is not null));
            }
        }

        return entries;
    }

    /// <summary>The slots of a build whose plan is not yet met by what is fitted; every non-empty plan for a hull not bought.</summary>
    private int OutstandingFor(ShipBuild? build)
    {
        if (build is null)
        {
            return 0;
        }

        var seen = build.ShipId is { } shipId ? SeenModules(shipId, state()) : null;

        return build.Slots.Count(slot => Outstanding(slot, seen));
    }

    /// <summary>The entry for one build, or null.</summary>
    public FleetEntry? Entry(string buildId) =>
        Fleet().FirstOrDefault(entry => entry.Build?.Id == buildId);

    /// <summary>
    /// The build a phrase means, made if it does not exist yet: the ship named, the one being flown
    /// when nothing is named, or a fresh intended build when the phrase names a hull the Commander does
    /// not own.
    /// </summary>
    public static ShipBuild? Which(ShipPlanService ships, string? named)
    {
        var fleet = ships.Fleet();

        if (string.IsNullOrWhiteSpace(named))
        {
            return ships.Existing(fleet.FirstOrDefault(entry => entry.IsActive));
        }

        var asked = ChecklistKeys.Compact(named);

        var byName = fleet.Where(entry => ChecklistKeys.Compact(entry.Name) == asked).ToList();

        if (byName.Count == 1)
        {
            return ships.Existing(byName[0]);
        }

        var byHull = fleet
            .Where(entry => ChecklistKeys.Compact(entry.HullName) == asked
                            || ChecklistKeys.Compact(entry.Hull) == asked)
            .ToList();

        if (byHull.Count == 1)
        {
            return ships.Existing(byHull[0]);
        }

        // Nothing owned answers to that name.
        return byHull.Count == 0 && byName.Count == 0 ? ships.Intend(named) : null;
    }

    /// <summary>The build behind an entry, started if the ship has none yet.</summary>
    private ShipBuild? Existing(FleetEntry? entry) => entry switch
    {
        null => null,
        { Build: { } build } => build,
        { Stored: { } stored } => BuildFor(stored.ShipId, stored.Type, stored.Name),
        _ => null,
    };

    /// <summary>
    /// Starts a build for a ship the Commander owns, or hands back the one that is already there.
    /// </summary>
    public ShipBuild BuildFor(int shipId, string hull, string? name = null)
    {
        if (ForShip(shipId) is { } existing)
        {
            return existing;
        }

        // The symbol, whatever the caller had.
        var build = new ShipBuild(Fid, NextId(), Knowledge.EliteSpecifications.Ship(hull)?.Symbol ?? hull, shipId, name)
        {
            CommanderName = CommanderName,
        };

        store.Save([.. store.Builds, build]);
        return build;
    }

    /// <summary>Starts a build for a hull the Commander does not own (Phase 26).</summary>
    public ShipBuild? Intend(string hull, string? name = null)
    {
        if (EliteSpecifications.Ship(hull) is not { } specification)
        {
            return null;
        }

        var build = new ShipBuild(Fid, NextId(), specification.Symbol, ShipId: null, name)
        {
            CommanderName = CommanderName,
        };

        store.Save([.. store.Builds, build]);
        return build;
    }

    /// <summary>Plans one slot, replacing whatever was planned there.</summary>
    public bool Plan(string buildId, SlotPlan slot)
    {
        if (store.Find(buildId) is not { } build || string.IsNullOrWhiteSpace(slot.Slot))
        {
            return false;
        }

        Replace(build.With(slot));
        return true;
    }

    /// <summary>
    /// Replaces a build's slot plans with an imported loadout's and forgets its priority moves; changes
    /// nothing where the hull differs. With <paramref name="dropMet"/> on an owned ship, slots already
    /// met by what is fitted are left out and counted.
    /// </summary>
    public string Import(string buildId, LoadoutImport imported, bool dropMet)
    {
        if (store.Find(buildId) is not { } build)
        {
            return "There is no such build.";
        }

        if (imported.Refusal is { } refusal)
        {
            return refusal;
        }

        var hull = EliteSpecifications.Ship(build.Hull)?.Symbol ?? build.Hull;

        if (!string.Equals(hull, imported.Hull, StringComparison.OrdinalIgnoreCase))
        {
            return $"That loadout is for a {EliteSpecifications.HullSaid(imported.Hull ?? string.Empty)}, "
                   + $"and this build is for a {build.HullName}. Nothing was changed.";
        }

        var slots = imported.Slots;
        var met = 0;

        if (dropMet && build.ShipId is { } shipId)
        {
            var seen = SeenModules(shipId, state());

            slots =
            [
                .. slots.Where(plan =>
                {
                    if (Outstanding(plan, seen))
                    {
                        return true;
                    }

                    met++;
                    return false;
                }),
            ];
        }

        Replace(build with
        {
            Slots = slots,
            PriorityMoves = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase),
        });

        var said = $"Planned {Count(slots.Count, "slot")} from the loadout.";

        if (met > 0)
        {
            said += $" {Count(met, "slot")} already matched what is fitted and {(met == 1 ? "was" : "were")} left out.";
        }

        if (imported.Unread.Count > 0)
        {
            said += $" I could not read {Count(imported.Unread.Count, "part")}: {string.Join("; ", imported.Unread)}.";
        }

        return said;
    }

    /// <summary>
    /// The core internal slots the Standard A-Rating plans, with the rating and the plain module for each.
    /// Armour and the fuel tank are not among them.
    /// </summary>
    public static IReadOnlyList<(string Slot, string Rating, string Plain)> StandardRatings { get; } =
    [
        ("PowerPlant", "A", "Power Plant"),
        ("MainEngines", "A", "Thrusters"),
        ("FrameShiftDrive", "A", "Frame Shift Drive"),
        ("LifeSupport", "D", "Life Support"),
        ("PowerDistributor", "A", "Power Distributor"),
        ("Radar", "D", "Sensors"),
    ];

    /// <summary>
    /// Plans each of <see cref="StandardRatings"/> at its rating and the slot's own size, in the family the slot's
    /// plan names, else the one fitted, else the hull's stock one, and the plain module where that family has no
    /// such module. Keeps each slot plan's engineering and priority, and writes nothing to a slot that already holds
    /// or plans its target.
    /// </summary>
    public string StandardA(string buildId)
    {
        if (store.Find(buildId) is not { } build)
        {
            return "There is no such build.";
        }

        if (EliteSpecifications.Slots(build.Hull).Count == 0)
        {
            return $"I do not know the slots of a {build.HullName}, so nothing was planned.";
        }

        var fitted = build.ShipId is { } shipId ? FittedModules(shipId) : [];
        var stock = EliteSpecifications.Ship(build.Hull)?.Stock ?? [];
        var planned = 0;
        var already = 0;

        foreach (var (slotName, rating, plain) in StandardRatings)
        {
            if (EliteSpecifications.Slot(build.Hull, slotName) is not { } slot)
            {
                continue;
            }

            var existing = build.For(slotName);
            var module = fitted.FirstOrDefault(candidate =>
                string.Equals(candidate.Slot, slotName, StringComparison.OrdinalIgnoreCase));

            var offers = EliteSpecifications.ModulesFor(slot);

            var family = (existing?.Variant is { Length: > 0 } variant ? EliteSpecifications.Module(variant)?.Name : null)
                         ?? (existing?.Module is { Length: > 0 } named ? named : null)
                         ?? EliteSpecifications.Module(module?.Item)?.Name
                         ?? offers.FirstOrDefault(offer => stock.Contains(offer.Symbol, StringComparer.OrdinalIgnoreCase))?.Name
                         ?? plain;

            ModuleSpecification? Offered(string name) => offers.FirstOrDefault(offer =>
                string.Equals(offer.Name, name, StringComparison.OrdinalIgnoreCase)
                && offer.Class == slot.Size
                && string.Equals(offer.Rating, rating, StringComparison.OrdinalIgnoreCase));

            if ((Offered(family) ?? Offered(plain)) is not { } target)
            {
                continue;
            }

            var plansTarget = string.Equals(existing?.Variant, target.Symbol, StringComparison.OrdinalIgnoreCase);
            var plansNoModule = existing?.Variant is not { Length: > 0 } && existing?.Module is not { Length: > 0 };
            var fitsTarget = string.Equals(module?.Item, target.Symbol, StringComparison.OrdinalIgnoreCase);

            if (plansTarget || (plansNoModule && fitsTarget))
            {
                already++;
                continue;
            }

            build = build.With((existing ?? new SlotPlan(slotName)) with { Module = target.Name, Variant = target.Symbol });
            planned++;
        }

        if (planned > 0)
        {
            Replace(build);
        }

        if (planned == 0)
        {
            return "Every core internal already has the Standard A-Rating.";
        }

        var said = $"Planned {Count(planned, "core internal")}.";

        return already == 0
            ? said
            : $"{said[..^1]}; {already.ToString(CultureInfo.InvariantCulture)} {(already == 1 ? "was" : "were")} already there.";
    }

    /// <summary>The slots Standard Engineering plans, with the blueprint, grade and experimental effect for each.</summary>
    public static IReadOnlyList<SlotPlan> StandardEngineered { get; } =
    [
        new("Armour", "Heavy Duty", 5, "Deep Plating"),
        new("MainEngines", "Dirty Drive Tuning", 5, "Drag Drives"),
        new("FrameShiftDrive", "Increased FSD Range", 5, "Mass Manager"),
    ];

    /// <summary>
    /// Plans the engineering of <see cref="StandardEngineered"/>, replacing any other engineering planned there and
    /// keeping each slot plan's module, variant and priority. Writes nothing to a slot that already plans it, or that
    /// plans neither a module nor engineering and is fitted with it.
    /// </summary>
    public string StandardEngineering(string buildId)
    {
        if (store.Find(buildId) is not { } build)
        {
            return "There is no such build.";
        }

        if (EliteSpecifications.Slots(build.Hull).Count == 0)
        {
            return $"I do not know the slots of a {build.HullName}, so nothing was planned.";
        }

        var fitted = build.ShipId is { } shipId ? SeenModules(shipId, state()) : null;
        var planned = 0;
        var already = 0;

        foreach (var target in StandardEngineered)
        {
            if (EliteSpecifications.Slot(build.Hull, target.Slot) is null)
            {
                continue;
            }

            var existing = build.For(target.Slot);

            var plansTarget = existing is not null
                              && existing.Grade == target.Grade
                              && string.Equals(existing.Blueprint, target.Blueprint, StringComparison.OrdinalIgnoreCase)
                              && string.Equals(existing.Experimental, target.Experimental, StringComparison.OrdinalIgnoreCase);

            var plansNothing = existing is null or { IsEmpty: true, Variant: null };

            if (plansTarget || (plansNothing && !Outstanding(target, fitted)))
            {
                already++;
                continue;
            }

            build = build.With((existing ?? new SlotPlan(target.Slot)) with
            {
                Blueprint = target.Blueprint,
                Grade = target.Grade,
                Experimental = target.Experimental,
            });
            planned++;
        }

        if (planned == 0)
        {
            return "The armour, thrusters and frame shift drive already have Standard Engineering.";
        }

        Replace(build);

        var said = $"Planned engineering on {Count(planned, "core internal")}";

        return already == 0 ? $"{said}." : $"{said}; {already.ToString(CultureInfo.InvariantCulture)} already had it.";
    }

    private static string Count(int count, string noun) =>
        $"{count.ToString(CultureInfo.InvariantCulture)} {noun}{(count == 1 ? string.Empty : "s")}";

    public const string CoreNotEmpty = "A core internal cannot be left empty.";
    public const string NothingFitted = "No module is fitted here.";
    public const string AlreadyEmpty = "This slot is already planned empty.";
    public const string NotEmptiable = "That is not a hardpoint, a utility mount or an optional internal.";

    /// <summary>Why a slot cannot be planned empty, or null where it can.</summary>
    public string? WhyNotEmpty(ShipBuild build, string slot)
    {
        ArgumentNullException.ThrowIfNull(build);

        switch (EliteSpecifications.Slot(build.Hull, slot)?.Kind ?? EliteSpecifications.KindOf(slot))
        {
            case ShipSlotKind.Core:
                return CoreNotEmpty;

            case null:
                return NotEmptiable;
        }

        if (build.ShipId is not { } shipId
            || !FittedModules(shipId).Any(module => string.Equals(module.Slot, slot, StringComparison.OrdinalIgnoreCase)))
        {
            return NothingFitted;
        }

        return build.For(slot) is { LeaveEmpty: true } ? AlreadyEmpty : null;
    }

    /// <summary>Plans a slot to be left empty, replacing whatever was planned there. Returns why not, or null where it did.</summary>
    public string? LeaveEmpty(string buildId, string slot)
    {
        if (store.Find(buildId) is not { } build)
        {
            return "There is no such build.";
        }

        if (WhyNotEmpty(build, slot) is { } refusal)
        {
            return refusal;
        }

        Replace(build.With(SlotPlan.ToLeaveEmpty(slot)));
        return null;
    }

    /// <summary>
    /// The journal's name for a slot said by its name, by the name the panel shows, or by the one module on this
    /// build's own ship that answers to it; as it was said where nothing does.
    /// </summary>
    public string SlotOn(ShipBuild build, string spoken)
    {
        ArgumentNullException.ThrowIfNull(build);

        var wanted = ChecklistKeys.Compact(spoken);

        // Shown as "Compartment 4 (size 5)" and said as "compartment 4".
        var laid = EliteSpecifications.Slots(build.Hull).FirstOrDefault(slot =>
            ChecklistKeys.Compact(slot.Name) == wanted
            || ChecklistKeys.Compact(slot.Describe()) == wanted
            || ChecklistKeys.Compact(slot.Describe().Split(" (")[0]) == wanted);

        return laid?.Name
               ?? (build.ShipId is { } shipId && Seen(shipId, state()) is { } loadout
                   ? ChecklistEvaluator.Fitted(loadout, spoken)?.Slot
                   : null)
               ?? spoken.Trim();
    }

    /// <summary>Takes a slot's plan out, leaving the rest of the build alone.</summary>
    public bool Clear(string buildId, string slot)
    {
        if (store.Find(buildId) is not { } build || build.For(slot) is null)
        {
            return false;
        }

        Replace(build.Without(slot));
        return true;
    }

    /// <summary>
    /// Takes the blueprint, grade and experimental out of a slot's plan and keeps its module, variant and priority;
    /// a plan that names no module is taken out whole.
    /// </summary>
    public bool ClearEngineering(string buildId, string slot)
    {
        if (store.Find(buildId) is not { } build || build.For(slot) is not { HasEngineering: true } plan)
        {
            return false;
        }

        var kept = plan with { Blueprint = null, Grade = 0, Experimental = null };

        Replace(kept.IsEmpty ? build.Without(slot) : build.With(kept));
        return true;
    }

    /// <summary>
    /// Remembers a slot moved to a priority group, 1 to 5. Changes no slot plan, so nothing reaches the
    /// checklist.
    /// </summary>
    public bool Move(string buildId, string slot, int priority)
    {
        if (store.Find(buildId) is not { } build || string.IsNullOrWhiteSpace(slot) || priority is < 1 or > 5)
        {
            return false;
        }

        Replace(build.Move(slot.Trim(), priority));
        return true;
    }

    /// <summary>Forgets every priority move on one build.</summary>
    public bool ClearMoves(string buildId)
    {
        if (store.Find(buildId) is not { } build || build.PriorityMoves.Count == 0)
        {
            return false;
        }

        Replace(build with { PriorityMoves = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) });
        return true;
    }

    /// <summary>
    /// Drops the plan. An owned, unsold ship's build stays under its id with nothing planned, and its checklist
    /// lines are kept; any other build is removed with the lines it put on the checklist.
    /// </summary>
    public string Delete(string buildId)
    {
        if (store.Find(buildId) is not { } build)
        {
            return "There is no such build.";
        }

        var sold = Entry(buildId)?.Sold == true;

        if (build.IsOwned && !sold)
        {
            Replace(build with
            {
                Slots = [],
                PriorityMoves = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase),
            });
        }
        else
        {
            Drop(build);
        }

        if (sold && build.ShipId is { } soldId)
        {
            checklists.ForgetShip(soldId, _ => true);

            return $"Deleted the sold {build.Describe()}, and what its plan put on your checklist.";
        }

        var scope = build.Scope;

        if (!build.IsOwned)
        {
            var listed = checklists.Document.Items.Any(item => item.Scope.Same(scope));

            checklists.ForgetBuild(build.Id);

            return listed
                ? $"Dropped the plan for a {build.HullName}, and its list on the Checklist tab."
                : $"Dropped the plan for a {build.HullName}.";
        }

        var promoted = checklists.Document.Items
            .Any(item => item.Scope.Same(scope)
                         && item.Source == ChecklistSource.EngineeringPlan);

        if (!promoted)
        {
            return $"Dropped the plan for {build.Describe()}.";
        }

        // Kept, and said.
        return $"Dropped the plan for {build.Describe()}. What it already put on your checklist is "
               + "still there, on the Checklist tab, because you ordered your list around it.";
    }

    /// <summary>
    /// Deletes each build whose ship is gone — sold in <paramref name="events"/>, or its id now reporting
    /// a different hull — with the derived checklist lines about that ship, and says nothing. An owned
    /// ship's build also takes the name the journal last gave it. Pass no
    /// events for a replayed backlog, where a sold id may already belong to a later ship.
    /// </summary>
    public void DropGone(IEnumerable<JournalEvent> events)
    {
        foreach (var journalEvent in events)
        {
            // A part exchange sells the current ship too.
            if (journalEvent.Kind is "ShipyardSell" or "ShipyardBuy"
                && journalEvent.Int("SellShipID") is { } sold)
            {
                Drop(ForShip(sold));
                checklists.ForgetShip(sold, _ => true);
            }
        }

        if (state()?.Loadouts is not { IsKnown: true } loadouts)
        {
            return;
        }

        // Only a loadout actually reported for the id counts: a sale removes the id's loadout, so a sold id is
        // not compared.
        var renamed = new Dictionary<string, string?>();

        foreach (var build in Mine)
        {
            if (build.ShipId is not { } id || loadouts.For(id)?.Loadout is not { } loadout)
            {
                continue;
            }

            if (loadout.Type is { } type && !ChecklistEvaluator.SameHull(build.Hull, type))
            {
                Drop(build);
                checklists.ForgetShip(id, item => item.Hull is not { } hull || !ChecklistEvaluator.SameHull(hull, type));
            }
            else if (loadout.Name != build.Name)
            {
                renamed[build.Id] = loadout.Name;
            }
        }

        // The journal's name for an owned ship, saved once.
        if (renamed.Count > 0)
        {
            store.Save([.. store.Builds.Select(build => renamed.TryGetValue(build.Id, out var name) ? build with { Name = name } : build)]);
        }

        // Lines with no build behind them are judged by the hull written on each.
        var ships = checklists.Document.Items
            .Where(item => item is { Kind: ChecklistItemKind.Derived, Hull: not null }
                           && item.Scope.Group == ChecklistGroup.Ship)
            .Select(item => int.TryParse(item.Scope.Key, NumberStyles.Integer, CultureInfo.InvariantCulture, out var id)
                ? id
                : (int?)null)
            .OfType<int>()
            .Distinct()
            .ToList();

        foreach (var id in ships)
        {
            if (loadouts.For(id)?.Loadout.Type is { } type)
            {
                checklists.ForgetShip(id, item => item.Hull is { } hull && !ChecklistEvaluator.SameHull(hull, type));
            }
        }
    }

    private void Drop(ShipBuild? build)
    {
        if (build is not null)
        {
            store.Save([.. store.Builds.Where(other => other.Id != build.Id)]);
        }
    }

    /// <summary>
    /// Deletes each slot's plan that nothing is still owed against what is fitted there — matched live
    /// where the Commander is aboard the ship, remembered otherwise. Silent, like <see cref="DropGone"/>
    /// (#255).
    /// </summary>
    public void DropMetSlots()
    {
        foreach (var build in Mine.ToList())
        {
            DropMetSlots(build.Id);
        }
    }

    /// <summary>Deletes the plan of each of one build's met slots in a single write, and returns how many.</summary>
    public int DropMetSlots(string buildId)
    {
        if (store.Find(buildId) is not { } build)
        {
            return 0;
        }

        var met = MetSlots(build);

        if (met.Count == 0)
        {
            return 0;
        }

        Replace(met.Aggregate(build, (kept, slot) => kept.Without(slot)));
        return met.Count;
    }

    /// <summary>The slots of a build whose plan nothing is still owed against, by the slot names the plan uses.</summary>
    public IReadOnlyList<string> MetSlots(ShipBuild build)
    {
        ArgumentNullException.ThrowIfNull(build);

        if (build.ShipId is not { } shipId)
        {
            return [];
        }

        var seen = SeenModules(shipId, state());

        return
        [
            .. build.Slots
                .Where(slot => !slot.IsEmpty && !Outstanding(slot, seen))
                .Select(slot => slot.Slot),
        ];
    }

    /// <summary>
    /// What a build still needs bought: the hull where the ship is not owned, and each planned module
    /// neither fitted in its slot nor in module storage. A stored copy covers one slot.
    /// </summary>
    public ShipPurchases ToBuy(ShipBuild build) => ToBuy(build, state());

    /// <summary>The same list, read from a game state.</summary>
    public static ShipPurchases ToBuy(ShipBuild build, CommanderGameState? game)
    {
        var storage = game?.Modules ?? ModuleStore.Empty;
        var unclaimed = storage.Modules.ToList();
        var fitted = build.ShipId is { } shipId ? FittedModules(shipId, game) : [];
        var items = new List<ShipPurchase>();
        var removed = new List<string>();
        var unsearchable = new List<UnsearchablePurchase>();

        if (!build.IsOwned && OutfittingItem.TryParse(build.HullName, out var hull, out _))
        {
            var arxOnly = EliteSpecifications.Ship(build.Hull) is { IsArxEarlyAccess: true } specified
                          && !BestShip.Owned(game).Contains(specified.Symbol);

            items.Add(new ShipPurchase(hull, build.Hull, null) { ArxOnly = arxOnly });
        }

        foreach (var plan in build.Slots)
        {
            if (plan.Variant is not { Length: > 0 } && plan.Module is not { Length: > 0 })
            {
                continue;
            }

            var fittedHere = fitted.FirstOrDefault(candidate =>
                string.Equals(candidate.Slot, plan.Slot, StringComparison.OrdinalIgnoreCase));

            if (fittedHere is not null && IsWhatWasWanted(plan, fittedHere))
            {
                continue;
            }

            var specification = plan.Variant is { Length: > 0 } variant ? EliteSpecifications.Module(variant) : null;
            var name = specification?.Name ?? plan.Module;

            if (name is not { Length: > 0 })
            {
                continue;
            }

            var wantedClass = specification is { Class: { } size, Rating: { } rating }
                ? size.ToString(CultureInfo.InvariantCulture) + rating
                : null;

            var held = plan.Variant is { Length: > 0 } exact
                ? unclaimed.FindIndex(stored => string.Equals(stored.Symbol, exact, StringComparison.OrdinalIgnoreCase))
                : -1;

            if (held < 0)
            {
                held = unclaimed.FindIndex(stored =>
                    Knowledge.Catalogue.Relax(stored.Name) == Knowledge.Catalogue.Relax(name)
                    && (wantedClass is null || stored.Class is null
                        || string.Equals(stored.Class, wantedClass, StringComparison.OrdinalIgnoreCase)));
            }

            if (held >= 0)
            {
                unclaimed.RemoveAt(held);
                continue;
            }

            if (plan.RemovedModule() is { } gone)
            {
                if (!removed.Contains(gone, StringComparer.OrdinalIgnoreCase))
                {
                    removed.Add(gone);
                }

                continue;
            }

            var free = name.EndsWith(ShipPurchase.FreeSuffix, StringComparison.OrdinalIgnoreCase);
            var standard = free ? name[..^ShipPurchase.FreeSuffix.Length].TrimEnd() : name;
            var display = wantedClass is null ? standard : $"{wantedClass} {standard}";
            var symbol = plan.Variant ?? specification?.Symbol;

            if ((specification?.Mount is { } mount && OutfittingItem.TryParse($"{display} {mount}", out var item, out _))
                || OutfittingItem.TryParse(display, out item, out _))
            {
                items.Add(new ShipPurchase(item, symbol, plan.Slot) { Free = free });
            }
            else
            {
                unsearchable.Add(new UnsearchablePurchase(
                    wantedClass is null ? name : $"{wantedClass} {name}", symbol, plan.Slot));
            }
        }

        return new ShipPurchases(items, storage.IsKnown) { Removed = removed, Unsearchable = unsearchable };
    }

    /// <summary>What is fitted on a ship right now, live where it is the one the Commander is aboard and
    /// remembered otherwise.</summary>
    private IReadOnlyList<ShipModule> FittedModules(int shipId) => FittedModules(shipId, state());

    private static IReadOnlyList<ShipModule> FittedModules(int shipId, CommanderGameState? live) =>
        SeenModules(shipId, live) ?? [];

    /// <summary>What is fitted on a ship, or null where no loadout with modules in it has been seen.</summary>
    private static IReadOnlyList<ShipModule>? SeenModules(int shipId, CommanderGameState? live) =>
        Seen(shipId, live) is { Modules: { Count: > 0 } modules } ? modules : null;

    private static ShipLoadout? Seen(int shipId, CommanderGameState? live) =>
        live?.Ship is { IsKnown: true } loadout && loadout.ShipId == shipId
            ? loadout
            : live?.Loadouts.For(shipId)?.Loadout;

    private static bool Outstanding(SlotPlan plan, IReadOnlyList<ShipModule>? seen) =>
        Outstanding(
            plan,
            seen?.FirstOrDefault(candidate => string.Equals(candidate.Slot, plan.Slot, StringComparison.OrdinalIgnoreCase)),
            seen is not null);

    /// <summary>Whether a slot's plan still has work outstanding against what is fitted there (#255).</summary>
    /// <param name="seen">
    /// Whether the ship's loadout is known, so that no module means an empty slot. A plan to leave a slot empty is met
    /// only when it is.
    /// </param>
    public static bool Outstanding(SlotPlan? plan, ShipModule? module, bool seen = false)
    {
        if (plan is null || plan.IsEmpty)
        {
            return false;
        }

        if (plan.LeaveEmpty)
        {
            return !seen || module is not null;
        }

        // Nothing there yet, so everything the plan asks for is still to do.
        if (module is null)
        {
            return true;
        }

        if (!IsWhatWasWanted(plan, module))
        {
            // Something else is in the slot.
            return true;
        }

        return !AppliedEngineering.Blueprint(plan, module) || !AppliedEngineering.Experimental(plan, module);
    }

    /// <summary>
    /// What a build's slots still ask of the game: each planned slot's request without the blueprint or
    /// experimental the fitted module already has. A slot with nothing left is left out.
    /// </summary>
    public IReadOnlyList<BuildRequest> StillToDo(ShipBuild build)
    {
        ArgumentNullException.ThrowIfNull(build);

        return [.. build.Slots.Select(slot => StillToDo(build, slot)).OfType<BuildRequest>()];
    }

    /// <summary>One slot's request without what the fitted module already has, or null when nothing is left.</summary>
    public BuildRequest? StillToDo(ShipBuild build, SlotPlan plan)
    {
        ArgumentNullException.ThrowIfNull(build);
        ArgumentNullException.ThrowIfNull(plan);

        var request = plan.ToRequest();

        if (build.ShipId is { } shipId
            && FittedModules(shipId).FirstOrDefault(candidate =>
                string.Equals(candidate.Slot, plan.Slot, StringComparison.OrdinalIgnoreCase)) is { } module
            && IsWhatWasWanted(plan, module))
        {
            if (AppliedEngineering.Blueprint(plan, module))
            {
                request = request with { Blueprint = null, Grade = null };
            }

            if (AppliedEngineering.Experimental(plan, module))
            {
                request = request with { Experimental = null };
            }
        }

        return request.Blueprint is null && request.Grade is null && request.Experimental is null ? null : request;
    }

    /// <summary>Whether the fitted module is the one the plan asked for.</summary>
    private static bool IsWhatWasWanted(SlotPlan plan, ShipModule module)
    {
        if (plan.Variant is { Length: > 0 } variant)
        {
            return string.Equals(variant, module.Item, StringComparison.OrdinalIgnoreCase);
        }

        if (plan.Module is not { Length: > 0 } wanted)
        {
            // A plan asking only for a roll is about whatever is in the slot.
            return true;
        }

        var here = EliteSpecifications.Module(module.Item)?.Name;

        return here is { Length: > 0 } && string.Equals(here, wanted, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Offers a build to the checklist (Phase 26, "A plan reaches the checklist when you say so").
    /// </summary>
    public string Promote(string buildId)
    {
        if (store.Find(buildId) is not { } build)
        {
            return "There is no such build.";
        }

        var scope = build.Scope;

        var planned = build.Slots
            .Where(slot => slot.LeaveEmpty
                           || slot.Blueprint is not null
                           || slot.Grade > 0
                           || slot.Experimental is not null
                           || slot.Module is { Length: > 0 }
                           || slot.Variant is { Length: > 0 })
            .ToList();

        if (planned.Count == 0)
        {
            return $"Nothing is planned for {build.Describe()} yet.";
        }

        IReadOnlyList<ChecklistItem> items = EngineeringPlan.Items(
            scope,
            build.Hull,
            [.. planned.Select(slot => slot.ToRequest())],

            // The ship being flown names no slot on a hull not bought yet.
            build.IsOwned ? checklists.SlotFor : null);

        // Every slot this build has an opinion about.
        IReadOnlyCollection<string> replacing = [.. build.Slots.Select(slot => slot.Slot)];

        if (!build.IsOwned)
        {
            items = [HullLine(build), .. items.Select(item => item with { BuildName = build.Name })];
            replacing = [build.Hull, .. replacing];
        }

        return checklists.AdoptPlan(scope, ChecklistSource.EngineeringPlan, items, replacing, wholePlan: true, materials: true);
    }

    /// <summary>The first line of a planned ship's list: "Buy a Python".</summary>
    private static ChecklistItem HullLine(ShipBuild build)
    {
        var intent = new ChecklistIntent(ChecklistIntentKind.Hull, build.Hull);

        return new ChecklistItem
        {
            Key = ChecklistKeys.For(intent),
            Scope = build.Scope,
            Kind = ChecklistItemKind.Derived,
            Source = ChecklistSource.EngineeringPlan,
            Text = $"Buy {IndefiniteArticle.With(build.HullName)}",
            Intent = intent,
            Hull = build.Hull,
            BuildName = build.Name,
            Provenance = ChecklistProvenance.Asserted,
        };
    }

    /// <summary>
    /// Watches for the Commander buying — or boarding — a hull they had planned for, and adopts the
    /// plan onto it (Phase 26; the boarding half is remediation.md 17, item 7).
    /// </summary>
    /// <param name="announce">False on the priming tick and while off duty, which leaves the checklist silent.</param>
    public IReadOnlyList<string> Observe(IEnumerable<JournalEvent> events, bool announce = true)
    {
        // Builds from before the file carried a Commander are claimed by the first one seen — a pre-existing
        // file was written by the installation's one Commander, and leaving them unowned would empty every
        // fleet page on the release that added the key.
        if (state()?.Identity is { FrontierId.Length: > 0 } identity)
        {
            store.Adopt(identity.FrontierId, identity.Name);
        }

        var said = new List<string>();

        foreach (var journalEvent in events)
        {
            // Two events, and the second is remediation.md 17 item 7. `ShipyardNew` is the moment of purchase
            // and was the only one — which binds nothing for a Commander who bought the hull before planning
            // it, or who bought it while d47 was not running. `Loadout` is the stronger signal anyway: it
            // says the Commander is sitting in the thing.
            var (hull, shipId) = journalEvent.Kind switch
            {
                "ShipyardNew" => (journalEvent.Named("ShipType"), journalEvent.Int("NewShipID")),
                "Loadout" => (journalEvent.Named("Ship"), journalEvent.Int("ShipID")),
                _ => (null, null),
            };

            if (hull is null || shipId is not { } id)
            {
                continue;
            }

            // **Nothing is adopted onto a ship another build already holds.** One build per ship is the rule
            // Phase 26 is built on, and a second Python planned to buy would otherwise bind itself to the
            // Python already being flown the moment the Commander boarded it. `ShipyardNew` cannot collide —
            // the id is brand new — so this guards the path added here, which can be raised for a ship that
            // has been owned for a year.
            if (Mine.Any(build => build.ShipId == id))
            {
                continue;
            }

            var candidates = Mine
                .Where(build => !build.IsOwned
                                && string.Equals(build.Hull, hull, StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (candidates.Count != 1)
            {
                continue;
            }

            said.Add(Adopt(candidates[0].Id, id, announce));
        }

        return said;
    }

    /// <summary>Binds a prospective build to a real ship id.</summary>
    public string Adopt(string buildId, int shipId, bool announce = true)
    {
        if (store.Find(buildId) is not { } build)
        {
            return "There is no such build.";
        }

        if (ForShip(shipId) is { } already && already.Id != buildId)
        {
            return $"Ship {shipId.ToString(CultureInfo.InvariantCulture)} already has a build, and a ship has one.";
        }

        // The list first: a build saved as owned is never offered for adoption again.
        checklists.Bought(build.Id, shipId, build.Hull, announce);
        Replace(build with { ShipId = shipId });

        return $"That {build.HullName} is yours now, and the plan you had for one is pointed at it.";
    }

    private void Replace(ShipBuild build) =>
        store.Save(PlanLists.Replacing(store.Builds, build, other => other.Id));

    private string NextId() =>
        PlanLists.NextNumberedId(store.Builds.Select(build => build.Id), "ship-");
}
