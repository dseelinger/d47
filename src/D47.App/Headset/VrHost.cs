using System.Numerics;
using Avalonia.Controls;
using Avalonia.Threading;
using D47.App.Panel;
using D47.Core.Audio;
using D47.Core.Capabilities.Builtin;
using D47.Core.Configuration;
using D47.Core.Modules;
using D47.Core.Ticking;
using D47.Core.Vr;
using D47.Vr;
using D47.Vr.Binding;
using Microsoft.Extensions.Logging;

namespace D47.App.Headset;

/// <summary>
/// Wires the headset into the running app: the surfaces, the runtime, the state machine, and the one
/// tick that drives all three.
/// </summary>
public sealed class VrHost : IDisposable
{
    private readonly SettingsService _settings;
    private readonly ViewStateStore _viewState;
    private readonly Dictionary<string, SurfaceAnchor> _anchors;
    private readonly VrLifecycle _lifecycle;
    private readonly IVrSession _runtime;
    private readonly VrPanelSurface _panel;
    private readonly VrAvatarSurface _avatar;
    private readonly VrCaptionSurface _captions;
    private readonly CaptionLayer _layer;
    private readonly VideoCaptions _videoCaptions;
    private readonly ModuleCaptions? _moduleCaptions;
    private readonly WatchHost? _watch;
    private readonly ILogger<VrHost> _logger;

    private int _pending;
    private bool _disposed;

    /// <summary>
    /// Where and when the trigger went down, while it is still undecided whether this is a press or a
    /// carry.
    /// </summary>
    private Press? _pressed;

    /// <summary>Whether the press that is running took hold of a scrollbar rather than the panel.</summary>
    private bool _scrolling;

    private readonly record struct Press(DateTimeOffset At, float U, float V);

    /// <summary>The frozen offset between the hand and the panel, while the panel is being carried.</summary>
    /// <param name="Carrying">
    /// The grab a hand is holding the panel by, and the device holding it, or null when nobody is
    /// (#30).
    /// </param>
    /// <param name="Resizing">The device holding a resize handle, or null.</param>
    private sealed record AimGeometry(
        VrPose Resting,
        VrExtent Extent,
        float Curvature,
        (Matrix4x4 Grab, uint Device, VrSurface Surface)? Carrying = null,
        uint? Resizing = null);

    private AimGeometry? _aimGeometry;

    private readonly VrStickScroll _stickScroll = new();

    private readonly MotionControllerButtons _buttons;

    /// <summary>The last hands the aim loop read, for the serve to act on.</summary>
    private IReadOnlyList<VrHand> _aimHands = [];

    /// <summary>The cursor the tick worked out from <c>onHandle</c>, for the aim loop to show (#191).</summary>
    private volatile VrCursor _cursorKind = VrCursor.Ring;

    private Matrix4x4? _carrying;

    private uint _carryingHand;

    /// <summary>Whether the panels answer to their edges (#107). Set from a tool call, read by the tick.</summary>
    private volatile bool _resizeMode;

    private volatile bool _panelHidden;

    /// <summary>The resize drag a hand is holding, and the device holding it.</summary>
    private VrResizeGrab? _resizing;

    private uint _resizingHand;

    /// <summary>The last time a tick supplied.</summary>
    private DateTimeOffset _now = DateTimeOffset.MinValue;

    private VrHost(
        SettingsService settings,
        ViewStateStore viewState,
        VrPanelSurface panel,
        VrAvatarSurface avatar,
        VrCaptionSurface captions,
        CaptionLayer layer,
        IVrSession runtime,
        VrLifecycle lifecycle,
        MotionControllerButtons buttons,
        WatchHost? watch,
        ModuleCaptions? moduleCaptions,
        ILogger<VrHost> logger)
    {
        _settings = settings;
        _viewState = viewState;
        _anchors = new Dictionary<string, SurfaceAnchor>(viewState.Load().VrAnchors, StringComparer.Ordinal);
        _panel = panel;
        _avatar = avatar;
        _captions = captions;
        _layer = layer;
        _videoCaptions = new VideoCaptions(layer);
        _moduleCaptions = moduleCaptions;
        _watch = watch;
        _runtime = runtime;
        _lifecycle = lifecycle;
        _buttons = buttons;
        _logger = logger;
    }

    public VrState State => _lifecycle.State;

    public string? Reason => _lifecycle.Reason;

    /// <summary>The SteamVR session while d47 is attached to it, otherwise null (#601).</summary>
    public SteamVrRuntime? Session => _lifecycle.State == VrState.Active ? (_runtime as HeadsetRuntime)?.SteamVr as SteamVrRuntime : null;

    /// <summary>The OpenXR layer session while d47 serves the headset through it, otherwise null.</summary>
    public OpenXrLayerRuntime? Layer => _lifecycle.State == VrState.Active ? (_runtime as HeadsetRuntime)?.Layer : null;

    /// <summary>
    /// The headset panel's own prompts, so a spoken value can reach a chooser the Commander opened in
    /// the headset rather than only one they opened in the window (Phase 25).
    /// </summary>
    public Panel.PanelPrompts Prompts => _panel.Prompts;

