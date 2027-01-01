using System.Diagnostics;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using D47.App.Panel;
using D47.App.Settings;
using D47.App.Updates;
using D47.App.Windowing;
using D47.App.Controls;
using D47.App.Input;
using D47.Core.Capabilities;
using D47.Core.Catalog;
using D47.Core.Capabilities.Builtin;
using D47.Core.Configuration;
using D47.Core.Interface;
using D47.Core.Journal;
using D47.Core.Diagnostics.Donation;
using D47.Core.Hotas;
using D47.Core.Vr;
using D47.Core.Listening;
using D47.Core.Audio;
using D47.Core.Conversation;
using Microsoft.Extensions.Logging;

using D47.Core.Updates;

namespace D47.App;

/// <summary>The desktop host for <see cref="PanelView"/>.</summary>
public partial class MainWindow : Window
{
    private readonly AppHost? _host;
    private readonly GlobalHotkey _shutUp;

    /// <summary>The two keys that reach the flat mini panel (Phase 48).</summary>
    private readonly GlobalHotkey _showOverlay;

    private readonly GlobalHotkey _moveOverlay;

    /// <summary>The four gestures that reach headset zoom and resize with no motion controller (#189).</summary>
    private readonly GlobalHotkey _zoomHeadsetIn;

    private readonly GlobalHotkey _zoomHeadsetOut;
    private readonly GlobalHotkey _resetHeadsetZoom;
    private readonly GlobalHotkey _resizeHeadsetPanel;

    /// <summary>The gesture that thumbs down the playing library track; it does nothing without a Music publish token.</summary>
    private void BindThumbsDownKey()
    {
        if (_host is null)
        {
            return;
        }

        BindHotkey(_thumbsDownMusic, _host.Settings.Current.Hotkeys.ThumbsDownMusic, "thumbs-down-music",
            AudioCapability.ThumbsDownHotkeyKey, () => Avalonia.Threading.Dispatcher.UIThread.Post(ThumbsDownMusic));
    }

    /// <summary>The gesture that opens and closes the audio player, the Media › Music page.</summary>
    private void BindAudioPlayerKey()
    {
        if (_host is null)
        {
            return;
        }

        BindHotkey(_audioPlayerKey, _host.Settings.Current.Hotkeys.AudioPlayer, "audio-player",
            AudioCapability.AudioPlayerHotkeyKey, () => Avalonia.Threading.Dispatcher.UIThread.Post(ToggleAudioPlayer));
    }

    private void ToggleAudioPlayer()
    {
        if (_host is not null)
        {
            _host.ControlAudioPlayer(AudioPlayerAction.Toggle);
        }
    }

    /// <summary>Opens or closes this window's copy of the playback box to match <see cref="PanelViewModel.StoryPlayback"/>.</summary>
    private void ShowStoryPlayback()
    {
        if (_host is not { } host)
        {
            return;
        }

        if (!_model.StoryPlayback)
        {
            _storyPlayback?.Dismiss();
            return;
        }

        if (_storyPlayback is not null)
        {
            return;
        }

        var dialog = host.NewStoryPlayback(headset: false);

        _storyPlayback = dialog;
        dialog.Closed += (_, _) => _storyPlayback = null;
        _ = dialog.Over(this);
    }

    /// <summary>Thumbs down the playing track and says what happened; UI thread.</summary>
    private void ThumbsDownMusic()
    {
        if (_host is not null)
        {
            _ = _host.SayThumbsDownMusicAsync();
        }
    }

    /// <summary>The four gestures that move the comms channel selection.</summary>
    private readonly GlobalHotkey _commsChannelUp;
    private CommsStepSpeaker? _commsStepSpeaker;
    private Avalonia.Threading.DispatcherTimer? _commsStepTimer;

    private readonly GlobalHotkey _commsChannelDown;
    private readonly GlobalHotkey _commsSubChannelUp;
    private readonly GlobalHotkey _commsSubChannelDown;
    private readonly GlobalHotkey _thumbsDownMusic;
    private readonly GlobalHotkey _audioPlayerKey;
    private StoryPlaybackDialog? _storyPlayback;

    private readonly PanelViewModel _model;

    private Media.MediaSession? _mediaSession;

    private AvailableUpdate? _availableUpdate;
    private bool _turnInFlight;

    private readonly D47.App.Voice.AnsweredWithoutATurn? _withoutATurn;

    /// <summary>Whether the input waiting in the ask box got there by being spoken.</summary>
    private bool _spoken;

    /// <summary>Which push-to-talk the next spoken ask came through.</summary>
    private PttTarget _spokenTarget;

    public MainWindow() : this(host: null)
    {
    }

