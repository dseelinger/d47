using Avalonia.Headless;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D47.App.Panel;
using D47.App.Theming;
using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Checklists;
using D47.Core.Configuration;
using D47.Core.Interface;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Ships;
using D47.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.App.Tests;

/// <summary>The To buy block on a ship page plots an outfitting route and opens it on Astrometrics › Plan (#1827).</summary>
[Trait("Category", "Integration")]
[Collection(nameof(ShipArtCollection))]
public class AShipPageRoutesToBuyWhatItsPlanStillNeedsTests
{
    private sealed class Outfitters : StubGalaxyService, IGalaxyService
    {
        public List<(IReadOnlyList<OutfittingItem> Items, string Near)> Asked { get; } = [];

        public List<int?> Ages { get; } = [];

        public Task<IReadOnlyList<OutfitterStation>> FindOutfittersAsync(
            IReadOnlyList<OutfittingItem> items, string referenceSystem, double maxDistance, PadSize? minPad, int? maxReportAgeHours, CancellationToken cancellationToken)
        {
            Asked.Add((items, referenceSystem));
            Ages.Add(maxReportAgeHours);

            Assert.True(OutfittingItem.TryParse("6A Fuel Scoop", out var scoop, out _));

            return Task.FromResult<IReadOnlyList<OutfitterStation>>(
            [
                new OutfitterStation(
                    new StationSummary { Name = "Ackerman Market", SystemName = "Eravate", MarketId = 1, Distance = 12.4 },
                    [scoop]),
            ]);
        }

        public Task<PowerplayNeighbourhood> PowerplayNearAsync(string system, double lightYears, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private sealed record Bench(
        ItemPage Page, PanelNavigator Nav, Outfitters Galaxy, RoutePlanBook Plans, string BuildId, ShipsMode Mode, OutfittingPlotter Plotter);

    private static Bench Set(bool twoScoops = false, bool located = true, long? balance = null, bool unpricedModule = false, string hull = "Python", params SlotPlan[] plans)
    {
        var folder = TempFolders.Create("d47-ship-to-buy");
        var settings = TestSurface.Settings();

        var game = new GameStateStore();

        foreach (var json in ((string[])
                 [
                     """{"timestamp":"2026-10-28T10:00:00Z","event":"Commander","FID":"F1","Name":"Fixture"}""",
                     """{"timestamp":"2026-10-28T10:00:01Z","event":"FSDJump","StarSystem":"LHS 3447","StarPos":[0,0,0]}""",
                 ]).Take(located ? 2 : 1).Concat(balance is { } credits
                     ? [$$"""{"timestamp":"2026-10-28T10:00:02Z","event":"LoadGame","FID":"F1","Commander":"Fixture","Credits":{{credits}}}"""]
                     : []))
        {
            Assert.True(JournalEvent.TryParse(json, NullLogger.Instance, out var parsed));
            game.Apply(parsed!);
        }

        var galaxy = new Outfitters();
        var book = new RoutePlanBook(Path.Combine(folder, "route-plans.json"), new MemoryFileSystem(), NullLogger<RoutePlanBook>.Instance);

        var registry = CapabilityRegistry.Build(
            [RouteCapability.Create(null, null, () => game.Active, settings, book, galaxy: galaxy)]);

        var checklists = TestSurface.Checklists(folder, () => game.Active);

        var ships = TestSurface.ShipPlans(checklists, folder, () => game.Active);

        var build = plans.Length > 0 ? ships.BuildFor(21, hull) : ships.Intend(hull)!;

        foreach (var plan in plans)
        {
            ships.Plan(build.Id, plan);
        }

        if (hull == "Python")
        {
            ships.Plan(build.Id, new SlotPlan("Slot01_Size6", Module: "Fuel Scoop") { Variant = "int_fuelscoop_size6_class5" });
        }

        if (unpricedModule)
        {
            ships.Plan(build.Id, new SlotPlan("Slot03_Size5", Module: "Shield Generator"));
        }

        if (twoScoops)
        {
            ships.Plan(build.Id, new SlotPlan("Slot02_Size6", Module: "Fuel Scoop") { Variant = "int_fuelscoop_size6_class5" });
        }

        var nav = new PanelNavigator();
        AssetsNav.Pages(nav, (LoadoutPages.FleetRoot, "Ships"));
        nav.Register(PanelTab.Astrometrics, new NavCrumb(RoutingPages.PlanRoot, "Plan"));

        var plotter = new OutfittingPlotter(registry, book, () => game.Active?.Location.StarSystem);
        var mode = new ShipsMode(ships, checklists, () => game.Active, outfitting: plotter);

        return new Bench(new ItemPage(mode, nav, build.Id, prompts: null), nav, galaxy, book, build.Id, mode, plotter);
    }

    private static Button Plot(Control root) =>
        root.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "PlotToBuy");

