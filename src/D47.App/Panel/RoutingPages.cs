using Avalonia.Controls;
using D47.App.Controls;
using D47.Core.Capabilities;
using D47.Core.Configuration;
using D47.Core.Conversation;
using D47.Core.Interface;
using D47.Core.Journal;
using D47.Core.Knowledge;

namespace D47.App.Panel;

/// <summary>What the Astrometrics tab is made of, and what each of its pages needs (Phase 37).</summary>
/// <param name="Route">The route Elite wrote, for Progress.</param>
/// <param name="Here">Where the Commander is, for Progress.</param>
/// <param name="Registry">How every button on this tab acts.</param>
/// <param name="Plans">The last plan of each kind, written by whoever plotted it.</param>
/// <param name="Commodities">
/// The last commodity answer (Phase 49), written by whoever asked — by voice or from the Market page —
/// so both routes show one answer rather than two searches that could disagree.
/// </param>
/// <param name="Clipboard">Where a system name goes when a Commander copies one from this tab.</param>
public sealed record RoutingSurface(
    Func<NavRoute> Route,
    Func<string?> Here,
    CapabilityRegistry? Registry = null,
    RoutePlanBook? Plans = null,
    CommodityBoard? Commodities = null,

    // The jump range of the ship being flown, for the placeholder that says d47 will supply it (#253).
    Func<double?>? JumpRange = null,

    D47.Core.Capabilities.Builtin.IClipboard? Clipboard = null,

    // The Trade route page's own saved values, read and written through this (#311).
    SettingsService? Settings = null,

    // The Bookmarks page's own needs (#490): the store, the flying Commander, and the phrases a rename
    // may not take.
    BookmarkStore? Bookmarks = null,
    Func<CommanderGameState?>? Commander = null,
    Func<IReadOnlyCollection<string>>? BookmarkPhrasesTaken = null,

    // On this body (#555): the live position, and what an unmapped planet would pay if mapped.
    Func<GameStatus>? Status = null,
    Func<long, int, long?>? WorthIfMapped = null,
    D47.Core.Capabilities.Builtin.SurfaceMarks? SurfaceMarks = null,
    Func<D47.Core.Knowledge.EarlierFinds?>? EarlierFinds = null,

    // Unsold data (#556): the two ledgers, read once history has been set up.
    Func<ExobiologyLedger?>? Exobiology = null,
    Func<CartographyLedger?>? Cartography = null,

    // Fleet › Carrier's "Plan a carrier route", handed to the Carrier Route card (#637).
    CarrierRouteRequest? CarrierRoute = null,

    // Best cargo (#849): the last search, by voice or from the page.
    BestCargoBoard? Cargo = null,

    // The line for game-live data while another Commander shows, given what the data is; null on duty.
    Func<string, string?>? OffDuty = null,

    // How the Market page's hotspot link runs a Search › Bodies search; null where the host has no search.
    Func<BodySearchLink?>? BodySearch = null)
{
    /// <summary>The system names that start with the given letters, for the name fields; null for no suggestions.</summary>
    public Func<string, CancellationToken, Task<IReadOnlyList<SystemNameMatch>>>? PrefixNames { get; init; }

    /// <summary>Which Galaxy map layers and travels range were left on.</summary>
    public GalaxyMapLayersMemory? GalaxyLayers { get; init; }

    /// <summary>Told when a Galaxy map layer is put on the map (true) or taken off it (false); null where nothing listens.</summary>
    public Action<StarChartKind, bool>? LayerMoved { get; init; }

    /// <summary>Spansh's surveyed biology already held, by system, for On this body.</summary>
    public D47.Core.Knowledge.SurveyedBiology? Surveyed { get; init; }

    /// <summary>Asks Spansh for a system's surveyed biology; the answer is written to <see cref="Surveyed"/>.</summary>
    public Func<long, CancellationToken, Task<D47.Core.Knowledge.SystemBiology>>? AskSurveyed { get; init; }

    /// <summary>Spansh, for the Bookmarks location lookup and the Elite target's kind; null for no lookups.</summary>
    public IStarSystemService? StarSystems { get; init; }

    /// <summary>The reply from the last bookmark added, saved or plotted from the panel.</summary>
    public BookmarkReply Reply { get; } = new();

    /// <summary>How long typing has to stop before names are suggested.</summary>
    public TimeSpan SuggestionPause { get; init; } = NameSuggestions.DefaultPause;

    /// <summary>Each Commander's arrivals, for the Galaxy map; no map without it (#1406).</summary>
    public Func<TravelLog?>? Travel { get; init; }

    /// <summary>The time the Galaxy map's travel ranges count back from.</summary>
    public Func<DateTimeOffset> Now { get; init; } = () => DateTimeOffset.Now;

    /// <summary>The galaxy service the Galaxy map asks for unvisited stars and item positions while lookups are on (#1409).</summary>
    public Func<IGalaxyService?>? Galaxy { get; init; }

    /// <summary>The Galaxy map's galaxy search answers, kept for the session and shared by every surface.</summary>
    public GalaxyMapLookups MapLookups { get; init; } = new();

    /// <summary>The last answer of each galaxy search, which the Galaxy map's search layers draw.</summary>
    public GalaxySearchBoard? Searches { get; init; }

    /// <summary>The systems each Commander pinned on the Galaxy map; no pins without it.</summary>
    public PinStore? Pins { get; init; }

    /// <summary>The Commander's expeditions, for the Galaxy map.</summary>
    public D47.Core.Knowledge.ExpeditionBook? Expeditions { get; init; }

    /// <summary>The routes each Commander saved; no saving or Saved routes page without it.</summary>
    public SavedRouteBook? SavedRoutes { get; init; }
}

