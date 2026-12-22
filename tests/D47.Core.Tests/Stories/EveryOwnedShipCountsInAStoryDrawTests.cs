using D47.Core.Adventures;
using D47.Core.Journal;
using D47.Core.Stories;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Stories;

public sealed class EveryOwnedShipCountsInAStoryDrawTests
{
    private const string Cabin = "int_passengercabin_size4_class1";

    private const string MiningLaser = "hpt_mininglaser_fixed_small";

    private const string Refinery = "int_refinery_size2_class1";

    private static readonly CareerWeights Weights = CareerWeights.From(null, CareerStatistics.Empty);

    [Fact]
    public void ACabinOnAnotherShipLetsThePassengerFamiliesBeDrawnAndNamesIt()
    {
        var aboard = Ship("cobramkiii", cargo: 64);
        var other = Owned("type9", cargo: 400, Cabin);
        var drawn = Drawn(aboard, [other], 600).Where(slot => slot.Kind == TriggerKind.Mission && IsPassenger(slot.Family)).ToList();

        Assert.NotEmpty(drawn);
        Assert.All(drawn, slot => Assert.Equal(other.Hull, slot.Ship));
    }

    [Fact]
    public void WithNoCabinOnAnyShipNoPassengerFamilyIsDrawn()
    {
        var drawn = Drawn(Ship("cobramkiii", cargo: 64), [Owned("type9", cargo: 400)], 600);

        Assert.DoesNotContain(drawn, slot => slot.Kind == TriggerKind.Mission && IsPassenger(slot.Family));
    }

    [Fact]
    public void ACabinOnTheShipAboardNamesNoShip()
    {
        var drawn = Drawn(Ship("cobramkiii", cargo: 64, Cabin), [Owned("type9", cargo: 400, Cabin)], 600).Where(slot => slot.Kind == TriggerKind.Mission && IsPassenger(slot.Family)).ToList();

        Assert.NotEmpty(drawn);
        Assert.All(drawn, slot => Assert.Null(slot.Ship));
    }

    [Fact]
    public void MiningNeedsTheKitAndTheHoldOnOneShip()
    {
        var kit = Ship("asp", cargo: 0, MiningLaser, Refinery);
        var hold = Owned("type9", cargo: 400);
        var drawn = Drawn(kit, [hold], 600);

        Assert.DoesNotContain(drawn, slot => slot.Kind == TriggerKind.Mine);
        Assert.Contains(drawn, slot => slot.Kind == TriggerKind.Sell && slot.Ship == hold.Hull);
    }

    [Fact]
    public void TonsAreCappedAtTheHoldOfTheShipAboardWhenItPasses()
    {
        var drawn = Drawn(Ship("cobramkiii", cargo: 8), [Owned("type9", cargo: 400)], 600).Where(slot => slot.Kind == TriggerKind.Sell).ToList();

        Assert.NotEmpty(drawn);
        Assert.All(drawn, slot => Assert.True(slot.Count <= 8 && slot.Ship is null));
    }

    [Fact]
    public void TonsAreCappedAtTheLargestHoldAmongTheShipsThatPassWhenTheShipAboardDoesNot()
    {
        var drawn = Drawn(Ship("asp", cargo: 0), [Owned("cobramkiii", cargo: 20), Owned("type9", cargo: 30)], 600).Where(slot => slot.Kind == TriggerKind.Sell).ToList();

        Assert.NotEmpty(drawn);
        Assert.All(drawn, slot => Assert.True(slot.Count <= 30));
        Assert.Contains(drawn, slot => slot.Count > 20);
        Assert.All(drawn, slot => Assert.Equal(Owned("type9", 0).Hull, slot.Ship));
    }

    [Fact]
    public void WithNoRememberedShipsTheDrawIsTheSame()
    {
        var aboard = Ship("cobramkiii", cargo: 64, Cabin);

        for (uint seed = 0; seed < 200; seed++)
        {
            Assert.Equal(Draw(aboard, null, seed), Draw(aboard, [], seed));
        }
    }

    [Fact]
    public void TheHandOffAndTheNowLineNameTheShipThatCanDoIt()
    {
        var named = new AdventureTrigger { Kind = TriggerKind.Mission, MissionFamily = "Mission_PassengerBulk", Count = 2, Ship = "Type-8" };

        Assert.EndsWith("Your Type-8 has the passenger cabins for this.", named.HandOff(), StringComparison.Ordinal);
        Assert.DoesNotContain("Your ", (named with { Ship = null }).HandOff(), StringComparison.Ordinal);
        Assert.Equal("Your Type-8 has the cargo space for this.", (named with { Kind = TriggerKind.Sell, MissionFamily = null }).ShipSaid());
    }

    [Fact]
    public void ARememberedShipCountsUntilItIsSoldAndTheShipAboardIsNotCountedTwice()
    {
        var store = new GameStateStore();

        foreach (var line in new[]
                 {
                     """{ "timestamp":"2026-10-01T11:00:00Z", "event":"Commander", "FID":"F1", "Name":"Jameson" }""",
                     """{ "timestamp":"2026-10-01T11:01:00Z", "event":"Loadout", "Ship":"type9", "ShipID":4, "CargoCapacity":400, "Modules":[{ "Slot":"Slot01", "Item":"int_passengercabin_size4_class1" }] }""",
                     """{ "timestamp":"2026-10-01T11:02:00Z", "event":"Loadout", "Ship":"cobramkiii", "ShipID":7, "CargoCapacity":64, "Modules":[] }""",
                 })
        {
            Apply(store, line);
        }

        var state = store.Active!;

        Assert.Equal([Owned("type9", 0).Hull], DrawFleet.Others(state).Select(ship => ship.Hull));
        Assert.Single(DrawFleet.Of(state, thisShipOnly: true).Held);
        Assert.Equal(2, DrawFleet.Of(state).Held.Count);

        Apply(store, """{ "timestamp":"2026-10-01T11:03:00Z", "event":"ShipyardSell", "SellShipID":4 }""");

        Assert.Empty(DrawFleet.Others(store.Active!));
    }

    private static void Apply(GameStateStore store, string line)
    {
        Assert.True(JournalEvent.TryParse(line, NullLogger.Instance, out var parsed), line);
        store.Apply(parsed!);
    }

    private static bool IsPassenger(string? family) => family is "Mission_PassengerBulk" or "Mission_PassengerVIP" or "Mission_Sightseeing" or "Mission_LongDistanceExpedition";

    private static List<DrawnActivity> Drawn(ShipLoadout aboard, IReadOnlyList<OwnedShip> others, int seeds) =>
        [.. Enumerable.Range(0, seeds).SelectMany(seed => Draw(aboard, others, (uint)seed))];

    private static IReadOnlyList<DrawnActivity> Draw(ShipLoadout aboard, IReadOnlyList<OwnedShip>? others, uint seed) =>
        ChapterDraw.Draw(Weights, RankState.Empty, aboard, odyssey: true, [], null, comfort: false, CareerStatistics.Empty, 0, seed, others: others);

    private static ShipLoadout Ship(string type, int cargo, params string[] items) => new()
    {
        Type = type,
        ShipId = 1,
        CargoCapacity = cargo,
        Modules = [.. items.Select((item, index) => new ShipModule($"Slot{index:00}", item, true, null, null))],
    };

    private static OwnedShip Owned(string type, int cargo, params string[] items)
    {
        var ship = Ship(type, cargo, items) with { ShipId = 2 };

        return new OwnedShip(ship.TypeSaid ?? type, ship);
    }
}
