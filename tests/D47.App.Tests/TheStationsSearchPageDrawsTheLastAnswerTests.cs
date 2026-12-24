using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D47.App.Controls;
using D47.App.Panel;
using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Configuration;
using D47.Core.Interface;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using static D47.App.Tests.ControlReading;

namespace D47.App.Tests;

/// <summary>Search › Stations runs search_stations from its form and draws the last answer, however it was asked (#1081).</summary>
public sealed class TheStationsSearchPageDrawsTheLastAnswerTests
{
    private const string Fid = "F1";

    private static readonly DateTimeOffset AskedAt = new(2026, 10, 10, 19, 42, 0, TimeSpan.Zero);

    private static readonly StationSearchResult TwoStations = new(
        "LTT 7786",
        2,
        [
            new StationSummary
            {
                Name = "Jameson Memorial",
                SystemName = "Shinrarta Dezhra",
                Type = "Orbis Starport",
                Distance = 4.2,
                DistanceToArrival = 1200,
                LargePads = 2,
                MediumPads = 4,
                ControllingFaction = "Pilots Federation Local Branch",
                Services = ["Market", "Black Market", "Restock", "Shipyard"],
                UpdatedAt = AskedAt,
            },
            new StationSummary
            {
                Name = "Ray Gateway",
                SystemName = "Alioth",
                Type = "Outpost",
                Distance = 9.9,
                DistanceToArrival = 40,
                MediumPads = 2,
                Services = ["Market", "Refuel", "Black Market"],
            },
        ]);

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

    private static readonly StationSearchResult ArcherCarrier = new(
        "LTT 7786",
        1,
        [
            new StationSummary
            {
                Name = "Stronghold Carrier",
                SystemName = "TZ Arietis",
                ControllingPower = "Jerome Archer",
                PowerState = "Stronghold",
                Distance = 29.8,
            },
        ]);

    /// <summary>The service behind the real search_stations tool, recording the query it was given.</summary>
    private sealed class Galaxy : StubGalaxyService
    {
        public List<StationQuery> Asked { get; } = [];

        public StationSearchResult Answer { get; init; } = TwoStations;

        public override Task<StationSearchResult> FindStationsAsync(StationQuery query, CancellationToken cancellationToken)
        {
            Asked.Add(query);
            return Task.FromResult(Answer);
        }

    }

    private sealed class World : GalaxySearchWorld
    {
        public World()
            : base(new Systems())
        {
            Registry = CapabilityRegistry.Build([GalaxyCapability.Create(Galaxy, () => "LTT 7786", Settings, searches: Board)]);
        }

        /// <summary>A world whose carrier searches go through the pledge filter.</summary>
        public World(StationSearchResult answer, PowerplayPledge pledge)
            : base(new Systems())
        {
            Galaxy = new Galaxy { Answer = answer };
            Registry = CapabilityRegistry.Build(
                [GalaxyCapability.Create(new StationPowerFilter(Galaxy, () => pledge), () => "LTT 7786", Settings, searches: Board)]);
        }

        public Galaxy Galaxy { get; } = new();

        protected override JournalLocation Here => new("LTT 7786", null, false, null);
    }

    private static GalaxySearchPosting Posting(IReadOnlyDictionary<string, string> arguments, StationSearchResult result) =>
        new(
            GalaxySearchKind.Stations,
            new Dictionary<string, string>(arguments, StringComparer.Ordinal),
            result.Reference,
            result,
            "Stations matched.",
            AskedAt);

    private static (PanelView Panel, Window Window) Shown(World world, bool headset = false, bool copy = false) =>
        SearchPanelHosting.Show(world.Surface, StationSearchPage.RootKey, headset, copy: copy ? new Clipboard() : null);

    private static StationSearchPage Page(Control root) => root.GetVisualDescendants().OfType<StationSearchPage>().Single();

