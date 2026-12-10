using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Knowledge;
using D47.Core.Storage;
using Xunit;

namespace D47.Core.Tests.Knowledge;

/// <summary>A module Frontier removed from the game is answered plainly instead of searched for.</summary>
public class ARemovedModuleIsAnsweredWithoutASearchTests
{
    private const string Sentence = "Frontier removed the Kill Warrant Scanner from the game.";

    private sealed class NeverAskedGalaxy : StubGalaxyService
    {
        public bool Asked { get; private set; }

        public override Task<StationSearchResult> FindStationsAsync(StationQuery query, CancellationToken cancellationToken)
        {
            Asked = true;

            throw new InvalidOperationException("A removed module was searched for.");
        }
    }

    [Theory]
    [InlineData("Kill Warrant Scanner")]
    [InlineData("5A Kill Warrant Scanner")]
    [InlineData("0A kill warrant scanner")]
    [InlineData("Kill Warrant Scanner fixed")]
    public void AnItemNamingItIsRefused(string text)
    {
        Assert.False(OutfittingItem.TryParse(text, out _, out var failure));
        Assert.Equal(Sentence, failure);
    }

    [Fact]
    public async Task AStationSearchForItSendsNoRequest()
    {
        var galaxy = new NeverAskedGalaxy();
        var registry = CapabilityRegistry.Build(
        [
            GalaxyCapability.Create(galaxy, () => "Sol", TestSurface.For(new MemoryInstall()).Settings),
        ]);

        var result = await registry.InvokeAsync(
            "search_stations",
            new ToolArguments(new Dictionary<string, string>(StringComparer.Ordinal) { ["module"] = "kill warrant scanner" }),
            TestContext.Current.CancellationToken);

        Assert.Equal(Sentence, result.Content);
        Assert.False(galaxy.Asked);
    }

    [Fact]
    public void ItIsNotOfferedAsYouType()
    {
        Assert.DoesNotContain(OutfittingItem.All, item => item.Name == "Kill Warrant Scanner");
        Assert.Empty(OutfittingItem.Suggest("kill warrant"));
    }

    [Fact]
    public void ItIsTheOnlyCatalogueModuleRefusedAndStaysInTheCatalogue()
    {
        var refused = OutfittingCatalogue.Modules
            .Where(module => !OutfittingItem.TryParse(module, out _, out var failure) && failure.StartsWith("Frontier removed", StringComparison.Ordinal));

        Assert.Equal(["Kill Warrant Scanner"], refused);
        Assert.Equal(134, OutfittingCatalogue.Modules.Count);
    }
}
