using System.Net;
using System.Text;
using System.Text.Json;
using D47.Core.Journal;
using D47.Core.Knowledge;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Knowledge.Tests;

public class ASphereOfSystemsComesFromSpanshTests
{
    private static readonly SystemSphere Sphere = new(new StarPosition(-9530.5, -910.28125, 19808.125), 20);

    private sealed class Answer(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public List<string> Bodies { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Equal("https://spansh.co.uk/api/systems/search", request.RequestUri?.ToString());
            Bodies.Add(await request.Content!.ReadAsStringAsync(cancellationToken));

            return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }
    }

    private static async Task<JsonElement> AskedAsync(SystemSphere sphere)
    {
        var answer = new Answer(HttpStatusCode.OK, """{ "count": 0, "results": [] }""");
        using var service = new SpanshGalaxyService(NullLogger<SpanshGalaxyService>.Instance, new HttpClient(answer));

        await service.ScanSphereAsync(sphere, TestContext.Current.CancellationToken);

        return JsonDocument.Parse(Assert.Single(answer.Bodies)).RootElement;
    }

    [Fact]
    public async Task ASphereIsAskedForByPositionNearestFirstInPagesOfFiveHundred()
    {
        var body = await AskedAsync(Sphere with { Page = 3 });

        Assert.Equal("20", body.GetProperty("filters").GetProperty("distance").GetProperty("max").GetString());
        Assert.False(body.GetProperty("filters").TryGetProperty("population", out _));
        Assert.Equal(500, body.GetProperty("size").GetInt32());
        Assert.Equal(2, body.GetProperty("page").GetInt32());
        Assert.Equal(19808.125, body.GetProperty("reference_coords").GetProperty("z").GetDouble());
        Assert.Equal(
            "asc",
            Assert.Single(body.GetProperty("sort").EnumerateArray()).GetProperty("distance").GetProperty("direction").GetString());
    }

    [Fact]
    public async Task OnlyPopulatedSystemsAreAskedForInTheComparisonShape()
    {
        var population = (await AskedAsync(Sphere with { PopulatedOnly = true }))
            .GetProperty("filters").GetProperty("population");

        Assert.Equal(["1", "100000000000"], population.GetProperty("value").EnumerateArray().Select(value => value.GetString()));
        Assert.Equal("<=>", population.GetProperty("comparison").GetString());
        Assert.False(population.TryGetProperty("min", out _));
    }

    [Fact]
    public async Task ARowKeepsItsAddressPositionAndPermit()
    {
        var answer = new Answer(HttpStatusCode.OK, """
            {
              "count": 812,
              "results": [
                { "name": "Sol", "id64": 10477373803, "x": 0, "y": 0.5, "z": -1.25, "needs_permit": true, "population": 22780919531, "body_count": 40 },
                { "name": "Unplaced", "id64": 7 }
              ]
            }
            """);
        using var service = new SpanshGalaxyService(NullLogger<SpanshGalaxyService>.Instance, new HttpClient(answer));

        var scan = await service.ScanSphereAsync(Sphere, TestContext.Current.CancellationToken);

        Assert.Equal(812, scan.Total);
        Assert.Equal(10477373803, scan.Systems[0].SystemAddress);
        Assert.Equal(new StarPosition(0, 0.5, -1.25), scan.Systems[0].Position);
        Assert.True(scan.Systems[0].NeedsPermit);
        Assert.Null(scan.Systems[1].Position);
        Assert.False(scan.Systems[1].NeedsPermit);
    }

    [Fact]
    public async Task ARefusalIsTheServiceBeingUnavailable()
    {
        using var service = new SpanshGalaxyService(
            NullLogger<SpanshGalaxyService>.Instance, new HttpClient(new Answer(HttpStatusCode.TooManyRequests, "{}")));

        await Assert.ThrowsAsync<GalaxyUnavailableException>(
            () => service.ScanSphereAsync(Sphere, TestContext.Current.CancellationToken));
    }
}
