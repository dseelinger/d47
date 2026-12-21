﻿using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using D47.App.Controls;
using D47.App.Theming;
using D47.Core.Conversation;
using D47.Core.Journal;
using D47.Core.Knowledge;
using Keys = Avalonia.Input.Key;

namespace D47.App.Panel;

/// <summary>
/// The Astrometrics tab's Galaxy map (#1406): where the Commander has been, where they are and the route Elite
/// plotted, over Elite's regions. Every control is a button or a checkbox, so each one is pressed by a tap on the big panel.
/// </summary>
public sealed partial class GalaxyMapPage : UserControl
{
    public const double WindowMapHeight = 560;
    public const double PanelMapHeight = 376;
    public const double SwitchRail = 152;
    public const double PadRail = 136;
    private const double LegendBand = 24;
    private const double PlanBand = 44;

    public const string Reading = "Reading your earlier journals. The jumps from this session are drawn now.";
    public const string NoTravels = "No travels to draw yet. Your jumps show here as you make them.";
    public const string StopsHidden = "Zoom to 6,400 ly to see the route's stops.";
    public const string EngineersHidden = "Zoom to 6,400 ly to see the engineers.";
    public const string StopsAndEngineersHidden = "Zoom to 6,400 ly to see the route's stops and the engineers.";
    public const string ExobiologyFewer = "Exobiology species known: fewer";
    public const string ExobiologyMore = "more";
    public const string StarsFewer = "Stars estimated: fewer";
    public const string StarsFewerShort = "Stars: fewer";
    public const string ReportedAsOf = "Systems reported as of";
    public const string ReportedAsOfShort = "Reported as of";
    public const string ReportedFewer = ": fewer";
    public const string NotVisited = "not visited";
    public const string YouAreHere = "You are here";
    public const string CentreHere = "Centre here";
    public const string Bookmark = "Bookmark";
    public const string ClearSelection = "Clear selection";
    public const string LayersKey = "galaxy-map-layers";
    public const string LayersHelp = "Choose what the galaxy map draws. A layer you take off is not drawn and leaves the rail.";

    private const int MostNamed = 3;

    private const int Galaxy = 0;
    private const int Here = 1;
    private const int RouteFraming = 2;

    private const int ThirtyDays = 0;
    private const int OneYear = 1;
    private const int All = 2;

    private static readonly double Closest = 100;
    private static readonly double Widest = 102_400;

    private static readonly RouteStar[] KeyOrder = [RouteStar.Neutron, RouteStar.WhiteDwarf, RouteStar.BlackHole, RouteStar.NoFuel, RouteStar.Scoopable, RouteStar.Unknown, RouteStar.Plain];

    private readonly Func<TravelLog?> _travel;
    private readonly Func<CommanderGameState?> _commander;
    private readonly Func<NavRoute> _route;
    private readonly Func<string?> _here;
    private readonly Func<string, string?>? _offDuty;
    private readonly Func<DateTimeOffset> _now;
    private readonly bool _headset;
    private readonly BookmarkStore? _bookmarks;
    private readonly Func<string, Task<bool>>? _copy;
    private readonly Func<IGalaxyService?> _galaxy;
    private readonly GalaxyMapLookups _lookups;
    private readonly RoutePlanBook? _plans;
    private GalaxyMapLayers _layers;
    private readonly GalaxyMapLayersMemory? _memory;
    private readonly PanelPrompts? _prompts;
    private readonly GalaxySearchBoard? _searches;
    private readonly PinStore? _pins;

    private readonly GalaxyMapView _map = new();
    private readonly Segment _framing = new() { ItemsSource = ["Galaxy", "Here", "Route"] };
    private readonly Segment _range = new() { ItemsSource = ["30 days", "1 year", "All"], SelectedIndex = All };
    private readonly CheckBox _travels = Marked(StarChartKind.Travels, _ => TravelsDrawing);
    private readonly CheckBox _routeShown = Marked(StarChartKind.Route, _ => RouteDrawing);
    private readonly CheckBox _regions = Marked(StarChartKind.Regions, _ => RegionsDrawing);
    private readonly CheckBox _exobiology = Marked(StarChartKind.Exobiology, _ => ExobiologyDrawing);
    private readonly CheckBox _starDensity = Marked(StarChartKind.StarDensity, _ => StarDensityDrawing);
    private readonly CheckBox _reportedSystems = Marked(StarChartKind.ReportedSystems, _ => ReportedSystemsDrawing);
    private readonly CheckBox _engineers;
    private readonly CheckBox _bookmarkMarks;
    private readonly CheckBox _pinMarks;
    private readonly CheckBox _carrierMark;
    private readonly CheckBox _shipMarks;
    private readonly CheckBox _unvisited;
    private readonly CheckBox _beacons;
    private readonly CheckBox _guardianSites;
    private readonly CheckBox _farming;
    private readonly CheckBox _missions;
    private readonly CheckBox _firstDiscovered;
    private readonly CheckBox _deaths;
    private readonly CheckBox _systemsSearch;
    private readonly CheckBox _stationsSearch;
    private readonly CheckBox _bodiesSearch;
    private readonly CheckBox _signalsSearch;
    private readonly CheckBox _outfittingSearch;
    private readonly CheckBox _raresSearch;
    private readonly Button _layersTile = Press(string.Empty, SwitchRail);
    private readonly StackPanel _rail = new() { Spacing = 2 };
    private int _railPage;
    private bool _choosing;
    private readonly Button _zoomIn = Tile("+", "Zoom in", 20);
    private readonly Button _zoomOut = Tile("−", "Zoom out", 20);
    private readonly Button _turnLeft = Drawn("Turn anticlockwise", "M11 18.5 A6.5 6.5 0 1 0 4.5 11", "M1.5 10.5 h6 l-3 4.5 z");
    private readonly Button _turnRight = Drawn("Turn clockwise", "M11 18.5 A6.5 6.5 0 1 1 17.5 11", "M14.5 10.5 h6 l-3 4.5 z");
    private readonly Button _tiltUp = Drawn("Tilt up", "M3 18 H20 M3 18 L13.3 5.7 M15.9 16.6 A13 13 0 0 0 14.5 11.9", "M12.5 8.9 L16.8 10.7 L12.2 13.1 Z");
    private readonly Button _tiltDown = Drawn("Tilt down", "M3 18 H20 M3 18 L13.3 5.7 M12 8.7 A13 13 0 0 1 14.9 12.7", "M16.1 16.1 L17.3 11.7 L12.5 13.8 Z");
    private readonly Button _topDown = Drawn("Top down", "M5 5 h12 v12 H5 z", "M9.5 9.5 h3 v3 h-3 z");
    private readonly TextBlock _system = Chrome(TypeScale.ControlLarge, ThemeManager.CyanKey);
    private readonly ContentControl _systemCopy = new() { VerticalAlignment = VerticalAlignment.Center, IsVisible = false };
    private readonly TextBlock _dot = Chrome(TypeScale.ControlLarge, ThemeManager.Grey2Key);
    private readonly TextBlock _region = RoutingKit.Tag(string.Empty, ThemeManager.GreyKey);
    private readonly TextBlock _note = RoutingKit.Prose(string.Empty);
    private readonly TextBlock _counts = RoutingKit.Prose(string.Empty);
    private readonly TextBlock _unplaced = RoutingKit.Prose(string.Empty);
    private readonly StackPanel _stripKinds = new() { Orientation = Orientation.Horizontal, Spacing = 18, Height = 20 };
    private readonly TextBlock _stripName = Chrome(14, ThemeManager.AKey);
    private Button? _stripLink;
    private Button? _systemLink;
    private string? _stripSystem;
    private string? _hereName;
    private readonly TextBlock _stripFacts = RoutingKit.Ink(string.Empty, 13, ThemeManager.GreyKey);
    private readonly TextBlock _stripResult = RoutingKit.Ink(string.Empty, 13, ThemeManager.GreyKey);
    private readonly ContentControl _copyHolder = new();
    private readonly Button _centre = Press(CentreHere, 120);
    private readonly Button _bookmark = Press(Bookmark, 112);
    private readonly Button _clear = Press("✕", TypeScale.MinimumTarget);
    private readonly Button _plotted = Press("Plotted route", 130);
    private readonly TextBlock _planKindWord = Chrome(TypeScale.MetaSmall, ThemeManager.GreyKey);
    private readonly TextBlock _planHeadline = Chrome(14, ThemeManager.WhiteKey);
    private Border? _planBand;
    private double _mapWidth;
    private readonly Border _strip = new() { IsVisible = false, Height = TypeScale.MinimumTarget };
    private Control[] _replaced = [];
    private Border? _legendOverlay;
    private Control? _mark;
    private bool _stripCurrent;
    private string? _stripFor;
    private IReadOnlyList<GalaxyMapMark> _placed = [];
    private Placement _placement = new([], []);
    private bool _stripUnvisited;
    private bool _unvisitedWanted = true;
    private bool _settingUnvisited;
    private readonly NearbyAsking _asking = new();
    private string? _current;
    private readonly WrapPanel _legend = new() { Orientation = Orientation.Horizontal, ItemSpacing = 14, LineSpacing = 4 };

    private IReadOnlyList<StarPosition> _routePoints = [];
    private StarPosition? _position;
    private object? _seen;
    private RoutePlanKind? _planKind;
    private RoutePlanKind? _planDrawn;
    private bool _expeditionAsked;
    private string? _expeditionId;
    private Expedition? _expeditionDrawn;
    private Expedition? _expeditionSeen;
    private readonly ExpeditionBook? _expeditions;
    private StoredRoutePlan? _planSeen;

