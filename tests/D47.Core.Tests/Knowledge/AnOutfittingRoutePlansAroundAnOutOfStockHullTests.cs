using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Knowledge;
using D47.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Knowledge;

public sealed class AnOutfittingRoutePlansAroundAnOutOfStockHullTests
{
    private static readonly DateTimeOffset Seen = new(2026, 12, 2, 14, 54, 52, TimeSpan.Zero);

    private static OutfittingItem Item(string text)
    {
        Assert.True(OutfittingItem.TryParse(text, out var item, out var failure), failure);

        return item;
    }

    private static OutfitterStation Station(string name, long market, double distance, params string[] sells) =>
        new(
            new StationSummary { Name = name, SystemName = $"{name} system", MarketId = market, Distance = distance, ShipyardLastSeen = Seen },
            [.. sells.Select(Item)]);

    private sealed class Galaxy(IShipyardStock? stock, params OutfitterStation[] stations) : StubGalaxyService, IGalaxyService
    {
        public IShipyardStock? ShipyardStock => stock;

        public Task<IReadOnlyList<OutfitterStation>> FindOutfittersAsync(
            IReadOnlyList<OutfittingItem> items,
            string referenceSystem,
            double maxDistance,
            PadSize? minPad,
            int? maxReportAgeHours,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<OutfitterStation>>(stations);
    }

    private sealed class Stock(Func<long, ShipyardStock?> answer) : IShipyardStock
    {
        public List<long> Read { get; } = [];

        public Task<ShipyardStock?> ReadAsync(long marketId, string systemName, CancellationToken cancellationToken)
        {
            lock (Read)
            {
                Read.Add(marketId);
            }

            return Task.FromResult(answer(marketId));
        }
    }

    private static ShipyardStock Lists(params string[] ships) => new(Seen, Seen, ships);

    private static async Task<(ToolResult Result, RoutePlanBook Plans)> PlotWithPlans(IGalaxyService galaxy, string items)
    {
        var install = new MemoryInstall();
        var settings = TestSurface.For(install).Settings;
        var plans = new RoutePlanBook(
            Path.Combine(install.Root, "route-plans.json"), new MemoryFileSystem(), NullLogger<RoutePlanBook>.Instance);

        var result = await CapabilityRegistry.Build([RouteCapability.Create(null, null, () => null, settings, plans, galaxy: galaxy)])
            .InvokeAsync(
                "plot_outfitting_route",
                new ToolArguments(new Dictionary<string, string>(StringComparer.Ordinal) { ["items"] = items, ["near"] = "Sol" }),
                TestContext.Current.CancellationToken);

        return (result, plans);
    }

    private static async Task<ToolResult> Plot(IGalaxyService galaxy, string items) => (await PlotWithPlans(galaxy, items)).Result;

    private static readonly OutfitterStation[] Credited =
    [
        Station("Bounds Hub", 101, 1, "Krait Mk II", "6A Fuel Scoop"),
        Station("Other Port", 102, 9, "Krait Mk II"),
    ];

    [Fact]
    public async Task TheHullIsBoughtElsewhereAndTheStationLeftOutIsNamed()
    {
        var stock = new Stock(id => id == 101 ? Lists("Python") : Lists("Krait MkII"));

        var (result, plans) = await PlotWithPlans(new Galaxy(stock, Credited), "Krait Mk II, 6A Fuel Scoop");

        Assert.False(result.IsError, result.Content);
        Assert.Equal(
            ["Bounds Hub", "Other Port"],
            plans.Last(RoutePlanKind.Outfitting)?.Outfitting?.Stops.Select(stop => stop.Station));
        Assert.Equal(["Krait MkII"], plans.Last(RoutePlanKind.Outfitting)?.Outfitting?.Stops[1].Items);
        Assert.Contains(
            "Bounds Hub was left out for the Krait MkII: its last shipyard report on EDSM has it out of stock.",
            result.Content,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task WithNoStockReaderThePlanIsTheSameAsBefore()
    {
        var result = await Plot(new Galaxy(null, Credited), "Krait Mk II, 6A Fuel Scoop");

        Assert.False(result.IsError, result.Content);
        Assert.Contains("1 stop", result.Content, StringComparison.Ordinal);
        Assert.Contains("Bounds Hub", result.Content, StringComparison.Ordinal);
        Assert.DoesNotContain("left out", result.Content, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AStockReaderThatCannotReadLeavesThePlanAlone()
    {
        var result = await Plot(new Galaxy(new Stock(_ => null), Credited), "Krait Mk II, 6A Fuel Scoop");

        Assert.Contains("1 stop", result.Content, StringComparison.Ordinal);
        Assert.DoesNotContain("left out", result.Content, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AListWithNoHullReadsNoStock()
    {
        var stock = new Stock(_ => Lists("Python"));

        var result = await Plot(new Galaxy(stock, Credited), "6A Fuel Scoop");

        Assert.False(result.IsError, result.Content);
        Assert.Empty(stock.Read);
    }

    [Fact]
    public async Task NoMoreThanFiveStationsAreReadAcrossRounds()
    {
        string[] hulls = ["Krait Mk II", "Python", "Cobra Mk III"];
        var stations = hulls
            .SelectMany((hull, h) => Enumerable.Range(1, 3).Select(i => Station($"S{h}{i}", 100 + (h * 10) + i, i + (h * 0.1), hull)))
            .ToList();
        var stock = new Stock(_ => Lists("Sidewinder"));

        var check = await OutfittingStockCheck.PlanAsync(
            [.. hulls.Select(Item)],
            stations,
            "Sol",
            stock,
            TestContext.Current.CancellationToken);

        Assert.Equal(5, stock.Read.Count);
        Assert.Equal(5, check.LeftOut.Count);
    }

    [Fact]
    public async Task ThePlanIsMadeAgainNoMoreThanThreeTimes()
    {
        var stations = Enumerable.Range(1, 9).Select(i => Station("S" + i, 100 + i, i, "Krait Mk II")).ToList();
        var stock = new Stock(_ => Lists("Python"));

        var check = await OutfittingStockCheck.PlanAsync(
            [Item("Krait Mk II")],
            stations,
            "Sol",
            stock,
            TestContext.Current.CancellationToken);

        Assert.Equal(3, stock.Read.Count);
        Assert.Equal("S4", Assert.Single(check.Route.Stops).Station);
    }
}
