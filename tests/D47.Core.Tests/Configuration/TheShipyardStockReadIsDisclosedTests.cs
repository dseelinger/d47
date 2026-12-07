using D47.Core.Configuration;
using Xunit;

namespace D47.Core.Tests.Configuration;

public class TheShipyardStockReadIsDisclosedTests
{
    [Fact]
    public void TheEntryNamesEdsmAndWhatIsSent()
    {
        var entry = EgressDisclosure.Entry(EgressDisclosure.ShipyardStock, new D47Settings(), llmKeyPresent: false);

        Assert.True(entry.Active);
        Assert.Equal("www.edsm.net", entry.Destination);
        Assert.Equal("Shipyard stock", entry.Name);
        Assert.Contains("market ids of up to fifteen", entry.What, StringComparison.Ordinal);
    }

    [Fact]
    public void TheDataEgressAnswerListsIt()
    {
        var said = EgressDisclosure.Describe(new D47Settings(), llmKeyPresent: false);

        Assert.Contains("Shipyard stock → www.edsm.net", said, StringComparison.Ordinal);
    }
}