    public GalaxyMapPage(
        Func<TravelLog?> travel,
        Func<CommanderGameState?> commander,
        Func<NavRoute> route,
        Func<string?> here,
        Func<string, string?>? offDuty,
        Func<DateTimeOffset> now,
        bool headset,
        BookmarkStore? bookmarks = null,
        Func<string, Task<bool>>? copy = null,
        Func<IGalaxyService?>? galaxy = null,
        GalaxyMapLookups? lookups = null,
        RoutePlanBook? plans = null,
        RoutePlanKind? plan = null,
        GalaxyMapLayersMemory? layers = null,
        PanelPrompts? prompts = null,
        StarChartKind? chart = null,
        GalaxySearchBoard? searches = null,
        PinStore? pins = null,
        ExpeditionBook? expeditions = null,
        bool expedition = false,
        string? expeditionId = null)
    {
        _travel = travel;
        _commander = commander;
        _route = route;
        _here = here;
        _offDuty = offDuty;
        _now = now;
        _headset = headset;
        _bookmarks = bookmarks;
        _copy = copy;
        _galaxy = galaxy ?? (() => null);
        _lookups = lookups ?? new GalaxyMapLookups();
        _plans = plans;
        _planKind = plan;
        _expeditions = expeditions;
        _expeditionAsked = expedition;
        _expeditionId = expeditionId;
        _memory = layers;
        _prompts = prompts;
        _searches = searches;
        _pins = pins;
        _layers = layers?.Read() ?? new GalaxyMapLayers();

        _engineers = Marked(StarChartKind.Engineers, live => MarkDrawing(GalaxyMapMarkKind.Engineer, live));
        _bookmarkMarks = Marked(StarChartKind.Bookmarks, live => MarkDrawing(GalaxyMapMarkKind.Bookmark, live));
        _pinMarks = Marked(StarChartKind.Pins, live => MarkDrawing(GalaxyMapMarkKind.Pin, live));
        _carrierMark = Marked(StarChartKind.Carrier, live => MarkDrawing(GalaxyMapMarkKind.Carrier, live));
        _shipMarks = Marked(StarChartKind.Ships, live => MarkDrawing(GalaxyMapMarkKind.Ships, live));
        _unvisited = Marked(StarChartKind.Unvisited, UnvisitedDrawing);
        _beacons = Marked(StarChartKind.GuardianBeacons, live => MarkDrawing(GalaxyMapMarkKind.GuardianBeacon, live));
        _guardianSites = Marked(StarChartKind.GuardianSites, live => MarkDrawing(GalaxyMapMarkKind.GuardianSite, live));
        _farming = Marked(StarChartKind.FarmingSites, live => MarkDrawing(GalaxyMapMarkKind.FarmingSite, live));
        _missions = Marked(StarChartKind.MissionDestinations, live => MarkDrawing(GalaxyMapMarkKind.Mission, live));
        _firstDiscovered = Marked(StarChartKind.FirstDiscovered, live => MarkDrawing(GalaxyMapMarkKind.FirstDiscovery, live));
        _deaths = Marked(StarChartKind.Deaths, live => MarkDrawing(GalaxyMapMarkKind.Death, live));
        _systemsSearch = Marked(StarChartKind.SystemsSearch, live => MarkDrawing(GalaxyMapMarkKind.SystemResult, live));
        _stationsSearch = Marked(StarChartKind.StationsSearch, live => MarkDrawing(GalaxyMapMarkKind.StationResult, live));
        _bodiesSearch = Marked(StarChartKind.BodiesSearch, live => MarkDrawing(GalaxyMapMarkKind.BodyResult, live));
        _signalsSearch = Marked(StarChartKind.SignalsSearch, live => MarkDrawing(GalaxyMapMarkKind.SignalResult, live));
        _outfittingSearch = Marked(StarChartKind.OutfittingSearch, live => MarkDrawing(GalaxyMapMarkKind.OutfittingResult, live));
        _raresSearch = Marked(StarChartKind.RaresSearch, live => MarkDrawing(GalaxyMapMarkKind.RaresResult, live));

        _unvisitedWanted = _layers.Ticked(StarChartKind.Unvisited);
        _range.SelectedIndex = _layers.Range;

        foreach (var (kind, box) in Boxes())
        {
            box.IsChecked = _layers.Ticked(kind);
        }

        BuildStrip();
        BuildPinRow();
        Rail();

        _counts.MaxWidth = double.PositiveInfinity;
        _unplaced.MaxWidth = double.PositiveInfinity;
        _unplaced.IsVisible = false;
        _note.MaxWidth = double.PositiveInfinity;
        _note.TextWrapping = TextWrapping.NoWrap;
        _note.TextTrimming = TextTrimming.CharacterEllipsis;
        _dot.Text = "·";
        _region.FontWeight = FontWeight.Medium;

        Content = _headset ? PanelLayout() : WindowLayout();

        _framing.SelectionChanged += (_, _) => Frame(_framing.SelectedIndex);
        _range.SelectionChanged += (_, _) =>
        {
            _layers.Range = _range.SelectedIndex;
            _memory?.Write(_layers);
            Refresh();
        };

        foreach (var (kind, box) in Boxes())
        {
            box.IsCheckedChanged += (_, _) => LayerChanged(kind, box);
        }
        _zoomIn.Click += (_, _) => Step(view => view.ZoomIn());
        _zoomOut.Click += (_, _) => Step(view => view.ZoomOut());
        _turnLeft.Click += (_, _) => Step(view => view.Turned(-1));
        _turnRight.Click += (_, _) => Step(view => view.Turned(1));
        _tiltUp.Click += (_, _) => Step(view => view.Tilted(1));
        _tiltDown.Click += (_, _) => Step(view => view.Tilted(-1));
        _topDown.Click += (_, _) => Step(TopDown);
        _map.ViewportChanged += _ => Moved();
        _map.Focusable = !_headset;
        _map.KeyDown += OnMapKeyDown;
        _map.PointerPressed += (_, _) => _map.Focus();
        _map.Picked += star =>
        {
            if (star is not null && !_pinSearching)
            {
                ClearPinRow();
            }
        };
        _map.Picked += Strip;
        _clear.Click += (_, _) => _map.Clear();
        _plotted.Click += (_, _) => ShowPlan(null);
        _layersTile.Click += (_, _) => OpenLayers();
        _centre.Click += (_, _) => CentreOnSelected();
        _bookmark.Click += (_, _) => BookmarkSelected();
        _map.Redrawn += Legend;

        if (!_headset)
        {
            _map.MenuAsked += OpenMenu;
            AddHandler(PointerPressedEvent, (_, e) => CloseMenuOutside(e), Avalonia.Interactivity.RoutingStrategies.Tunnel, handledEventsToo: true);
        }

        Refresh();

        _framing.SelectedIndex = _planDrawn is not null || _expeditionDrawn is not null ? RouteFraming : _position is null ? Galaxy : Here;
        Frame(_framing.SelectedIndex);

        if (chart is { } asked)
        {
            ShowChart(asked);
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);

        if (_bookmarks is not null)
        {
            _bookmarks.Changed += OnBookmarksChanged;
        }

        if (_searches is not null)
        {
            _searches.Posted += OnSearchAnswered;
            _searches.Extended += OnSearchAnswered;
        }

        if (_pins is not null)
        {
            _pins.Changed += OnPinsChanged;
        }

        if (_expeditions is not null)
        {
            _expeditions.Changed += OnExpeditionsChanged;
        }

        Open();

        if (!_headset)
        {
            Dispatcher.UIThread.Post(() => _map.Focus());
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);

        _asking.Closed();

        if (_bookmarks is not null)
        {
            _bookmarks.Changed -= OnBookmarksChanged;
        }

        if (_searches is not null)
        {
            _searches.Posted -= OnSearchAnswered;
            _searches.Extended -= OnSearchAnswered;
        }

        if (_pins is not null)
        {
            _pins.Changed -= OnPinsChanged;
        }

        if (_expeditions is not null)
        {
            _expeditions.Changed -= OnExpeditionsChanged;
        }

        CloseMenu();
    }

    private void OnExpeditionsChanged()
    {
        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(OnExpeditionsChanged);
            return;
        }

