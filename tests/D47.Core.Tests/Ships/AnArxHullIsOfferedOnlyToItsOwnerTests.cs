using System.Text.Json;
using D47.Core.Goals;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Ships;
using D47.Core.Stories;
using Xunit;

namespace D47.Core.Tests.Ships;

public class AnArxHullIsOfferedOnlyToItsOwnerTests
{
    private const string Arx = "anacondamkii";

    private static ShipSpecification ArxHull => EliteSpecifications.Ship(Arx)!;

    [Fact]
    public void BestShipRefusesAnArxHullUntilOneIsOwned()
    {
        var ranks = new CommanderGameState(new CommanderIdentity("F1", "Jameson")).Ranks;

        Assert.False(BestShip.Available(ArxHull, ranks, new HashSet<string>()));
        Assert.True(BestShip.Available(ArxHull, ranks, new HashSet<string> { Arx }));
    }

    [Fact]
    public void TheShipCollectionNeverNamesAnArxHullAsTheNextOne()
    {
        var others = EliteSpecifications.Ships.Where(ship => !ship.IsArxEarlyAccess).Select(ship => ship.Symbol);

        Assert.Null(GoalBook.NextHull(FleetOf(others)));
    }

    [Fact]
    public void AChapterRefusesAnUnownedArxHullByNamingArxRatherThanThePrice()
    {
        var why = ChapterFit.BoardWhy(Arx, owned: false, long.MaxValue);

        Assert.Contains("ARX", why, StringComparison.Ordinal);
        Assert.DoesNotContain("costs", why, StringComparison.Ordinal);
        Assert.Null(ChapterFit.BoardWhy(Arx, owned: true, 0));
    }

    [Fact]
    public void HowToGetAnArxHullSaysItIsArxOnlyUntilOneIsOwnedThenCredits()
    {
        Assert.Equal(
            "ARX early access only, and more for credits once you own one",
            AcquisitionGuide.For(ArxHull.Name)!.Gate);
    }

    private static CommanderGameState FleetOf(IEnumerable<string> hulls)
    {
        var state = new CommanderGameState(new CommanderIdentity("F1", "Jameson"));
        var ships = string.Join(",", hulls.Select((hull, id) =>
            $"{{\"ShipID\":{id},\"ShipType\":\"{hull}\",\"StarSystem\":\"Sol\"}}"));
        var text = "{\"timestamp\":\"2026-12-01T12:00:00Z\",\"event\":\"StoredShips\","
                   + $"\"ShipsHere\":[{ships}],\"ShipsRemote\":[]}}";

        state.Apply(new JournalEvent(
            new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero),
            "StoredShips",
            JsonDocument.Parse(text).RootElement));

        return state;
    }
}
