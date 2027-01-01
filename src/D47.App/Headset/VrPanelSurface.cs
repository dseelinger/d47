using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using D47.App.Panel;
using D47.Core.Capabilities.Builtin;
using D47.Core.Configuration;
using D47.Core.Interface;
using D47.Core.Vr;
using D47.Vr;

namespace D47.App.Headset;

/// <summary>
/// The panel, as the headset needs it: a second instantiation of <see cref="PanelView"/> bound to the
/// view model the desktop window is already showing, rasterised offscreen.
/// </summary>
public sealed class VrPanelSurface : IVrSurfaceSource, IDisposable
{
    /// <summary>How thick a resize handle is drawn, in pixels, and how thick while a ray is on it.</summary>
    private const double EdgePixels = 6;

    private const double LitEdgePixels = 16;

    private readonly PanelViewModel _model;

    /// <summary>The resize handles, drawn over the content: left, right, top, bottom.</summary>
    private readonly Border _left = Edge(Avalonia.Layout.HorizontalAlignment.Left, Avalonia.Layout.VerticalAlignment.Stretch);
    private readonly Border _right = Edge(Avalonia.Layout.HorizontalAlignment.Right, Avalonia.Layout.VerticalAlignment.Stretch);
    private readonly Border _top = Edge(Avalonia.Layout.HorizontalAlignment.Stretch, Avalonia.Layout.VerticalAlignment.Top);
    private readonly Border _bottom = Edge(Avalonia.Layout.HorizontalAlignment.Stretch, Avalonia.Layout.VerticalAlignment.Bottom);

    private bool _handlesShown;
    private VrHandle _handlesLit;

    /// <summary>The zoom-out, reset, zoom-in and done buttons, shown only while the handles are (#190).</summary>
    private readonly StackPanel? _bar;

    /// <summary>The width and pixels a resize drag has reached, until it is written to settings.</summary>
    private (float WidthMetres, (int Width, int Height) Pixels)? _reshaping;
    private readonly string? _dumpTo;

    private bool _kept;
    private readonly SettingsService _settings;
    private readonly Func<string, (VrPose Placed, VrPose Against)?> _anchor;
    private readonly PanelView _view;

    /// <summary>Where a modal opened from this copy of the panel is drawn (#530).</summary>
    private readonly Windowing.ModalHost _modals = new();

    /// <summary>Beats the wait marks in <see cref="_modals"/>, which is not under the view.</summary>
    private readonly Controls.WaitTicker _modalWaits;

    private readonly Func<Controls.StoryPlaybackDialog>? _storyPlaybackBox;
    private Controls.StoryPlaybackDialog? _playbackBox;

    private readonly ScaleTransform _scale = new();
    private readonly OffscreenSurface _offscreen;

    private bool _dirty = true;
    private int _appliedZoom = ZoomLadder.Default;
    private (int Width, int Height) _appliedPixels = PanelResolution.Default;

