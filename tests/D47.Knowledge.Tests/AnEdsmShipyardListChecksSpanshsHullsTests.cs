using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using D47.Core.Knowledge;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Knowledge.Tests;

public sealed class AnEdsmShipyardListChecksSpanshsHullsTests
{
    private const long BoundsHub = 3228788736;

    private static readonly DateTimeOffset ShipyardTime = new(2026, 12, 2, 14, 54, 52, TimeSpan.Zero);

    private const string BoundsHubStations = """
        {"id":1,"name":"Alrai","stations":[
          {"id":2,"marketId":3228788736,"type":"Coriolis Starport","name":"Bounds Hub",
           "updateTime":{"information":"2026-12-02 14:50:01","market":"2026-12-02 14:54:50","shipyard":"2026-12-02 14:54:52","outfitting":"2026-12-02 14:54:51"}},
          {"id":3,"marketId":3228788737,"type":"Outpost","name":"Elsewhere","updateTime":{"information":"2026-11-30 10:00:00","shipyard":null}}
        ]}
        """;

    private static readonly string[] BoundsHubHulls =
    [
        "Adder", "Anaconda", "Asp Explorer", "Cobra Mk III", "Diamondback Explorer", "Eagle", "Federal Assault Ship",
        "Federal Corvette", "Federal Dropship", "Federal Gunship", "Fer-de-Lance", "Hauler", "Keelback", "Python",
        "Sidewinder", "Type-6 Transporter", "Type-7 Transporter", "Type-9 Heavy", "Viper Mk III", "Vulture",
    ];

    private static string BoundsHubShipyard() =>
        JsonSerializer.Serialize(new
        {
            id = 1,
            name = "Alrai",
            marketId = BoundsHub,
            sName = "Bounds Hub",
            ships = BoundsHubHulls.Select((name, index) => new { id = 128049000 + index, name }),
        });

    private const string SpanshBoundsHub = """
        {"count":1,"from":0,"size":1,"results":[{"name":"Bounds Hub","system_name":"Alrai","market_id":3228788736,
          "shipyard_updated_at":"2026-12-02T14:54:52Z","outfitting_updated_at":"2026-12-02T14:54:51Z",
          "ships":[{"name":"Krait MkII"},{"name":"Federal Corvette"}]}]}
        """;

    private static StationSummary SpanshStation()
    {
        using var document = JsonDocument.Parse(SpanshBoundsHub);
        return Assert.Single(SpanshResponse.ReadStations(document).Stations);
    }

    private static EdsmShipyardStock Reader(Routes routes, Clock? clock = null) =>
        new(NullLogger<EdsmShipyardStock>.Instance, new HttpClient(routes), clock ?? new Clock());

    [Fact]
    public void SpanshsShipyardTimeIsReadApartFromTheStockTime()
    {
        var station = SpanshStation();

        Assert.Equal(ShipyardTime, station.ShipyardLastSeen);
        Assert.Equal(ShipyardTime.AddSeconds(-1), station.StockLastSeen);
    }

    [Fact]
    public async Task BoundsHubsListDropsTheKraitAndKeepsTheCorvette()
    {
        var routes = new Routes
        {
            Stations = BoundsHubStations,
            Shipyard = BoundsHubShipyard(),
            LastModified = ShipyardTime.AddMinutes(10),
        };

        var stock = await Reader(routes).ReadAsync(BoundsHub, "Alrai", TestContext.Current.CancellationToken);
        var station = SpanshStation();

        Assert.NotNull(stock);
        Assert.Equal(ShipyardTime, stock.ReportedAt);
        Assert.Equal(20, stock.Ships.Count);
        Assert.True(HullStock.OutOfStock(station, "Krait MkII", stock));
        Assert.False(HullStock.OutOfStock(station, "Federal Corvette", stock));
    }

    [Fact]
    public async Task TheSystemIsAskedByNameAndTheShipyardByMarketId()
    {
        var routes = new Routes { Stations = BoundsHubStations, Shipyard = BoundsHubShipyard(), LastModified = ShipyardTime };

        await Reader(routes).ReadAsync(BoundsHub, "Alrai", TestContext.Current.CancellationToken);

        Assert.Equal(
            ["https://www.edsm.net/api-system-v1/stations?systemName=Alrai", "https://www.edsm.net/api-system-v1/stations/shipyard?marketId=3228788736"],
            routes.Requests.Select(uri => uri.AbsoluteUri));
    }

