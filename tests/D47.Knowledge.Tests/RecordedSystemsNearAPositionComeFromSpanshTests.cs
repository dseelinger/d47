using System.Net;
using System.Text;
using System.Text.Json;
using D47.Core.Journal;
using D47.Core.Knowledge;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Knowledge.Tests;

public class RecordedSystemsNearAPositionComeFromSpanshTests
{
    private static readonly StarPosition Here = new(-9530.5, -910.28125, 19808.125);

    private const string Rows = """
        [
          { "name": "Eol Prou LW-L c8-197", "id64": 54218827539018, "distance": 2.89, "body_count": 2, "needs_permit": false },
          { "name": "Colonia", "id64": 3238296097059, "distance": 0, "body_count": 32, "population": 6969023, "needs_permit": false },
          { "name": "Sol", "id64": 10477373803, "distance": 5, "needs_permit": true },
          { "id64": 34977374052938, "distance": 3.6 }
        ]
        """;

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

    private static SpanshStarSystemService Service(HttpMessageHandler handler) =>
        new(NullLogger<SpanshStarSystemService>.Instance, new HttpClient(handler));

    [Fact]
    public async Task TheNearestFiveHundredWithinTheDistanceAreAskedForInOneRequest()
    {
        var answer = new Answer(HttpStatusCode.OK, $$"""{ "count": 4, "results": {{Rows}} }""");
        using var service = Service(answer);

        await service.RecordedNearAsync(Here, 100, TestContext.Current.CancellationToken);

        using var body = JsonDocument.Parse(Assert.Single(answer.Bodies));
        var root = body.RootElement;
        Assert.Equal("100", root.GetProperty("filters").GetProperty("distance").GetProperty("max").GetString());
        Assert.Equal(500, root.GetProperty("size").GetInt32());
        Assert.Equal(0, root.GetProperty("page").GetInt32());
        Assert.Equal(-910.28125, root.GetProperty("reference_coords").GetProperty("y").GetDouble());
        Assert.Equal(
            "asc",
            Assert.Single(root.GetProperty("sort").EnumerateArray()).GetProperty("distance").GetProperty("direction").GetString());
    }

    [Fact]
    public async Task EachRowIsReadAndOneWithNoNameIsKept()
    {
        using var service = Service(new Answer(HttpStatusCode.OK, $$"""{ "count": 4, "results": {{Rows}} }"""));

        var near = await service.RecordedNearAsync(Here, 100, TestContext.Current.CancellationToken);

        Assert.Equal(
            [
                new RecordedSystem("Eol Prou LW-L c8-197", 54218827539018, 2.89, BodyCount: 2),
                new RecordedSystem("Colonia", 3238296097059, 0, BodyCount: 32, Population: 6969023),
                new RecordedSystem("Sol", 10477373803, 5, NeedsPermit: true),
                new RecordedSystem(string.Empty, 34977374052938, 3.6),
            ],
            near.Systems);
    }

    [Theory]
    [InlineData(4, true)]
    [InlineData(10000, false)]
    public async Task TheAnswerIsCompleteWhenSpanshCountsNoMoreThanItSent(int count, bool complete)
    {
        using var service = Service(new Answer(HttpStatusCode.OK, $$"""{ "count": {{count}}, "results": {{Rows}} }"""));

        var near = await service.RecordedNearAsync(Here, 100, TestContext.Current.CancellationToken);

        Assert.Equal(complete, near.Complete);
    }

    [Fact]
    public async Task FiveHundredAddressesAreAskedAboutInOneRequest()
    {
        var answer = new Answer(HttpStatusCode.OK, $$"""{ "count": 4, "results": {{Rows}} }""");
        using var service = Service(answer);
        long[] addresses = [.. Enumerable.Range(0, 500).Select(Boxel.Of(54218827539018).Address)];

        var recorded = await service.RecordedAmongAsync(addresses, TestContext.Current.CancellationToken);

        Assert.Equal(SpanshRequest.SystemsByAddress(addresses), Assert.Single(answer.Bodies));
        Assert.Equal(4, recorded.Count);
    }

    [Fact]
    public async Task ARefusalIsTheServiceBeingUnavailable()
    {
        using var service = Service(new Answer(HttpStatusCode.TooManyRequests, "{}"));

        await Assert.ThrowsAsync<GalaxyUnavailableException>(
            () => service.RecordedNearAsync(Here, 100, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<GalaxyUnavailableException>(
            () => service.RecordedAmongAsync([1], TestContext.Current.CancellationToken));
    }
}