    public MainWindow(AppHost? host)
    {
        _host = host;

        Windowing.WindowBorder.Apply(this, Theming.ThemeManager.LineKey);

        // The host's model, not one of this window's own.
        _model = host?.Panel ?? new PanelViewModel();
        var hotkeyLogger = host?.Loggers.CreateLogger<GlobalHotkey>()
                           ?? Microsoft.Extensions.Logging.Abstractions.NullLogger<GlobalHotkey>.Instance;

        // Why the log will say d47 stopped (remediation.md 10, item 7).
        if (host is not null)
        {
            Closing += (_, _) => host.StoppingBecause = "the window was closed";
        }

        _shutUp = new GlobalHotkey(hotkeyLogger);
        _showOverlay = new GlobalHotkey(hotkeyLogger);
        _moveOverlay = new GlobalHotkey(hotkeyLogger);
        _zoomHeadsetIn = new GlobalHotkey(hotkeyLogger);
        _zoomHeadsetOut = new GlobalHotkey(hotkeyLogger);
        _resetHeadsetZoom = new GlobalHotkey(hotkeyLogger);
        _resizeHeadsetPanel = new GlobalHotkey(hotkeyLogger);
        _commsChannelUp = new GlobalHotkey(hotkeyLogger);
        _commsChannelDown = new GlobalHotkey(hotkeyLogger);
        _commsSubChannelUp = new GlobalHotkey(hotkeyLogger);
        _commsSubChannelDown = new GlobalHotkey(hotkeyLogger);
        _thumbsDownMusic = new GlobalHotkey(hotkeyLogger);
        _audioPlayerKey = new GlobalHotkey(hotkeyLogger);

        InitializeComponent();

        // The push-to-talk key must never reach a control in this window, and these tunnel so they run before
        // the focused control rather than after it — a bubbling handler is too late, because the text box has
        // already inserted the character by then.
        AddHandler(KeyDownEvent, OnTunnelKeyDown, RoutingStrategies.Tunnel);
        AddHandler(KeyUpEvent, OnTunnelKeyUp, RoutingStrategies.Tunnel);
        AddHandler(TextInputEvent, OnTunnelTextInput, RoutingStrategies.Tunnel);

        if (host is not null)
        {
            // In this order: "back" during a walkthrough means the previous step (#577), and Find comes after
            // the navigation and scroll phrases (#1473).
            _withoutATurn = new D47.App.Voice.AnsweredWithoutATurn(
                host.Voice,
                () => _turnInFlight,
                phrase => host.Walk(phrase),
                phrase => host.PanelRouting.Navigate(phrase),
                phrase => host.PanelRouting.Scroll(phrase),
                phrase => host.PanelRouting.Find(phrase));

            PushToTalkGesture = () => host.Settings.Current.Listening.PushToTalkKey;
            CommsPushToTalkGesture = () => host.Settings.Current.Listening.CommsPushToTalkKey;
        }

        // The version lives in the chrome that is on screen anyway, and it is set here rather than on load
        // because it does not depend on the host - a window with no version in its title, however briefly, is
        // a window that cannot answer the one question a title bar is good at.
        Title = $"Directive 47 — {BuildInfo.Titled(BuildInfo.Semantic)}";

        Panel.DataContext = _model;

        // The Commander's own frames, where they have supplied them.
        Panel.Avatar.Library = host?.Avatars;
        _model.AskRequested += () => _ = AskAsync();

        // Only the desktop window can open the site in a browser; the headset shows help pages in the panel.
        Panel.EnableHelp(url => Process.Start(
            new ProcessStartInfo(url) { UseShellExecute = true }));
        _model.UpdateAccepted += OnUpdateAccepted;
        _model.UpdateDismissed += () => _model.UpdateText = null;
        _model.DefaultChangeAccepted += () => ResolveDefaultChange(apply: true);
        _model.DefaultChangeDismissed += () => ResolveDefaultChange(apply: false);

        if (host is not null)
        {
            // The log page reads through this rather than knowing a path, so the view model stays free of a
            // disk and a test can hand it a string.
            _model.LogSource = () => Logging.LogTail.Read(host.Paths.Logs);

            // Elite's journal, from the events the tick loop already polled (#51).
            _model.JournalSource = noise => host.JournalLog.Read(noise);
            _model.JournalDocumentSource = noise => host.JournalLog.Document(noise);

            // And the JSON behind them.
            Panel.EnableRawJournal();

            // And it keeps the switch where the Commander left it (#267).
            Panel.RememberJournalReading(new JournalReadingMemory(host.ViewState));

            // And the In Ship filters, which are settings.
            TranscriptFilterSettings.Bind(host.ViewState, host.Settings, _model, action => Avalonia.Threading.Dispatcher.UIThread.Post(action));

            // The sharper half of that same act (#160).
            Panel.EnableDonation(() => _ = ShowDonationAsync(host));

            // Furnishes the Settings tab.
            Panel.EnableSettings(
                BuildSettingsPage,
                RevealSetting,
                () => new PhrasesPage(
                    host.Capabilities, host.Wording.Phrases, () => host.GameState.Active, () => host.Router.Book,
                    ((IPanelTabHost)Panel).ColumnWidths, ((IPanelTabHost)Panel).ColumnArrangements, Panel.Prompts));

            // Every system name the panel draws goes through this one seam (#157).
            if (host.Clipboard is { } clipboard)
            {
                Panel.EnableCopy(clipboard);
            }

            // Every system name a ship turn names, so it draws a chip beside it too (#159).
            if (host.SystemsInPlay is { } systemsInPlay)
            {
                Panel.EnableSystemNames(systemsInPlay, () => host.GameState.Active?.Location.StarSystem);
            }

            Panel.EnableCommanderName(() => host.GameState.Active?.Identity.Name);
            Panel.EnableSpeakerPictures(new SpeakerPortraits(host.SpeakerPictures, host.Loggers.CreateLogger<SpeakerPortraits>()));

            // The checklist, on the other hand, goes to both surfaces — which is the whole headline of the
            // item that moved it out of a Window.
            // Commander roots land in call order: Checklist, Watches, Missions, Progress, Statistics, BGS, Ledgers, Commanders.
            Panel.EnableChecklist(host.Checklists, host.Goals?.Book);
            if (host.WatchesDesk is { } watchesDesk)
            {
                Panel.EnableWatches(watchesDesk);
            }

            Panel.EnableMissions(
                () => host.GameState.Active,
                () => DateTimeOffset.Now,
                host.Capabilities,
                host.Clipboard is { } missionClipboard ? text => missionClipboard.SetTextAsync(text) : null,
                host.MissionRoutes);
            Panel.EnableStanding(() => host.GameState.Active, host.Goals?.Book, host.Goals?.Backfill);
            Panel.EnableStatistics(() => host.GameState.Active, host.Activities);

            if (CampaignSourcesOf(host) is { } campaignSources)
            {
                Panel.EnableCampaign(campaignSources);
            }

            if (PowerplaySourcesOf(host) is { } powerplaySources)
            {
                Panel.EnablePowerplay(powerplaySources);
            }

            FollowServerStatus(host.ServerStatus);
            Panel.EnableCombatStats(() => host.GameState.Active, () => host.History.State, () => DateTimeOffset.UtcNow);
            Panel.EnableCredits(() => host.GameState.Active, () => host.History.State, () => DateTimeOffset.UtcNow);
            Panel.EnableCodex(() => host.GameState.Active, () => host.History.State, () => DateTimeOffset.UtcNow, host.CodexPictureSet, host.RegionFirsts, host.Capabilities);

            if (host.GuardianLogs is { } guardianLogs)
            {
                Panel.EnableGuardianLogs(() => host.GameState.Active, guardianLogs);
            }

            if (host.Screenshots is { } screenshots)
            {
                Panel.EnableScreenshots(() => host.GameState.Active, screenshots);
            }

            Panel.EnableSession(() => host.GameState.Active);
            Panel.EnableCommanders(host.Commanders);

            Panel.EnableMedia(host.PodcastsHost, BuildSettingsStrip, host.MusicHost, host.BooksHost, host.WatchHost);
            WindowFullScreen.Follow(this, Panel);

            if (ModulesSource is { } modulesSource)
            {
                Panel.EnableModules(modulesSource);
            }

            // The title bar's Commander switcher, desktop only: the headset has no title bar.
            _switcher = new CommanderSwitcher(
                host.Commanders,
                () => Panel.Nav.Show(CommandersPage.RootKey),
                CaptionStrip.StripHeight);

            // The stories the Commander flies (Phase 47). **Both surfaces from 2026-08-22**, on the
            // Commander's instruction: the tab was desktop-only on the reasoning that the editor and the ask
            // form want a keyboard, and that was the wrong half to weigh — a Commander wearing a headset is
            // exactly the one who has just arrived somewhere and wants to know what the story made of it, and
            // the prompts have taken a spoken value since Phase 25.
            if (host.Adventures is { } adventures)
            {
                var commanderSwitched = new CommanderSignal();

                host.GameState.CommanderChanged += _ => commanderSwitched.Raise();

                Adventures = new AdventureSurface(
                    adventures.Book,
                    adventures.Generator,
                    () => host.GameState.Active,
                    () => host.GameState.Active?.Identity.FrontierId,
                    () => DateTimeOffset.Now,
                    host.Announcer.SayAside,
                    () => host.Turns.Provider is not null,
                    () => host.Galaxy is { } galaxy
                        ? new D47.Core.Adventures.AdventureResolver(galaxy)
                        : null,
                    OpenSettings,
                    host.Messages,
                    host.Stories,
                    option => host.Narration.AnswerEnding(option).Refusal,
                    host.StoryDownloads,
                    new StoryFilterMemory(host.ViewState),
                    host.SpeakerPictures,
                    host.PlayMessage,
                    host.CastVoices,
                    host.StoryRatings,
                    commanderSwitched,
                    host.Narration.Recap,
                    host.StoryBench,
                    host.Ships.Fleet,
                    hull => host.Ships.Intend(hull),
                    option => host.Capabilities.InvokeAsync(
                        AdventureCapability.ChooseTool,
                        new ToolArguments(new Dictionary<string, string>(StringComparer.Ordinal)
                        {
                            ["option"] = (option + 1).ToString(System.Globalization.CultureInfo.InvariantCulture),
                        }),
                        CancellationToken.None,
                        ToolCaller.Commander),
                    () => host.ShipPicture,
                    host.RunPlayer,
                    host.RunVoicing)
                {
                    WaitSound = host.Panel.WaitSound,
                };

                Panel.EnableAdventures(
                    Adventures, settingsStrip: () => BuildSettingsStrip(AdventuresPage.RootKey), desk: host.AdventureDesk,
                    nextBar: host.NextBar, nextAction: () => host.CampaignFocus?.NextAction());
            }

            // The fleet and its builds, what the Commander is wearing, and the arithmetic between them
            // (Phases 26 and 27). **Both surfaces from 2026-09-09** (#53): the tab was held back from the
            // headset on the reasoning that a three-level drill ending in a search field was a bigger surface
            // than one list of short rows, and every row it drills to turned out to be a button or a switch a
            // ray already presses. Ctrl-drag of a slot onto another remains desktop-only — the one gesture
            // the headset has no path for.
            Construction = new ConstructionSurface(
                () => host.GameState.Active,
                () => DateTimeOffset.Now,
                host.Capabilities,
                host.Sourcing,
                () => host.ColonisationPlans?.Snapshot ?? ConstructionPage.NoPlans,
                (system, now) => host.ColonisationPlans?.Want(system, now));

            Panel.EnableLoadout(
                host.Ships,
                host.Checklists,
                () => host.GameState.Active,
                host.OnFootPlans,
                () => host.ModulePower,
                () => host.Settings.Current.Ui.HullArt,
                settingsStrip: () => BuildSettingsStrip(LoadoutPages.FleetRoot),
                carrierSettingsStrip: () => BuildSettingsStrip(LoadoutPages.CarrierRoot),
                galaxy: () => host.Galaxy,
                visited: host.Visit,
                characters: host.CharactersHost,
                talk: host.BuildTalk,
                status: () => host.LiveStatus,
                construction: Construction,
                outfitting: host.Plans is { } planBook
                    ? new OutfittingPlotter(
                        host.Capabilities,
                        planBook,
                        () => host.GameState.Active?.Location.StarSystem)
                    : null);

            // Where the hull art is read from, in the order it is searched.
            ShipArt.Files = host.Files;
            ShipArt.Folder = host.Paths.Ships;
            ShipArt.Shipped = host.Paths.ShippedShips;
            EngineerPictures.Files = host.Files;
            EngineerPictures.Folder = host.Paths.ShippedEngineers;

            // Whether the hull viewer draws through OpenGL, and where it says why it does not.
            HullViewer.Enable(() => host.Settings.Current.Ui.HullGpu, host.Loggers.CreateLogger("D47.App.Panel.HullViewer"));

            // And where the two large files per hull come from when they are wanted.
            ShipArtStore.Enable(
                host.Paths.Ships,
                () => host.Settings.Current.Ui.HullArt,
                host.Loggers.CreateLogger("D47.App.Panel.ShipArtStore"));

            // Who to go and unlock next, read across both plan stores (Phase 28).
            Panel.EnableEngineers(
                host.Unlocks, host.Ships, () => host.GameState.Active, host.OnFootPlans,
                new EngineerDirectoryMemory(host.ViewState), host.Checklists);

            // Where the Commander is going, in three readings of one journey (Phase 37). **Both surfaces
            // from 2026-09-09** (#52), on the Commander's instruction: the tab was desktop-only on the
            // reasoning that the plan forms want a keyboard the headset has not got, and the headset has had
            // a drawn one since 0.23.1 and taken spoken values into it since 0.25.0. Built here and handed to
            // the headset copy, so the two surfaces read one list of what this tab needs.
            Routing = new RoutingSurface(
                () => host.Route,
                () => host.GameState.Active?.Location.StarSystem,
                host.Capabilities,
                host.Plans,

                // And the Market page beside them (Phase 49).
                host.Commodities,

                // What the Neutron Plotter's jump range placeholder quotes (#253).
                () => D47.Core.Capabilities.Builtin.RouteCapability.PlottingRange(host.GameState.Active, () => host.LiveStatus),

                Clipboard: host.Clipboard,

                // The Trade route page's own saved values (#311).
                Settings: host.Settings,

                // The Bookmarks page's own needs (#490): the store, the flying Commander, and the phrases a
                // rename may not take.
                Bookmarks: host.Bookmarks,
                Commander: () => host.GameState.Active,
                BookmarkPhrasesTaken: host.BookmarkPhrasesTaken,

                // On this body (#555).
                Status: () => host.LiveStatus,
                WorthIfMapped: (system, body) => host.History.Cartography?.IfMapped(system, body),
                SurfaceMarks: host.SurfaceMarks,
                EarlierFinds: () => host.EarlierFinds,

                // Unsold data (#556).
                Exobiology: () => host.History.Exobiology,
                Cartography: () => host.History.Cartography,

                // Best cargo (#849).
                Cargo: host.Cargo,

                // Game-live data is not shown for another Commander (#1105).
                OffDuty: OffDutyNote.For(host.GameState))
            {
                PrefixNames = host.StarSystems is { } names ? names.PrefixNamesAsync : null,
                StarSystems = host.StarSystems,

                // Plotted routes kept under a name.
                SavedRoutes = host.SavedRoutes,

                // The Galaxy map's travels (#1406).
                Travel = () => host.TravelLog,

                // And its unvisited stars and the items it places from galaxy search (#1409).
                Galaxy = () => host.Galaxy,

                // On this body names the species Spansh reports for a genus not yet sampled.
                Surveyed = host.SurveyedBiology,
                AskSurveyed = host.Galaxy is { } bodySurveys ? bodySurveys.SystemBiologyAsync : null,
                MapLookups = new GalaxyMapLookups(host.Loggers.CreateLogger<GalaxyMapLookups>()),
                GalaxyLayers = new GalaxyMapLayersMemory(host.ViewState),
                Searches = host.GalaxySearches,
                Pins = host.Pins,
                Expeditions = host.Expeditions,
            };

            Panel.EnableRouting(Routing);

            // One star system's record from Spansh, handed to the headset copy too.
            if (host.StarSystems is { } systems)
            {
                StarSystem = new StarSystemSurface(
                    systems,
                    () => host.GameState.Active?.Location)
                {
                    ColumnWidths = ((IPanelTabHost)Panel).ColumnWidths,
                    Clock = TimeProvider.System,
                    SurfaceMining = (address, bodyId) => host.GameState.Active?.SurfaceMining.At(address, bodyId),
                    Biology = (address, region, surveyed) => host.GameState.Active is { } state
                        ? D47.Core.Journal.BiologyInSystem.For(state, address, region, surveyed, host.EarlierFinds.TryGet(address, out var finds) ? finds : null)
                        : null,
                    Surveyed = host.SurveyedBiology,
                    AskSurveyed = host.Galaxy is { } surveys ? surveys.SystemBiologyAsync : null,
                    OwnScans = host.OwnScans is { } ownScans
                        ? (address, token) => host.GameState.Active?.Identity.FrontierId is { Length: > 0 } fid ? ownScans.Read(fid, address, token) : null
                        : null,
                    OwnScanVersion = host.OwnScans is { } ownVersions
                        ? address => host.GameState.Active?.Identity.FrontierId is { Length: > 0 } fid ? ownVersions.Version(fid, address) : 0
                        : null,
                    Worth = (address, position, own) => host.GameState.Active is { } worthState
                        ? D47.Core.Journal.SystemWorth.For(
                            worthState,
                            address,
                            position,
                            host.History.Cartography,
                            host.Settings.Current.Callouts.BodyValueThreshold,
                            host.SignalSightings?.Snapshot() ?? [],
                            own)
                        : null,
                    Remember = (name, address) =>
                    {
                        if (host.SearchHistory is { } history)
                        {
                            history.Add(
                                D47.Core.Knowledge.SearchHistoryEntry.Of(
                                    "describe_system",
                                    new Dictionary<string, string>(StringComparer.Ordinal) { ["system"] = name },
                                    name,
                                    address,
                                    null,
                                    DateTimeOffset.UtcNow));
                        }
                    },
                    Searches = new GalaxySearchSurface(
                        host.Capabilities,
                        host.GalaxySearches,
                        host.SavedSearches,
                        () => host.GameState.Active?.Identity.FrontierId ?? string.Empty,
                        () => host.BookmarkPhrasesTaken())
                    {
                        History = host.SearchHistory,
                        PrefixNames = systems.PrefixNamesAsync,
                        FactionNames = systems.FactionNamesAsync,
                        Faction = host.Galaxy is { } galaxy ? (name, refresh, progress, token) => galaxy.FactionAsync(name, token, refresh, progress) : null,
                        SquadronFaction = () => D47.Core.Journal.SquadronFactionResolver.Resolve(host.GameState.Active, host.SquadronFactions),
                        GameState = () => host.GameState.Active,
                        BgsTick = () => host.BgsTick?.Last,
                        PledgedPower = () => host.GameState.Active?.Pledge is { IsPledged: true, Power: { Length: > 0 } power } ? power : null,
                    },
                };

                Panel.EnableStarSystem(StarSystem);
            }

            // The window gets a search box and Copy page.
            Panel.EnableSearch();

            // The Log file page's own settings — log levels — on the tab they only affect (#283).
            Panel.EnableLog(() => BuildSettingsStrip(PanelView.LogRoot));

            // And In Ship's own: hide comms traffic and invented chatter.
            Panel.EnableConversationSettings(() => BuildSettingsStrip(PanelView.ConversationRoot));

            // And the same window is the one with a mouse, which is the only thing the ask lets drag a pane
            // (Phase 55).
            Panel.EnableDraggablePanes(new PaneWidthMemory(host.ViewState));
            Panel.EnableResizableColumns(new ColumnWidthMemory(host.ViewState));
            Panel.EnableColumnArrangements(new ColumnArrangementMemory(host.ViewState));
            Panel.EnableCarrierHulls(new CarrierHullMemory(host.ViewState));

            var spend = SpendDeskFor(host);

            Panel.EnableTurnDetails(spend.Show, spend.Session, spend.Detail);
            host.Speech.Spend.Recorded += Panel.RefreshSessionSpend;
            host.Transcription.Recorded += Panel.RefreshSessionSpend;

            // A value being said rather than typed reaches this surface's open prompt, if it has one (Phase
            // 25).
            host.PanelRouting.RoutePrompts(heard =>
            {
                if (!Panel.Prompts.IsListening)
                {
                    return false;
                }

                // Onto the thread that owns the controls it is about to write into.
                Avalonia.Threading.Dispatcher.UIThread.Post(() => Panel.Prompts.Hear(heard));
                return true;
            });

            // And a spoken "show me the checklist" moves this surface (Phase 25), as does a switch (Phase 46)
            // — which arrives from the tick thread, so it is given the dispatcher captured here rather than
            // left to read the static one from a worker.
            var ui = Avalonia.Threading.Dispatcher.UIThread;
            // The window leads at start-up: every surface opens where it reopened. After that a move on any
            // surface carries to the others.
            host.PanelRouting.RouteNavigation(
                Panel.Nav,
                move => ui.Post(move),
                leads: true,
                openSystem: address => Panel.OpenSystem(address),
                openFound: Panel.OpenFound,
                openChart: Panel.OpenChart);

            // Searched from this surface's navigator; every surface resolves the result itself (#1473).
            host.PanelRouting.RouteFind(new PanelFind(Panel.Nav, host.Settings, Panel.TabWords, Bookmarks(host)));

            host.PanelRouting.RoutePromptSurface(Panel.Prompts, move => ui.Post(move));

            // And a spoken "page down" moves whatever page this surface is showing (#34).
            host.PanelRouting.RouteScrolling(Panel.Scroll);

            // The engineer ranking changes when the Commander moves or re-fits, so it is pushed rather than pulled.
            host.Tick.Add("engineers", _ =>
                Avalonia.Threading.Dispatcher.UIThread.Post(() => Panel.TickEngineers()));

            // And the wait marks, on any tab and in a dialog over the panel, by the same route again.
            var dialogWaits = new Controls.WaitTicker(Modals);
            host.Tick.Add("waiting", _ =>
                Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                {
                    Panel.TickWaiting();
                    dialogWaits.Tick();
                }));

            // And the working pulse on the Stories tab and in a ship's build talk, by the same route again.
            host.Tick.Add("adventures", _ =>
                Avalonia.Threading.Dispatcher.UIThread.Post(() => Panel.TickAdventures()));

            // And the ship pages, for the same reason and by the same route (remediation.md 17, item 7).
            host.Tick.Add("loadout", _ =>
                Avalonia.Threading.Dispatcher.UIThread.Post(() => Panel.TickLoadout()));

            // And Commander › Progress, by the same route again (#552).
            host.Tick.Add("commander", _ =>
                Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                {
                    Panel.TickCommander();
                    _switcher?.Tick();
                }));