    /// <summary>
    /// The headset panel's drawn keyboard, so a value can be spelled onto it rather than only rayed
    /// key by key (#51).
    /// </summary>
    public D47.Core.Interface.IHearsText Board => _panel.Board;

    /// <summary>Where the headset panel is, so a spoken phrase can move it (Phase 25).</summary>
    public D47.Core.Interface.PanelNavigator Nav => _panel.Nav;

    /// <summary>Rebuilds every drawn page for a newly picked Commander.</summary>
    public void CommanderPicked() => _panel.CommanderPicked();

    /// <summary>How far down the headset panel is, so a spoken scroll can move it (#34).</summary>
    public D47.Core.Interface.PanelScrollOutcome Scroll(
        D47.Core.Interface.PanelScrollStep step,
        D47.Core.Interface.PanelScrollSide side) =>
        _panel.Scroll(step, side);

    /// <summary>Opens the headset's System page on one system. Call on the UI thread.</summary>
    public void RefreshSessionSpend() => _panel.RefreshSessionSpend();

    public void OpenSystem(long systemAddress) => _panel.OpenSystem(systemAddress);

    /// <summary>Adds a chart kind to the headset's Galaxy map. Call on the UI thread.</summary>
    public void OpenChart(D47.Core.Knowledge.StarChartKind kind) => _panel.OpenChart(kind);

    /// <summary>Takes the headset panel to a Find result. Call on the UI thread.</summary>
    public void OpenFound(D47.Core.Interface.PanelFindResult found) => _panel.OpenFound(found);

    /// <summary>Builds the headset path and subscribes it to the tick loop.</summary>
    public static VrHost Start(
        PanelViewModel model,
        AudioArbiter audio,
        SettingsService settings,
        ViewStateStore viewState,
        TickLoop tick,
        D47.Core.AppPaths paths,
        D47.Core.Storage.IFileSystem files,
        ILoggerFactory loggers,
        D47.Core.Interface.AvatarLibrary? avatars = null,
        string? dumpTo = null,
        Func<Control>? settingsPage = null,
        D47.Core.Checklists.ChecklistService? checklists = null,
        D47.Core.Ships.ShipPlanService? ships = null,
        Func<D47.Core.Journal.CommanderGameState?>? gameState = null,
        D47.Core.Loadout.OnFootPlanService? onFoot = null,
        D47.Core.Engineers.EngineerPlanService? unlocks = null,
        D47.Core.Goals.GoalBook? goals = null,
        Action? backfillGoals = null,
        Panel.AdventureSurface? adventures = null,
        D47.Core.Capabilities.CapabilityRegistry? capabilities = null,
        Panel.RoutingSurface? routing = null,
        Func<D47.Core.Journal.ModulePower>? modulePower = null,
        Func<bool>? hullArt = null,
        Panel.EngineerDirectoryMemory? engineersMemory = null,
        D47.Core.Capabilities.Builtin.IClipboard? clipboard = null,
        D47.Core.Knowledge.SystemsInPlay? known = null,

        // The same builder the window uses for a tab's own strip, on the same terms as settingsPage
        // above (#218).
        Func<string, Control?>? buildSettingsStrip = null,
        Func<D47.Core.Knowledge.IGalaxyService?>? galaxy = null,
        Func<string?, long, D47.Core.Journal.VisitState>? visited = null,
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
        D47.Core.Conversation.LearnedPhrasesStore? learnedPhrases = null,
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

        // Where the ray left the rules between panes, stored apart from the window's.
        Panel.PaneWidthMemory? paneWidths = null,

        // Which columns each table shows, stored apart from the window's.
        Panel.ColumnArrangementMemory? columnArrangements = null,
        Func<D47.App.Controls.StoryPlaybackDialog>? storyPlayback = null,

        // The motion controllers' buttons, which the aim loop reads and the stick poll binds.
        MotionControllerButtons? controllerButtons = null,

        // The sentence each module's own audio is speaking, read on every headset tick.
        Func<IReadOnlyList<ModuleCaption>>? moduleCaptions = null)
    {
        VrHost? self = null;

        var panel = new VrPanelSurface(
            model, settings, slot => self?.AnchorFor(slot), avatars, dumpTo, settingsPage,
            checklists, ships, gameState, onFoot, unlocks, goals,
            backfillGoals, adventures, capabilities, routing,
            modulePower, hullArt, engineersMemory, clipboard, known,
            buildSettingsStrip: buildSettingsStrip,
            galaxy: galaxy,
            visited: visited,
            starSystem: starSystem,
            activities: activities,
            construction: construction,
            commanders: commanders,
            watches: watches,
            codexPictures: codexPictures,
            regionFirsts: regionFirsts,
            guardianLogs: guardianLogs,
            missionRoutes: missionRoutes,
            screenshots: screenshots,
            learnedPhrases: learnedPhrases,
            adventureDesk: adventureDesk,
            characters: characters,
            podcasts: podcasts,
            music: music,
            books: books,
            watch: watch,
            buildTalk: buildTalk,
            spend: spend,
            bgsTick: bgsTick,
            campaign: campaign,
            powerplay: powerplay,
            historyState: historyState,
            carrierHulls: carrierHulls,
            nextBar: nextBar,
            modules: modules,
            paneWidths: paneWidths,
            columnArrangements: columnArrangements,
            storyPlayback: storyPlayback,
            portraits: new Panel.SpeakerPortraits(new D47.Core.Interface.SpeakerPictures(files, paths), loggers.CreateLogger<Panel.SpeakerPortraits>()),

            // A ray's own way into and out of resize mode (#190) — the header glyph and the bar the
            // handles carry.
            enterResize: () => self?.Resize(true),
            stepZoom: direction => VrCapability.StepZoom(settings, direction, SettingsCaller.Panel),
            leaveResize: () => self?.Resize(false));
        var layer = new CaptionLayer { Settings = settings.Current.Vr.Captions };
        var captions = new VrCaptionSurface(layer);

        // After the panel, so it reads the avatar's place from the panel's draw in the same serve.
        var avatar = new VrAvatarSurface(panel);

        // Its pictures go up from each runtime's presenter thread, on a device of its own.
        var video = new VrVideoSurface(panel, () => watch?.Video.Frame);

        var steamVr = new SteamVrRuntime(
            [panel, avatar, captions],
            loggers.CreateLogger<SteamVrRuntime>(),
            OpenVrBinding.Instance,
            new D3D11TextureDevice(),
            files,
            paths.VrActions,
            video,
            new D3D11TextureDevice());
        var throughTheLayer = new OpenXrLayerRuntime(
            [panel, avatar, captions],
            loggers.CreateLogger<OpenXrLayerRuntime>(),
            new XrSharedBlock(),
            new D3D11TextureDevice(),
            video,
            new D3D11TextureDevice(),
            eyes: new D3D11EyeReader());
        var runtime = new HeadsetRuntime(
            steamVr,
            throughTheLayer,
            () => settings.Current.Vr.OpenXrLayer,
            loggers.CreateLogger<HeadsetRuntime>());
        var lifecycle = new VrLifecycle(runtime, loggers.CreateLogger<VrLifecycle>());

        var host = self = new VrHost(
            settings, viewState, panel, avatar, captions, layer, runtime, lifecycle,
            controllerButtons ?? new MotionControllerButtons(),
            watch,
            moduleCaptions is null
                ? null
                : new ModuleCaptions(layer, moduleCaptions, id => settings.Current.ModuleFor(id).Muted, () => audio.Speaking),
            loggers.CreateLogger<VrHost>());

        host.Configure();
        settings.Changed += change => Dispatcher.UIThread.Post(() =>
        {
            host.Configure();

            if (change.Key == ShipsCapability.HullArtKey
                || change.Key.StartsWith("speech.", StringComparison.Ordinal))
            {
                panel.InvalidateLoadout();
            }
        });

        // Captions are driven by what is audible rather than by what was generated, which is what keeps them
        // in step with a reply that got interrupted, superseded or dropped: the arbiter is the one place that
        // knows what is actually coming out of the speaker.
        audio.ActivityChanged += activity => Dispatcher.UIThread.Post(() => host.Heard(activity));
        audio.Silenced += () => Dispatcher.UIThread.Post(layer.Silence);

        tick.Add("vr", host.OnTick);
        return host;
    }

