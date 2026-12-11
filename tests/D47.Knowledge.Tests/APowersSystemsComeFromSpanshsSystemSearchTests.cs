using System.Net;
using System.Text;
using System.Text.Json;
using D47.Core.Knowledge;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Knowledge.Tests;

public class APowersSystemsComeFromSpanshsSystemSearchTests
{
    private const string Response = """
        {
          "count": 3,
          "results": [
            {
              "name": "Alpha", "id64": 101, "distance": 4.5,
              "controlling_power": "Aisling Duval", "power_state": "Fortified",
              "power_state_control_progress": 0.5, "power_state_reinforcement": 120, "power_state_undermining": 900,
              "power": ["Aisling Duval", "Zemina Torval"],
              "power_conflict_progress": [ { "power": "Aisling Duval", "progress": 0.7 }, { "power": "Zemina Torval", "progress": 0.2 } ],
              "updated_at": "2026-12-08 04:05:06+00"
            },
            {
              "name": "Beta", "id64": 102,
              "controlling_power": "Aisling Duval", "power_state": "Exploited",
              "power": ["Aisling Duval"]
            },
            { "id64": 103 }
          ]
        }
        """;

    private sealed class Answer(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public List<string> Bodies { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Bodies.Add(await request.Content!.ReadAsStringAsync(cancellationToken));

            return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }
    }

    private static readonly DateTimeOffset CycleStart = new(2026, 12, 10, 7, 0, 0, TimeSpan.Zero);

    private static void AssertSinceTheCycleStart(JsonElement filters)
    {
        var updated = filters.GetProperty("updated_at");
        Assert.Equal(["2026-12-10T07:00:00", "2999-12-31T00:00:00"], updated.GetProperty("value").EnumerateArray().Select(value => value.GetString()));
        Assert.Equal("<=>", updated.GetProperty("comparison").GetString());
    }

    private static SpanshStarSystemService Service(HttpMessageHandler handler) =>
        new(NullLogger<SpanshStarSystemService>.Instance, new HttpClient(handler));

    [Fact]
    public void TheControlledRequestFiltersOnThePowerAndSortsByUnderminingDescending()
    {
        var body = JsonDocument.Parse(SpanshRequest.ControlledBy("Aisling Duval", CycleStart)).RootElement;

        Assert.Equal(
            "Aisling Duval",
            body.GetProperty("filters").GetProperty("controlling_power").GetProperty("value")[0].GetString());
        var sort = Assert.Single(body.GetProperty("sort").EnumerateArray());
        Assert.Equal("desc", sort.GetProperty("power_state_undermining").GetProperty("direction").GetString());
        AssertSinceTheCycleStart(body.GetProperty("filters"));
        Assert.Equal(100, body.GetProperty("size").GetInt32());
        Assert.False(body.TryGetProperty("reference_system", out _));
    }

    [Fact]
    public void TheAcquiredRequestAsksForUnoccupiedSystemsOfThePowerNearestFirst()
    {
        var body = JsonDocument.Parse(SpanshRequest.AcquiredNear("Aisling Duval", "Sol", 40, CycleStart)).RootElement;

        var filters = body.GetProperty("filters");
        Assert.Equal("Unoccupied", filters.GetProperty("power_state").GetProperty("value")[0].GetString());
        Assert.Equal("Aisling Duval", filters.GetProperty("power").GetProperty("value")[0].GetString());
        Assert.Equal("40", filters.GetProperty("distance").GetProperty("max").GetString());
        var sort = Assert.Single(body.GetProperty("sort").EnumerateArray());
        Assert.Equal("asc", sort.GetProperty("distance").GetProperty("direction").GetString());
        AssertSinceTheCycleStart(filters);
        Assert.Equal(100, body.GetProperty("size").GetInt32());
        Assert.Equal("Sol", body.GetProperty("reference_system").GetString());
    }

    [Fact]
    public void TheRivalRequestAsksForTheOtherPowersSystemsNearestFirstWithNoPowerFilter()
    {
        var body = JsonDocument.Parse(SpanshRequest.RivalsNear("Aisling Duval", "Sol", 40, CycleStart)).RootElement;

        var filters = body.GetProperty("filters");
        var controlling = filters.GetProperty("controlling_power").GetProperty("value").EnumerateArray().Select(value => value.GetString()).ToList();
        Assert.Equal(PowerplayRanks.Powers.Count - 1, controlling.Count);
        Assert.DoesNotContain("Aisling Duval", controlling);
        Assert.All(PowerplayRanks.Powers.Where(power => power != "Aisling Duval"), power => Assert.Contains(power, controlling));
        Assert.Equal(
            ["Exploited", "Fortified", "Stronghold"],
            filters.GetProperty("power_state").GetProperty("value").EnumerateArray().Select(value => value.GetString()));
        Assert.Equal("40", filters.GetProperty("distance").GetProperty("max").GetString());
        Assert.False(filters.TryGetProperty("power", out _));
        var sort = Assert.Single(body.GetProperty("sort").EnumerateArray());
        Assert.Equal("asc", sort.GetProperty("distance").GetProperty("direction").GetString());
        AssertSinceTheCycleStart(filters);
        Assert.Equal(100, body.GetProperty("size").GetInt32());
        Assert.Equal("Sol", body.GetProperty("reference_system").GetString());
    }