    private static Window Show(Control content)
    {
        new ThemeManager(Avalonia.Application.Current!, NullLogger<ThemeManager>.Instance).Apply(ThemeCatalog.Elite);

        var window = new Window
        {
            Content = content,
            Width = 1100,
            Height = 900,
            Background = (Avalonia.Media.IBrush)Avalonia.Application.Current!.Resources[ThemeManager.BgKey]!,
        };

        window.Show();
        Dispatcher.UIThread.RunJobs();

        return window;
    }

    private static long ListPrice(bool scoop = true)
    {
        var python = EliteSpecifications.Ship("python")!;

        return python.Cost!.Value
            + python.Stock.Sum(symbol => EliteSpecifications.Module(symbol)!.Cost!.Value)
            + (scoop ? EliteSpecifications.Module("int_fuelscoop_size6_class5")!.Cost!.Value : 0);
    }

    private static string Cr(long amount) => amount.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " CR";

    private static TextBlock Value(Control root, string text) =>
        root.GetVisualDescendants().OfType<TextBlock>().First(block => block.Text == text);

    private static Avalonia.Media.Color InkOf(TextBlock block) => ((Avalonia.Media.ISolidColorBrush)block.Foreground!).Color;

    private static Avalonia.Media.Color Theme(string key) => ((Avalonia.Media.ISolidColorBrush)Avalonia.Application.Current!.Resources[key]!).Color;

    [AvaloniaFact]
    public void ABalanceShortOfTheListPriceShowsHowFarShortInWarn()
    {
        using var kit = AppLook.ControlKit();
        var cost = ListPrice();
        var bench = Set(balance: cost - 1_000);
        var window = Show(bench.Page);
        var texts = Texts(bench.Page);

        Assert.Contains("COSTS AT MOST", texts);
        Assert.Contains(Cr(cost), texts);
        Assert.Contains("YOUR BALANCE", texts);
        Assert.Contains("SHORT BY", texts);
        Assert.Contains("At list price, before selling the modules they replace.", texts);
        Assert.NotEqual(Theme(ThemeManager.WarnKey), Theme(ThemeManager.AKey));
        Assert.Equal(Theme(ThemeManager.WarnKey), InkOf(Value(bench.Page, "1,000 CR")));
        Assert.Equal(Theme(ThemeManager.AKey), InkOf(Value(bench.Page, Cr(cost))));
        Assert.Equal(Theme(ThemeManager.AKey), InkOf(Value(bench.Page, Cr(cost - 1_000))));

        using var frame = window.CaptureRenderedFrame()!;
        frame.SaveCapture("ship-to-buy-short-by.png");
    }

    [AvaloniaFact]
    public void ABalanceThatCoversTheListPriceShowsWhatIsLeftInA()
    {
        using var kit = AppLook.ControlKit();
        var cost = ListPrice();
        var bench = Set(balance: cost + 2_500);
        Show(bench.Page);
        var texts = Texts(bench.Page);

        Assert.Contains("LEFT AFTER BUYING", texts);
        Assert.DoesNotContain("SHORT BY", texts);
        Assert.Equal(Theme(ThemeManager.AKey), InkOf(Value(bench.Page, "2,500 CR")));
    }