    /// <summary>Moves the panel that is on screen one or more steps (#199).</summary>
    public VrNudgeOutcome Nudge(VrNudge nudge, int steps)
    {
        var slot = _panel.Mode == PanelMode.Mini ? VrCapability.MiniSlot : VrCapability.PanelSlot;
        var head = _runtime.Head is { IsFinite: true } seen ? seen : (VrPose?)null;

        var anchor = _panel.Placement.Lock == SurfaceLock.WorldLocked
                     && _anchors.TryGetValue(slot, out var existing)
            ? existing
            : null;

        var down = anchor is not null;

        if (anchor is null)
        {
            if (RestingNow() is not { } rest)
            {
                return VrNudgeOutcome.NoHeadset;
            }

            anchor = Anchor(rest.Where, rest.Head);
        }

        _anchors[slot] = new SurfaceAnchor
        {
            Placed = PoseSettings.From(VrNudges.Apply(anchor.Placed.ToPose(), nudge, steps)),

            // Against the head as it is now, when there is one.
            PlacedAgainst = head is { } now ? PoseSettings.From(now) : anchor.PlacedAgainst,
        };

        Remember();
        _panel.Invalidate();

        if (!down)
        {
            var locked = _settings.Apply(VrCapability.LockKey(slot), "world", SettingsCaller.Hotkey);

            if (locked.Status != SettingApplyStatus.Applied)
            {
                // Said out loud for the same reason the carry says it: from inside a headset the panel moves
                // once and then springs back to the head, with nothing anywhere saying the setting refused.
                _logger.LogWarning(
                    "The panel was nudged but {Key} would not go to world: {Status} — {Detail}",
                    VrCapability.LockKey(slot),
                    locked.Status,
                    locked.Message);
            }
        }

        _logger.LogInformation(
            "The {Slot} panel was nudged {Nudge} by {Steps} step(s){Rested}",
            slot,
            nudge,
            VrNudges.Steps(steps),
            down ? string.Empty : ", having first been put down in front of the Commander");

        return down ? VrNudgeOutcome.Moved : VrNudgeOutcome.PutDown;
    }

