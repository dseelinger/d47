using System.Net;
using System.Text;
using System.Text.Json;
using D47.Core.Knowledge;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Knowledge.Tests;

/// <summary>The request a vehicle search sends; the economy filter's shape was probed on 2026-12-11.</summary>
public class AVehicleSearchAsksSpanshForItsHangarsTests
{
    private static JsonElement Filters(string items)
    {
        Assert.True(
            StationQuery.TryParse(new OutfittingSearch { ReferenceSystem = "Sol", Items = items }, out var query, out var failure),
            failure);

        return JsonDocument.Parse(SpanshRequest.Stations(query)).RootElement.GetProperty("filters");
    }

    private static string[] Values(JsonElement filter) =>
        [.. filter.GetProperty("value").EnumerateArray().Select(value => value.GetString()!)];

    [Fact]
    public void TheNomadIsEitherVesselHangarUnderEveryName() =>
        Assert.Equal(
            ["Fighter Hangar", "Vessel Hangar", "Mk II Vessel Hangar"],
            Values(Filters("Nomad").GetProperty("modules").GetProperty("name")));

    [Fact]
    public void TheRhinoIsEitherLargeHangarWithNoEconomy()
    {
        var filters = Filters("Rhino");

        Assert.Equal(
            ["Large Planetary Vehicle Hangar", "Mk II Large Planetary Vehicle Hangar"],
            Values(filters.GetProperty("modules").GetProperty("name")));
        Assert.False(filters.TryGetProperty("economies", out _));
    }

    [Fact]
    public void TheScorpionAsksForAnyShareOfAMilitaryEconomy()
    {
        var filters = Filters("SRV Scorpion");

        Assert.Equal(["Military"], Values(filters.GetProperty("economies").GetProperty("name")));
        Assert.False(filters.TryGetProperty("primary_economy", out _));
        Assert.False(Filters("Scarab").TryGetProperty("economies", out _));
    }

    private sealed class Spansh(params string[] answers) : HttpMessageHandler
    {
        private int _next;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(answers[_next++], Encoding.UTF8, "application/json"),
            });
    }

    private static string Station(long market, string name, string economy) =>
        $$"""
        {"name":"{{name}}","system_name":"Sol","market_id":{{market}},"type":"Orbis Starport","distance":{{market}},
         "economies":[{"name":"{{economy}}","share":40}],
         "modules":[{"name":"Planetary Vehicle Hangar","class":2,"rating":"G"}],"ships":[]}
        """;

    private static string Answer(params string[] stations) =>
        $$"""{"count":{{stations.Length}},"reference":{"name":"Sol"},"results":[{{string.Join(",", stations)}}]}""";

    [Fact]
    public async Task AStationFoundByAnotherItemSellsTheScorpionOnlyWithAMilitaryEconomy()
    {
        Assert.True(OutfittingItem.TryParse("Scarab", out var scarab, out _));
        Assert.True(OutfittingItem.TryParse("Scorpion", out var scorpion, out _));

        var handler = new Spansh(
            Answer(Station(1, "Mine", "Extraction"), Station(2, "Fort", "Military")),
            Answer());
        var service = new SpanshGalaxyService(
            NullLogger<SpanshGalaxyService>.Instance,
            new HttpClient(handler) { BaseAddress = new Uri("https://spansh.co.uk/") });

        var found = await service.FindOutfittersAsync(
            [scarab, scorpion], "Sol", 30, null, null, TestContext.Current.CancellationToken);

        Assert.Equal([scarab], found[0].Sells);
        Assert.Equal([scarab, scorpion], found[1].Sells);
    }
}
