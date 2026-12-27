using D47.Core.Knowledge;
using Xunit;

namespace D47.Core.Tests.Knowledge;

public class AMaterialGuideSaysWhatTheToolsSayTests
{
    [Fact]
    public void AGrade4RawMaterialHasItsGradeCapacityAndFarming()
    {
        var detail = MaterialGuide.For("selenium", null)!;

        Assert.Equal(4, detail.Grade);
        Assert.Equal(150, detail.Capacity);
        Assert.Null(detail.Held);
        Assert.NotEmpty(detail.HowToFarm);
    }

    [Fact]
    public void AnUnknownMaterialHasNoDetail()
    {
        Assert.Null(MaterialGuide.For("not a material at all", null));
    }

    [Fact]
    public async Task WithTheSearchOffTheGalaxyIsNeverAsked()
    {
        var searchOn = false;
        IGalaxyService? galaxy = searchOn ? new Galaxy([]) : null;

        var places = await MaterialGuide.NearestAsync("selenium", null, galaxy, TestContext.Current.CancellationToken, near: "Sol");

        Assert.Same(MaterialPlaces.None, places);
    }

    [Fact]
    public async Task ARawMaterialsPlacesComeRichestFirst()
    {
        var galaxy = new Galaxy(
        [
            new BodySummary { Name = "Poor 1", SystemName = "Poor", Distance = 3, Materials = [("Selenium", 1.5)] },
            new BodySummary { Name = "Rich 2", SystemName = "Rich", Distance = 9, Materials = [("Selenium", 4.25)] },
        ]);

        var places = await MaterialGuide.NearestAsync("selenium", null, galaxy, TestContext.Current.CancellationToken, near: "Sol");

        Assert.Equal(["Rich 2", "Poor 1"], places.Places.Select(p => p.Place));
        Assert.Equal("Rich", places.FirstSystem);
        Assert.Equal("4.3%", places.Places[0].Note);
        Assert.Equal(9, places.Places[0].Distance);
    }

    [Theory]
    [InlineData(
        "pharmaceuticalisolators",
        72,
        "Independent-aligned or Alliance-aligned, controlling faction in Outbreak, listed as active, over 1,000,000 people, 10 or more bodies, the furthest at least 20,000 ls out, in reports from the last 3 days")]
    [InlineData("imperialshielding", null, "Empire-aligned, over 1,000,000 people, 10 or more bodies, the furthest at least 20,000 ls out")]
    public async Task AnEmissionSearchLimitsAndStatesTheReportAgeOnlyForAFactionState(string symbol, int? hours, string described)
    {
        var some = new Emissions([new SystemSummary { Name = "Cubeo", Distance = 12.4, Population = 20_000_000 }]);
        var none = new Emissions([]);

        var found = await MaterialGuide.NearestAsync(symbol, null, some, TestContext.Current.CancellationToken, near: "Sol");
        var missed = await MaterialGuide.NearestAsync(symbol, null, none, TestContext.Current.CancellationToken, near: "Sol");

        Assert.Equal(hours, some.Asked!.MaxReportAgeHours);
        Assert.Equal(hours, none.Asked!.MaxReportAgeHours);
        Assert.Equal($"Nearest systems reported {described}:", found.Heading);
        Assert.Equal($"No system within 500 light years is {described}.", missed.Message);
    }

    private sealed class Emissions(IReadOnlyList<SystemSummary> systems) : StubGalaxyService
    {
        public GalaxyQuery? Asked { get; private set; }

        public override Task<GalaxySearchResult> SearchAsync(GalaxyQuery query, CancellationToken cancellationToken)
        {
            Asked = query;
            return Task.FromResult(new GalaxySearchResult("Sol", systems.Count, systems));
        }
    }

    private sealed class Galaxy(IReadOnlyList<BodySummary> bodies) : StubGalaxyService
    {
        public override Task<BodySearchResult> FindBodiesAsync(BodyQuery query, CancellationToken cancellationToken) =>
            Task.FromResult(new BodySearchResult(query.ReferenceSystem, bodies.Count, bodies));
    }
}
