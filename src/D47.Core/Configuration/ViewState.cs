using System.Text.Json;
using System.Text.Json.Serialization;
using D47.Core.Storage;
using Microsoft.Extensions.Logging;

namespace D47.Core.Configuration;

/// <summary>How the panel was left, as opposed to how d47 is configured.</summary>
public sealed record ViewState
{
    /// <summary>Keys this build does not read; <see cref="TranscriptFilterMigration"/> takes the old In Ship filters from here.</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; init; }

    /// <summary>Card ids the Commander collapsed.</summary>
    public IReadOnlyList<string> CollapsedCards { get; init; } = [];

    /// <summary>
    /// Where the main window was left, or null if it has never been moved or resized (Phase 9, "Open at
    /// a size that fits the screen").
    /// </summary>
    public WindowPlacement? MainWindow { get; init; }

    /// <summary>Whether the Commander has been asked about a Start Menu entry.</summary>
    public bool StartMenuOffered { get; init; }

    /// <summary>
    /// The local day (<c>yyyy-MM-dd</c>) the rival-territory warning last gave its full explanation, or
    /// null (asked for 2026-08-31).
    /// </summary>
    public string? RivalExplainedOn { get; init; }

    /// <summary>The local day (<c>yyyy-MM-dd</c>) the Discord line was last queued, or null.</summary>
    public string? CommunityMentionedOn { get; init; }

    /// <summary>Each system whose Powerplay merit line has been said, and the local day (<c>yyyy-MM-dd</c>) it was.</summary>
    public IReadOnlyDictionary<string, string> MeritsSaid { get; init; } =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>The local day a system's Powerplay merit line was last said, or null.</summary>
    public string? MeritsSaidOn(string system) =>
        MeritsSaid.FirstOrDefault(said => string.Equals(said.Key, system, StringComparison.OrdinalIgnoreCase)).Value;

    /// <summary>Records a system's Powerplay merit line as said on a day, and drops the entries of every other day.</summary>
    public ViewState WithMeritsSaid(string system, string day)
    {
        var next = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (said, on) in MeritsSaid)
        {
            if (string.Equals(on, day, StringComparison.Ordinal))
            {
                next[said] = on;
            }
        }

        next[system] = day;