        if (_expeditionAsked)
        {
            Refresh();
        }
    }

    private void OnSearchAnswered(GalaxySearchKind kind) => OnBookmarksChanged();

    private void OnBookmarksChanged()
    {
        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(OnBookmarksChanged);
            return;
        }

        // Another surface put Bookmarks on the map; this one follows.
        if (_memory is { } memory && !_layers.Ticked(StarChartKind.Bookmarks) && memory.Read().Ticked(StarChartKind.Bookmarks))
        {
            TickLayer(StarChartKind.Bookmarks);
            return;
        }

        Refresh();
    }

    /// <summary>Draws the shown Commander's last plan of <paramref name="kind"/> in place of the plotted route, or the plotted route for null.</summary>
    public void ShowPlan(RoutePlanKind? kind)
    {
        _planKind = kind;
        _expeditionAsked = false;
        _expeditionId = null;
        PlanChosen?.Invoke(kind);
        ExpeditionChosen?.Invoke(false);
        Refresh();

        if (_routePoints.Count >= 2 && (kind is null || _planDrawn is not null))
        {
            _framing.SelectedIndex = RouteFraming;
            Frame(RouteFraming);
        }
    }

    /// <summary>
    /// Draws the shown Commander's expedition <paramref name="id"/>, or the active one for null, in place of the plotted
    /// route; the plotted route when there is none.
    /// </summary>
    public void ShowExpedition(string? id = null)
    {
        _expeditionId = id;

        if (ExpeditionOf(id) is null)
        {
            ShowPlan(null);

            return;
        }

        _planKind = null;
        _expeditionAsked = true;
        PlanChosen?.Invoke(null);
        ExpeditionChosen?.Invoke(true);
        Refresh();

        if (_expeditionDrawn is not null && _routePoints.Count >= 2)
        {
            _framing.SelectedIndex = RouteFraming;
            Frame(RouteFraming);
        }
    }

    /// <summary>Raised with true when an expedition is chosen and false when a plan or the plotted route is.</summary>
    public event Action<bool>? ExpeditionChosen;

    /// <summary>The id of the expedition asked for, or null for the active one.</summary>
    internal string? ChosenExpeditionId => _expeditionId;

    /// <summary>Raised by <see cref="ShowPlan"/> with the kind chosen, or null for the plotted route.</summary>
    public event Action<RoutePlanKind?>? PlanChosen;

    internal static string PlanKindWord(RoutePlanKind kind) => kind switch
    {
        RoutePlanKind.Jump => "Jump",
        RoutePlanKind.Riches => "Road to Riches",
        RoutePlanKind.Trade => "Trade",
        RoutePlanKind.Exobiology => "Exobiology",
        RoutePlanKind.Outfitting => "Outfitting",
        _ => "Carrier",
    };

    private void DrawPlanBand(StoredRoutePlan? chosen, Expedition? expedition)
    {
        if (_planBand is null)
        {
            return;
        }

        var shown = (_planDrawn is not null && chosen is not null) || expedition is not null;
        _planBand.IsVisible = shown;

        if (!shown)
        {
            return;
        }

        if (expedition is not null)
        {
            _planKindWord.Text = "EXPEDITION:";
            _planHeadline.Text = expedition.Name;
        }
        else
        {
            var word = PlanKindWord(_planDrawn!.Value);
            _planKindWord.Text = $"{word} plan:".ToUpperInvariant();
            _planHeadline.Text = chosen!.Headline;
        }

        FitHeadline();
    }

    private void FitHeadline()
    {
        _planKindWord.Measure(Size.Infinity);
        _planHeadline.MaxWidth = Math.Max(0, _mapWidth - 12 - 16 - _planKindWord.DesiredSize.Width - _plotted.Width);
    }

    private GalaxyViewport? BelowPlanBand(GalaxyViewport? view)
    {
        if (view is null || _planBand is not { IsVisible: true })
        {
            return view;
        }

        var side = Math.Min(_map.Bounds.Width, _map.Bounds.Height);
        side = side > 0 ? side : _headset ? PanelMapHeight : WindowMapHeight;

        return view.Dragged(0, PlanBand / 2, side, side);
    }

    private Expedition? ChosenExpedition() => _expeditionAsked ? ExpeditionOf(_expeditionId) : null;

    private Expedition? ExpeditionOf(string? id) =>
        (id is null ? null : _expeditions?.Get(id)) ?? _expeditions?.Active();

    private StoredRoutePlan? ChosenPlan() => _planKind is { } kind ? _plans?.Last(kind) : null;

    /// <summary>Redraws when the Commander, their travels, their position or the route has moved; true when it did.</summary>
    public bool Tick()
    {
        var offDuty = _offDuty?.Invoke(OffDutyNote.Position);

        if (Equals(Key(_travel(), _commander(), offDuty), _seen)
            && (offDuty is not null || (ReferenceEquals(ChosenPlan(), _planSeen) && ReferenceEquals(ChosenExpedition(), _expeditionSeen))))
        {
            return false;
        }

        Refresh();

        return true;
    }

    /// <summary>
    /// What a redraw depends on: the Commander, the route, where they are, the backfill and the galaxy search answers;
    /// and their step count once the backfill has finished, so the files it folds do not each redraw the map.
    /// </summary>
    private object Key(TravelLog? log, CommanderGameState? commander, string? offDuty)
    {
        var fid = commander?.Identity.FrontierId ?? string.Empty;
        var folded = log?.HistoryFolded ?? true;

        return (fid, folded ? log?.Count(fid) ?? 0 : -1, folded ? log?.DeathCount(fid) ?? 0 : -1, folded ? log?.FirstDiscoveryCount(fid) ?? 0 : -1, folded, _route(), _here(), commander?.Location.StarPos, offDuty, commander?.Carrier.StarSystem, commander?.Fleet, commander?.Missions, _galaxy() is not null, _lookups.Generation);
    }

    /// <summary>Rebuilds what the map draws and the lines under it, keeping the viewport.</summary>
    public void Refresh()
    {
        var log = _travel();
        var commander = _commander();
        var fid = commander?.Identity.FrontierId ?? string.Empty;
        var offDuty = _offDuty?.Invoke(OffDutyNote.Position);

        _seen = Key(log, commander, offDuty);

        var steps = log is null || fid.Length == 0 ? [] : log.Steps(fid);
        var travels = TravelPicture.Of(steps, Since());
        var here = offDuty is null ? _here() : null;
        var route = offDuty is null ? _route() : NavRoute.None;
        var expedition = offDuty is null ? ChosenExpedition() : null;
        var chosen = offDuty is null && expedition is null ? ChosenPlan() : null;
        var planStops = expedition is not null ? RouteMapStop.From(expedition) : chosen is null ? null : RouteMapStop.From(chosen);
        var planned = planStops is not null && planStops.Count(stop => stop.Position is not null) >= 2;
        var stops = planned ? planStops! : route.IsPlotted ? RouteMapStop.From(route) : [];

        _planSeen = chosen;
        _expeditionSeen = expedition;
        _expeditionDrawn = planned ? expedition : null;
        _planDrawn = planned && expedition is null ? _planKind : null;
        DrawPlanBand(chosen, _expeditionDrawn);

        _current = here;
        _position = offDuty is null ? commander?.Location.StarPos : null;
        _routePoints = [.. stops.Where(stop => stop.Position is not null).Select(stop => stop.Position!.Value)];

        var hasRoute = _routePoints.Count >= 2;

        _framing.SetOptionEnabled(Here, _position is not null);
        _framing.SetOptionEnabled(RouteFraming, hasRoute);

        if ((_framing.SelectedIndex == Here && _position is null) || (_framing.SelectedIndex == RouteFraming && !hasRoute))
        {
            _framing.SelectedIndex = -1;
        }

        var galaxy = _galaxy();

        AskAround(here, galaxy);
        EnableUnvisited(galaxy is not null && offDuty is null);

        var placement = _placement = Place(log, commander, fid, offDuty is not null, galaxy is not null);
        var unvisited = Shows(StarChartKind.Unvisited) ? Unvisited(steps, here) : [];

        _placed = placement.Marks;
        _carrierMark.IsEnabled = offDuty is null;

        _map.Show(new GalaxyMapScene(
            Shows(StarChartKind.Regions),
            Shows(StarChartKind.Travels) ? travels : null,
            Shows(StarChartKind.Route) && hasRoute ? stops : null,
            planned ? (expedition is not null ? RouteMapStop.ReachedIndex(expedition) : RouteMapStop.ReachedIndex(chosen!)) : RouteProgress.For(route, here).Index,
            _position,
            here,
            Named(steps, Since()),
            placement.Marks,
            unvisited,
            Shows(StarChartKind.Exobiology),
            Shows(StarChartKind.StarDensity),
            Shows(StarChartKind.ReportedSystems)));

        Strip(_map.Selected);

        Where(offDuty, here);
        Counts(log, steps.Count, travels);
        Unplaced(placement, galaxy is not null);
        Zoom();
    }

    /// <summary>The page being shown: asks for the stars around the Commander and the positions the map is missing.</summary>
    private void Open()
    {
        _asking.Opened();

        Refresh();

        if (_galaxy() is { } galaxy)
        {
            var missing = _placement.Unplaced
                .Select(item => item.System)
                .Concat((_placement.Searches ?? []).SelectMany(search => search.ToLookUp ?? []))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Order(StringComparer.OrdinalIgnoreCase);

            _lookups.AskPositions(galaxy, missing);
            Refresh();
        }
    }

    /// <summary>Asks for the systems nearest the Commander once per opening and arrival, while Unvisited is wanted.</summary>
    private void AskAround(string? here, IGalaxyService? galaxy)
    {
        if (_asking.Ask(here, galaxy is not null, _unvisitedWanted) && here is not null && galaxy is not null)
        {
            _lookups.AskNearby(galaxy, here);
        }
    }

    private IEnumerable<(StarChartKind Kind, CheckBox Box)> Boxes() =>
    [
        (StarChartKind.Travels, _travels),
        (StarChartKind.Route, _routeShown),
        (StarChartKind.Regions, _regions),
        (StarChartKind.Engineers, _engineers),
        (StarChartKind.Bookmarks, _bookmarkMarks),
        (StarChartKind.Pins, _pinMarks),
        (StarChartKind.Carrier, _carrierMark),
        (StarChartKind.Ships, _shipMarks),
        (StarChartKind.Unvisited, _unvisited),
        (StarChartKind.GuardianBeacons, _beacons),
        (StarChartKind.GuardianSites, _guardianSites),
        (StarChartKind.FarmingSites, _farming),
        (StarChartKind.Exobiology, _exobiology),
        (StarChartKind.StarDensity, _starDensity),
        (StarChartKind.ReportedSystems, _reportedSystems),
        (StarChartKind.MissionDestinations, _missions),
        (StarChartKind.FirstDiscovered, _firstDiscovered),
        (StarChartKind.Deaths, _deaths),
        (StarChartKind.SystemsSearch, _systemsSearch),
        (StarChartKind.StationsSearch, _stationsSearch),
        (StarChartKind.BodiesSearch, _bodiesSearch),
        (StarChartKind.SignalsSearch, _signalsSearch),
        (StarChartKind.OutfittingSearch, _outfittingSearch),
        (StarChartKind.RaresSearch, _raresSearch),
    ];

    /// <summary>Whether <paramref name="kind"/> is on the map and its switch is ticked.</summary>
    private bool Shows(StarChartKind kind) => _layers.OnMap.Contains(kind) && Boxes().First(pair => pair.Kind == kind).Box.IsChecked == true;

    /// <summary>Saves a switch the Commander moved, then redraws.</summary>
    private void LayerChanged(StarChartKind kind, CheckBox box)
    {
        if (_choosing)
        {
            return;
        }

        if (kind == StarChartKind.Unvisited)
        {
            if (_settingUnvisited)
            {
                return;
            }

            _unvisitedWanted = box.IsChecked == true;
            _asking.Forget();
        }

        _layers.Tick(kind, box.IsChecked == true);
        _memory?.Write(_layers);
        Refresh();
    }

    /// <summary>Opens the Layers picker: every kind by group, the ones on the map ticked.</summary>
    private void OpenLayers()
    {
        _prompts?.Pick(
            LayersKey,
            "Layers",
            new PickerRequest
            {
                Prompt = "Layers",
                Help = LayersHelp,
                Choices = [.. StarCharts.All.Select(kind => kind.ToString())],
                Describe = value => StarCharts.Info(Enum.Parse<StarChartKind>(value)).Title,
                Several = true,
                CurrentSeveral = [.. _layers.OnMap.Select(kind => kind.ToString())],
                GroupOf = value => StarCharts.Info(Enum.Parse<StarChartKind>(value)).Group,
                SwatchOf = value => Swatch(Enum.Parse<StarChartKind>(value)),
            },
            result =>
            {
                var kinds = (result.Values ?? []).Select(Enum.Parse<StarChartKind>).ToList();
                ChooseLayers(kinds);
                LayersChosen?.Invoke(kinds);
            });
    }

    /// <summary>Raised when the Layers picker is taken, with the kinds chosen.</summary>
    public event Action<IReadOnlyList<StarChartKind>>? LayersChosen;

    /// <summary>
    /// Raised by <see cref="ChooseLayers"/> for each kind it put on the map (true) or took off it (false), against the layers last
    /// saved by any surface; not for a kind ticked or unticked that stays on the map.
    /// </summary>
    public event Action<StarChartKind, bool>? LayerMoved;

    /// <summary>Puts exactly <paramref name="kinds"/> on the map, saves them, and redraws the rail and the map.</summary>
    public void ChooseLayers(IEnumerable<StarChartKind> kinds)
    {
        var before = _layers.OnMap;
        var saved = _memory?.Read().OnMap ?? before;

        _layers.Choose(kinds);
        _memory?.Write(_layers);

        foreach (var kind in _layers.OnMap.Where(kind => !saved.Contains(kind)))
        {
            LayerMoved?.Invoke(kind, true);
        }

        foreach (var kind in saved.Where(kind => !_layers.OnMap.Contains(kind)))
        {
            LayerMoved?.Invoke(kind, false);
        }

        var added = _layers.OnMap.Where(kind => !before.Contains(kind)).Select(kind => (int?)_layers.OnMap.ToList().IndexOf(kind)).FirstOrDefault();

        if (added is { } index)
        {
            _railPage = GalaxyMapRailPages.PageOf(_layers.OnMap.Count, index);
        }

        var wanted = _layers.Ticked(StarChartKind.Unvisited);

        if (wanted != _unvisitedWanted)
        {
            _unvisitedWanted = wanted;
            _asking.Forget();
        }

        _choosing = true;

        foreach (var (kind, box) in Boxes().Where(pair => pair.Kind != StarChartKind.Unvisited))
        {
            box.IsChecked = _layers.Ticked(kind);
        }

        _choosing = false;

        Rail();
        Refresh();
    }

    /// <summary>
    /// Puts <paramref name="kind"/> on the map ticked, leaving the other layers as last saved by any surface, turns the
    /// rail to it and fits the view to its systems at the same heading and tilt, or to the whole galaxy for an area.
    /// </summary>
    public void ShowChart(StarChartKind kind)
    {
        if (_memory is not null)
        {
            _layers = _memory.Read();
            _range.SelectedIndex = _layers.Range;
        }

        _layers.Tick(kind, true);
        ChooseLayers([.. _layers.OnMap, kind]);

        _railPage = GalaxyMapRailPages.PageOf(_layers.OnMap.Count, _layers.OnMap.ToList().IndexOf(kind));
        Rail();

        if (StarCharts.Info(kind).Shape == StarChartShape.Area)
        {
            _framing.SelectedIndex = Galaxy;
            Frame(Galaxy);
            return;
        }

        var now = _map.Viewport;

        if (GalaxyViewport.Fitting(ChartPoints(kind), now.Heading, now.Tilt) is { } fitted)
        {
            _map.View(fitted);
            Moved();
        }
    }

    /// <summary>Centres the view on <paramref name="system"/> at the zoom, heading and tilt it has, and selects it.</summary>
    public void ShowSystem(GalaxyMapStar system)
    {
        Step(view => view with { CentreX = system.At.X, CentreZ = system.At.Z });
        _map.Select(system);
    }

    /// <summary>Where <paramref name="kind"/> is drawn: its fixed systems, or its placed marks.</summary>
    private List<StarPosition> ChartPoints(StarChartKind kind) => PlacedAs(kind) is { } placed
        ? [.. _placed.Where(mark => mark.Kind == placed).Select(mark => mark.At)]
        : [.. StarCharts.Systems(kind).Select(system => system.At)];

    /// <summary>The mark a kind places from what the Commander has or asked for, or null for a fixed chart or a kind with no mark of its own.</summary>
    private static GalaxyMapMarkKind? PlacedAs(StarChartKind kind) => kind switch
    {
        StarChartKind.MissionDestinations => GalaxyMapMarkKind.Mission,
        StarChartKind.FirstDiscovered => GalaxyMapMarkKind.FirstDiscovery,
        StarChartKind.Deaths => GalaxyMapMarkKind.Death,
        StarChartKind.SystemsSearch => GalaxyMapMarkKind.SystemResult,
        StarChartKind.StationsSearch => GalaxyMapMarkKind.StationResult,
        StarChartKind.BodiesSearch => GalaxyMapMarkKind.BodyResult,
        StarChartKind.SignalsSearch => GalaxyMapMarkKind.SignalResult,
        StarChartKind.OutfittingSearch => GalaxyMapMarkKind.OutfittingResult,
        StarChartKind.RaresSearch => GalaxyMapMarkKind.RaresResult,
        _ => null,
    };

    /// <summary>The rail lists a switch for each kind on the map, pages past eight, and the tile counts them.</summary>
    private void Rail()
    {
        _rail.Children.Clear();

        var shown = Boxes().Where(pair => _layers.OnMap.Contains(pair.Kind)).Select(pair => pair.Box).ToList();
        var count = shown.Count;

        _railPage = Math.Clamp(_railPage, 0, GalaxyMapRailPages.PageCount(count) - 1);

        var (first, rows) = GalaxyMapRailPages.Rows(count, _railPage);

        foreach (var box in shown.Skip(first).Take(rows))
        {
            _rail.Children.Add(box);
        }

        if (GalaxyMapRailPages.Pages(count))
        {
            for (var gap = rows; gap < GalaxyMapRailPages.PageSize; gap++)
            {
                _rail.Children.Add(new Border { Height = TypeScale.MinimumTarget });
            }

            _rail.Children.Add(Pager(count));
        }

        var says = $"LAYERS · {_layers.OnMap.Count}";
        _layersTile.Content = says;
        AutomationProperties.SetName(_layersTile, says);
    }

    /// <summary>The eighth slot: previous tile, the rows shown over the total, next tile.</summary>
    private Grid Pager(int count)
    {
        var last = GalaxyMapRailPages.PageCount(count) - 1;
        var (range, total) = GalaxyMapRailPages.Readout(count, _railPage);

        var previous = Tile("◄", "Previous layers", TypeScale.Body);
        var next = Tile("►", "Next layers", TypeScale.Body);
        previous.IsEnabled = _railPage > 0;
        next.IsEnabled = _railPage < last;
        previous.Click += (_, _) => TurnRail(-1);
        next.Click += (_, _) => TurnRail(1);

        var readout = Chrome(TypeScale.MetaSmall, ThemeManager.GreyKey);
        readout.FontFamily = new FontFamily(Fonts.MonoFamily);
        readout.Text = range + Environment.NewLine + total;
        readout.TextAlignment = TextAlignment.Center;
        readout.HorizontalAlignment = HorizontalAlignment.Center;
        AutomationProperties.SetName(readout, range + " " + total);

        var middle = new Border { Child = readout };
        ThemeInk.Bind(middle, Border.BackgroundProperty, ThemeManager.SlabKey);

        var pager = new Grid
        {
            Height = TypeScale.MinimumTarget,
            ColumnSpacing = 2,
            ColumnDefinitions = [new ColumnDefinition(TypeScale.MinimumTarget, GridUnitType.Pixel), new ColumnDefinition(GridLength.Star), new ColumnDefinition(TypeScale.MinimumTarget, GridUnitType.Pixel)],
        };

        Place(pager, previous, 0, 0);
        Place(pager, middle, 1, 0);
        Place(pager, next, 2, 0);

        return pager;
    }

    private void TurnRail(int by)
    {
        _railPage += by;
        Rail();
    }

    /// <summary>Unvisited is disabled and unchecked while it cannot draw anything, and shows the Commander's choice otherwise.</summary>
    private void EnableUnvisited(bool usable)
    {
        _settingUnvisited = true;
        _unvisited.IsEnabled = usable;
        _unvisited.IsChecked = usable && _unvisitedWanted;
        _settingUnvisited = false;
    }

    /// <summary>The systems galaxy search answered near <paramref name="here"/> that are not in the Commander's travels.</summary>
    private List<GalaxyMapStar> Unvisited(IReadOnlyList<TravelStep> steps, string? here)
    {
        if (here is null)
        {
            return [];
        }

        return UnvisitedStars.Among(_lookups.Nearby(here), steps);
    }

    /// <summary>One kind of item in one system the map could not place.</summary>
    private sealed record UnplacedItem(GalaxyMapMarkKind Kind, string System, int Count);

    /// <summary>
    /// A search layer as drawn from its kind's last answer: whether there is one, the rows it has, how many matched,
    /// whether the service has more, and the rows in systems with no position.
    /// </summary>
    private sealed record SearchDrawn(StarChartKind Kind, bool Answered, int Rows, int Total, bool More, int Unplaced, IReadOnlyList<string>? ToLookUp = null);

    private sealed record Placement(IReadOnlyList<GalaxyMapMark> Marks, IReadOnlyList<UnplacedItem> Unplaced, IReadOnlyList<SearchDrawn>? Searches = null);

    /// <summary>
    /// The markers whose switch is on, placed by the engineer's position, by where the Commander has been or, with galaxy
    /// search on, by a position it found; and the items standing in a system with no position.
    /// </summary>
    private Placement Place(TravelLog? log, CommanderGameState? commander, string fid, bool anotherCommander, bool lookups)
    {
        var marks = new List<GalaxyMapMark>();
        var unplaced = new List<UnplacedItem>();

        StarPosition? PositionIn(string system) =>
            (log is null || fid.Length == 0 ? null : log.PositionOf(fid, system))
            ?? (lookups ? _lookups.PositionOf(system).At : null);

        if (Shows(StarChartKind.Engineers))
        {
            var named = EngineerDirectory.All.Where(engineer => engineer.Position is not null && !string.IsNullOrEmpty(engineer.System));

            foreach (var system in named.GroupBy(engineer => engineer.System!, StringComparer.OrdinalIgnoreCase))
            {
                marks.Add(new GalaxyMapMark(GalaxyMapMarkKind.Engineer, system.Key, system.First().Position!.Value, [.. system.Select(engineer => engineer.Name)]));
            }
        }

        if (Shows(StarChartKind.GuardianBeacons))
        {
            foreach (var system in StarCharts.Systems(StarChartKind.GuardianBeacons))
            {
                marks.Add(new GalaxyMapMark(GalaxyMapMarkKind.GuardianBeacon, system.Name, system.At, []));
            }
        }

        if (Shows(StarChartKind.GuardianSites))
        {
            foreach (var system in GuardianSites.All.GroupBy(site => site.Address))
            {
                var first = system.First();

                marks.Add(new GalaxyMapMark(GalaxyMapMarkKind.GuardianSite, first.System, first.At, GuardianSites.Counted(system), GuardianSites.Gives(system)));
            }
        }

        if (Shows(StarChartKind.FarmingSites))
        {
            foreach (var system in StarCharts.Systems(StarChartKind.FarmingSites))
            {
                var sites = FarmingSites.All.Where(site => string.Equals(site.System, system.Name, StringComparison.OrdinalIgnoreCase));

                marks.Add(new GalaxyMapMark(GalaxyMapMarkKind.FarmingSite, system.Name, system.At, [.. sites.Select(site => site.Label)]));
            }
        }

        if (Shows(StarChartKind.Bookmarks) && _bookmarks is not null && fid.Length > 0)
        {
            foreach (var system in _bookmarks.For(fid).GroupBy(bookmark => bookmark.System, StringComparer.OrdinalIgnoreCase))
            {
                if ((system.FirstOrDefault(bookmark => bookmark.At is not null)?.At ?? PositionIn(system.Key)) is { } at)
                {
                    marks.Add(new GalaxyMapMark(GalaxyMapMarkKind.Bookmark, system.Key, at, [.. system.Select(bookmark => bookmark.Name)]));
                }
                else
                {
                    unplaced.Add(new UnplacedItem(GalaxyMapMarkKind.Bookmark, system.Key, system.Count()));
                }
            }
        }

        if (Shows(StarChartKind.Pins) && _pins is not null && fid.Length > 0)
        {
            foreach (var pin in _pins.For(fid))
            {
                marks.Add(new GalaxyMapMark(GalaxyMapMarkKind.Pin, pin.System, pin.At, []));
            }
        }

        if (Shows(StarChartKind.Carrier) && !anotherCommander && commander?.Carrier is { StarSystem: { Length: > 0 } carrierSystem } held)
        {
            if (PositionIn(carrierSystem) is { } at)
            {
                marks.Add(new GalaxyMapMark(GalaxyMapMarkKind.Carrier, carrierSystem, at, [held.CallSign ?? held.Name ?? "Fleet carrier"]));
            }
            else
            {
                unplaced.Add(new UnplacedItem(GalaxyMapMarkKind.Carrier, carrierSystem, 1));
            }
        }

        if (Shows(StarChartKind.Ships) && commander is not null)
        {
            var stored = commander.Fleet.Ships.Where(ship => ship.HasSystem && !ship.InTransit);

            foreach (var system in stored.GroupBy(ship => ship.StarSystem, StringComparer.OrdinalIgnoreCase))
            {
                if (PositionIn(system.Key) is { } at)
                {
                    marks.Add(new GalaxyMapMark(GalaxyMapMarkKind.Ships, system.Key, at, [.. system.Select(ship => ship.Name ?? EliteSpecifications.HullSaid(ship.Type))]));
                }
                else
                {
                    unplaced.Add(new UnplacedItem(GalaxyMapMarkKind.Ships, system.Key, system.Count()));
                }
            }
        }

        if (Shows(StarChartKind.MissionDestinations) && commander is not null)
        {
            var bound = commander.Missions.Missions.Where(mission => mission.DestinationSystem is { Length: > 0 });

            foreach (var system in bound.GroupBy(mission => mission.DestinationSystem!, StringComparer.OrdinalIgnoreCase))
            {
                if (PositionIn(system.Key) is { } at)
                {
                    marks.Add(new GalaxyMapMark(GalaxyMapMarkKind.Mission, system.Key, at, [.. system.Select(MissionLabel)]));
                }
                else
                {
                    unplaced.Add(new UnplacedItem(GalaxyMapMarkKind.Mission, system.Key, 1));
                }
            }
        }

        if (Shows(StarChartKind.FirstDiscovered) && log is not null && fid.Length > 0)
        {
            foreach (var place in log.FirstDiscoveries(fid))
            {
                marks.Add(new GalaxyMapMark(GalaxyMapMarkKind.FirstDiscovery, place.System, place.Position, [$"{place.Bodies} {(place.Bodies == 1 ? "body" : "bodies")}"]));
            }
        }

        if (Shows(StarChartKind.Deaths) && log is not null && fid.Length > 0)
        {
            foreach (var place in log.Deaths(fid))
            {
                marks.Add(new GalaxyMapMark(GalaxyMapMarkKind.Death, place.System, place.Position, place.Count > 1 ? [$"{place.Count} times"] : []));
            }
        }

        var searches = StarCharts.All
            .Where(kind => StarCharts.SearchOf(kind) is not null && Shows(kind))
            .Select(kind => PlaceSearch(kind, marks, PositionIn))
            .ToList();

        return new Placement(marks, unplaced, searches);
    }

    /// <summary>Adds a mark for each system in <paramref name="kind"/>'s last answer that the answer gives a position, and says what was drawn.</summary>
    private SearchDrawn PlaceSearch(StarChartKind kind, List<GalaxyMapMark> marks, Func<string, StarPosition?> positionIn)
    {
        if (_searches?.Last(StarCharts.SearchOf(kind)!.Value) is not { } posting)
        {
            return new SearchDrawn(kind, false, 0, 0, false, 0);
        }

        var (rows, total) = SearchRows(posting.Result, positionIn);
        var mark = PlacedAs(kind)!.Value;
        var unplaced = 0;
        var toLookUp = new List<string>();

        foreach (var system in rows.GroupBy(row => row.System, StringComparer.OrdinalIgnoreCase))
        {
            if (system.Select(row => row.At).FirstOrDefault(at => at is not null) is { } at)
            {
                marks.Add(new GalaxyMapMark(mark, system.Key, at, [.. system.Select(row => row.Line).OfType<string>()]));
            }
            else
            {
                unplaced += system.Count();
                toLookUp.Add(system.Key);
            }
        }

        return new SearchDrawn(kind, true, rows.Count, total, posting.More, unplaced, kind == StarChartKind.SignalsSearch ? toLookUp : null);
    }

    /// <summary>
    /// Each row of a search answer as its system, position and the name the strip lists, with the number of matches.
    /// A signal has no position of its own and is placed by <paramref name="positionIn"/>.
    /// </summary>
    private static (List<(string System, StarPosition? At, string? Line)> Rows, int Total) SearchRows(object result, Func<string, StarPosition?> positionIn) => result switch
    {
        GalaxySearchResult systems => ([.. systems.Systems.Select(row => (row.Name, row.Position, (string?)null))], systems.Total),
        StationSearchResult stations => ([.. stations.Stations.Select(row => (row.SystemName, row.Position, (string?)row.Name))], stations.Total),
        BodySearchResult bodies => ([.. bodies.Bodies.Select(row => (row.SystemName, row.Position, (string?)row.Name))], bodies.Total),
        SignalSearchResult signals => ([.. signals.Signals.Select(row => (row.System, positionIn(row.System), (string?)row.Signal))], signals.Total),
        RareSearchResult rares => ([.. rares.Rows.Select(row => (row.Rare.System, (StarPosition?)row.Rare.Position, (string?)row.Rare.Name))], rares.Total),
        _ => ([], 0),
    };

    private static string MissionLabel(Mission mission) =>
        mission.DestinationStation is { Length: > 0 } station ? $"{mission.Title} at {station}" : mission.Title;

    private static IReadOnlyList<GalaxyMapStar> Named(IReadOnlyList<TravelStep> steps, DateTimeOffset? since)
    {
        var systems = new Dictionary<long, GalaxyMapStar>();

        foreach (var step in steps.Where(step => since is not { } from || step.At >= from))
        {
            systems[step.SystemAddress] = new GalaxyMapStar(step.System, step.Position);
        }

        return [.. systems.Values];
    }

    private DateTimeOffset? Since() => _range.SelectedIndex switch
    {
        ThirtyDays => _now().AddDays(-30),
        OneYear => _now().AddYears(-1),
        _ => null,
    };

    private void Frame(int framing)
    {
        var now = _map.Viewport;

        GalaxyViewport? to = framing switch
        {
            Galaxy => GalaxyViewport.WholeGalaxy with { Heading = now.Heading, Tilt = now.Tilt },
            Here when _position is { } at => GalaxyViewport.Around(at) with { Heading = now.Heading, Tilt = now.Tilt },
            RouteFraming when _routePoints.Count >= 2 => BelowPlanBand(GalaxyViewport.Fitting(_routePoints, now.Heading, now.Tilt)),
            _ => null,
        };

        if (to is null)
        {
            return;
        }

        _map.View(to);
        Zoom();
    }

    private static GalaxyViewport TopDown(GalaxyViewport view) => view with { Heading = 0, Tilt = 0 };

    /// <summary>A zoom, pan, turn or tilt press; one that would not move the view does nothing.</summary>
    private void Step(Func<GalaxyViewport, GalaxyViewport> move)
    {
        var to = move(_map.Viewport);

        if (to == _map.Viewport)
        {
            return;
        }

        _map.View(to);
        Moved();
    }

    private void OnMapKeyDown(object? sender, KeyEventArgs e)
    {
        if ((e.KeyModifiers & ~KeyModifiers.Shift) != KeyModifiers.None)
        {
            return;
        }

        switch (e.Key)
        {
            case Keys.Escape when _menu.IsVisible:
                CloseMenu();
                break;
            case Keys.Left:
                Step(view => view.Pan(-1, 0));
                break;
            case Keys.Right:
                Step(view => view.Pan(1, 0));
                break;
            case Keys.Up:
                Step(view => view.Pan(0, 1));
                break;
            case Keys.Down:
                Step(view => view.Pan(0, -1));
                break;
            case Keys.OemPlus or Keys.Add:
                Step(view => view.ZoomIn());
                break;
            case Keys.OemMinus or Keys.Subtract:
                Step(view => view.ZoomOut());
                break;
            case Keys.OemOpenBrackets:
                Step(view => view.Turned(-1));
                break;
            case Keys.OemCloseBrackets:
                Step(view => view.Turned(1));
                break;
            case Keys.PageUp:
                Step(view => view.Tilted(1));
                break;
            case Keys.PageDown:
                Step(view => view.Tilted(-1));
                break;
            case Keys.Home:
                Step(TopDown);
                break;
            default:
                return;
        }

        e.Handled = true;
    }

    private void BuildStrip()
    {
        AutomationProperties.SetName(_clear, ClearSelection);
        _clear.FontSize = TypeScale.ControlLarge;
        _stripFacts.TextTrimming = _stripResult.TextTrimming = TextTrimming.CharacterEllipsis;
        _stripResult.IsVisible = false;
        _bookmark.IsVisible = _bookmarks is not null;

        var mark = _mark = new Glyph((context, ink) =>
        {
            var pen = new Pen(ink(ThemeManager.WhiteKey), 1.5, lineCap: PenLineCap.Square);

            foreach (var (sx, sy) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
            {
                context.DrawLine(pen, new Point(11 + (sx * 10), 11 + (sy * 5)), new Point(11 + (sx * 10), 11 + (sy * 10)));
                context.DrawLine(pen, new Point(11 + (sx * 10), 11 + (sy * 10)), new Point(11 + (sx * 5), 11 + (sy * 10)));
            }

            if (_stripUnvisited && !_stripCurrent)
            {
                context.DrawRectangle(null, new Pen(ink(ThemeManager.GreyKey), 1), new Rect(9.5, 9.5, 4, 4));
                return;
            }

            var side = _stripCurrent ? 6 : 3;
            context.DrawRectangle(ink(_stripCurrent ? ThemeManager.CyanKey : ThemeManager.AKey), null, new Rect(11 - (side / 2.0), 11 - (side / 2.0), side, side));
        })
        { Width = 22, Height = 22, VerticalAlignment = VerticalAlignment.Center };

        _stripName.VerticalAlignment = VerticalAlignment.Center;
        _stripFacts.VerticalAlignment = VerticalAlignment.Center;

        _stripKinds.IsVisible = false;
        _stripResult.Height = 20;

        var one = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Height = 20, Children = { new Avalonia.Controls.Panel { Height = 20, Children = { StripLink } }, _stripFacts } };
        var words = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center, Children = { one, _stripKinds, _stripResult } };

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 2,
            Children = { _copyHolder, _centre, _bookmark, _clear },
        };

        var row = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(actions, Dock.Right);
        DockPanel.SetDock(mark, Dock.Left);
        row.Children.Add(actions);
        row.Children.Add(mark);
        row.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(10, 0, 0, 0), Children = { words } });

        _strip.Padding = new Thickness(12, 0, 0, 0);
        _strip.ClipToBounds = true;
        _strip.Child = row;
        ThemeInk.Bind(_strip, Border.BackgroundProperty, ThemeManager.SlabKey);
    }

    /// <summary>Shows what the selected system is and what can be done with it, and hides what the strip replaces.</summary>
    private void Strip(GalaxyMapStar? star)
    {
        if (star is null || !string.Equals(star.Name, _stripFor, StringComparison.OrdinalIgnoreCase))
        {
            _stripResult.IsVisible = false;
        }

        _stripFor = star?.Name;
        _stripFacts.IsVisible = true;

        Cover();

        if (star is null)
        {
            _strip.IsVisible = false;
            return;
        }

        _stripCurrent = _current is not null && string.Equals(star.Name, _current, StringComparison.OrdinalIgnoreCase);
        _stripUnvisited = !Arrivals(star).Any();
        _map.SelectedWasVisited(!_stripUnvisited);
        _strip.IsVisible = true;
        _stripSystem = star.Name;
        _stripName.Text = star.Name.ToUpperInvariant();
        ThemeInk.Bind(_stripName, TextBlock.ForegroundProperty, _stripCurrent ? ThemeManager.CyanKey : ThemeManager.AKey);
        _copyHolder.Content = _copy is { } copy ? CopyGlyph.For(star.Name, copy) : null;

        _stripFacts.Inlines = [.. Facts(star)];
        Kinds(star);
        _mark?.InvalidateVisual();
    }

    /// <summary>The strip's second line: what is marked in the selected system, a kind each, in mark order; a farming site or a mission each.</summary>
    private void Kinds(GalaxyMapStar star)
    {
        _stripKinds.Children.Clear();

        var rows = _placed
            .Where(mark => string.Equals(mark.System, star.Name, StringComparison.OrdinalIgnoreCase))
            .OrderBy(mark => mark.Kind)
            .SelectMany(mark => mark.Kind is GalaxyMapMarkKind.FarmingSite or GalaxyMapMarkKind.Mission
                ? mark.Names.Select(name => mark with { Names = [name] })
                : [mark]);

        foreach (var mark in rows)
        {
            var label = RoutingKit.Tag(KindWord(mark), ThemeManager.GreyKey);
            label.FontSize = TypeScale.MetaSmall;
            label.FontWeight = FontWeight.Medium;
            label.VerticalAlignment = VerticalAlignment.Center;

            var names = Chrome(13, ThemeManager.WhiteKey);
            var runs = Names(mark.Names).ToList();

            if (mark.Note is { } note)
            {
                runs.Add(White(" · " + note));
            }

            names.Inlines = [.. runs];

            _stripKinds.Children.Add(new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                Children = { new Glyph(MarkDrawing(mark.Kind, () => true)) { Width = 14, Height = 14, VerticalAlignment = VerticalAlignment.Center }, label, names },
            });
        }

        _stripKinds.IsVisible = _stripKinds.Children.Count > 0 && !_stripResult.IsVisible;
    }

    private static string KindWord(GalaxyMapMark mark) => mark.Kind switch
    {
        GalaxyMapMarkKind.Engineer => mark.Names.Count == 1 ? "Engineer" : "Engineers",
        GalaxyMapMarkKind.Bookmark => mark.Names.Count == 1 ? "Bookmark" : "Bookmarks",
        GalaxyMapMarkKind.Pin => "Pin",
        GalaxyMapMarkKind.Carrier => "Your carrier",
        GalaxyMapMarkKind.GuardianBeacon => "Guardian beacon",
        GalaxyMapMarkKind.GuardianSite => "Guardian site",
        GalaxyMapMarkKind.FarmingSite => "Farming site",
        GalaxyMapMarkKind.Mission => "Mission",
        GalaxyMapMarkKind.FirstDiscovery => "First discovery",
        GalaxyMapMarkKind.Death => "Died here",
        GalaxyMapMarkKind.SystemResult => "System result",
        GalaxyMapMarkKind.StationResult => mark.Names.Count == 1 ? "Station result" : "Station results",
        GalaxyMapMarkKind.BodyResult => mark.Names.Count == 1 ? "Body result" : "Body results",
        GalaxyMapMarkKind.SignalResult => mark.Names.Count == 1 ? "Signal result" : "Signal results",
        GalaxyMapMarkKind.OutfittingResult => mark.Names.Count == 1 ? "Outfitting result" : "Outfitting results",
        GalaxyMapMarkKind.RaresResult => mark.Names.Count == 1 ? "Rare result" : "Rares results",
        _ => mark.Names.Count == 1 ? "Stored ship" : "Stored ships",
    };

    /// <summary>Up to three names, then how many more.</summary>
    private static IEnumerable<Run> Names(IReadOnlyList<string> names)
    {
        var shown = names.Take(MostNamed).ToList();
        var more = names.Count - shown.Count;

        for (var index = 0; index < shown.Count; index++)
        {
            yield return White(index == 0 ? shown[index] : index == shown.Count - 1 && more == 0 ? " and " + shown[index] : ", " + shown[index]);
        }

        if (more > 0)
        {
            yield return White(" and ");

            var count = White(more.ToString("N0", CultureInfo.CurrentCulture));
            count.FontFamily = new FontFamily(Fonts.MonoFamily);

            yield return count;
            yield return White(" more");
        }
    }

    private static Run White(string text)
    {
        var run = new Run(text);
        ThemeInk.Bind(run, TextElement.ForegroundProperty, ThemeManager.WhiteKey);

        return run;
    }

    /// <summary>The Commander's arrivals at <paramref name="star"/>, which the facts line, the strip's glyph and the map's centre point all read.</summary>
    private IEnumerable<TravelStep> Arrivals(GalaxyMapStar star)
    {
        var fid = _commander()?.Identity.FrontierId ?? string.Empty;

        return (_travel() is { } log && fid.Length > 0 ? log.Steps(fid) : [])
            .Where(step => string.Equals(step.System, star.Name, StringComparison.OrdinalIgnoreCase));
    }

    private IEnumerable<Run> Facts(GalaxyMapStar star)
    {
        if (_stripCurrent)
        {
            yield return Ink(YouAreHere);
        }
        else if (_position is { } here)
        {
            var away = Math.Sqrt(Math.Pow(star.At.X - here.X, 2) + Math.Pow(star.At.Y - here.Y, 2) + Math.Pow(star.At.Z - here.Z, 2));

            yield return Mono(away.ToString("N1", CultureInfo.CurrentCulture) + " LY");
            yield return Ink(" away");
        }

        var arrivals = Arrivals(star).ToList();

        yield return Ink(_stripCurrent || _position is not null ? " · " : string.Empty);

        if (arrivals.Count == 0)
        {
            yield return Ink(NotVisited);
            yield break;
        }

        yield return Ink("arrived ");

        if (arrivals.Count == 1)
        {
            yield return Ink("once");
        }
        else
        {
            yield return Mono(arrivals.Count.ToString("N0", CultureInfo.CurrentCulture));
            yield return Ink(" times");
        }

        yield return Ink(", last ");
        yield return Mono(arrivals.Max(step => step.At).UtcDateTime.ToString("d MMM yyyy", CultureInfo.InvariantCulture));
    }

    private void CentreOnSelected()
    {
        if (_map.Selected is { } star)
        {
            Step(view => view with { CentreX = star.At.X, CentreZ = star.At.Z });
        }
    }

    private void BookmarkSelected()
    {
        if (_map.Selected is { } star)
        {
            BookmarkSystem(star);
        }
    }

    /// <summary>
    /// Bookmarks <paramref name="star"/> under its own name at the position the map drew it, puts Bookmarks on the map
    /// ticked, removes the system's pin once it has a bookmark, selects it and says what happened on the strip.
    /// </summary>
    private void BookmarkSystem(GalaxyMapStar star)
    {
        var fid = _commander()?.Identity.FrontierId ?? string.Empty;

        if (_bookmarks is null || fid.Length == 0)
        {
            return;
        }

        ClearPinRow();

        if (!_layers.Ticked(StarChartKind.Bookmarks))
        {
            TickLayer(StarChartKind.Bookmarks);
        }

        var pin = _pins?.Find(fid, star.Name);
        var added = _bookmarks.Add(fid, new Bookmark(star.Name, star.Name, _now(), SystemAddress: pin?.SystemAddress ?? AddressOf(star.Name), At: star.At));

        if (BookmarksIn(star.Name).Count > 0)
        {
            _pins?.Remove(fid, star.Name);
        }

        if (_map.Selected is not { } selected || !string.Equals(selected.Name, star.Name, StringComparison.OrdinalIgnoreCase))
        {
            _map.Select(new GalaxyMapStar(star.Name, star.At));
        }

        _stripResult.Text = added
            ? $"Bookmarked {star.Name}."
            : $"{star.Name} is already bookmarked under that name. The Bookmarks page renames it.";
        ThemeInk.Bind(_stripResult, TextBlock.ForegroundProperty, added ? ThemeManager.BlueKey : ThemeManager.WhiteKey);
        _stripResult.IsVisible = true;
        _stripKinds.IsVisible = false;
    }

    private void Moved()
    {
        CloseMenu();
        _framing.SelectedIndex = -1;
        Zoom();
    }

    private void Zoom()
    {
        _zoomIn.IsEnabled = _map.Viewport.LightYearsAcross > Closest;
        _zoomOut.IsEnabled = _map.Viewport.LightYearsAcross < Widest;
        _tiltUp.IsEnabled = _map.Viewport.Tilt < 90;
        _tiltDown.IsEnabled = _map.Viewport.Tilt > 0;
        _topDown.IsEnabled = _map.Viewport.Heading != 0 || _map.Viewport.Tilt != 0;
    }

    private void Where(string? offDuty, string? here)
    {
        if (offDuty is not null)
        {
            _note.Text = offDuty;
            _note.IsVisible = true;
            SystemButton.IsVisible = _dot.IsVisible = _region.IsVisible = _systemCopy.IsVisible = false;
            _systemCopy.Content = null;
            return;
        }

        _note.IsVisible = false;
        _hereName = here;
        _system.Text = here?.ToUpperInvariant() ?? string.Empty;
        SystemButton.IsVisible = !string.IsNullOrEmpty(here);
        _systemCopy.Content = _copy is { } copy && !string.IsNullOrEmpty(here) ? CopyGlyph.For(here, copy) : null;
        _systemCopy.IsVisible = _systemCopy.Content is not null;

        var region = _position is { } at ? GalacticRegions.Find(at) : null;
        _region.Text = region?.ToUpperInvariant() ?? string.Empty;
        _region.IsVisible = region is not null;
        _dot.IsVisible = SystemButton.IsVisible && _region.IsVisible;
    }

    private void Counts(TravelLog? log, int stepCount, TravelPicture travels)
    {
        _counts.Inlines = null;

        if (log is { HistoryFolded: false })
        {
            _counts.Text = Reading;
            return;
        }

        if (stepCount == 0)
        {
            _counts.Text = NoTravels;
            return;
        }

        if (travels.Systems.Count == 0)
        {
            _counts.Text = _range.SelectedIndex == ThirtyDays ? "No jumps in the last 30 days." : "No jumps in the last year.";
            return;
        }

        _counts.Text = null;
        _counts.Inlines =
        [
            Number(travels.Jumps),
            Ink(travels.Jumps == 1 ? " jump to " : " jumps to "),
            Number(travels.Systems.Count),
            Ink(travels.Systems.Count == 1 ? " system" : " systems"),
        ];
    }

    /// <summary>
    /// What the map could not place, as "2 bookmarks, your carrier and 1 stored ship are in systems you have not
    /// visited.", a sentence for each reason it could not.
    /// </summary>
    private void Unplaced(Placement placement, bool lookups)
    {
        var runs = new List<Run>();

        void Say(IReadOnlyList<UnplacedItem> items, string one, string many)
        {
            if (items.Count == 0)
            {
                return;
            }

            if (runs.Count > 0)
            {
                runs.Add(Ink(" "));
            }

            runs.AddRange(Sentence(items, one, many));
        }

        if (!lookups)
        {
            Say(placement.Unplaced, " is in a system you have not visited.", " are in systems you have not visited.");
        }
        else
        {
            var states = placement.Unplaced.ToLookup(item => _lookups.PositionOf(item.System).State);

            Say([.. states[GalaxyMapLookup.Waiting], .. states[GalaxyMapLookup.Failed]], " is in a system you have not visited.", " are in systems you have not visited.");
            Say([.. states[GalaxyMapLookup.Unknown]], " is in a system galaxy search does not know.", " are in systems galaxy search does not know.");
            Say(
                [.. states[GalaxyMapLookup.NotAsked]],
                " is in a system not looked up yet. Open the map again to look it up.",
                " are in systems not looked up yet. Open the map again to look them up.");
        }

        foreach (var search in placement.Searches ?? [])
        {
            foreach (var sentence in SearchSentences(search))
            {
                if (runs.Count > 0)
                {
                    runs.Add(Ink(" "));
                }

                runs.AddRange(sentence);
            }
        }

        _unplaced.IsVisible = runs.Count > 0;
        _unplaced.Text = null;
        _unplaced.Inlines = runs.Count > 0 ? [.. runs] : null;
    }

    /// <summary>
    /// What a search layer could not draw: that no search of its kind has been made, how many rows have no position,
    /// and how many matches the answer has past its rows. The big panel's are shorter, to fit its pad column.
    /// </summary>
    private IEnumerable<Run[]> SearchSentences(SearchDrawn search)
    {
        var info = StarCharts.Info(search.Kind);
        var page = _headset ? "The Search tab" : $"The Search tab's {info.Title.Split(' ')[0]} page";
        var one = search.Kind == StarChartKind.RaresSearch ? "rare result" : info.Mark!.ToLowerInvariant();

        if (!search.Answered)
        {
            yield return [Ink($"No {info.Title.ToLowerInvariant()} {(_headset ? "yet." : "has been made yet.")}")];
            yield break;
        }

        if (search.Unplaced > 0)
        {
            var ending = _headset ? "no position." : "no position and {0} not drawn.";

            yield return
            [
                Number(search.Unplaced),
                Ink(search.Unplaced == 1
                    ? $" {one} has {string.Format(CultureInfo.InvariantCulture, ending, "is")}"
                    : $" {one}s have {string.Format(CultureInfo.InvariantCulture, ending, "are")}"),
            ];
        }

        if (search.Total > search.Rows)
        {
            yield return
            [
                Ink(_headset ? string.Empty : "The map has the first "),
                Number(search.Rows),
                Ink(" of "),
                Number(search.Total),
                Ink($" {one}s; {char.ToLowerInvariant(page[0])}{page[1..]} has the rest."),
            ];
        }
        else if (search.More)
        {
            yield return
            [
                Ink(_headset ? "First " : "The map has the first "),
                Number(search.Rows),
                Ink($" {(search.Rows == 1 ? one : one + "s")}; {char.ToLowerInvariant(page[0])}{page[1..]} has more."),
            ];
        }
    }

    /// <summary>"2 bookmarks, your carrier and 1 stored ship" and the ending for one item or several.</summary>
    private static IEnumerable<Run> Sentence(IReadOnlyList<UnplacedItem> items, string one, string many)
    {
        var bookmarks = items.Where(item => item.Kind == GalaxyMapMarkKind.Bookmark).Sum(item => item.Count);
        var carrier = items.Any(item => item.Kind == GalaxyMapMarkKind.Carrier);
        var ships = items.Where(item => item.Kind == GalaxyMapMarkKind.Ships).Sum(item => item.Count);
        var missions = items.Where(item => item.Kind == GalaxyMapMarkKind.Mission).Sum(item => item.Count);
        var parts = new List<Run[]>();

        if (bookmarks > 0)
        {
            parts.Add([Number(bookmarks), Ink(bookmarks == 1 ? " bookmark" : " bookmarks")]);
        }

        if (carrier)
        {
            parts.Add([Ink(parts.Count == 0 ? "Your carrier" : "your carrier")]);
        }

        if (ships > 0)
        {
            parts.Add([Number(ships), Ink(ships == 1 ? " stored ship" : " stored ships")]);
        }

        if (missions > 0)
        {
            parts.Add([Number(missions), Ink(missions == 1 ? " mission destination" : " mission destinations")]);
        }

        for (var index = 0; index < parts.Count; index++)
        {
            if (index > 0)
            {
                yield return Ink(index == parts.Count - 1 ? " and " : ", ");
            }

            foreach (var run in parts[index])
            {
                yield return run;
            }
        }

        yield return Ink(bookmarks + (carrier ? 1 : 0) + ships + missions == 1 ? one : many);
    }

    private void Legend(GalaxyMapDrawn drawn)
    {
        _legend.Children.Clear();
        _legendOverlay?.SetCurrentValue(Visual.IsVisibleProperty, true);

        if (drawn.Travels)
        {
            Entry("Travels", (context, ink) =>
            {
                context.DrawLine(new Pen(ink(ThemeManager.Grey2Key), 1), new Point(1, 8), new Point(21, 2));
                context.DrawRectangle(ink(ThemeManager.AKey), null, new Rect(-0.5, 6.5, 3, 3));
                context.DrawRectangle(ink(ThemeManager.AKey), null, new Rect(19.5, 0.5, 3, 3));
            });
        }

        if (drawn.Unvisited)
        {
            Entry("Unvisited", (context, ink) => context.DrawRectangle(null, new Pen(ink(ThemeManager.GreyKey), 1), new Rect(9.5, 3.5, 4, 4)));
        }

        if (drawn.Route)
        {
            Entry(_headset ? "Behind" : "Route behind", (context, ink) =>
                context.DrawLine(new Pen(ink(ThemeManager.GreyKey), 2), new Point(0, 5), new Point(22, 5)));
            Entry(_headset ? "Ahead" : "Route ahead", (context, ink) =>
                context.DrawLine(new Pen(ink(ThemeManager.AKey), 2), new Point(0, 5), new Point(22, 5)));
        }

        if (drawn.You)
        {
            Entry("You", (context, ink) => context.DrawRectangle(ink(ThemeManager.CyanKey), null, new Rect(7, 1, 8, 8)));
        }

        if (drawn.Start)
        {
            Entry("Start", (context, ink) => RouteMarks.Start(context, ink, new Point(11, 5)));
        }

        if (drawn.Destination)
        {
            Entry("Destination", (context, ink) => RouteMarks.Destination(context, ink, new Point(11, 5)));
        }

        foreach (var kind in KeyOrder.Where(drawn.Stars.Contains))
        {
            Entry(Word(kind), (context, ink) => RouteMarks.Star(context, ink, kind, new Point(11, 5), 0.7));
        }

        foreach (var kind in drawn.MarkKinds)
        {
            Entry(MarkWord(kind), (context, ink) => GalaxyMapView.DrawInk(context, ink, kind, new Point(11, 5), 0.8));
        }

        if (drawn.DiscoveredSquares && !drawn.MarkKinds.Contains(GalaxyMapMarkKind.FirstDiscovery))
        {
            Entry(MarkWord(GalaxyMapMarkKind.FirstDiscovery), (context, ink) => context.DrawRectangle(ink(ThemeManager.BlueKey), null, new Rect(9.5, 3.5, GalaxyMapView.VisitedSide, GalaxyMapView.VisitedSide)));
        }

        if (drawn.Exobiology)
        {
            ExobiologyScale();
        }

        if (drawn.StarDensity)
        {
            StarDensityScale();
        }

        if (drawn.ReportedSystems)
        {
            ReportedSystemsScale();
        }

        if (drawn.StopsHidden || drawn.EngineersHidden)
        {
            var words = drawn.StopsHidden ? (drawn.EngineersHidden ? StopsAndEngineersHidden : StopsHidden) : EngineersHidden;
            var hint = RoutingKit.Ink(words, TypeScale.Meta, ThemeManager.Grey2Key, wrap: true);
            hint.MaxWidth = _legend.MaxWidth;
            hint.VerticalAlignment = VerticalAlignment.Center;
            _legend.Children.Add(hint);
        }

        _legendOverlay?.SetCurrentValue(Visual.IsVisibleProperty, _legend.Children.Count > 0);
        FitLegendBand();
    }

    private static string MarkWord(GalaxyMapMarkKind kind) => kind switch
    {
        GalaxyMapMarkKind.Engineer => "Engineer",
        GalaxyMapMarkKind.Bookmark => "Bookmark",
        GalaxyMapMarkKind.Pin => "Pin",
        GalaxyMapMarkKind.Carrier => "Your carrier",
        GalaxyMapMarkKind.GuardianBeacon => "Guardian beacon",
        GalaxyMapMarkKind.GuardianSite => "Guardian site",
        GalaxyMapMarkKind.FarmingSite => "Farming site",
        GalaxyMapMarkKind.Mission => "Mission destination",
        GalaxyMapMarkKind.FirstDiscovery => "First discovery",
        GalaxyMapMarkKind.Death => "Died here",
        GalaxyMapMarkKind.SystemResult => "System result",
        GalaxyMapMarkKind.StationResult => "Station result",
        GalaxyMapMarkKind.BodyResult => "Body result",
        GalaxyMapMarkKind.SignalResult => "Signal result",
        GalaxyMapMarkKind.OutfittingResult => "Outfitting result",
        GalaxyMapMarkKind.RaresResult => "Rares result",
        _ => "Stored ship",
    };

    /// <summary>On the big panel the band is as wide as the map and wraps; the scale bar sits above its height.</summary>
    private void FitLegendBand()
    {
        if (_legendOverlay is null)
        {
            return;
        }

        var width = _map.Bounds.Width > 0 ? _map.Bounds.Width : _mapWidth;
        _legend.InvalidateMeasure();
        _legendOverlay.InvalidateMeasure();
        _legendOverlay.Measure(new Size(width > 0 ? width : double.PositiveInfinity, double.PositiveInfinity));
        _map.BottomInset = Math.Max(LegendBand, _legendOverlay.DesiredSize.Height);
    }

    private void Entry(string word, Action<DrawingContext, Func<string, IBrush>> draw) =>
        _legend.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 5,
            Children = { new Glyph(draw) { Width = 22, Height = 10, VerticalAlignment = VerticalAlignment.Center }, LegendWord(word) },
        });

    /// <summary>"Exobiology species known: fewer", the fill's four steps, then "more".</summary>
    private void ExobiologyScale() =>
        _legend.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 5,
            Children =
            {
                LegendWord(ExobiologyFewer),
                new Glyph((context, ink) => ExobiologyBars(context, ink, new Point(1, 1))) { Width = 18, Height = 12, VerticalAlignment = VerticalAlignment.Center },
                LegendWord(ExobiologyMore),
            },
        });

    /// <summary>"Stars estimated: fewer", the picture's fifteen steps as 2 by 10 bars over Bg, then "more".</summary>
    private void StarDensityScale() =>
        _legend.Children.Add(Scale(_headset ? StarsFewerShort : StarsFewer, null, DensityGrid.EstimatedStars));

    /// <summary>"Systems reported as of", the dump's date in mono, ": fewer", the fifteen steps, then "more".</summary>
    private void ReportedSystemsScale() =>
        _legend.Children.Add(Scale(_headset ? ReportedAsOfShort : ReportedAsOf, DumpDateWords(), DensityGrid.ReportedSystems, ReportedFewer));

    /// <summary>The dump date as "19 NOV 2026".</summary>
    internal static string DumpDateWords() =>
        StarDensity.DumpDate.ToString("dd MMM yyyy", CultureInfo.InvariantCulture).ToUpperInvariant();

    private static StackPanel Scale(string opening, string? date, DensityGrid grid, string? fewer = null)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5 };

        row.Children.Add(LegendWord(opening));

        if (date is not null)
        {
            var mono = LegendWord(date);
            mono.FontFamily = new FontFamily(Fonts.MonoFamily);
            row.Children.Add(mono);
        }

        if (fewer is not null)
        {
            row.Children.Add(LegendWord(fewer));
        }

        row.Children.Add(new Glyph((context, ink) => DensityBars(context, ink, grid)) { Width = DensityBarsWidth, Height = 12, VerticalAlignment = VerticalAlignment.Center });
        row.Children.Add(LegendWord(ExobiologyMore));

        return row;
    }

    private const double DensityBarsWidth = 30;

    /// <summary>The picture's fifteen steps as 2 by 10 bars over Bg, fewest first.</summary>
    private static void DensityBars(DrawingContext context, Func<string, IBrush> ink, DensityGrid grid)
    {
        context.DrawRectangle(ink(ThemeManager.BgKey), null, new Rect(0, 1, DensityBarsWidth, 10));

        var opacities = GalaxyMapView.Opacities(grid);

        for (var level = 1; level <= StarDensity.TopLevel; level++)
        {
            using (context.PushOpacity(opacities[level]))
            {
                context.DrawRectangle(ink(GalaxyMapView.InkKey(grid)), null, new Rect((level - 1) * 2, 1, 2, 10));
            }
        }
    }

    private static TextBlock LegendWord(string word)
    {
        var label = RoutingKit.Tag(word, ThemeManager.GreyKey);
        label.FontSize = TypeScale.MetaSmall;
        label.FontWeight = FontWeight.Medium;
        label.LetterSpacing = TypeScale.MetaSmall * Fonts.ChromeTracking;

        return label;
    }

    private static string Word(RouteStar kind) => kind switch
    {
        RouteStar.Neutron => "Neutron",
        RouteStar.WhiteDwarf => "White dwarf",
        RouteStar.BlackHole => "Black hole",
        RouteStar.Scoopable => "Scoopable",
        RouteStar.Unknown => "Class unknown",
        RouteStar.Plain => "Stop",
        _ => "No fuel",
    };

    private Control Toolbar()
    {
        _framing.Width = 330;
        _range.Width = 330;
        _layersTile.Margin = new Thickness(2, 0, 0, 0);

        var left = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { Label("View"), _framing } };
        var right = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { Label("Travels"), _range, _layersTile } };
        right.HorizontalAlignment = HorizontalAlignment.Right;

        // A window too narrow for both segments at 330 px narrows them equally.
        var bar = new DockPanel();
        DockPanel.SetDock(right, Dock.Right);
        bar.Children.Add(right);
        bar.Children.Add(left);
        bar.SizeChanged += (_, e) =>
        {
            left.Measure(Size.Infinity);
            right.Measure(Size.Infinity);

            var others = left.DesiredSize.Width + right.DesiredSize.Width - _framing.Width - _range.Width + 10;
            var width = Math.Clamp(Math.Floor((e.NewSize.Width - others) / 2), 200, 330);
            _framing.Width = width;
            _range.Width = width;
        };

        return bar;
    }

    private Control Framed()
    {
        var frame = new Border { IsHitTestVisible = false, BorderThickness = new Thickness(1) };
        ThemeInk.Bind(frame, Border.BorderBrushProperty, ThemeManager.LineKey);

        var grid = new Grid { Children = { _map, frame } };

        if (!_headset)
        {
            grid.Children.Add(_menu);
        }

        _planBand = new Border
        {
            IsVisible = false,
            Height = PlanBand,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Padding = new Thickness(12, 0, 0, 0),
            Child = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                Children = { _planKindWord, _planHeadline, _plotted },
            },
        };
        _planKindWord.LetterSpacing = TypeScale.MetaSmall * Fonts.ChromeTracking;
        _planHeadline.TextTrimming = TextTrimming.CharacterEllipsis;
        ThemeInk.Bind(_planBand, Border.BackgroundProperty, ThemeManager.BgKey);
        grid.Children.Add(_planBand);
        grid.SizeChanged += (_, e) =>
        {
            _mapWidth = e.NewSize.Width;
            FitHeadline();
        };

        if (_headset)
        {
            _map.BottomInset = LegendBand;
            _legendOverlay = new Border
            {
                IsHitTestVisible = false,
                VerticalAlignment = VerticalAlignment.Bottom,
                Padding = new Thickness(8, 3),
                Child = _legend,
            };
            ThemeInk.Bind(_legendOverlay, Border.BackgroundProperty, ThemeManager.BgKey);

            _strip.VerticalAlignment = VerticalAlignment.Bottom;
            grid.Children.Insert(1, _legendOverlay);
            grid.Children.Insert(2, _strip);
        }

        return grid;
    }

    private Control ZoomPair()
    {
        var grid = Cells(2, 1);
        Place(grid, _zoomIn, 0, 0);
        Place(grid, _zoomOut, 1, 0);

        return grid;
    }

    private Control PanPad()
    {
        var grid = Cells(3, 3);

        Place(grid, _turnLeft, 0, 0);
        Place(grid, _turnRight, 2, 0);
        Place(grid, _tiltDown, 0, 2);
        Place(grid, _tiltUp, 2, 2);
        Place(grid, _topDown, 1, 1);
        Place(grid, PanTile("▲", "Pan up", 0, 1), 1, 0);
        Place(grid, PanTile("◄", "Pan left", -1, 0), 0, 1);
        Place(grid, PanTile("►", "Pan right", 1, 0), 2, 1);
        Place(grid, PanTile("▼", "Pan down", 0, -1), 1, 2);

        return grid;
    }

    private Button PanTile(string glyph, string says, int across, int up)
    {
        var tile = Tile(glyph, says, TypeScale.Body);
        tile.Click += (_, _) => Step(view => view.Pan(across, up));

        return tile;
    }

    private StackPanel SystemWithCopy() => new()
    {
        Orientation = Orientation.Horizontal,
        Spacing = 6,
        Children = { SystemButton, _systemCopy },
    };

    private Control WhereLine()
    {
        var where = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { SystemWithCopy(), _dot, _region },
        };

        var line = new DockPanel { Height = 22 };

        if (!_headset)
        {
            _counts.VerticalAlignment = VerticalAlignment.Center;
            _counts.HorizontalAlignment = HorizontalAlignment.Right;
            DockPanel.SetDock(_counts, Dock.Right);
            line.Children.Add(_counts);
        }

        _note.VerticalAlignment = VerticalAlignment.Center;
        line.Children.Add(new Avalonia.Controls.Panel { Children = { where, _note } });

        return line;
    }

    private Control WindowLayout()
    {
        var rail = new StackPanel { Spacing = 6, Children = { ZoomPair(), PanPad(), _rail } };
        var body = new Grid
        {
            MinHeight = WindowMapHeight,
            ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(2, GridUnitType.Pixel), new ColumnDefinition(SwitchRail, GridUnitType.Pixel)],
        };

        Place(body, Framed(), 0, 0);
        Place(body, rail, 2, 0);

        // The map takes the height the window leaves after the toolbar and the lines under it. The strip is drawn
        // in the same cell as those lines, which stay in the layout while it shows, so selecting does not move the map.
        var page = new Grid
        {
            RowSpacing = 10,
            Margin = new Thickness(0, 4, 0, 0),
            RowDefinitions = [new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star), new RowDefinition(GridLength.Auto)],
        };

        var under = new StackPanel { Spacing = 10, Children = { WhereLine(), _legend } };
        _replaced = [under];
        _strip.VerticalAlignment = VerticalAlignment.Top;

        Place(page, Toolbar(), 0, 0);
        Place(page, body, 0, 1);
        Place(page, new StackPanel { Spacing = 10, Children = { new Grid { Children = { under, _strip, _pinRow } }, _unplaced } }, 0, 2);

        return page;
    }

    /// <summary>
    /// On the big panel the page has 435 px under the header: the line under the map goes in the pad rail and
    /// the legend is a band over the bottom of the map, so the map keeps its height. There is no room for the
    /// strip's own row, so it covers the same band.
    /// </summary>
    private Button StripLink => _stripLink ??= SystemLink.Of(_stripName, () => _stripSystem);

    private Button SystemButton => _systemLink ??= SystemLink.Of(_system, () => _hereName);

    private Control PanelLayout()
    {
        foreach (var text in new[] { _counts, _system, _note })
        {
            text.TextWrapping = TextWrapping.Wrap;
            text.TextTrimming = TextTrimming.None;
            text.MaxWidth = PadRail;
        }

        var where = new StackPanel { Spacing = 2, Children = { SystemWithCopy(), _region, _note } };
        _unplaced.TextWrapping = TextWrapping.Wrap;
        _unplaced.TextTrimming = TextTrimming.None;
        _unplaced.MaxWidth = PadRail;
        _unplaced.FontSize = TypeScale.Meta;
        _unplaced.Margin = new Thickness(0, 6, 0, 0);

        var pad = new StackPanel { Spacing = 6, Children = { ZoomPair(), PanPad(), _unplaced, _counts, where } };
        var side = _rail;
        var body = new Grid
        {
            Height = PanelMapHeight,
            ColumnDefinitions =
            [
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(2, GridUnitType.Pixel),
                new ColumnDefinition(PadRail, GridUnitType.Pixel),
                new ColumnDefinition(2, GridUnitType.Pixel),
                new ColumnDefinition(SwitchRail, GridUnitType.Pixel),
            ],
        };

        Place(body, Framed(), 0, 0);
        Place(body, pad, 2, 0);
        Place(body, side, 4, 0);

        _replaced = [_counts, where, _legendOverlay!];

        return new StackPanel
        {
            Spacing = 4,
            Children = { Toolbar(), body },
        };
    }

    private static Grid Cells(int columns, int rows)
    {
        var grid = new Grid { ColumnSpacing = 2, RowSpacing = 2 };

        for (var column = 0; column < columns; column++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        }

        for (var row = 0; row < rows; row++)
        {
            grid.RowDefinitions.Add(new RowDefinition(TypeScale.MinimumTarget, GridUnitType.Pixel));
        }

        return grid;
    }

    private static void Place(Grid grid, Control control, int column, int row)
    {
        Grid.SetColumn(control, column);
        Grid.SetRow(control, row);
        grid.Children.Add(control);
    }

    private static Button Tile(string glyph, string says, double size)
    {
        var button = new Button
        {
            Content = glyph,
            FontSize = size,
            Padding = default,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
        };

        ToolTip.SetTip(button, says);
        AutomationProperties.SetName(button, says);

        return button;
    }

    /// <summary>A tile drawing a 22 px glyph in the button's foreground: <paramref name="lines"/> stroked 2 px, <paramref name="solid"/> filled.</summary>
    private static Button Drawn(string says, string lines, string solid)
    {
        var button = Tile(string.Empty, says, TypeScale.Body);
        var stroke = new Avalonia.Controls.Shapes.Path { Data = Geometry.Parse(lines), StrokeThickness = 2, StrokeLineCap = PenLineCap.Round, StrokeJoin = PenLineJoin.Round };
        var fill = new Avalonia.Controls.Shapes.Path { Data = Geometry.Parse(solid) };
        var foreground = button.GetObservable(Avalonia.Controls.Primitives.TemplatedControl.ForegroundProperty);

        stroke.Bind(Avalonia.Controls.Shapes.Shape.StrokeProperty, foreground);
        fill.Bind(Avalonia.Controls.Shapes.Shape.FillProperty, foreground);
        button.Content = new Avalonia.Controls.Panel { Width = 22, Height = 22, Children = { stroke, fill } };

        return button;
    }

    private static Button Press(string label, double width)
    {
        var button = new Button
        {
            Content = label,
            Width = width,
            Height = TypeScale.MinimumTarget,
            Padding = default,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
        };

        AutomationProperties.SetName(button, label);

        return button;
    }

    /// <summary>A layer switch with its swatch on the right, drawn by <paramref name="swatch"/> from whether the switch is enabled.</summary>
    private static CheckBox Marked(StarChartKind kind, Func<Func<bool>, Action<DrawingContext, Func<string, IBrush>>> swatch)
    {
        var label = StarCharts.Info(kind).Title;
        var box = LabeledCheckBox.Caps(string.Empty);
        box.IsChecked = true;
        box.HorizontalAlignment = HorizontalAlignment.Stretch;
        box.Classes.Add("composed");
        box.Padding = new Thickness(10, 0, 6, 0);
        AutomationProperties.SetName(box, label);

        var text = new TextBlock { Text = label.ToUpperInvariant(), VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.WrapWithOverflow, MaxLines = 2 };
        var mark = new Glyph(swatch(() => box.IsEnabled)) { Width = 16, Height = 14, VerticalAlignment = VerticalAlignment.Center };

        box.PropertyChanged += (_, e) =>
        {
            if (e.Property == InputElement.IsEnabledProperty)
            {
                mark.InvalidateVisual();
            }
        };

        DockPanel.SetDock(mark, Dock.Right);
        box.Content = new DockPanel { Children = { mark, text } };

        return box;
    }

    /// <summary>A marker's shape at the centre of a 16 by 14 glyph; grey while <paramref name="live"/> is false.</summary>
    private static Action<DrawingContext, Func<string, IBrush>> MarkDrawing(GalaxyMapMarkKind kind, Func<bool> live) => (context, ink) =>
    {
        if (kind is GalaxyMapMarkKind.SystemResult or GalaxyMapMarkKind.StationResult or GalaxyMapMarkKind.BodyResult
            or GalaxyMapMarkKind.SignalResult or GalaxyMapMarkKind.OutfittingResult or GalaxyMapMarkKind.RaresResult)
        {
            GalaxyMapView.DrawInk(context, ink, kind, new Point(8, 7), 1, live() ? null : ThemeManager.Grey2Key);
            return;
        }

        var (points, key) = kind switch
        {
            GalaxyMapMarkKind.Engineer => (new (double X, double Y)[] { (-1.5, -5.5), (1.5, -5.5), (1.5, -1.5), (5.5, -1.5), (5.5, 1.5), (1.5, 1.5), (1.5, 5.5), (-1.5, 5.5), (-1.5, 1.5), (-5.5, 1.5), (-5.5, -1.5), (-1.5, -1.5) }, ThemeManager.WhiteKey),
            GalaxyMapMarkKind.Bookmark => (new (double X, double Y)[] { (-4, -5.5), (4, -5.5), (4, 5.5), (0, 2), (-4, 5.5) }, ThemeManager.CyanKey),
            GalaxyMapMarkKind.Pin => (GalaxyMapView.Tack, ThemeManager.CyanKey),
            GalaxyMapMarkKind.Carrier => (new (double X, double Y)[] { (-7, 0), (-2, 0), (-2, -4), (2, -4), (2, 0), (7, 0), (7, 4), (-7, 4) }, ThemeManager.YellowKey),
            GalaxyMapMarkKind.GuardianBeacon => (new (double X, double Y)[] { (0, -7), (3, -4), (3, 6), (-3, 6), (-3, -4) }, ThemeManager.AKey),
            GalaxyMapMarkKind.GuardianSite => (new (double X, double Y)[] { (0, -7), (3, -4), (3, 2.5), (6, 2.5), (6, 6), (-6, 6), (-6, 2.5), (-3, 2.5), (-3, -4) }, ThemeManager.AKey),
            GalaxyMapMarkKind.FarmingSite => (new (double X, double Y)[] { (0, -5.5), (4.8, -2.75), (4.8, 2.75), (0, 5.5), (-4.8, 2.75), (-4.8, -2.75) }, ThemeManager.AKey),
            GalaxyMapMarkKind.Mission => (new (double X, double Y)[] { (-4.5, -6), (-2.5, -6), (5.5, -2.5), (-2.5, 1), (-2.5, 6), (-4.5, 6) }, ThemeManager.CyanKey),
            GalaxyMapMarkKind.FirstDiscovery => (new (double X, double Y)[] { (0, -6), (1.6, -1.6), (6, 0), (1.6, 1.6), (0, 6), (-1.6, 1.6), (-6, 0), (-1.6, -1.6) }, ThemeManager.BlueKey),
            GalaxyMapMarkKind.Death => (new (double X, double Y)[] { (-5.5, -3.8), (-3.8, -5.5), (0, -1.7), (3.8, -5.5), (5.5, -3.8), (1.7, 0), (5.5, 3.8), (3.8, 5.5), (0, 1.7), (-3.8, 5.5), (-5.5, 3.8), (-1.7, 0) }, ThemeManager.RedKey),
            _ => (new (double X, double Y)[] { (0, -6), (5.5, 5), (0, 2), (-5.5, 5) }, ThemeManager.YellowKey),
        };

        var geometry = new StreamGeometry();

        using (var open = geometry.Open())
        {
            open.BeginFigure(new Point(8 + points[0].X, 7 + points[0].Y), true);

            foreach (var (x, y) in points.Skip(1))
            {
                open.LineTo(new Point(8 + x, 7 + y));
            }

            open.EndFigure(true);
        }

        context.DrawGeometry(ink(live() ? key : ThemeManager.Grey2Key), null, geometry);
    };

    /// <summary>The swatch the rail and the Layers picker draw for <paramref name="kind"/>, in its live inks.</summary>
    private static Action<DrawingContext, Func<string, IBrush>> Swatch(StarChartKind kind) => kind switch
    {
        StarChartKind.Travels => TravelsDrawing,
        StarChartKind.Route => RouteDrawing,
        StarChartKind.Regions => RegionsDrawing,
        StarChartKind.Exobiology => ExobiologyDrawing,
        StarChartKind.StarDensity => StarDensityDrawing,
        StarChartKind.ReportedSystems => ReportedSystemsDrawing,
        StarChartKind.Engineers => MarkDrawing(GalaxyMapMarkKind.Engineer, () => true),
        StarChartKind.Bookmarks => MarkDrawing(GalaxyMapMarkKind.Bookmark, () => true),
        StarChartKind.Pins => MarkDrawing(GalaxyMapMarkKind.Pin, () => true),
        StarChartKind.Carrier => MarkDrawing(GalaxyMapMarkKind.Carrier, () => true),
        StarChartKind.Ships => MarkDrawing(GalaxyMapMarkKind.Ships, () => true),
        StarChartKind.GuardianBeacons => MarkDrawing(GalaxyMapMarkKind.GuardianBeacon, () => true),
        StarChartKind.GuardianSites => MarkDrawing(GalaxyMapMarkKind.GuardianSite, () => true),
        StarChartKind.FarmingSites => MarkDrawing(GalaxyMapMarkKind.FarmingSite, () => true),
        StarChartKind.MissionDestinations => MarkDrawing(GalaxyMapMarkKind.Mission, () => true),
        StarChartKind.FirstDiscovered => MarkDrawing(GalaxyMapMarkKind.FirstDiscovery, () => true),
        StarChartKind.Deaths => MarkDrawing(GalaxyMapMarkKind.Death, () => true),
        StarChartKind.SystemsSearch => MarkDrawing(GalaxyMapMarkKind.SystemResult, () => true),
        StarChartKind.StationsSearch => MarkDrawing(GalaxyMapMarkKind.StationResult, () => true),
        StarChartKind.BodiesSearch => MarkDrawing(GalaxyMapMarkKind.BodyResult, () => true),
        StarChartKind.SignalsSearch => MarkDrawing(GalaxyMapMarkKind.SignalResult, () => true),
        StarChartKind.OutfittingSearch => MarkDrawing(GalaxyMapMarkKind.OutfittingResult, () => true),
        StarChartKind.RaresSearch => MarkDrawing(GalaxyMapMarkKind.RaresResult, () => true),
        _ => UnvisitedDrawing(() => true),
    };

    /// <summary>A 1 px Grey jump with an A square on each end, in a 16 by 14 glyph.</summary>
    private static void TravelsDrawing(DrawingContext context, Func<string, IBrush> ink)
    {
        context.DrawLine(new Pen(ink(ThemeManager.GreyKey), 1), new Point(2, 10), new Point(14, 4));
        context.DrawRectangle(ink(ThemeManager.AKey), null, new Rect(0.5, 8.5, 3, 3));
        context.DrawRectangle(ink(ThemeManager.AKey), null, new Rect(12.5, 2.5, 3, 3));
    }

    /// <summary>A 2 px line, Grey left of the centre and A right of it, in a 16 by 14 glyph.</summary>
    private static void RouteDrawing(DrawingContext context, Func<string, IBrush> ink)
    {
        context.DrawLine(new Pen(ink(ThemeManager.GreyKey), 2), new Point(1, 7), new Point(8, 7));
        context.DrawLine(new Pen(ink(ThemeManager.AKey), 2), new Point(8, 7), new Point(15, 7));
    }

    /// <summary>An 11 by 9 MapGround rectangle with a 1 px Line border, in a 16 by 14 glyph.</summary>
    private static void RegionsDrawing(DrawingContext context, Func<string, IBrush> ink) =>
        context.DrawRectangle(ink(ThemeManager.MapGroundKey), new Pen(ink(ThemeManager.LineKey), 1), new Rect(2.5, 2.5, 11, 9));

    /// <summary>Four 4 by 10 bars side by side in the exobiology fill's steps, fewest species first, in a 16 by 14 glyph.</summary>
    private static void ExobiologyDrawing(DrawingContext context, Func<string, IBrush> ink) => ExobiologyBars(context, ink, new Point(0, 2));

    /// <summary>Four 4 by 10 bars in the exobiology fill's steps, fewest species first, from <paramref name="at"/>.</summary>
    private static void ExobiologyBars(DrawingContext context, Func<string, IBrush> ink, Point at)
    {
        for (var step = 0; step < ThemeManager.ExobiologyStepKeys.Count; step++)
        {
            context.DrawRectangle(ink(ThemeManager.ExobiologyStepKeys[step]), null, new Rect(at.X + (step * 4), at.Y, 4, 10));
        }
    }

    /// <summary>Three nested White rectangles on the centre of a 16 by 14 glyph, 14 by 12, 10 by 8 and 4 by 4, at 22%, 50% and 100%.</summary>
    private static void StarDensityDrawing(DrawingContext context, Func<string, IBrush> ink)
    {
        (double Width, double Height, double Opacity)[] rings = [(14, 12, 0.22), (10, 8, 0.5), (4, 4, 1)];

        foreach (var (width, height, opacity) in rings)
        {
            using (context.PushOpacity(opacity))
            {
                context.DrawRectangle(ink(ThemeManager.WhiteKey), null, new Rect(8 - (width / 2), 7 - (height / 2), width, height));
            }
        }
    }

    /// <summary>Nine 4 px Blue cells in a 12 px square on the centre of a 16 by 14 glyph: the diagonal at 100%, the four beside it at 50%, the other two corners at 22%.</summary>
    private static void ReportedSystemsDrawing(DrawingContext context, Func<string, IBrush> ink)
    {
        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                var opacity = row == column ? 1 : Math.Abs(row - column) == 1 ? 0.5 : 0.22;

                using (context.PushOpacity(opacity))
                {
                    context.DrawRectangle(ink(ThemeManager.BlueKey), null, new Rect(2 + (column * 4), 1 + (row * 4), 4, 4));
                }
            }
        }
    }

    /// <summary>The unvisited mark, a 5 px square outline, at the centre of a 16 by 14 glyph; Grey2 while <paramref name="live"/> is false.</summary>
    private static Action<DrawingContext, Func<string, IBrush>> UnvisitedDrawing(Func<bool> live) => (context, ink) =>
        context.DrawRectangle(null, new Pen(ink(live() ? ThemeManager.GreyKey : ThemeManager.Grey2Key), 1), new Rect(5.5, 4.5, 4, 4));

    private static TextBlock Label(string text)
    {
        var label = RoutingKit.Tag(text, ThemeManager.GreyKey);
        label.FontWeight = FontWeight.Medium;

        return label;
    }

    private static TextBlock Chrome(double size, string key)
    {
        var text = RoutingKit.Ink(string.Empty, size, key);
        text.FontFamily = new FontFamily(Fonts.ChromeFamily);
        text.FontWeight = FontWeight.Medium;
        text.VerticalAlignment = VerticalAlignment.Center;

        return text;
    }

    private static Run Ink(string text)
    {
        var run = new Run(text);
        ThemeInk.Bind(run, TextElement.ForegroundProperty, ThemeManager.GreyKey);

        return run;
    }

    private static Run Mono(string text)
    {
        var run = Ink(text);
        run.FontFamily = new FontFamily(Fonts.MonoFamily);

        return run;
    }

    private static Run Number(int value)
    {
        var run = Ink(value.ToString("N0", System.Globalization.CultureInfo.CurrentCulture));
        run.FontFamily = new FontFamily(Fonts.MonoFamily);

        return run;
    }
}
