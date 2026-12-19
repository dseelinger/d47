using D47.Core.Adventures;
using D47.Core.Knowledge;
using D47.Core.Tests.Knowledge;
using Xunit;

namespace D47.Core.Tests.Adventures;

public sealed class ADockBeatIsOnlyWhereTheShipFitsTests
{
    private const long Hollow = 3382387380971;

    [Fact]
    public async Task AMediumShipIsRefusedAStationWithOnlySmallPads()
    {
        Assert.Null(await DockAsync(new StationSummary { Name = "Pebble Dock", SystemName = "Dyson's Hollow", MarketId = 1, Type = "Outpost", SmallPads = 4, MediumPads = 0, LargePads = 0 }, PadSize.Medium));
    }

    [Fact]
    public async Task AMediumShipDocksWhereThereIsALargePad()
    {
        Assert.NotNull(await DockAsync(new StationSummary { Name = "Maren Anchorage", SystemName = "Dyson's Hollow", MarketId = 2, Type = "Coriolis Starport", SmallPads = 0, MediumPads = 0, LargePads = 2 }, PadSize.Medium));
    }

    [Fact]
    public async Task AStationWithUnknownPadCountsIsNotRefused()
    {
        Assert.NotNull(await DockAsync(new StationSummary { Name = "Mystery Port", SystemName = "Dyson's Hollow", MarketId = 3, Type = "Coriolis Starport" }, PadSize.Large));
    }

    [Fact]
    public async Task AResolvedDockTriggerCarriesTheStationsLargestPad()
    {
        var dock = await DockAsync(new StationSummary { Name = "Pebble Dock", SystemName = "Dyson's Hollow", MarketId = 1, Type = "Outpost", SmallPads = 4, MediumPads = 2, LargePads = 0 }, PadSize.Small);

        Assert.Equal(PadSize.Medium, dock!.LargestPad);
    }

    [Fact]
    public async Task AResolvedDockTriggerWithNoPadCountCarriesNoLargestPad()
    {
        var dock = await DockAsync(new StationSummary { Name = "Mystery Port", SystemName = "Dyson's Hollow", MarketId = 3, Type = "Coriolis Starport" }, PadSize.Large);

        Assert.Null(dock!.LargestPad);
    }

    [Fact]
    public void AStationListsTheSizesItHas()
    {
        var station = new StationSummary { Name = "Pebble Dock", SystemName = "Dyson's Hollow", SmallPads = 2, MediumPads = 0, LargePads = 1 };

        Assert.Equal([PadSize.Small, PadSize.Large], station.KnownPads);
        Assert.True(station.Admits(PadSize.Medium));
    }

    [Fact]
    public async Task AStationPastTheServicesPageIsFoundByName()
    {
        var stations = Enumerable.Range(1, 25)
            .Select(i => new StationSummary { Name = $"Dock {i}", SystemName = "Dyson's Hollow", MarketId = i, Type = "Coriolis Starport" })
            .ToArray();

        var station = await new AdventureResolver(new Galaxy(stations))
            .StationOfAsync(new AdventureTrigger { Kind = TriggerKind.Dock, System = "Dyson's Hollow", Station = "Dock 25" }, CancellationToken.None);

        Assert.Equal(25, station?.MarketId);
    }

    private static Task<AdventureTrigger?> DockAsync(StationSummary station, PadSize needs) =>
        new AdventureResolver(new Galaxy([station])).OpenDockNearAsync("Dyson's Hollow", 15, needs, (_, _) => false, CancellationToken.None);

    private sealed class Galaxy(StationSummary[] all) : StubGalaxyService
    {
        public override Task<GalaxySearchResult> SearchAsync(GalaxyQuery query, CancellationToken cancellationToken) =>
            Task.FromResult(new GalaxySearchResult(
                query.ReferenceSystem, 1, [new SystemSummary { Name = "Dyson's Hollow", SystemAddress = Hollow, Distance = 0 }]));

        public override Task<double?> DistanceAsync(string from, string to, CancellationToken cancellationToken) => Task.FromResult<double?>(1);

        public override Task<StationSearchResult> FindStationsAsync(StationQuery query, CancellationToken cancellationToken) =>
            Task.FromResult(new StationSearchResult(
                query.ReferenceSystem,
                1,
                [.. all.Where(station => query.StationName is null || station.Name.Contains(query.StationName, StringComparison.OrdinalIgnoreCase)).Take(query.Size)]));

        public override Task<BodySearchResult> FindBodiesAsync(BodyQuery query, CancellationToken cancellationToken) =>
            Task.FromResult(new BodySearchResult(query.ReferenceSystem, 0, []));

    }
}
