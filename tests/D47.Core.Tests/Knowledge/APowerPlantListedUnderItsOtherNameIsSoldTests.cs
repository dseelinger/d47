using D47.Core.Knowledge;
using Xunit;

namespace D47.Core.Tests.Knowledge;

public class APowerPlantListedUnderItsOtherNameIsSoldTests
{
    private static OutfittingItem Item(string text)
    {
        Assert.True(OutfittingItem.TryParse(text, out var item, out var failure), failure);

        return item;
    }

    private static StationStock Stock(StockedModule module) => new([module], []);

    [Fact]
    public void AHeatEfficientPowerPlantIsAPowerPlant()
    {
        Assert.True(Stock(new StockedModule("Heat Efficient Power Plant", 5, "A")).Sells(Item("5A Power Plant")));
        Assert.False(Stock(new StockedModule("Heat Efficient Power Plant", 5, "A")).Sells(Item("6A Power Plant")));
    }

    [Fact]
    public void ARapidPlasmaAcceleratorIsAPlasmaAccelerator()
    {
        Assert.True(Stock(new StockedModule("Rapid Plasma Accelerator", 3, "B")).Sells(Item("3B Plasma Accelerator")));
    }
}
