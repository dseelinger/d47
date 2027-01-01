using D47.Core.Callouts;
using D47.Core.Capabilities.Builtin;
using D47.Core.Configuration;
using D47.Core.Conversation;
using D47.Core.Diagnostics;
using D47.Core.Journal;
using D47.Core.Storage;

namespace D47.Core.Capabilities;

/// <summary>The capability set d47 ships with.</summary>
public static class BuiltinCapabilities
{
    public static IReadOnlyList<CapabilityDescriptor> All(
        AppPaths paths,
        ILogVerbosityControl verbosity,
        GameStateStore gameState,
        SettingsService settings,
        LlmAvailabilityState llmAvailability,
        SpendTracker spend,
        string version,
        SpeechCapability.SpeechSurface speech,

        // What the App does for the fleet: describing what is stored, and rebuilding it from every journal on
        // disk when the Commander says it does not look right (#128).
        ShipsCapability.ShipsSurface fleet,

        // What this Commander has met and how a misheard name is recovered (#134).
        Builtin.SpokenNamesSurface heard,
        Conversation.TurnCancellation cancellation,
        CalloutEngine callouts,
        Func<CapabilityRegistry> registry,
        ListeningCapability.ListeningSurface listening,
        VrCapability.HeadsetSurface headset,
        Builtin.ActionSurface actions,
        Func<string> autonomous,
        Builtin.NavigationSurface navigation,
        Actions.MacroStore macros,
        Persona.PersonaHost personas,
        Checklists.ChecklistService checklists,

        // What was found in the Commander's own audio folder, and what was skipped.
        Func<string>? audioDrops = null,

        // Optional and therefore last: null in every normal run, and the diagnostics card then carries no
        // coverage row at all.
        Func<string>? coverage = null,

        // Null where nothing composed one — under the designer, and in a test that is not about it.
        Knowledge.IGalaxyService? galaxy = null,

        // Same story as the galaxy service, and the same host behind it — but a different protocol, so a
        // different seam (see RouteCapability).
        Knowledge.IRouteService? routes = null,

        // And a third protocol against that same host: lookups plus arithmetic run here, rather than a job
        // somebody else queues (Phase 36).
        Knowledge.ITradePlanService? trade = null,

        // The clock, injected because no Core component reads one.
        Func<DateTimeOffset>? now = null,

        // Tries a language-model provider's stored key against the real service, by provider id (Phase 16).
        Func<string, CancellationToken, Task<Configuration.SecretCheck>>? verifyLlmKey = null,

        // The live Status.json, which is the only thing that knows where the Commander is standing (Phase
        // 18).
        Func<Journal.GameStatus>? gameStatus = null,

        // Puts Elite in front (docs/plans/change-requests.md item 10).
        Func<Task<Builtin.FocusResult>>? raiseGame = null,

        // The Commander's mapped HOTAS switches (Phase 21).
        SwitchSurface? switches = null,

        // The Commander's own notes about systems (Phase 23).
        Lore.LoreBook? lore = null,

        // The Commander's timers and alarms (Phase 24).
        Utilities.Timekeeper? timekeeper = null,

        // How to present an instant locally.
        Func<TimeZoneInfo>? zone = null,

        // The Commander's ship builds (Phase 26).
        Ships.ShipPlanService? ships = null,

        // And their suit and weapon plans (Phase 27), on exactly the same terms.
        Loadout.OnFootPlanService? onFoot = null,

        // The engineer solver (Phase 28), on the same terms again.
        Engineers.EngineerPlanService? unlocks = null,

        // Whether the provider and model in use offer a server-side web search.
        Func<bool>? searchAvailable = null,

        // What the language-model endpoint said it serves, when d47 has asked it (Phase 29).
        Func<IReadOnlyList<string>>? endpointModels = null,

        // What d47 remembers about the Commander (Phase 31).
        Memory.MemoryBook? memories = null,

        // The Commander's log (Phase 33).
        Logbook.LogbookBook? logbook = null,

        // The Commander's long arcs (Phase 34).
        Goals.GoalBook? goals = null,

        // What pressing "read my journals" does for the arcs.
        Func<Action?>? backfillGoals = null,

        // Which core flies which ship (Phase 35).
        Persona.ShipCoreService? shipCores = null,

        // Where a plan is kept once it is made (Phase 37).
        Knowledge.RoutePlanBook? plans = null,

        // What d47 last offered to put on the clipboard (asked for 2026-08-21). **Last, and optional, for a
        // reason worth writing down.** It went in beside `checklists` first, as a required parameter, and
        // that silently re-bound every positional argument after it — `AppHost` compiled a `Func<bool>` into
        // a `Func<IReadOnlyList<string>>` slot and the error named neither the cause nor the caller.
        Conversation.ClipboardOffer? clipboard = null,

        // The waits the compound ship commands need (Phase 52).
        Builtin.ShipCommandSurface? shipCommands = null,

        // Where the last commodity answer is posted (Phase 49), so the Astrometrics tab draws what the Commander
        // was told rather than searching again.
        Knowledge.CommodityBoard? commodities = null,

        // Where the last shopping list is posted (Phase 50).
        Knowledge.SourcingBoard? sourcing = null,

        // What this build is, for the About area (#50).
        Builtin.AboutSurface? about = null,

        // What the audio recorder has kept (#164).
        Diagnostics.Recording.RecordingLog? recording = null,

        // Withdrawal that reaches the store and not only this machine (#167).
        LongPress? forgetDonations = null,

        // The standing directions the debrief pass drafts and the Commander adopts (<a
        // href=".com/dseelinger/d47/issues/162">#162</a>).
        Debrief.DebriefBook? debrief = null,

        // What the Community Goal commodity has made or lost, and the saved search that names it (<a
        // href=".com/dseelinger/d47/issues/296">#296</a>).
        Journal.CommodityLedger? ledger = null,
        Knowledge.CommunityGoalSearch? communityGoalSearch = null,

        // The system a nearest-first commodity search last found (#325), so "set a course" and "set a course
        // and take us out" have something to act on.
        Conversation.LastFoundSystem? lastFoundSystem = null,

        // The walk over older journals, which finishes after the window is up (#148).
        HistoryBackfill? history = null,

        // The plotted route as Elite last wrote it, so a jump count is read from the route file rather than
        // from a journal note the game overwrites mid-jump (#152).
        Func<Journal.NavRoute>? route = null,

        // The loop itself, so the diagnostics card can name a subscriber it has paused (#58).
        Ticking.TickLoop? ticking = null,

        // Whether timers and alarms register at all (#90); the clock registers either way. The app passes its
        // startup flag; the default is the registry the documentation gate numbers its pages from.
        bool timersAndAlarms = true,

        // The same instance TurnLoop reads, so the offer the drill opens is one TurnLoop can answer (#168).
        // Null builds a private one that nothing else reads, for a caller with no offer of its own.
        OfferWindow? offers = null,

        // What the flying Commander has taught D47 stands for a declared phrase (#169), listed and
        // forgotten on its own panel page (#171).
        Conversation.LearnedPhrasesStore? learnedPhrases = null,

        // Where a Commander has named a system so they can return to it by voice (#489).
        Conversation.BookmarkStore? bookmarks = null,

        // The marks the Commander has saved on the body they are at; null builds a private store.
        Builtin.SurfaceMarks? surfaceMarks = null,

        // The whole phrase book the model-free router accepts, macros and learned phrases included, so
        // the model can be told what actually works rather than guess (#229). Null builds one with no
        // dynamic commands, for a caller — a test — with no router of its own.
        Func<PhraseBook>? phraseBook = null,

        // Why a small-context model is offered fewer tools, for the model row (#423).
        Func<string?>? contextNote = null,

        // Opens the audio folder from its row; null where there is no shell to open it with.
        Action? openAudioFolder = null,

        // Pauses, resumes or skips the ambient music; null where nothing plays it.
        Func<Audio.MusicAction, string>? controlMusic = null,

        // Queues the playing library track for deletion; and whether a Music publish token is present.
        Func<Task<string>>? thumbsDownMusic = null,
        Func<bool>? musicMaintainer = null,

        // Starts deleting the queued library tracks and returns the reply.
        Func<string>? deleteMusicRejects = null,

        // The Thumbs-down tracks row: the queue's size, whether a deletion runs, the button's press and the watch.
        Func<int>? musicRejectCount = null,
        Func<bool>? musicRejectsRunning = null,
        Action? deleteMusicRejectsNow = null,
        Func<Action, Action>? watchMusicRejects = null,

        // Opens, closes or toggles the audio player, the Media › Music page; null where there is no window to show it in.
        Func<Audio.AudioPlayerAction, string>? audioPlayer = null,

        // What the Commander's own audio folder holds, for the status rows and their page.
        Func<D47.Core.Audio.OwnAudioReport>? ownAudio = null,

        // The planner's plan for each colonisation system, where one is composed.
        Func<D47.Core.Knowledge.ColonisationPlans?>? colonisationPlans = null,
        Func<D47.Core.Knowledge.ColonisationProgress?>? colonisationProgress = null,

        // The Commanders this Commander has met, for the commander-log tool.
        Journal.CommanderLog? commanderLog = null,

        // The music library download's state line, and a way to be told when it changes.
        Func<string?>? musicLibrary = null,
        Func<Action, Action>? watchMusicLibrary = null,

        // The organic data analysed and not yet sold (#526).
        ExobiologyLedger? exobiology = null,

        // Canonn's earlier biology finds, and the answers already fetched.
        D47.Core.Knowledge.ICommunityBiology? communityBiology = null,
        D47.Core.Knowledge.EarlierFinds? earlierFinds = null,
        D47.Core.Knowledge.SurveyedBiology? surveyedBiology = null,

        // The bodies mapped and not yet sold (#527).
        CartographyLedger? cartography = null,

        // Pauses and resumes the Commander's running story by voice.
        AdventureCapability.StorySwitch? storySwitch = null,

        // Answers a finished story's ending.
        AdventureCapability.EndingAnswer? endingAnswer = null,

        // Replaces the beat a story chapter is waiting on.
        AdventureCapability.BeatRefusal? beatRefusal = null,

        // Acts on the draft adventure by voice.
        AdventureCapability.AdventureDesk? adventureDesk = null,

        // Starts the Narrator's recap of the story under way.
        AdventureCapability.StoryRecapper? storyRecapper = null,

        // Marks the objective a story is waiting on done.
        AdventureCapability.ObjectiveMark? objectiveMark = null,

        // Sets course for, or copies, the system of the objective a story is waiting on.
        AdventureCapability.ObjectiveCourse? objectiveCourse = null,
        AdventureCapability.ObjectiveSteps? objectiveSteps = null,

        // Chooses an option of the choice a story chapter offers.
        AdventureCapability.StoryChoice? storyChoice = null,

        // The Commander's journal reminders (#643).
        Reminders.JournalReminderStore? journalReminders = null,

        // The Commander's spoken log entries.
        CaptainsLog.CaptainsLogStore? captainsLog = null,

        // The Commander's mining target, which the prospector callout reads (#607).
        Mining.MiningTargetStore? miningTargets = null,

        // The unpaid fines and bounties, and the live Status.json read.
        Journal.OutstandingCrimes? crimes = null,
        Func<Journal.GameStatus>? liveStatus = null,

        // When each activity was last done (#586).
        Activities.ActivityLedger? activities = null,

        // Where the last best cargo search is posted (#849).
        Knowledge.BestCargoBoard? cargo = null,

        // The unannounced mail ledger (#618).
        Journal.MailLedger? mail = null,

        // The friends reported online this game launch.
        Journal.FriendRoster? friends = null,

        // The comms channel selection.
        Conversation.CommsChannels? commsChannels = null,

        // Where every galaxy search answer is posted.
        Knowledge.GalaxySearchBoard? searches = null,

        // One star system's record.
        Knowledge.IStarSystemService? starSystems = null,

        // Elite's own list of the systems this Commander has visited.
        Journal.VisitedStarsBook? visitedStars = null,

        // The last 25 galaxy searches per Commander.
        Knowledge.SearchHistory? searchHistory = null,

        // The time of the last BGS tick, or null when none is held.
        Func<DateTimeOffset?>? bgsTick = null,

        // The daily index of FSS signals.
        Knowledge.ISignalIndexSource? signalIndex = null,

        // The signals the Commander has scanned.
        Journal.SignalSightings? signalSightings = null,

        // The minor faction each Commander has named for their squadron.
        Knowledge.SquadronFactions? squadronFactions = null,

        // The published rare index.
        Knowledge.IRareIndexSource? rareIndex = null,

        // The published commodity price index.
        Knowledge.ICommodityIndexSource? commodityIndex = null,

        // The markets the Commander has opened, which hold Elite's galactic averages.
        Func<IReadOnlyList<Knowledge.MarketSnapshot>>? markets = null,

        // The standing offer to plot a neutron route's first waypoint.
        Conversation.NeutronOffer? neutronOffer = null,

        // The standing offer to plot a passenger route's first stop.
        Conversation.PassengerStopOffer? passengerStop = null,
        Conversation.MissionStopOffer? missionStop = null,

        // Where the last optimum route for the missions is kept.
        Knowledge.MissionRouteBook? missionRoutes = null,

        // Hands a Commander pick to the tick thread, which writes game state.
        Action<Journal.CommanderIdentity>? pickCommander = null,

        // The kept GalNet articles, once the watch that fills them is built.
        Func<Knowledge.GalNetArchive?>? galNetArchive = null,

        // The server status watch, once it is built.
        Func<Knowledge.ServerStatusWatch?>? serverStatus = null,

        // Carrier warnings that answer "noted" and the snoozes (#837).
        Callouts.StandingWarnings? standingWarnings = null,

        // The Commander's saved binding profiles (#80).
        Input.BindingProfiles? bindingProfiles = null,

        // What the Commander is looking at, whether the model in use reads it, and the row's line when not.
        Interface.IScreenCapture? screen = null,
        Builtin.HeadsetKeeping? headsetPictures = null,
        Func<bool>? imagesAvailable = null,
        Func<string?>? pictureNote = null,

        // Where the donation identifier is read and deleted.
        Storage.IFileSystem? files = null,

        // The running story's pinned voices, for the voice-provider disclosure.
        Func<IReadOnlyList<Configuration.RunningStoryVoice>>? runningStory = null,

        // The systems the Commander's remote characters are in, for the galaxy search disclosure.
        Func<IReadOnlyList<string>>? remoteCharacterSystems = null,

        // The route file checked against Elite's route targets.
        Func<Journal.LiveRoute?>? liveRoute = null,

        // The modules read from data\modules, for the egress disclosure.
        Func<IReadOnlyList<Modules.InstalledModule>>? installedModules = null,

        // The Commander's background watches, for the list_watches tool.
        Func<IReadOnlyList<Watches.Watch>>? watches = null,
        Watches.WatchVoice? watchVoice = null,

        // Each Commander's campaign, and the systems the galaxy reports fetched this session placed each faction in.
        Campaigns.CampaignStore? campaigns = null,
        Campaigns.FactionSystemsSeen? campaignSystems = null,

        // The campaign faction's last report and ranked fronts, for get_campaign_fronts.
        Func<Campaigns.CampaignFrontsSnapshot?>? campaignFronts = null,

        // The one front the Commander is working, and the one proposed.
        Campaigns.CampaignFocus? campaignFocus = null,

        // Where the Commander has died and was the first to discover a body, for show_star_chart.
        Journal.TravelLog? travelLog = null,

        // The web app sign-in and its snapshot deletes, for the Privacy rows.
        Web.WebAppLink? webApp = null,

        // Each Commander's possible region firsts, and where one is sent when the Commander asks.
        Journal.RegionFirstBook? regionFirsts = null,
        Knowledge.IRegionFirstReport? regionFirstReport = null,

        // The hosts the cached podcast feeds name for their episodes, for the Podcasts disclosure.
        Func<IReadOnlyList<string>>? podcastEpisodeHosts = null,

        // The podcast player, shows and searches, once the host is built.
        Func<Podcasts.PodcastDesk?>? podcastDesk = null,

        // The book reader and shelf, once the host is built.
        Func<Books.BookDesk?>? bookDesk = null,

        // The video player, Your list and the catalogue, once the host is built.
        Func<Viewing.WatchDesk?>? watchDesk = null,

        // The module audio that can take the bare "play" and "pause", once the host is built.
        Func<Modules.ModuleMediaNow?>? moduleMedia = null,

        // The sources of the titles in Your list, in Continue watching or playing now, for the video disclosures.
        Func<IReadOnlyList<string>>? heldVideoSources = null,

        // The Commander's own scans, which correct a body search and count the bodies not scanned.
        Journal.OwnScanIndex? ownScans = null,

        // The systems each Commander's journals show with every body found.
        Journal.FullyFoundSystems? fullyFound = null,

        // The Guardian logs each Commander has marked decoded.
        Knowledge.GuardianLogStore? guardianLogs = null,

        // The expeditions each Commander has written.
        Knowledge.ExpeditionBook? expeditions = null,

        // Each Commander's Powerplay assignments, as read from the screen.
        Powerplay.PowerplayAssignmentStore? powerplayAssignments = null,

        // The pledged Power's last fetched lists and ranked orders, for get_powerplay_orders.
        Func<Powerplay.PowerplayOrdersSnapshot?>? powerplayOrders = null,

        // The order each Commander has taken.
        Powerplay.PowerplayOrderStore? powerplayOrderStore = null,

        // The routes each Commander saved under a name.
        Knowledge.SavedRouteBook? savedRoutes = null) =>
    [
        HelpCapability.Create(
            registry,
            offers ?? new OfferWindow(),
            phraseBook ?? (() => PhraseBook.From(registry(), [])),
            () => gameState.Active?.Identity.FrontierId is { Length: > 0 } fid ? learnedPhrases?.For(fid) ?? [] : []),
        DiagnosticsCapability.Create(paths, files ?? new Storage.DiskFileSystem(), verbosity, settings, version, coverage, history, ticking),
        JournalCapability.Create(
            gameState,
            () => history?.State ?? Journal.HistoryState.Done,
            route,
            cartography,
            now,
            crimes,
            liveStatus,
            bgsTick,
            liveRoute,
            squadronFactions,
            campaigns,
            mappingThreshold: () => settings.Current.Callouts.BodyValueThreshold,
            signals: signalSightings,
            ownScans: OwnScansOf(gameState, ownScans),
            everyBodyFound: address =>
                gameState.Active?.Identity.FrontierId is { Length: > 0 } fid && fullyFound?.Contains(fid, address) == true),
        CrewCapability.Create(() => gameState.Active),
        CarrierCapability.Create(() => gameState.Active, now ?? (() => DateTimeOffset.MinValue)),
        GalaxyCapability.Create(
            galaxy,
            () => gameState.Active?.Location.StarSystem,
            settings,

            // Whole markets already live behind the trade planner, and this fetches nothing new (Phase 49).
            trade,
            () => gameState.Active?.Location.StationName,
            commodities,
            now,
            heard,

            // Nearest first puts its winner on the clipboard the same way plot_course does, and remembers it
            // for the two voice commands (#325).
            navigation.Clipboard,
            lastFoundSystem,
            () => gameState.Active?.Reputation.Factions.Keys.ToArray() ?? [],
            () => gameState.Active,
            searches,
            starSystems,
            () => gameState.Active?.Location.SystemAddress,
            visitedStars,
            searchHistory,
            bgsTick,
            signalIndex,
            signalSightings,
            () => gameState.Active?.Location.StarPos,
            squadronFactions,
            rareIndex,
            gameStatus,
            navigation,
            OwnScansOf(gameState, ownScans),
            commodityIndex,
            markets),
        RouteCapability.Create(
            routes,
            trade,
            () => gameState.Active,
            settings,
            plans,
            now,
            navigation,
            checklists,
            cargo,
            galaxy,
            neutronOffer,
            gameStatus,
            visitedStars,
            savedRoutes),
        SpecificationCapability.Create(() => gameState.Active),
        EngineerCapability.Create(() => gameState.Active, unlocks),
        EngineeringCapability.Create(() => gameState.Active, galaxy, clipboard),
        OnFootCapability.Create(() => gameState.Active, onFoot, ships),
        ChecklistCapability.Create(checklists, ships, onFoot),
        ShipsCapability.Create(ships, fleet),
        GapCapability.Create(ships, onFoot, () => gameState.Active),
        ColonisationCapability.Create(
            () => gameState.Active,
            galaxy,
            settings,

            // The same sweep and the same cache the commodity search uses, so a build's shopping list and
            // "where do I buy tritium" cost one pull between them (Phase 50).
            trade,
            sourcing,
            now,
            colonisationPlans,
            colonisationProgress,
            checklists),

        // At the end of the run of ledgers, which is where the Commander put the tab itself (Phase 47).
        AdventureCapability.Create(storySwitch, endingAnswer, beatRefusal, adventureDesk, storyRecapper, objectiveMark, storyChoice, objectiveCourse, navigation, () => gameState.Active?.Carrier.Owned == true, objectiveSteps),

        SystemNameCapability.Create(() => gameState.Active),
        LoreCapability.Create(
            lore,
            () => LoreCapability.PlaceOf(gameState.Active),
            now ?? (() => DateTimeOffset.MinValue)),
        ExobiologyCapability.Create(routes, () => gameState.Active, settings, gameStatus, plans, now, exobiology, communityBiology, earlierFinds, galaxy, surveyedBiology),
        CommunityGoalCapability.Create(
            () => gameState.Active,
            now ?? (() => DateTimeOffset.MinValue),
            ledger,
            communityGoalSearch,
            settings),
        ConversationCapability.Create(
            settings, llmAvailability, spend, cancellation, speech.Silence, verifyLlmKey,

            // The same tracker the speech rows read, so "what has this cost" cannot answer two different
            // numbers depending on where it is asked (Phase 19).
            speech.SpeechSpend,

            // Late-bound like the voice list, and for the same reason: it is fetched from the endpoint over
            // the network well after this point in composition.
            endpointModels,
            contextNote,
            pictureNote),
        PersonaCapability.Create(personas, settings, shipCores),
        SpeechCapability.Create(speech),
        AudioCapability.Create(audioDrops, openAudioFolder, controlMusic, musicLibrary, watchMusicLibrary, thumbsDownMusic, musicMaintainer, deleteMusicRejects, ownAudio, musicRejectCount, musicRejectsRunning, deleteMusicRejectsNow, watchMusicRejects, audioPlayer, () => adventureDesk?.PlaybackOpen() == true, () => MediaOwners.Of(null, bookDesk, podcastDesk, watchDesk, moduleMedia) != MediaOwner.Music),
        ListeningCapability.Create(settings, listening),
        LearnedPhrasesCapability.Create(
            learnedPhrases,
            () => gameState.Active?.Identity.FrontierId ?? string.Empty,
            phraseBook ?? (() => PhraseBook.From(registry(), []))),
        CalloutCapability.Create(
            () => CalloutCapability.Describe(callouts, settings.Current),
            new RegionFirstReporting(
                () => gameState.Active,
                regionFirsts,
                regionFirstReport,
                $"Directive 47 {Updates.ReleaseVersion.Semantic(about?.Build ?? version)}",
                now ?? (() => DateTimeOffset.UtcNow)),
            () => settings.Current.Callouts.HomeSystem),
        InterfaceCapability.Create(),
        VrCapability.Create(settings, headset),
        FocusCapability.Create(raiseGame),
        .. ActionCapabilities.All(actions, shipCommands, navigation, lastFoundSystem),
        AutonomousCapability.Create(autonomous),
        NavigationCapability.Create(navigation),
        BookmarksCapability.Create(
            bookmarks,
            () => gameState.Active?.Identity.FrontierId ?? string.Empty,
            gameStatus,
            () => gameState.Active,
            phraseBook ?? (() => PhraseBook.From(registry(), [])),
            now ?? (() => DateTimeOffset.MinValue),
            starSystems,
            travelLog),
        CommsCapability.Create(
            actions,
            () => settings.Current.Actions.Chat,
            mail,
            () => gameState.Active?.Identity.FrontierId,
            friends,
            () => gameState.IsGameRunning,
            commsChannels),
        MacroCapability.Create(macros, actions),
        SwitchCapability.Create(switches ?? SwitchSurface.Inert, () => settings.Current.Actions.Keyboard),
        ClockCapability.Create(now, zone),
        .. Optional(timersAndAlarms, () => UtilitiesCapability.Create(timekeeper, now, zone)),

        // Beside Privacy rather than anywhere near the game capabilities, and immediately before it so that
        // adding this shifted two documentation pages rather than twenty-seven — the nav order is the
        // registry index, which Phase 26 learned the expensive way.
        MemoryCapability.Create(memories, now ?? (() => DateTimeOffset.MinValue), settings),

        // Beside Memory, which is the other card about what d47 carries between sessions — and directly after
        // it, because a Commander looking for "what has D47 learned about how I like to be talked to" looks
        // next to "what does D47 remember about me".
        DebriefCapability.Create(debrief),

        LogbookCapability.Create(logbook),

        // And after the log, for the fourth time and the same reason.
        GoalsCapability.Create(
            goals,
            backfillGoals ?? (() => null),
            now ?? (() => DateTimeOffset.MinValue)),

        MissionsCapability.Create(() => gameState.Active, now ?? (() => DateTimeOffset.MinValue), trade, settings, starSystems, passengerStop, missionStop, missionRoutes),

        PowerplayCapability.Create(
            () => gameState.Active,
            settings,
            screen,
            starSystems,
            powerplayAssignments,
            now ?? (() => DateTimeOffset.MinValue),
            powerplayOrders,
            powerplayOrderStore),

        // The donation identifier is read from the same AppPaths the diagnostics rows already take, so this
        // list keeps the shape it has — no parameter inserted in the middle, which is the one edit this file
        // records as silently rebinding everything after it.
        PrivacyCapability.Create(
            settings, searchAvailable, memories, recording, paths.DonorTokenFile, forgetDonations, imagesAvailable, files, runningStory, remoteCharacterSystems, installedModules, webApp, podcastEpisodeHosts, heldVideoSources),
        SettingsCapability.Create(settings),
        RemindersCapability.Create(
            journalReminders,
            () => gameState.Active?.Identity.FrontierId ?? string.Empty,
            now ?? (() => DateTimeOffset.MinValue),
            standingWarnings),
        MiningCapability.Create(
            miningTargets,
            () => gameState.Active?.Identity.FrontierId ?? string.Empty,
            () => history?.State ?? Journal.HistoryState.Done,
            fid => history?.MiningRuns?.GetValueOrDefault(fid),
            () => gameState.Active?.SurfaceMining,
            now),
        ActivitiesCapability.Create(
            activities,
            () => gameState.Active?.Identity.FrontierId,
            now ?? (() => DateTimeOffset.MinValue)),

        CommandersCapability.Create(
            () => history?.Commanders,
            () => gameState.Active?.Identity.FrontierId,
            pickCommander ?? (_ => { })),

        BindingProfilesCapability.Create(bindingProfiles),

        ScreenCapability.Create(
            settings,
            screen,
            new PictureKeeping(
                cancellationToken => actions.Input.SendAsync(ScreenCapability.ScreenshotKey, cancellationToken),
                () => gameState.Active,
                now ?? (() => DateTimeOffset.MinValue),
                headsetPictures)),

        SurfaceGuidanceCapability.Create(
            surfaceMarks ?? new Builtin.SurfaceMarks(),
            () => gameState.Active,
            gameStatus,
            now ?? (() => DateTimeOffset.MinValue),
            earlierFinds),

        CaptainsLogCapability.Create(
            captainsLog,
            () => gameState.Active?.Identity.FrontierId ?? string.Empty,
            () => gameState.Active,
            gameStatus,
            now ?? (() => DateTimeOffset.MinValue)),
        CommanderLogCapability.Create(commanderLog, () => gameState.Active?.Identity.FrontierId ?? string.Empty),
        ScreenshotsCapability.Create(),
        GalNetCapability.Create(
            galNetArchive ?? (() => null)),
        ServerStatusCapability.Create(
            serverStatus ?? (() => null),
            now ?? (() => DateTimeOffset.MinValue)),

        CharactersCapability.Create(),

        WatchesCapability.Create(watches ?? (() => []), voice: watchVoice),

        CampaignCapability.Create(campaigns, () => gameState.Active, squadronFactions, galaxy, campaignSystems, campaignFronts, campaignFocus),

        AstrometricsCapability.Create(() => gameState.Active, fid => travelLog?.Deaths(fid) ?? [], fid => travelLog?.FirstDiscoveries(fid) ?? []),

        PodcastCapability.Create(
            podcastDesk ?? (() => null),
            () => adventureDesk?.PlaybackOpen() == true,
            () => MediaOwners.Of(null, bookDesk, podcastDesk, watchDesk, moduleMedia) == MediaOwner.Podcast,

            // A module has no tool for skipping by seconds, so these phrases leave modules out.
            () => MediaOwners.Of(null, bookDesk, podcastDesk, watchDesk) == MediaOwner.Video),

        BookCapability.Create(bookDesk ?? (() => null), () => adventureDesk?.PlaybackOpen() == true, () => MediaOwners.Of(null, bookDesk, podcastDesk, watchDesk, moduleMedia) == MediaOwner.Book),

        WatchCapability.Create(
            watchDesk ?? (() => null),
            () => adventureDesk?.PlaybackOpen() == true,
            () => MediaOwners.Of(null, bookDesk, podcastDesk, watchDesk, moduleMedia) == MediaOwner.Video,

            // A module has no tool for skipping by seconds, so these phrases leave modules out.
            () => MediaOwners.Of(null, bookDesk, podcastDesk, watchDesk) == MediaOwner.Video),

        GuardianLogsCapability.Create(
            guardianLogs,
            () => gameState.Active?.Identity.FrontierId ?? string.Empty,
            () => Knowledge.RamTah.Live(gameState.Active?.Missions ?? Journal.MissionBoard.Empty),
            () => gameState.Active?.GuardianSite,
            () => gameState.Active?.Location.StarPos),

        ExpeditionCapability.Create(
            expeditions,
            () => gameState.Active?.Identity.FrontierId ?? string.Empty,
            () => gameState.Active,
            now ?? (() => DateTimeOffset.MinValue),
            bookmarks,
            starSystems,
            navigation),

        // LAST, and it has to be last twice over (#50) - for two different reasons, which is what makes this
        // easy to get wrong twice (#83).
        AboutCapability.Create(
            paths,

            // **Derived from the stamp rather than taken from the caller** (#92).
            Updates.ReleaseVersion.Semantic(about?.Build ?? version),
            about?.Build ?? version,
            about?.ShowChangelog,
            about?.ShowChangelogOnline,
            about?.AddToStartMenu,
            about?.StartMenuWanted,
            about?.SetUpKeys,
            about?.ShowCommunity,
            about?.Channel,
            about?.CheckForUpdate,
            about?.InstallUpdate,
            about?.PendingUpdateVersion,
            about?.OpenDataFolder),
    ];

    /// <summary>The active Commander's own record of a system, or null where no index is kept. Reads journal files.</summary>
    private static Func<long, CancellationToken, Journal.OwnSystem?>? OwnScansOf(Journal.GameStateStore gameState, Journal.OwnScanIndex? index) =>
        index is null
            ? null
            : (address, token) => gameState.Active?.Identity.FrontierId is { Length: > 0 } fid ? index.Read(fid, address, token) : null;

    private static IEnumerable<CapabilityDescriptor> Optional(bool registered, Func<CapabilityDescriptor> create) =>
        registered ? [create()] : [];
}
