using Avalonia.Controls;
using D47.Core.Interface;
using D47.Core.Knowledge;

namespace D47.App.Panel;

/// <summary>The Astrometrics tab: Plan, Galaxy map, Bookmarks, Expeditions, Market, Best cargo, Trade route, On this body and Unsold data.</summary>
internal sealed class NavigationFurnishing(IPanelTabHost host, CarrierRouteRequest carrierRoute)
{
    private RouteProgressPage? _routeProgress;
    private BodyPage? _bodyPage;
    private UnsoldPage? _unsoldPage;
    private RoutePlanPage? _routePlan;
    private RouteTradePage? _routeTrade;
    private RoutePlanResultPage? _routeResult;
    private RouteBestCargoPage? _bestCargo;
    private RouteMarketPage? _market;
    private string? _marketAsked;
    private GalaxyMapPage? _galaxyMap;
    private BookmarksPage? _bookmarksPage;
    private RoutePlanKind? _planOnMap;
    private bool _expeditionOnMap;
    private string? _expeditionIdOnMap;
    private readonly ExpeditionMemory _expeditionMemory = new();
    private StarChartKind? _chartAsked;
    private GalaxyMapStar? _systemAsked;
    private bool _hasGalaxyMap;

    private static readonly RoutePlanKind[] PlanPageKinds = [RoutePlanKind.Jump, RoutePlanKind.Riches, RoutePlanKind.Exobiology, RoutePlanKind.Carrier];

    private RoutePlanBook? _book;
    private Func<DateTimeOffset> _now = () => DateTimeOffset.Now;
    private DateTimeOffset _runStart;
    private RoutePlanKind? _inPlay;
    private DateTimeOffset _inPlaySince = DateTimeOffset.MinValue;
    private GalaxyMapMini? _planStandIn;
    private string? _trailTop;

    private Func<D47.Core.Journal.NavRoute>? _routeState;
    private Func<string?>? _routeHere;
    private Func<string, string?>? _routeOffDuty;
    private Func<double?>? _routeRange;
    private D47.Core.Journal.NavRoute? _routeSeen;
    private string? _routeWhere;
    private string? _routeOffDutySeen;
    private double? _routeRangeSeen;

    /// <summary>Mini's reading of the Plan root; null until a host furnishes a plan book.</summary>
    public RouteMini? Mini { get; private set; }

    /// <summary>Mini's reading of the Galaxy map root; null until a host furnishes travels.</summary>
    public GalaxyMapMini? GalaxyMini { get; private set; }

    /// <summary>The control the mini panel draws for the Plan root: the plan in play, else Elite's plotted route.</summary>
    public Control? PlanRootMini => InPlay() is not null || _planStandIn is null ? Mini : _planStandIn;

    /// <summary>Raised when <see cref="PlanRootMini"/> may have changed; may come from any thread.</summary>
    public event Action? PlanRootMiniChanged;

