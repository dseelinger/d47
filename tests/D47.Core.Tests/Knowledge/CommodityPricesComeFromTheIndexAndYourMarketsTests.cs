using System.Globalization;
using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Knowledge;
using Xunit;

namespace D47.Core.Tests.Knowledge;

/// <summary><c>list_commodities</c> answers from the commodity index and the remembered markets (#2970).</summary>
public class CommodityPricesComeFromTheIndexAndYourMarketsTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);

    private sealed class FakeIndex(CommodityIndex? index) : ICommodityIndexSource
    {
        public Task<CommodityIndex?> GetAsync(CancellationToken cancellationToken) => Task.FromResult(index);
    }

    /// <summary>
    /// Gold 100/400 sell and 50/10 buy, Silver 300/350 and 60/55, Tritium 200/900 and 190/180; Beer is never sold by
    /// a station.
    /// </summary>
    private static readonly CommodityIndex Index = CommodityIndex.Parse(
        "# built 2026-12-20T09:00:00Z\n# dump 2026-12-20T06:00:00Z\n" + CommodityIndex.Header + "\n"
        + "beer\t150\t160\t2\t\t\t0\n"
        + "gold\t100\t400\t3\t50\t10\t2\n"
        + "silver\t300\t350\t3\t60\t55\t2\n"
        + "tritium\t200\t900\t3\t190\t180\t2\n")!;

    private static MarketSnapshot Market(string station, int day, params (string Symbol, int? Mean)[] quotes) => new()
    {
        Station = station,
        System = "Sol",
        UpdatedAt = new DateTimeOffset(2026, 12, day, 0, 0, 0, TimeSpan.Zero),
        Quotes = quotes.ToDictionary(
            quote => quote.Symbol,
            quote => new MarketQuote(quote.Symbol) { Symbol = quote.Symbol, MeanPrice = quote.Mean },
            StringComparer.OrdinalIgnoreCase),
    };

    private static readonly MarketSnapshot[] Markets =
    [
        Market("Newest", 19, ("gold", 47_000), ("silver", null)),
        Market("Older", 12, ("gold", 1), ("silver", 37_000), ("tritium", 51_000)),
    ];

    private static Task<ToolResult> AskAsync(
        CommodityIndex? index,
        IReadOnlyList<MarketSnapshot> markets,
        Dictionary<string, string> arguments) =>
        CapabilityRegistry.Build(
        [
            GalaxyCapability.Create(
                null,
                () => null,
                TestSurface.For(new MemoryInstall()).Settings,
                now: () => Now,
                commodityIndex: new FakeIndex(index),
                markets: () => markets),
        ]).InvokeAsync("list_commodities", new ToolArguments(arguments), TestContext.Current.CancellationToken);

    private static string[] Symbols(IEnumerable<CommodityListingRow> rows) => [.. rows.Select(row => row.Commodity.Symbol)];

    [Theory]
    [InlineData("galactic_average", "silver,gold,tritium")]
    [InlineData("average_sell", "gold,beer,tritium,silver")]
    [InlineData("average_buy", "gold,silver,tritium")]
    [InlineData("average_profit", "tritium,gold,silver")]
    [InlineData("highest_sell", "beer,silver,gold,tritium")]
    [InlineData("lowest_buy", "gold,silver,tritium")]
    [InlineData("highest_profit", "silver,gold,tritium")]
    public void APriceOrderRunsBothWaysAndTheUnknownStayLast(string orderBy, string ascending)
    {
        var expected = ascending.Split(',');

        var up = CommodityListing.List(Index, Markets, null, orderBy, descending: false);
        var down = CommodityListing.List(Index, Markets, null, orderBy, descending: true);

        Assert.Equal(expected, Symbols(up.Take(expected.Length)));
        Assert.Equal(expected.Reverse(), Symbols(down.Take(expected.Length)));
        Assert.Equal(Symbols(up.Skip(expected.Length)), Symbols(down.Skip(expected.Length)));
        Assert.Equal(up.Count, down.Count);
    }

    [Fact]
    public void NameAndCategoryRunBothWaysWithNamesInOrderInsideACategory()
    {
        var rows = CommodityListing.List(Index, Markets, null, "category", descending: false);
        var reversed = CommodityListing.List(Index, Markets, null, "category", descending: true);
        var names = CommodityListing.List(Index, Markets, null, "name", descending: false);
        var namesDown = CommodityListing.List(Index, Markets, null, "name", descending: true);

        Assert.Equal("Chemicals", rows[0].Category);
        Assert.Equal(
            rows.OrderBy(row => row.Category, StringComparer.Ordinal).ThenBy(row => row.Name, StringComparer.OrdinalIgnoreCase),
            rows);
        Assert.Equal("Weapons", reversed[0].Category);
        Assert.Equal(
            rows.Where(row => row.Category == "Metals"),
            reversed.Where(row => row.Category == "Metals"));
        Assert.Equal(names.OrderBy(row => row.Name, StringComparer.OrdinalIgnoreCase), names);
        Assert.Equal(names.Select(row => row.Name).Reverse(), namesDown.Select(row => row.Name));
    }

    [Fact]
    public void EveryCargoCommodityIsListedExceptLimpets()
    {
        var expected = MaterialCatalogue.All
            .Where(entry => entry.Ledger == MaterialLedger.Cargo && entry.Symbol != "drones")
            .Select(entry => entry.Symbol)
            .Order(StringComparer.Ordinal);

        Assert.Equal(
            expected,
            Symbols(CommodityListing.List(null, [], null, "name", descending: false)).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void TheGalacticAverageIsTheNewestMarketsThatHasOne()
    {
        // Out of order, so that the newest is found by its time.
        var rows = CommodityListing.List(null, [Markets[1], Markets[0]], null, "name", descending: false);

        Assert.Equal(47_000, rows.Single(row => row.Commodity.Symbol == "gold").GalacticAverage);
        Assert.Equal(37_000, rows.Single(row => row.Commodity.Symbol == "silver").GalacticAverage);
        Assert.Null(rows.Single(row => row.Commodity.Symbol == "beer").GalacticAverage);
    }

    [Fact]
    public void ACommodityNoStationSellsHasNoBuyPriceAndNoProfit()
    {
        var beer = CommodityListing.List(Index, Markets, null, "name", descending: false)
            .Single(row => row.Commodity.Symbol == "beer");

        Assert.Equal(150, beer.AverageSell);
        Assert.Equal(160, beer.HighestSell);
        Assert.Null(beer.AverageBuy);
        Assert.Null(beer.LowestBuy);
        Assert.Null(beer.AverageProfit);
        Assert.Null(beer.HighestProfit);
    }

    [Fact]
    public async Task OneCommodityAnswersWithAllItsFigures()
    {
        var result = await AskAsync(Index, Markets, new() { ["commodity"] = "tritium" });

        Assert.False(result.IsError, result.Content);
        Assert.Equal(
            "Tritium (Chemicals), galactic average 51,000, average sell price 200, average buy price 190, average profit 10, "
            + "highest sell price 900, lowest buy price 180, highest profit 720, in credits per tonne. "
            + "The prices other than the galactic average were collected 6 hours ago.",
            result.Content);
    }

    [Fact]
    public async Task OneCommodityNamesTheFiguresNobodyReported()
    {
        var result = await AskAsync(Index, Markets, new() { ["commodity"] = "Beer" });

        Assert.Contains("average sell price 150", result.Content, StringComparison.Ordinal);
        Assert.Contains(
            "Not known: galactic average, average buy price, average profit, lowest buy price, highest profit.",
            result.Content,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task AMaterialsNameSharedWithACommodityMeansTheCommodity()
    {
        var result = await AskAsync(Index, Markets, new() { ["commodity"] = "Wreckage Components" });

        Assert.False(result.IsError, result.Content);
        Assert.StartsWith("Wreckage Components (Salvage)", result.Content, StringComparison.Ordinal);
    }

    [Fact]
    public async Task EveryRareNamedIsPointedAtTheRareGoodsList()
    {
        var result = await AskAsync(Index, Markets, new() { ["commodity"] = "lavian brandy" });

        Assert.False(result.IsError, result.Content);
        Assert.Contains("Lavian Brandy is a rare good", result.Content, StringComparison.Ordinal);
        Assert.Contains("list_rares", result.Content, StringComparison.Ordinal);

        Assert.All(RareCatalogue.All, rare => Assert.Equal(rare.Symbol, CommodityListing.Find(rare.Name)?.Symbol));
        Assert.All(
            CommodityListing.List(null, [], null, "name", descending: false),
            row => Assert.Equal(row.Commodity, CommodityListing.Find(row.Name)));
    }

    [Fact]
    public async Task ANameThatIsNoCommodityIsRefusedWithTheNearest()
    {
        var result = await AskAsync(Index, Markets, new() { ["commodity"] = "tritum" });

        Assert.True(result.IsError);
        Assert.Contains("Did you mean Tritium", result.Content, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ACategoryIsListedAloneAndThreeOfItAreNamed()
    {
        var metals = CommodityListing.List(Index, Markets, "Metals", "average_sell", descending: true);

        var result = await AskAsync(
            Index, Markets, new() { ["category"] = "metals", ["order_by"] = "average_sell", ["limit"] = "10" });

        Assert.All(metals, row => Assert.Equal("Metals", row.Category));
        Assert.Equal(["silver", "gold"], Symbols(metals.Take(2)));
        Assert.StartsWith(
            $"Commodities 1 to 10 of {metals.Count} in Metals, by average sell, in credits per tonne: Silver (Metals)",
            result.Content,
            StringComparison.Ordinal);
        Assert.Contains(metals[2].Name, result.Content, StringComparison.Ordinal);
        Assert.DoesNotContain(metals[3].Name, result.Content, StringComparison.Ordinal);
        Assert.Contains("7 more on this page.", result.Content, StringComparison.Ordinal);
    }

    [Fact]
    public async Task PagesStepThroughTheDefaultOrderToTheEnd()
    {
        var all = CommodityListing.List(Index, Markets, null, "category", descending: false);
        var last = (all.Count + 99) / 100;

        for (var page = 1; page <= last; page++)
        {
            var result = await AskAsync(
                Index,
                Markets,
                new() { ["limit"] = "100", ["page"] = page.ToString(CultureInfo.InvariantCulture) });

            Assert.Contains($": {all[(page - 1) * 100].Name} (", result.Content, StringComparison.Ordinal);
            Assert.Equal(page == last, result.Content.Contains("That is the last of them.", StringComparison.Ordinal));
        }

        var past = await AskAsync(Index, Markets, new() { ["page"] = "50" });

        Assert.Contains("Nothing more matched that search.", past.Content, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WithNoIndexTheGalacticAveragesAreStillGiven()
    {
        var list = await AskAsync(null, Markets, new() { ["order_by"] = "galactic_average" });
        var one = await AskAsync(null, Markets, new() { ["commodity"] = "gold" });

        Assert.False(list.IsError, list.Content);
        Assert.Contains("Tritium (Chemicals), galactic average 51,000; Gold", list.Content, StringComparison.Ordinal);
        Assert.Contains("prices other than the galactic average are not known", list.Content, StringComparison.Ordinal);
        Assert.Equal(
            "Gold (Metals), galactic average 47,000, in credits per tonne. The commodity index could not be fetched, "
            + "so the prices other than the galactic average are not known.",
            one.Content);
    }

    [Fact]
    public async Task WithNoMarketOpenedTheAnswerSaysHowToGetTheGalacticAverage()
    {
        var result = await AskAsync(Index, [], []);

        Assert.Contains("until a commodity market that lists them is opened", result.Content, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnUnknownOrderDirectionOrCategoryIsRefused()
    {
        Assert.True((await AskAsync(Index, Markets, new() { ["order_by"] = "distance" })).IsError);
        Assert.True((await AskAsync(Index, Markets, new() { ["order"] = "up" })).IsError);
        Assert.True((await AskAsync(Index, Markets, new() { ["category"] = "Starships" })).IsError);
    }

    [Fact]
    public void TheIndexFilesBlankPricesAreUnknownAndOtherTextIsRefused()
    {
        Assert.Equal(new DateTimeOffset(2026, 12, 20, 6, 0, 0, TimeSpan.Zero), Index.PricesAt);
        Assert.Equal(4, Index.Rows.Count);
        Assert.Equal(new CommodityIndexRow("beer", 150, 160, null, null), Index.Find("beer"));
        Assert.Null(CommodityIndex.Parse("<html>Not found</html>"));
        Assert.Null(CommodityIndex.Parse(string.Empty));
    }
}