    /// <summary>Places the panel that is on screen along the line the headset is facing (#161).</summary>
    public VrGazeOutcome PlaceWhereLooking()
    {
        if (_runtime.Head is not { IsFinite: true } head)
        {
            return VrGazeOutcome.NoHeadset;
        }

        var slot = _panel.Mode == PanelMode.Mini ? VrCapability.MiniSlot : VrCapability.PanelSlot;
        var placement = _panel.Placement;
        var down = placement.Lock == SurfaceLock.WorldLocked;

        var distance = down && _anchors.TryGetValue(slot, out var existing)
            ? Vector3.Distance(head.Position, existing.Placed.ToPose().Position)
            : placement.DistanceMetres;

        _anchors[slot] = Anchor(VrPlacementMath.Gazed(head, distance), head);

        Remember();
        _panel.Invalidate();

        if (!down)
        {
            var locked = _settings.Apply(VrCapability.LockKey(slot), "world", SettingsCaller.Hotkey);

            if (locked.Status != SettingApplyStatus.Applied)
            {
                _logger.LogWarning(
                    "The panel was placed where the Commander is looking but {Key} would not go to world: {Status} — {Detail}",
                    VrCapability.LockKey(slot),
                    locked.Status,
                    locked.Message);
            }
        }

        _logger.LogInformation(
            "The {Slot} panel was placed {Distance:0.00} m along the headset's forward line",
            slot,
            distance);

        return VrGazeOutcome.Placed;
    }

    /// <summary>Read by the toggle hotkey, so it can flip resize mode rather than always turning it on (#189).</summary>
    public bool ResizeMode => _resizeMode;

    /// <summary>Puts the panels into resize mode or takes them out of it (#107).</summary>
    public VrResizeOutcome Resize(bool on)
    {
        if (!on)
        {
            _resizeMode = false;
            return VrResizeOutcome.Off;
        }

        if (!_settings.Current.Vr.Controllers)
        {
            return VrResizeOutcome.NoControllers;
        }

        if (_lifecycle.State != VrState.Active)
        {
            return VrResizeOutcome.NoHeadset;
        }

        _resizeMode = true;
        _logger.LogInformation("The headset panels are in resize mode");

        return VrResizeOutcome.On;
    }

    /// <summary>Hides the panel, its avatar and its video, or shows them again. Not saved; leaves resize mode when hiding.</summary>
    public void SetPanelHidden(bool hidden)
    {
        _panelHidden = hidden;

        if (hidden)
        {
            _resizeMode = false;
        }
    }

    /// <summary>Where a surface was put down, if it has been.</summary>
    public (VrPose Placed, VrPose Against)? AnchorFor(string slot) =>
        _anchors.TryGetValue(slot, out var anchor)
            ? (anchor.Placed.ToPose(), anchor.PlacedAgainst.ToPose())
            : null;

    public void Dispose()
    {
        _disposed = true;

        // Stopped and joined before the runtime goes, because this thread makes OpenVR calls and a session
        // pulled out from under one of them is the shape of fault that takes vrclient down rather than
        // throwing something catchable.
        _aimLoop?.Dispose();
        _aimLoop = null;

        _lifecycle.Stop();
        _runtime.Stop();
        _captions.Dispose();
        _avatar.Dispose();
        _panel.Dispose();
    }

    /// <summary>Runs only while there is a session to place a ray in.</summary>
    private VrAimLoop? _aimLoop;

    /// <summary>What is audible, turned into captions.</summary>
    private void Heard(AudioActivity activity)
    {
        if (activity.Caption is { Length: > 0 } caption)
        {
            // With the clip's identity, so the same one reported again — which happens on every change to
            // anything else audible — is one caption and not two.
            _layer.Say(caption, _now, activity.Utterance);
            return;
        }

        if (activity.Channel is null)
        {
            _layer.Quiet(_now);
        }
    }

    private void Configure()
    {
        // Before the surfaces, because it decides whether there is a pointer at all (#198).
        _runtime.Pointing = _settings.Current.Vr.Controllers;

        _captions.Configure(_settings.Current.Vr.Captions);
        _panel.Configure();
        _panel.ApplyMode();
    }