/// <summary>A start system for the Carrier Route card, asked for from Fleet › Carrier and taken once.</summary>
public sealed class CarrierRouteRequest
{
    private readonly Lock _gate = new();
    private string? _from;
    private bool _pending;

    /// <summary>Raised when a start system is asked for.</summary>
    public event Action? Asked;

    public void Ask(string? from)
    {
        lock (_gate)
        {
            _from = from;
            _pending = true;
        }

        Asked?.Invoke();
    }

    /// <summary>The start system asked for, once; false when nothing is waiting.</summary>
    public bool TryTake(out string? from)
    {
        lock (_gate)
        {
            from = _from;

            if (!_pending)
            {
                return false;
            }

            _pending = false;
            _from = null;

            return true;
        }
    }
}

/// <summary>The Astrometrics tab (Phase 37).</summary>
public static class RoutingPages
{
    /// <summary>Where a route comes from: the three planners.</summary>
    public const string PlanRoot = "routing.plan";

    /// <summary>Where the Commander has been and is, and the plotted route, on a map of the galaxy (#1406).</summary>
    public const string GalaxyMapRoot = "routing.galaxyMap";

    /// <summary>The route being flown, read from the file Elite writes locally: a level beside Plan.</summary>
    public const string ProgressKey = "routing.progress";

    /// <summary>Where to buy a commodity, or where to dump one (Phase 49).</summary>
    public const string MarketRoot = "routing.market";

    /// <summary>What to buy at the docked station to sell in another system (#849).</summary>
    public const string BestCargoRoot = "routing.bestCargo";

    /// <summary>The Trade route page: the plotter's saved hops, jumps and switches (#311).</summary>
    public const string TradeRoot = "routing.trade";

    /// <summary>The systems a Commander has named, so "set course for" the name returns to them (#490).</summary>
    public const string BookmarksRoot = "routing.bookmarks";

    /// <summary>How a plan that was made is keyed when it is opened as a level.</summary>
    public const string ResultPrefix = "routing.result:";

    /// <summary>The level right of a root, which Progress, Saved routes and a plan result take in turn.</summary>
    public const string BesideLevel = "routing.beside";

    /// <summary>The routes the shown Commander saved: a level beside Plan.</summary>
    public const string SavedRoutesKey = "routing.savedRoutes";

    /// <summary>How a saved route is keyed when it is opened, followed by its id.</summary>
    public const string SavedPrefix = "routing.savedRoute:";

