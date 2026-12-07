using D47.Core.Knowledge;
using Xunit;

namespace D47.Core.Tests.Knowledge;

public class TheMostAHullCanHoldTests
{
    [Theory]
    [InlineData("explorer_nx", 434)]
    [InlineData("mediumtransport01", 142)] // the three passenger compartments add nothing
    public void TheLargestRackInEveryCompartmentIsSummed(string hull, double tonnes) =>
        Assert.Equal(tonnes, EliteSpecifications.MostHold(hull));

    [Theory]
    [InlineData("Cargo01", 384)]
    [InlineData("Cargo02", 192)]
    public void ARestrictedCargoSlotTakesARack(string name, double tonnes)
    {
        var slot = EliteSpecifications.Slot("panthermkii", name)!;

        Assert.True(EliteSpecifications.TakesRack(slot));
        Assert.Equal(
            tonnes,
            EliteSpecifications.ModulesFor(slot).Where(module => module.Type == "icr").Max(module => module.Figure("capacity")));
    }

    [Fact]
    public void APassengerCompartmentTakesNoRack() =>
        Assert.False(EliteSpecifications.TakesRack(EliteSpecifications.Slot("mediumtransport01", "Passenger01")!));

    [Fact]
    public void AMilitaryCompartmentTakesNoRack() =>
        Assert.False(EliteSpecifications.TakesRack(
            EliteSpecifications.Slots("federation_corvette").First(slot => slot.Name.StartsWith("Military", StringComparison.Ordinal))));

    [Fact]
    public void AHullWithNoLayoutHasNoFigure() => Assert.Null(EliteSpecifications.MostHold("no_such_hull"));
}