    private void OnTick(TickContext context)
    {
        // Coalesced.
        if (Interlocked.Exchange(ref _pending, 1) == 1)
        {
            return;
        }

        Dispatcher.UIThread.Post(() =>
        {
            Interlocked.Exchange(ref _pending, 0);

            // Before the serve, so a change is in the frame this tick draws rather than in the next one.
            _panel.TickEngineers();

            // And one frame of the "d47 is composing" animation, which is the third reason a headset panel
            // changes with the Commander having done nothing (asked for 2026-08-22).
            _panel.TickAdventures();

            // And the wait marks, which move only on this tick.
            _panel.TickWaiting();

            // And the orbit view on the System page, which has no frames of its own off-screen.
            _panel.TickOrbits();

            // And the route being flown, which is the fourth: a jump moves the Progress page with nothing
            // having been pressed (#52).
            _panel.TickRouting();

            // And the System page, which redraws on an arrival or a Spansh answer.
            _panel.TickSearch();

            // And the fleet, for the same reason as Engineers above: nothing has to happen for the ship
            // underneath the Commander to change (#53).
            _panel.TickLoadout();

            // And Commander › Progress, which a Reputation or Progress event moves on (#552).
            _panel.TickCommander();

            // And a possible first's read-out on the mini panel, whose line shortens once a second (#2598).
            _panel.TickRegionFirst();

            // And the Media readouts that move while playing: the Movies player, the mini panel video, the Music and Podcasts seek bars and the mini music read-out (#2729).
            _panel.TickMedia();

            Serve(context.Now);
        });
    }

    private void Serve(DateTimeOffset now)
    {
        if (_disposed)
        {
            return;
        }

        // Also while the overlays are off, so the band is up to date when they come on.
        _moduleCaptions?.Serve(now);

        var wanted = _settings.Current.Vr.Enabled;

        if (!wanted)
        {
            _buttons.Clear();
            _watch?.FollowHeadset(false);

            if (_lifecycle.State == VrState.Active)
            {
                _logger.LogInformation("The headset overlays are switched off; giving the session back");
                _lifecycle.Stop();
            }

            return;
        }

        _now = now;
        _panel.Enabled = !_panelHidden;
        _captions.Enabled = _settings.Current.Vr.Captions.Enabled;
        _layer.Tick(now);
        _videoCaptions.Serve(_watch, _panel.VideoArea is not null);
        _avatar.Advance(now);

        try
        {
            _lifecycle.Tick(now);
            _watch?.FollowHeadset(_lifecycle.State == VrState.Active);

            // The ray tests read the panel's placement, so a flat route makes them flat too.
            _panel.Curved = _runtime.SupportsCurvature;

            if (_lifecycle.State == VrState.Active)
            {
                if (_runtime.Pointing)
                {
                    _runtime.PrepareInput();
                }

                RestIfNeverPlaced();
                Carry();

                // Started after the first Carry rather than before it, so the loop's first frame has a
                // published geometry to aim at instead of returning empty-handed.
                if (_runtime.Pointing)
                {
                    _aimLoop ??= new VrAimLoop(Aim, _logger).Start();
                }
                else if (_aimLoop is { } running)
                {
                    _aimLoop = null;
                    running.Dispose();
                }
            }
            else
            {
                _buttons.Clear();
            }
        }
        catch (Exception ex)
        {
            // The runtime going away underneath is a fact about the machine rather than a defect of ours, and
            // it must not take the desktop panel down with it.
            _logger.LogError(ex, "The headset path threw; the session will be rebuilt");
            _lifecycle.Stop();
        }
    }

    /// <summary>
    /// Puts a world-locked panel somewhere the first time it is ever shown
    /// (docs/plans/change-requests.md item 9).
    /// </summary>
    private void RestIfNeverPlaced()
    {
        var slot = _panel.Mode == PanelMode.Mini ? VrCapability.MiniSlot : VrCapability.PanelSlot;

        if (_carrying is not null
            || _anchors.ContainsKey(slot)
            || _panel.Placement.Lock != SurfaceLock.WorldLocked)
        {
            return;
        }

        if (RestingNow() is not { } rest)
        {
            return;
        }

        _anchors[slot] = Anchor(rest.Where, rest.Head);
        Remember();

        _logger.LogInformation(
            "The {Slot} panel had never been placed; resting it {Distance:0.00} m ahead with its top at {Top:0.00} m",
            slot,
            _panel.Placement.DistanceMetres,
            rest.Where.Position.Y + (rest.QuadHeight / 2f));
    }

    /// <summary>
    /// Where the panel on screen would come to rest right now, and the head it would rest against.
    /// </summary>
    private (VrPose Where, VrPose Head, float QuadHeight)? RestingNow()
    {
        if (_runtime.Head is not { IsFinite: true } head)
        {
            return null;
        }

        var placement = _panel.Placement;
        var (width, height) = _panel.Size;

        // The quad's height is not settable — it follows from the texture's aspect off the configured width —
        // so the height that puts the top edge anywhere has to be computed from both.
        var quadHeight = placement.WidthMetres * height / width;

        var resting = VrPlacementMath.Resting(
            head,
            placement.DistanceMetres,
            VrPlacementMath.KneeHeight(head.Position.Y),
            quadHeight);

        return (resting, head, quadHeight);
    }

