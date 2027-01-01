using D47.Core.Interface;

namespace D47.App.Panel;

/// <summary>
/// Everything a mini-capable <see cref="PanelView"/> is furnished from. The headset and the overlay
/// both call <see cref="Furnish"/>, so neither can carry a page the other lacks.
/// </summary>
public sealed record MiniPanelServices
{
    public Func<Avalonia.Controls.Control>? SettingsPage { get; init; }

    public D47.Core.Capabilities.CapabilityRegistry? Capabilities { get; init; }

    public D47.Core.Conversation.LearnedPhrasesStore? LearnedPhrases { get; init; }

    public D47.Core.Checklists.ChecklistService? Checklists { get; init; }

    public D47.Core.Goals.GoalBook? Goals { get; init; }

    public Action? BackfillGoals { get; init; }

    public D47.Core.Activities.ActivityLedger? Activities { get; init; }

    public D47.Core.Engineers.EngineerPlanService? Unlocks { get; init; }

    public D47.Core.Ships.ShipPlanService? Ships { get; init; }

    public Func<D47.Core.Journal.CommanderGameState?>? GameState { get; init; }

    public Func<DateTimeOffset?>? BgsTick { get; init; }

    public D47.Core.Knowledge.SquadronFactions? SquadronFactions { get; init; }

    public Func<D47.Core.Journal.HistoryState>? HistoryState { get; init; }

    public D47.Core.Loadout.OnFootPlanService? OnFoot { get; init; }

    public EngineerDirectoryMemory? EngineersMemory { get; init; }

    public CarrierHullMemory? CarrierHulls { get; init; }

    public NextBarMemory? NextBar { get; init; }

    public ConstructionSurface? Construction { get; init; }

    public AdventureSurface? Adventures { get; init; }

    public D47.Core.Capabilities.Builtin.AdventureCapability.AdventureDesk? AdventureDesk { get; init; }

    public CharactersHost? Characters { get; init; }

    public PodcastsHost? Podcasts { get; init; }

    public BooksHost? Books { get; init; }

    public WatchHost? Watch { get; init; }

    public MusicHost? Music { get; init; }

    public D47.Core.Ships.BuildTalk? BuildTalk { get; init; }

    public RoutingSurface? Routing { get; init; }

    public Func<D47.Core.Journal.ModulePower>? ModulePower { get; init; }

    public Func<bool>? HullArt { get; init; }

    public D47.Core.Capabilities.Builtin.IClipboard? Clipboard { get; init; }

    public D47.Core.Knowledge.SystemsInPlay? Known { get; init; }

    public Func<string, Avalonia.Controls.Control?>? BuildSettingsStrip { get; init; }

    public Func<D47.Core.Knowledge.IGalaxyService?>? Galaxy { get; init; }

    /// <summary>What the Commander's visited-systems list says about a system, by FID and system address.</summary>
    public Func<string?, long, D47.Core.Journal.VisitState>? Visited { get; init; }

    public StarSystemSurface? StarSystem { get; init; }

    public CommanderRoster? Commanders { get; init; }

    public CampaignSources? Campaign { get; init; }

    public PowerplaySources? Powerplay { get; init; }

    public WatchesDesk? Watches { get; init; }

    public D47.App.Settings.ModulesSource? Modules { get; init; }

    public SpeakerPortraits? Portraits { get; init; }

    public CodexPictureSet? CodexPictures { get; init; }

    public D47.Core.Journal.RegionFirstBook? RegionFirsts { get; init; }

    public D47.Core.Knowledge.GuardianLogStore? GuardianLogs { get; init; }

    public D47.Core.Knowledge.MissionRouteBook? MissionRoutes { get; init; }

    public ScreenshotSet? Screenshots { get; init; }

