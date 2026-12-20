using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D47.App.Controls;
using D47.App.Panel;
using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Interface;
using D47.Core.Journal;
using D47.Core.Knowledge;
using Xunit;
using static D47.App.Tests.ControlReading;

namespace D47.App.Tests;

/// <summary>Search › Commodities draws every commodity with its prices, by category, and opens the Market from a row (#2971).</summary>
public sealed class TheCommoditiesPageDrawsThePricesTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);

    private sealed class Index(CommodityIndex? index) : ICommodityIndexSource
    {
        public Task<CommodityIndex?> GetAsync(CancellationToken cancellationToken) => Task.FromResult(index);
    }

    private sealed class Systems : StubStarSystemService
    {
        public override Task<StarSystemProfile?> ProfileAsync(long systemAddress, CancellationToken cancellationToken) =>
            Task.FromResult<StarSystemProfile?>(null);

        public override Task<IReadOnlyList<SystemNameMatch>> MatchNamesAsync(string typed, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<SystemNameMatch>>([]);

        public override Task<IReadOnlyList<SystemNameMatch>> PrefixNamesAsync(string typed, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<SystemNameMatch>>([]);
    }

    private sealed class Clipboard : IClipboard
    {
        public Task<bool> SetTextAsync(string text, CancellationToken cancellationToken = default) => Task.FromResult(true);
    }

    /// <summary>Gold sells for 100 to 400 and buys for 50 down to 10; Beer is never bought from a station.</summary>
    private static readonly CommodityIndex Prices = CommodityIndex.Parse(
        "# built 2026-12-20T09:00:00Z\n# dump 2026-12-19T06:00:00Z\n" + CommodityIndex.Header + "\n"
        + "beer\t150\t160\t2\t\t\t0\n"
        + "gold\t100\t400\t3\t50\t10\t2\n"
        + "silver\t300\t350\t3\t60\t55\t2\n"
        + "tritium\t200\t900\t3\t190\t180\t2\n")!;

    private static readonly MarketSnapshot[] Opened =
    [
        new()
        {
            Station = "Jameson Memorial",
            System = "Shinrarta Dezhra",
            UpdatedAt = Now,
            Quotes = new Dictionary<string, MarketQuote>(StringComparer.OrdinalIgnoreCase)
            {
                ["gold"] = new MarketQuote("gold") { Symbol = "gold", MeanPrice = 47_000 },
            },
        },
    ];

    private sealed class World : GalaxySearchWorld
    {
        public World(CommodityIndex? index, bool opened = true)
            : base(new Systems())
        {
            Registry = CapabilityRegistry.Build(
            [
                GalaxyCapability.Create(
                    null,
                    () => "LTT 7786",
                    Settings,
                    now: () => Now,
                    searches: Board,
                    systems: new Systems(),
                    commodityIndex: new Index(index),
                    markets: () => opened ? Opened : []),
            ]);
        }

        public Task<ToolResult> AskAsync(params (string Name, string Value)[] values) =>
            AskedByVoice.AskAsync(Registry, Routing, "list_commodities", values);
    }

    private static (PanelView Panel, Window Window) Shown(World world, bool headset = false, bool openRoot = true) =>
        SearchPanelHosting.Show(world.Surface, openRoot ? CommoditiesPage.RootKey : null, headset, world.Routing, new Clipboard());

    private static CommoditiesPage Page(Control root) => root.GetVisualDescendants().OfType<CommoditiesPage>().Single();

    /// <summary>Runs the dispatcher until <paramref name="done"/>; by default until every Commodities page under <paramref name="root"/> shows its answer.</summary>
    private static void Settled(Control root, Func<bool>? done = null)
    {
        done ??= () => root.GetVisualDescendants().OfType<CommoditiesPage>().All(page => page.View == GalaxySearchView.Answer);

        var stop = DateTime.UtcNow.AddSeconds(5);
        Dispatcher.UIThread.RunJobs();

        while (!done() && DateTime.UtcNow < stop)
        {
            Thread.Sleep(5);
            Dispatcher.UIThread.RunJobs();
        }

        Dispatcher.UIThread.RunJobs();
        Assert.True(done(), "The page did not settle within five seconds.");
    }

    private static async Task AskedAsync(World world, Control root, params (string Name, string Value)[] values)
    {
        var before = world.Board.Last(GalaxySearchKind.Commodities);
        await world.AskAsync(values);
        Settled(root, () => !ReferenceEquals(world.Board.Last(GalaxySearchKind.Commodities), before));
        Dispatcher.UIThread.RunJobs();
    }

    private static void Click(Button button, Func<bool>? done = null)
    {
        button.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));

        if (done is not null)
        {
            Settled(TopLevel.GetTopLevel(button)!, done);
        }

        Dispatcher.UIThread.RunJobs();
    }

    private static List<Button> RowButtons(Control root) =>
        [.. root.GetVisualDescendants().OfType<Button>().Where(button => button.Name == CommoditiesPage.RowName)];

    private static List<Control> Headings(Control root) =>
        [.. root.GetVisualDescendants().OfType<Control>().Where(control => control.Classes.Contains(CommoditiesPage.HeadingClass))];

    private static Button Option(Control root, string label) =>
        root.GetVisualDescendants().OfType<Button>()
            .Single(button => button.Classes.Contains(InlinePicker.OptionClass) && Avalonia.Automation.AutomationProperties.GetName(button) == label);

    private static IEnumerable<string?> TextOf(Control row) => row.GetVisualDescendants().OfType<TextBlock>().Select(block => block.Text);

    [AvaloniaFact]
    public void SearchOffersCommoditiesJustBeforeRareGoods()
    {
        var (panel, window) = Shown(new World(Prices));

        var roots = panel.Nav.Roots(PanelTab.Search).Select(root => root.Key).ToList();

        Assert.Equal(roots.IndexOf(RareGoodsPage.RootKey) - 1, roots.IndexOf(CommoditiesPage.RootKey));

        window.Close();
    }

    [AvaloniaFact]
    public void ThePageFillsWhenItOpensWithEveryCommodityUnderItsCategory()
    {
        var (panel, window) = Shown(new World(Prices));
        Settled(panel);

        var page = Page(panel);

        Assert.Equal(GalaxySearchView.Answer, page.View);
        Assert.Equal(CommodityListing.Count(null), page.Rows.Count);
        Assert.True(page.Headings);
        Assert.Equal(CommodityListing.Categories.Count, Headings(panel).Count);
        Assert.Contains("Prices as of 19 December 2026.", VisibleText(panel));
        Assert.Contains(CommoditiesPage.AveragesSentence, VisibleText(panel));

        window.Close();
    }

    [AvaloniaFact]
    public void ACategoryFilterShowsOnlyThatCategoryWithNoHeadings()
    {
        var (panel, window) = Shown(new World(Prices));
        Settled(panel);

        Click(Named(panel, InlinePicker.ButtonName));
        Click(Option(panel, "Metals"), () => Page(panel).Category == "Metals");

        var page = Page(panel);

        Assert.Equal("Metals", page.Category);
        Assert.Equal(CommodityListing.Count("Metals"), page.Rows.Count);
        Assert.All(page.Rows, row => Assert.Equal("Metals", row.Category));
        Assert.Empty(Headings(panel));
        Assert.Contains($"{page.Rows.Count} commodities", VisibleText(panel));

        window.Close();
    }

    [AvaloniaFact]
    public void TheCategoryFilterIsNotKeptWhenThePageOpensAgain()
    {
        var (panel, window) = Shown(new World(Prices));
        Settled(panel);

        Click(Named(panel, InlinePicker.ButtonName));
        Click(Option(panel, "Metals"), () => Page(panel).Category == "Metals");

        panel.Nav.SelectRoot(RareGoodsPage.RootKey);
        Dispatcher.UIThread.RunJobs();
        panel.Nav.SelectRoot(CommoditiesPage.RootKey);
        Settled(panel);

        Assert.Null(Page(panel).Category);
        Assert.Equal(CommodityListing.Count(null), Page(panel).Rows.Count);

        window.Close();
    }

    [AvaloniaFact]
    public async Task SortedByAPriceItIsOneRankedListWithAMissingPriceLastAndEachRowNamesItsCategory()
    {
        var world = new World(Prices);
        var (panel, window) = Shown(world);
        Settled(panel);

        await AskedAsync(world, panel, ("order_by", "highest_sell"));

        var page = Page(panel);
        var known = page.Rows.TakeWhile(row => row.HighestSell is not null).ToList();

        Assert.False(page.Headings);
        Assert.Empty(Headings(panel));
        Assert.Equal(["tritium", "gold", "silver", "beer"], known.Select(row => row.Commodity.Symbol));
        Assert.All(page.Rows.Skip(known.Count), row => Assert.Null(row.HighestSell));
        Assert.Contains("METALS", VisibleText(panel));

        window.Close();
    }

    [AvaloniaFact]
    public void APriceNobodyReportedIsADashAndSoIsAProfitMissingEitherPrice()
    {
        var (panel, window) = Shown(new World(Prices));
        Settled(panel);

        var beer = TextOf(RowButtons(panel).Single(row => (string?)row.Tag == "beer")).ToList();

        Assert.Contains("150", beer);
        Assert.Equal(5, beer.Count(text => text == "—"));

        window.Close();
    }

    [AvaloniaFact]
    public void WithNoIndexTheNoticeSaysSoAndOnlyTheGalacticAveragesShow()
    {
        var (panel, window) = Shown(new World(null));
        Settled(panel);

        Assert.Equal(GalaxySearchView.Answer, Page(panel).View);
        Assert.Contains("PRICES NOT KNOWN", VisibleText(panel));
        Assert.Contains(CommoditiesPage.NoPricesText, VisibleText(panel));
        Assert.DoesNotContain(VisibleText(panel), text => text.StartsWith("Prices as of", StringComparison.Ordinal));
        Assert.Contains("47,000", TextOf(RowButtons(panel).Single(row => (string?)row.Tag == "gold")));

        window.Close();
    }

    [AvaloniaFact]
    public void WithNoGalacticAveragesTheSentenceSaysToOpenAMarketAndTheDateStays()
    {
        var (panel, window) = Shown(new World(Prices, opened: false));
        Settled(panel);

        Assert.Contains(CommoditiesPage.NoAveragesSentence, VisibleText(panel));
        Assert.DoesNotContain(CommoditiesPage.AveragesSentence, VisibleText(panel));
        Assert.Contains("Prices as of 19 December 2026.", VisibleText(panel));

        window.Close();
    }

    [AvaloniaFact]
    public async Task ChoosingACommodityOpensTheMarketForIt()
    {
        var world = new World(Prices);
        var opened = new List<string>();
        var page = new CommoditiesPage(world.Surface.Searches!, opened.Add, headset: false);
        var window = new Window { Content = page, Width = 1280, Height = 960 };
        window.Show();
        await AskedAsync(world, window, ("category", "Metals"));

        Click(RowButtons(window).Single(row => (string?)row.Tag == "gold"));

        Assert.Equal(["Gold"], opened);

        window.Close();
    }

    [AvaloniaFact]
    public async Task ASpokenListOpensThePageOnEverySurfaceInTheSameCategoryAndOrder()
    {
        var world = new World(Prices);
        var (open, openHost) = Shown(world);
        var (elsewhere, elsewhereHost) = Shown(world, openRoot: false);
        var (headset, headsetHost) = Shown(world, headset: true, openRoot: false);
        Settled(open);

        await AskedAsync(world, open, ("category", "Metals"), ("order_by", "average_sell"), ("limit", "2"));

        Assert.All([open, elsewhere, headset], panel =>
        {
            Assert.Equal(PanelTab.Search, panel.Tab);
            Assert.Equal(CommoditiesPage.RootKey, panel.Nav.RootKeyOf(PanelTab.Search));

            var page = Page(panel);

            Assert.Equal("Metals", page.Category);
            Assert.Equal(
                CommodityListing.List(Prices, Opened, "Metals", "average_sell", descending: true).Select(row => row.Name),
                page.Rows.Select(row => row.Name));
        });

        openHost.Close();
        elsewhereHost.Close();
        headsetHost.Close();
    }

    [AvaloniaFact]
    public async Task AskedAboutOneCommodityThePageOpensOnItsCategory()
    {
        var world = new World(Prices);
        var (panel, window) = Shown(world, openRoot: false);

        await AskedAsync(world, panel, ("commodity", "gold"));

        var page = Page(panel);

        Assert.Equal(CommoditiesPage.RootKey, panel.Nav.RootKeyOf(PanelTab.Search));
        Assert.Equal("Metals", page.Category);
        Assert.Contains(page.Rows, row => row.Commodity.Symbol == "gold");

        window.Close();
    }

    [AvaloniaFact]
    public void OnTheBigPanelTwentyFiveRowsShowAtATime()
    {
        var (panel, window) = Shown(new World(Prices), headset: true);
        Settled(panel);

        Assert.Equal(CommoditiesPage.RowsPerPage, RowButtons(panel).Count);

        Click(Named(panel, CommoditiesPage.NextName));

        Assert.Equal(CommoditiesPage.RowsPerPage, RowButtons(panel).Count);
        Assert.Contains($"26–50 of {CommodityListing.Count(null)}", VisibleText(panel));

        window.Close();
    }

    /// <summary>The widest real figures: the highest sell price published, and a loss of a million.</summary>
    private static readonly CommodityIndex WidePrices = CommodityIndex.Parse(
        "# dump 2026-12-19T06:00:00Z\n" + CommodityIndex.Header + "\n"
        + "musgravite\t900000\t1021258\t3\t1000000\t900000\t2\n"
        + "gold\t100\t400\t3\t50\t10\t2\n")!;

    [AvaloniaTheory]
    [InlineData(820, 900, false)]
    [InlineData(1024, 640, true)]
    public async Task TheWidestRealFiguresAreCapturedInANarrowWindowAndOnTheBigPanel(int width, int height, bool headset)
    {
        var world = new World(WidePrices);
        var (panel, window) = Shown(world, headset);
        window.Width = width;
        window.Height = height;
        Settled(panel);
        await AskedAsync(world, panel, ("order_by", "average_profit"));

        using var frame = window.CaptureRenderedFrame()!;
        frame.SaveCapture(headset ? "commodities-big-panel" : "commodities-narrow");

        Click(Named(panel, InlinePicker.ButtonName));

        using var open = window.CaptureRenderedFrame()!;
        open.SaveCapture(headset ? "commodities-big-panel-filter" : "commodities-narrow-filter");

        window.Close();
    }

    [AvaloniaFact]
    public async Task ThePageIsCaptured()
    {
        var world = new World(Prices);
        var (panel, window) = Shown(world);
        Settled(panel);
        await AskedAsync(world, panel, ("order_by", "highest_profit"));

        using var frame = window.CaptureRenderedFrame()!;
        frame.SaveCapture("commodities");

        window.Close();
    }
}