    /// <summary>The crumb for a plan that was made.</summary>
    public static NavCrumb ResultCrumb(RoutePlanKind kind, string headline) =>
        new($"{ResultPrefix}{kind}", headline) { Level = BesideLevel };

    /// <summary>The crumb for the list of saved routes.</summary>
    public static NavCrumb SavedRoutesCrumb { get; } = new(SavedRoutesKey, "Saved routes")
    {
        Level = BesideLevel,
        Help = D47.Core.Capabilities.Builtin.RouteCapability.Id,
    };

    /// <summary>The crumb for one saved route, below Saved routes.</summary>
    public static NavCrumb SavedRouteCrumb(string id, string name) => new($"{SavedPrefix}{id}", name);

    /// <summary>The id of the saved route a crumb key names, or null.</summary>
    public static string? SavedRouteOf(string key) =>
        key.StartsWith(SavedPrefix, StringComparison.Ordinal) ? key[SavedPrefix.Length..] : null;

    /// <summary>The crumb for the route being flown.</summary>
    public static NavCrumb ProgressCrumb { get; } = new(ProgressKey, "Progress")
    {
        Spoken = ["route"],
        Level = BesideLevel,
        Help = D47.Core.Capabilities.Builtin.RouteCapability.Id,
    };

    /// <summary>Draws whichever root or level a crumb names.</summary>
    public static Control Build(
        NavCrumb crumb,
        RoutingSurface surface,
        PanelNavigator nav,
        PanelPrompts prompts,
        ColumnWidthMemory? columnWidths = null,
        Action<RoutePlanKind>? showOnGalaxyMap = null,
        D47.App.Voice.WaitSound? waitSound = null,
        ColumnArrangementMemory? columnArrangements = null,
        bool headset = false)
    {
        if (crumb.Key.StartsWith(ResultPrefix, StringComparison.Ordinal))
        {
            return Result(crumb, surface, nav, showOnGalaxyMap, waitSound, headset);
        }

        if (SavedRouteOf(crumb.Key) is { } savedId)
        {
            return Saved(savedId, surface, nav);
        }

        return crumb.Key switch
        {
            PlanRoot => Plan(surface, nav, waitSound),
            SavedRoutesKey => surface.SavedRoutes is { } book
                ? new SavedRoutesPage(book, nav, headset, columnWidths, columnArrangements)
                : Missing("Saved routes are not available on this surface."),
            ProgressKey => new RouteProgressPage(
                surface.Route,
                surface.Here,
                Copy(surface),
                surface.OffDuty,
                () => surface.Commander?.Invoke()?.Location.StarPos),
            MarketRoot => Market(surface, columnWidths, columnArrangements, waitSound),
            BestCargoRoot => BestCargo(surface, nav, columnWidths, columnArrangements, waitSound),
            TradeRoot => Trade(surface, nav, waitSound),
            BookmarksRoot => Bookmarks(surface, nav),
            BookmarksPage.AddKey => BookmarkForm(surface, nav, null),
            var key when BookmarksPage.EditOf(key) is { } name => BookmarkForm(surface, nav, name),
            _ => Missing("There is no such page on this tab."),
        };
    }

    private static Control Plan(RoutingSurface surface, PanelNavigator nav, D47.App.Voice.WaitSound? waitSound) =>
        surface is { Registry: { } registry, Plans: { } plans }
            ? new RoutePlanPage(
                registry,
                plans,
                nav,
                surface.Here,
                surface.JumpRange,
                () => surface.Commander?.Invoke()?.Carrier.StarSystem,
                surface.CarrierRoute,
                surface.PrefixNames,
                surface.SuggestionPause,
                waitSound,
                surface.SavedRoutes)
            : Missing("Plotting is not available on this surface.");

    private static Control Market(RoutingSurface surface, ColumnWidthMemory? columnWidths, ColumnArrangementMemory? columnArrangements, D47.App.Voice.WaitSound? waitSound) =>
        surface is { Registry: { } registry, Commodities: { } board }
            ? new RouteMarketPage(
                registry,
                board,
                Copy(surface),
                columnWidths,
                surface.Here,
                surface.SuggestionPause,
                surface.BodySearch,
                waitSound,
                columnArrangements)
            : Missing("Market lookups are not available on this surface.");

