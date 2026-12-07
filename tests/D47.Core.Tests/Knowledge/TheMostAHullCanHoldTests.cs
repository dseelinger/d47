using D47.Core.Knowledge;
using Xunit;

namespace D47.Core.Tests.Knowledge;

public class TheMostAHullCanHoldTests
{
    [Theory]
    [InlineData("explorer_nx", 434)]
    [InlineData("mediumtransport01", 142)] // the three passenger compartments add nothing
    [InlineData("panthermkii", 1238)]
    [InlineData("anacondamkii", 750)]
    public void TheLargestRackInEveryCompartmentIsSummed(string hull, double tonnes) =>
        Assert.Equal(tonnes, EliteSpecifications.MostHold(hull));

    [Theory]
    [InlineData("panthermkii")]
    [InlineData("anacondamkii")]
    public void AMkTwoRackIsOfferedOnlyInACargoSlot(string hull)
    {
        var offering = EliteSpecifications.Slots(hull)
            .Where(slot => EliteSpecifications.ModulesFor(slot)
                .Any(module => module.Symbol.StartsWith("int_largecargorack_", StringComparison.Ordinal)))
            .Select(slot => slot.Name);

        Assert.Equal(hull == "panthermkii" ? ["Cargo01", "Cargo02"] : ["Cargo01"], offering.Order());
    }

    [Theory]
    [InlineData("panthermkii", "Cargo01")]
    [InlineData("panthermkii", "Cargo02")]
    [InlineData("anacondamkii", "Cargo01")]
    [InlineData("anacondamkii", "Slot01_Size8")]
    public void AStandardRackIsStillOffered(string hull, string name) =>
        Assert.Contains(
            EliteSpecifications.ModulesFor(EliteSpecifications.Slot(hull, name)!),
            module => module.Symbol.StartsWith("int_cargorack_", StringComparison.Ordinal));

    [Theory]
    [InlineData("panthermkii", "Cargo01", 384)]
    [InlineData("panthermkii", "Cargo02", 192)]
    [InlineData("anacondamkii", "Cargo01", 96)]
    public void ARestrictedCargoSlotTakesARack(string hull, string name, double tonnes)
    {
        var slot = EliteSpecifications.Slot(hull, name)!;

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