            // And the route being flown, by the same route again (Phase 37).
            host.Tick.Add("routing", _ =>
                Avalonia.Threading.Dispatcher.UIThread.Post(() => Panel.TickRouting()));

            // And the Phrases footer.
            host.Tick.Add("settings", _ =>
                Avalonia.Threading.Dispatcher.UIThread.Post(() => Panel.TickSettings()));

            // And the System page, which follows the Commander from system to system.
            host.Tick.Add("search", _ =>
                Avalonia.Threading.Dispatcher.UIThread.Post(() => Panel.TickSearch()));

            // And every tab back on the reading it was left on (#268).
            Panel.RememberRoots(new PanelRootMemory(host.ViewState));

            // And the tab itself, back where it was left (#276).
            Panel.RememberTab(new PanelTabMemory(host.ViewState));

            WindowPlacementMemory.Attach(this, host.ViewState);

            // Read before the first paint for the same reason: the worked example appearing and then
            // vanishing is worse than either state, and it is the Commander who has already asked — the one
            // who does not need it — who would see it happen.
            _model.HasAsked = host.ViewState.Load().HasAsked;

            ModelCatalogSource.Shared.Replaced += _ => Avalonia.Threading.Dispatcher.UIThread.Post(TellDefaultChange);
            host.Settings.Changed += change =>
            {
                if (change.Key.StartsWith("llm.", StringComparison.Ordinal)
                    || change.Key.StartsWith("speech.", StringComparison.Ordinal))
                {
                    Avalonia.Threading.Dispatcher.UIThread.Post(TellDefaultChange);
                }
            };
            TellDefaultChange();