    [Fact]
    public async Task AnOlderEdsmReportKeepsTheHull()
    {
        var routes = new Routes
        {
            Stations = BoundsHubStations.Replace("\"shipyard\":\"2026-12-02 14:54:52\"", "\"shipyard\":\"2026-12-02 14:54:51\"", StringComparison.Ordinal),
            Shipyard = BoundsHubShipyard(),
            LastModified = ShipyardTime.AddHours(1),
        };

        var stock = await Reader(routes).ReadAsync(BoundsHub, "Alrai", TestContext.Current.CancellationToken);

        Assert.NotNull(stock);
        Assert.False(HullStock.OutOfStock(SpanshStation(), "Krait MkII", stock));
    }

    [Fact]
    public async Task AShipyardListCachedBeforeTheReportKeepsTheHull()
    {
        var routes = new Routes
        {
            Stations = BoundsHubStations,
            Shipyard = BoundsHubShipyard(),
            LastModified = ShipyardTime.AddHours(-13),
        };

        var stock = await Reader(routes).ReadAsync(BoundsHub, "Alrai", TestContext.Current.CancellationToken);

        Assert.NotNull(stock);
        Assert.Equal(ShipyardTime.AddHours(-13), stock.ListedAt);
        Assert.False(HullStock.OutOfStock(SpanshStation(), "Krait MkII", stock));
    }

    [Fact]
    public async Task WithoutLastModifiedTheListIsDatedByDateLessAge()
    {
        var routes = new Routes
        {
            Stations = BoundsHubStations,
            Shipyard = BoundsHubShipyard(),
            Date = ShipyardTime.AddMinutes(10),
            Age = TimeSpan.FromMinutes(3),
        };

        var stock = await Reader(routes).ReadAsync(BoundsHub, "Alrai", TestContext.Current.CancellationToken);

        Assert.Equal(ShipyardTime.AddMinutes(7), stock?.ListedAt);
    }

    [Fact]
    public async Task WithoutAgeTheListIsDatedByDate()
    {
        var routes = new Routes { Stations = BoundsHubStations, Shipyard = BoundsHubShipyard(), Date = ShipyardTime.AddMinutes(10) };

        var stock = await Reader(routes).ReadAsync(BoundsHub, "Alrai", TestContext.Current.CancellationToken);

        Assert.Equal(ShipyardTime.AddMinutes(10), stock?.ListedAt);
    }