    /// <summary>
    /// <param name="settingsPage"> Builds the settings surface for this copy of the panel, or null to
    /// leave it without one.
    /// </summary>
    /// <param name="settingsPage">
    /// Builds the settings surface for this copy of the panel, or null to leave it without one.
    /// </param>
    public VrPanelSurface(
        PanelViewModel model,
        SettingsService settings,
        Func<string, (VrPose Placed, VrPose Against)?> anchor,
        D47.Core.Interface.AvatarLibrary? avatars = null,
        string? dumpTo = null,
        Func<Control>? settingsPage = null,
        D47.Core.Checklists.ChecklistService? checklists = null,
        D47.Core.Ships.ShipPlanService? ships = null,
        Func<D47.Core.Journal.CommanderGameState?>? gameState = null,
        D47.Core.Loadout.OnFootPlanService? onFoot = null,
        D47.Core.Engineers.EngineerPlanService? unlocks = null,

        // The Commander's long arcs, and the button that ages them (Phase 34).
        D47.Core.Goals.GoalBook? goals = null,
        Action? backfillGoals = null,

        // The stories the Commander flies (Phase 47), in the headset from 2026-08-22.
        Panel.AdventureSurface? adventures = null,

        // The registry the settings page's learned phrases level reads (#171).
        D47.Core.Capabilities.CapabilityRegistry? capabilities = null,

        // Where the Commander is going (Phase 37), in the headset from 2026-09-09 (#52) — the same record the
        // window built, so neither surface has a list of this tab's needs the other has not got.
        Panel.RoutingSurface? routing = null,

        // The fleet and its builds, what the Commander is wearing and the gap between them (Phases 26-27), in
        // the headset from 2026-09-09 (#53).
        Func<D47.Core.Journal.ModulePower>? modulePower = null,
        Func<bool>? hullArt = null,
        EngineerDirectoryMemory? engineersMemory = null,

        // The clipboard, on the same terms as the window's copy (#157).
        D47.Core.Capabilities.Builtin.IClipboard? clipboard = null,

        // Every system name d47 already holds, on the same terms as the window's copy (#159).
        D47.Core.Knowledge.SystemsInPlay? known = null,

        // What the flying Commander has taught D47 stands for a declared phrase (#171), null unless the
        // caller supplies both this and the registry — the same rule Sourcing above follows.
        D47.Core.Conversation.LearnedPhrasesStore? learnedPhrases = null,

        // Builds one tab's own settings strip by its root key, on the same terms as settingsPage above
        // (#218) — the window's builder, so this surface's copy cannot fall behind it.
        Func<string, Control?>? buildSettingsStrip = null,

        // A ray's own way into and out of resize mode (#190) — null leaves the panel exactly as it
        // behaved before: reachable by voice and the hotkey only.
        Action? enterResize = null,
        Action<string>? stepZoom = null,
        Action? leaveResize = null,

        // The galaxy service while its setting is on, for material detail.
        Func<D47.Core.Knowledge.IGalaxyService?>? galaxy = null,

        // What the Commander's visited-systems list says about a system, by FID and system address.
        Func<string?, long, D47.Core.Journal.VisitState>? visited = null,

        // The Search tab's System page, on the window's record.
        Panel.StarSystemSurface? starSystem = null,
        D47.Core.Activities.ActivityLedger? activities = null,
        Panel.ConstructionSurface? construction = null,
        Panel.CommanderRoster? commanders = null,
        Panel.WatchesDesk? watches = null,
        Panel.CodexPictureSet? codexPictures = null,
        D47.Core.Journal.RegionFirstBook? regionFirsts = null,
        D47.Core.Knowledge.GuardianLogStore? guardianLogs = null,
        D47.Core.Knowledge.MissionRouteBook? missionRoutes = null,
        Panel.ScreenshotSet? screenshots = null,
        Panel.SpeakerPortraits? portraits = null,
        D47.Core.Capabilities.Builtin.AdventureCapability.AdventureDesk? adventureDesk = null,
        Panel.CharactersHost? characters = null,
        Panel.PodcastsHost? podcasts = null,
        Panel.MusicHost? music = null,
        Panel.BooksHost? books = null,
        Panel.WatchHost? watch = null,
        D47.Core.Ships.BuildTalk? buildTalk = null,
        Panel.SpendDesk? spend = null,
        Func<DateTimeOffset?>? bgsTick = null,
        Panel.CampaignSources? campaign = null,
        Panel.PowerplaySources? powerplay = null,
        Func<D47.Core.Journal.HistoryState>? historyState = null,

        // Which fleet carrier model each carrier is drawn as, on the window's record.
        Panel.CarrierHullMemory? carrierHulls = null,
        Panel.NextBarMemory? nextBar = null,
        D47.App.Settings.ModulesSource? modules = null,

        // Where the ray left the rules between panes; a headset memory, stored apart from the window's.
        Panel.PaneWidthMemory? paneWidths = null,

        // Which columns each table shows; a headset memory, stored apart from the window's.
        Panel.ColumnArrangementMemory? columnArrangements = null,

        // Builds this surface's own copy of the story playback box, which opens while the model says a story plays.
        Func<Controls.StoryPlaybackDialog>? storyPlayback = null)
    {
        _storyPlaybackBox = storyPlayback;
        _dumpTo = dumpTo;
        _modalWaits = new Controls.WaitTicker(_modals);

        _model = model;
        _settings = settings;
        _anchor = anchor;

        _view = new PanelView { DataContext = model };

        // Read by PanelView's own style and by its resize mark — this copy is the headset's, whichever
        // mode it is currently drawing (#190).
        _view.Classes.Add("headset");

        if (columnArrangements is not null)
        {
            _view.EnableColumnArrangements(columnArrangements);
        }

        if (enterResize is not null)
        {
            _view.EnableResize(enterResize);
        }

        // The Commander's own avatar frames reach the headset copy too.
        _view.Avatar.Library = avatars;
        _view.Avatar.Still = true;

        new MiniPanelServices
        {
            SettingsPage = settingsPage,
            Capabilities = capabilities,
            LearnedPhrases = learnedPhrases,
            Checklists = checklists,
            Goals = goals,
            BackfillGoals = backfillGoals,
            Activities = activities,
            Unlocks = unlocks,
            Ships = ships,
            GameState = gameState,
            BgsTick = bgsTick,
            Campaign = campaign,
            Powerplay = powerplay,
            HistoryState = historyState,
            OnFoot = onFoot,
            EngineersMemory = engineersMemory,
            CarrierHulls = carrierHulls,
            NextBar = nextBar,
            Construction = construction,
            Adventures = adventures,
            Routing = routing,
            ModulePower = modulePower,
            HullArt = hullArt,
            Clipboard = clipboard,
            Known = known,
            BuildSettingsStrip = buildSettingsStrip,
            Galaxy = galaxy,
            Visited = visited,
            StarSystem = starSystem,
            Commanders = commanders,
            Watches = watches,
            Modules = modules,
            CodexPictures = codexPictures,
            RegionFirsts = regionFirsts,
            GuardianLogs = guardianLogs,
            MissionRoutes = missionRoutes,
            Screenshots = screenshots,
            Portraits = portraits,
            AdventureDesk = adventureDesk,
            Characters = characters,
            Podcasts = podcasts,
            Music = music,
            Books = books,
            Watch = watch,
            BuildTalk = buildTalk,
        }.Furnish(_view);

        _view.EnableSearch();

        if (paneWidths is not null)
        {
            _view.EnableDraggablePanes(paneWidths);
        }

        if (spend is not null)
        {
            _view.EnableTurnDetails(spend.Show, spend.Session, spend.Detail);
        }

        if (routing?.Plans is { } plans)
        {
            // A plot lands off this surface's own tick, so the frame is marked dirty on its own account (#212).
            plans.Changed += () => _dirty = true;
        }

        // The same scaling host the desktop window zooms with, for the same reason: a render transform would
        // draw the panel larger and let the surface clip it, where a layout transform re-measures so text
        // rewraps and spacing grows with it. "Scale the big panel" and "Zoom the desktop window" are one
        // mechanism seen from two rooms.
        var pixels = settings.Current.Vr.Panel.Resolution;

        // The modals sit inside the zoom and under the handles and the bar, as they sit inside the window's
        // zoom and under its caption strip (#521).
        var zoomed = new Avalonia.Controls.Panel();
        zoomed.Children.Add(_view);
        zoomed.Children.Add(_modals);

        var framed = new Avalonia.Controls.Panel();
        framed.Children.Add(new LayoutTransformControl { LayoutTransform = _scale, Child = zoomed });

        foreach (var edge in new[] { _left, _right, _top, _bottom })
        {
            edge.Bind(Border.BackgroundProperty, edge.GetResourceObservable(Theming.ThemeManager.AKey));
            framed.Children.Add(edge);
        }

        if (stepZoom is not null && leaveResize is not null)
        {
            // Outside the LayoutTransformControl, so it does not grow or shrink with the panel's own zoom
            // — a ray needs it at one size, not the Commander's chosen reading size.
            _bar = BuildBar(stepZoom, leaveResize);
            framed.Children.Add(_bar);
        }

        _offscreen = new OffscreenSurface(framed, new PixelSize(pixels.Width, pixels.Height));

        // Anything the panel shows changing is a reason to redraw, and nothing else is.
        model.PropertyChanged += OnModelChanged;
        _view.Nav.Changed += OnNavChanged;
        _view.FullScreenChanged += _ => _dirty = true;
    }

