using System.Globalization;

using System.Text;
using D47.Core.Engineers;
using D47.Core.Journal;
using D47.Core.Knowledge;

namespace D47.Core.Checklists;

/// <summary>Something worth saying out loud about an item whose computed verdict moved.</summary>
/// <param name="Key">Stable per item, so the callout engine's cooldown does its usual job.</param>
public sealed record ChecklistNews(string Key, string Text);

/// <summary>
/// What the list is being looked at through — remembered between sessions, and the same on every
/// surface.
/// </summary>
/// <param name="Filter">The chooser's key, or <see cref="ChecklistService.Everything"/>.</param>
/// <param name="IncludePartialGrades">
/// Whether the engineer filter also shows work an engineer here can only take part of the way
/// (change-requests.md 35).
/// </param>
/// <param name="PinnedEngineers">Engineers pinned before pins were per Commander, or null for none (#113).</param>
/// <param name="PinsByCommander">The engineers each Commander has pinned, by Frontier ID.</param>
public sealed record ChecklistView(
    string Filter,
    bool IncludePartialGrades,
    IReadOnlyList<int>? PinnedEngineers = null,
    IReadOnlyDictionary<string, IReadOnlyList<int>>? PinsByCommander = null);

/// <summary>
/// The one place the checklist is read from and written to (Phase 17, "TheApp keeps 'The Ultimate'
/// checklist").
/// </summary>
/// <param name="remember">
/// How the host writes the view down, or null where nothing should be remembered — a test, or a surface
/// with no view state behind it.
/// </param>
/// <param name="now">The time an unticked watched line starts counting from; without it, it never counts again.</param>
public sealed class ChecklistService(
    ChecklistStore list,
    ChecklistProposalStore proposals,
    Func<CommanderGameState?> commander,
    Action<ChecklistView>? remember = null,
    Func<bool>? removeFulfilled = null,
    Func<DateTimeOffset>? now = null)
{
    private DateTimeOffset Now => now?.Invoke() ?? DateTimeOffset.MaxValue;

    /// <summary>Whether a fulfilled derived item removes itself rather than staying ticked (#255).</summary>
    public bool RemoveFulfilled => removeFulfilled?.Invoke() ?? false;

    public ChecklistStore List => list;

    public ChecklistProposalStore Proposals => proposals;

    /// <summary>
    /// A proposal was accepted or declined, with the sentence that says what happened — the transcript's
    /// cue to settle its card, whichever surface or voice command did it (#277).
    /// </summary>
    public event Action<string, bool, string>? ProposalSettled;

    /// <summary>The Commander typed a line into a surface's Add box, with the Commander it was filed under.</summary>
    public event Action<string, ChecklistItem>? Typed;

    /// <summary>Raised once for each new line that lands on a checklist, with the scope it landed in.</summary>
    public event Action<ChecklistScope>? LineAdded;

    private CommanderGameState? State => commander();

    private string Fid => State?.Identity.FrontierId ?? string.Empty;

    private string? Name => State?.Identity.Name;

    public ChecklistDocument Document => list.For(Fid, Name);

    /// <summary>What the journal says about one item right now, or null when nothing can be said.</summary>
    public ChecklistVerdict? Verdict(ChecklistItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        var state = State;

        if (!PlanMaterials.Is(item))
        {
            return ChecklistEvaluator.Evaluate(item, state);
        }

        return state is null ? null : PlanMaterials.Verdict(item, MaterialNeeds(Document, state), state);
    }

    private PlanMaterialNeeds? _materialNeeds;

    /// <summary>The material needs of this document, read again only when the document or the materials held change.</summary>
    private PlanMaterialNeeds MaterialNeeds(ChecklistDocument document, CommanderGameState state, bool fresh = false)
    {
        var held = Volatile.Read(ref _materialNeeds);

        if (!fresh && held is not null && held.Reads(document, state))
        {
            return held;
        }

        var read = PlanMaterials.Read(document, state);
        Volatile.Write(ref _materialNeeds, read);
        return read;
    }

    /// <summary>The line as a Commander reads it, with the slot resolved to the module in it.</summary>
    public string Said(ChecklistItem item) => ChecklistWording.Said(item, State);

    /// <summary>The list an item is in, named — "Flamebrand (Anaconda)" rather than "ship 51".</summary>
    public string Where(ChecklistItem item) => ChecklistWording.Where(item, State);

    /// <summary>
    /// The line the Commander is working on, which is what a phrase saying "it" means (reported
    /// 2026-08-21).
    /// </summary>
    public ChecklistItemId? Selected { get; private set; }

    /// <summary>Raised when the selection moves and the list did not, so a page can redraw.</summary>
    public event Action? SelectionChanged;

    /// <summary>Which filter the list is under — the chooser's key, or <see cref="Everything"/>.</summary>
    public string Filter { get; private set; } = Everything;

    /// <summary>What a surface's search box has narrowed the list to.</summary>
    public string Query { get; private set; } = string.Empty;

    /// <summary>The key that means no filter at all.</summary>
    public const string Everything = "everything";

    /// <summary>Raised when the filter or the search text moves, so every surface can redraw.</summary>
    public event Action? FilterChanged;

    /// <summary>
    /// Raised when the system the Commander is in changes, so a surface under the engineer filter reads
    /// <see cref="HereKey"/> again instead of showing the system they left (#93).
    /// </summary>
    public event Action? HereChanged;

    /// <summary>
    /// Ties <see cref="HereChanged"/> to the journal. Without this the engineer filter still answers
    /// from live state and nothing tells a surface to ask again.
    /// </summary>
    public void Follow(GameStateStore states)
    {
        ArgumentNullException.ThrowIfNull(states);

        states.SystemChanged += () => HereChanged?.Invoke();
        states.CommanderChanged += _ => PinnedChanged?.Invoke();
    }

    /// <summary>Puts the list under a filter, or back under <see cref="Everything"/>.</summary>
    public void Choose(string? key)
    {
        var wanted = string.IsNullOrWhiteSpace(key) ? Everything : key.Trim();

        if (string.Equals(wanted, Filter, StringComparison.Ordinal))
        {
            return;
        }

        Filter = wanted;
        Remember();
        FilterChanged?.Invoke();
    }

    /// <summary>
    /// Whether the engineer filter also shows work an engineer here can only take part of the way —
    /// "Include Partial Grades", asked for 2026-08-23.
    /// </summary>
    public bool IncludePartialGrades { get; private set; }

    /// <summary>Switches the partial band on or off.</summary>
    public void IncludePartial(bool on)
    {
        if (on == IncludePartialGrades)
        {
            return;
        }

        IncludePartialGrades = on;
        Remember();
        FilterChanged?.Invoke();
    }

    private IReadOnlyList<int> _unkeyedPins = [];

    private readonly Dictionary<string, IReadOnlyList<int>> _pins = new(StringComparer.Ordinal);

    /// <summary>
    /// Which engineers the shown Commander has told d47 a blueprint is pinned with — entered on the
    /// engineer's own page, since d47 has no journal event for a pin (#113). Pins saved before pins were
    /// per Commander go to the first Commander shown.
    /// </summary>
    public IReadOnlyList<int> PinnedEngineers
    {
        get
        {
            var owner = commander()?.Identity.FrontierId;

            if (owner is null)
            {
                return _unkeyedPins;
            }

            if (_unkeyedPins.Count > 0)
            {
                _pins.TryAdd(owner, _unkeyedPins);
                _unkeyedPins = [];
                Remember();
            }

            return _pins.GetValueOrDefault(owner) ?? [];
        }
    }

    /// <summary>Raised when a blueprint is pinned or unpinned or another Commander is picked, so a surface under the pinned filter can redraw.</summary>
    public event Action? PinnedChanged;

    /// <summary>Whether the shown Commander has told d47 a blueprint is pinned with this engineer.</summary>
    public bool IsPinned(int engineerId) => PinnedEngineers.Contains(engineerId);

    /// <summary>Records or clears a pin (#113).</summary>
    public void Pin(int engineerId, bool pinned)
    {
        if (IsPinned(engineerId) == pinned)
        {
            return;
        }

        var current = PinnedEngineers;

        IReadOnlyList<int> next = pinned
            ? [.. current, engineerId]
            : [.. current.Where(id => id != engineerId)];

        if (commander()?.Identity.FrontierId is { } owner)
        {
            _pins[owner] = next;
        }
        else
        {
            _unkeyedPins = next;
        }

        Remember();
        PinnedChanged?.Invoke();
    }

    private void Remember() =>
        remember?.Invoke(new ChecklistView(
            Filter,
            IncludePartialGrades,
            _unkeyedPins.Count > 0 ? _unkeyedPins : null,
            new Dictionary<string, IReadOnlyList<int>>(_pins, StringComparer.Ordinal)));

    /// <summary>Narrows the list to what a Commander typed, or clears it.</summary>
    public void Search(string? query)
    {
        var wanted = (query ?? string.Empty).Trim();

        if (string.Equals(wanted, Query, StringComparison.Ordinal))
        {
            return;
        }

        Query = wanted;
        FilterChanged?.Invoke();
    }

    /// <summary>Takes up the filter a previous run was left under.</summary>
    public void Restore(ChecklistView? view)
    {
        if (view is null)
        {
            return;
        }

        Filter = string.IsNullOrWhiteSpace(view.Filter) ? Everything : view.Filter.Trim();
        IncludePartialGrades = view.IncludePartialGrades;
        _unkeyedPins = view.PinnedEngineers ?? [];

        _pins.Clear();

        foreach (var (frontierId, engineers) in view.PinsByCommander ?? new Dictionary<string, IReadOnlyList<int>>())
        {
            _pins[frontierId] = engineers;
        }
    }

    /// <summary>Points the selection at a line, or clears it.</summary>
    public void Select(ChecklistItemId? id)
    {
        var wanted = id is { } named && Document.Find(named) is not null ? id : null;

        if (Nullable.Equals(wanted, Selected))
        {
            return;
        }

        Selected = wanted;
        SelectionChanged?.Invoke();
    }

    /// <summary>
    /// The scope a bare phrase means. "This ship" and "this system" are the two a Commander says
    /// without naming, and both are answerable from where they are right now.
    /// </summary>
    public ChecklistScope ScopeFor(string? group, string? key)
    {
        var state = State;

        return group?.Trim().ToLowerInvariant() switch
        {
            "ship" => key is { Length: > 0 }
                ? new ChecklistScope(ChecklistGroup.Ship, key.Trim())
                : state?.Ship.ShipId is { } id ? ChecklistScope.Ship(id) : ChecklistScope.Universal,

            "system" => key is { Length: > 0 }
                ? ChecklistScope.System(key)
                : state?.Location.StarSystem is { } system ? ChecklistScope.System(system) : ChecklistScope.Universal,

            // Keyed on the id rather than on the name, because a Maverick taken from grade 3 to 5 changes its
            // symbol and keeps its id — and a list keyed on the symbol would be abandoned by the very upgrade
            // it was written to plan.
            "suit" => key is { Length: > 0 }
                ? new ChecklistScope(ChecklistGroup.Suit, key.Trim())
                : state?.OnFoot.SuitId is { } suit ? ChecklistScope.Suit(suit) : ChecklistScope.Universal,

            // The weapon in the Commander's hands, where exactly one is carried.
            "weapon" => key is { Length: > 0 }
                ? new ChecklistScope(ChecklistGroup.Weapon, key.Trim())
                : state?.OnFoot.Weapons is [{ ModuleId: { } only }]
                    ? ChecklistScope.Weapon(only)
                    : ChecklistScope.Universal,

            _ => ChecklistScope.Universal,
        };
    }

    /// <summary>
    /// What the journal calls the slot a Commander just named — "thrusters" becoming "MainEngines".
    /// </summary>
    public string SlotFor(string spoken)
    {
        if (State?.Ship is not { } ship || string.IsNullOrWhiteSpace(spoken))
        {
            return spoken;
        }

        var wanted = ChecklistKeys.Compact(spoken);

        if (ship.Modules.FirstOrDefault(module => ChecklistKeys.Compact(module.Slot) == wanted) is { } exact)
        {
            return exact.Slot;
        }

        var byItem = ship.Modules
            .Where(module => ChecklistKeys.Compact(ModuleNames.Readable(module.Item))
                .Contains(wanted, StringComparison.Ordinal))
            .ToList();

        // One match or none.
        return byItem.Count == 1 ? byItem[0].Slot : spoken;
    }

    // ------------------------------------------------------------- reading

    /// <summary>Whether this tick's events hold the engineering that finished the item (#446).</summary>
    private static bool Worked(ChecklistItem item, IReadOnlyCollection<JournalEvent> events, CommanderGameState state)
    {
        switch (item.Intent?.Kind)
        {
            case ChecklistIntentKind.Blueprint or ChecklistIntentKind.Experimental:
                return ChecklistEvaluator.IsActive(item.Scope, state.Ship)
                    && events.Any(journalEvent =>
                        journalEvent.Kind == "EngineerCraft"
                        && string.Equals(
                            journalEvent.String("Slot"), item.Intent.Subject, StringComparison.OrdinalIgnoreCase));

            case ChecklistIntentKind.Grade:
                return events.Any(journalEvent => (item.Scope.Group, journalEvent.Kind) switch
                {
                    (ChecklistGroup.Suit, "UpgradeSuit") => Same(journalEvent.Long("SuitID")),
                    (ChecklistGroup.Weapon, "UpgradeWeapon") => Same(journalEvent.Long("SuitModuleID")),
                    _ => false,
                });

            default:
                return false;
        }

        bool Same(long? id) => id?.ToString(CultureInfo.InvariantCulture) == item.Scope.Key;
    }

    /// <summary>News waiting to be spoken.</summary>
    private readonly Queue<ChecklistNews> _news = new();

    /// <summary>The document the material lines were last brought up to date against.</summary>
    private ChecklistDocument? _materialsReconciled;

    /// <summary>Takes what is waiting to be said.</summary>
    public IReadOnlyList<ChecklistNews> Drain()
    {
        lock (_news)
        {
            if (_news.Count == 0)
            {
                return [];
            }

            var taken = _news.ToArray();
            _news.Clear();
            return taken;
        }
    }

    /// <summary>Re-reads both files and brings every derived item's verdict up to date.</summary>
    /// <param name="announce">
    /// False on the priming tick, which replays the whole journal backlog.
    /// </param>
    /// <param name="events">
    /// This tick's journal events. An item is said to be done only when one of them did the work.
    /// </param>
    public IReadOnlyList<ChecklistNews> Poll(bool announce = true, IReadOnlyCollection<JournalEvent>? events = null)
    {
        // A document that arrived from outside is silent too, reported 2026-08-23 as a stream of "X is
        // done" for work finished while d47 was not running.
        var arrived = list.Poll();

        proposals.Poll();

        announce &= !arrived;

        var state = State;

        if (state is null)
        {
            return [];
        }

        Adopt(state);
        DropMissionLines(state);

        var document = list.For(state.Identity.FrontierId, state.Identity.Name);
        var news = new List<ChecklistNews>();
        var moved = new List<ChecklistItem>();
        var removed = new List<ChecklistItem>();

        foreach (var item in document.Items)
        {
            if (Watched(item, events, state) is { } outcome)
            {
                moved.Add(item with
                {
                    State = outcome.Done ? ChecklistState.Done : item.State,
                    Watch = outcome.Watch,
                });

                if (outcome.Done)
                {
                    news.Add(new ChecklistNews(
                        $"checklist.done.{item.Id}",
                        $"Ticked \"{item.Text}\": {outcome.Happened}."));
                }

                continue;
            }

            if (ChecklistEvaluator.Evaluate(item, state) is not { } verdict)
            {
                continue;
            }

            var noted = item.Noted || verdict.State == ChecklistState.Unverified;

            if (verdict.State == item.State && noted == item.Noted)
            {
                continue;
            }

            // A derived item that has just finished is removed outright rather than kept ticked — the
            // Commander's own lines are never touched, because they are never Derived (#255).
            if (RemoveFulfilled && item.Kind == ChecklistItemKind.Derived && verdict.State == ChecklistState.Done)
            {
                removed.Add(item);
            }
            else
            {
                moved.Add(item with { State = verdict.State, Noted = noted });
            }

            if (verdict.State == item.State)
            {
                continue;
            }

            // An unknown is said once and a contradiction every time — but a contradiction is only ever
            // *raised* once here, because the state it disagrees with has just been written down.
            var said = ChecklistWording.Aloud(item, state);

            if (item.IsComplete)
            {
                news.Add(new ChecklistNews(
                    $"checklist.undone.{item.Id}",
                    $"\"{said}\" is no longer done. {verdict.Says}"));
            }
            else if (verdict.State == ChecklistState.Done && Worked(item, events ?? [], state))
            {
                // One way of saying it, and the shorter one — asked for 2026-08-23 against "Grade 5
                // Reinforced Shields on 5C Bi-Weave Shield Generator on Tulimiekka (smallcombat01_nx)" is
                // done. 5C Bi-Weave Shield Generator is at grade 5 and finished.
                var aboard = ChecklistEvaluator.IsActive(item.Scope, state.Ship);

                news.Add(new ChecklistNews(
                    $"checklist.done.{item.Id}",
                    aboard && verdict.Reason is { Length: > 0 }
                        ? verdict.Says
                        : $"\"{said}\" is done. {verdict.Says}"));
            }
        }

        // Read again on a tick with events or after the document changed, because netting every plan is not a
        // per-tick cost. A material line ticking says nothing here: ChecklistCallout says the material is covered.
        var added = new List<ChecklistItem>();

        if (PlanMaterials.Applies(document)
            && (events is { Count: > 0 } || !ReferenceEquals(document, _materialsReconciled)))
        {
            _materialsReconciled = document;

            var (rewritten, gone, missing) = PlanMaterials.Reconcile(
                MaterialNeeds(document, state, fresh: true), document, state, RemoveFulfilled);

            moved.AddRange(rewritten);
            removed.AddRange(gone);
            added.AddRange(missing);
        }

        if (announce && news.Count > 0)
        {
            lock (_news)
            {
                foreach (var item in news)
                {
                    _news.Enqueue(item);
                }
            }
        }

        if (moved.Count == 0 && removed.Count == 0 && added.Count == 0)
        {
            return news;
        }

        list.Apply(
            state.Identity.FrontierId,
            state.Identity.Name,
            current =>
            {
                var updated = current;

                foreach (var item in moved)
                {
                    if (updated.Find(item.Id) is not { } held)
                    {
                        continue;
                    }

                    if (item.Watch is null)
                    {
                        updated = updated.WithState(item);
                    }
                    else if (held.Watch == document.Find(item.Id)?.Watch)
                    {
                        // A watch only ticks, and writes only its own count, over whatever the Commander did
                        // to the line since this tick read it.
                        updated = updated.WithState(held with
                        {
                            State = item.IsComplete ? ChecklistState.Done : held.State,
                            Watch = item.Watch,
                        });
                    }
                }

                foreach (var item in removed)
                {
                    // Forget rather than Delete: Delete refuses a Derived item.
                    updated = updated.Forget(item.Scope, candidate => candidate.Id.Same(item.Id)).Document;
                }

                foreach (var item in added)
                {
                    // Only onto a list that is still there and has room.
                    if (updated.In(item.Scope).Count is > 0 and < ChecklistLimits.MaxLiveItemsPerScope)
                    {
                        updated = updated.Adopt(item);
                    }
                }

                return new ChecklistChange(updated, Changed: true, "Recomputed.");
            });

        if (removed.Count > 0)
        {
            ResetEngineerFilterIfEmptied();
        }

        return news;
    }

    /// <summary>What this tick's events did to an open watched line, or null when they did nothing.</summary>
    private static ChecklistWatchOutcome? Watched(
        ChecklistItem item,
        IReadOnlyCollection<JournalEvent>? events,
        CommanderGameState state) =>
        item is { Kind: ChecklistItemKind.Authored, State: ChecklistState.Open, Watch: { } watch }
            ? watch.Kind switch
            {
                ChecklistWatchKind.Have => ChecklistWatching.Holding(watch, state.Materials),
                ChecklistWatchKind.Unlock => (events is { Count: > 0 } ? ChecklistWatching.Count(watch, events, state.Location) : null)
                                             ?? ChecklistWatching.Unlocked(watch, state.TechBroker),
                ChecklistWatchKind.PrimaryPort => ChecklistWatching.PortFinished(watch, state.Colonisation),
                _ => events is { Count: > 0 } ? ChecklistWatching.Count(watch, events, state.Location) : null,
            }
            : null;

    /// <summary>Removes any mission lines the store holds; missions are no longer checklist lines.</summary>
    private void DropMissionLines(CommanderGameState state)
    {
        var document = list.For(state.Identity.FrontierId, state.Identity.Name);

        if (!document.Items.Any(item => item.Source == ChecklistSource.Mission))
        {
            return;
        }

        var change = list.Apply(
            state.Identity.FrontierId,
            state.Identity.Name,
            current => new ChecklistChange(
                current with { Items = [.. current.Items.Where(item => item.Source != ChecklistSource.Mission)] },
                Changed: true,
                "Mission lines removed."));

        if (Selected is { } selected && change.Document.Find(selected) is null)
        {
            Select(null);
        }
    }

    /// <summary>Hands anything written before a Commander was known to the first one who appears.</summary>
    private void Adopt(CommanderGameState state)
    {
        if (state.Identity.FrontierId.Length == 0
            || list.Documents.FirstOrDefault(document => document.CommanderFid.Length == 0)
                is not { Items.Count: > 0 } unowned)
        {
            return;
        }

        var mine = list.For(state.Identity.FrontierId, state.Identity.Name);

        foreach (var item in unowned.Items)
        {
            mine = mine.Adopt(item);
        }

        list.Save(
        [
            .. list.Documents.Where(document =>
                document.CommanderFid.Length > 0
                && !string.Equals(document.CommanderFid, mine.CommanderFid, StringComparison.Ordinal)),
            mine with { CommanderName = state.Identity.Name },
        ]);
    }

    /// <summary>The checklist as words.</summary>
    public string Report(
        string? group = null,
        string? key = null,
        string? state = null,
        string? kind = null,
        bool hereOnly = false)
    {
        var document = Document;

        // In the Commander's order rather than the file's: the scope headings below follow first
        // appearance, so the lines within one arrive actionable-first without this method holding an
        // opinion of its own.
        var live = ChecklistOrdering.Arrange(document, State).ToList();

        // **Only what the engineer in this system could roll** (asked for 2026-08-20). "I am in Laksak, what
        // can I retire here?" used to answer with the whole list, because no filter knew where the Commander
        // was — see EngineersHere for the join that was never made.
        if (hereOnly)
        {
            var reachable = EngineersHere.For(live, State)
                .SelectMany(engineer => engineer.Ready)
                .Select(item => item.Id)
                .ToHashSet();

            live = [.. live.Where(item => reachable.Contains(item.Id))];
        }

        if (group is { Length: > 0 })
        {
            var scope = ScopeFor(group, key);
            live = [.. live.Where(item => item.Scope.Same(scope))];
        }

        if (kind is { Length: > 0 } wantedKind)
        {
            live = [.. live.Where(item => item.Kind.ToString().Equals(wantedKind, StringComparison.OrdinalIgnoreCase)
                                          || item.Source.ToString().Equals(wantedKind, StringComparison.OrdinalIgnoreCase))];
        }

        var open = live.Where(item => !item.IsComplete).ToList();
        var done = live.Where(item => item.IsComplete).ToList();

        if (state is { Length: > 0 } wantedState)
        {
            var onlyOpen = wantedState.Equals("open", StringComparison.OrdinalIgnoreCase);
            var onlyDone = wantedState.Equals("complete", StringComparison.OrdinalIgnoreCase)
                           || wantedState.Equals("done", StringComparison.OrdinalIgnoreCase);

            if (onlyOpen)
            {
                done = [];
            }
            else if (onlyDone)
            {
                open = [];
            }
        }

        var report = new StringBuilder();

        if (open.Count == 0 && done.Count == 0)
        {
            report.AppendLine(live.Count == 0 && document.Items.Count == 0
                ? "Your checklist is empty."
                : "Nothing on your checklist matches that.");
        }

        foreach (var scope in open.Select(item => item.Scope).Distinct())
        {
            report.AppendLine($"{Heading(scope)}:");

            foreach (var item in open.Where(item => item.Scope.Same(scope)))
            {
                report.AppendLine("  " + Line(item));
            }
        }

        if (done.Count > 0)
        {
            report.AppendLine();
            report.AppendLine($"Done ({done.Count}):");

            foreach (var item in done)
            {
                report.AppendLine("  " + Line(item, naming: true));
            }
        }

        foreach (var problem in list.Problems)
        {
            report.AppendLine($"Refused: {problem.Where} — {problem.Reason}");
        }

        var pending = proposals.PendingFor(Fid);

        if (pending.Count > 0)
        {
            report.AppendLine();
            report.AppendLine($"Waiting for you ({pending.Count}):");

            foreach (var proposal in pending)
            {
                report.AppendLine($"  [{proposal.Id}] {proposal.Summary}");
            }
        }

        return report.ToString().TrimEnd();
    }

    /// <summary>
    /// What every live plan still costs, netted across all of them at once (Phase 17, "An engineering
    /// plan writes the checklist"; and the batching half of Phase 14's "Go and get it", which was
    /// deferred here because it needs a plan to exist).
    /// </summary>
    private static PlanCosting Merge(PlanCosting ship, PlanCosting foot) => new()
    {
        Ingredients = [.. ship.Ingredients.Concat(foot.Ingredients)
            .OrderBy(ingredient => ingredient.Material.Name, StringComparer.Ordinal)],
        Blocks = [.. ship.Blocks.Concat(foot.Blocks)],
        Uncovered = [.. ship.Uncovered.Concat(foot.Uncovered)],
        Assumed = [.. ship.Assumed.Concat(foot.Assumed)],
    };

    /// <summary>
    /// What the live plans still need. Null scope nets every live item, on foot included; a ship scope
    /// takes only that ship's items and counts cargo trips against its hold. Every outstanding construction
    /// delivery is in both.
    /// </summary>
    public PlanShortfall Shortfall(ChecklistScope? scope = null)
    {
        var live = Document.Items.Where(item => !item.IsComplete).ToList();

        if (scope is not null)
        {
            live = [.. live.Where(item => item.Scope.Same(scope))];
        }

        return Shortfall(scope, live);
    }

    /// <summary>
    /// What a ship's planned items still need, costed as given rather than read from the checklist.
    /// <see cref="PlanShortfall.PlanCount"/> counts the slots the items name.
    /// </summary>
    public PlanShortfall Shortfall(ChecklistScope scope, IReadOnlyList<ChecklistItem> planned)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(planned);

        var slots = planned
            .Where(item => item.Intent?.Kind is ChecklistIntentKind.Blueprint or ChecklistIntentKind.Experimental)
            .Select(item => item.Intent!.Subject)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Count();

        return Shortfall(scope, [.. planned]) with { PlanCount = slots };
    }

    private PlanShortfall Shortfall(ChecklistScope? scope, List<ChecklistItem> live)
    {
        var state = State;
        var ship = scope is { Group: ChecklistGroup.Ship or ChecklistGroup.Build };

        var costing = ship
            ? EngineeringPlan.Cost(live, state)
            : Merge(EngineeringPlan.Cost(live, state), OnFootPlan.Cost(live, state));

        var rows = costing.Shortfall
            .Select(ingredient => new ShortfallRow(
                ingredient.Material.Name,
                ingredient.Material.Ledger,
                ingredient.Material.Grade,
                ingredient.Held,
                ingredient.Needed))
            .ToList();

        var trips = costing.OverCapacity
            .Select(over => ShortfallTrip.Storage(over.Material.Name, over.Needed, over.Capacity!.Value))
            .ToList();

        var owed = state is null ? [] : ColonisationPlan.Outstanding(state.Colonisation, null);

        rows.AddRange(owed.Select(pair => new ShortfallRow(
            pair.Resource.Name,
            Knowledge.MaterialLedger.Cargo,
            null,
            pair.Resource.Provided,
            pair.Resource.Required,
            pair.Site.Where)));

        if (ship && Hold(scope!, state) is { } hold and > 0)
        {
            trips.AddRange(owed
                .Where(pair => pair.Resource.Remaining > hold)
                .Select(pair => ShortfallTrip.Cargo(pair.Resource.Name, pair.Site.Where, pair.Resource.Remaining, hold)));
        }

        // Grouped by the sourcing string the materials table already carries.
        var oneTrip = costing.Shortfall
            .SelectMany(ingredient => ingredient.Material.Origins.Select(origin => (origin, ingredient)))
            .GroupBy(pair => pair.origin, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1)
            .OrderByDescending(group => group.Count())
            .Take(3)
            .Select(group => new OneTripSite(
                group.Key,
                OneTripSite.KindOf(group.Key),
                [.. group.Select(pair => pair.ingredient.Material.Name)]))
            .ToList();

        // On foot the building code is what turns "Planetary Settlement" into a place to walk to.
        oneTrip.AddRange(costing.Shortfall
            .Where(ingredient => ingredient.Material.Ledger == Knowledge.MaterialLedger.ShipLocker)
            .SelectMany(ingredient => ingredient.Material.Buildings.Select(building => (building, ingredient)))
            .GroupBy(pair => pair.building, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1)
            .OrderByDescending(group => group.Count())
            .Take(3)
            .Select(group => new OneTripSite(
                group.Key,
                OneTripSite.KindOf(group.Key),
                [.. group.Select(pair => pair.ingredient.Material.Name)],
                OnFoot: true)));

        return new PlanShortfall
        {
            Rows = rows,
            Trips = trips,
            Blocks = costing.Blocks,
            OneTrip = oneTrip,
            PlanCount = live.Count(item => item.Intent?.Kind is ChecklistIntentKind.Blueprint
                or ChecklistIntentKind.Experimental
                || (!ship && item.Intent?.Kind is ChecklistIntentKind.Grade or ChecklistIntentKind.Modification)),
            DeliveryCount = owed.Count,
            Uncovered = costing.Uncovered,
            Assumed = costing.Assumed,
        };
    }

    private static int? Hold(ChecklistScope scope, CommanderGameState? state)
    {
        if (state is null)
        {
            return null;
        }

        if (ChecklistEvaluator.IsActive(scope, state.Ship))
        {
            return state.Ship.CargoCapacity;
        }

        return int.TryParse(scope.Key, NumberStyles.Integer, CultureInfo.InvariantCulture, out var shipId)
            ? state.Loadouts.For(shipId)?.Loadout.CargoCapacity
            : null;
    }

    /// <summary>Every live plan's shortfall, as <c>get_plan_shortfall</c> says it.</summary>
    public string ShortfallReport()
    {
        var shortfall = Shortfall();
        var report = new StringBuilder();

        foreach (var trip in shortfall.Trips)
        {
            report.AppendLine(trip.Sentence);
        }

        foreach (var block in shortfall.Blocks)
        {
            report.AppendLine(block.Sentence);
        }

        foreach (var guess in shortfall.Assumed)
        {
            report.AppendLine(guess);
        }

        foreach (var ledger in shortfall.Rows.Where(row => row.Site is null).GroupBy(row => row.Ledger))
        {
            report.AppendLine();
            report.AppendLine($"{Ledger(ledger.Key)}:");

            foreach (var row in ledger)
            {
                report.AppendLine($"  {row.Name}: {row.Short} short ({row.Held} of {row.Needed}).");
            }
        }

        Sites("Worth batching — one trip covers several:", shortfall.OneTrip.Where(site => !site.OnFoot));
        Sites("On foot, by building:", shortfall.OneTrip.Where(site => site.OnFoot));

        var deliveries = shortfall.Rows.Where(row => row.Site is not null).ToList();

        if (deliveries.Count > 0)
        {
            report.AppendLine();
            report.AppendLine("Still to haul, as of your last visit to each site:");

            foreach (var row in deliveries.Take(12))
            {
                report.AppendLine($"  {row.Name}: {row.Short} of {row.Needed} to {row.Site}.");
            }
        }

        // Kept and marked, never refused.
        foreach (var unknown in shortfall.Uncovered)
        {
            report.AppendLine();
            report.AppendLine(unknown);
        }

        return report.Length == 0
            ? "Nothing on your plans is outstanding that I can price."
            : report.ToString().TrimEnd();

        void Sites(string heading, IEnumerable<OneTripSite> sites)
        {
            var listed = sites.ToList();

            if (listed.Count == 0)
            {
                return;
            }

            report.AppendLine();
            report.AppendLine(heading);

            foreach (var site in listed)
            {
                report.AppendLine($"  {site.Origin}: {string.Join(", ", site.Materials)}");
            }
        }
    }

    private static string Ledger(Knowledge.MaterialLedger ledger) => ledger switch
    {
        Knowledge.MaterialLedger.Material => "Materials",
        Knowledge.MaterialLedger.Cargo => "Cargo, in tonnes",
        Knowledge.MaterialLedger.RareCargo => "Rare cargo, in tonnes",
        Knowledge.MaterialLedger.ShipLocker => "Ship locker",
        _ => "Not in any ledger I recognise",
    };

    /// <summary>The same filters, each under the question it answers (asked for 2026-08-20).</summary>
    public const string HereKey = "here";

    /// <summary>
    /// Whether an engineer in this system does this work at all — which is not the same question as
    /// whether the Commander could have it rolled today, and is the one the row is for (#205, ruled
    /// 2026-09-01).
    /// </summary>
    public bool OfferedHere(ChecklistItem item) =>
        Here().Any(engineer =>
            engineer.Ready.Any(ready => ready.Id.Same(item.Id))
            || engineer.OutOfRank.Any(waiting => waiting.Id.Same(item.Id)))
        || (IncludePartialGrades && PartlyHere(item) is not null);

    /// <summary>
    /// How far an engineer here can take this line, where one can take it part of the way — "Lei Cheung
    /// takes this to 3 of 5".
    /// </summary>
    public string? PartlyHere(ChecklistItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        foreach (var engineer in Here())
        {
            if (engineer.Partial.FirstOrDefault(partial => partial.Item.Id.Same(item.Id)) is { } found)
            {
                return found.Describe(engineer.Engineer.Name);
            }
        }

        return null;
    }

    /// <summary>
    /// Why a line this engineer does cannot be rolled today — the grade it asks for against the
    /// Commander's standing with them (#205).
    /// </summary>
    public string? RankHere(ChecklistItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (item.Intent?.Grade is not { } wanted)
        {
            return null;
        }

        foreach (var engineer in Here())
        {
            if (!engineer.OutOfRank.Any(waiting => waiting.Id.Same(item.Id)))
            {
                continue;
            }

            var grade = wanted.ToString(CultureInfo.InvariantCulture);

            return engineer.Rank is { } rank
                ? $"{engineer.Engineer.Name} rolls this at grade {grade}, and you are "
                  + $"grade {rank.ToString(CultureInfo.InvariantCulture)} with them"
                : $"{engineer.Engineer.Name} rolls this at grade {grade}, and your grade with "
                  + "them is not in your journal yet";
        }

        return null;
    }

    /// <summary>Whether any engineer here has work of this kind, so a control can be offered.</summary>
    public bool HasPartialWorkHere() => Here().Any(engineer => engineer.Partial.Count > 0);

    private IReadOnlyList<EngineerAtHand> Here() =>
        EngineersHere.For(Document.Items, State);

    /// <summary>The key for the pinned-blueprint axis (#113).</summary>
    public const string PinnedKey = "pinned";

    /// <summary>
    /// Whether a pinned blueprint can take this line all the way — the engineer offers it and the
    /// Commander's rank with them already covers the grade it asks for. Nothing that would still need a
    /// trip to the workshop (#113).
    /// </summary>
    public bool OfferedPinned(ChecklistItem item) =>
        Pinned().Any(engineer => engineer.Ready.Any(ready => ready.Id.Same(item.Id)));

    private IReadOnlyList<EngineerAtHand> Pinned() =>
        EngineersPinned.For(Document.Items, State, PinnedEngineers);

    /// <summary>The engineers a blueprint is pinned with, named and alphabetical.</summary>
    private IReadOnlyList<Engineer> PinnedNamed() =>
        [.. PinnedEngineers
            .Select(EngineerDirectory.ById)
            .OfType<Engineer>()
            .OrderBy(engineer => engineer.Name, StringComparer.Ordinal)];

    /// <summary>What a filter key names, before the engineer's id (#265).</summary>
    private const string EngineerFilterPrefix = "engineer:";

    /// <summary>The filter key for one engineer's unlock prerequisites, keyed on their id rather than
    /// their name so a table rename does not orphan a filter the Commander has chosen (#265).</summary>
    public static string EngineerFilterKey(int engineerId) =>
        EngineerFilterPrefix + engineerId.ToString(CultureInfo.InvariantCulture);

    /// <summary>The engineer a filter key names, or null where the key names something else.</summary>
    public static int? EngineerIdFor(string key) =>
        key.StartsWith(EngineerFilterPrefix, StringComparison.Ordinal)
        && int.TryParse(
            key.AsSpan(EngineerFilterPrefix.Length), NumberStyles.Integer, CultureInfo.InvariantCulture, out var id)
            ? id
            : null;

    /// <summary>
    /// Whether a line belongs to one engineer's unlock — their own invitation or tribute, or a referral
    /// line for one of the engineers who recommends them (#265).
    /// </summary>
    public bool OfferedEngineer(ChecklistItem item, int engineerId)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (item.Source != ChecklistSource.EngineerPrerequisite
            || item.Intent is not { } intent
            || EngineerDirectory.ById(engineerId) is not { } engineer)
        {
            return false;
        }

        return intent.Kind switch
        {
            ChecklistIntentKind.EngineerPrerequisite =>
                string.Equals(intent.Subject, engineer.Name, StringComparison.OrdinalIgnoreCase),
            ChecklistIntentKind.EngineerAccess =>
                engineer.ReferredBy.Any(name => string.Equals(name, intent.Subject, StringComparison.OrdinalIgnoreCase)),
            _ => false,
        };
    }

    /// <summary>
    /// Falls back to <see cref="Everything"/> once the engineer the list was focused on has nothing left
    /// on it — the only way a Derived prerequisite line leaves the list, since nobody ticks one by hand
    /// (#265).
    /// </summary>
    private void ResetEngineerFilterIfEmptied()
    {
        if (EngineerIdFor(Filter) is not { } engineerId
            || Document.Items.Any(item => OfferedEngineer(item, engineerId)))
        {
            return;
        }

        Choose(Everything);
    }

    public IReadOnlyList<ChecklistFilter> FilterAxes()
    {
        var live = Document.Items;

        IEnumerable<ChecklistFilter> Axis<T>(
            string heading, IEnumerable<T> values, Func<T, string> key, Func<T, string> word) =>
            values.Select(value => new ChecklistFilter(key(value), word(value), heading))
                .DistinctBy(filter => filter.Key, StringComparer.OrdinalIgnoreCase)
                .OrderBy(filter => filter.Word, StringComparer.OrdinalIgnoreCase);

        return
        [
            .. Axis(
                "Can d47 tell when it is done?",
                live.Select(item => item.Kind),
                kind => kind.ToString().ToLowerInvariant(),
                Word),

            .. Axis(
                "What wrote it",
                live.Where(item => item.Source != ChecklistSource.Commander).Select(item => item.Source),
                source => source.ToString().ToLowerInvariant(),
                Word),

            // **No Ship row** (the Commander's ruling, 2026-08-20).
            .. Axis(
                "What it belongs to",
                live.Select(item => item.Scope.Group).Where(group => group != ChecklistGroup.Ship),
                ChecklistScope.Word,
                Capitalised),

            .. Axis(
                "Where it stands",
                live.Select(item => item.IsComplete),
                done => done ? "complete" : "open",
                Word),

            // **What the engineer in this system can do** (change-requests.md 32), and offered only where
            // there is one.
            .. EngineersHere.For(live, State) is { Count: > 0 } workshops
                ? [new ChecklistFilter(
                    HereKey,
                    workshops.Count == 1
                        ? $"What {workshops[0].Engineer.Name} can do here"
                        : "What the engineers here can do",
                    "Where you are")]
                : Array.Empty<ChecklistFilter>(),

            // **What a pinned blueprint can finish, wherever the Commander is** (#113) — offered whenever
            // anything is pinned, so leaving the system an engineer works in does not take the row away, the
            // way it would for HereKey above.
            .. PinnedEngineers.Count > 0
                ? [new ChecklistFilter(
                    PinnedKey,
                    PinnedNamed() is [{ } only]
                        ? $"What {only.Name} can finish, wherever you are"
                        : "What a pinned blueprint can finish, wherever you are",
                    "What you can finish anywhere")]
                : Array.Empty<ChecklistFilter>(),

            // **One engineer's own unlock**, one row per engineer with at least one prerequisite line on
            // the list — offered only where AddPrerequisites has actually put something there (#265).
            .. EngineerDirectory.All
                .Where(engineer => live.Any(item => OfferedEngineer(item, engineer.Id)))
                .OrderBy(engineer => engineer.Name, StringComparer.Ordinal)
                .Select(engineer => new ChecklistFilter(
                    EngineerFilterKey(engineer.Id), engineer.Name, "Unlocking an engineer")),
        ];
    }

    /// <summary>The word for a Kind, Source or Done filter key, whether or not any line has it; null for any other key.</summary>
    public static string? FilterWord(string key)
    {
        if (Enum.TryParse<ChecklistItemKind>(key, true, out var kind) && Enum.IsDefined(kind))
        {
            return Word(kind);
        }

        if (Enum.TryParse<ChecklistSource>(key, true, out var source) && Enum.IsDefined(source))
        {
            return Word(source);
        }

        return key.ToLowerInvariant() switch
        {
            "complete" => Word(true),
            "open" => Word(false),
            _ => null,
        };
    }

    private static string Word(ChecklistItemKind kind) =>
        kind == ChecklistItemKind.Derived ? "Derived — d47 watches for it" : "Written down — you say when";

    private static string Word(bool done) => done ? "Finished" : "Still open";

    /// <summary>A scope's own word, with its first letter up. "ship" becomes "Ship".</summary>
    private static string Capitalised(ChecklistGroup group)
    {
        var said = ChecklistScope.Word(group);

        return said is { Length: > 0 } ? char.ToUpperInvariant(said[0]) + said[1..] : said;
    }

    /// <summary>What wrote an item, in words rather than in the enum's spelling.</summary>
    private static string Word(ChecklistSource source) => Named(source);

    private static string Named(ChecklistSource source) => source switch
    {
        ChecklistSource.EngineeringPlan => "A ship's build",
        ChecklistSource.ColonisationPlan => "A construction site",
        ChecklistSource.OnFootPlan => "A suit or weapon build",
        ChecklistSource.EngineerPrerequisite => "An engineer's prerequisites",
        ChecklistSource.Mission => "A mission",
        _ => "You",
    };

    /// <summary>The heading over one scope's open items.</summary>
    private string Heading(ChecklistScope scope) => scope.Group switch
    {
        ChecklistGroup.Ship => ChecklistWording.Where(scope, null, State),
        ChecklistGroup.Build => Document.Items.FirstOrDefault(item => item.Scope.Same(scope)) is { } line
            ? ChecklistWording.Where(line, State)
            : ChecklistWording.Where(scope, null, State),
        ChecklistGroup.System => scope.Key ?? "A system",
        _ => "Everything else",
    };

    /// <summary>One line, carrying its own verdict.</summary>
    /// <param name="naming">Whether the line has to name its own ship.</param>
    private string Line(ChecklistItem item, bool naming = false)
    {
        var box = item.IsComplete ? "[x]" : "[ ]";
        var text = $"{box} {(naming ? ChecklistWording.Line(item, State) : Said(item))}";

        if (item.Kind == ChecklistItemKind.Authored)
        {
            return item.Watch is { } watch ? $"{text} — {ChecklistWatching.Describe(watch, !item.IsComplete)}" : text;
        }

        var verdict = Verdict(item);

        return verdict is { } known
            ? $"{text} — {known.Says}"
            : $"{text} — {Stale(item)}";
    }

    private static string Stale(ChecklistItem item) => item.State switch
    {
        ChecklistState.Done => "done, as of the last time I could see it.",
        _ when item.Scope.Group == ChecklistGroup.Build => "you have not bought this ship yet.",
        _ => "I cannot see this right now — you are not in that ship, or have not visited that site.",
    };

    // ---------------------------------------------- the Commander's own hand

    /// <summary>Adds the Commander's own line.</summary>
    /// <param name="goal">The arc that asked for the line, where one did (Phase 34).</param>
    public ChecklistChange AddNote(ChecklistScope scope, string text, string? goal = null, ChecklistWatch? watch = null) =>
        // The new line becomes the selected one (reported 2026-08-21).
        Selecting(Adding(document => document.AddNote(scope, text, goal, watch)));

    /// <summary>Applies <paramref name="change"/> to the list and raises <see cref="LineAdded"/> for each line it put there.</summary>
    private ChecklistChange Adding(Func<ChecklistDocument, ChecklistChange> change)
    {
        IReadOnlyList<ChecklistScope> added = [];

        var made = list.Apply(Fid, Name, document =>
        {
            var result = change(document);
            var before = document.Items.Select(item => item.Id).ToHashSet();

            added = [.. result.Document.Items.Where(item => !before.Contains(item.Id)).Select(item => item.Scope)];
            return result;
        });

        if (made.Changed)
        {
            foreach (var scope in added)
            {
                LineAdded?.Invoke(scope);
            }
        }

        return made;
    }

    /// <summary>Adds a line the Commander typed into an Add box, and raises <see cref="Typed"/> when it lands.</summary>
    public ChecklistChange AddTyped(ChecklistScope scope, string text)
    {
        var change = AddNote(scope, text);

        if (change.Changed && change.Subject is { } id && change.Document.Find(id) is { } added)
        {
            Typed?.Invoke(change.Document.CommanderFid, added);
        }

        return change;
    }

    public ChecklistChange Complete(ChecklistItemId id) =>
        list.Apply(Fid, Name, document => document.Complete(id));

    /// <summary>Un-ticks a line; a watched one starts counting again from now.</summary>
    public ChecklistChange Uncomplete(ChecklistItemId id) =>
        list.Apply(Fid, Name, document => document.Uncomplete(id, Now));

    /// <summary>
    /// Removes the derived lines about one ship that <paramref name="which"/> selects, and any waiting plan
    /// that would put one back, without saying anything.
    /// </summary>
    public void ForgetShip(int shipId, Func<ChecklistItem, bool> which)
    {
        var scope = ChecklistScope.Ship(shipId);

        bool Doomed(ChecklistItem item) =>
            item.Kind == ChecklistItemKind.Derived && item.Scope.Same(scope) && which(item);

        var waiting = proposals.PendingFor(Fid)
            .Where(proposal => proposal.Scope.Same(scope) && proposal.Items.Any(Doomed))
            .ToList();

        if (waiting.Count > 0)
        {
            proposals.Write([.. proposals.Pending.Except(waiting)]);
        }

        // Checked before writing, because this is asked on every tick.
        if (!Document.Items.Any(Doomed))
        {
            return;
        }

        var change = list.Apply(Fid, Name, document => document.Forget(scope, which));

        if (change.Changed && Selected is { } held && change.Document.Find(held) is null)
        {
            Select(null);
        }
    }

    /// <summary>
    /// Removes a planned ship's whole list, and any waiting plan for it, without saying anything.
    /// </summary>
    public void ForgetBuild(string buildId)
    {
        var scope = ChecklistScope.Build(buildId);

        var waiting = proposals.PendingFor(Fid).Where(proposal => proposal.Scope.Same(scope)).ToList();

        if (waiting.Count > 0)
        {
            proposals.Write([.. proposals.Pending.Except(waiting)]);
        }

        if (!Document.Items.Any(item => item.Scope.Same(scope)))
        {
            return;
        }

        var change = list.Apply(Fid, Name, document => document.RemoveList(scope));

        if (change.Changed && Selected is { } held && change.Document.Find(held) is null)
        {
            Select(null);
        }
    }

    /// <summary>Moves a planned ship's list, and any plan waiting for it, onto the ship bought for it, ticking "Buy a Python".</summary>
    /// <param name="announce">False on the priming tick and while off duty, as for <see cref="Poll"/>.</param>
    public void Bought(string buildId, int shipId, string hull, bool announce = true)
    {
        var from = ChecklistScope.Build(buildId);
        var to = ChecklistScope.Ship(shipId);

        ChecklistItem Moved(ChecklistItem item) => item with { Scope = to, Hull = hull, BuildName = null };

        var waiting = proposals.PendingFor(Fid).Where(proposal => proposal.Scope.Same(from)).ToList();

        if (waiting.Count > 0)
        {
            proposals.Write(
            [
                .. proposals.Pending.Select(proposal => waiting.Contains(proposal)
                    ? proposal with { Scope = to, Items = [.. proposal.Items.Select(Moved)] }
                    : proposal),
            ]);
        }

        var ticked = Document.Items
            .Where(item => item.Scope.Same(from)
                           && item.Intent?.Kind == ChecklistIntentKind.Hull
                           && !item.IsComplete)
            .ToList();

        var removeFulfilled = RemoveFulfilled;
        var held = Selected is { } selected && selected.Scope.Same(from) ? Document.Find(selected) : null;

        var change = list.Apply(Fid, Name, document => document.MoveList(from, to, item =>
        {
            var moved = Moved(item);

            if (moved.Intent?.Kind != ChecklistIntentKind.Hull)
            {
                return moved;
            }

            return removeFulfilled && moved.Kind == ChecklistItemKind.Derived
                ? null
                : moved with { State = ChecklistState.Done };
        }));

        if (!change.Changed)
        {
            return;
        }

        if (announce && ticked.Count > 0)
        {
            lock (_news)
            {
                foreach (var item in ticked)
                {
                    _news.Enqueue(new ChecklistNews($"checklist.done.{Moved(item).Id}", $"Ticked \"{item.Text}\"."));
                }
            }
        }

        if (held is not null)
        {
            // The moved line, which is last in the list where a note took a fresh key.
            Select(change.Document.Items.LastOrDefault(item => item.Scope.Same(to)
                                                               && item.Kind == held.Kind
                                                               && item.Intent == held.Intent
                                                               && item.Text == held.Text)?.Id);
        }
    }

    /// <summary>
    /// Adds one item for every unmet prerequisite line of one engineer, in one write — a line already on
    /// the list is not added again, and pressing this with nothing outstanding adds nothing (#257).
    /// </summary>
    public ChecklistChange AddPrerequisites(Engineer engineer)
    {
        ArgumentNullException.ThrowIfNull(engineer);

        var wanted = EngineerAccess.UnmetPrerequisites(engineer, D47.Core.Engineers.UnlockEvidence.From(State));

        if (wanted.Count == 0)
        {
            return ChecklistChange.Refused(Document, $"Nothing is outstanding for {engineer.Name}.");
        }

        return Adding(document =>
        {
            var before = document.Items.Count;
            var updated = wanted.Aggregate(document, (current, item) => current.Adopt(item));
            var added = updated.Items.Count - before;

            return added == 0
                ? new ChecklistChange(updated, Changed: false, $"Already on your checklist for {engineer.Name}.")
                : new ChecklistChange(
                    updated,
                    Changed: true,
                    added == 1
                        ? $"Added 1 line for {engineer.Name} to your checklist."
                        : $"Added {added} lines for {engineer.Name} to your checklist.");
        });
    }

    public ChecklistChange Delete(ChecklistItemId id)
    {
        var change = list.Apply(Fid, Name, document => document.Delete(id));

        // The selected line has gone, so the selection goes with it rather than pointing at an id nothing
        // answers to.
        if (change.Changed && Selected is { } held && held.Same(id))
        {
            Select(null);
        }

        return change;
    }

    /// <summary>
    /// Removes every line of a ship's list, the Commander's own included, and any plan waiting for that ship.
    /// </summary>
    public ChecklistChange DeleteList(ChecklistList target)
    {
        ArgumentNullException.ThrowIfNull(target);

        var scope = target.Scope;

        var waiting = proposals.PendingFor(Fid).Where(proposal => proposal.Scope.Same(scope)).ToList();

        if (waiting.Count > 0)
        {
            proposals.Write([.. proposals.Pending.Except(waiting)]);
        }

        var change = list.Apply(Fid, Name, document => document.RemoveList(scope));

        if (!change.Changed)
        {
            return change;
        }

        if (Selected is { } held && change.Document.Find(held) is null)
        {
            Select(null);
        }

        return change;
    }

    /// <summary>Whether the whole checklist has any Done line, for a bulk-delete control to enable itself.</summary>
    public bool HasCompleted => Document.Items.Any(item => item.IsComplete);

    /// <summary>
    /// Removes every Done line from the whole checklist, ignoring the current filter and search
    /// (#259).
    /// </summary>
    public ChecklistChange DeleteCompleted() => DeleteCompleted(_ => true);

    /// <summary>Removes the Done lines of one list only.</summary>
    public ChecklistChange DeleteCompleted(ChecklistList target)
    {
        ArgumentNullException.ThrowIfNull(target);

        return DeleteCompleted(item => ChecklistLists.IdOf(item) == target.Id);
    }

    private ChecklistChange DeleteCompleted(Func<ChecklistItem, bool> within)
    {
        var change = list.Apply(Fid, Name, document => document.DeleteCompleted(within));

        if (!change.Changed)
        {
            return change;
        }

        if (Selected is { } held && change.Document.Find(held) is null)
        {
            Select(null);
        }

        // A waiting plan proposal carries a copy of every standing line, so it loses the same lines or a
        // later accept would put them back (Wanted() copies standing items straight from the document).
        var affected = proposals.Pending
            .Where(proposal => string.Equals(proposal.CommanderFid, Fid, StringComparison.Ordinal)
                                && proposal.Kind == ProposalKind.Plan
                                && proposal.Items.Any(item => item.IsComplete && within(item)))
            .Select(proposal => proposal.Id)
            .ToHashSet(StringComparer.Ordinal);

        if (affected.Count > 0)
        {
            proposals.Write(
            [
                .. proposals.Pending.Select(proposal =>
                    affected.Contains(proposal.Id)
                        ? proposal with { Items = [.. proposal.Items.Where(item => !(item.IsComplete && within(item)))] }
                        : proposal),
            ]);
        }

        return change;
    }

    /// <summary>Points the selection at whatever a change was about, where it did anything.</summary>
    private ChecklistChange Selecting(ChecklistChange change)
    {
        if (change is { Changed: true, Subject: { } subject })
        {
            Select(subject);
        }

        return change;
    }

    /// <summary>
    /// The same, said the way a Commander says it — up, down, to the top, to the bottom (reported
    /// 2026-08-21).
    /// </summary>
    public ChecklistChange Move(ChecklistItemId id, ChecklistMove move) =>
        Selecting(list.Apply(Fid, Name, document => document.Move(id, move)));

    /// <summary>
    /// The spoken form: a phrase naming an item — "move buy limpets to the top" — or nothing at all,
    /// which means the selected line.
    /// </summary>
    public ChecklistChange Move(string? phrase, ChecklistMove move)
    {
        var document = Document;

        if (phrase is { Length: > 0 } named)
        {
            return document.Match(named) is { } item
                ? Move(item.Id, move)
                : ChecklistChange.Refused(document, $"I could not tell which item \"{named}\" means.");
        }

        return Selected is { } selected
            ? Move(selected, move)
            : ChecklistChange.Refused(
                document,
                "No line is selected, so I do not know which one you mean. Name it — "
                + "\"move buy limpets to the top\" — or pick it on the Checklist tab first.");
    }

    /// <summary>The list in the order the Commander cares about: what can be done now, where they are
    /// standing.</summary>
    public IReadOnlyList<ChecklistItem> Arranged() => ChecklistOrdering.Arrange(Document, State);

    /// <summary>Every list that has lines, grouped and ordered as the Lists page reads them.</summary>
    public IReadOnlyList<ChecklistList> Lists() => ChecklistLists.Build(Arranged(), State);

    /// <summary>One list's lines in <see cref="Arranged"/> order.</summary>
    public IReadOnlyList<ChecklistItem> Lines(ChecklistList target)
    {
        ArgumentNullException.ThrowIfNull(target);

        return [.. Arranged().Where(item => ChecklistLists.IdOf(item) == target.Id)];
    }

    /// <summary>Whether a line can be added to the list; engineer unlock lines are derived.</summary>
    public bool CanAdd(ChecklistList target)
    {
        ArgumentNullException.ThrowIfNull(target);

        return !target.IsEngineerUnlocks;
    }

    /// <summary>Rewords a line the Commander wrote (remediation.md 10, item 13).</summary>
    public ChecklistChange Reword(ChecklistItemId id, string text) =>
        list.Apply(Fid, Name, document => document.Reword(id, text));

    /// <summary>Accepts everything waiting.</summary>
    public string Accept(string? id = null)
    {
        var taken = TakeOne(id);

        if (taken.Count == 0)
        {
            return "There is nothing waiting for you to accept.";
        }

        var said = new List<string>();

        foreach (var proposal in taken)
        {
            var report = Apply(proposal).Report;
            said.Add(report);
            ProposalSettled?.Invoke(proposal.Id, true, report);
        }

        return Once(said);
    }

    /// <summary>
    /// Several outcomes as one answer, with anything said twice said once (remediation.md 11, item 1).
    /// </summary>
    private static string Once(IEnumerable<string> said) =>
        string.Join(
            " ",
            said.Where(line => !string.IsNullOrWhiteSpace(line))
                .Distinct(StringComparer.Ordinal));

    /// <summary>
    /// The one line about a proposal the Commander has not answered, or null when there is none
    /// (remediation.md 10, item 10).
    /// </summary>
    public string? Standing()
    {
        var waiting = proposals.PendingFor(Fid);

        if (waiting.Count == 0)
        {
            return null;
        }

        var told = string.Equals(Queue(waiting), _standingSaidFor, StringComparison.Ordinal)
            ? _standingSaid
            : 0;

        if (told >= Quiet)
        {
            return null;
        }

        if (told > 0)
        {
            // The clause.
            return waiting.Count == 1
                ? "One proposal is still waiting on you. Say \"accept\" or \"decline\"."
                : $"{waiting.Count} proposals are still waiting on you. Say \"accept\" or \"decline\".";
        }

        return waiting.Count == 1
            ? $"Still waiting on you: {waiting[0].Summary.TrimEnd('.')}. "
              + "Say \"accept\" or \"decline\"."
            : $"Still waiting on you: {waiting.Count} proposals, including "
              + $"{waiting[0].Summary.TrimEnd('.')}. Say \"accept\" or \"decline\".";
    }

    /// <summary>
    /// How many turns in a row the same standing business is mentioned before it goes quiet, and which
    /// of those said it in full.
    /// </summary>
    private const int Quiet = 3;

    /// <summary>Which proposals were waiting, so a different set is a different question.</summary>
    private static string Queue(IEnumerable<ChecklistProposal> waiting) =>
        string.Join("\n", waiting.Select(proposal => proposal.Id));

    private string _standingSaidFor = string.Empty;

    private int _standingSaid;

    /// <summary>
    /// Told that <see cref="Standing"/>'s line was actually spoken, which is what advances the decay
    /// (#154).
    /// </summary>
    public void SaidStanding()
    {
        var queue = Queue(proposals.PendingFor(Fid));

        if (!string.Equals(queue, _standingSaidFor, StringComparison.Ordinal))
        {
            _standingSaidFor = queue;
            _standingSaid = 0;
        }

        _standingSaid++;
    }

    public string Decline(string? id = null)
    {
        var taken = TakeOne(id);

        if (taken.Count == 0)
        {
            return "There is nothing waiting for you to decline.";
        }

        var dropped = $"Dropped {taken.Count} proposal{(taken.Count == 1 ? string.Empty : "s")}.";

        foreach (var proposal in taken)
        {
            ProposalSettled?.Invoke(proposal.Id, false, dropped);
        }

        return dropped;
    }

    /// <summary>The named proposal, or every one waiting.</summary>
    private IReadOnlyList<ChecklistProposal> TakeOne(string? id)
    {
        if (id is not { Length: > 0 })
        {
            return proposals.Take(Fid);
        }

        return proposals.Take(Fid, id) is { } one ? [one] : [];
    }

    private ChecklistChange Apply(ChecklistProposal proposal)
    {
        var target = new ChecklistItemId(proposal.Scope, proposal.TargetKey ?? string.Empty);

        return proposal.Kind switch
        {
            ProposalKind.Plan => Adding(document => document.Revise(proposal.Scope, proposal.Source, proposal.Items)),
            ProposalKind.Complete => Complete(target),
            ProposalKind.Reopen => Uncomplete(target),
            ProposalKind.Remove => Delete(target),
            ProposalKind.Watch when proposal.Watch is { } watch =>
                list.Apply(Fid, Name, document => document.SetWatch(target, watch, Now)),
            ProposalKind.Watch => ChecklistChange.Refused(Document, "There was no watch to set."),
            _ => AddAll(proposal),
        };
    }

    /// <summary>
    /// Adds every line a proposal carried, one at a time so each gets its own minted key — and reports
    /// what each one did rather than only the last.
    /// </summary>
    private ChecklistChange AddAll(ChecklistProposal proposal)
    {
        if (proposal.Items.Count == 0)
        {
            return ChecklistChange.Refused(Document, "There was nothing to add.");
        }

        var said = new List<string>();
        var moved = false;

        foreach (var item in proposal.Items)
        {
            var change = AddNote(proposal.Scope, item.Text, item.Goal, item.Watch?.Rearmed(Now));
            moved |= change.Changed;
            said.Add(change.Report);
        }

        return new ChecklistChange(Document, moved, Once(said));
    }

    // ------------------------------------------------- what the model may do

    /// <summary>Records a proposal to add lines.</summary>
    /// <param name="goal">The arc that asked for these lines, where one did (Phase 34).</param>
    public string ProposeAdd(ChecklistScope scope, IReadOnlyList<string> lines, string? goal = null, ChecklistWatch? watch = null)
    {
        var wanted = lines
            .Select(line => line.Trim())
            .Where(line => line.Length is > 0 and <= ChecklistLimits.MaxTextLength)
            .Take(ChecklistLimits.MaxPendingProposals)
            .ToList();

        if (wanted.Count == 0)
        {
            return "There was nothing to propose.";
        }

        var costs = watch is { Kind: ChecklistWatchKind.Unlock }
            ? CostLines(scope, wanted, watch)
            : [];

        var items = wanted
            .Select(line => (Text: line, Watch: watch))
            .Concat(costs)
            .Take(ChecklistLimits.MaxPendingProposals)
            .Select((line, index) => new ChecklistItem
            {
                Key = ChecklistKeys.NotePrefix + "proposed-" + index.ToString(System.Globalization.CultureInfo.InvariantCulture),
                Scope = scope,
                Kind = ChecklistItemKind.Authored,
                Text = line.Text,
                Provenance = ChecklistProvenance.Quoted,
                Goal = goal,
                Watch = line.Watch is null ? null : line.Watch with { Since = Now },
            }).ToList();

        if (items.Select(ChecklistValidation.Problem).FirstOrDefault(reason => reason is not null) is { } refused)
        {
            return refused;
        }

        var summary = items.Count == 1
            ? $"Add \"{wanted[0]}\" to the {scope} list"
            : costs.Count > 0
                ? $"Add \"{wanted[0]}\" and {costs.Count} cost {(costs.Count == 1 ? "line" : "lines")} to the {scope} list"
                : $"Add {items.Count} lines to the {scope} list";

        if (watch is not null && costs.Count == 0)
        {
            summary += $", ticked when {ChecklistWatching.Condition(watch)}";
        }

        return Record(new ChecklistProposal
        {
            Id = "pending",
            CommanderFid = Fid,
            Kind = ProposalKind.Add,
            Scope = scope,
            Summary = Trim(summary),
            Items = items,
        });
    }

    /// <summary>
    /// The lines for the cost of the broker row an unlock watch names: a <c>have</c> line per ship material and a
    /// <c>buy</c> line per commodity, leaving out any whose text is already on the list or in the proposal.
    /// </summary>
    private List<(string Text, ChecklistWatch? Watch)> CostLines(
        ChecklistScope scope,
        IReadOnlyList<string> proposed,
        ChecklistWatch unlock)
    {
        var lines = new List<(string Text, ChecklistWatch? Watch)>();

        if (TechBrokerCatalogue.ForName(unlock.Subject) is not { } row)
        {
            return lines;
        }

        var taken = Document.Items
            .Where(item => item.Scope.Same(scope))
            .Select(item => item.Text)
            .Concat(proposed)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var ingredient in row.Blueprint.Ingredients)
        {
            var material = ingredient.Material;

            (string Text, ChecklistWatch Watch)? line = material?.Ledger switch
            {
                MaterialLedger.Material => (
                    $"Have {ingredient.Size.ToString(System.Globalization.CultureInfo.InvariantCulture)} {material.Name}",
                    new ChecklistWatch(ChecklistWatchKind.Have, material.Name) { Quantity = ingredient.Size, Since = Now }),
                MaterialLedger.Cargo or MaterialLedger.RareCargo => (
                    $"Buy {ingredient.Size.ToString(System.Globalization.CultureInfo.InvariantCulture)} {material.Name}",
                    new ChecklistWatch(ChecklistWatchKind.Buy, material.Name) { Quantity = ingredient.Size, Since = Now }),
                _ => null,
            };

            if (line is { } cost && taken.Add(cost.Text))
            {
                lines.Add((cost.Text, cost.Watch));
            }
        }

        return lines;
    }

    /// <summary>
    /// Records one proposal with a line per claim of a colony chain, in order, each ticked by that system's primary
    /// port. A system whose line is already open is left out, and at most
    /// <see cref="ChecklistLimits.MaxChainLines"/> are proposed.
    /// </summary>
    /// <param name="start">The system the first claim is made from.</param>
    /// <param name="claims">The systems to claim, in order.</param>
    public string ProposeColonyChain(string start, IReadOnlyList<string> claims)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(start);
        ArgumentNullException.ThrowIfNull(claims);

        var open = Document.Items
            .Where(item => item is { State: ChecklistState.Open, Watch.Kind: ChecklistWatchKind.PrimaryPort })
            .Select(item => ChecklistKeys.SystemName(item.Watch!.Subject))
            .ToHashSet(StringComparer.Ordinal);

        var wanted = claims
            .Select((system, index) => (System: system, From: index == 0 ? start : claims[index - 1]))
            .Where(claim => !open.Contains(ChecklistKeys.SystemName(claim.System)))
            .ToList();

        if (wanted.Count == 0)
        {
            return "Every claim in this chain is already open on your checklist.";
        }

        var items = wanted
            .Take(ChecklistLimits.MaxChainLines)
            .Select((claim, index) => new ChecklistItem
            {
                Key = ChecklistKeys.NotePrefix + "proposed-" + index.ToString(System.Globalization.CultureInfo.InvariantCulture),
                Scope = ChecklistScope.Universal,
                Kind = ChecklistItemKind.Authored,
                Text = $"Claim {claim.System} from {claim.From} and finish its primary port",
                Provenance = ChecklistProvenance.Quoted,
                Watch = new ChecklistWatch(ChecklistWatchKind.PrimaryPort, claim.System) { Since = Now },
            }).ToList();

        if (items.Select(ChecklistValidation.Problem).FirstOrDefault(reason => reason is not null) is { } refused)
        {
            return refused;
        }

        var left = wanted.Count - items.Count;
        var what = left > 0
            ? $"the first {items.Count} of {wanted.Count} colony claims"
            : $"{items.Count} colony claim{(items.Count == 1 ? string.Empty : "s")}";

        var said = Record(new ChecklistProposal
        {
            Id = "pending",
            CommanderFid = Fid,
            Kind = ProposalKind.Add,
            Scope = ChecklistScope.Universal,
            Summary = Trim(
                $"Add {what} to the {ChecklistScope.Universal} list, {(items.Count == 1 ? string.Empty : "each ")}"
                + "ticked when the primary port is finished"),
            Items = items,
        });

        var skipped = claims.Count - wanted.Count;

        if (skipped > 0)
        {
            said += $" {skipped} claim{(skipped == 1 ? " is" : "s are")} already open on the list.";
        }

        if (left > 0)
        {
            said += $" I propose at most {ChecklistLimits.MaxChainLines} at a time, so the last {left} "
                    + $"{(left == 1 ? "was" : "were")} left off.";
        }

        return said;
    }

    /// <summary>Records one proposal per kit line, each accepted or declined on its own; returns how many are waiting.</summary>
    public int ProposeKit(IReadOnlyList<KitLine> lines)
    {
        var waitingCount = 0;

        foreach (var line in lines)
        {
            var proposal = new ChecklistProposal
            {
                Id = "pending",
                CommanderFid = Fid,
                Kind = ProposalKind.Add,
                Scope = line.Scope,
                Source = ChecklistSource.ExpeditionKit,
                Summary = Trim($"Add \"{line.Text}\" to the {line.Scope} list"),
                Items =
                [
                    new ChecklistItem
                    {
                        Key = ChecklistKeys.NotePrefix + "proposed-0",
                        Scope = line.Scope,
                        Kind = ChecklistItemKind.Authored,
                        Text = line.Text,
                        Provenance = ChecklistProvenance.Quoted,
                    },
                ],
            };

            proposals.Add(proposal);

            if (proposals.PendingFor(Fid).Any(waiting => waiting.Source == ChecklistSource.ExpeditionKit
                                                        && waiting.Scope.Same(line.Scope)
                                                        && waiting.Items.Any(item => item.Text == line.Text)))
            {
                waitingCount++;
            }
        }

        return waitingCount;
    }

    /// <summary>Proposes that a line is finished, re-opened or gone.</summary>
    public string ProposeChange(string phrase, ProposalKind change, ChecklistWatch? watch = null)
    {
        if (Document.Match(phrase) is not { } item)
        {
            return $"I could not tell which item \"{phrase}\" means.";
        }

        if (!item.TicksByHand && change != ProposalKind.Remove)
        {
            // Observing rather than asserting.
            var verdict = Verdict(item);

            return verdict is { } known
                ? $"\"{item.Text}\" is worked out from your journal rather than agreed: {known.Says}"
                : $"\"{item.Text}\" is worked out from your journal, and I cannot see it from here.";
        }

        if (change == ProposalKind.Watch)
        {
            if (watch is null)
            {
                return "A watch needs a condition: say what to tick it on.";
            }

            if (ChecklistValidation.WatchProblem(item.Text, item.Kind, watch with { Since = Now }) is { } reason)
            {
                return reason;
            }
        }

        var said = change switch
        {
            ProposalKind.Watch => $"Tick \"{item.Text}\" when {ChecklistWatching.Condition(watch!)}",
            ProposalKind.Reopen => $"Re-open \"{item.Text}\"",
            ProposalKind.Remove => $"Remove \"{item.Text}\" from the list",
            _ => $"Mark \"{item.Text}\" done",
        };

        return Record(new ChecklistProposal
        {
            Id = "pending",
            CommanderFid = Fid,
            Kind = change,
            Scope = item.Scope,
            TargetKey = item.Key,
            Summary = Trim(said),
            Watch = change == ProposalKind.Watch ? watch! with { Since = Now } : null,
        });
    }

    /// <summary>
    /// Records a watch proposal for one line, only while the line is as it was asked about: the same
    /// Commander, open, the same text and no watch. Returns whether it was recorded.
    /// </summary>
    public bool ProposeWatch(string fid, ChecklistItemId id, string text, ChecklistWatch watch)
    {
        var document = Document;

        if (!string.Equals(document.CommanderFid, fid, StringComparison.Ordinal)
            || document.Find(id) is not { Kind: ChecklistItemKind.Authored, State: ChecklistState.Open, Watch: null } item
            || !string.Equals(item.Text, text, StringComparison.Ordinal))
        {
            return false;
        }

        var armed = watch with { Since = Now };

        if (ChecklistValidation.WatchProblem(item.Text, item.Kind, armed) is not null)
        {
            return false;
        }

        return proposals.Add(new ChecklistProposal
        {
            Id = "pending",
            CommanderFid = fid,
            Kind = ProposalKind.Watch,
            Scope = item.Scope,
            TargetKey = item.Key,
            Summary = Trim($"Tick \"{item.Text}\" when {ChecklistWatching.Condition(watch)}"),
            Watch = armed,
        }) is null;
    }

    /// <summary>
    /// Proposes what a plan should say about one subject — one slot, one place — and leaves everything
    /// else the plan says alone.
    /// </summary>
    /// <param name="replacing">The subjects this proposal has an opinion about.</param>
    /// <param name="wholePlan">True when <paramref name="items"/> is the entire plan for the scope and source.</param>
    /// <param name="materials">Whether the list also takes a line for each ship material the plan leaves the Commander short of.</param>
    public string AdoptPlan(
        ChecklistScope scope,
        ChecklistSource source,
        IReadOnlyList<ChecklistItem> items,
        IReadOnlyCollection<string> replacing,
        bool wholePlan = false,
        bool materials = false)
    {
        var wanted = Wanted(scope, source, items, replacing, wholePlan);

        if (wanted.Count == 0)
        {
            return "That would leave the plan empty, and I would rather you dropped it from the panel.";
        }

        var state = State;
        var materialLines = 0;

        var change = Adding(document =>
        {
            IReadOnlyList<ChecklistItem> lines = materials ? PlanMaterials.With(document, scope, wanted, state) : wanted;

            materialLines = lines.Count(PlanMaterials.Is);
            return document.Revise(scope, source, lines);
        });

        // The count, said out loud.
        var landed = items.Count + materialLines;

        return landed == 0
            ? change.Report
            : $"{landed.ToString(CultureInfo.InvariantCulture)} "
              + $"{(landed == 1 ? "item is" : "items are")} on your checklist now, "
              + "under the Checklist tab.";
    }

    public string ProposePlan(
        ChecklistScope scope,
        ChecklistSource source,
        IReadOnlyList<ChecklistItem> items,
        IReadOnlyCollection<string> replacing,
        string? describing = null)
    {
        var wanted = Wanted(scope, source, items, replacing, wholePlan: false);

        if (wanted.Count == 0)
        {
            return "That would leave the plan empty, and I would rather you dropped it from the panel.";
        }

        // The Commander's word for the ship where the caller has one, and the scope's own "ship 53" only
        // where it does not (remediation.md 15, item 12, thread B).
        var whose = describing is { Length: > 0 } named ? named : scope.ToString();

        return Record(new ChecklistProposal
        {
            Id = "pending",
            CommanderFid = Fid,
            Kind = ProposalKind.Plan,
            Scope = scope,
            Source = source,
            Items = wanted,
            Summary = Summarising(whose, items, replacing),
        });
    }

    /// <summary>What a plan proposal says, as against what it contains (#154).</summary>
    private string Summarising(
        string whose,
        IReadOnlyList<ChecklistItem> items,
        IReadOnlyCollection<string> replacing)
    {
        // Through the wording layer, which is the thing that knows Slot05_Size5 is a Class 5 Compartment on
        // this hull and what is fitted in it.
        var subjects = replacing.Select(subject => Readable(subject, items)).ToList();

        var slots = subjects.Count == 1 ? "one slot" : $"{Count(subjects.Count)} slots";

        // Named while naming them is both possible and useful.
        var named = subjects.Count <= 3 && subjects.All(subject => subject is not null)
            ? string.Join(", ", subjects)
            : null;

        if (items.Count == 0)
        {
            return named is null
                ? Fitting($"Drop {slots} from the {whose} plan")
                : Fitting(
                    $"Drop {named} from the {whose} plan",
                    $"Drop {slots} from the {whose} plan");
        }

        var wanted = items.Select(item => item.Text).ToList();
        var gist = wanted.Count switch
        {
            1 => wanted[0],
            2 => $"{wanted[0]} and {wanted[1]}",
            _ => $"{wanted[0]}, {wanted[1]} and {Count(wanted.Count - 2)} more",
        };

        return Fitting(
            named is null ? $"Set {slots} on the {whose} plan: {string.Join("; ", wanted)}"
                          : $"Set the {whose} plan's {named} to {string.Join("; ", wanted)}",
            $"Set {slots} on the {whose} plan: {string.Join("; ", wanted)}",
            $"Set {slots} on the {whose} plan: {gist}",
            $"Set {slots} on the {whose} plan");
    }

    /// <summary>
    /// One subject as it should be said: through <see cref="ChecklistWording"/> where an item in this
    /// proposal is about it, and as written where none is — an engineer's name, most often, which is
    /// already the way a Commander says it.
    /// </summary>
    private string? Readable(string subject, IReadOnlyList<ChecklistItem> items)
    {
        var about = items.FirstOrDefault(item =>
            item.Intent is { } intent
            && string.Equals(intent.Subject, subject, StringComparison.OrdinalIgnoreCase));

        return about is not null
            ? ChecklistWording.Subject(about, State)
            : ChecklistWording.Subject(subject, items.Select(item => item.Hull).FirstOrDefault());
    }

    /// <summary>
    /// A small number in words, because these are read aloud and "6 slots" is not how anybody says it.
    /// </summary>
    private static string Count(int many) => many switch
    {
        1 => "one",
        2 => "two",
        3 => "three",
        4 => "four",
        5 => "five",
        6 => "six",
        7 => "seven",
        8 => "eight",
        9 => "nine",
        10 => "ten",
        11 => "eleven",
        12 => "twelve",
        _ => many.ToString(CultureInfo.InvariantCulture),
    };

    /// <summary>
    /// What the checklist should hold for this scope and source once a build is applied: what is
    /// already standing for slots this build has no opinion about, plus what it does want.
    /// </summary>
    private List<ChecklistItem> Wanted(
        ChecklistScope scope,
        ChecklistSource source,
        IReadOnlyList<ChecklistItem> items,
        IReadOnlyCollection<string> replacing,
        bool wholePlan)
    {
        if (wholePlan)
        {
            return [.. items.GroupBy(item => item.Key, StringComparer.OrdinalIgnoreCase).Select(group => group.Last())];
        }

        var touched = replacing.Select(ChecklistKeys.Compact).ToHashSet(StringComparer.Ordinal);

        var standing = Document.Items
            .Where(item => item.Scope.Same(scope) && item.Source == source)
            .Concat(proposals.PendingFor(Fid)
                .Where(proposal => proposal.Kind == ProposalKind.Plan
                                   && proposal.Scope.Same(scope)
                                   && proposal.Source == source)
                .SelectMany(proposal => proposal.Items))
            .Where(item => item.Intent is { } intent && !touched.Contains(ChecklistKeys.Compact(intent.Subject)))
            .ToList();

        return
        [
            .. standing
                .Concat(items)
                .GroupBy(item => item.Key, StringComparer.OrdinalIgnoreCase)
                .Select(group => group.Last()),
        ];
    }

    private string Record(ChecklistProposal proposal)
    {
        if (proposals.Add(proposal) is { } refused)
        {
            return refused;
        }

        return $"{proposal.Summary}? Say \"accept the proposal\" and I will, or \"decline the proposal\" and I will not. "
               + "I cannot make this change myself.";
    }

    /// <summary>
    /// The longest wording in the ladder that fits, which is what "composed to fit rather than
    /// truncated to fit" means in code (#154).
    /// </summary>
    private static string Fitting(params string[] ladder) =>
        Array.Find(ladder, said => said.Length <= ChecklistLimits.MaxTextLength) ?? Trim(ladder[^1]);

    /// <summary>The backstop, and it stops at a word (#154).</summary>
    private static string Trim(string text)
    {
        if (text.Length <= ChecklistLimits.MaxTextLength)
        {
            return text;
        }

        const string Ellipsis = "…";

        var cut = text[..(ChecklistLimits.MaxTextLength - Ellipsis.Length)];
        var lastSpace = cut.LastIndexOf(' ');

        return (lastSpace > 0 ? cut[..lastSpace] : cut).TrimEnd(' ', ',', ';', ':') + Ellipsis;
    }
}

/// <summary>One way of narrowing the checklist, and the question it answers.</summary>
/// <param name="Key">
/// What the panel matches against — an enum's own spelling, a scope word, or a state.
/// </param>
/// <param name="Word">How it reads to a Commander.</param>
/// <param name="Heading">The question it is an answer to.</param>
public sealed record ChecklistFilter(string Key, string Word, string Heading);