    /// <summary>Enables every page the services allow, in the order the headset lists them.</summary>
    public void Furnish(PanelView view)
    {
        var gameState = GameState;

        if (Clipboard is not null)
        {
            view.EnableCopy(Clipboard);
        }

        if (Known is not null)
        {
            view.EnableSystemNames(Known, gameState is null ? null : () => gameState()?.Location.StarSystem);
        }

        if (gameState is not null)
        {
            view.EnableCommanderName(() => gameState()?.Identity.Name);
        }

        if (Portraits is not null)
        {
            view.EnableSpeakerPictures(Portraits);
        }

        if (SettingsPage is not null)
        {
            Func<PhrasesPage>? phrases = Capabilities is not null && LearnedPhrases is not null
                ? () => new PhrasesPage(Capabilities, LearnedPhrases, gameState ?? (() => null), prompts: view.Prompts)
                : null;

            view.EnableSettings(SettingsPage, phrases: phrases);
        }

        if (Checklists is not null)
        {
            view.EnableChecklist(Checklists, Goals);
        }

        if (Watches is not null)
        {
            view.EnableWatches(Watches);
        }

        if (gameState is not null)
        {
            view.EnableMissions(
                gameState,
                () => DateTimeOffset.Now,
                Capabilities,
                Clipboard is null ? null : text => Clipboard.SetTextAsync(text),
                MissionRoutes);
            view.EnableStanding(gameState, Goals, BackfillGoals);
            view.EnableStatistics(gameState, Activities);

            if (Campaign is not null)
            {
                view.EnableCampaign(Campaign);
            }

            if (Powerplay is not null)
            {
                view.EnablePowerplay(Powerplay);
            }

            view.EnableCombatStats(gameState, HistoryState ?? (() => D47.Core.Journal.HistoryState.Done), () => DateTimeOffset.UtcNow);
            view.EnableCredits(gameState, HistoryState ?? (() => D47.Core.Journal.HistoryState.Done), () => DateTimeOffset.UtcNow);
            view.EnableCodex(gameState, HistoryState ?? (() => D47.Core.Journal.HistoryState.Done), () => DateTimeOffset.UtcNow, CodexPictures, RegionFirsts, Capabilities);

            if (GuardianLogs is not null)
            {
                view.EnableGuardianLogs(gameState, GuardianLogs);
            }

            if (Screenshots is not null)
            {
                view.EnableScreenshots(gameState, Screenshots);
            }

            view.EnableSession(gameState);
        }

        if (Commanders is not null)
        {
            view.EnableCommanders(Commanders);
        }

        if (Modules is not null)
        {
            view.EnableModules(Modules);
        }

        view.EnableMedia(Podcasts, BuildSettingsStrip, Music, Books, Watch);
        view.EnableRawJournal();

        view.EnableLog(BuildSettingsStrip is null ? null : () => BuildSettingsStrip(PanelView.LogRoot));
        view.EnableConversationSettings(BuildSettingsStrip is null ? null : () => BuildSettingsStrip(PanelView.ConversationRoot));

        if (Routing is not null)
        {
            view.EnableRouting(Routing);
        }

        if (Adventures is not null)
        {
            view.EnableAdventures(
                Adventures,
                settingsStrip: BuildSettingsStrip is null
                    ? null
                    : () => BuildSettingsStrip(AdventuresPage.RootKey),
                desk: AdventureDesk,
                nextBar: NextBar,
                nextAction: Campaign?.NextAction);
        }

        if (CarrierHulls is not null)
        {
            view.EnableCarrierHulls(CarrierHulls);
        }

        if (Ships is not null && Checklists is not null && gameState is not null)
        {
            view.EnableLoadout(
                Ships,
                Checklists,
                gameState,
                OnFoot,
                ModulePower,
                HullArt,
                settingsStrip: BuildSettingsStrip is null
                    ? null
                    : () => BuildSettingsStrip(LoadoutPages.FleetRoot),
                carrierSettingsStrip: BuildSettingsStrip is null
                    ? null
                    : () => BuildSettingsStrip(LoadoutPages.CarrierRoot),
                galaxy: Galaxy,
                characters: Characters,
                talk: BuildTalk,
                status: Routing?.Status,
                construction: Construction,
                outfitting: Routing is { Registry: { } registry, Plans: { } planBook } routing
                    ? new OutfittingPlotter(registry, planBook, routing.Here)
                    : null,
                visited: Visited);
        }

        if (StarSystem is not null)
        {
            view.EnableStarSystem(StarSystem);
        }

        if (Unlocks is not null && Ships is not null && gameState is not null)
        {
            view.EnableEngineers(Unlocks, Ships, gameState, OnFoot, EngineersMemory, Checklists);
        }
    }
}