    public bool Enabled { get; set; }

    /// <summary>This surface's own prompts (Phase 25).</summary>
    public Panel.PanelPrompts Prompts => _view.Prompts;

    /// <summary>
    /// The keyboard a ray press on a plain text box opens, which takes speech while it is up (#51).
    /// </summary>
    public Panel.OffscreenSurface Board => _offscreen;

    /// <summary>
    /// Closes the top modal, or goes back through the session's moves on this surface, and says whether there was anything to
    /// do — so the controller button stays available to whatever else wants it at a root (Phase 25).
    /// </summary>
    /// <summary>Reads the SPEND row's session figure again; safe from any thread.</summary>
    public void RefreshSessionSpend() => _view.RefreshSessionSpend();

    public bool Back()
    {
        if (_modals.Top is { } top)
        {
            top.Close();
            return true;
        }

        if (_view.LeaveFullScreen())
        {
            _dirty = true;
            return true;
        }

        return _view.GoPrevious();
    }

    /// <summary>The modal on top of this surface, if one is open.</summary>
    public Controls.ModalDialog? Modal => _modals.Top;

    /// <summary>The avatar clip this surface shows a still of, or null.</summary>
    public string? ShowingClip => _view.Avatar.ShowingClip;

    /// <summary>Where the last draw put the avatar's picture, in <see cref="DrawnSize"/> pixels, or null.</summary>
    public VrPixelRect? AvatarArea { get; private set; }