            // One zoom host, on the one window.
            ZoomHost.Attach(this, host.Settings);
        }

        // Last, so it wraps whatever ZoomHost left behind rather than being zoomed along with the panel
        // (#286). HELP and the pre-release badge sit in this window's title bar; the headset's panel keeps its own.
        var (badge, help) = Panel.MoveChromeToTitleBar();
        var beforeButtonsRow = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Children = { ServerStatus, help } };
        if (_switcher is not null)
        {
            beforeButtonsRow.Children.Add(_switcher);
        }

        Control beforeButtons = beforeButtonsRow;
        CaptionStrip.Apply(this, afterVersion: badge, beforeButtons: beforeButtons);
    }

    /// <summary>The game server readout in the title bar, left of HELP; hidden until given a state.</summary>
    public ServerStatusReadout ServerStatus { get; } = new();

    private void FollowServerStatus(D47.Core.Knowledge.ServerStatusWatch? watch)
    {
        if (watch is null)
        {
            return;
        }

        ServerStatus.Show(ReadoutState(watch.Shown));
        watch.ShownChanged += state => Avalonia.Threading.Dispatcher.UIThread.Post(() => ServerStatus.Show(ReadoutState(state)));
    }

    /// <summary>The readout's state for a watch state.</summary>
    public static ServerState? ReadoutState(D47.Core.Knowledge.GameServerState? state) => state switch
    {
        D47.Core.Knowledge.GameServerState.Online => ServerState.Online,
        D47.Core.Knowledge.GameServerState.Maintenance => ServerState.Maintenance,
        D47.Core.Knowledge.GameServerState.Offline => ServerState.Offline,
        D47.Core.Knowledge.GameServerState.Unknown => ServerState.Unknown,
        _ => null,
    };

    protected override async void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);

        if (_host is null)
        {
            _model.Append("No host: the window is running under the designer.");
            return;
        }

        var errors = new List<string>();
        if (_host.StartupError is { } startupError)
        {
            errors.Add(startupError);
        }

        // The Phase 1 claim is that a request produces a real tool call that runs and returns a result.
        var status = await _host.Capabilities.InvokeAsync("get_app_status", ToolArguments.Empty);

        if (status.IsError)
        {
            errors.Add(status.Content);
        }

        var availability = _host.LlmAvailability;
        if (availability.Current != LlmAvailability.Available)
        {
            _model.Append(
                $"\nLanguage model: unavailable. {availability.Reason} " +
                "Keyword commands still work — try \"where am I\" or \"status\".");
        }

        if (D47.Core.Interface.Community.ShowsStartupLine(_host.Settings.Current))
        {
            _model.Append(
                $"\n{D47.Core.Interface.Community.StartupLine}\n",
                sourceKey: D47.Core.Interface.Community.SourceKey);
        }

        if (errors.Count > 0)
        {
            _model.ErrorText = string.Join(Environment.NewLine, errors);
        }

        // A voice companion that cannot speak has to say so.
        _host.Voice.SynthesisFailed += failure => Avalonia.Threading.Dispatcher.UIThread.Post(
            () => _model.ShowError(failure.Text, failure.SettingKey));

        BindShutUp();
        BindOverlayKeys();
        BindHeadsetZoomAndResizeKeys();
        BindCommsChannelKeys();
        BindThumbsDownKey();
        BindAudioPlayerKey();
        _model.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(PanelViewModel.StoryPlayback))
            {
                Avalonia.Threading.Dispatcher.UIThread.Post(ShowStoryPlayback);
            }
        };

        // The stick's half of the same actions, read on the tick and run here.
        _host.ActionButtons.Pressed += key => Avalonia.Threading.Dispatcher.UIThread.Post(() => OnActionButton(key));

        // The media keys, through Windows' media sessions rather than a hotkey that would take them from
        // every other player.
        if (TryGetPlatformHandle()?.Handle is { } window && window != IntPtr.Zero)
        {
            _host.MainWindowHandle = window;
            _mediaSession = Media.MediaSession.Attach(
                window,
                _host.Music,
                _host.PodcastDesk,
                _host,
                _host.Loggers.CreateLogger<Media.MediaSession>());
            Closed += (_, _) => _mediaSession?.Dispose();
        }

        // Spoken input runs the same turn as typed input, deliberately.
        _host.Listener.Heard += (text, target) => Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            // Spoken and typed run the same turn - the Commander expects "where am I" to mean the same thing
            // either way - but the router is told which it was, because a couple of phrases only mean what
            // they say when they arrived through a microphone.
            _spoken = true;
            _spokenTarget = target;
            _model.AskText = text;
            _ = AskAsync();
        });

        // A command typed into Elite's local chat, run as a typed turn without taking focus.
        _host.ChatBoxCommand += command => Avalonia.Threading.Dispatcher.UIThread.Post(
            () => _ = AskAsync(command, InputSource.ChatBox, PttTarget.Core));

        // What was heard, where no response is going to carry it — an utterance a chooser took, or one the
        // wake policy reworded on the way in (change-requests.md 31).
        _host.Listener.HeardText += text => Avalonia.Threading.Dispatcher.UIThread.Post(
            () => _model.Append("\n" + text + "\n"));

        // Anything d47 says without a turn behind it still belongs in the transcript, so what was heard and
        // what can be read back are the same set, except comms selections made by key or stick.
        _host.Said += text => Avalonia.Threading.Dispatcher.UIThread.Post(
            () => _model.Append($"\n{text}\n"));

        // Every spoken line joins the conversation, attributed to whoever said it.
        _host.Announcer.CalloutSaid += (text, speaker, sourceKey, picture, translation, origin) => Avalonia.Threading.Dispatcher.UIThread.Post(
            () => _model.Append($"\n{text}\n", speaker: speaker, sourceKey: sourceKey, picture: picture, translation: translation, origin: origin));

        // And what happened to the conversation rather than in it - the core changing under it.
        _host.Noted += text => Avalonia.Threading.Dispatcher.UIThread.Post(() => _model.Mark(text));

        Panel.SetTabsDownTheLeft(_host.Settings.Current.Ui.Tabs == InterfaceCapability.TabsLeft);

        _host.Settings.Changed += change => Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            if (change.Key == InterfaceCapability.TabsKey)
            {
                Panel.SetTabsDownTheLeft(change.Settings.Ui.Tabs == InterfaceCapability.TabsLeft);
            }

            if (change.Key == ListeningCapability.CancelHotkeyKey)
            {
                BindShutUp();
            }

            if (change.Key == InterfaceCapability.ShowOverlayHotkeyKey
                || change.Key == InterfaceCapability.MoveOverlayHotkeyKey)
            {
                BindOverlayKeys();
            }

            if (change.Key == VrCapability.ZoomInHotkeyKey
                || change.Key == VrCapability.ZoomOutHotkeyKey
                || change.Key == VrCapability.ResetZoomHotkeyKey
                || change.Key == VrCapability.ResizeHotkeyKey)
            {
                BindHeadsetZoomAndResizeKeys();
            }

            if (SettingsLayout.IsCommsHotkeyFamily(change.Key))
            {
                BindCommsChannelKeys();
            }

            if (change.Key == AudioCapability.ThumbsDownHotkeyKey)
            {
                BindThumbsDownKey();
            }

            if (change.Key == AudioCapability.AudioPlayerHotkeyKey)
            {
                BindAudioPlayerKey();
            }

            if (change.Key == ShipsCapability.HullArtKey
                || change.Key.StartsWith("speech.", StringComparison.Ordinal))
            {
                Panel.InvalidateLoadout();
            }

            if (change.Key == ShipsCapability.HullGpuKey)
            {
                HullViewer.Switched();
            }
        });

        // Deliberately not focusing the Ask box.

        // Optional in two senses: it must never delay the status the Commander is here for, and it is the one
        // network call d47 makes on its own — so it is a setting, and it is disclosed (Phase 4, "Say what
        // each provider receives").
        if (StartupProblems.ChecksForUpdateAtStartup(_host.Paths.IsTestDrive, _host.Settings.Current.Updates.CheckOnStartup))
        {
            _ = CheckForUpdateAsync(_host);
        }

        _host.UsageReporter?.Start();
        _host.WebApp?.Start();

        // Before the Start Menu offer, because it is the one that decides whether d47 can answer at all — and
        // a Commander who has just been asked about a shortcut has already formed a view about how much this
        // app asks of them.
        var setupShown = await OfferKeysAsync();

        if (_host is { } started)
        {
            started.Voice.Held = false;

            // Said aloud as well as shown, because a misconfigured provider otherwise presents as silence, and
            // silence is indistinguishable from a model with nothing to say (Phase 5).
            _ = started.AnnounceStartupProblemsAsync(setupShown);
        }

        // Last, and awaited rather than fired and forgotten: it is modal, so it must not appear over a panel
        // that is still assembling itself.
        await OfferStartMenuEntryAsync();

    }

    /// <summary>The setup wizard, shown when there is no usable key for the selected AI.</summary>
    private async Task<bool> OfferKeysAsync()
    {
        if (_host is not { } host)
        {
            return false;
        }

        // The one gate, and it is on the *offer* rather than on the window.
        if (!FirstRun.IsNeeded(
                LlmProviderCatalog.Selected(host.Settings.Current.Llm.Provider),
                host.Secrets.Has))
        {
            return false;
        }

        await ShowKeySetupAsync();
        return true;
    }

    /// <summary>The setup wizard, shown because it was asked for.</summary>
    private async Task ShowKeySetupAsync()
    {
        if (_host is not { } host)
        {
            return;
        }

        await new SetupWizard(
            host.Settings,
            () => host.Binds,
            host.SwitchEditing,
            localVoice: host.Speech.LocalVoiceToFetch,
            logger: host.Loggers.CreateLogger<SetupWizard>(),
            hasMicrophone: () => host.Microphone.Devices().Count > 0,
            speechModelToFetch: () => SpeechModels.AwaitingDownload(
                SpeechModels.AdoptedId(host.Settings.Current.Listening.Model), host.Models)).Over(this);
    }

    /// <summary>Window-scoped gestures, matched against the bound settings.</summary>
    protected override void OnKeyDown(KeyEventArgs e)
    {
#if DEBUG
        // The control system handoff's sign-off gate (#358) — not a bound setting, since it exists
        // in this build alone.
        if (!e.Handled && e.Key == Key.K && e.KeyModifiers == (KeyModifiers.Control | KeyModifiers.Shift))
        {
            e.Handled = true;
            _ = new ControlKitWindow().Over(this, borderKey: Theming.ThemeManager.LineKey);
        }
#endif

        if (_host is not null && !e.Handled)
        {
            if (Matches(_host.Settings.Current.Hotkeys.OpenSettings, e))
            {
                e.Handled = true;
                OpenSettings();
            }
            else if (Matches(_host.Settings.Current.Hotkeys.FocusAsk, e))
            {
                e.Handled = true;
                Panel.FocusAsk();
            }
            else if (Matches(_host.Settings.Current.Hotkeys.Find, e))
            {
                e.Handled = true;
                ToggleFind();
            }
            else if (IsKeysKey(e, FocusManager?.GetFocusedElement()))
            {
                e.Handled = true;
                ToggleKeys();
            }
        }

        // Escape leaves the settings page for the one it covered up.
        if (e.Key == Key.Escape && !e.Handled && Panel.GoBack())
        {
            e.Handled = true;
        }

        base.OnKeyDown(e);
    }

    /// <summary>
    /// Whether the push-to-talk key is down right now, as seen by this window rather than by the
    /// ten-times-a-second poll.
    /// </summary>
    private bool _pushToTalkHeld;

    private void OnTunnelKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.F1 && e.KeyModifiers == KeyModifiers.None && ModalHost.For(this).Top is null)
        {
            e.Handled = true;
            Panel.ToggleHelp();
            return;
        }

        if (IsPushToTalk(e))
        {
            _pushToTalkHeld = true;
            e.Handled = true;
        }
    }

    private void OnTunnelKeyUp(object? sender, KeyEventArgs e)
    {
        if (IsPushToTalk(e))
        {
            // Cleared even when the key is not matched as handled below, so a rebind while the key is held
            // cannot leave text input suppressed for the rest of the session.
            _pushToTalkHeld = false;
            e.Handled = true;
        }
    }

    private void OnTunnelTextInput(object? sender, TextInputEventArgs e)
    {
        if (_pushToTalkHeld)
        {
            e.Handled = true;
        }
    }

    /// <summary>The bound push-to-talk gesture.</summary>
    internal Func<string?> PushToTalkGesture { get; set; } = () => null;

    /// <summary>The bound comms push-to-talk gesture.</summary>
    internal Func<string?> CommsPushToTalkGesture { get; set; } = () => null;

    private bool IsPushToTalk(KeyEventArgs e) =>
        Matches(PushToTalkGesture(), e) || Matches(CommsPushToTalkGesture(), e);

    /// <summary>
    /// Gestures are stored in the form <see cref="KeyGesture"/> writes, so an unparseable one is a
    /// gesture that never matches rather than an exception on every keystroke.
    /// </summary>
    private static bool Matches(string? gesture, KeyEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(gesture))
        {
            return false;
        }

        try
        {
            return KeyGesture.Parse(gesture).Matches(e);
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException)
        {
            // A hand-edited settings file can hold anything.
            return false;
        }
    }

    private void OpenSettings() => Panel.Tab = PanelTab.Settings;

    /// <summary>Whether <paramref name="e"/> typed a question mark while no text box has the cursor.</summary>
    internal static bool IsKeysKey(KeyEventArgs e, object? focused) =>
        e.KeySymbol == "?" && (e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta)) == 0 && focused is not TextBox;

    /// <summary>Opens the keys list, or closes it when it is open.</summary>
    private void ToggleKeys()
    {
        if (ModalHost.For(this).Top is KeysDialog open)
        {
            open.Close();
            return;
        }

        if (_host is not { } host || ModalHost.For(this).Top is not null)
        {
            return;
        }

        var groups = KeyList.Build(host.Settings, row => Gestures.BoundAs(host.Settings, row));
        var dialog = new KeysDialog(
            groups,
            () => Panel.OpenFound(new PanelFindResult(PanelFindKind.SettingsPlace, "Window", string.Empty, KeyList.WindowPlace, 0)));

        _ = dialog.Over(this);
    }

    private FindDialog? _find;

    /// <summary>What the Campaign page reads, or null before the campaign store is set up.</summary>
    internal static CampaignSources? CampaignSourcesOf(AppHost host) => host.Campaigns is { } campaigns
        ? new CampaignSources(
            () => host.GameState.Active,
            campaigns,
            () => host.CampaignFronts?.Snapshot,
            () => D47.Core.Journal.SquadronFactionResolver.Resolve(host.GameState.Active, host.SquadronFactions),
            () => host.BgsTick?.Last,
            host.Capabilities)
        {
            Proposal = () => host.CampaignFocus?.Proposal,
            NextAction = () => host.CampaignFocus?.NextAction(),
        }
        : null;

    /// <summary>What the Powerplay page reads, or null before the order and assignment stores are set up.</summary>
    internal static PowerplaySources? PowerplaySourcesOf(AppHost host) =>
        host.PowerplayOrderStore is { } orderStore && host.PowerplayAssignments is { } assignments
            ? new PowerplaySources(
                () => host.GameState.Active,
                () => host.PowerplayOrders?.Snapshot,
                orderStore,
                assignments,
                host.Capabilities)
            : null;

    private static Func<IReadOnlyList<D47.Core.Conversation.Bookmark>> Bookmarks(AppHost host) =>
        () => host.GameState.Active?.Identity.FrontierId is { } id && host.Bookmarks is { } store ? store.For(id) : [];

    /// <summary>Opens Find, or closes it when it is open. The index is built from the live settings each time it opens.</summary>
    private void ToggleFind()
    {
        if (_find is { } open)
        {
            open.Close();
            return;
        }

        if (_host is not { } host || ModalHost.For(this).Top is not null)
        {
            return;
        }

        var find = new PanelFind(Panel.Nav, host.Settings, Panel.TabWords, Bookmarks(host));
        var dialog = new FindDialog(query => find.Search(query), Panel.OpenFound, host.Settings.Current.Hotkeys.Find, GalaxyNames(host, find), Panel.OpenAllResults);

        _find = dialog;
        dialog.Closed += (_, _) => _find = null;
        _ = dialog.Over(this);
    }

    private static GalaxyFind? GalaxyNames(AppHost host, PanelFind find)
    {
        if (host.StarSystems is not { } service)
        {
            return null;
        }

        return new GalaxyFind(
            async (typed, cancellation) =>
            {
                var here = host.GameState.Active?.Location.StarPos;

                var systems = Task.Run(() => Quietly(service.PrefixNamesAsync(typed, cancellation)), cancellation);
                var stations = Task.Run(() => Quietly(service.StationNamesAsync(typed, cancellation)), cancellation);
                var factions = Task.Run(() => Quietly(service.FactionNamesAsync(typed, cancellation)), cancellation);

                await Task.WhenAll(systems, stations, factions);

                return GalaxyFindNames.Of(systems.Result, stations.Result, factions.Result, here);
            },
            (typed, names) => find.Search(typed, names));
    }

    private static async Task<IReadOnlyList<T>> Quietly<T>(Task<IReadOnlyList<T>> lookup)
    {
        try
        {
            return await lookup.ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return [];
        }
    }

    private CommanderSwitcher? _switcher;

    /// <summary>The settings surface, built the first time the tab is selected.</summary>
    internal AdventureSurface? Adventures { get; }

    /// <summary>What the Astrometrics tab reads and drives, for the headset copy of the panel (#52).</summary>
    internal RoutingSurface? Routing { get; }

    /// <summary>The Search tab's System page, built here and handed to the headset copy.</summary>
    internal StarSystemSurface? StarSystem { get; }

    /// <summary>Commander › Assets › Construction, built here and handed to the headset and the overlay (#828).</summary>
    internal ConstructionSurface? Construction { get; }

    /// <summary>
    /// Attaches a <see cref="SettingsView"/> to the host's services — the settings page, or one tab's
    /// own strip limited to <paramref name="tabPlaceId"/> (#218). The 16 positional arguments are
    /// assembled here once so a strip does not carry a second copy of the list (comment at
    /// <see cref="SettingsView.Attach"/>).
    /// </summary>
    private void AttachSettingsView(SettingsView view, string? tabPlaceId = null)
    {
        if (_host is null)
        {
            return;
        }

        if (ModulesSource is { } modules)
        {
            view.EnableModules(modules);
        }

        view.Attach(
            _host.Settings,
            _host.ViewState,
            _host.CoverageRecorder is { } recorder ? recorder.Report : null,
            _host.Macros,
            _host.Checklists,
            _host.ReservedPhrases,
            _host.SwitchEditing,

            // The choice is the go-ahead: it states its size in the list it was made from, and the row
            // shows what it is doing while it does it.
            (model, progress) => _host.Listener.InstallModelAsync(model, progress),

            // The Commander's own notes, and the search that decides how one is filed.
            _host.LoreEditing,
            _host.Memories,

            // And the log those journals can be turned into (Phase 33).
            _host.Logbook,

            // And the cores the Commander wrote themselves (remediation.md 11, item 9).
            _host.OwnPersonas,

            // And what the audio recorder kept, when this process was asked to record (#164).
            _host.AudioRecorder is { } recording
                ? (recording.Log, (Func<DateTimeOffset>)(() => DateTimeOffset.Now))
                : null,

            // And what the debrief drafted from the last session (#162).
            _host.Debrief is { } debrief
                ? (debrief.Book, debrief.Now, (Func<D47.Core.Persona.Persona>)(() => _host.Personas.Current))
                : null,

            tabPlaceId,
            _host.Vr,
            _host.BindingProfiles,
            _host.StarSystems is { } systems
                ? new SystemNameLookup(systems.PrefixNamesAsync)
                : null,
            _host.CustomVoiceEditing,
            _host.CoverageRecorder is { } clearing ? clearing.Clear : null,
            _host.CoverageRecorder is { } exercising ? exercising.Exercise : null,
            () => D47.Core.Audio.OwnAudioReport.From(_host.Cues),
            () => AppHost.OpenWithShell(_host.Paths.Audio),
            handler =>
            {
                _host.AudioReloaded += handler;
                return () => _host.AudioReloaded -= handler;
            },
            new BindingConflictEditing(
                () => _host.Binds,
                () => _host.Listener.Controllers(),
                () => _host.SwitchEditing?.Store.Switches ?? [],
                handler =>
                {
                    _host.BindsChanged += handler;
                    return () => _host.BindsChanged -= handler;
                }));
    }

    private ModulesSource? _modulesSource;

    /// <summary>What the Modules tab and the Modules settings place read, shared by every surface; null when modules are not running.</summary>
    internal ModulesSource? ModulesSource => _modulesSource ??= _host?.Modules is { } modules
        ? new ModulesSource(
            () => modules.Installed,
            () => modules.Statuses,
            modules.Restart,
            () => [.. D47.Core.Persona.PersonaCatalog.Stocked.Select(p => (p.Id, p.Name))],
            () => [.. _host.OwnPersonas.Cores.Select(c => (c.Id, c.Name))],
            () => [.. _host.Characters.CharactersOf(_host.GameState.Active?.Identity.FrontierId).Select(c => (c.Id, c.Name))],
            watch: handler => modules.Changed += handler,
            unwatch: handler => modules.Changed -= handler)
        {
            Pages = ModulePages(modules),
            Settings = _host.Settings,
        }
        : null;

    private ModulePageServices ModulePages(ModuleRunning modules)
    {
        var host = _host!;
        var logger = host.Loggers.CreateLogger<ModulePageServices>();

        return new ModulePageServices
        {
            ReadAsync = modules.ReadPageAsync,
            ToolsAsync = modules.ToolNamesAsync,
            InvokeAsync = (name, arguments, caller, cancellation) => host.Capabilities.InvokeAsync(name, arguments, cancellation, caller),
            SpeakerName = id => modules.Installed.OfType<D47.Core.Modules.ReadyModule>().FirstOrDefault(m => m.Manifest.Id == id) is { } module
                ? D47.Core.Modules.ModuleSpeechCallout.Resolve(
                    module.Manifest,
                    host.Settings.Current.ModuleFor(id),
                    host.Settings.Current,
                    host.Personas.Current.Name,
                    [.. D47.Core.Persona.PersonaCatalog.Stocked.Select(p => (p.Id, p.Name))],
                    [.. host.OwnPersonas.Cores.Select(c => (c.Id, c.Name))],
                    host.Characters.CharactersOf(host.GameState.Active?.Identity.FrontierId)).Name
                : host.Personas.Current.Name,
            Warn = (id, what, why) => logger.LogWarning("Module {Id} {What}: {Why}", id, what, why),
            Watch = handler => modules.ResourceUpdated += handler,
        };
    }

    public Control BuildSettingsPage()
    {
        var view = new SettingsView();

        AttachSettingsView(view);

        if (_host is not null)
        {
            // The gap reaction happens in the host, on whatever thread resolved the switch, and the
            // affordance it belongs to is a row on this surface.
            _host.PersonaSettling += settling => Avalonia.Threading.Dispatcher.UIThread.Post(
                () => view.ShowBusy(PersonaCapability.PersonaKey, settling));

            // A file dropped into data/audio rebuilds the cue library without any setting having changed, so
            // the row that says what was found has no other way to know.
            _host.AudioReloaded += () => Avalonia.Threading.Dispatcher.UIThread.Post(view.Refresh);

            // A story's hold on the Guardian cores changes which core is aboard and which are locked, with no setting changed.
            _host.CoreHoldChanged += () => Avalonia.Threading.Dispatcher.UIThread.Post(view.Refresh);

            // The About row that opens the changelog as a page of this panel (#50).
            _host.ShowChangelog = () =>
                _ = Panel.Open(new Controls.ChangelogPage(D47.Core.Help.Changelog.Text));

            _host.SetUpKeys = ShowKeySetupAsync;

            // The About area's own way to ask for the same check the startup path runs, and to install
            // what it finds (#193).
            _host.CheckForUpdate = CheckForUpdateOnDemandAsync;
            _host.InstallUpdate = RunUpdateInstallAsync;
        }

        // An "On other tabs" match has no way to change tab itself (#222).
        view.EnableTabJump(OpenTabPlace);

        _settingsPage = view;
        return view;
    }

    /// <summary>Every tab strip built so far, by its <see cref="SettingsTabPlace.Id"/>, so a search match found
    /// on the settings page can open the one it names (#222).</summary>
    private readonly Dictionary<string, SettingsView> _settingsStrips = [];

    /// <summary>
    /// Puts the panel on the tab and root an "On other tabs" match names, and opens that tab's own
    /// strip once it is on screen (#222).
    /// </summary>
    private void OpenTabPlace(string rootKey)
    {
        var tab = SettingsLayout.Tabs.FirstOrDefault(t => string.Equals(t.RootKey, rootKey, StringComparison.Ordinal));

        if (tab is null)
        {
            return;
        }

        Panel.Nav.Show(rootKey);

        if (tab.Strip && _settingsStrips.TryGetValue(tab.Id, out var strip))
        {
            strip.ExpandTabStrip();
        }
    }

    /// <summary>
    /// A tab's own settings, drawn from its <see cref="D47.Core.Configuration.SettingsLayout"/> tab
    /// place — null where <paramref name="rootKey"/> names no tab place, or one with no strip (#218).
    /// A fresh instance every call: two surfaces drawing the same root, the window's and the
    /// headset's, need their own — see <see cref="_settingsPage"/>, which this does not touch.
    /// </summary>
    public Control? BuildSettingsStrip(string rootKey)
    {
        if (_host is null)
        {
            return null;
        }

        var tab = SettingsLayout.Tabs.FirstOrDefault(
            t => string.Equals(t.RootKey, rootKey, StringComparison.Ordinal));

        if (tab is not { Strip: true })
        {
            return null;
        }

        var view = new SettingsView();

        AttachSettingsView(view, tab.Id);
        _settingsStrips[tab.Id] = view;

        return view;
    }

    /// <summary>
    /// The settings page once something has asked for it, so a help card can reach the instance that is
    /// actually on screen rather than build a second one.
    /// </summary>
    private SettingsView? _settingsPage;

    /// <summary>Shows one settings section, for a help card that names it (asked for 2026-08-23).</summary>
    private void RevealSetting(string capabilityId) =>
        Avalonia.Threading.Dispatcher.UIThread.Post(
            () => _settingsPage?.Reveal(capabilityId),
            Avalonia.Threading.DispatcherPriority.Loaded);

    /// <summary>Remembers that this Commander has asked something, once and for good.</summary>
    private void MarkAsked()
    {
        if (_host is null || _model.HasAsked)
        {
            return;
        }

        _model.HasAsked = true;
        _host.ViewState.Save(_host.ViewState.Load() with { HasAsked = true });
    }

    private Task AskAsync()
    {
        if (_host is null)
        {
            return Task.CompletedTask;
        }

        var input = _model.AskText?.Trim();

        // Taken once, whether or not this turn goes ahead, so a discarded input cannot leave the next typed
        // one looking spoken.
        var source = _spoken ? InputSource.Spoken : InputSource.Typed;
        var target = _spoken ? _spokenTarget : PttTarget.Core;
        _spoken = false;
        _spokenTarget = PttTarget.Core;

        return AskAsync(input, source, target);
    }

    /// <summary>Runs <paramref name="input"/> as a turn; a chat-box command leaves the ask box as it was.</summary>
    private async Task AskAsync(string? input, InputSource source, PttTarget target)
    {
        if (_host is null || _withoutATurn is not { } withoutATurn || string.IsNullOrEmpty(input))
        {
            return;
        }

        var fromBox = source != InputSource.ChatBox;

        void ClearAskBox()
        {
            if (fromBox)
            {
                _model.AskText = string.Empty;
            }
        }

        // Recorded here rather than in either modality's own path, because this is where typed and spoken
        // meet — and the hint retires on "has asked at all", not on "has used this control".
        MarkAsked();

        // Asked before the in-flight gate, never after.
        if (withoutATurn.Phrase(input, source) is { } said)
        {
            ClearAskBox();
            _model.Append($"\n\n> {input}\n{said}\n");
            return;
        }

        if ((_turnInFlight || _host.Audio.IsSpeaking)
            && _host.Router.MatchInterrupting(input) is { } interrupting)
        {
            // Feedback nobody typed (#162).
            if (_host.Audio.IsSpeaking)
            {
                _host.Debrief?.NoteInterrupted();
            }

            ClearAskBox();
            var stopped = await _host.Capabilities.InvokeAsync(interrupting.ToolName, ToolArguments.Empty);

            // Two writes rather than one interpolation, because they are two voices.
            _model.Append(input, voice: TranscriptVoice.Commander, sourceKey: PanelViewModel.TagFor(target));
            _model.Append(stopped.Content);
            withoutATurn.Ended(source);
            return;
        }

        if (_turnInFlight)
        {
            // Typed and spoken input stay in the ask box; nothing keeps a chat-box command, so the panel says it
            // was not run.
            if (!fromBox)
            {
                _model.Append(input, voice: TranscriptVoice.Commander, sourceKey: PanelViewModel.TagFor(target));
                _model.Mark("Not run: D47 was still answering");
            }

            return;
        }

        _turnInFlight = true;
        _model.CanAsk = false;
        ClearAskBox();
        _model.Append(input, voice: TranscriptVoice.Commander, sourceKey: PanelViewModel.TagFor(target));

        var presenter = new TurnPresenter(_model, _host.ShipPicture, _host.AddressedVoices.AddressedPicture);

        _host.Music.TurnStarted();

        // Claimed before the turn starts and released in the finally.
        var cancelling = _host.Cancellation.Begin();

        // Set when the turn is answered by someone other than the ship's AI, and undone in the finally.
        D47.App.Voice.AddressedVoices.AddressedVoice? addressedVoice = null;
        List<(TurnEvent.Addressed To, TurnResult? Result)> replies = [];

        try
        {
            // Through the voice pipeline rather than straight off the turn loop, so the panel and the speaker
            // are fed from one traversal of one stream.
            await _host.Voice.RunAsync(
                _host.Turns.RunAsync(input, source, target, cancelling.Token),
                turnEvent =>
                {
                    presenter.On(turnEvent);

                    switch (turnEvent)
                    {
                        case TurnEvent.Addressed addressed:
                            addressedVoice?.Dispose();
                            addressedVoice = _host.AddressedVoices.SpeakAs(addressed);
                            replies.Add((addressed, null));
                            break;

                        case TurnEvent.Completed completed:
                            if (replies.Count > 0)
                            {
                                replies[^1] = (replies[^1].To, completed.Result);
                            }

                            // And onto the story's own feed, if it was about one (asked for 2026-08-22).
                            _host.NoteTurn(input, completed.Result.Text);

                            if (completed.Result.Page is { } page)
                            {
                                _host.PanelRouting.Open(page);
                            }

                            break;
                    }
                });

            var kept = _host.Voice.KeptReplies;

            for (var i = 0; i < replies.Count; i++)
            {
                _host.NoteCastReply(replies[i].To, input, replies[i].Result, i < kept.Count ? kept[i] : null);
            }
        }
        catch (Exception ex)
        {
            // Which of the two this is — a turn the Commander called off, or one that threw — decided in one
            // place and pinned by its own tests (#222).
            var ending = TurnEnding.For(ex, cancelling.IsCancellationRequested);

            if (ending.Technical is not null)
            {
                // A response that throws is a bug, not a provider failure — provider failures arrive as
                // events.
                _host?.Loggers.CreateLogger<MainWindow>().LogError(ex, "The turn threw");
            }

            // One voice, and a failure drawn as one.
            if (ending.Technical is null)
            {
                _model.Append(ending.Conversation);
            }
            else
            {
                _model.AppendError(ending.Conversation, ending.SettingKey);
            }
        }
        finally
        {
            // **Released here, which the comment above always said and the code never did** (reported
            // 2026-09-04: every turn after the first logged "a new turn started while one was in flight"
            // against a turn that had finished).
            _host.Cancellation.End(cancelling);

            addressedVoice?.Dispose();

            // A turn that threw or was cancelled never completed, so its live status is cleared here.
            _model.TurnStatus = string.Empty;

            _turnInFlight = false;
            _model.CanAsk = true;

            // Focus follows the way the turn was started.
            if (source == InputSource.Typed)
            {
                Panel.FocusAsk();
            }
        }
    }

    /// <summary>Asks the Commander whether to download a speech model, and downloads it if they say yes.</summary>
    private void BindShutUp()
    {
        if (_host is null)
        {
            return;
        }

        var gesture = _host.Settings.Current.Speech.ShutUpHotkey;

        // Cancel rather than only silence since #221: the same press abandons the turn, so a Commander who
        // has changed their mind about a long web search stops paying for it.
        if (!_shutUp.Bind(gesture, () => _host.CancelNow()) && !string.IsNullOrWhiteSpace(gesture))
        {
            // Reported rather than swallowed: the symptom of a failed registration is a key that does
            // nothing, which reads as d47 ignoring the Commander.
            _model.ShowError(
                $"The cancel hotkey {Gestures.Describe(gesture)} could not be registered system-wide. " +
                "Another application is probably holding it — pick another in Settings.",
                ListeningCapability.CancelHotkeyKey);
        }
    }

    /// <summary>The two gestures that reach the flat mini panel (Phase 48).</summary>
    private void BindOverlayKeys()
    {
        if (_host is null)
        {
            return;
        }

        BindHotkey(_showOverlay, _host.Settings.Current.Hotkeys.ShowOverlay, "overlay",
            InterfaceCapability.ShowOverlayHotkeyKey, () => Avalonia.Threading.Dispatcher.UIThread.Post(ToggleOverlay));
        BindHotkey(_moveOverlay, _host.Settings.Current.Hotkeys.MoveOverlay, "move-the-overlay",
            InterfaceCapability.MoveOverlayHotkeyKey, () => Avalonia.Threading.Dispatcher.UIThread.Post(MoveOverlay));
    }

    /// <summary>Flips the Show the overlay row; UI thread.</summary>
    private void ToggleOverlay() => _host?.Settings.Apply(
        InterfaceCapability.OverlayKey,
        (!_host.Settings.Current.Ui.Overlay.Enabled).ToString(),
        SettingsCaller.Hotkey);

    /// <summary>Lets the overlay take a drag; UI thread.</summary>
    private void MoveOverlay() => _host?.Overlay?.Place();

    /// <summary>
    /// Registers one system-wide gesture, and reports it if the OS refuses to hand it over, linking to
    /// <paramref name="row"/>.
    /// </summary>
    private void BindHotkey(GlobalHotkey key, string? gesture, string named, string row, Action pressed)
    {
        if (!key.Bind(gesture, pressed) && !string.IsNullOrWhiteSpace(gesture))
        {
            _model.ShowError(
                $"The {named} hotkey {Gestures.Describe(gesture)} could not be registered " +
                "system-wide. Another application is probably holding it — pick another in Settings.",
                row);
        }
    }

    /// <summary>The four gestures that reach headset zoom and resize with no motion controller (#189).</summary>
    private void BindHeadsetZoomAndResizeKeys()
    {
        if (_host is null)
        {
            return;
        }

        BindHotkey(_zoomHeadsetIn, _host.Settings.Current.Hotkeys.ZoomHeadsetIn, "zoom-headset-in",
            VrCapability.ZoomInHotkeyKey, StepZoom("in"));
        BindHotkey(_zoomHeadsetOut, _host.Settings.Current.Hotkeys.ZoomHeadsetOut, "zoom-headset-out",
            VrCapability.ZoomOutHotkeyKey, StepZoom("out"));
        BindHotkey(_resetHeadsetZoom, _host.Settings.Current.Hotkeys.ResetHeadsetZoom, "reset-headset-zoom",
            VrCapability.ResetZoomHotkeyKey, StepZoom("reset"));
        BindHotkey(_resizeHeadsetPanel, _host.Settings.Current.Hotkeys.ResizeHeadsetPanel, "resize-headset-panel",
            VrCapability.ResizeHotkeyKey, () => Avalonia.Threading.Dispatcher.UIThread.Post(ToggleHeadsetResize));

        Action StepZoom(string direction) => () => Avalonia.Threading.Dispatcher.UIThread.Post(
            () => StepHeadsetZoom(direction));
    }

    /// <summary>The four gestures that move the comms channel selection.</summary>
    private void BindCommsChannelKeys()
    {
        if (_host is null)
        {
            return;
        }

        var hotkeys = _host.Settings.Current.Hotkeys;

        BindHotkey(_commsChannelUp, hotkeys.CommsChannelUp, "comms-channel-up",
            CommsCapability.ChannelUpHotkeyKey, Move(CommsCapability.Next, null));
        BindHotkey(_commsChannelDown, hotkeys.CommsChannelDown, "comms-channel-down",
            CommsCapability.ChannelDownHotkeyKey, Move(CommsCapability.Previous, null));
        BindHotkey(_commsSubChannelUp, hotkeys.CommsSubChannelUp, "comms-sub-channel-up",
            CommsCapability.SubChannelUpHotkeyKey, Move(CommsCapability.Current, CommsCapability.Next));
        BindHotkey(_commsSubChannelDown, hotkeys.CommsSubChannelDown, "comms-sub-channel-down",
            CommsCapability.SubChannelDownHotkeyKey, Move(CommsCapability.Current, CommsCapability.Previous));

        Action Move(string channel, string? subChannel) => () => Avalonia.Threading.Dispatcher.UIThread.Post(
            () => MoveComms(channel, subChannel));
    }

    /// <summary>Moves the comms channel selection and says it; UI thread.</summary>
    private void MoveComms(string channel, string? subChannel)
    {
        if (_host is not null)
        {
            _host.Announcer.SayAloud(CommsCapability.Choose(_host.CommsChannels, channel, subChannel).Spoken);
        }
    }

    /// <summary>Moves the comms selection for a stick step and says it once the steps stop; UI thread.</summary>
    private void StepComms(string channel, string? subChannel)
    {
        if (_host is null)
        {
            return;
        }

        _commsStepSpeaker ??= new CommsStepSpeaker(_host.CommsChannels, _host.Announcer.SayAloud);
        _commsStepTimer ??= new Avalonia.Threading.DispatcherTimer(
            TimeSpan.FromMilliseconds(100),
            Avalonia.Threading.DispatcherPriority.Normal,
            (_, _) =>
            {
                _commsStepSpeaker.Poll(DateTimeOffset.UtcNow);

                if (!_commsStepSpeaker.Waiting)
                {
                    _commsStepTimer!.Stop();
                }
            });

        _commsStepSpeaker.Step(channel, subChannel, DateTimeOffset.UtcNow);

        if (_commsStepSpeaker.Waiting)
        {
            _commsStepTimer.Start();
        }
    }

    /// <summary>Steps the headset panel's zoom in, out or back to 100%; UI thread.</summary>
    private void StepHeadsetZoom(string direction)
    {
        if (_host is not null)
        {
            VrCapability.StepZoom(_host.Settings, direction, SettingsCaller.Hotkey);
        }
    }

    /// <summary>Enters or leaves headset resize mode; UI thread.</summary>
    private void ToggleHeadsetResize()
    {
        if (_host?.Vr is not { } vr)
        {
            return;
        }

        var outcome = vr.Resize(!vr.ResizeMode);

        // On and off are silent — the handles appearing or leaving is the answer. The other two are
        // spoken because the Commander is in the headset and cannot see this transcript.
        if (outcome is VrResizeOutcome.NoControllers or VrResizeOutcome.NoHeadset)
        {
            _host.Announcer.SayAside(VrResize.Describe(outcome));
        }
    }

    /// <summary>What a stick button bound to each hotkey action does, by its slot's settings key; UI thread.</summary>
    internal static readonly IReadOnlyDictionary<string, Action<MainWindow>> ButtonActions =
        new Dictionary<string, Action<MainWindow>>(StringComparer.Ordinal)
        {
            [InterfaceCapability.OpenSettingsButtonKey] = window => window.OpenSettings(),
            [InterfaceCapability.FocusAskButtonKey] = window => window.Panel.FocusAsk(),
            [InterfaceCapability.FindButtonKey] = window => window.ToggleFind(),
            [InterfaceCapability.ShowOverlayButtonKey] = window => window.ToggleOverlay(),
            [InterfaceCapability.MoveOverlayButtonKey] = window => window.MoveOverlay(),
            [VrCapability.ZoomInButtonKey] = window => window.StepHeadsetZoom("in"),
            [VrCapability.ZoomOutButtonKey] = window => window.StepHeadsetZoom("out"),
            [VrCapability.ResetZoomButtonKey] = window => window.StepHeadsetZoom("reset"),
            [VrCapability.ResizeButtonKey] = window => window.ToggleHeadsetResize(),
            [AudioCapability.ThumbsDownButtonKey] = window => window.ThumbsDownMusic(),
            [AudioCapability.AudioPlayerButtonKey] = window => window.ToggleAudioPlayer(),
            [CommsCapability.ChannelUpButtonKey] = window => window.StepComms(CommsCapability.Next, null),
            [CommsCapability.ChannelDownButtonKey] = window => window.StepComms(CommsCapability.Previous, null),
            [CommsCapability.SubChannelUpButtonKey] = window => window.StepComms(CommsCapability.Current, CommsCapability.Next),
            [CommsCapability.SubChannelDownButtonKey] = window => window.StepComms(CommsCapability.Current, CommsCapability.Previous),
        };

    /// <summary>
    /// Runs the action a pressed stick button is bound to; the window's own three only while it is active, and
    /// none while a bind is listening to the stick.
    /// </summary>
    private void OnActionButton(string key)
    {
        if (!BindCapture.IsListeningToTheStick
            && ActionButtons.Acts(key, IsActive)
            && ButtonActions.TryGetValue(key, out var act))
        {
            act(this);
        }
    }

    /// <summary>The SPEND row's figure and the dialog it opens, for whichever surface shows the row.</summary>
    internal static SpendDesk SpendDeskFor(AppHost host) => new(
        (owner, open) => new SpendDialog(
            host.Spend.Last,
            host.Spend,
            host.Speech.Spend,
            host.SpendLedger,
            host.Settings.Current,
            TimeZoneInfo.Local,

            // What makes the Reset button appear, and what "this session" means to it (#197).
            host.LaunchedAt,
            host.AccountReadersInUse(),
            transcription: host.Transcription,
            breakdown: () => open(new SpendBreakdownPage(host.SpendLedger, TimeZoneInfo.Local))).Over(owner),
        () => SpendDialog.SessionDollars(host.Spend, host.Speech.Spend, host.Settings.Current, host.Transcription),
        () => SpendDialog.SessionDetail(host.Spend, host.Speech.Spend, host.Settings.Current));

    /// <summary>
    /// Cuts an incident out of what is already in memory, and puts it in front of the Commander (#160).
    /// </summary>
    private static Donation.DonationDispatch DonationDispatchFor(AppHost host) =>
        Donation.DonationDispatch.For(
            host.Paths, host.Files, static () => D47.Core.Configuration.DonationSettings.Address, host.Loggers);

    /// <summary>
    /// One page for both shapes of sharing since #238, offered under one button — and the same page
    /// wherever the button is pressed.
    /// </summary>
    private async Task ShowDonationAsync(AppHost host)
    {
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        // Longest first, so the folder is replaced before the account name inside it and the second pass has
        // nothing left to half-match.
        var machine = new List<KeyValuePair<string, string>>
        {
            new(profile, "%USERPROFILE%"),
            new(Environment.UserName, "%USERNAME%"),
        };

        var paperwork = new ExcerptPaperwork(BuildInfo.Full, DateTimeOffset.Now);
        var folder = host.JournalDirectory ?? D47.Core.Journal.JournalFolder.DefaultPath();
        var now = DateTimeOffset.Now;

        var dispatch = DonationDispatchFor(host);

        // **Read from disk, per window, on a worker** (#173): the span is the thing being chosen, so it
        // happens per render rather than once. The tally travels with the rendered text so the window's own
        // figures (#338) do not have to re-derive it from the prose.
        Func<ExcerptRequest, (string Text, ExcerptTally Tally)> build = request =>
        {
            var journal = IncidentSources.Journals(host.Files, folder, request.From, request.To, _host?.Loggers.CreateLogger("Excerpt"));
            var log = IncidentSources.Logs(host.Files, host.Paths.Logs, request.From, request.To, TimeZoneInfo.Local);

            var excerpt = IncidentExcerpt.Take(
                journal,
                log,
                request,
                machine,
                host.GameState.Active?.Identity,
                host.GameState.Active?.Carrier);

            return (ExcerptReport.Render(excerpt, paperwork), excerpt.Tally);
        };

        var logger = _host?.Loggers.CreateLogger("Corpus");

        Pseudonyms? names = null;
        CorpusSurvey? surveyed = null;
        var from = DateTimeOffset.MinValue;

        Func<CorpusScope, IProgress<int>, CancellationToken, Task<Controls.HelpImprovePage.CorpusReading>> read =
            (scope, progress, cancel) => Task.Run(
                () =>
                {
                    names = IncidentExcerpt.Seeded(
                        host.GameState.Active?.Identity,
                        host.GameState.Active?.Carrier);

                    from = scope.From(now);

                    var survey = CorpusDonation.Survey(host.Files, folder, from, now, names, logger, progress, cancel);
                    surveyed = survey;

                    return new Controls.HelpImprovePage.CorpusReading(
                        survey,
                        CorpusReport.Render(survey, paperwork));
                },
                cancel);

        // **Declared once and used twice** (#181).
        Func<Stream, IProgress<int>, CancellationToken, Task> write =
            (stream, progress, cancel) => Task.Run(
                () =>
                {
                    if (names is not { } standIns)
                    {
                        return;
                    }

                    // **No BOM, and the caller is the one that owns the stream.** A byte order mark would sit
                    // in front of the first event and stop it parsing as JSON.
                    using var writer = new StreamWriter(
                        stream,
                        new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
                        bufferSize: 65536,
                        leaveOpen: true);

                    CorpusDonation.Write(host.Files, folder, from, now, standIns, writer, logger, progress, cancel);
                },
                cancel);

        Func<IReadOnlyList<string>, Stream, IProgress<int>, CancellationToken, Task> writePart =
            (files, stream, progress, cancel) => Task.Run(
                () =>
                {
                    if (names is not { } standIns)
                    {
                        return;
                    }

                    using var writer = new StreamWriter(
                        stream,
                        new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
                        bufferSize: 65536,
                        leaveOpen: true);

                    CorpusDonation.Write(
                        host.Files, folder, from, now, standIns, writer, logger, progress, cancel, files);
                },
                cancel);

        // The sends are null where there is nowhere to send, which is what makes each send button appear only
        // when it can work — the same rule the button itself follows.
        await Panel.Open(new Controls.HelpImprovePage(
            now,
            build,
            dispatch.CanSend
                ? (text, cancel) => dispatch.SendExcerptAsync(text, paperwork, cancel)
                : null,
            dispatch.Destination,
            read,
            write,
            dispatch.CanSend
                ? (report, progress, cancel) =>
                    dispatch.SendCorpusAsync(
                        report,
                        surveyed?.Parts() is { Count: > 1 } parts ? parts : [[]],
                        (files, stream, counted, token) => files.Count == 0
                            ? write(stream, counted, token)
                            : writePart(files, stream, counted, token),
                        paperwork,
                        progress,
                        cancel)
                : null,

            // The way back out, on the page that sent it (#295).
            async cancel =>
            {
                var forgotten = await dispatch.ForgetAsync(cancel);

                return forgotten.Receipt is { } receipt
                    ? $"{forgotten.Outcome.Said} A record of it is in {receipt}."
                    : forgotten.Outcome.Said;
            }));
    }

    private DefaultChange? _defaultChange;

    /// <summary>Shows the default change not yet told, if any, and records the defaults with nothing to tell.</summary>
    private void TellDefaultChange()
    {
        if (_host is not { } host)
        {
            return;
        }

        var state = host.ViewState.Load();
        var told = state.ToldDefaults;

        _defaultChange = DefaultChanges.Find(host.Settings.Current, ModelCatalogSource.Shared.Current, ref told);

        if (told.Count != state.ToldDefaults.Count || told.Any(pair => state.ToldDefaults.GetValueOrDefault(pair.Key) != pair.Value))
        {
            host.ViewState.Save(state with { ToldDefaults = told });
        }

        _model.DefaultChangeText = _defaultChange?.Text;
        _model.DefaultChangeAction = _defaultChange?.ActionLabel;
    }

    private void ResolveDefaultChange(bool apply)
    {
        if (_defaultChange is not { } change || _host is not { } host)
        {
            return;
        }

        var state = host.ViewState.Load();

        host.ViewState.Save(state with
        {
            ToldDefaults = new Dictionary<string, string>(state.ToldDefaults) { [change.Key] = change.Default },
        });

        if (apply)
        {
            host.Settings.Apply(change.SettingKey, change.Value, SettingsCaller.Panel);
        }

        TellDefaultChange();
    }

    private async Task CheckForUpdateAsync(AppHost host)
    {
        // Asked alongside the update check because it is the same trip and the same failure policy: anything
        // that goes wrong leaves the channel Unknown and shows no marker (#92).
        await ShowReleaseChannelAsync(host);

        var result = await host.Updates.ResultAsync(host.Version, CancellationToken.None);
        if (result.Outcome != UpdateCheckOutcome.NewerAvailable || result.Update is not { } update)
        {
            return;
        }

        SetPendingUpdate(update);
        _model.UpdateText = $"D47 {update.Version} is available — you're on {host.Version}.";
    }

    /// <summary>
    /// The same check, run from the Version row's own button rather than at startup — so it works with
    /// startup checking off, and says which of the four outcomes it found rather than only "found one"
    /// (#193).
    /// </summary>
    private async Task<string?> CheckForUpdateOnDemandAsync(IProgress<double> progress, CancellationToken cancellationToken)
    {
        if (_host is not { } host)
        {
            return "D47 could not check for an update.";
        }

        await ShowReleaseChannelAsync(host);

        var result = await host.Updates.ResultAsync(host.Version, cancellationToken);

        switch (result.Outcome)
        {
            case UpdateCheckOutcome.NewerAvailable when result.Update is { } update:
                SetPendingUpdate(update);
                _model.UpdateText = $"D47 {update.Version} is available — you're on {host.Version}.";
                return $"D47 {update.Version} is available.";

            case UpdateCheckOutcome.UpToDate:
                return $"D47 {host.Version} is the latest release.";

            case UpdateCheckOutcome.NotARelease:
                return "This build is not a release, so there is nothing to compare it with.";

            default:
                return "Could not reach GitHub, so D47 does not know whether there is a newer release.";
        }
    }

    /// <summary>The single record of the pending update, so About's Install row and the home banner agree.</summary>
    private void SetPendingUpdate(AvailableUpdate update)
    {
        _availableUpdate = update;

        if (_host is { } host)
        {
            host.PendingUpdateVersion = update.Version;
        }
    }

    /// <summary>Puts the pre-release mark in the three places it belongs, or leaves them bare (#92).</summary>
    private async Task ShowReleaseChannelAsync(AppHost host)
    {
        // A build from a working tree is answered from the binary and GitHub is not asked, because the answer
        // it would give is true about a different one: a local build's version compares equal to the release
        // it was cut from, so 0.84.3-local came up wearing 0.84.3's pre-release badge and claimed to be a
        // published build it was not.
        host.Channel = BuildInfo.IsLocal
            ? ReleaseChannel.Local
            : await host.Updates.ChannelAsync(host.Version, CancellationToken.None);

        Title = $"Directive 47 — {BuildInfo.Titled(ReleaseChannelText.Marked(BuildInfo.Semantic, host.Channel))}";

        Panel?.ShowChannel(host.Channel);
    }

    /// <summary>The home banner's own way in, running the same install the About area's button runs.</summary>
    private async void OnUpdateAccepted() =>
        await RunUpdateInstallAsync(new Progress<double>(), CancellationToken.None);

    /// <summary>Whether an install is already running, on either surface (#193).</summary>
    private bool _updateInstalling;

    /// <summary>
    /// Downloads the new build, verifies it, puts it where this one is and starts it (Phase 19: "the
    /// user is given an opportunity to exit, install it, and restart"). Shared by the home banner and the
    /// About area's Install row, so only one download runs at a time and both surfaces agree on progress
    /// (#193).
    /// </summary>
    private async Task<string?> RunUpdateInstallAsync(IProgress<double> progress, CancellationToken cancellationToken)
    {
        if (_availableUpdate is not { } update || _host is null)
        {
            return null;
        }

        if (_updateInstalling)
        {
            return $"D47 {update.Version} is already downloading.";
        }

        _updateInstalling = true;
        try
        {
            if (!update.CanInstall)
            {
                var reason = "This release has no installable build attached.";
                OpenReleasePage(update, reason);
                return reason;
            }

            _model.UpdateBusy = true;
            _model.UpdateText = $"Downloading D47 {update.Version}…";

            var reported = new Progress<double>(fraction =>
            {
                progress.Report(fraction);
                _model.UpdateText = $"Downloading D47 {update.Version} — {fraction:P0}";
            });

            var (payload, failure) = await _host.Installer
                .DownloadAsync(update, reported, cancellationToken);

            if (payload is null)
            {
                _model.UpdateBusy = false;
                var reason = Explain(failure);
                OpenReleasePage(update, reason);
                return reason;
            }

            _model.UpdateText = $"Installing D47 {update.Version}…";

            if (Environment.ProcessPath is not { } running
                || !_host.Installer.TrySwap(running, payload))
            {
                _model.UpdateBusy = false;
                var reason = Explain(UpdateFailure.CouldNotReplace);
                OpenReleasePage(update, reason);
                return reason;
            }

            // The successor starts before this one has exited, so the slot has to be handed over first or it
            // would find d47 "already running" and close itself — an accepted update that looks like the app
            // simply quitting.
            _host.StoppingBecause = "an accepted update is replacing this build";
            _host.ReleaseSingleInstance?.Invoke();

            // Started before this one exits, so the Commander sees d47 come back rather than watching it
            // vanish and having to find it again.
            Process.Start(new ProcessStartInfo(running) { UseShellExecute = true });
            Close();
            return null;
        }
        finally
        {
            _updateInstalling = false;
        }
    }

    /// <summary>Offers a Start Menu entry, once, on the first run that does not already have one.</summary>
    private async Task OfferStartMenuEntryAsync()
    {
        if (_host is null)
        {
            return;
        }

        // Read fresh and written back immediately, never cached: WindowPlacementMemory writes the same file,
        // and two holders of a stale copy is how one of them loses its changes.
        if (_host.ViewState.Load().StartMenuOffered)
        {
            return;
        }

        // Nothing to offer if there is one already — a Commander who made one by hand should never see this.
        if (StartMenuShortcut.Exists() || Environment.ProcessPath is not { } executable)
        {
            MarkOffered();
            return;
        }

        var wanted = await new ConfirmDialog(
            "Add to the Start Menu?",
            $"D47 runs from {executable}. A Start Menu entry means "
            + "you can find it by name instead of by remembering where you put it. It is one "
            + "shortcut, for you only, and you can delete it like any other.",
            confirmLabel: "Add it",
            declineLabel: "No thanks").AskAsync(this);

        // Recorded before acting, so failing to write the shortcut does not turn into the question coming
        // back every launch.
        MarkOffered();

        if (!wanted)
        {
            return;
        }

        if (!StartMenuShortcut.TryCreate(
                StartMenuShortcut.DefaultPath,
                executable,
                _host.Loggers.CreateLogger<MainWindow>()))
        {
            _model.Append(
                "I could not add the Start Menu entry. You can still run D47 from where it is.");
        }
    }

    private void MarkOffered()
    {
        if (_host is not null)
        {
            _host.ViewState.Save(_host.ViewState.Load() with { StartMenuOffered = true });
        }
    }

    private void OpenReleasePage(AvailableUpdate update, string reason)
    {
        _model.UpdateText = $"{reason} Opening the release page.";

        Process.Start(new ProcessStartInfo(update.ReleaseUrl) { UseShellExecute = true });
    }

    private static string Explain(UpdateFailure? failure) => failure switch
    {
        UpdateFailure.ChecksumMismatch =>
            "The download did not match the checksum published with it, so D47 did not run it.",
        UpdateFailure.BadArchive =>
            "The download was not a D47 build, so D47 did not install it.",
        UpdateFailure.CouldNotReplace =>
            "D47 could not replace itself where it is installed.",
        UpdateFailure.NothingToInstall =>
            "This release has no installable build attached.",
        _ => "The download did not finish.",
    };
}