    /// <summary>Grab-to-move, and the guidance that makes it possible to aim.</summary>
    private void Carry()
    {
        // The withdrawal (#198).
        if (!_runtime.Pointing)
        {
            Withdraw();
            return;
        }

        // Asked of the surface rather than assumed here.
        if (_panelHidden || !_panel.TakesPointer || _runtime.Head is not { } head)
        {
            // Withdrawn before the return, so the aim loop stops placing a ray against geometry this serve
            // has just declined to stand behind.
            Volatile.Write(ref _aimGeometry, null);

            // A claim made on the last frame that got past this line would otherwise stand for as long as
            // this line keeps returning — see VrActionInput.Release.
            _runtime.ReleaseInput();
            return;
        }

        var slot = _panel.Mode == PanelMode.Mini ? VrCapability.MiniSlot : VrCapability.PanelSlot;
        var placement = _panel.Placement;
        var resting = placement.Where(head);
        var (width, height) = _panel.Size;
        var extent = new VrExtent(placement.WidthMetres, (float)width / Math.Max(1, height));

        // Published for the aim loop, which places the ray against it at frame rate (#19) and the panel too
        // while a hand is carrying it (#30).
        Volatile.Write(
            ref _aimGeometry,
            new AimGeometry(
                resting,
                extent,
                placement.Curvature,
                _carrying is { } grab ? (grab, _carryingHand, _panel.Surface) : null,
                _resizing is not null ? _resizingHand : null));

        // What the aim loop last saw, rather than a read of our own: the pose read has one owner.
        var hands = Volatile.Read(ref _aimHands);
        var found = VrRay.PointingAt(hands, resting, extent, placement.Curvature);

        // Claimed only while a ray is on the panel or a carry is already running — the second because a hand
        // can swing the panel far enough that its own ray leaves it, and dropping the claim there would drop
        // the panel mid-move.
        // A trigger or grip that went down with its ray off the panel stays with the action bound to it.
        var held = _runtime.TriggerHeld(found is not null || _carrying is not null || _resizing is not null)
                   && !_buttons.KeepsFromThePanel(VrButton.Trigger, _now);

        // Back, on the grip (Phase 25), which leaves resize mode instead while the panel is in it.
        if (_runtime.BackPressed() && !_buttons.KeepsFromThePanel(VrButton.Grip, _now) && _resizing is null)
        {
            if (_resizeMode)
            {
                _resizeMode = false;
                _logger.LogInformation("Resize mode was left from the grip");
            }
            else if (_panel.Back())
            {
                _panel.Invalidate();
            }
        }

        var resizeMode = _resizeMode;

        var onHandle = _resizing?.Handle
            ?? (resizeMode && found is { } aimed
                ? VrResize.HandleAt(aimed.Hit.U, aimed.Hit.V, extent)
                : VrHandle.None);

        _panel.ShowHandles(resizeMode || _resizing is not null, onHandle);
        _cursorKind = VrCursors.For(onHandle);

        // What the ray is resting on, lit so the Commander can see they have found it.
        _panel.Aim(found?.Hit.U, found?.Hit.V);

        var stickBound = found is { } pointer && _buttons.KeepsTheStickFromThePanel(pointer.Hand.Device, _now);

        if (_stickScroll.Step(hands, found?.Hand.Device, _carrying is not null || _resizing is not null || _scrolling || stickBound, _now) is { } stick)
        {
            _panel.Scroll(stick, D47.Core.Interface.PanelScrollSide.Either);
        }

        if (!held)
        {
            if (_resizing is not null)
            {
                LetGoOfTheHandle(slot);
                return;
            }

            if (_scrolling)
            {
                _scrolling = false;
                _panel.ReleaseScroll();
                _pressed = null;
                return;
            }

            if (_pressed is { } tap && _carrying is null)
            {
                // Let go without ever having moved or dwelt: a press, not a carry.
                _pressed = null;
                PanelPressed?.Invoke();

                try
                {
                    if (_panel.Press(tap.U, tap.V))
                    {
                        _logger.LogDebug("The panel was pressed at {U:0.00}, {V:0.00}", tap.U, tap.V);
                    }
                }
                catch (Exception ex)
                {
                    // A press must never be able to take the app down.
                    _logger.LogError(ex, "A press on the panel threw at {U:0.00}, {V:0.00}", tap.U, tap.V);
                }
            }

            _pressed = null;

            if (_carrying is not null)
            {
                // Written once, on release.
                _carrying = null;
                Remember();
                _logger.LogDebug("The panel was put down");
            }

            return;
        }

        if (_resizing is { } resize)
        {
            // The hand that took the handle, and only that one.
            if (Holding(hands, _resizingHand) is { } puller)
            {
                var shape = VrResize.Drag(resize, puller.Aim);

                _anchors[slot] = Anchor(shape.Pose, head);
                _panel.Reshape(shape.WidthMetres, (shape.PixelsWide, shape.PixelsTall));
            }

            return;
        }

        if (_carrying is null)
        {
            if (found is not { } start)
            {
                return;
            }

            // One button does both, so the gesture has to say which.
            if (_pressed is not { } pressed)
            {
                // In resize mode a press that lands on a handle is a resize, decided here and not revisited.
                if (onHandle != VrHandle.None
                    && VrResize.Grab(
                        new VrPanelShape(resting, placement.WidthMetres, width, height),
                        onHandle,
                        start.Hand.Aim) is { } handle)
                {
                    TakeHoldOfAHandle(slot, handle, start.Hand.Device, resting, head);
                    return;
                }

                _pressed = new Press(_now, start.Hit.U, start.Hit.V);

                // A hand that came down on a scrollbar is scrolling, not carrying — decided at the moment of
                // the press and not revisited, so a drag that wanders off the bar keeps scrolling rather than
                // suddenly picking the panel up.
                _scrolling = _panel.GrabsScroll(start.Hit.U, start.Hit.V);
                return;
            }

            if (_scrolling)
            {
                _panel.Scroll(start.Hit.U, start.Hit.V);
                return;
            }

            if (!VrPress.BecomesACarry(_now - pressed.At, pressed.U, pressed.V, start.Hit.U, start.Hit.V))
            {
                return;
            }

            _pressed = null;

            _carrying = VrPlacementMath.Grab(start.Hand.Aim, resting);
            _carryingHand = start.Hand.Device;

            // Picking it up means putting it somewhere, so it becomes world-locked.
            var locked = _settings.Apply(VrCapability.LockKey(slot), "world", SettingsCaller.Hotkey);

            if (locked.Status != SettingApplyStatus.Applied)
            {
                // Said out loud, because the failure is otherwise invisible from inside a headset: the panel
                // is carried perfectly and springs back to the head on release, and nothing anywhere says the
                // setting refused to move.
                _logger.LogWarning(
                    "The panel was picked up but {Key} would not go to world: {Status} — {Detail}",
                    VrCapability.LockKey(slot),
                    locked.Status,
                    locked.Message);
            }

            _logger.LogDebug("The panel was picked up by device {Device}", start.Hand.Device);
            return;
        }

        // The hand that took it, and only that one.
        if (Holding(hands, _carryingHand) is not { } carrier)
        {
            return;
        }

        _anchors[slot] = Anchor(VrPlacementMath.Carried(_carrying.Value, carrier.Aim), head);
    }