    [Fact]
    public async Task ARivalSearchReadsSystemsWithThePowerSystemParserAndDropsTheOwnPowersSystems()
    {
        var answer = new Answer(HttpStatusCode.OK, Response);
        using var service = Service(answer);

        var systems = await service.RivalSystemsNearAsync("Zemina Torval", "Sol", 40, CycleStart, TestContext.Current.CancellationToken);

        Assert.Equal(["Alpha", "Beta"], systems.Select(system => system.Name));
        Assert.Equal(SpanshRequest.RivalsNear("Zemina Torval", "Sol", 40, CycleStart), Assert.Single(answer.Bodies));

        var own = await service.RivalSystemsNearAsync("Aisling Duval", "Sol", 40, CycleStart, TestContext.Current.CancellationToken);

        Assert.Empty(own);
    }

    [Fact]
    public async Task ARivalSearchRefusalIsTheServiceBeingUnavailable()
    {
        using var service = Service(new Answer(HttpStatusCode.TooManyRequests, "{}"));

        await Assert.ThrowsAsync<GalaxyUnavailableException>(
            () => service.RivalSystemsNearAsync("Aisling Duval", "Sol", 40, CycleStart, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ASystemCarriesItsStateAndEveryPowersProgress()
    {
        using var service = Service(new Answer(HttpStatusCode.OK, Response));

        var systems = await service.ControlledSystemsAsync("Aisling Duval", CycleStart, TestContext.Current.CancellationToken);

        Assert.Equal(2, systems.Count);
        var alpha = systems[0];
        Assert.Equal(("Alpha", 101L, 4.5), (alpha.Name, alpha.SystemAddress, alpha.Distance));
        Assert.Equal("Aisling Duval", alpha.ControllingPower);
        Assert.Equal("Fortified", alpha.State);
        Assert.Equal(0.5, alpha.ControlProgress);
        Assert.Equal(120, alpha.Reinforcement);
        Assert.Equal(900, alpha.Undermining);
        Assert.Equal(["Aisling Duval", "Zemina Torval"], alpha.Powers);
        Assert.Equal([new PowerConflict("Aisling Duval", 0.7), new PowerConflict("Zemina Torval", 0.2)], alpha.Conflicts);
        Assert.Equal(new DateTimeOffset(2026, 12, 8, 4, 5, 6, TimeSpan.Zero), alpha.UpdatedAt);
    }

    [Fact]
    public async Task ASystemWithoutConflictsDistanceOrReadingTimeIsKept()
    {
        using var service = Service(new Answer(HttpStatusCode.OK, Response));

        var beta = (await service.AcquiredNearAsync("Aisling Duval", "Sol", 40, CycleStart, TestContext.Current.CancellationToken))[1];

        Assert.Equal("Beta", beta.Name);
        Assert.Null(beta.Distance);
        Assert.Empty(beta.Conflicts);
        Assert.Null(beta.UpdatedAt);
    }

    [Fact]
    public async Task BothSearchesArePostedToSpansh()
    {
        var answer = new Answer(HttpStatusCode.OK, Response);
        using var service = Service(answer);

        await service.ControlledSystemsAsync("Aisling Duval", CycleStart, TestContext.Current.CancellationToken);
        await service.AcquiredNearAsync("Aisling Duval", "Sol", 40, CycleStart, TestContext.Current.CancellationToken);

        Assert.Equal(
            [SpanshRequest.ControlledBy("Aisling Duval", CycleStart), SpanshRequest.AcquiredNear("Aisling Duval", "Sol", 40, CycleStart)],
            answer.Bodies);
    }

    [Fact]
    public async Task ARefusalIsTheServiceBeingUnavailable()
    {
        using var service = Service(new Answer(HttpStatusCode.TooManyRequests, "{}"));

        await Assert.ThrowsAsync<GalaxyUnavailableException>(
            () => service.ControlledSystemsAsync("Aisling Duval", CycleStart, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<GalaxyUnavailableException>(
            () => service.AcquiredNearAsync("Aisling Duval", "Sol", 40, CycleStart, TestContext.Current.CancellationToken));
    }
}