    /// <summary>Where the last draw put the video player's picture, in <see cref="DrawnSize"/> pixels, or null.</summary>
    public VrPixelRect? VideoArea { get; private set; }

    /// <summary>The pixel size of the last draw.</summary>
    public (int Width, int Height) DrawnSize { get; private set; } = PanelResolution.Default;

    /// <summary>Whether a modal, a chooser or the resize handles may be drawn over the avatar.</summary>
    public bool AvatarCovered => Modal is not null || _handlesShown || _offscreen.IsChoosing;

    /// <summary>Redraws the clocks, from the headset's own tick.</summary>
    /// <summary>
    /// Redraws the engineer pages when the Commander has moved, re-fitted or unlocked somebody (Phase
    /// 28).
    /// </summary>
    public void TickEngineers() => _dirty |= _view.TickEngineers();

    /// <summary>Rebuilds every drawn page for a newly picked Commander.</summary>
    public void CommanderPicked()
    {
        _view.CommanderPicked();
        _dirty = true;
    }

    /// <summary>Redraws the Commander pages when the journal moves them on, from the headset's own tick.</summary>
    public void TickCommander() => _dirty |= _view.TickCommander();

    /// <summary>Redraws Commander › Assets when the journal says the ship changed, from the headset's own tick.</summary>
    public void TickLoadout() => _dirty |= _view.TickLoadout();

    /// <summary>Redraws an open Ships page after the Hull pictures setting changes (#247).</summary>
    public void InvalidateLoadout()
    {
        _view.InvalidateLoadout();
        _dirty = true;
    }

    /// <summary>One beat of the wait marks on the panel and in its dialogs.</summary>
    public void TickWaiting() => _dirty |= _view.TickWaiting() | _modalWaits.Tick() | _offscreen.TickWaiting();

    /// <summary>Shows, redraws once a second and takes down a possible first's read-out on the mini panel.</summary>
    public void TickRegionFirst() => _dirty |= _view.TickRegionFirst();

    /// <summary>Redraws the Movies player or the mini panel's video when what it shows changed.</summary>
    public void TickMedia() => _dirty |= _view.TickMedia();

    /// <summary>One frame of the d47 is composing animation (asked for 2026-08-22).</summary>
    public void TickAdventures() => _dirty |= _view.TickAdventures();

    /// <summary>One step of the System page's orbit view.</summary>
    public void TickOrbits() => _dirty |= _view.TickOrbits();

    /// <summary>Redraws the route being flown, from the headset's own tick (#52).</summary>
    public void TickRouting() => _dirty |= _view.TickRouting();

    /// <summary>Lets the System page follow the Commander, from the headset's own tick.</summary>
    public void TickSearch() => _dirty |= _view.TickSearch();

    /// <summary>Where this surface currently is, for a spoken phrase to move.</summary>
    public D47.Core.Interface.PanelNavigator Nav => _view.Nav;

    /// <summary>Opens this surface's System page on one system.</summary>
    public void OpenSystem(long systemAddress) => _dirty |= _view.OpenSystem(systemAddress);

    /// <summary>Adds a chart kind to this surface's Galaxy map and fits the view to it.</summary>
    public void OpenChart(D47.Core.Knowledge.StarChartKind kind)
    {
        _view.OpenChart(kind);
        _dirty = true;
    }

    /// <summary>
    /// Takes this surface to a Find result. Redrawn once the posted reveal has run and again once its mark has
    /// cleared, since neither moves the navigator.
    /// </summary>
    public void OpenFound(D47.Core.Interface.PanelFindResult found)
    {
        _view.OpenFound(found);
        _dirty = true;

        Avalonia.Threading.Dispatcher.UIThread.Post(Invalidate, Avalonia.Threading.DispatcherPriority.ApplicationIdle);
        Avalonia.Threading.DispatcherTimer.RunOnce(Invalidate, LandingMarkCleared);
    }

    /// <summary>Longer than a settings row's landing mark lasts.</summary>
    private static readonly TimeSpan LandingMarkCleared = TimeSpan.FromSeconds(2.5);

