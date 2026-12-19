using D47.Core.Adventures;
using D47.Core.Knowledge;
using D47.Core.Tests.Knowledge;
using Xunit;

namespace D47.Core.Tests.Adventures;

public sealed class CarriersMegashipsAndConstructionSitesAreNeverStoryStopsTests
{
    [Theory]
    [InlineData("Planetary Construction Site: Hale's Reach", "Planetary Outpost")]
    [InlineData("Orbital Construction Site: Hale's Reach", "Coriolis Starport")]
    [InlineData("K7Q-1HT", "Drake-Class Carrier")]
    [InlineData("Gnosis", "Mega ship")]
    [InlineData("Hale Depot", "Planetary Construction Depot")]
    [InlineData("Quiet Rest", null)]
    public async Task AStationThatIsNotAFixedFinishedStationIsPassedOver(string name, string? type)
    {
        Assert.Null(await DockAsync(Station(name, type)));
        Assert.Equal("Maren Anchorage", (await DockAsync(Station(name, type), Station("Maren Anchorage", "Coriolis Starport")))!.Station);
    }

    private static Task<AdventureTrigger?> DockAsync(params StationSummary[] stations) =>
        new AdventureResolver(new Nearby(stations)).OpenDockNearAsync("Dyson's Hollow", 15, null, (_, _) => false, CancellationToken.None);

    private sealed class Nearby(StationSummary[] stations) : StubGalaxyService
    {
        public override Task<StationSearchResult> FindStationsAsync(StationQuery query, CancellationToken cancellationToken) =>
            Task.FromResult(new StationSearchResult(query.ReferenceSystem, stations.Length, stations));
    }

    private static StationSummary Station(string name, string? type) => new()
    {
        Name = name,
        SystemName = "Dyson's Hollow",
        SystemAddress = AdventureFixtures.Hollow,
        MarketId = 4000 + name.Length,
        Distance = 12,
        HasLargePad = true,
        Type = type,
    };
}