    [AvaloniaFact]
    public void WithNoBalanceYetOnlyTheCostTileIsShown()
    {
        using var kit = AppLook.ControlKit();
        var bench = Set();
        Show(bench.Page);
        var texts = Texts(bench.Page);

        Assert.Contains("COSTS AT MOST", texts);
        Assert.Contains(Cr(ListPrice()), texts);
        Assert.DoesNotContain("YOUR BALANCE", texts);
        Assert.DoesNotContain("LEFT AFTER BUYING", texts);
        Assert.DoesNotContain("SHORT BY", texts);
    }

    [AvaloniaFact]
    public void AnItemWithNoPriceIsCountedNamedAndKeepsTheComparisonOut()
    {
        using var kit = AppLook.ControlKit();
        var bench = Set(balance: 5_000_000_000, unpricedModule: true);
        Show(bench.Page);
        var texts = Texts(bench.Page);

        Assert.Contains("2 OF 3 ITEMS COST AT MOST", texts);
        Assert.Contains(Cr(ListPrice()), texts);
        Assert.Contains("YOUR BALANCE", texts);
        Assert.DoesNotContain("LEFT AFTER BUYING", texts);
        Assert.DoesNotContain("SHORT BY", texts);
        Assert.Contains("1 ITEM NOT PRICED", texts);
        Assert.Contains("D47 has no price for Shield Generator. It is not in the figure.", texts);
    }

    [AvaloniaFact]
    public void AListWithNoPricedItemHasNoTilesAndOnlyTheNotice()
    {
        using var kit = AppLook.ControlKit();
        var bench = Set(balance: 5_000_000_000, hull: "Anaconda Mk II");
        Show(bench.Page);
        var texts = Texts(bench.Page);

        Assert.DoesNotContain("COSTS AT MOST", texts);
        Assert.DoesNotContain("YOUR BALANCE", texts);
        Assert.DoesNotContain("At list price, before selling the modules they replace.", texts);
        Assert.Contains("NOT PRICED", texts);
        Assert.Contains("Anaconda Mk II is ARX early access only until you own one. This list has no figure.", texts);
        Assert.DoesNotContain(bench.Page.GetVisualDescendants().OfType<Grid>(), grid => grid.Name == "ToBuyCost");
    }

    [AvaloniaFact]
    public async Task PressingPlotAsksForTheListedItemsAndOpensTheRouteOnThePlanPage()
    {
        using var kit = AppLook.ControlKit();
        var bench = Set();
        Show(bench.Page);

        var toBuy = bench.Mode.ToBuy(bench.BuildId)!;

        Assert.StartsWith("2 items to buy: Python and 6A Fuel Scoop.", toBuy.Summary, StringComparison.Ordinal);
        Assert.Contains("within 500 ly", toBuy.Hint, StringComparison.Ordinal);
        Assert.True(Plot(bench.Page).IsEnabled);

        Plot(bench.Page).RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));

        for (var wait = 0; wait < 200 && bench.Nav.Tab != PanelTab.Astrometrics; wait++)
        {
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        var asked = Assert.Single(bench.Galaxy.Asked);

        Assert.Equal("LHS 3447", asked.Near);
        Assert.Equal(["Python", "6A Fuel Scoop"], asked.Items.Select(item => item.Display));
        Assert.Equal(PanelTab.Astrometrics, bench.Nav.Tab);
        Assert.Equal(RoutingPages.PlanRoot, bench.Nav.RootKeyOf(PanelTab.Astrometrics));
        Assert.Equal(
            [RoutingPages.PlanRoot, RoutingPages.ResultPrefix + RoutePlanKind.Outfitting],
            bench.Nav.TrailOf(PanelTab.Astrometrics).Select(crumb => crumb.Key));
        Assert.False(bench.Plans.Last(RoutePlanKind.Outfitting)!.Outfitting!.StorageChecked);
        Assert.Equal([72], bench.Galaxy.Ages);
        Assert.Equal(72, bench.Plans.Last(RoutePlanKind.Outfitting)!.Outfitting!.MaxReportAgeHours);
        Assert.Equal(500, bench.Plans.Last(RoutePlanKind.Outfitting)!.Outfitting!.MaxDistance);
        Assert.Equal("3 days", PickerValue(bench.Page));
    }

