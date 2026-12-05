using D47.Core.Knowledge;
using Xunit;

namespace D47.Core.Tests.Knowledge;

public sealed class AHullIsOutOfStockOnlyWhenANewerShipyardListLeavesItOutTests
{
    private static readonly DateTimeOffset Seen = new(2026, 12, 2, 14, 54, 52, TimeSpan.Zero);

    private static StationSummary Station(DateTimeOffset? shipyardSeen) =>
        new() { Name = "Bounds Hub", SystemName = "Alrai", MarketId = 3228788736, ShipyardLastSeen = shipyardSeen };

    private static ShipyardStock Stock(DateTimeOffset reportedAt, DateTimeOffset listedAt) =>
        new(reportedAt, listedAt, ["Federal Corvette", "Python"]);

    [Fact]
    public void AHullTheSameReportLeavesOutIsOutOfStock() =>
        Assert.True(HullStock.OutOfStock(Station(Seen), "Krait MkII", Stock(Seen, Seen.AddMinutes(3))));

    [Fact]
    public void AHullTheListNamesIsKept() =>
        Assert.False(HullStock.OutOfStock(Station(Seen), "Federal Corvette", Stock(Seen, Seen.AddMinutes(3))));

    [Fact]
    public void TheListIsMatchedWithoutRegardToCase() =>
        Assert.False(HullStock.OutOfStock(Station(Seen), "Federal Corvette", new ShipyardStock(Seen, Seen, ["federal corvette"])));

    [Fact]
    public void AHullIsKeptWhenTheListsReportIsOlderThanTheSearches() =>
        Assert.False(HullStock.OutOfStock(Station(Seen), "Krait MkII", Stock(Seen.AddSeconds(-1), Seen.AddHours(1))));

    [Fact]
    public void AHullIsKeptWhenTheListWasProducedBeforeItsReport() =>
        Assert.False(HullStock.OutOfStock(Station(Seen), "Krait MkII", Stock(Seen, Seen.AddSeconds(-1))));

    [Fact]
    public void AHullIsKeptWhenNoListCouldBeRead() =>
        Assert.False(HullStock.OutOfStock(Station(Seen), "Krait MkII", null));

    [Fact]
    public void AStationWithNoShipyardTimeTakesAnyList() =>
        Assert.True(HullStock.OutOfStock(Station(null), "Krait MkII", Stock(Seen, Seen)));
}
