using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Knowledge;
using Xunit;

namespace D47.Core.Tests.Knowledge;

public class AVehicleIsSearchedByTheHangarsThatCarryItTests
{
    private const string RhinoNote =
        "No source reports who sells the Rhino itself. These stations sell a hangar that carries it.";

    private const string ScorpionNote =
        "No source reports who sells the Scorpion itself. It is sold at Military economies, and these stations have one.";

    private static readonly StationSummary Magnus = new()
    {
        Name = "Magnus Gateway",
        SystemName = "EZ Aquarii",
        Distance = 11.1,
    };

    private sealed class FakeGalaxy : StubGalaxyService, IGalaxyService
    {
        public StationQuery? LastQuery { get; private set; }

        public IReadOnlyList<OutfittingItem> LastItems { get; private set; } = [];

        public IReadOnlyList<StationSummary> Stations { get; set; } = [Magnus];

        public override Task<StationSearchResult> FindStationsAsync(StationQuery query, CancellationToken cancellationToken)
        {
            LastQuery = query;

            return Task.FromResult(new StationSearchResult("Sol", Stations.Count, Stations));
        }

        public Task<IReadOnlyList<OutfitterStation>> FindOutfittersAsync(
            IReadOnlyList<OutfittingItem> items,
            string referenceSystem,
            double maxDistance,
            PadSize? minPad,
            int? maxReportAgeHours,
            CancellationToken cancellationToken)
        {
            LastItems = items;

            return Task.FromResult<IReadOnlyList<OutfitterStation>>(
                [.. Stations.Select(station => new OutfitterStation(station, items))]);
        }
    }

    private static async Task<string> Ask(FakeGalaxy galaxy, string tool, params (string Name, string Value)[] values)
    {
        var settings = TestSurface.For(new MemoryInstall()).Settings;
        var registry = CapabilityRegistry.Build(
        [
            tool == "plot_outfitting_route"
                ? RouteCapability.Create(null, null, () => null, settings, null, galaxy: galaxy)
                : GalaxyCapability.Create(galaxy, () => "Sol", settings),
        ]);

        var arguments = values.ToDictionary(v => v.Name, v => v.Value, StringComparer.Ordinal);

        if (tool == "plot_outfitting_route")
        {
            arguments["near"] = "Sol";
        }

        var result = await registry.InvokeAsync(tool, new ToolArguments(arguments), TestContext.Current.CancellationToken);

        Assert.False(result.IsError, result.Content);

        return result.Content;
    }

    [Theory]
    [InlineData("Nomad", "Nomad hangar")]
    [InlineData("srv nomad", "Nomad hangar")]
    [InlineData("Nomad hangar", "Nomad hangar")]
    [InlineData("Rhino", "Rhino hangar")]
    [InlineData("SRV Rhino", "Rhino hangar")]
    [InlineData("Scarab", "Scarab hangar")]
    [InlineData("SRV Scarab", "Scarab hangar")]
    [InlineData("scorpion", "SRV Scorpion")]
    [InlineData("SRV Scorpion", "SRV Scorpion")]
    public void AVehicleIsReadWithOrWithoutSrvAndShownByItsHangar(string said, string shown)
    {
        Assert.True(OutfittingItem.TryParse(said, out var item, out var failure), failure);

        Assert.Equal(shown, item.Display);
        Assert.Null(item.PriceRange());
        Assert.Equal(ShipSlotKind.Optional, item.SlotKind);
    }

    [Theory]
    [InlineData("rhino", "Rhino hangar")]
    [InlineData("srv sco", "SRV Scorpion")]
    [InlineData("nomad", "Nomad hangar")]
    [InlineData("scarab", "Scarab hangar")]
    public void TheTypeAheadOffersTheVehicle(string typed, string offered) =>
        Assert.Contains(offered, OutfittingItem.Suggest(typed).Select(item => item.Display));

    [Fact]
    public void EveryHangarAVehicleSearchesIsACatalogueModule() =>
        Assert.All(
            OutfittingVehicle.All.SelectMany(vehicle => vehicle.Hangars),
            hangar => Assert.Contains(hangar, OutfittingCatalogue.Modules));

    [Fact]
    public void AStationWithOnlyOneOfTheHangarsSellsTheVehicle()
    {
        Assert.True(OutfittingItem.TryParse("Rhino", out var rhino, out _));
        Assert.True(OutfittingItem.TryParse("Nomad", out var nomad, out _));

        var stock = new StationStock([new StockedModule("Mk II Large Planetary Vehicle Hangar", 2, "G")], []);

        Assert.True(stock.Sells(rhino));
        Assert.False(stock.Sells(nomad));
        Assert.True(new StationStock([new StockedModule("Vessel Hangar", 5, "D")], []).Sells(nomad));
    }

    [Fact]
    public void BuyingAHangarTicksTheVehicle()
    {
        Assert.True(OutfittingItem.TryParse("Rhino", out var rhino, out _));

        Assert.Contains(EliteSpecifications.Modules, spec => spec.Name == "Large Planetary Vehicle Hangar" && rhino.Matches(spec));
        Assert.DoesNotContain(EliteSpecifications.Modules, spec => spec.Name == "Planetary Vehicle Hangar" && rhino.Matches(spec));
    }

    [Theory]
    [InlineData("find_nearest_station", "module")]
    [InlineData("find_nearest_station", "ship")]
    [InlineData("search_stations", "module")]
    [InlineData("search_outfitting", "items")]
    public async Task EveryStationToolTakesTheNameAndSaysTheVehicleIsNotReported(string tool, string argument)
    {
        var galaxy = new FakeGalaxy();

        var said = await Ask(galaxy, tool, (argument, "SRV Rhino"));

        Assert.Equal(["Rhino"], galaxy.LastQuery!.Modules.Select(module => module.Name));
        Assert.Null(galaxy.LastQuery.Ship);
        Assert.Contains(RhinoNote, said, StringComparison.Ordinal);
        Assert.Contains("Magnus Gateway", said, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheScorpionAnswerNamesTheHangarAndTheEconomy()
    {
        var said = await Ask(new FakeGalaxy(), "find_nearest_station", ("module", "Scorpion"));

        Assert.Contains("a Planetary Vehicle Hangar at a Military economy", said, StringComparison.Ordinal);
        Assert.Contains(ScorpionNote, said, StringComparison.Ordinal);
    }

    [Fact]
    public async Task NothingFoundStillSaysTheVehicleIsNotReported()
    {
        var said = await Ask(new FakeGalaxy { Stations = [] }, "find_nearest_station", ("module", "Rhino"));

        Assert.Contains("No source reports who sells the Rhino itself.", said, StringComparison.Ordinal);
        Assert.DoesNotContain("These stations", said, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheRouteTakesAVehicleWithAModuleAndSaysItIsNotReported()
    {
        var galaxy = new FakeGalaxy();

        var said = await Ask(galaxy, "plot_outfitting_route", ("items", "SRV Rhino, Fuel Scoop"));

        Assert.Equal(["Rhino hangar", "Fuel Scoop"], galaxy.LastItems.Select(item => item.Display));
        Assert.Contains(RhinoNote, said, StringComparison.Ordinal);
    }

    [Fact]
    public void AVehicleTakesNoSize()
    {
        Assert.False(StationQuery.TryParse("Sol", "Rhino", "5", null, null, false, null, 5, out _, out var failure));
        Assert.Equal("The Rhino has no size, rating or mount. Leave them out.", failure);
    }
}