        return this with { MeritsSaid = next };
    }

    /// <summary>The start (<c>yyyy-MM-ddTHH</c>, UTC) of the Powerplay cycle its closing reminder was last said in, or null.</summary>
    public string? PowerplayCycleSaidFor { get; init; }

    /// <summary>The BGS tick (ISO 8601, UTC) last said, or null.</summary>
    public string? BgsTickSaidFor { get; init; }

    /// <summary>The start (ISO 8601, UTC) of the run of Elite the missing controller line was last said for, or null.</summary>
    public string? MissingControllerSaidFor { get; init; }

    /// <summary>The Commanders, by Frontier id, told that the Lynx Highliner has been free in Elite's store.</summary>
    public IReadOnlyList<string> LynxHighlinerTold { get; init; } = [];

    /// <summary>The loadout the power overdraw line was last said for, keyed by Commander and ship.</summary>
    public IReadOnlyDictionary<string, string> PowerOverdrawSaid { get; init; } = new Dictionary<string, string>();

    /// <summary>The start (<c>yyyy-MM-ddTHH</c>, UTC) of the carrier tick week its payroll line was last said in, or null.</summary>
    public string? CarrierPayrollSaidFor { get; init; }

    /// <summary>The time of the last BGS tick d47 accepted, ISO 8601 UTC, or null.</summary>
    public string? BgsTickLast { get; init; }

    /// <summary>The last ambient music situation folder that played, so play can start it with Elite closed; or null.</summary>
    public string? LastMusicFolder { get; init; }

    /// <summary>The situations and names NPC chatter has used.</summary>
    public D47.Core.Callouts.ChatterUse Chatter { get; init; } = new();

    /// <summary>Where the Commander put the flat mini panel, or null if they never moved it (Phase 48).</summary>
    public OverlayPlacement? Overlay { get; init; }

    /// <summary>Card ids the Commander expanded.</summary>
    public IReadOnlyList<string> ExpandedCards { get; init; } = [];

    /// <summary>Which filter the checklist was left under — the chooser's key, or null for none.</summary>
    public string? ChecklistFilter { get; init; }

    /// <summary>
    /// Whether the engineer filter is also showing work an engineer here can only take part of the way
    /// (change-requests.md 35).
    /// </summary>
    public bool ChecklistPartialGrades { get; init; }

    /// <summary>Which way the journal's Raw switch was left (#267): the file's own JSON, or sentences.</summary>
    public bool JournalRaw { get; init; }

    /// <summary>What the NEXT bar shows when both a story objective and a chosen campaign front exist.</summary>
    public NextBarSource NextBar { get; init; }

    /// <summary>How the Stories page was left filtered, or null for no filter.</summary>
    public D47.Core.Stories.StoryFilter? StoryFilter { get; init; }

    /// <summary>Whether the Engineers tab has taken the Colonia eight off its lists (#132).</summary>
    public bool EngineersColoniaHidden { get; init; }

    /// <summary>Whether the Engineers tab has taken the on-foot engineers off its lists (#132).</summary>
    public bool EngineersOnFootHidden { get; init; }

    /// <summary>The chart kinds the Commander has taken off the Galaxy map, by <c>StarChartKind</c> name.</summary>
    public IReadOnlyList<string> GalaxyMapRemoved { get; init; } = [];

    /// <summary>The fixed chart kinds put on the Galaxy map, which are off it until added, by <c>StarChartKind</c> name.</summary>
    public IReadOnlyList<string> GalaxyMapAdded { get; init; } = [];

    /// <summary>The Galaxy map's chart kinds the Commander has unticked, by <c>StarChartKind</c> name.</summary>
    public IReadOnlyList<string> GalaxyMapUnticked { get; init; } = [];

    /// <summary>The Galaxy map's travels range: 0 for 30 days, 1 for 1 year, 2 for all.</summary>
    public int GalaxyMapRange { get; init; } = 2;

    /// <summary>The model picked for each fleet carrier, by callsign: a symbol from <c>CarrierModels</c>.</summary>
    public IReadOnlyDictionary<string, string> CarrierHulls { get; init; } =
        new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>Engineers pinned before pins were per Commander; the first Commander shown takes them (#113).</summary>
    public IReadOnlyList<int> PinnedEngineers { get; init; } = [];

    /// <summary>The engineers each Commander has pinned a blueprint with, by Frontier ID.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<int>> PinsByCommander { get; init; } =
        new Dictionary<string, IReadOnlyList<int>>(StringComparer.Ordinal);

    /// <summary>How each Commander left the comms channels, by Frontier ID.</summary>
    public IReadOnlyDictionary<string, D47.Core.Conversation.CommsMemory> CommsByCommander { get; init; } =
        new Dictionary<string, D47.Core.Conversation.CommsMemory>(StringComparer.Ordinal);

    /// <summary>
    /// Which reading each tab was left on, by tab name and root key (#268) — the Transcript on the log
    /// file, Routing on Course.
    /// </summary>
    public IReadOnlyDictionary<string, string> PanelRoots { get; init; } =
        new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>Records which reading a tab was left on.</summary>
    public ViewState With(string tab, string root)
    {
        var next = new Dictionary<string, string>(PanelRoots, StringComparer.Ordinal)
        {
            [tab] = root,
        };

        return this with { PanelRoots = next };
    }

    /// <summary>Which tab the desktop window was left on, or null for never left Transcript (#276).</summary>
    public string? LastTab { get; init; }

    /// <summary>Which settings section the page was left scrolled to, by place id, or null (#268).</summary>
    public string? SettingsSection { get; init; }

    /// <summary>Whether the Commander has ever asked d47 anything, by any route.</summary>
    public bool HasAsked { get; init; }

    /// <summary>
    /// Which cores have introduced themselves, so a Commander hears each opening line once rather than
    /// once per launch (docs/plans/change-requests.md item 7).
    /// </summary>
    public IReadOnlyList<string> IntroducedCores { get; init; } = [];

    /// <summary>The model default the Commander was last told about, by <see cref="D47.Core.Catalog.DefaultChanges"/> key.</summary>
    public IReadOnlyDictionary<string, string> ToldDefaults { get; init; } = new Dictionary<string, string>();

    /// <summary>
    /// When each core was last aboard, so a gap reaction can be about a gap that spans launches (Phase
    /// 35).
    /// </summary>
    public IReadOnlyDictionary<string, DateTimeOffset> CoresLastAboard { get; init; } =
        new Dictionary<string, DateTimeOffset>(StringComparer.Ordinal);

    /// <summary>
    /// How the Commander last dragged the rule between panes, keyed by how many panes were showing at
    /// the time (Phase 55).
    /// </summary>
    public IReadOnlyDictionary<int, IReadOnlyList<double>> PaneShares { get; init; } =
        new Dictionary<int, IReadOnlyList<double>>();

    /// <summary>Column widths the Commander dragged, as shares of the table's width, by table id and then column key.</summary>
    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, double>> ColumnShares { get; init; } =
        new Dictionary<string, IReadOnlyDictionary<string, double>>(StringComparer.Ordinal);

    /// <summary>Records a dragged column share.</summary>
    public ViewState With(string table, string column, double share)
    {
        var columns = ColumnShares.TryGetValue(table, out var existing)
            ? new Dictionary<string, double>(existing, StringComparer.Ordinal)
            : new Dictionary<string, double>(StringComparer.Ordinal);
        columns[column] = share;

        return this with { ColumnShares = Replacing(table, columns) };
    }

    /// <summary>Forgets a dragged column share.</summary>
    public ViewState Without(string table, string column)
    {
        if (!ColumnShares.TryGetValue(table, out var existing) || !existing.ContainsKey(column))
        {
            return this;
        }

        var columns = new Dictionary<string, double>(existing, StringComparer.Ordinal);
        columns.Remove(column);

        return this with { ColumnShares = Replacing(table, columns) };
    }

    /// <summary>The column keys a table shows, in order, by arrangement id (see <see cref="ColumnArrangement.IdFor"/>); a table with none shows its default columns.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> ColumnArrangements { get; init; } =
        new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);

    /// <summary>Stores the shown column keys of an arrangement.</summary>
    public ViewState WithArrangement(string id, IReadOnlyList<string> keys)
    {
        var next = new Dictionary<string, IReadOnlyList<string>>(ColumnArrangements, StringComparer.Ordinal)
        {
            [id] = keys.ToArray(),
        };

        return this with { ColumnArrangements = next };
    }

    /// <summary>Forgets an arrangement, so its table shows the default columns.</summary>
    public ViewState WithoutArrangement(string id)
    {
        if (!ColumnArrangements.ContainsKey(id))
        {
            return this;
        }

        var next = new Dictionary<string, IReadOnlyList<string>>(ColumnArrangements, StringComparer.Ordinal);
        next.Remove(id);

        return this with { ColumnArrangements = next };
    }

    /// <summary>The sort each table was left in, by arrangement id; a table with none is in its default order.</summary>
    public IReadOnlyDictionary<string, StoredSort> ColumnSorts { get; init; } =
        new Dictionary<string, StoredSort>(StringComparer.Ordinal);

    /// <summary>Stores the sort of a table.</summary>
    public ViewState WithSort(string id, StoredSort sort) =>
        this with { ColumnSorts = new Dictionary<string, StoredSort>(ColumnSorts, StringComparer.Ordinal) { [id] = sort } };

    /// <summary>Forgets the sort of a table, so it is in its default order.</summary>
    public ViewState WithoutSort(string id)
    {
        if (!ColumnSorts.ContainsKey(id))
        {
            return this;
        }

        var next = new Dictionary<string, StoredSort>(ColumnSorts, StringComparer.Ordinal);
        next.Remove(id);

        return this with { ColumnSorts = next };
    }

    private Dictionary<string, IReadOnlyDictionary<string, double>> Replacing(string table, Dictionary<string, double> columns)
    {
        var next = new Dictionary<string, IReadOnlyDictionary<string, double>>(ColumnShares, StringComparer.Ordinal);

        if (columns.Count == 0)
        {
            next.Remove(table);
        }
        else
        {
            next[table] = columns;
        }

        return next;
    }

    /// <summary>Lines hidden on the Features page, by <c>CoverageItem.Key</c>, each with the item's fingerprint when it was hidden.</summary>
    public IReadOnlyDictionary<string, string> HiddenCoverage { get; init; } =
        new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>Whether a Features line is hidden: hidden at this fingerprint, so a line that has changed shows again.</summary>
    public bool IsHidden(string key, string fingerprint) =>
        HiddenCoverage.TryGetValue(key, out var hidden) && string.Equals(hidden, fingerprint, StringComparison.Ordinal);

    /// <summary>Hides a Features line at its current fingerprint.</summary>
    public ViewState Hiding(string key, string fingerprint)
    {
        var next = new Dictionary<string, string>(HiddenCoverage, StringComparer.Ordinal)
        {
            [key] = fingerprint,
        };

        return this with { HiddenCoverage = next };
    }

    /// <summary>Shows a hidden Features line again.</summary>
    public ViewState Unhiding(string key)
    {
        if (!HiddenCoverage.ContainsKey(key))
        {
            return this;
        }

        var next = new Dictionary<string, string>(HiddenCoverage, StringComparer.Ordinal);
        next.Remove(key);

        return this with { HiddenCoverage = next };
    }

    /// <summary>Whether the Commander dragged the leftmost pane of a drill strip out of sight.</summary>
    public bool LeftmostPaneHidden { get; init; }

    /// <summary>The headset panel's pane shares, kept apart from the desktop window's <see cref="PaneShares"/>.</summary>
    public IReadOnlyDictionary<int, IReadOnlyList<double>> HeadsetPaneShares { get; init; } =
        new Dictionary<int, IReadOnlyList<double>>();

    /// <summary>Whether the leftmost pane of a drill strip is hidden on the headset panel.</summary>
    public bool HeadsetLeftmostPaneHidden { get; init; }

    /// <summary>The width in pixels the Commander dragged the Search form to, or null for the default.</summary>
    public double? SearchFormWidth { get; init; }

    /// <summary>Records a drag, as each pane's share of the strip at that pane count.</summary>
    public ViewState With(int panes, IReadOnlyList<double> shares, bool headset = false)
    {
        var next = new Dictionary<int, IReadOnlyList<double>>(headset ? HeadsetPaneShares : PaneShares)
        {
            [panes] = shares,
        };

        return headset ? this with { HeadsetPaneShares = next } : this with { PaneShares = next };
    }

    /// <summary>
    /// The remembered shares for a pane count, or null for equal panes — which is both the untouched
    /// default and the correct answer when what was stored cannot be trusted.
    /// </summary>
    public IReadOnlyList<double>? SharesFor(int panes, bool headset = false)
    {
        if (!(headset ? HeadsetPaneShares : PaneShares).TryGetValue(panes, out var shares) || shares.Count != panes)
        {
            return null;
        }

        return shares.All(share => share > 0 && double.IsFinite(share)) ? shares : null;
    }

    /// <summary>
    /// Whether a card should be open, given what the card asked for and what the Commander has
    /// since said.
    /// </summary>
    public bool IsExpanded(string id, bool startCollapsed)
    {
        if (CollapsedCards.Contains(id, StringComparer.Ordinal))
        {
            return false;
        }

        if (ExpandedCards.Contains(id, StringComparer.Ordinal))
        {
            return true;
        }

        return !startCollapsed;
    }

    /// <summary>
    /// Where each world-locked headset surface was put down, keyed by surface slot, and where the head
    /// was when it was put there (Phase 9, "Re-anchor the panels").
    /// </summary>
    public IReadOnlyDictionary<string, SurfaceAnchor> VrAnchors { get; init; } =
        new Dictionary<string, SurfaceAnchor>(StringComparer.Ordinal);

    /// <summary>Records a surface having been put somewhere.</summary>
    public ViewState With(string slot, SurfaceAnchor anchor)
    {
        var next = new Dictionary<string, SurfaceAnchor>(VrAnchors, StringComparer.Ordinal)
        {
            [slot] = anchor,
        };

        return this with { VrAnchors = next };
    }

    /// <summary>Forgets where a surface was put down, so it rests again on the next active tick (#162).</summary>
    public ViewState WithoutAnchor(string slot)
    {
        if (!VrAnchors.ContainsKey(slot))
        {
            return this;
        }

        var next = new Dictionary<string, SurfaceAnchor>(VrAnchors, StringComparer.Ordinal);
        next.Remove(slot);

        return this with { VrAnchors = next };
    }

    /// <summary>Records where the main window was left.</summary>
    public ViewState With(WindowPlacement placement) => this with { MainWindow = placement };

    /// <summary>Records where the flat mini panel was dragged to (Phase 48).</summary>
    public ViewState With(OverlayPlacement placement) => this with { Overlay = placement };

    /// <summary>Records a card's new state as an explicit choice.</summary>
    public ViewState With(string id, bool expanded) => this with
    {
        CollapsedCards = Without(CollapsedCards, id, add: !expanded),
        ExpandedCards = Without(ExpandedCards, id, add: expanded),
    };

    private static IReadOnlyList<string> Without(IReadOnlyList<string> ids, string id, bool add)
    {
        var next = ids.Where(existing => !string.Equals(existing, id, StringComparison.Ordinal)).ToList();

        if (add)
        {
            next.Add(id);
        }

        return next;
    }
}