    /// <summary>Moves the page this surface is showing, for a spoken scroll (#34).</summary>
    public D47.Core.Interface.PanelScrollOutcome Scroll(
        D47.Core.Interface.PanelScrollStep step,
        D47.Core.Interface.PanelScrollSide side)
    {
        var outcome = _view.Scroll(step, side);

        // Dirty only for a move, which is the same bargain as before and is now said precisely: "already at
        // the bottom" changes no pixel, and re-rendering for it would hand SteamVR an identical image (#263).
        _dirty |= outcome == D47.Core.Interface.PanelScrollOutcome.Moved;

        return outcome;
    }

    /// <summary>Which mode the Commander has the panel in.</summary>
    public PanelMode Mode =>
        string.Equals(_settings.Current.Vr.Mode, "mini", StringComparison.OrdinalIgnoreCase)
            ? PanelMode.Mini
            : PanelMode.Full;

    public VrSurface Surface => Mode == PanelMode.Mini ? VrSurface.PanelMini : VrSurface.PanelFull;

    public bool Visible => Enabled;

    /// <summary>
    /// The panel is the surface a hand can press or carry, so it is the one d47's own ray is cast at.
    /// </summary>
    public bool TakesPointer => true;

    /// <summary>Through <c>SetOverlayRaw</c> a redraw flickers; if no texture can be made the runtime logs it and goes up raw.</summary>
    public bool UploadsAsTexture => true;

    /// <summary>Whether the runtime draws curvature. While false the placement's curvature is 0.</summary>
    public bool Curved { get; set; } = true;

    /// <summary>Where this surface goes and what it looks like.</summary>
    public SurfacePlacement Placement
    {
        get
        {
            var placement = Settings().ToPlacement(_settings.Current.Vr.Opacity);

            if (!Curved)
            {
                placement = placement with { Curvature = 0f };
            }

            if (_reshaping is { } live)
            {
                placement = (placement with { WidthMetres = live.WidthMetres }).Sane();
            }

            return _anchor(Slot) is { } anchor
                ? placement with { Placed = anchor.Placed, PlacedAgainst = anchor.Against }
                : placement;
        }
    }

    /// <summary>Which settings slot this mode reads from.</summary>
    public string Slot => Mode == PanelMode.Mini
        ? D47.Core.Capabilities.Builtin.VrCapability.MiniSlot
        : D47.Core.Capabilities.Builtin.VrCapability.PanelSlot;

    /// <summary>The most pixels a resize drag can reach, in either mode.</summary>
    public (int Width, int Height) LargestSize => VrResize.MostPixels;

    /// <summary>How many pixels to render: a resize drag's while one is running, otherwise the slot's own.</summary>
    public (int Width, int Height) Size =>
        _reshaping?.Pixels
        ?? (Mode == PanelMode.Mini ? Settings().ResolutionOr(PanelResolution.Mini) : Settings().Resolution);

    /// <summary>Renders at a width and pixel size a resize drag has reached, ahead of settings (#107).</summary>
    public void Reshape(float widthMetres, (int Width, int Height) pixels)
    {
        if (_reshaping == (widthMetres, pixels))
        {
            return;
        }

        _reshaping = (widthMetres, pixels);
        _dirty = true;
    }

    /// <summary>Goes back to reading the slot's settings, once a drag has been written to them.</summary>
    public void Reshaped()
    {
        _reshaping = null;
        _dirty = true;
    }

    /// <summary>Draws the resize handles, with the edges a ray is on lit (#107).</summary>
    public void ShowHandles(bool shown, VrHandle lit)
    {
        lit = shown ? lit : VrHandle.None;

        // Kept outside the early return below: the density behind this inset can move between one call
        // and the next — a drag in progress, a resolution change — while the handle a ray sits on does
        // not, and only the second of those trips the guard.
        if (_bar is { } bar && shown)
        {
            bar.Margin = new Thickness(BarMarginPixels());
        }

        if (shown == _handlesShown && lit == _handlesLit)
        {
            return;
        }

        _handlesShown = shown;
        _handlesLit = lit;

        Light(_left, lit.HasFlag(VrHandle.Left), across: false);
        Light(_right, lit.HasFlag(VrHandle.Right), across: false);
        Light(_top, lit.HasFlag(VrHandle.Top), across: true);
        Light(_bottom, lit.HasFlag(VrHandle.Bottom), across: true);

        if (_bar is not null)
        {
            _bar.IsVisible = shown;
        }

        _dirty = true;

        void Light(Border edge, bool on, bool across)
        {
            edge.IsVisible = shown;
            edge.Opacity = on ? 1 : 0.55;

            if (across)
            {
                edge.Height = on ? LitEdgePixels : EdgePixels;
            }
            else
            {
                edge.Width = on ? LitEdgePixels : EdgePixels;
            }
        }
    }