    /// <summary>Scrolls to and ticks rows on the open services picker, then takes them.</summary>
    private static void TakeServices(Control panel, params string[] services)
    {
        var list = panel.GetVisualDescendants().OfType<PickerPage>().Single().GetControl<ListBox>("Choices");

        foreach (var service in services)
        {
            list.ScrollIntoView(list.ItemsSource!.Cast<PickerChoice>().Single(choice => choice.Text == service));
            Dispatcher.UIThread.RunJobs();

            panel.GetVisualDescendants().OfType<CheckBox>()
                .Single(box => box.Content is TextBlock { Text: { } text } && text == service)
                .IsChecked = true;
        }

        Dispatcher.UIThread.RunJobs();
        Press(panel.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "AcceptButton"));
    }

    [AvaloniaFact]
    public void TheHeadsetDrawsTheAnswerViewAndTheFormViewFullWidth()
    {
        var world = new World();
        world.Board.Post(Posting(new Dictionary<string, string> { ["material_trader"] = "Raw" }, TwoStations));
        var (panel, window) = Shown(world, headset: true);
        var page = Page(panel);

        Assert.True(page.ShowsAnswer);
        Assert.Equal(2, Rows(panel).Count(row => row.IsEffectivelyVisible));
        Assert.True(Named(panel, GalaxySearchPage.EditName).IsEffectivelyVisible);
        Assert.False(Named(panel, GalaxySearchPage.RunName).IsEffectivelyVisible);

        Press(Named(panel, GalaxySearchPage.EditName));

        Assert.False(page.ShowsAnswer);
        Assert.True(Named(panel, GalaxySearchPage.RunName).IsEffectivelyVisible);
        Assert.Equal("Raw", page.FormArguments()["material_trader"]);
        Assert.DoesNotContain(Rows(panel), row => row.IsEffectivelyVisible);

        Press(Named(panel, StationSearchPage.ChooseServicesName));

        Assert.Single(panel.GetVisualDescendants().OfType<PickerPage>());
        TakeServices(panel, "Black Market");

        Press(Named(panel, GalaxySearchPage.RunName));

        Assert.True(page.ShowsAnswer);
        Assert.Single(world.Galaxy.Asked);

        window.Close();
    }

    [AvaloniaFact]
    public void SearchOffersStationsAfterSystemsAndBodiesAfterThem()
    {
        var world = new World();
        var (panel, window) = Shown(world);

        Assert.Equal(
            [StarSystemPage.RootKey, SystemSearchPage.RootKey, StationSearchPage.RootKey, OutfittingSearchPage.RootKey, BodySearchPage.RootKey, SignalSearchPage.RootKey, CommoditiesPage.RootKey, RareGoodsPage.RootKey],
            panel.Nav.Roots(PanelTab.Search).Select(root => root.Key));

        window.Close();
    }

    [AvaloniaFact]
    public void ChoosingTwoServicesShowsTwoTilesAndRunSearchSendsThem()
    {
        var world = new World();
        var (panel, window) = Shown(world);
        var page = Page(panel);

        Press(Named(panel, StationSearchPage.ChooseServicesName));

        var picker = panel.GetVisualDescendants().OfType<PickerPage>().Single();
        Assert.Contains(StationSearchPage.ServicesHelp, VisibleText(picker));

        TakeServices(panel, "Rearm", "Black Market");

        var tiles = page.GetVisualDescendants().OfType<Button>().Where(button => button.Classes.Contains(StationSearchPage.ServiceClass)).ToList();
        Assert.Equal(["Black Market", "Rearm"], tiles.Select(tile => (string)tile.Tag!));

        Press(Named(panel, GalaxySearchPage.RunName));

        var asked = Assert.Single(world.Galaxy.Asked);
        Assert.Equal(["Black Market", "Restock"], asked.Services);
        Assert.Equal("Black Market, Rearm", page.FormArguments()["services"]);

        Press(tiles[0]);

        Assert.Equal("Rearm", page.FormArguments()["services"]);

        window.Close();
    }

    [AvaloniaFact]
    public void TheServicesPickerListsEveryServiceAlphabeticallyWithTickedOnesInPlace()
    {
        var world = new World();
        var (panel, window) = Shown(world);

        Page(panel).ChooseServices(["Workshop", "Rearm"]);
        Press(Named(panel, StationSearchPage.ChooseServicesName));

        var choices = panel.GetVisualDescendants().OfType<PickerPage>().Single()
            .GetControl<ListBox>("Choices").ItemsSource!.Cast<PickerChoice>().ToList();

        Assert.Equal(
            [
                "Apex Interstellar", "Bartender", "Black Market", "Construction Services", "Contacts", "Crew Lounge",
                "Fleet Carrier Administration", "Fleet Carrier Fuel", "Fleet Carrier Management", "Fleet Carrier Vendor",
                "Frontline Solutions", "Livery", "Market", "Material Trader", "Missions", "Missions Generated",
                "On Dock Mission", "Outfitting", "Pioneer Supplies", "Powerplay", "Rearm", "Record Cleaner",
                "Redemption Office", "Refinery Contact", "Refuel", "Repair", "Search and Rescue", "Shipyard", "Shop",
                "Social Space", "Squadron Bank", "System Colonisation", "Technology Broker", "Tuning",
                "Universal Cartographics", "Vista Genomics", "Workshop",
            ],
            choices.Select(choice => choice.Text));
        Assert.Equal(["Rearm", "Workshop"], choices.Where(choice => choice.Ticked).Select(choice => choice.Text));

        window.Close();
    }

    [AvaloniaFact]
    public void NoTypeTickedSendsNoTypeAndTheAnswerLeavesOutCarriers()
    {
        var world = new World();
        var (panel, window) = Shown(world);
        var page = Page(panel);

        page.ChooseServices(["Black Market"]);
        Press(Named(panel, GalaxySearchPage.RunName));

        Assert.False(page.FormArguments().ContainsKey("station_type"));
        var kinds = Assert.Single(world.Galaxy.Asked).Kinds!;
        Assert.DoesNotContain(StationKind.FleetCarrier, kinds);
        Assert.Contains(StationKind.Starport, kinds);

        page.TickType("Fleet carrier", true);
        Press(Named(panel, GalaxySearchPage.RunName));

        Assert.Equal("Fleet carrier", page.FormArguments()["station_type"]);
        Assert.Equal([StationKind.FleetCarrier], world.Galaxy.Asked[1].Kinds);

        window.Close();
    }

    [AvaloniaFact]
    public void TheAskedForColumnListsOnlyTheAskedForServicesEachStationHas()
    {
        var world = new World();
        world.Board.Post(Posting(new Dictionary<string, string> { ["services"] = "Black Market, Rearm" }, TwoStations));
        var (panel, window) = Shown(world);

        var rows = Rows(panel);
        Assert.Equal(2, rows.Count);
        Assert.Contains("Black Market, Rearm", VisibleText(rows[0]));
        Assert.DoesNotContain(VisibleText(rows[0]), text => text.Contains("Shipyard", StringComparison.Ordinal));
        Assert.Contains("Black Market", VisibleText(rows[1]));
        Assert.DoesNotContain(VisibleText(rows[1]), text => text.Contains("Refuel", StringComparison.Ordinal));
        Assert.Contains("2 STATIONS", VisibleText(panel));

        window.Close();
    }

    [AvaloniaFact]
    public async Task AVoicePostingRedrawsAnOpenPage()
    {
        var world = new World();
        var (panel, window) = Shown(world);

        Assert.Empty(Rows(panel));

        await Task.Run(() => world.Board.Post(Posting(new Dictionary<string, string> { ["material_trader"] = "Raw", ["station_type"] = "Outpost, Starport" }, TwoStations)), TestContext.Current.CancellationToken);
        Dispatcher.UIThread.RunJobs();

        var page = Page(panel);
        Assert.Equal(2, Rows(panel).Count);
        Assert.Equal("Raw", page.FormArguments()["material_trader"]);
        Assert.Equal("Starport, Outpost", page.FormArguments()["station_type"]);

        window.Close();
    }

    [AvaloniaFact]
    public void ChoosingTwoControllingFactionStatesSendsBothAndATileRemovesOne()
    {
        var world = new World();
        var (panel, window) = Shown(world);
        var page = Page(panel);

        Assert.DoesNotContain(page.GetVisualDescendants().OfType<InlinePicker>(), picker => picker.GetVisualDescendants().OfType<Button>().Any(button => Avalonia.Automation.AutomationProperties.GetName(button) == "state"));
        Assert.DoesNotContain("state", page.FormArguments().Keys);

        Press(Named(panel, StatesChooser.ChooseName));

        var picker = panel.GetVisualDescendants().OfType<PickerPage>().Single();
        Assert.Equal(21, GalaxyFilters.Find("state")!.Choices.Count);
        Assert.Equal("21 OF 21 CHOICES", string.Concat(picker.GetControl<TextBlock>("MatchCount").Inlines!.OfType<Avalonia.Controls.Documents.Run>().Select(run => run.Text)));
        Assert.Contains(StatesChooser.Help("Stations"), VisibleText(picker));

        StatePicking.Take(panel, "Expansion", "Boom");

        Assert.Equal(["Boom", "Expansion"], StatePicking.Tiles(page).Select(tile => (string)tile.Tag!));
        Assert.Equal("Boom, Expansion", page.FormArguments()["state"]);

        Press(Named(panel, GalaxySearchPage.RunName));

        Assert.Equal(["Boom", "Expansion"], Assert.Single(Assert.Single(world.Galaxy.Asked).Criteria, criterion => criterion.Filter.Name == "state").Choices);

        Press(StatePicking.Tiles(page)[0]);

        Assert.Equal("Expansion", page.FormArguments()["state"]);

        Press(StatePicking.Tiles(page)[0]);

        Assert.DoesNotContain("state", page.FormArguments().Keys);

        window.Close();
    }

    [AvaloniaFact]
    public void ReopeningTheStatesPickerTicksTheStatesAlreadyChosen()
    {
        var world = new World();
        var (panel, window) = Shown(world);

        StatePicking.Choose(panel, "Boom", "War");
        Press(Named(panel, StatesChooser.ChooseName));

        Assert.Contains("Use these · 2", VisibleText(panel));
        Assert.Contains("Boom", StatePicking.Ticked(panel));

        window.Close();
    }

    [AvaloniaFact]
    public void AListOfStatesFromElsewhereKeepsTheOfferedOnesAndClearEmptiesThem()
    {
        var world = new World();
        world.Board.Post(Posting(new Dictionary<string, string> { ["state"] = "War, Atlantis, Civil War" }, TwoStations));
        var (panel, window) = Shown(world);
        var page = Page(panel);

        Assert.Equal(["War", "Civil War"], StatePicking.Tiles(page).Select(tile => (string)tile.Tag!));
        Assert.Equal("War, Civil War", page.FormArguments()["state"]);

        Press(Named(panel, GalaxySearchPage.ClearName));

        Assert.Empty(StatePicking.Tiles(page));
        Assert.Empty(page.FormArguments());

        window.Close();
    }

    [AvaloniaFact]
    public void TheFormSendsEveryParameterTheToolTakes()
    {
        var world = new World();
        var (panel, window) = Shown(world);
        var page = Page(panel);

        page.Type("near", "Sol");
        page.Type("max_station_distance", "500");
        page.Type("min_distance", "200");
        page.Type("module", "Frame Shift Drive");
        page.Type("ship", "Cobra Mk III");
        page.Type("controlling_faction", "Diamond Frogs");
        page.Type("minimum population", "1000");
        page.TickType("Starport", true);
        page.ChooseServices(["Market"]);

        foreach (var name in (string[])["allegiance", "government", "station_economy", "station_state", "primary_economy", "power", "acquiring_power", "module_class", "module_rating", "module_mount"])
        {
            page.Pick(name, name is "module_class" ? "5" : name is "module_rating" ? "A" : name is "module_mount" ? "gimballed" : GalaxyFilters.Find(name)!.Choices[0]);
        }

        StatePicking.Choose(panel, GalaxyFilters.Find("state")!.Choices[0]);

        foreach (var stepper in page.GetVisualDescendants().OfType<Stepper>())
        {
            stepper.SelectedIndex = 1;
        }

        page.GetVisualDescendants().OfType<CheckBox>().Single(box => box.Content as string == "Only colonised systems").IsChecked = true;

        SearchDistance.Pick(page, 250);
        page.MaxReportAgeHours = 48;

        var tool = GalaxyCapability.Create(null, () => null, world.Settings).Tools.Single(t => t.Name == "search_stations");

        Assert.Equal(
            tool.Parameters.Select(parameter => parameter.Name).Except(["order_by", "order", "page", "limit"]).Order(StringComparer.Ordinal),
            page.FormArguments().Keys.Order(StringComparer.Ordinal));

        Press(Named(panel, GalaxySearchPage.ClearName));

        Assert.Empty(page.FormArguments());

        window.Close();
    }

    [AvaloniaFact]
    public void EveryPressableControlIsAtLeastFortyFourTall()
    {
        var world = new World();
        world.Board.Post(Posting(new Dictionary<string, string> { ["services"] = "Black Market" }, TwoStations));
        var (panel, window) = Shown(world);
        var page = Page(panel);
        page.ChooseServices(["Black Market", "Shipyard"]);
        Dispatcher.UIThread.RunJobs();

        PressTargets.AssertAtLeastFortyFourTall(page);

        window.Close();
    }

    [AvaloniaFact]
    public void TheStationsPageIsCaptured()
    {
        using var look = AppLook.Put();

        var world = new World();
        world.Board.Post(Posting(new Dictionary<string, string> { ["services"] = "Black Market, Rearm" }, TwoStations));
        var (_, window) = Shown(world);

        using var frame = window.CaptureRenderedFrame()!;
        frame.SaveCapture("search-stations.png");

        window.Close();
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ANamedPowersCarriersAreDrawnWithThePledgeDockingNeeds(bool headset)
    {
        var world = new World(ArcherCarrier, PowerplayPledge.Unpledged);
        var (panel, window) = Shown(world, headset);

        Page(panel).Run(new Dictionary<string, string> { ["station_type"] = "Stronghold carrier", ["power"] = "Jerome Archer" });
        Dispatcher.UIThread.RunJobs();

        Assert.Single(Rows(panel));
        Assert.Contains("You need to be pledged to Jerome Archer to dock there.", VisibleText(panel));

        window.Close();
    }

    [AvaloniaFact]
    public void AnAnswerOfOneUsesTheSingularNoun()
    {
        var world = new World();
        world.Board.Post(Posting(new Dictionary<string, string> { ["material_trader"] = "Raw" }, TwoStations with { Total = 1, Stations = [TwoStations.Stations[0]] }));
        var (panel, window) = Shown(world);

        Assert.Contains("1 STATION", VisibleText(panel));
        Assert.DoesNotContain("1 STATIONS", VisibleText(panel));

        window.Close();
    }

    private sealed class Clipboard : IClipboard
    {
        public Task<bool> SetTextAsync(string text, CancellationToken cancellationToken = default) => Task.FromResult(true);
    }

    private static List<string> Copies(Control root) =>
        [.. root.GetVisualDescendants().OfType<Button>().Select(CopyGlyph.GetCopies).OfType<string>()];

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void EverySystemNameCarriesACopyGlyph(bool headset)
    {
        var world = new World();
        world.Board.Post(Posting(new Dictionary<string, string> { ["material_trader"] = "Raw" }, TwoStations));
        var (panel, window) = Shown(world, headset, copy: true);

        Assert.Equal(["Shinrarta Dezhra", "Alioth"], Rows(panel).SelectMany(Copies).ToList());

        window.Close();
    }

    [AvaloniaFact]
    public void TheAnswerHeaderCarriesACopyGlyphAfterTheReference()
    {
        var world = new World();
        world.Board.Post(Posting(new Dictionary<string, string> { ["max_distance"] = "50" }, TwoStations));
        var (panel, window) = Shown(world, copy: true);

        Assert.Equal(new[] { "LTT 7786", "Shinrarta Dezhra", "Alioth" }, Copies(panel));

        window.Close();
    }

    [AvaloniaFact]
    public void WithoutACopyDelegateNoGlyphIsDrawn()
    {
        var world = new World();
        world.Board.Post(Posting(new Dictionary<string, string> { ["max_distance"] = "50" }, TwoStations));
        var (panel, window) = Shown(world);

        Assert.Empty(Copies(panel));

        window.Close();
    }
}
