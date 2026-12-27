using System.Net;
using System.Text;
using System.Text.Json;
using D47.Core.Knowledge;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Knowledge.Tests;

/// <summary>A systems search with confirmed_state reads the service's pages and keeps the confirmed rows (#3046).</summary>
public sealed class AConfirmedStateSearchKeepsOnlyActiveStatesTests
{
    private static string Row(string name, string state, string active, string controlling = "Ours") =>
        $$"""
        {"name":"{{name}}","controlling_minor_faction":"{{controlling}}","minor_faction_presences":[
          {"name":"Theirs","state":"Boom","active_states":["Boom"]},
          {"name":"Ours","state":"{{state}}","active_states":[{{active}}]}]}
        """;

    private static string Answer(int count, params string[] rows) =>
        $$"""{"count":{{count}},"reference":{"name":"Sol"},"results":[{{string.Join(",", rows)}}]}""";

    /// <summary>A full page of systems, the first <paramref name="confirmed"/> of them with Boom listed as active.</summary>
    private static string Page(int first, int confirmed, int count) =>
        Answer(count, [.. Enumerable.Range(0, GalaxyQuery.MaxSize)
            .Select(i => Row($"System {first + i}", "Boom", i < confirmed ? "\"Boom\"" : string.Empty))]);

    private sealed class Spansh(params string[] answers) : HttpMessageHandler
    {
        private int _next;

        public List<JsonElement> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Requests.Add(JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken)).RootElement.Clone());

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(answers[_next++], Encoding.UTF8, "application/json"),
            };
        }
    }

    private static Task<GalaxySearchResult> Search(Spansh handler, string states = "Boom", int size = 5, int page = 1, bool confirmed = true)
    {
        var filters = new Dictionary<string, string> { ["state"] = states };

        if (confirmed)
        {
            filters["confirmed_state"] = "true";
        }

        Assert.True(GalaxyQuery.TryParse("Sol", filters, size, out var query, out var failure), failure);

        var service = new SpanshGalaxyService(
            NullLogger<SpanshGalaxyService>.Instance,
            new HttpClient(handler) { BaseAddress = new Uri("https://spansh.co.uk/") });

        return service.SearchAsync(query with { Page = page }, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task OnlyAStateTheControllingFactionListsAsActiveIsKept()
    {
        var handler = new Spansh(Answer(
            5,
            Row("No active states", "Boom", string.Empty),
            Row("Another active state", "Boom", "\"Expansion\""),
            Row("Confirmed", "Boom", "\"Expansion\",\"Boom\""),
            Row("Unknown controller", "Boom", "\"Boom\"", controlling: "Nobody"),
            Row("Confirmed too", "War", "\"War\"")));

        var result = await Search(handler, "Boom, War");

        Assert.Equal(["Confirmed", "Confirmed too"], result.Systems.Select(system => system.Name));
        Assert.Equal(2, result.Total);
        Assert.Equal("Sol", result.Reference);
        Assert.True(result.Uncounted);
        Assert.False(result.More);
        Assert.Null(result.CheckedOnly);
    }

    [Fact]
    public async Task TheFlagIsNotSentAndTheStateIs()
    {
        var handler = new Spansh(Answer(0));

        await Search(handler);

        var request = Assert.Single(handler.Requests);
        var filter = Assert.Single(request.GetProperty("filters").EnumerateObject());

        Assert.Equal("controlling_minor_faction_state", filter.Name);
        Assert.Equal(GalaxyQuery.MaxSize, request.GetProperty("size").GetInt32());
    }

    [Fact]
    public async Task FurtherPagesAreReadUntilThePageIsFull()
    {
        var handler = new Spansh(Page(0, 2, 900), Page(100, 4, 900));

        var result = await Search(handler);

        Assert.Equal([0, 1], handler.Requests.Select(request => request.GetProperty("page").GetInt32()));
        Assert.Equal(["System 0", "System 1", "System 100", "System 101", "System 102"], result.Systems.Select(system => system.Name));
        Assert.Equal(6, result.Total);
        Assert.True(result.More);
        Assert.Null(result.CheckedOnly);
    }

    [Fact]
    public async Task AtTheLimitOnRequestsTheResultSaysHowManyWereChecked()
    {
        var handler = new Spansh(Page(0, 0, 900), Page(100, 1, 900), Page(200, 1, 900));

        var result = await Search(handler);

        Assert.Equal(SpanshGalaxyService.MountReads, handler.Requests.Count);
        Assert.Equal(["System 100", "System 200"], result.Systems.Select(system => system.Name));
        Assert.Equal(300, result.CheckedOnly);
        Assert.False(result.More);
    }

    [Fact]
    public async Task WhenEveryMatchWasReadNoLimitIsReported()
    {
        var result = await Search(new Spansh(Page(0, 0, 300), Page(100, 1, 300), Page(200, 1, 300)));

        Assert.Equal(2, result.Total);
        Assert.Null(result.CheckedOnly);
    }

    [Fact]
    public async Task ALaterPageShowsTheKeptSystemsPastTheFirst()
    {
        var result = await Search(new Spansh(Page(0, 7, 100)), page: 2);

        Assert.Equal(["System 5", "System 6"], result.Systems.Select(system => system.Name));
        Assert.False(result.More);
    }

    [Fact]
    public async Task WithoutTheFlagTheRequestAndCountAreTheServices()
    {
        var handler = new Spansh(Answer(40, Row("No active states", "Boom", string.Empty)));

        var result = await Search(handler, confirmed: false);

        Assert.Equal(5, Assert.Single(handler.Requests).GetProperty("size").GetInt32());
        Assert.Single(result.Systems);
        Assert.Equal(40, result.Total);
        Assert.False(result.Uncounted);
    }
}
