using D47.Core.Capabilities.Builtin;
using D47.Core.Knowledge;
using Xunit;

namespace D47.Core.Tests.Knowledge;

public sealed class AShipSearchLeavesOutStationsThatEdsmShowsOutOfStockTests
{
    private static readonly DateTimeOffset Seen = new(2026, 12, 2, 14, 54, 52, TimeSpan.Zero);

    private static StationSummary Station(string name, long? marketId, double distance) =>
        new() { Name = name, SystemName = "Sys " + name, MarketId = marketId, Distance = distance, ShipyardLastSeen = Seen };

    private sealed class Inner(IReadOnlyList<StationSummary> stations) : StubGalaxyService, IGalaxyService
    {
        public List<StationQuery> Asked { get; } = [];

        public override Task<StationSearchResult> FindStationsAsync(StationQuery query, CancellationToken cancellationToken)
        {
            Asked.Add(query);

            return Task.FromResult(new StationSearchResult("Sol", stations.Count, stations));
        }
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

    private sealed class Hanging(Task<ShipyardStock?> task) : IShipyardStock
    {
        public Task<ShipyardStock?> ReadAsync(long marketId, string systemName, CancellationToken cancellationToken) =>
            task.WaitAsync(cancellationToken);
    }

    private sealed class SlowAfterFive(ManualTime time) : IShipyardStock
    {
        private readonly TaskCompletionSource<ShipyardStock?> _never = new();

        public int Read { get; private set; }

        public Task<ShipyardStock?> ReadAsync(long marketId, string systemName, CancellationToken cancellationToken)
        {
            if (++Read <= 5)
            {
                return Task.FromResult<ShipyardStock?>(Lists("Python"));
            }

            if (Read == 10)
            {
                time.Advance(TimeSpan.FromSeconds(8));
            }

            return _never.Task.WaitAsync(cancellationToken);
        }
    }

    private static ShipyardStock Lists(params string[] ships) => new(Seen, Seen, ships);

    private static IReadOnlyList<StationSummary> Rows(int count) =>
        [.. Enumerable.Range(1, count).Select(i => Station("S" + i, 100 + i, i))];

    private static StationQuery ShipQuery(int size = 10) => StationQuery.Near("Sol", 100, size) with { Ship = "Krait MkII" };

    [Fact]
    public async Task AStationWhoseNewerReportLacksTheHullIsLeftOutAndSaid()
    {
        var rows = new List<StationSummary> { Station("Bounds Hub", 101, 1) };
        rows.AddRange(Rows(7).Skip(1));
        var stock = new Stock(id => id == 101 ? Lists("Python") : Lists("Krait MkII"));
        var check = new ShipStockCheck(new Inner(rows), stock);

        var result = await check.FindStationsAsync(ShipQuery(), TestContext.Current.CancellationToken);

        Assert.Equal("S2", result.Stations[0].Name);
        Assert.Equal(6, result.Stations.Count);
        Assert.Equal(1, result.StockLeftOut);
        Assert.True(result.Uncounted);
        Assert.Equal(6, result.Total);
        Assert.Equal(
            " Left out 1 station whose last shipyard report on EDSM has the Krait MkII out of stock.",
            GalaxyCapability.StockLeftOutSaid(result.StockLeftOut, "Krait MkII"));
    }

    [Fact]
    public async Task EachStationLeftOutHasTheNextOneRead()
    {
        var stock = new Stock(id => id <= 105 ? Lists("Python") : Lists("Krait MkII"));
        var check = new ShipStockCheck(new Inner(Rows(20)), stock);

        var result = await check.FindStationsAsync(ShipQuery(), TestContext.Current.CancellationToken);

        Assert.Equal("S6", result.Stations[0].Name);
        Assert.Equal(10, stock.Read.Count);
        Assert.Equal(5, result.StockLeftOut);
    }

    [Fact]
    public async Task NoMoreThanFifteenStocksAreReadAndTheRowsAfterThemAreKept()
    {
        var stock = new Stock(_ => Lists("Python"));
        var check = new ShipStockCheck(new Inner(Rows(20)), stock);

        var result = await check.FindStationsAsync(ShipQuery(), TestContext.Current.CancellationToken);

        Assert.Equal(15, stock.Read.Count);
        Assert.Equal(15, result.StockLeftOut);
        Assert.Equal(["S16", "S17", "S18", "S19", "S20"], result.Stations.Select(station => station.Name));
    }