    /// <summary>Starts a resize drag, putting the panel down in the room first if it was riding the head.</summary>
    private void TakeHoldOfAHandle(string slot, VrResizeGrab grab, uint device, VrPose resting, VrPose head)
    {
        _resizing = grab;
        _resizingHand = device;
        _anchors[slot] = Anchor(resting, head);

        if (_panel.Placement.Lock != SurfaceLock.WorldLocked)
        {
            var locked = _settings.Apply(VrCapability.LockKey(slot), "world", SettingsCaller.Hotkey);

            if (locked.Status != SettingApplyStatus.Applied)
            {
                _logger.LogWarning(
                    "The panel's handle was taken but {Key} would not go to world: {Status} — {Detail}",
                    VrCapability.LockKey(slot),
                    locked.Status,
                    locked.Message);
            }
        }

        _logger.LogDebug("The {Slot} panel's {Handle} handle was taken by device {Device}", slot, grab.Handle, device);
    }

    /// <summary>Ends a resize drag, writing the size and pixels it reached to the slot's settings.</summary>
    private void LetGoOfTheHandle(string slot)
    {
        _resizing = null;

        var width = Math.Round((double)_panel.Placement.WidthMetres, 3);
        var pixels = D47.Core.Interface.PanelResolution.Describe(_panel.Size);

        _settings.Replace(
            "the headset panel was resized",
            s => slot == VrCapability.MiniSlot
                ? s with { Vr = s.Vr with { Mini = s.Vr.Mini with { Width = width, Pixels = pixels } } }
                : s with { Vr = s.Vr with { Panel = s.Vr.Panel with { Width = width, Pixels = pixels } } });

        _panel.Reshaped();
        Remember();

        _logger.LogInformation("The {Slot} panel was resized to {Width} m at {Pixels}", slot, width, pixels);
    }

    /// <summary>
    /// Lets go of everything a pointer was holding, because there is no longer a pointer (#198).
    /// </summary>
    private void Withdraw()
    {
        // Withdrawn first, so the aim loop — if this is the tick that raced its shutdown — stops placing a
        // ray against geometry this serve has declined to stand behind.
        Volatile.Write(ref _aimGeometry, null);
        _buttons.Clear();

        // A claim standing from before the row moved would otherwise stand until the session ended.
        _runtime.ReleaseInput();

        if (_scrolling)
        {
            _scrolling = false;
            _panel.ReleaseScroll(decide: false);
        }

        _pressed = null;

        _resizeMode = false;

        if (_resizing is not null)
        {
            LetGoOfTheHandle(_panel.Slot);
        }

        _panel.ShowHandles(false, VrHandle.None);
        _cursorKind = VrCursor.Ring;

        if (_carrying is not null)
        {
            // Put down where it had got to, and written, exactly as letting go of the trigger does.
            _carrying = null;
            Remember();
            _logger.LogInformation("The motion controllers were withdrawn mid-carry; the panel is down where it was");
        }

        _panel.Aim(null, null);
    }