/// <summary>What the NEXT bar shows.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum NextBarSource
{
    Story,
    Campaign,
}

/// <summary>A surface that has been put down: where it went, and where the head was when it did.</summary>
public sealed record SurfaceAnchor
{
    public required PoseSettings Placed { get; init; }

    public required PoseSettings PlacedAgainst { get; init; }
}

/// <summary>
/// How the window was left: size and position in device-independent pixels, plus whether it was
/// maximised.
/// </summary>
public sealed record WindowPlacement
{
    public double Width { get; init; }

    public double Height { get; init; }

    public double? X { get; init; }

    public double? Y { get; init; }

    public bool Maximized { get; init; }

    /// <summary>
    /// The origin of the working area of the screen the window was maximised on, or null when it was
    /// not maximised.
    /// </summary>
    public double? MaximizedOnX { get; init; }

    public double? MaximizedOnY { get; init; }
}

/// <summary>
/// Where the flat mini panel was left, in device-independent pixels on the virtual desktop (Phase 48).
/// </summary>
public sealed record OverlayPlacement
{
    public double X { get; init; }

    public double Y { get; init; }

    /// <summary>The strip's own size, or null when the Commander has never dragged a handle (#89).</summary>
    public double? Width { get; init; }

    public double? Height { get; init; }
}

/// <summary>The field a table is sorted by and whether the sort runs largest or last first; <c>OrderBy</c> is the service's name for it where the service sorts.</summary>
public sealed record StoredSort(string Key, bool Descending, string? OrderBy = null);

/// <summary>The third store, and the one that shrugs hardest.</summary>
public sealed class ViewStateStore(AppPaths paths, IFileSystem files, ILogger<ViewStateStore> logger)
{
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public ViewState Load()
    {
        try
        {
            return files.ReadText(paths.ViewStateFile) is { } text
                ? JsonSerializer.Deserialize<ViewState>(text, Json) ?? new ViewState()
                : new ViewState();
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            logger.LogInformation(ex, "View state at {Path} is unreadable; starting with everything expanded",
                paths.ViewStateFile);
            return new ViewState();
        }
    }

    public void Save(ViewState state)
    {
        try
        {
            files.WriteText(paths.ViewStateFile, JsonSerializer.Serialize(state, Json));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Losing a collapse state is not worth a dialog, or a log line above Debug.
            logger.LogDebug(ex, "Could not write view state to {Path}", paths.ViewStateFile);
        }
    }
}
