using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Storage;
using D47.Core.Tests.Journal;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Knowledge;

public class AnOutfittingRouteSkipsClosedPermitSystemsTests
{
    private const long Shinrarta = 3932277478106;

    private const string Scoop = "6A Fuel Scoop";

    private const string Drive = "5A Frame Shift Drive";

    private static OutfitterStation Station(string name, string system, long address, double distance, params string[] sells) =>
        new(
            new StationSummary { Name = name, SystemName = system, SystemAddress = address, MarketId = address, Distance = distance },
            [.. sells.Select(text =>
            {
                Assert.True(OutfittingItem.TryParse(text, out var item, out var failure), failure);

                return item;
            })]);

    private static readonly OutfitterStation Jameson = Station("Jameson Memorial", "Shinrarta Dezhra", Shinrarta, 5, Scoop);

    private static readonly OutfitterStation Farther = Station("Farther", "Lave", 1, 50, Scoop);

    private sealed class Outfitters(OutfitterStation[] stations) : StubGalaxyService, IGalaxyService
    {
        public Task<IReadOnlyList<OutfitterStation>> FindOutfittersAsync(
            IReadOnlyList<OutfittingItem> items,
            string referenceSystem,
            double maxDistance,
            PadSize? minPad,
            int? maxReportAgeHours,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<OutfitterStation>>(stations);
    }

    private static VisitedStarsBook Visited(params long[] addresses)
    {
        const string root = "C:/d47-test/permit-route";
        var files = new MemoryFileSystem();
        files.WriteBytes(
            Path.Combine(root, "735466", VisitedStarsCache.FileName),
            VisitedStarsCacheIsReadFromItsBytesTests.File(
                512,
                [.. addresses.Select(address => (address, 1, VisitedStarsCacheIsReadFromItsBytesTests.Second))]));

        return new VisitedStarsBook(root, files);
    }

    private static async Task<string> Plot(
        string items, OutfitterStation[] stations, VisitedStarsBook visited, int federationRank = 0)
    {
        var install = new MemoryInstall();
        var settings = TestSurface.For(install).Settings;
        var plans = new RoutePlanBook(
            Path.Combine(install.Root, "route-plans.json"), new MemoryFileSystem(), NullLogger<RoutePlanBook>.Instance);
        var state = new CommanderGameState(new CommanderIdentity("F735466", "Fixture"));
        Assert.True(JournalEvent.TryParse(
            $$"""{"timestamp":"2026-12-01T00:00:00Z","event":"Rank","Federation":{{federationRank}}}""", NullLogger.Instance, out var rank));
        state.Apply(rank!);

        var registry = CapabilityRegistry.Build(
        [
            RouteCapability.Create(
                null, null, () => state, settings, plans, galaxy: new Outfitters(stations), visitedStars: visited),
        ]);

        var result = await registry.InvokeAsync(
            "plot_outfitting_route",
            new ToolArguments(new Dictionary<string, string>(StringComparer.Ordinal) { ["items"] = items, ["near"] = "Lave" }),
            TestContext.Current.CancellationToken);

        Assert.False(result.IsError, result.Content);

        return result.Content;
    }

    [Fact]
    public async Task AnUnvisitedPermitStationIsPassedOverForAFartherOpenOne()
    {
        var said = await Plot(Scoop, [Jameson, Farther], Visited());

        Assert.Contains("First is Farther in Lave", said, StringComparison.Ordinal);
        Assert.DoesNotContain("permit", said, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AVisitedPermitSystemIsKept()
    {
        var said = await Plot(Scoop, [Jameson, Farther], Visited(Shinrarta));

        Assert.Contains("First is Jameson Memorial", said, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheNavyRankThatGrantsThePermitKeepsTheSystem()
    {
        var said = await Plot(Scoop, [Station("Galileo", "Sol", 2, 5, Scoop), Farther], Visited(), federationRank: 4);

        Assert.Contains("First is Galileo in Sol", said, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnItemSoldOnlyBehindAPermitIsNotFoundAndTheSystemIsNamed()
    {
        var jameson = Station("Jameson Memorial", "Shinrarta Dezhra", Shinrarta, 5, Drive);

        var said = await Plot($"{Scoop}, {Drive}", [jameson, Farther], Visited());

        Assert.Contains($"Not found: {Drive}.", said, StringComparison.Ordinal);
        Assert.Contains(
            $"The stations selling {Drive} are in Shinrarta Dezhra, which needs a permit the Commander does not hold.",
            said,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task ARouteWithNothingOpenDoesNotSayNoStationSellsIt()
    {
        var said = await Plot(Scoop, [Jameson], Visited());

        Assert.StartsWith($"The stations selling {Scoop} are in Shinrarta Dezhra", said, StringComparison.Ordinal);
        Assert.DoesNotContain("No station", said, StringComparison.Ordinal);
    }
}
