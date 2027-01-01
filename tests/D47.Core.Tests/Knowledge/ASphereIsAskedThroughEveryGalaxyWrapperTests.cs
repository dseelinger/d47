using D47.Core.Journal;
using D47.Core.Knowledge;
using Xunit;

namespace D47.Core.Tests.Knowledge;

/// <summary>A sphere asked of the outermost galaxy wrapper reaches the service with its page and its filter.</summary>
public class ASphereIsAskedThroughEveryGalaxyWrapperTests
{
    private sealed class NoStock : IShipyardStock
    {
        public Task<ShipyardStock?> ReadAsync(long marketId, string systemName, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    [Fact]
    public async Task TheAnswerComesFromTheServiceInside()
    {
        var inner = new SphereGalaxy();
        inner.Add("Inside", 1, population: 5);
        inner.Add("Empty", 2);

        IGalaxyService outer = new GalaxySearchNames(new ShipStockCheck(
            new TraderTypeCorrection(new StationPowerFilter(inner, () => null), _ => null), new NoStock()));
        var sphere = new SystemSphere(new StarPosition(0, 0, 0), 20) { PopulatedOnly = true };

        var first = await outer.ScanSphereAsync(sphere, TestContext.Current.CancellationToken);
        var second = await outer.ScanSphereAsync(sphere with { Page = 2 }, TestContext.Current.CancellationToken);

        Assert.Equal("Inside", Assert.Single(first.Systems).Name);
        Assert.Empty(second.Systems);
        Assert.Equal([sphere, sphere with { Page = 2 }], inner.Asked);
    }
}