    private static Border Edge(Avalonia.Layout.HorizontalAlignment across, Avalonia.Layout.VerticalAlignment down) => new()
    {
        HorizontalAlignment = across,
        VerticalAlignment = down,
        Width = across == Avalonia.Layout.HorizontalAlignment.Stretch ? double.NaN : EdgePixels,
        Height = down == Avalonia.Layout.VerticalAlignment.Stretch ? double.NaN : EdgePixels,
        IsHitTestVisible = false,
        IsVisible = false,
    };

    /// <summary>Zoom out, reset, zoom in, done — the four things a ray can already reach by hotkey or voice.</summary>
    private static StackPanel BuildBar(Action<string> stepZoom, Action leaveResize) => new()
    {
        Orientation = Avalonia.Layout.Orientation.Horizontal,
        HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center,
        VerticalAlignment = Avalonia.Layout.VerticalAlignment.Bottom,
        Spacing = Theming.Gaps.Tile,
        IsVisible = false,
        Children =
        {
            Grip("ZOOM OUT", "Zoom the panel out", () => stepZoom("out")),
            Grip(Controls.Glyphs.ResetText, "Reset the panel's zoom", () => stepZoom("reset")),
            Grip("ZOOM IN", "Zoom the panel in", () => stepZoom("in")),
            Grip("DONE", "Done resizing", leaveResize),
        },
    };

    /// <summary>One button of the bar, sized for a ray rather than a mouse.</summary>
    private static Button Grip(string word, string says, Action click)
    {
        var button = new Button
        {
            Content = word,
            MinWidth = 44,
            MinHeight = 44,
            HorizontalContentAlignment = Avalonia.Layout.HorizontalAlignment.Center,
            VerticalContentAlignment = Avalonia.Layout.VerticalAlignment.Center,
        };

        ToolTip.SetTip(button, says);
        Avalonia.Automation.AutomationProperties.SetName(button, says);

        button.Click += (_, _) => click();

        return button;
    }

    /// <summary>
    /// How far the bar sits from every edge of <c>framed</c>: more than the handle band gets at the
    /// panel's own density, so no point on it ever answers <see cref="VrResize.HandleAt"/> with
    /// anything but <see cref="VrHandle.None"/>.
    /// </summary>
    private double BarMarginPixels()
    {
        var (pixelsWide, _) = Size;
        var widthMetres = Placement.WidthMetres;

        return widthMetres <= 0f
            ? LitEdgePixels
            : (VrResize.HandleMetres * pixelsWide / widthMetres) + LitEdgePixels;
    }

    public bool IsDirty => _dirty;

    public void Observe(VrPose head)
    {
    }

    /// <summary>
    /// Which way <c>output-only</c> was last set, so the class is touched when the mode changes and not
    /// once a frame.
    /// </summary>
    private bool? _outputOnly;

    /// <summary>Mini carries no buttons, the same as the flat overlay (change-requests.md 42).</summary>
    private void KeepChromeInStep()
    {
        var outputOnly = Mode == PanelMode.Mini;

        if (_outputOnly == outputOnly)
        {
            return;
        }

        _outputOnly = outputOnly;
        _view.Classes.Set("output-only", outputOnly);
    }

    public void Draw(IntPtr destination, int rowBytes)
    {
        KeepChromeInStep();

        var (width, height) = Size;
        _offscreen.Resize(new PixelSize(width, height));
        // Following is re-asserted between the layout and the rasterise, because that is the one moment this
        // tree has a real extent to scroll to the end of.
        var rendered = _offscreen.Render(_view.KeepUp);
        _offscreen.CopyInto(destination, rowBytes);
        _dirty = false;

        DrawnSize = (width, height);
        AvatarArea = MeasureAvatar();
        VideoArea = MeasureVideo();

        Keep(rendered);
    }

    /// <summary>The avatar picture's drawn square, through the zoom, or null when no clip is on show.</summary>
    private VrPixelRect? MeasureAvatar() =>
        _view.Avatar.ShowingClip is null ? null : Measure(_view.Avatar.Picture);

    /// <summary>
    /// The video player's drawn picture, through the zoom, or null when no player with a picture is on show or any of
    /// the picture is scrolled or clipped out of sight.
    /// </summary>
    private VrPixelRect? MeasureVideo()
    {
        foreach (var visual in _offscreen.View.GetVisualDescendants())
        {
            if (visual is Image { Name: VideoPlayerPage.PictureName } picture
                && Measure(picture) is { } area
                && Unclipped(picture, area))
            {
                return area;
            }
        }

        return null;
    }