    /// <summary>
    /// Gives this surface the Astrometrics tab (Phase 37): where the Commander is going. Progress is a level
    /// beside Plan rather than a root, and needs <paramref name="plan"/>.
    /// </summary>
    public void EnableRouting(
        RoutingSurface surface,
        bool plan = true,
        bool progress = true,
        bool market = true,
        bool bestCargo = true,
        bool trade = true,
        bool bookmarks = true,
        bool body = true,
        bool unsold = true,
        bool galaxyMap = true)
    {
        var roots = new List<NavCrumb>();

        surface = surface with { CarrierRoute = carrierRoute, BodySearch = () => host.BodySearch };

        if (plan)
        {
            roots.Add(new NavCrumb(RoutingPages.PlanRoot, "Plan")
            {
                Help = D47.Core.Capabilities.Builtin.RouteCapability.Id,
            });
        }

        // Second, after Plan (#1406).
        if (galaxyMap && surface.Travel is not null)
        {
            roots.Add(new NavCrumb(RoutingPages.GalaxyMapRoot, "Galaxy map")
            {
                Help = D47.Core.Capabilities.Builtin.RouteCapability.Id,
            });
        }

        // After Plan, because a bookmark is a place to plot to (#490).
        if (bookmarks && surface.Bookmarks is not null)
        {
            roots.Add(new NavCrumb(RoutingPages.BookmarksRoot, "Bookmarks")
            {
                Help = D47.Core.Capabilities.Builtin.BookmarksCapability.Id,
            });
        }

        if (surface is { Expeditions: not null, Commander: not null })
        {
            roots.Add(ExpeditionPages.RootCrumb);
        }

        // Last of the four, because it is the newest and because the three before it are the journey and this
        // is the errand (Phase 49).
        if (market && surface.Commodities is not null)
        {
            roots.Add(new NavCrumb(RoutingPages.MarketRoot, "Market")
            {
                Help = D47.Core.Capabilities.Builtin.GalaxyCapability.Id,
            });
        }

        // After Market, because it reads the market the Commander is docked at (#849).
        if (bestCargo && surface is { Cargo: not null, Registry: not null })
        {
            roots.Add(new NavCrumb(RoutingPages.BestCargoRoot, "Best cargo")
            {
                Help = D47.Core.Capabilities.Builtin.RouteCapability.Id,
            });
        }

        // After Market, because it is the newest (#311): its own saved hops, jumps and
        // switches, split out of the Plan page's Trade run card.
        if (trade && surface.Plans is not null && surface.Settings is not null)
        {
            roots.Add(new NavCrumb(RoutingPages.TradeRoot, "Trade route")
            {
                Help = D47.Core.Capabilities.Builtin.RouteCapability.Id,
            });
        }

        // After the existing roots (#555).
        if (body && surface.Commander is not null)
        {
            roots.Add(new NavCrumb(BodyPage.RootKey, "On this body")
            {
                Help = D47.Core.Capabilities.Builtin.ExobiologyCapability.Id,
            });
        }

        // After On this body (#556).
        if (unsold && surface.Commander is not null && (surface.Exobiology is not null || surface.Cartography is not null))
        {
            roots.Add(new NavCrumb(UnsoldPage.RootKey, "Unsold data")
            {
                Help = D47.Core.Capabilities.Builtin.ExobiologyCapability.Id,
            });
        }

        if (roots.Count == 0)
        {
            return;
        }

        _routeState = surface.Route;
        _routeHere = surface.Here;
        _routeOffDuty = surface.OffDuty;
        _routeRange = surface.JumpRange;

        // Mini's own reading of the Plan root, wherever there is a book to read it from (#197).
        if (surface.Plans is { } miniPlans)
        {
            _book = miniPlans;
            _now = surface.Now;
            _runStart = _now();
            Mini = new RouteMini(miniPlans, surface.Route, surface.Here, surface.OffDuty, InPlay, RoutingPages.Copy(surface));
        }

        _hasGalaxyMap = galaxyMap && surface.Travel is not null;

        if (galaxyMap && surface.Travel is not null)
        {
            var stored = surface.Plans;

            GalaxyMini = new GalaxyMapMini(
                surface.Commander ?? (() => null),
                surface.Route,
                surface.Here,
                surface.OffDuty,
                () => _planOnMap is { } kind ? stored?.Last(kind) : null);

            _planStandIn = new GalaxyMapMini(
                surface.Commander ?? (() => null),
                surface.Route,
                surface.Here,
                surface.OffDuty,
                () => null);
        }

        host.Furnish(
            PanelTab.Astrometrics,
            crumb =>
            {
                if (crumb.Key == BodyPage.RootKey && surface.Commander is { } commander)
                {
                    return _bodyPage = new BodyPage(commander, surface.Status, surface.WorthIfMapped, surface.OffDuty, surface.SurfaceMarks, surface.EarlierFinds, surface.Surveyed, surface.AskSurveyed);
                }

                if (crumb.Key == UnsoldPage.RootKey && surface.Commander is { } carrying)
                {
                    return _unsoldPage = new UnsoldPage(
                        carrying,
                        surface.Exobiology ?? (() => null),
                        surface.Cartography ?? (() => null),
                        surface.Registry);
                }

                if (crumb.Key == RoutingPages.GalaxyMapRoot && surface.Travel is { } travel)
                {
                    var galaxyPage = new GalaxyMapPage(
                        travel,
                        surface.Commander ?? (() => null),
                        surface.Route,
                        surface.Here,
                        surface.OffDuty,
                        surface.Now,
                        host.Headset,
                        surface.Bookmarks,
                        surface.Clipboard is { } clipboard ? text => clipboard.SetTextAsync(text) : null,
                        () => surface.Galaxy?.Invoke(),
                        surface.MapLookups,
                        surface.Plans,
                        _planOnMap,
                        surface.GalaxyLayers,
                        host.Prompts,
                        _chartAsked,
                        surface.Searches,
                        surface.Pins,
                        surface.Expeditions,
                        _expeditionOnMap,
                        _expeditionIdOnMap);

                    _chartAsked = null;

                    if (_systemAsked is { } system)
                    {
                        _systemAsked = null;
                        galaxyPage.ShowSystem(system);
                    }

                    galaxyPage.PlanChosen += kind => _planOnMap = kind;
                    galaxyPage.ExpeditionChosen += shown =>
                    {
                        _expeditionOnMap = shown;
                        _expeditionIdOnMap = shown ? galaxyPage.ChosenExpeditionId : null;
                    };
                    galaxyPage.BookmarkEditAsked += bookmark => host.Nav.Drill(PanelTab.Astrometrics, BookmarksPage.EditCrumb(bookmark));

                    // Taking the picker can rebuild the page before the choice reaches it.
                    galaxyPage.LayersChosen += kinds =>
                    {
                        if (_galaxyMap is { } shown && !ReferenceEquals(shown, galaxyPage))
                        {
                            shown.ChooseLayers(kinds);
                        }
                    };

                    return _galaxyMap = galaxyPage;
                }

                if (ExpeditionPages.Owns(crumb.Key))
                {
                    return ExpeditionPages.Build(
                        crumb,
                        surface,
                        host.Nav,
                        host.Headset,
                        _expeditionMemory,
                        galaxyMap && surface.Travel is not null ? id => ShowExpeditionOnGalaxyMap(id) : null);
                }

                var page = RoutingPages.Build(
                    crumb,
                    surface,
                    host.Nav,
                    host.Prompts,
                    host.ColumnWidths,
                    galaxyMap && surface.Travel is not null ? ShowOnGalaxyMap : null,
                    host.Model?.WaitSound,
                    host.ColumnArrangements,
                    host.Headset);

                // Held onto so the tick can redraw Progress and a plot made elsewhere can redraw Plan.
                _routeProgress = page as RouteProgressPage ?? _routeProgress;
                _routePlan = page as RoutePlanPage ?? _routePlan;
                _routeTrade = page as RouteTradePage ?? _routeTrade;
                _routeResult = page is RoutePlanResultPage { ViewOnly: false } live ? live : _routeResult;
                _bestCargo = page as RouteBestCargoPage ?? _bestCargo;
                _bookmarksPage = page as BookmarksPage ?? _bookmarksPage;

                if (page is RouteMarketPage marketPage)
                {
                    _market = marketPage;
                    RunMarketAsked();
                }

                return page;
            },
            [.. roots]);

        host.Nav.Changed += (_, _) => NavigationMoved();

        if (plan && progress)
        {
            host.Nav.Declare(RoutingPages.PlanRoot, RoutingPages.ProgressCrumb);
        }

        if (plan && surface.SavedRoutes is not null)
        {
            host.Nav.Declare(RoutingPages.PlanRoot, RoutingPages.SavedRoutesCrumb);
        }

        // Each launch opens Plan with Progress beside it; once the Commander leaves it, Plan stays alone.
        if (plan
            && progress
            && host.Nav.RootKeyOf(PanelTab.Astrometrics) == RoutingPages.PlanRoot
            && host.Nav.TrailOf(PanelTab.Astrometrics).Count == 1)
        {
            host.Nav.Drill(PanelTab.Astrometrics, RoutingPages.ProgressCrumb);
        }

        // A plot made anywhere - this tab's own button, or a spoken tool call - leaves the Plan page one
        // redraw out of date, because "Show most recent" is drawn from the book. Mini reads the same
        // book, so it moves with the same event.
        if (surface.Plans is { } plans)
        {
            plans.Changed += () =>
            {
                Replotted();
                _routePlan?.Refresh();
                _routeTrade?.Refresh();
                Mini?.Refresh();
                _routeResult?.Refresh();
            };
        }
    }

