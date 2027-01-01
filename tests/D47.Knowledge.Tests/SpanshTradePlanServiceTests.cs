using System.Net;
using System.Text;
using D47.Core.Knowledge;
using D47.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Knowledge.Tests;

public class SpanshTradePlanServiceTests
{
    private sealed class Recorder(params (HttpStatusCode Status, string Body)[] answers) : HttpMessageHandler
    {
        private int _next;

        public List<string> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            if (request.Content is not null)
            {
                Requests.Add(await request.Content.ReadAsStringAsync(cancellationToken));
            }

            var (status, body) = answers[Math.Min(_next++, answers.Length - 1)];

            return new HttpResponseMessage(status)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json"),
            };
        }
    }

    private static readonly ArdentCommodityService Commodities =
        new(NullLogger<ArdentCommodityService>.Instance);

    private static SpanshTradePlanService Service(Recorder recorder, MarketBook? book = null) =>
        new(
            NullLogger<SpanshTradePlanService>.Instance,
            Commodities,
            book,
            new HttpClient(recorder) { BaseAddress = new Uri("https://spansh.co.uk/") },
            () => new DateTimeOffset(2026, 8, 19, 12, 0, 0, TimeSpan.Zero));

    // Two stations twenty light years apart, both carrying their whole market.
    private const string TwoMarkets =
        """
        {"count":2,"results":[
          {"name":"Abraham Lincoln","system_name":"Sol","system_x":0,"system_y":0,"system_z":0,
           "distance_to_arrival":499,"has_large_pad":true,"type":"Ocellus Starport",
           "market_updated_at":"2026-08-18T10:00:00Z",
           "market":[{"commodity":"Gold","buy_price":9400,"sell_price":9300,"supply":13148,"demand":0,
                      "is_rare":false}]},
          {"name":"Diaz Chemical Holdings","system_name":"RR Caeli","system_x":20,"system_y":0,"system_z":0,
           "distance_to_arrival":120,"has_large_pad":true,"type":"Coriolis Starport",
           "market_updated_at":"2026-08-19T09:00:00Z",
           "market":[{"commodity":"Gold","buy_price":0,"sell_price":52282,"supply":0,"demand":1200,
                      "is_rare":false}]}
        ]}
        """;

    private static TradeQuery Query(long capital = 50_000_000, int hold = 384, bool planetary = false)
    {
        Assert.True(TradeQuery.TryParse(
            "Sol", "Abraham Lincoln", capital, hold, 1, 2, 20, 1_000, false, 720, false, planetary, true,
            out var query, out _));

        return query;
    }

    [Fact]
    public async Task TheMarketsComeBackWithTheStationsAndAreRoutedOverHere()
    {
        var recorder = new Recorder((HttpStatusCode.OK, TwoMarkets));
        using var service = Service(recorder);

        var route = await service.PlanAsync(Query(), TestContext.Current.CancellationToken);

        Assert.NotNull(route);
        Assert.Equal(2, route.Stops.Count);
        Assert.Equal("Diaz Chemical Holdings", route.Stops[^1].Station);

        // 384 tonnes at 9,400 out and 52,282 back.
        Assert.Equal(384 * (52_282L - 9_400L), route.TotalProfit);

        // A short page is the last page.
        Assert.Single(recorder.Requests);
        Assert.Contains("\"reference_system\":\"Sol\"", recorder.Requests[0], StringComparison.Ordinal);
    }

    [Fact]
    public async Task PlanetaryAsksTheIndexToIncludeSurfaceStations()
    {
        var recorder = new Recorder((HttpStatusCode.OK, TwoMarkets));
        using var service = Service(recorder);

        await service.PlanAsync(Query(planetary: true), TestContext.Current.CancellationToken);

        Assert.Contains("\"Planetary Outpost\"", recorder.Requests[0], StringComparison.Ordinal);
    }

    [Fact]
    public async Task AsecondPlanAMinuteLaterDoesNotAskAgain()
    {
        // Measured 2026-08-19: a station search answers in 1.1 to 1.3 seconds whatever it returns, so the
        // bill is the number of requests.
        var recorder = new Recorder((HttpStatusCode.OK, TwoMarkets));
        using var service = Service(recorder);

        await service.PlanAsync(Query(), TestContext.Current.CancellationToken);
        await service.PlanAsync(Query(), TestContext.Current.CancellationToken);

        Assert.Single(recorder.Requests);
    }

    [Fact]
    public async Task ThePricesTheCommanderReadThemselvesWinWhenTheyAreNewer()
    {
        var book = new MarketBook(Path.Combine(@"C:\d47-test", "markets.json"), new MemoryFileSystem(), NullLogger.Instance);

        book.Remember(new MarketSnapshot
        {
            Station = "Abraham Lincoln",
            System = "Sol",
            UpdatedAt = new DateTimeOffset(2026, 8, 19, 11, 0, 0, TimeSpan.Zero),
            Source = PriceSource.Seen,
            Quotes = new Dictionary<string, MarketQuote>(StringComparer.OrdinalIgnoreCase)
            {
                ["Gold"] = new("Gold") { BuyPrice = 5_000, Supply = 13_148 },
            },
        });

        var recorder = new Recorder((HttpStatusCode.OK, TwoMarkets));
        using var service = Service(recorder, book);

        var route = await service.PlanAsync(Query(), TestContext.Current.CancellationToken);

        Assert.NotNull(route);
        Assert.True(route.Stops[0].PricesAreYours);
        Assert.Equal(5_000, Assert.Single(route.Stops[0].Buy).UnitPrice);
        Assert.Equal(1, route.MarketsSeenInPerson);

        // The report's coordinates are kept even when its prices are not: Market.json carries no position,
        // and a market that cannot be placed cannot be routed to.
        Assert.Equal(384 * (52_282L - 5_000L), route.TotalProfit);
    }

    [Fact]
    public async Task ARememberedMarketKeepsTheIndexsWordOnItsPads()
    {
        var book = new MarketBook(Path.Combine("book", "markets.json"), new MemoryFileSystem(), NullLogger.Instance);

        book.Remember(new MarketSnapshot
        {
            Station = "Abraham Lincoln",
            System = "Sol",
            HasLargePad = true,
            UpdatedAt = new DateTimeOffset(2026, 8, 19, 11, 0, 0, TimeSpan.Zero),
            Source = PriceSource.Seen,
            Quotes = new Dictionary<string, MarketQuote>(StringComparer.OrdinalIgnoreCase)
            {
                ["Gold"] = new("Gold") { BuyPrice = 5_000, Supply = 13_148 },
            },
        });

        var noLargePads = TwoMarkets.Replace("\"has_large_pad\":true", "\"has_large_pad\":false", StringComparison.Ordinal);
        using var service = Service(new Recorder((HttpStatusCode.OK, noLargePads)), book);

        var search = new SourcingSearch("Sol", null, [new SourcingNeed("Gold", null, 20)]);
        var large = await service.SourceConstructionAsync(
            search with { LargePadOnly = true }, TestContext.Current.CancellationToken);
        var any = await service.SourceConstructionAsync(search, TestContext.Current.CancellationToken);

        Assert.Empty(large.Plan.Stops);
        Assert.Single(any.Plan.Stops);
    }

    /// <summary>A book holding one market five light years from Sol, marked as the reader marks it: with a large pad.</summary>
    private static MarketBook BookWith(string station, string system, string type, MarketQuote quote, DateTimeOffset at)
    {
        var book = new MarketBook(Path.Combine("book", "markets.json"), new MemoryFileSystem(), NullLogger.Instance);

        book.Remember(new MarketSnapshot
        {
            Station = station,
            System = system,
            X = 5,
            Type = type,
            HasLargePad = true,
            UpdatedAt = at,
            Source = PriceSource.Seen,
            Quotes = new Dictionary<string, MarketQuote>(StringComparer.OrdinalIgnoreCase) { [quote.Commodity] = quote },
        });

        return book;
    }

    private static readonly DateTimeOffset AnHourAgo = new(2026, 8, 19, 11, 0, 0, TimeSpan.Zero);

    private static readonly MarketQuote BestBuyer = new("Gold") { SellPrice = 90_000, Demand = 5_000 };

    [Theory]
    [InlineData("Outpost", true, "Diaz Chemical Holdings")]
    [InlineData("OnFootSettlement", true, "Diaz Chemical Holdings")]
    [InlineData("SurfaceStation", true, "Diaz Chemical Holdings")]
    [InlineData("Outpost", false, "Remembered Dock")]
    [InlineData("Coriolis", true, "Remembered Dock")]
    public async Task ARouteForALargePadLeavesOutARememberedOutpostTheSearchMissed(
        string type, bool largePadOnly, string destination)
    {
        var book = BookWith("Remembered Dock", "Nearby", type, BestBuyer, AnHourAgo);
        using var service = Service(new Recorder((HttpStatusCode.OK, TwoMarkets)), book);

        var route = await service.PlanAsync(
            Query(planetary: true) with { LargePadOnly = largePadOnly }, TestContext.Current.CancellationToken);

        Assert.NotNull(route);
        Assert.Equal(destination, route.Stops[^1].Station);
    }

    [Theory]
    [InlineData("2026-08-19T09:00:00Z")]
    [InlineData("2019-01-01T00:00:00Z")]
    public async Task ARouteTakesTheIndexsWordOnARememberedStationsPads(string reported)
    {
        var markets = TwoMarkets
            .Replace(
                "\"distance_to_arrival\":120,\"has_large_pad\":true",
                "\"distance_to_arrival\":120,\"has_large_pad\":false",
                StringComparison.Ordinal)
            .Replace("2026-08-19T09:00:00Z", reported, StringComparison.Ordinal);

        var book = BookWith("Diaz Chemical Holdings", "RR Caeli", "Coriolis", BestBuyer, AnHourAgo);
        using var service = Service(new Recorder((HttpStatusCode.OK, markets)), book);

        var large = await service.PlanAsync(
            Query() with { LargePadOnly = true }, TestContext.Current.CancellationToken);
        var any = await service.PlanAsync(
            Query() with { LargePadOnly = false }, TestContext.Current.CancellationToken);

        Assert.NotNull(large);
        Assert.Empty(large.Stops);
        Assert.NotNull(any);
        Assert.Equal("Diaz Chemical Holdings", any.Stops[^1].Station);
    }

    [Fact]
    public async Task ARememberedMarketTooOldToUseStillTakesTheIndexsWordOnItsPads()
    {
        var markets = TwoMarkets
            .Replace("\"has_large_pad\":true", "\"has_large_pad\":false", StringComparison.Ordinal)
            .Replace("2026-08-19T09:00:00Z", "2019-01-02T00:00:00Z", StringComparison.Ordinal);

        var book = BookWith(
            "Diaz Chemical Holdings", "RR Caeli", "Coriolis", BestBuyer, new DateTimeOffset(2019, 1, 1, 0, 0, 0, TimeSpan.Zero));
        using var service = Service(new Recorder((HttpStatusCode.OK, markets)), book);

        var route = await service.PlanAsync(
            Query() with { LargePadOnly = true }, TestContext.Current.CancellationToken);

        Assert.NotNull(route);
        Assert.Empty(route.Stops);
    }

    [Theory]
    [InlineData("Outpost", true, 0)]
    [InlineData("Outpost", false, 1)]
    [InlineData("Coriolis", true, 1)]
    public async Task SourcingForALargePadLeavesOutARememberedOutpostTheSearchMissed(
        string type, bool largePadOnly, int stops)
    {
        var book = BookWith(
            "Remembered Dock", "Nearby", type, new MarketQuote("Silver") { BuyPrice = 5_000, Supply = 1_000 }, AnHourAgo);
        using var service = Service(new Recorder((HttpStatusCode.OK, TwoMarkets)), book);

        var answer = await service.SourceConstructionAsync(
            new SourcingSearch("Sol", null, [new SourcingNeed("Silver", null, 20)], LargePadOnly: largePadOnly),
            TestContext.Current.CancellationToken);

        Assert.Equal(stops, answer.Plan.Stops.Count);
    }

    [Fact]
    public async Task APriceOlderThanTheCommanderAskedForIsNotPlannedWith()
    {
        var stale = TwoMarkets.Replace("2026-08-19T09:00:00Z", "2019-01-01T00:00:00Z", StringComparison.Ordinal);

        var recorder = new Recorder((HttpStatusCode.OK, stale));
        using var service = Service(recorder);

        var route = await service.PlanAsync(Query(), TestContext.Current.CancellationToken);

        // The destination aged out, so there is nowhere to sell and no route.
        Assert.NotNull(route);
        Assert.Empty(route.Stops);
        Assert.Equal(1, route.MarketsConsidered);
    }

    [Fact]
    public async Task AnOutageIsASentenceRatherThanAnException()
    {
        var recorder = new Recorder((HttpStatusCode.TooManyRequests, "{}"));
        using var service = Service(recorder);

        var failure = await Assert.ThrowsAsync<GalaxyUnavailableException>(
            () => service.PlanAsync(Query(), TestContext.Current.CancellationToken));

        Assert.Contains("rate limiting", failure.Message, StringComparison.Ordinal);
    }
}
