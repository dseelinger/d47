using D47.Core.Knowledge;
using D47.Core.Persona;
using Xunit;

namespace D47.Core.Tests;

public class EveryStarChartHasATitleAndAShapeTests
{
    [Fact]
    public void EveryKindHasATitleAndAShape()
    {
        foreach (var kind in Enum.GetValues<StarChartKind>())
        {
            var info = StarCharts.Info(kind);

            Assert.False(string.IsNullOrWhiteSpace(info.Title), kind.ToString());
            Assert.True(Enum.IsDefined(info.Shape), kind.ToString());
        }
    }

    [Fact]
    public void TheKindsAreListedInSwitchOrder()
    {
        Assert.Equal(
            ["Travels", "Route", "Regions", "Engineers", "Bookmarks", "Pins", "Carrier", "Ships", "Unvisited", "Guardian beacons", "Guardian sites", "Farming sites", "Exobiology", "Star density", "Reported systems", "Missions", "First discovered", "Deaths", "Systems search", "Stations search", "Bodies search", "Signals search", "Outfitting search", "Rares search"],
            StarCharts.All.Select(kind => StarCharts.Info(kind).Title));
    }

    [Fact]
    public void RouteIsALineRegionsAndExobiologyAreasAndTheRestPoints()
    {
        Assert.Equal(StarChartShape.Line, StarCharts.Info(StarChartKind.Route).Shape);
        Assert.Equal(StarChartShape.Area, StarCharts.Info(StarChartKind.Regions).Shape);
        Assert.Equal(StarChartShape.Area, StarCharts.Info(StarChartKind.Exobiology).Shape);
        Assert.Equal(StarChartShape.Area, StarCharts.Info(StarChartKind.StarDensity).Shape);
        Assert.Equal(StarChartShape.Area, StarCharts.Info(StarChartKind.ReportedSystems).Shape);
        Assert.All(
            StarCharts.All.Where(kind => kind is not (StarChartKind.Route or StarChartKind.Regions or StarChartKind.Exobiology or StarChartKind.StarDensity or StarChartKind.ReportedSystems)),
            kind => Assert.Equal(StarChartShape.Points, StarCharts.Info(kind).Shape));
    }

    [Fact]
    public void OnlyTheKindsThatAreMarksHaveAWordForOne()
    {
        Assert.Equal("Engineer", StarCharts.Info(StarChartKind.Engineers).Mark);
        Assert.Equal("Bookmark", StarCharts.Info(StarChartKind.Bookmarks).Mark);
        Assert.Equal("Pin", StarCharts.Info(StarChartKind.Pins).Mark);
        Assert.Equal("Fleet carrier", StarCharts.Info(StarChartKind.Carrier).Mark);
        Assert.Equal("Ship", StarCharts.Info(StarChartKind.Ships).Mark);
        Assert.Equal("Guardian beacon", StarCharts.Info(StarChartKind.GuardianBeacons).Mark);
        Assert.Equal("Guardian site", StarCharts.Info(StarChartKind.GuardianSites).Mark);
        Assert.Equal("Farming site", StarCharts.Info(StarChartKind.FarmingSites).Mark);
        Assert.Equal("Mission destination", StarCharts.Info(StarChartKind.MissionDestinations).Mark);
        Assert.Equal("First discovery", StarCharts.Info(StarChartKind.FirstDiscovered).Mark);
        Assert.Equal("Died here", StarCharts.Info(StarChartKind.Deaths).Mark);
        Assert.Equal("System result", StarCharts.Info(StarChartKind.SystemsSearch).Mark);
        Assert.Equal("Station result", StarCharts.Info(StarChartKind.StationsSearch).Mark);
        Assert.Equal("Body result", StarCharts.Info(StarChartKind.BodiesSearch).Mark);
        Assert.Equal("Signal result", StarCharts.Info(StarChartKind.SignalsSearch).Mark);
        Assert.Equal("Outfitting result", StarCharts.Info(StarChartKind.OutfittingSearch).Mark);
        Assert.Equal("Rares result", StarCharts.Info(StarChartKind.RaresSearch).Mark);
        Assert.All(
            new[] { StarChartKind.Travels, StarChartKind.Route, StarChartKind.Regions, StarChartKind.Unvisited, StarChartKind.Exobiology, StarChartKind.StarDensity, StarChartKind.ReportedSystems },
            kind => Assert.Null(StarCharts.Info(kind).Mark));
    }