    /// <summary>Whether <paramref name="area"/> lies inside every clipping parent of <paramref name="control"/> and inside the surface.</summary>
    private bool Unclipped(Visual control, VrPixelRect area)
    {
        const double Slack = 0.5;
        var drawn = new Rect(area.X, area.Y, area.Width, area.Height).Deflate(Slack);

        for (var at = control.GetVisualParent(); at is not null; at = at.GetVisualParent())
        {
            if ((at.ClipToBounds || ReferenceEquals(at, _offscreen.View))
                && at.TransformToVisual(_offscreen.View) is { } toSurface
                && !new Rect(at.Bounds.Size).TransformToAABB(toSurface).Contains(drawn))
            {
                return false;
            }

            if (ReferenceEquals(at, _offscreen.View))
            {
                break;
            }
        }

        return true;
    }

    /// <summary>The part of <paramref name="picture"/> its source is drawn in, through the zoom, or null when it is not on show.</summary>
    private VrPixelRect? Measure(Image picture)
    {
        if (!ShownWithin(picture, _offscreen.View)
            || picture.Source is not { } source
            || picture.TransformToVisual(_offscreen.View) is not { } toSurface)
        {
            return null;
        }

        var box = new Rect(picture.Bounds.Size).TransformToAABB(toSurface);

        // Stretch.Uniform: the largest copy of the source that fits, centred.
        var fit = Math.Min(box.Width / source.Size.Width, box.Height / source.Size.Height);
        var width = source.Size.Width * fit;
        var height = source.Size.Height * fit;

        return width <= 0 || height <= 0
            ? null
            : new VrPixelRect(
                (float)(box.X + ((box.Width - width) / 2)),
                (float)(box.Y + ((box.Height - height) / 2)),
                (float)width,
                (float)height);
    }