    private StoredRoutePlan? InPlay() => _inPlay is { } kind ? _book?.Last(kind) : null;

    /// <summary>Takes the newest Plan-page plan plotted or followed since this run began, when it is newer than the one in play.</summary>
    private void Replotted()
    {
        if (_book is not { } book)
        {
            return;
        }

        StoredRoutePlan? newest = null;

        foreach (var kind in PlanPageKinds)
        {
            if (book.Last(kind) is { } plan
                && plan.LiveSince >= _runStart
                && plan.LiveSince > _inPlaySince
                && (newest is null || plan.LiveSince > newest.LiveSince))
            {
                newest = plan;
            }
        }

        if (newest is not null)
        {
            _inPlay = newest.Kind;
            _inPlaySince = newest.LiveSince;
            Mini?.Refresh();
            PlanRootMiniChanged?.Invoke();
        }
    }

    /// <summary>A plan's result page coming to the top of the Astrometrics trail puts that plan in play.</summary>
    private void NavigationMoved()
    {
        var trail = host.Nav.TrailOf(PanelTab.Astrometrics);
        var top = trail.Count > 0 ? trail[^1].Key : null;

        if (top == _trailTop)
        {
            return;
        }

        _trailTop = top;

        if (top is not null
            && top.StartsWith(RoutingPages.ResultPrefix, StringComparison.Ordinal)
            && Enum.TryParse<RoutePlanKind>(top[RoutingPages.ResultPrefix.Length..], out var kind))
        {
            Opened(kind);
        }
    }