    [Fact]
    public async Task AListWithNoTimeIsNotRead()
    {
        var routes = new Routes { Stations = BoundsHubStations, Shipyard = BoundsHubShipyard() };

        Assert.Null(await Reader(routes).ReadAsync(BoundsHub, "Alrai", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task AnEmptyShipyardReplyIsNotRead()
    {
        var routes = new Routes { Stations = BoundsHubStations, Shipyard = "{}", LastModified = ShipyardTime };

        var stock = await Reader(routes).ReadAsync(BoundsHub, "Alrai", TestContext.Current.CancellationToken);

        Assert.Null(stock);
        Assert.False(HullStock.OutOfStock(SpanshStation(), "Krait MkII", stock));
    }

    [Fact]
    public async Task AnEmptySystemReplyIsNotReadAndAsksForNoShipyard()
    {
        var routes = new Routes { Stations = "{}", Shipyard = BoundsHubShipyard(), LastModified = ShipyardTime };

        Assert.Null(await Reader(routes).ReadAsync(BoundsHub, "Alrai", TestContext.Current.CancellationToken));
        Assert.Single(routes.Requests);
    }

    [Fact]
    public async Task AStationWithNoShipyardTimeIsNotRead()
    {
        var routes = new Routes { Stations = BoundsHubStations, Shipyard = BoundsHubShipyard(), LastModified = ShipyardTime };

        Assert.Null(await Reader(routes).ReadAsync(3228788737, "Alrai", TestContext.Current.CancellationToken));
        Assert.Single(routes.Requests);
    }

    [Fact]
    public async Task AFailedReplyIsNotRead()
    {
        var routes = new Routes { Stations = BoundsHubStations, Shipyard = BoundsHubShipyard(), LastModified = ShipyardTime, Status = HttpStatusCode.InternalServerError };

        Assert.Null(await Reader(routes).ReadAsync(BoundsHub, "Alrai", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task A429QuietsEveryReadForTenMinutes()
    {
        var clock = new Clock();
        var routes = new Routes { Stations = BoundsHubStations, Shipyard = BoundsHubShipyard(), LastModified = ShipyardTime, Status = HttpStatusCode.TooManyRequests };
        var reader = Reader(routes, clock);

        Assert.Null(await reader.ReadAsync(BoundsHub, "Alrai", TestContext.Current.CancellationToken));
        Assert.Single(routes.Requests);

        routes.Status = HttpStatusCode.OK;
        clock.Now += TimeSpan.FromMinutes(9);

        Assert.Null(await reader.ReadAsync(BoundsHub, "Alrai", TestContext.Current.CancellationToken));
        Assert.Single(routes.Requests);

        clock.Now += TimeSpan.FromMinutes(1);

        Assert.NotNull(await reader.ReadAsync(BoundsHub, "Alrai", TestContext.Current.CancellationToken));
        Assert.Equal(3, routes.Requests.Count);
    }

    [Fact]
    public async Task RepliesAreHeldForAnHour()
    {
        var clock = new Clock();
        var routes = new Routes { Stations = BoundsHubStations, Shipyard = BoundsHubShipyard(), LastModified = ShipyardTime };
        var reader = Reader(routes, clock);

        await reader.ReadAsync(BoundsHub, "Alrai", TestContext.Current.CancellationToken);
        clock.Now += TimeSpan.FromMinutes(59);
        Assert.NotNull(await reader.ReadAsync(BoundsHub, "alrai", TestContext.Current.CancellationToken));
        Assert.Equal(2, routes.Requests.Count);

        clock.Now += TimeSpan.FromMinutes(1);
        Assert.NotNull(await reader.ReadAsync(BoundsHub, "Alrai", TestContext.Current.CancellationToken));
        Assert.Equal(4, routes.Requests.Count);
    }

    [Theory]
    [InlineData("Krait Mk II", "Krait MkII")]
    [InlineData("Python Mk II", "Python MkII")]
    [InlineData("Kestrel Mk II", "Kestrel Mk II")]
    [InlineData("Panther Clipper Mk II", "Panther Clipper MkII")]
    [InlineData("Anaconda Mk II", "Anaconda Mk II")]
    [InlineData("Cobra Mk III", "Cobra MkIII")]
    [InlineData("Cobra Mk V", "Cobra MkV")]
    [InlineData("Viper Mk III", "Viper MkIII")]
    [InlineData("Type-10 Defender", "Type-10 Defender")]
    [InlineData("Fer-de-Lance", "Fer-de-Lance")]
    public void EdsmsSpellingIsMatchedToTheCatalogue(string edsm, string catalogue) =>
        Assert.Equal(catalogue, EdsmShipyardStock.CatalogueName(edsm));

    [Fact]
    public void ANameMatchingNoHullIsLeftOut() =>
        Assert.Null(EdsmShipyardStock.CatalogueName("Cobra Mk VI"));

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }

    /// <summary>Answers the stations and shipyard paths with canned bodies and the shipyard reply's date headers.</summary>
    private sealed class Routes : HttpMessageHandler
    {
        public required string Stations { get; init; }

        public required string Shipyard { get; init; }

        public DateTimeOffset? LastModified { get; init; }

        public DateTimeOffset? Date { get; init; }

        public TimeSpan? Age { get; init; }

        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;

        public List<Uri> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request.RequestUri!);

            var shipyard = request.RequestUri!.AbsolutePath.EndsWith("/shipyard", StringComparison.Ordinal);
            var response = new HttpResponseMessage(Status)
            {
                Content = new StringContent(shipyard ? Shipyard : Stations, Encoding.UTF8, "application/json"),
            };

            if (shipyard)
            {
                response.Content.Headers.LastModified = LastModified;
                response.Headers.Date = Date;
                response.Headers.Age = Age;
            }

            response.Headers.CacheControl = new CacheControlHeaderValue { MaxAge = TimeSpan.FromDays(1) };

            return Task.FromResult(response);
        }
    }
}
