using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using D47.App.Theming;
using Microsoft.Extensions.Logging;

namespace D47.App;

public partial class App(AppHost? host) : Application
{
    /// <summary>The designer constructs the application with no host.</summary>
    public App() : this(host: null)
    {
    }

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        // Before the first window: the palette is application-level, and a window that opens ahead of it
        // would paint once in the wrong colours.
        if (host is not null)
        {
            var edhm = new D47.Core.Interface.EdhmThemeWatch(
                host.Files,
                D47.Core.Interface.EdhmTheme.DefaultPath(),
                host.Loggers.CreateLogger<D47.Core.Interface.EdhmThemeWatch>());
            var themes = new ThemeManager(this, host.Loggers.CreateLogger<ThemeManager>(), edhm);
            themes.FollowSettings(host.Settings);

            // A file EDHM owns, re-read only when it moves.
            host.Tick.Add("edhm theme", context => themes.Poll(context.Now));
        }

        MainWindow? window = null;

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = window = new MainWindow(host);
            Windowing.SplashScreen.Current?.Reached(Windowing.BootStage.Window);

            // Closing the window is how d47 is quit — there is no tray icon — and that has been true
            // only by accident: the default is to shut down when the last window closes, and d47 had
            // exactly one.
            desktop.ShutdownMode = Avalonia.Controls.ShutdownMode.OnMainWindowClose;
        }

        // After the framework is up, because the headset path rasterises a widget tree and needs a dispatcher
        // to do it on.
        if (host is not null)
        {
            // The walk back through older journals starts here rather than inside Start, so the panel is on
            // screen before a fresh install's first walk begins (#148).
            if (window is not null)
            {
                window.Opened += (_, _) =>
                {
                    Windowing.SplashScreen.Current?.Close();
                    host.ReportWindowUp();
                    _ = host.WarmUp();
                };
            }

            host.Vr = Headset.VrHost.Start(
                host.Panel,
                host.Audio,
                host.Settings,
                host.ViewState,
                host.Tick,
                host.Paths,
                host.Files,
                host.Loggers,
                host.Avatars,
                host.Paths.Data,

                // The same builder the window uses, which is the point: two of them would be two lists of
                // what a settings surface needs wired to it, and the headset's would be the one that silently
                // fell behind.
                window is null ? null : window.BuildSettingsPage,

                // And the checklist, which the headset copy needs more than the window does: a Window cannot
                // appear here, so this is the only way a Commander in VR sees it (Phase 25).
                host.Checklists,

                // And the fleet (Phase 26), with the suits and the gap beside it (Phase 27).
                host.Ships,
                () => host.GameState.Active,
                host.OnFootPlans,

                // And who to go and unlock next (Phase 28), which is the page whose whole design is for being
                // read where there is no second monitor.
                host.Unlocks,

                // And the long arcs, which ride the checklist tab and therefore reach the headset on exactly
                // the same terms it does (Phase 34).
                host.Goals?.Book,
                host.Goals?.Backfill,

                // And the stories (Phase 47), from 2026-08-22.
                window?.Adventures,

                // And the registry the settings page's learned phrases level reads (#171).
                host.Capabilities,

                // And where the Commander is going (Phase 37), from 2026-09-09 (#52): the window's own
                // record, so the headset's copy of the tab cannot fall behind it.
                window?.Routing,

                // And the fleet's own arithmetic (Phase 27) and the Hull pictures setting (#53, #247), read the
                // same way the window's copy reads it.
                () => host.ModulePower,
                () => host.Settings.Current.Ui.HullArt,

                // And the Engineers tab's two checkbox filters (#132), on the same terms as Hull pictures
                // above.
                new Panel.EngineerDirectoryMemory(host.ViewState),

                // And the clipboard, on the same terms as the window's copy (#157).
                host.Clipboard,

                // And every system name d47 already holds, so a ship turn naming one draws a chip in the
                // headset too (#159).
                host.SystemsInPlay,

                // And a tab's own settings strip (#218), on the same terms as the settings page above.
                window is null ? null : window.BuildSettingsStrip,

                // And the galaxy search material detail runs.
                galaxy: () => host.Galaxy,

                // And the visited-systems list, for the permit systems the nearest trader leaves out.
                visited: host.Visit,

                // And the Search tab's System page, on the window's record.
                starSystem: window?.StarSystem,
                activities: host.Activities,
                construction: window?.Construction,
                commanders: host.Commanders,
                watches: host.WatchesDesk,
                codexPictures: host.CodexPictureSet,
                regionFirsts: host.RegionFirsts,
                guardianLogs: host.GuardianLogs,
                missionRoutes: host.MissionRoutes,
                screenshots: host.Screenshots,
                learnedPhrases: host.LearnedPhrases,
                adventureDesk: host.AdventureDesk,
                characters: host.CharactersHost,
                podcasts: host.PodcastsHost,
                music: host.MusicHost,
                books: host.BooksHost,
                watch: host.WatchHost,
                buildTalk: host.BuildTalk,
                spend: MainWindow.SpendDeskFor(host),
                bgsTick: () => host.BgsTick?.Last,
                campaign: MainWindow.CampaignSourcesOf(host),
                powerplay: MainWindow.PowerplaySourcesOf(host),
                historyState: () => host.History.State,
                carrierHulls: new Panel.CarrierHullMemory(host.ViewState),
                nextBar: host.NextBar,
                modules: window?.ModulesSource,
                paneWidths: new Panel.PaneWidthMemory(host.ViewState, headset: true),
                columnArrangements: new Panel.ColumnArrangementMemory(host.ViewState, headset: true),
                storyPlayback: () => host.NewStoryPlayback(headset: true),
                controllerButtons: host.ControllerButtons,
                moduleCaptions: () => host.Modules?.Host.Captions ?? []);

            host.Vr.PanelPressed += host.Presence.PanelPressed;
            host.Speech.Spend.Recorded += host.Vr.RefreshSessionSpend;
            host.Transcription.Recorded += host.Vr.RefreshSessionSpend;

            // And the headset's copy of the panel can be the one asking for a spoken value (Phase 25), or
            // the one with a keyboard up for a value to be spelled onto (#51).
            var prompts = host.Vr.Prompts;
            var board = host.Vr.Board;

            host.PanelRouting.RoutePrompts(heard =>
            {
                var taking = prompts.IsListening ? (D47.Core.Interface.IHearsText)prompts
                    : board.IsListening ? board
                    : null;

                if (taking is null)
                {
                    return false;
                }

                Avalonia.Threading.Dispatcher.UIThread.Post(() => taking.Hear(heard));
                return true;
            });

            // And a spoken phrase moves the headset panel too.
            var ui = Avalonia.Threading.Dispatcher.UIThread;
            host.PanelRouting.RouteNavigation(
                host.Vr.Nav, move => ui.Post(move), openSystem: host.Vr.OpenSystem, openFound: host.Vr.OpenFound, openChart: host.Vr.OpenChart);
            host.PanelRouting.RoutePromptSurface(prompts, move => ui.Post(move), headset: true);

            // And a spoken "page down" moves the headset panel (#34) — the surface the request was made from,
            // where a ray on a twelve-pixel bar is the only alternative.
            host.PanelRouting.RouteScrolling(host.Vr.Scroll);

            // And the third surface: the mini panel on a monitor, for a Commander with no headset (Phase 48).
            host.Overlay = Windowing.OverlayPanel.Attach(
                host.Panel,
                host.Settings,
                host.ViewState,
                host.Tick,
                host.Elite,
                host.Loggers.CreateLogger<Windowing.OverlayPanel>(),
                host.Avatars,
                new Panel.MiniPanelServices
                {
                    Capabilities = host.Capabilities,
                    Checklists = host.Checklists,
                    Goals = host.Goals?.Book,
                    BackfillGoals = host.Goals?.Backfill,
                    Activities = host.Activities,
                    Unlocks = host.Unlocks,
                    Ships = host.Ships,
                    GameState = () => host.GameState.Active,
                    BgsTick = () => host.BgsTick?.Last,
                    SquadronFactions = host.SquadronFactions,
                    HistoryState = () => host.History.State,
                    OnFoot = host.OnFootPlans,
                    EngineersMemory = new Panel.EngineerDirectoryMemory(host.ViewState),
                    CarrierHulls = new Panel.CarrierHullMemory(host.ViewState),
                    NextBar = host.NextBar,
                    Construction = window?.Construction,
                    Adventures = window?.Adventures,
                    Routing = window?.Routing,
                    ModulePower = () => host.ModulePower,
                    HullArt = () => host.Settings.Current.Ui.HullArt,
                    Clipboard = host.Clipboard,
                    Known = host.SystemsInPlay,
                    BuildSettingsStrip = window is null ? null : window.BuildSettingsStrip,
                    Galaxy = () => host.Galaxy,
                    StarSystem = window?.StarSystem,
                    Commanders = host.Commanders,
                    Watches = host.WatchesDesk,
                    Modules = window?.ModulesSource,
                    Portraits = new Panel.SpeakerPortraits(host.SpeakerPictures, host.Loggers.CreateLogger<Panel.SpeakerPortraits>()),
                    RegionFirsts = host.RegionFirsts,
                    GuardianLogs = host.GuardianLogs,
                    MissionRoutes = host.MissionRoutes,
                    Podcasts = host.PodcastsHost,
                    Music = host.MusicHost,
                    Books = host.BooksHost,
                    Watch = host.WatchHost,
                });

            // Through the same route as the other two (Phase 45).
            host.PanelRouting.RouteNavigation(host.Overlay.Nav, move => ui.Post(move));

            // And the strip, which has no other way to scroll at all: the pointer goes straight through it,
            // so the wheel does too (#34).
            host.PanelRouting.RouteScrolling(host.Overlay.Scroll);

            // A switch, picked or logged in, leaves cached pages drawn for the previous Commander: every surface
            // rebuilds them.
            host.GameState.CommanderChanged += change =>
            {
                if (!change.IsAdoption)
                {
                    ui.Post(() =>
                    {
                        window?.Panel.CommanderPicked();
                        host.Vr.CommanderPicked();
                        host.Overlay?.CommanderPicked();
                    });
                }
            };

            // Last, because it reports the headset and the headset is brought up above.
            host.RecordStartup();
        }

        base.OnFrameworkInitializationCompleted();
    }
}