    /// <summary>Whether the control and every parent up to <paramref name="root"/> is visible; the offscreen window never is.</summary>
    private static bool ShownWithin(Visual control, Visual root)
    {
        for (Visual? at = control; at is not null; at = at.GetVisualParent())
        {
            if (!at.IsVisible)
            {
                return false;
            }

            if (ReferenceEquals(at, root))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Writes the first frame of a session to <c>data/</c>, so what the headset was handed can be
    /// looked at rather than reasoned about.
    /// </summary>
    private void Keep(RenderTargetBitmap rendered)
    {
        if (_kept || _dumpTo is not { } folder)
        {
            return;
        }

        _kept = true;

        try
        {
            VrFrameDump.Save(rendered, Path.Combine(folder, $"vr-{Surface}.png"));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A diagnostic must never be why a frame fails.
            _ = ex;
        }
    }

    /// <summary>Re-reads the settings that change what is drawn rather than where it goes.</summary>
    public void Configure()
    {
        // Whether the resize mark beside Help can do anything, read fresh every tick because the
        // Commander can switch the controllers off with no other way to tell this surface (#190). A
        // no-op once it agrees with what is already shown.
        _view.SetControllersOn(_settings.Current.Vr.Controllers);

        if (_view.SetTabsDownTheLeft(_settings.Current.Ui.Tabs == InterfaceCapability.TabsLeft))
        {
            _dirty = true;
        }

        // Two levers, both read here and both only marking dirty when they actually moved: this runs on every
        // tick of a live session, and a surface held dirty for a setting nobody touched re-renders the whole
        // widget tree at frame rate for pixels that did not change.
        var pixels = Size;

        if (pixels != _appliedPixels)
        {
            _appliedPixels = pixels;
            _dirty = true;
        }

        var zoom = ZoomLadder.Snap(Settings().Zoom);

        if (zoom == _appliedZoom)
        {
            return;
        }

        _appliedZoom = zoom;
        _scale.ScaleX = ZoomLadder.ScaleOf(zoom);
        _scale.ScaleY = ZoomLadder.ScaleOf(zoom);
        _dirty = true;
    }

    /// <summary>The mode this surface shows, pushed onto its own view rather than onto the model.</summary>
    public void ApplyMode()
    {
        if (_view.Mode == Mode)
        {
            return;
        }

        _view.Mode = Mode;
        _dirty = true;
        SyncStoryPlayback();
    }

    /// <summary>Forces the next serve to redraw — after a reconnect, or a mode change.</summary>
    public void Invalidate() => _dirty = true;

    /// <summary>
    /// A press at a point on the quad's face, in the 0..1 the ray already answers in, and whether there
    /// was anything there to press.
    /// </summary>
    public bool Press(float u, float v)
    {
        var (width, height) = Size;
        var landed = _offscreen.Click(new Point(u * width, v * height));

        _dirty = true;

        return landed;
    }

    /// <summary>
    /// Takes hold of the scrollbar or the rule between two panes a ray is aiming at, whichever is nearer
    /// and within reach, and says whether it did.
    /// </summary>
    public bool GrabsScroll(float u, float v)
    {
        var (width, height) = Size;
        var at = new Point(u * width, v * height);

        _scrolling = _offscreen.GripNear(at, RulesReachable);

        if (_scrolling is null)
        {
            return false;
        }

        if (_scrolling is Avalonia.Controls.Primitives.ScrollBar)
        {
            Scroll(u, v);
            return true;
        }

        // A rule stays where it is until the ray moves.
        _heldAt = at;
        _scrolling.FindAncestorOfType<DrillView>()?.TakeRule(_scrolling, _offscreen.View, at);
        return true;
    }

    /// <summary>Moves the held bar or rule to where the ray is now.</summary>
    public void Scroll(float u, float v)
    {
        if (_scrolling is null)
        {
            return;
        }

        var (width, height) = Size;

        _heldAt = new Point(u * width, v * height);

        if (_scrolling is Avalonia.Controls.Primitives.ScrollBar bar)
        {
            OffscreenSurface.Aim(bar, _offscreen.View, _heldAt);
            _view.ScrollbarDragged();
        }
        else
        {
            _scrolling.FindAncestorOfType<DrillView>()?.DragRule(_scrolling, _offscreen.View, _heldAt);
        }

        _dirty = true;
    }

    /// <summary>
    /// Lets go, and a rule is remembered where it was left. Without <paramref name="decide"/>, as when the
    /// pointer is lost, a rule hides or shows no pane.
    /// </summary>
    public void ReleaseScroll(bool decide = true)
    {
        if (_scrolling is { } rule and not Avalonia.Controls.Primitives.ScrollBar)
        {
            rule.FindAncestorOfType<DrillView>()?.ReleaseRule(rule, _offscreen.View, _heldAt, decide);
            _dirty = true;
        }

        _scrolling = null;
    }

    /// <summary>Whether the rules between panes can be taken, which they cannot while anything is drawn over the page.</summary>
    private bool RulesReachable => Modal is null && !_offscreen.IsChoosing;

    /// <summary>Lights whatever the ray is resting on, so the Commander can see they have found it.</summary>
    public void Aim(float? u, float? v)
    {
        // Held beats aimed.
        if (_scrolling is not null)
        {
            _dirty |= _offscreen.Illuminate(_scrolling);
            return;
        }

        if (u is not { } across || v is not { } down)
        {
            _dirty |= _offscreen.Illuminate(null);
            return;
        }

        var (width, height) = Size;
        var lit = _offscreen.GripNear(new Point(across * width, down * height), RulesReachable);

        _dirty |= _offscreen.Illuminate(lit);
    }

    /// <summary>The scrollbar or pane rule the ray holds.</summary>
    private Control? _scrolling;

    /// <summary>Where the ray last was while holding, in surface pixels.</summary>
    private Point _heldAt;

    public void Dispose()
    {
        _model.PropertyChanged -= OnModelChanged;
        _view.Nav.Changed -= OnNavChanged;
        _offscreen.Dispose();
    }

    private VrSurfaceSettings Settings() =>
        Mode == PanelMode.Mini ? _settings.Current.Vr.Mini : _settings.Current.Vr.Panel;

    private void OnModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        _dirty = true;

        if (e.PropertyName == nameof(PanelViewModel.StoryPlayback))
        {
            Avalonia.Threading.Dispatcher.UIThread.Post(SyncStoryPlayback);
        }
    }

    /// <summary>Shows the story playback box while the big panel is up and the model says a story plays.</summary>
    internal void SyncStoryPlayback()
    {
        var wanted = _model.StoryPlayback && Mode == PanelMode.Full && _storyPlaybackBox is not null;

        if (!wanted)
        {
            _playbackBox?.Dismiss();
            return;
        }

        if (_playbackBox is not null)
        {
            return;
        }

        var dialog = _storyPlaybackBox!();

        _playbackBox = dialog;
        dialog.Closed += (_, _) =>
        {
            _playbackBox = null;
            _dirty = true;
        };
        _ = _modals.Show(dialog);
        _dirty = true;
    }

    private void OnNavChanged(object? sender, EventArgs e) => _dirty = true;
}