    [AvaloniaFact]
    public async Task APickedReportAgeIsWhatThePlotSendsAndAnyAgeIsZero()
    {
        using var kit = AppLook.ControlKit();
        var bench = Set();
        Show(bench.Page);

        var picker = bench.Page.GetVisualDescendants().OfType<D47.App.Controls.InlinePicker>().Single();
        Click(picker.GetVisualDescendants().OfType<Button>().Single(button => button.Name == D47.App.Controls.InlinePicker.ButtonName));
        Dispatcher.UIThread.RunJobs();
        Click(picker.GetVisualDescendants().OfType<Button>().Single(button =>
            button.Classes.Contains(D47.App.Controls.InlinePicker.OptionClass)
            && Avalonia.Automation.AutomationProperties.GetName(button) == "Any"));

        Plot(bench.Page).RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));

        for (var wait = 0; wait < 200 && bench.Nav.Tab != PanelTab.Astrometrics; wait++)
        {
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        Assert.Equal<int?[]>([null], [.. bench.Galaxy.Ages]);
        Assert.Null(bench.Plans.Last(RoutePlanKind.Outfitting)!.Outfitting!.MaxReportAgeHours);
    }

    [AvaloniaFact]
    public async Task APlotThatStoredARouteShowsAShortLineAndATileThatOpensIt()
    {
        using var kit = AppLook.ControlKit();
        var bench = Set();
        var window = Show(bench.Page);

        Plot(bench.Page).RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));

        for (var wait = 0; wait < 200 && bench.Nav.Tab != PanelTab.Astrometrics; wait++)
        {
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        bench.Nav.Show(PanelTabNames.AssetsRoot);
        Dispatcher.UIThread.RunJobs();

        Assert.Contains("1 stop. First: Ackerman Market, Eravate, 12 ly. 1 not found.", Texts(bench.Page));

        using (var frame = window.CaptureRenderedFrame()!)
        {
            frame.SaveCapture("ship-to-buy-short-line.png");
        }

        Click(bench.Page.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "OpenToBuyRoute"));

        Assert.Equal(PanelTab.Astrometrics, bench.Nav.Tab);
        Assert.Equal(
            [RoutingPages.PlanRoot, RoutingPages.ResultPrefix + RoutePlanKind.Outfitting],
            bench.Nav.TrailOf(PanelTab.Astrometrics).Select(crumb => crumb.Key));
    }

    [Fact]
    public void TheShortLineLeavesOutAnUnknownDistanceAndSaysHowManyWereNotFound()
    {
        var route = new OutfittingRoute(
            [new OutfittingStop("HIP 106601", "Catalina Cantina", null, ["a"]), new OutfittingStop("X", "Y", 3.2, ["b"])],
            ["c", "d", "e"]);

        Assert.Equal("2 stops. First: Catalina Cantina, HIP 106601. 3 not found.", OutfittingPlotter.ShortLine(route));
    }

    [AvaloniaFact]
    public async Task AFailedPlotShowsTheToolsTextAndNoOpenTile()
    {
        using var kit = AppLook.ControlKit();
        var bench = Set(located: false);
        Show(bench.Page);

        Plot(bench.Page).RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));

        for (var wait = 0; wait < 200 && bench.Page.GetVisualDescendants().OfType<TextBlock>().Any(block => block.Text == "Working it out…") || bench.Plans.Last(RoutePlanKind.Outfitting) is null && wait < 20; wait++)
        {
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        Assert.Empty(bench.Galaxy.Asked);
        Assert.DoesNotContain("Working it out…", Texts(bench.Page));
        Assert.Contains(Texts(bench.Page), text => text.Length > 0 && !text.StartsWith("1 stop", StringComparison.Ordinal) && text.Contains("system", StringComparison.OrdinalIgnoreCase));
        Assert.NotEqual(PanelTab.Astrometrics, bench.Nav.Tab);
        Assert.DoesNotContain(bench.Page.GetVisualDescendants().OfType<Button>(), button => button.Name == "OpenToBuyRoute");
    }

    [AvaloniaFact]
    public async Task ARepeatedItemIsCountedOnceInTheSummaryAndAskedForOnce()
    {
        using var kit = AppLook.ControlKit();
        var bench = Set(twoScoops: true);
        Show(bench.Page);

        Assert.Equal("3 items to buy: Python and 2 × 6A Fuel Scoop.", bench.Mode.ToBuy(bench.BuildId)!.Summary);

        Plot(bench.Page).RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));

        for (var wait = 0; wait < 200 && bench.Nav.Tab != PanelTab.Astrometrics; wait++)
        {
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        Assert.Equal(["Python", "6A Fuel Scoop"], Assert.Single(bench.Galaxy.Asked).Items.Select(item => item.Display));
    }

    private const string Explorer = "explorer_nx";

    private static readonly SlotPlan FreeHangar =
        new("Slot03_Size5", Module: "Mk II Vessel Hangar (free)") { Variant = "int_fighterbaymk2_size5_class1_free" };

    private static readonly SlotPlan Armour =
        new("Armour", Module: "Caspian Explorer Mk II Ablative Military Grade Composite") { Variant = "explorer_nx_armour_grade3" };

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AFreeModuleIsAskedForByItsStandardNameAndArmourIsLeftOutOfTheRoute(bool armour)
    {
        using var kit = AppLook.ControlKit();
        var bench = Set(hull: Explorer, plans: armour ? [Armour, FreeHangar] : [FreeHangar]);
        var window = Show(bench.Page);
        var texts = Texts(bench.Page);

        Assert.Contains(Cr(armour ? EliteSpecifications.Module(Armour.Variant)!.Cost!.Value : 0), texts);
        Assert.Contains(
            "The route finds stations selling the standard module. 5D Mk II Vessel Hangar (free) may not be in stock there.",
            texts);
        Assert.Equal(
            armour,
            texts.Contains("D47 cannot search for Caspian Explorer Mk II Ablative Military Grade Composite. The route leaves it out."));

        using (var frame = window.CaptureRenderedFrame()!)
        {
            frame.SaveCapture($"ship-to-buy-free{(armour ? "-and-armour" : string.Empty)}.png");
        }

        Plot(bench.Page).RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));

        for (var wait = 0; wait < 200 && bench.Nav.Tab != PanelTab.Astrometrics; wait++)
        {
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        Assert.Equal(["5D Mk II Vessel Hangar"], Assert.Single(bench.Galaxy.Asked).Items.Select(item => item.Display));
    }

    [AvaloniaFact]
    public void AListOfOnlyArmourNamesItAndHasNoButton()
    {
        using var kit = AppLook.ControlKit();
        var bench = Set(hull: Explorer, plans: Armour);
        var window = Show(bench.Page);
        var texts = Texts(bench.Page);

        Assert.Contains("1 item to buy: Caspian Explorer Mk II Ablative Military Grade Composite.", texts);
        Assert.Contains("D47 cannot search for Caspian Explorer Mk II Ablative Military Grade Composite.", texts);
        Assert.Contains(Cr(EliteSpecifications.Module(Armour.Variant)!.Cost!.Value), texts);
        Assert.DoesNotContain(texts, text => text.StartsWith("Plots from", StringComparison.Ordinal));
        Assert.DoesNotContain(bench.Page.GetVisualDescendants().OfType<Button>(), button => button.Name == "PlotToBuy");

        using var frame = window.CaptureRenderedFrame()!;
        frame.SaveCapture("ship-to-buy-armour.png");
    }

    [AvaloniaFact]
    public void TheOutfittingResultDrawsStopsANoticeAndWhatWasNotFound()
    {
        using var kit = AppLook.ControlKit();

        Assert.True(OutfittingItem.TryParse("6A Fuel Scoop", out _, out _));

        var route = new OutfittingRoute(
            [new OutfittingStop("Eravate", "Ackerman Market", 12.4, ["6A Fuel Scoop", "5A Thrusters"])],
            ["1H Guardian FSD Booster"])
        {
            Reference = "LHS 3447",
            MaxDistance = 50,
            StorageChecked = false,
        };

        var book = new RoutePlanBook("plans.json", new MemoryFileSystem(), NullLogger<RoutePlanBook>.Instance);
        book.Record(route, "1 stop for 2 of 3 items", new DateTimeOffset(2026, 10, 28, 19, 42, 0, TimeSpan.Zero));

        var page = new RoutePlanResultPage(book.Last(RoutePlanKind.Outfitting)!, plans: book);
        var window = Show(page);

        var texts = page.GetVisualDescendants().OfType<TextBlock>().Select(block => block.Text ?? string.Empty).ToList();

        Assert.Contains(texts, text => text.StartsWith("1 stop for 2 of 3 items, 12 ly", StringComparison.Ordinal));
        Assert.Contains("Ackerman Market", texts);
        Assert.Contains("Eravate", texts);
        Assert.Contains("6A", texts);
        Assert.Contains("Fuel Scoop", texts);
        Assert.Contains("5A", texts);
        Assert.Contains("Thrusters", texts);
        Assert.Contains("1H Guardian FSD Booster", texts);
        Assert.Contains(texts, text => text.StartsWith("Stored modules were not counted", StringComparison.Ordinal));
        Assert.Contains(texts, text => text == "No station within 50 ly of LHS 3447 sells these.");

        using var frame = window.CaptureRenderedFrame()!;
        frame.SaveCapture("outfitting-result.png");
    }

    private static OutfittingRoute SeedRoute(int? age) => new(
        [new OutfittingStop("Eravate", "Ackerman Market", 12.4, ["6A Fuel Scoop"])
        {
            StockLastSeen = new DateTimeOffset(2026, 10, 12, 8, 0, 0, TimeSpan.Zero),
        }],
        ["1H Guardian FSD Booster"])
    {
        Reference = "LHS 3447",
        MaxDistance = 50,
        MaxReportAgeHours = age,
        StorageChecked = true,
    };

    private static List<string> Texts(Control root) =>
        [.. root.GetVisualDescendants().OfType<TextBlock>().Select(block => block.Text ?? string.Empty)];

    private static string PickerValue(Control root) =>
        string.Concat(root.GetVisualDescendants().OfType<D47.App.Controls.InlinePicker>().Single()
            .GetVisualDescendants().OfType<TextBlock>().Single(block => block.Name == "InlinePickerValue")
            .Inlines!.OfType<Avalonia.Controls.Documents.Run>().Select(run => run.Text));

    private static Button? SearchButton(Control root) =>
        root.GetVisualDescendants().OfType<Button>().SingleOrDefault(button => button.Content as string == "Search");

    private static void Click(Button button) => button.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));

    private static RoutePlanResultPage ResultPage(Bench bench) =>
        new(bench.Plans.Last(RoutePlanKind.Outfitting)!, plans: bench.Plans, outfittingPlotter: bench.Plotter);

    [AvaloniaFact]
    public void TheOutfittingResultShowsItsAgeASearchButtonAndEachStopsReportDate()
    {
        using var kit = AppLook.ControlKit();
        var bench = Set();
        bench.Plans.Record(SeedRoute(72), "1 stop for 1 of 2 items", new DateTimeOffset(2026, 10, 28, 19, 42, 0, TimeSpan.Zero));

        var page = ResultPage(bench);
        var window = Show(page);

        using (var frame = window.CaptureRenderedFrame()!)
        {
            frame.SaveCapture("outfitting-result-with-search.png");
        }

        var texts = Texts(page);

        Assert.NotNull(SearchButton(page));
        Assert.Equal("3 days", PickerValue(page));
        Assert.Contains("outfitting reported 12 Oct 2026", texts);
        Assert.Contains("No station within 50 ly of LHS 3447 reported in the last 3 days sells these.", texts);
    }

    [AvaloniaFact]
    public void AStopWithNoReportDateSaysSo()
    {
        using var kit = AppLook.ControlKit();
        var bench = Set();
        var route = new OutfittingRoute([new OutfittingStop("Eravate", "Ackerman Market", 12.4, ["6A Fuel Scoop"])], []);
        bench.Plans.Record(route, "1 stop", default);

        var page = ResultPage(bench);
        Show(page);

        Assert.Contains("report date unknown", Texts(page));
    }

    [AvaloniaFact]
    public void AnOutfittingPlanStoredWithNoAgeShowsAnyInThePicker()
    {
        using var kit = AppLook.ControlKit();
        var bench = Set();
        bench.Plans.Record(SeedRoute(null), "1 stop", default);

        var page = ResultPage(bench);
        Show(page);

        Assert.Equal("Any", PickerValue(page));
    }

    [AvaloniaFact]
    public void OtherKindsOfPlanShowNeitherThePickerNorSearch()
    {
        using var kit = AppLook.ControlKit();
        var bench = Set();
        var plan = new StoredRoutePlan { Kind = RoutePlanKind.Trade, Headline = "Trade" };

        var page = new RoutePlanResultPage(plan, plans: bench.Plans, outfittingPlotter: bench.Plotter);
        Show(page);

        Assert.Null(SearchButton(page));
        Assert.Empty(page.GetVisualDescendants().OfType<D47.App.Controls.InlinePicker>());
    }

    [AvaloniaFact]
    public async Task SearchPlotsTheSamePlanAgainWithThePickedAgeAndRedraws()
    {
        using var kit = AppLook.ControlKit();
        var bench = Set();
        bench.Plans.Record(SeedRoute(72), "old", new DateTimeOffset(2026, 10, 28, 19, 42, 0, TimeSpan.Zero));
        var before = bench.Plans.Last(RoutePlanKind.Outfitting);

        var page = ResultPage(bench);
        Show(page);

        var picker = page.GetVisualDescendants().OfType<D47.App.Controls.InlinePicker>().Single();
        Click(picker.GetVisualDescendants().OfType<Button>().Single(button => button.Name == D47.App.Controls.InlinePicker.ButtonName));
        Dispatcher.UIThread.RunJobs();
        Click(picker.GetVisualDescendants().OfType<Button>().Single(button =>
            button.Classes.Contains(D47.App.Controls.InlinePicker.OptionClass)
            && Avalonia.Automation.AutomationProperties.GetName(button) == "Any"));
        Click(SearchButton(page)!);

        for (var wait = 0; wait < 200 && bench.Galaxy.Ages.Count == 0; wait++)
        {
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        Assert.Equal<int?[]>([null], [.. bench.Galaxy.Ages]);

        Assert.True(page.Refresh());
        Dispatcher.UIThread.RunJobs();

        Assert.Contains("report date unknown", Texts(page));
        Assert.DoesNotContain("outfitting reported 12 Oct 2026", Texts(page));
        Assert.Equal("Any", PickerValue(page));

        var asked = Assert.Single(bench.Galaxy.Asked);
        Assert.Equal("LHS 3447", asked.Near);
        Assert.Equal(["6A Fuel Scoop", "1H Guardian FSD Booster"], asked.Items.Select(item => item.Display));

        var after = bench.Plans.Last(RoutePlanKind.Outfitting);
        Assert.NotSame(before, after);
        Assert.Null(after!.Outfitting!.MaxReportAgeHours);
        Assert.Equal(50, after.Outfitting.MaxDistance);
        Assert.True(after.Outfitting.StorageChecked);
    }

    [Fact]
    public void EveryItemNameSurvivesBeingJoinedWithCommasAndReadBack()
    {
        foreach (var item in OutfittingItem.All)
        {
            Assert.DoesNotContain(',', item.Display);
            Assert.True(OutfittingItem.TryParse(item.Display, out var again, out var failure), failure);
            Assert.Equal(item, again);
        }
    }
}