    private void Opened(RoutePlanKind kind)
    {
        if (!PlanPageKinds.Contains(kind) || _book?.Last(kind) is null)
        {
            return;
        }

        _inPlay = kind;
        _inPlaySince = _now();
        Mini?.Refresh();
        PlanRootMiniChanged?.Invoke();
    }

    /// <summary>Opens the Galaxy map root on the last plan of <paramref name="kind"/>.</summary>
    public void ShowOnGalaxyMap(RoutePlanKind kind)
    {
        _planOnMap = kind;
        host.Nav.Show(RoutingPages.GalaxyMapRoot);
        _galaxyMap?.ShowPlan(kind);
    }

    /// <summary>Opens the Galaxy map root on the expedition <paramref name="id"/>, or the active one for null.</summary>
    public void ShowExpeditionOnGalaxyMap(string? id = null)
    {
        _planOnMap = null;
        _expeditionOnMap = true;
        _expeditionIdOnMap = id;
        host.Nav.Show(RoutingPages.GalaxyMapRoot);
        _galaxyMap?.ShowExpedition(id);
    }

    /// <summary>Whether this surface has a Galaxy map page.</summary>
    public bool HasGalaxyMap => _hasGalaxyMap;

    /// <summary>Opens the Galaxy map root on this surface with <paramref name="system"/> centred and selected, once the page is built when it is not yet.</summary>
    public void ShowSystemOnGalaxyMap(GalaxyMapStar system)
    {
        _systemAsked = system;
        host.Nav.Show(RoutingPages.GalaxyMapRoot);

        if (_systemAsked is { } waiting && _galaxyMap is { } map)
        {
            _systemAsked = null;
            map.ShowSystem(waiting);
        }
    }