    /// <summary>
    /// One frame of the hands and the aim ray, from <see cref="VrAimLoop"/> and never from the tick (#19). The
    /// hands are read with or without a panel to aim at, for the buttons bound to them.
    /// </summary>
    private void Aim()
    {
        var geometry = Volatile.Read(ref _aimGeometry);
        var (hands, head) = _runtime.HandsAndHead();

        // Published before the ray is placed, so the next tick's decision sees what this frame saw rather
        // than what the frame before it did.
        Volatile.Write(ref _aimHands, hands);

        _buttons.Observe(hands, hand => geometry is not null && PanelTakes(geometry, hand), DateTimeOffset.Now);

        if (geometry is null || head is not { } where)
        {
            return;
        }

        // A panel being carried follows the hand at frame rate rather than at the tick's ten (#30).
        if (geometry.Carrying is { } carry)
        {
            foreach (var hand in hands)
            {
                if (hand.Device == carry.Device)
                {
                    _runtime.Reposition(carry.Surface, VrPlacementMath.Carried(carry.Grab, hand.Aim));
                    break;
                }
            }
        }

        // Read fresh in the same call as the hands.
        Guide(
            hands,
            VrRay.PointingAt(hands, geometry.Resting, geometry.Extent, geometry.Curvature),
            geometry.Resting,
            geometry.Extent,
            where);
    }

    /// <summary>
    /// The beam and the cursor: where the Commander is pointing, drawn, because SteamVR is no longer
    /// drawing it for them.
    /// </summary>
    private void Guide(
        IReadOnlyList<VrHand> hands,
        (VrHand Hand, VrHit Hit)? found,
        VrPose resting,
        VrExtent extent,
        VrPose head)
    {
        VrPose? aim = null;
        Vector3? point = null;
        var length = VrAim.BeamMissLengthMetres;

        if (found is { } on)
        {
            aim = on.Hand.Aim;
            length = on.Hit.DistanceMetres;

            // One value feeds both, so the beam stops at exactly the point the cursor sits on and the two
            // meet whether or not the curvature model is right about where that point is.
            point = VrAim.PointAlong(on.Hand.Aim, on.Hit.DistanceMetres);
        }
        else if (_carrying is not null && Holding(hands, _carryingHand) is { } carrier)
        {
            // Kept through a carry that has swung the panel off its own ray.
            aim = carrier.Aim;
        }
        else
        {
            var guide = extent with { WidthMetres = extent.WidthMetres * VrAim.BeamGuideScale };

            if (VrRay.PointingAt(hands, resting, guide, 0f) is { } near)
            {
                aim = near.Hand.Aim;
            }
        }

        _runtime.AimBeam(aim, head, length);
        _runtime.ShowCursor(point, head, _cursorKind);
    }

    /// <summary>Whether the panel takes this hand's trigger, grip and stick: its ray is on the panel, or it is carrying or resizing it.</summary>
    private static bool PanelTakes(AimGeometry geometry, VrHand hand) =>
        geometry.Carrying?.Device == hand.Device
        || geometry.Resizing == hand.Device
        || VrRay.Hit(geometry.Resting, geometry.Extent, geometry.Curvature, hand.Aim) is not null;

    /// <summary>The hand with this device, if it is still being tracked.</summary>
    private static VrHand? Holding(IReadOnlyList<VrHand> hands, uint device)
    {
        foreach (var hand in hands)
        {
            if (hand.Device == device)
            {
                return hand;
            }
        }

        return null;
    }

    private static SurfaceAnchor Anchor(VrPose placed, VrPose head) => new()
    {
        Placed = PoseSettings.From(placed),
        PlacedAgainst = PoseSettings.From(head),
    };

    /// <summary>Every slot a surface can be anchored under, so a reset's removal is written as well as a placement.</summary>
    private static readonly string[] KnownSlots = [VrCapability.PanelSlot, VrCapability.MiniSlot];

    /// <summary>
    /// Read-modify-write against the file rather than against a snapshot, because the settings window
    /// writes card collapse state into the same store while this is running.
    /// </summary>
    private void Remember()
    {
        var state = _viewState.Load();

        foreach (var slot in KnownSlots)
        {
            state = _anchors.TryGetValue(slot, out var anchor)
                ? state.With(slot, anchor)
                : state.WithoutAnchor(slot);
        }

        _viewState.Save(state);
        AnchorsChanged?.Invoke();
    }

    /// <summary>Raised after an anchor is set or forgotten, on whichever thread did it.</summary>
    public event Action? AnchorsChanged;

    /// <summary>Raised when a ray presses the panel, before the press is delivered.</summary>
    public event Action? PanelPressed;

    /// <summary>
    /// Puts a surface back where a fresh install puts it: forgets its anchor and sets its lock and
    /// distance back to their defaults. Acts even with no headset session, since none of that needs
    /// one (#162).
    /// </summary>
    public VrResetOutcome ResetPlacement(string slot)
    {
        var actual = slot == VrCapability.CurrentSlot
            ? (_panel.Mode == PanelMode.Mini ? VrCapability.MiniSlot : VrCapability.PanelSlot)
            : slot;

        _anchors.Remove(actual);
        Remember();

        _settings.Reset(VrCapability.LockKey(actual), SettingsCaller.Hotkey);
        _settings.Reset($"vr.{actual}.distance", SettingsCaller.Hotkey);

        _panel.Invalidate();

        _logger.LogInformation("The {Slot} panel's placement was reset to its defaults", actual);

        return _lifecycle.State == VrState.Active ? VrResetOutcome.Reset : VrResetOutcome.ResetNoHeadset;
    }
}