    [Fact]
    public async Task WhenTheFirstRoundLeavesNothingOutOnlyFiveStocksAreRead()
    {
        var stock = new Stock(_ => Lists("Krait MkII"));
        var check = new ShipStockCheck(new Inner(Rows(9)), stock);

        var result = await check.FindStationsAsync(ShipQuery(), TestContext.Current.CancellationToken);

        Assert.Equal(5, stock.Read.Count);
        Assert.Equal(9, result.Stations.Count);
        Assert.False(result.Uncounted);
    }

    [Fact]
    public async Task TwoLeftOutByTheFirstRoundAreSevenReadsInAll()
    {
        var stock = new Stock(id => id <= 102 ? Lists("Python") : Lists("Krait MkII"));
        var check = new ShipStockCheck(new Inner(Rows(20)), stock);

        var result = await check.FindStationsAsync(ShipQuery(), TestContext.Current.CancellationToken);

        Assert.Equal(7, stock.Read.Count);
        Assert.Equal(2, result.StockLeftOut);
    }

    [Fact]
    public async Task ASearchForOneStationAsksForEnoughRowsToReplaceFifteen()
    {
        var inner = new Inner(Rows(20));
        var check = new ShipStockCheck(inner, new Stock(_ => Lists("Krait MkII")));

        await check.FindStationsAsync(ShipQuery(1), TestContext.Current.CancellationToken);

        Assert.Equal(16, inner.Asked.Single().Size);
    }

    [Fact]
    public async Task StationsNotReadOnceEdsmStopsAnsweringAreKeptAsListed()
    {
        var answered = 0;
        var stock = new Stock(_ => Interlocked.Increment(ref answered) <= 7 ? Lists("Python") : null);
        var check = new ShipStockCheck(new Inner(Rows(20)), stock);

        var result = await check.FindStationsAsync(ShipQuery(), TestContext.Current.CancellationToken);

        Assert.Equal(12, stock.Read.Count);
        Assert.Equal(7, result.StockLeftOut);
        Assert.Equal("S8", result.Stations[0].Name);
        Assert.Equal(10, result.Stations.Count);
    }

    [Fact]
    public async Task ARoundCutOffByTheBudgetKeepsItsRowsAndEndsTheCheck()
    {
        var time = new ManualTime();
        var stock = new SlowAfterFive(time);
        var check = new ShipStockCheck(new Inner(Rows(20)), stock, time: time);

        var result = await check.FindStationsAsync(ShipQuery(), TestContext.Current.CancellationToken);

        Assert.Equal(10, stock.Read);
        Assert.Equal(5, result.StockLeftOut);
        Assert.Equal("S6", result.Stations[0].Name);
    }

    [Fact]
    public async Task AStationWithoutAMarketIdIsKeptAndNotRead()
    {
        var rows = new List<StationSummary> { Station("A", null, 1), Station("B", 102, 2) };
        var stock = new Stock(_ => Lists("Python"));
        var check = new ShipStockCheck(new Inner(rows), stock);

        var result = await check.FindStationsAsync(ShipQuery(), TestContext.Current.CancellationToken);

        Assert.Equal([102L], stock.Read);
        Assert.Equal(["A"], result.Stations.Select(station => station.Name));
    }

    [Fact]
    public async Task WhenNoStockCanBeReadTheResultIsTheInnerServices()
    {
        var rows = Rows(4);
        var check = new ShipStockCheck(new Inner(rows), new Stock(_ => null));

        var result = await check.FindStationsAsync(ShipQuery(), TestContext.Current.CancellationToken);

        Assert.Equal(rows, result.Stations);
        Assert.Equal(4, result.Total);
        Assert.Equal(0, result.StockLeftOut);
        Assert.False(result.Uncounted);
        Assert.False(result.More);
    }

    [Fact]
    public async Task ASearchWithoutAShipReadsNoStock()
    {
        var stock = new Stock(_ => Lists("Python"));
        var inner = new Inner(Rows(4));
        var check = new ShipStockCheck(inner, stock);
        var query = StationQuery.Near("Sol", 100, 10);

        var result = await check.FindStationsAsync(query, TestContext.Current.CancellationToken);

        Assert.Empty(stock.Read);
        Assert.Equal(query, inner.Asked.Single());
        Assert.Equal(4, result.Stations.Count);
    }

    [Fact]
    public async Task AReadThatOutlastsTheBudgetLeavesTheRowsAsListed()
    {
        var never = new TaskCompletionSource<ShipyardStock?>();
        var check = new ShipStockCheck(new Inner(Rows(3)), new Hanging(never.Task), budget: TimeSpan.FromMilliseconds(50));

        var result = await check.FindStationsAsync(ShipQuery(), TestContext.Current.CancellationToken);

        Assert.Equal(3, result.Stations.Count);
        Assert.Equal(0, result.StockLeftOut);
    }
}