    /// <summary>Opens Navigation › Market with <paramref name="commodity"/> as the only tile and runs the search.</summary>
    public void OpenMarketFor(string commodity)
    {
        _marketAsked = commodity;
        host.Nav.Show(RoutingPages.MarketRoot);
        RunMarketAsked();
    }

    private void RunMarketAsked()
    {
        if (_marketAsked is { } commodity && _market is { } page)
        {
            _marketAsked = null;
            page.SearchFor(commodity);
        }
    }

    /// <summary>Adds <paramref name="kind"/> to the Galaxy map and fits the view to it, or to the map built next when none is built yet.</summary>
    public void ShowChart(StarChartKind kind)
    {
        if (_galaxyMap is { } map)
        {
            map.ShowChart(kind);
        }
        else
        {
            _chartAsked = kind;
        }
    }

    /// <summary>
    /// Redraws the route being flown, from the host's tick, and says whether anything on it moved — the
    /// headset serves a frame for a true and holds the last one for a false (#52).
    /// </summary>
    public bool Tick()
    {
        if (host.Tab != PanelTab.Astrometrics)
        {
            return false;
        }

        // On this body follows the game's position, so it ticks ahead of the route's guard.
        var body = _bodyPage is { } bodyPage && host.Nav.RootKeyOf(PanelTab.Astrometrics) == BodyPage.RootKey && bodyPage.Tick();
        body |= _unsoldPage is { } unsoldPage && host.Nav.RootKeyOf(PanelTab.Astrometrics) == UnsoldPage.RootKey && unsoldPage.Tick();
        body |= _bestCargo is { } cargo && host.Nav.RootKeyOf(PanelTab.Astrometrics) == RoutingPages.BestCargoRoot && cargo.Tick();
        body |= _galaxyMap is { } map && host.Nav.RootKeyOf(PanelTab.Astrometrics) == RoutingPages.GalaxyMapRoot && map.Tick();

        body |= _bookmarksPage is { } bookmarksPage && host.Nav.RootKeyOf(PanelTab.Astrometrics) == RoutingPages.BookmarksRoot && bookmarksPage.Tick();

        body |= GalaxyMini is { } mini && host.Nav.RootKeyOf(PanelTab.Astrometrics) == RoutingPages.GalaxyMapRoot && mini.Tick();

        body |= _planStandIn is { } standIn && host.Nav.RootKeyOf(PanelTab.Astrometrics) == RoutingPages.PlanRoot && InPlay() is null && standIn.Tick();

        var route = _routeState?.Invoke();
        var here = _routeHere?.Invoke();
        var offDuty = _routeOffDuty?.Invoke(OffDutyNote.Route);

        // And the ship's range, which the plan forms quote (#253), rounded to the two decimal places the placeholder
        // shows. It moves with the fuel aboard, so it changes all through a scoop.
        var range = _routeRange?.Invoke() is { } ly ? Math.Round(ly, 2) : (double?)null;

        var moved = !ReferenceEquals(route, _routeSeen)
            || !string.Equals(here, _routeWhere, StringComparison.Ordinal)
            || !string.Equals(offDuty, _routeOffDutySeen, StringComparison.Ordinal);

        if (!moved && Nullable.Equals(range, _routeRangeSeen))
        {
            return body;
        }

        _routeRangeSeen = range;

        // Only the plan forms quote the range; the route pages are left as they are.
        if (!moved)
        {
            _routePlan?.RefreshSupplied();
            return true;
        }

        _routeSeen = route;
        _routeWhere = here;
        _routeOffDutySeen = offDuty;

        // The progress page only where a host furnished one — the plan forms are furnished separately, and a
        // surface with one and not the other used to return before either.
        _routeProgress?.Refresh();

        // RefreshSupplied rather than Refresh: this fires on every jump, and rebuilding the page then would
        // throw away a half-typed destination.
        _routePlan?.RefreshSupplied();

        // The mark on mini's waypoint list is read from the same route and position (#197).
        Mini?.Refresh();

        // The plan's reached stop moves on the same arrival that moves the route and position, so it rides
        // this same guard (#200).
        _routeResult?.Refresh();

        return true;
    }

}
