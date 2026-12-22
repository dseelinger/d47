using Avalonia;
using Avalonia.Threading;
using D47.App.Panel;
using D47.App.Theming;
using D47.Core;
using D47.Core.Adventures;
using D47.Core.Capabilities;
using D47.Core.Characters;
using D47.Core.Conversation;
using D47.Core.Checklists;
using D47.Core.Engineers;
using D47.Core.Loadout;
using D47.Core.Ships;
using D47.Core.Storage;
using D47.Core.Interface;
using D47.Core.Journal;
using D47.Core.Knowledge;
using Microsoft.Extensions.Logging.Abstractions;

namespace D47.App.Tests;

/// <summary>A panel with every tab furnished from empty services and its conditional roots shown, for tests that read its destinations.</summary>
internal sealed class PanelPathFixture : IDisposable
{
    private readonly SettingsHost _host;

    private PanelPathFixture(SettingsHost host) => _host = host;

    public PanelView Panel => _host.Panel;

    public static PanelPathFixture Open()
    {
        new ThemeManager(Application.Current!, NullLogger<ThemeManager>.Instance).Apply(TestSurface.Settings().Current.Ui.Theme);

        var (settings, viewState, paths) = TestSurface.Create();
        var (_, _, _, registry, _) = TestSurface.CreateFull(coverage: () => "x");
        var phrases = new LearnedPhrasesStore(
            Path.Combine(TestSurface.MemoryFolder("d47-panel-paths-phrases"), "phrases.json"),
            new MemoryFileSystem(),
            NullLogger<LearnedPhrasesStore>.Instance);
        var host = SettingsHost.Open(
            settings, viewState, paths,
            phrases: () => new PhrasesPage(registry, phrases, () => null));
        var panel = host.Panel;

        var root = TestSurface.MemoryFolder("d47-panel-paths");
        var memory = () => new MemoryFileSystem();
        CommanderGameState? game = null;
        Func<CommanderGameState?> state = () => game;

        var checklists = new ChecklistService(
            new ChecklistStore(Path.Combine(root, "checklist.json"), memory(), NullLogger<ChecklistStore>.Instance),
            new ChecklistProposalStore(Path.Combine(root, "checklist-proposals.json"), memory(), NullLogger<ChecklistProposalStore>.Instance),
            state);

        var builds = new ShipBuildStore(Path.Combine(root, "ships.json"), memory(), NullLogger<ShipBuildStore>.Instance);
        var kit = new OnFootBuildStore(Path.Combine(root, "on-foot.json"), memory(), NullLogger<OnFootBuildStore>.Instance);
        var ships = new ShipPlanService(builds, checklists, state);
        var onFoot = new OnFootPlanService(kit, checklists, state);
        var characterStore = new CharacterStore(Path.Combine(root, "characters.json"), memory(), NullLogger<CharacterStore>.Instance);
        var characters = new CharactersHost(
            () => characterStore,
            settings,
            _ => null,
            (_, _, _) => Task.FromResult<double?>(null));

        panel.EnableLoadout(
            ships, checklists, state, onFoot,
            construction: new ConstructionSurface(state, () => DateTimeOffset.UtcNow, null, null),
            characters: characters);
        panel.EnableEngineers(new EngineerPlanService(builds, kit, checklists, state), ships, state, onFoot, checklists: checklists);
        panel.EnableChecklist(checklists);
        panel.EnableRouting(new RoutingSurface(() => new NavRoute(), () => "Sol", CapabilityRegistry.Build([]), Plans: null, Commander: state)
        {
            Expeditions = new ExpeditionBook(Path.Combine(root, "expeditions.json"), memory(), NullLogger<ExpeditionBook>.Instance),
        });

        var book = new AdventureBook(
            new AdventureStore(Path.Combine(root, "adventures.json"), memory(), NullLogger<AdventureStore>.Instance),
            NullLogger<AdventureBook>.Instance);

        var generator = new AdventureGenerator(
            () => null, () => null, () => null, () => null, () => null, state,
            () => null, () => null, null, null, NullLogger.Instance);

        panel.EnableAdventures(new AdventureSurface(
            book, generator, state, () => "F1", () => DateTimeOffset.UtcNow, _ => { }, () => false, () => null, () => { }));

        var now = () => DateTimeOffset.UtcNow;

        panel.EnableMissions(state, now);
        panel.EnableStanding(state);
        panel.EnableStatistics(state, new D47.Core.Activities.ActivityLedger(memory(), NullLogger.Instance));
        panel.EnableCampaign(new CampaignSources(
            state,
            new D47.Core.Campaigns.CampaignStore(Path.Combine(root, "campaigns.json"), memory(), NullLogger<D47.Core.Campaigns.CampaignStore>.Instance),
            () => null,
            () => null,
            () => null,
            CapabilityRegistry.Build([])));
        panel.EnableSession(state);
        panel.EnableCombatStats(state, () => HistoryState.Done, now);
        panel.EnableCredits(state, () => HistoryState.Done, now);
        panel.EnableCodex(state, () => HistoryState.Done, now);
        panel.EnableGuardianLogs(state, new D47.Core.Knowledge.GuardianLogStore("guardian-logs.json", memory(), NullLogger<D47.Core.Knowledge.GuardianLogStore>.Instance));
        panel.EnableScreenshots(state, new ScreenshotSet(new MemoryFileSystem(), "C:/Pictures/D47", "C:/d47/thumbnails"));
        panel.EnableMedia();
        panel.EnableRawJournal();
        panel.EnableStarSystem(new StarSystemSurface(
            new Systems(), () => new JournalLocation("Sol", null, false, null)));

        // A root the window shows only while a short story can be asked for.
        panel.Nav.SetVisible(PanelTab.Stories, AdventuresPage.AskKey, true);

        Dispatcher.UIThread.RunJobs();
        return new PanelPathFixture(host);
    }

    private sealed class Systems : StubStarSystemService
    {
        public override Task<StarSystemProfile?> ProfileAsync(long systemAddress, CancellationToken cancellationToken) =>
            Task.FromResult<StarSystemProfile?>(null);

        public override Task<IReadOnlyList<SystemNameMatch>> MatchNamesAsync(string typed, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<SystemNameMatch>>([]);

        public override Task<IReadOnlyList<SystemNameMatch>> PrefixNamesAsync(string typed, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<SystemNameMatch>>([]);

        public override Task<PowerplayNeighbourhood> PowerplayNearAsync(string system, double lightYears, CancellationToken cancellationToken) =>
            Task.FromResult(new PowerplayNeighbourhood(0, []));
    }

    public void Dispose() => _host.Close();
}