    [Fact]
    public void YourChartsAndTheGalaxysChartsAreGroupedApart()
    {
        Assert.Equal(
            [StarChartKind.Travels, StarChartKind.Route, StarChartKind.Bookmarks, StarChartKind.Pins, StarChartKind.Carrier, StarChartKind.Ships, StarChartKind.MissionDestinations, StarChartKind.FirstDiscovered, StarChartKind.Deaths],
            StarCharts.All.Where(kind => StarCharts.Info(kind).Group == StarCharts.Yours));
        Assert.Equal(
            [StarChartKind.Regions, StarChartKind.Engineers, StarChartKind.Unvisited, StarChartKind.FarmingSites, StarChartKind.Exobiology, StarChartKind.StarDensity, StarChartKind.ReportedSystems],
            StarCharts.All.Where(kind => StarCharts.Info(kind).Group == StarCharts.Galaxy));
        Assert.Equal(
            [StarChartKind.GuardianBeacons, StarChartKind.GuardianSites],
            StarCharts.All.Where(kind => StarCharts.Info(kind).Group == StarCharts.Guardian));
        Assert.Equal(
            [StarChartKind.SystemsSearch, StarChartKind.StationsSearch, StarChartKind.BodiesSearch, StarChartKind.SignalsSearch, StarChartKind.OutfittingSearch, StarChartKind.RaresSearch],
            StarCharts.All.Where(kind => StarCharts.Info(kind).Group == StarCharts.LastSearch));
    }

    [Fact]
    public void EachSearchLayerDrawsTheSearchOfItsName()
    {
        Assert.Equal(GalaxySearchKind.Systems, StarCharts.SearchOf(StarChartKind.SystemsSearch));
        Assert.Equal(GalaxySearchKind.Stations, StarCharts.SearchOf(StarChartKind.StationsSearch));
        Assert.Equal(GalaxySearchKind.Bodies, StarCharts.SearchOf(StarChartKind.BodiesSearch));
        Assert.Equal(GalaxySearchKind.Signals, StarCharts.SearchOf(StarChartKind.SignalsSearch));
        Assert.Equal(GalaxySearchKind.Outfitting, StarCharts.SearchOf(StarChartKind.OutfittingSearch));
        Assert.Equal(GalaxySearchKind.Rares, StarCharts.SearchOf(StarChartKind.RaresSearch));
        Assert.Equal(6, StarCharts.All.Count(kind => StarCharts.SearchOf(kind) is not null));
    }

    [Fact]
    public void TheFixedChartsAreOffAMapWithNothingSaved()
    {
        Assert.Equal([StarChartKind.GuardianBeacons, StarChartKind.GuardianSites, StarChartKind.FarmingSites], StarCharts.All.Where(StarCharts.IsFixed));
        Assert.Equal(
            StarCharts.All.Where(kind => !StarCharts.IsFixed(kind) && kind is not (StarChartKind.Pins or StarChartKind.Exobiology or StarChartKind.StarDensity or StarChartKind.ReportedSystems or StarChartKind.MissionDestinations or StarChartKind.FirstDiscovered or StarChartKind.Deaths) && StarCharts.SearchOf(kind) is null),
            StarCharts.Default);
        Assert.Equal(8, StarCharts.Default.Count);
    }

    [Fact]
    public void TheGuardianBeaconsChartIsEveryKnownBeaconSystemWithItsAddressAndPosition()
    {
        var systems = StarCharts.Systems(StarChartKind.GuardianBeacons);

        Assert.Equal(28, systems.Count);
        Assert.All(systems, system =>
        {
            Assert.Equal(GuardianCores.Beacons[system.Address!.Value], system.Name);
            Assert.Equal(GuardianCores.BeaconPositions[system.Address!.Value], system.At);
        });
    }

    [Fact]
    public void TheFarmingSitesChartIsOneSystemForEachSystemInTheFarmingTable()
    {
        var systems = StarCharts.Systems(StarChartKind.FarmingSites);
        var expected = FarmingSites.All.Select(site => site.System).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        Assert.NotEmpty(systems);
        Assert.Equal(expected.Count, systems.Count);
        Assert.Equal(expected.Order(StringComparer.Ordinal), systems.Select(system => system.Name));
        Assert.All(systems, system => Assert.Equal(FarmingSites.All.First(site => site.System == system.Name).Position, system.At));
        Assert.Contains(FarmingSites.All, site => site.IsAlternate && systems.Any(system => system.Name == site.System));
    }

    [Fact]
    public void AFarmingSiteIsLabelledWithItsMaterialMethodAndBody()
    {
        var site = FarmingSites.All[0];

        Assert.Equal("Adaptive Encryptors Capture by Jameson crash site on 1 b", site.Label);
    }

    [Fact]
    public void AChartThatIsNotFixedHasNoSystems()
    {
        Assert.All(StarCharts.Default, kind => Assert.Empty(StarCharts.Systems(kind)));
    }
}