    private static Control BestCargo(RoutingSurface surface, PanelNavigator nav, ColumnWidthMemory? columnWidths, ColumnArrangementMemory? columnArrangements, D47.App.Voice.WaitSound? waitSound) =>
        surface is { Registry: { } registry, Cargo: { } board }
            ? new RouteBestCargoPage(
                registry,
                board,
                surface.Commander ?? (() => null),
                surface.Route,
                surface.Settings,
                nav.Roots(PanelTab.Astrometrics).Any(root => root.Key == TradeRoot)
                    ? () => nav.SelectRoot(PanelTab.Astrometrics, TradeRoot)
                    : null,
                surface.PrefixNames,
                surface.SuggestionPause,
                surface.OffDuty,
                columnWidths,
                Copy(surface),
                waitSound,
                columnArrangements)
            : Missing("Best cargo is not available on this surface.");

    private static Control Trade(RoutingSurface surface, PanelNavigator nav, D47.App.Voice.WaitSound? waitSound) =>
        surface is { Registry: { } registry, Plans: { } plans, Settings: { } settings }
            ? new RouteTradePage(
                registry,
                plans,
                nav,
                settings,
                waitSound)
            : Missing("The Trade route page is not available on this surface.");

    private static Control Bookmarks(RoutingSurface surface, PanelNavigator nav) =>
        surface is { Bookmarks: not null, Commander: not null }
            ? new BookmarksPage(surface, nav)
            : Missing("Bookmarks are not available on this surface.");

    private static Control BookmarkForm(RoutingSurface surface, PanelNavigator nav, string? editName)
    {
        if (surface is not { Bookmarks: { } store, Commander: { } commander })
        {
            return Missing("Bookmarks are not available on this surface.");
        }

        if (editName is null)
        {
            return new BookmarkFormPage(surface, nav, null);
        }

        var existing = store.For(commander()?.Identity.FrontierId ?? string.Empty)
            .FirstOrDefault(bookmark => string.Equals(bookmark.Name, editName, StringComparison.OrdinalIgnoreCase));

        return existing is null ? Missing("That bookmark is gone.") : new BookmarkFormPage(surface, nav, existing);
    }

    private static Control Saved(string id, RoutingSurface surface, PanelNavigator nav)
    {
        if (surface.SavedRoutes is not { } book || book.Get(id) is not { } saved)
        {
            return Missing("That saved route is gone.");
        }

        return new RoutePlanResultPage(saved.Plan, Copy(surface), nav: nav, saved: book, opened: saved);
    }

    private static Control Result(NavCrumb crumb, RoutingSurface surface, PanelNavigator nav, Action<RoutePlanKind>? showOnGalaxyMap, D47.App.Voice.WaitSound? waitSound, bool headset)
    {
        if (surface.Plans is not { } plans
            || !Enum.TryParse<RoutePlanKind>(crumb.Key[ResultPrefix.Length..], out var kind)
            || plans.Last(kind) is not { } plan)
        {
            // A plan can go away between the button being drawn and being pressed — the file is hand-editable
            // and another plot replaces what was there.
            return Missing("That plan is no longer here. Plot it again.");
        }

        var plotter = surface.Registry is { } registry
            ? new OutfittingPlotter(registry, plans, surface.Here)
            : null;

        return new RoutePlanResultPage(plan, Copy(surface), plans, surface.Here, surface.OffDuty, showOnGalaxyMap, plotter, waitSound, nav, surface.SavedRoutes, headset: headset);
    }

    /// <summary>Copying a system name, wherever one is drawn on this tab.</summary>
    internal static Func<string, Task<bool>>? Copy(RoutingSurface surface) =>
        surface.Clipboard is { } clipboard ? text => clipboard.SetTextAsync(text) : null;

    private static Control Missing(string why)
    {
        var text = RoutingKit.Prose(why, D47.App.Theming.TypeScale.Body);
        text.Margin = new Avalonia.Thickness(14);

        return text;
    }
}
