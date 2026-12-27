using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D47.App.Controls;
using D47.App.Panel;
using D47.App.Theming;
using D47.Core;
using D47.Core.Configuration;
using D47.Core.Interface;
using D47.Core.Knowledge;
using D47.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.App.Tests;

/// <summary>Search > Systems offers Bodies, sorted by the service, and Furthest body, sorted over the rows fetched (#3044).</summary>
public sealed class TheSystemsTableShowsBodiesAndTheFurthestBodyTests
{
    private static readonly SystemSummary[] Found =
    [
        new() { Name = "Unsurveyed", Distance = 1, ControllingFaction = "Crew", Bodies = [new BodySummary { Name = "Unsurveyed A", SystemName = "Unsurveyed" }] },
        new() { Name = "Lone Star", Distance = 2, ControllingFaction = "Crew", BodyCount = 1, Bodies = [new BodySummary { Name = "Lone Star", SystemName = "Lone Star", DistanceToArrival = 0 }] },
        new()
        {
            Name = "Wide Pair",
            Distance = 3,
            ControllingFaction = "Crew",
            BodyCount = 1_240,
            Bodies =
            [
                new BodySummary { Name = "Wide Pair A", SystemName = "Wide Pair", DistanceToArrival = 0 },
                new BodySummary { Name = "Wide Pair B", SystemName = "Wide Pair", DistanceToArrival = 4_913.2 },
                new BodySummary { Name = "Wide Pair A 1", SystemName = "Wide Pair", DistanceToArrival = 310 },
                new BodySummary { Name = "Wide Pair A 2", SystemName = "Wide Pair" },
            ],
        },
    ];

    private sealed class Quiet : StubStarSystemService
    {
        public override Task<StarSystemProfile?> ProfileAsync(long systemAddress, CancellationToken cancellationToken) =>
            Task.FromResult<StarSystemProfile?>(null);

        public override Task<IReadOnlyList<SystemNameMatch>> MatchNamesAsync(string typed, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<SystemNameMatch>>([]);

        public override Task<IReadOnlyList<SystemNameMatch>> PrefixNamesAsync(string typed, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<SystemNameMatch>>([]);

        public override Task<PowerplayNeighbourhood> PowerplayNearAsync(string system, double lightYears, CancellationToken cancellationToken) =>
            Task.FromResult(new PowerplayNeighbourhood(0, []));
    }

    private sealed class Galaxy : StubGalaxyService
    {
        public List<GalaxyQuery> Asked { get; } = [];

        public override Task<GalaxySearchResult> SearchAsync(GalaxyQuery query, CancellationToken cancellationToken)
        {
            Asked.Add(query);
            return Task.FromResult(new GalaxySearchResult("LTT 7786", Found.Length, Found));
        }
    }

    private static async Task<(PanelView Panel, Window Window, Galaxy Galaxy)> Asked(bool headset, bool added)
    {
        var views = new ViewStateStore(new AppPaths("memory"), new MemoryFileSystem(), NullLogger<ViewStateStore>.Instance);
        var arrangements = new ColumnArrangementMemory(views, headset);

        if (added)
        {
            arrangements.Remember(SystemSearchPage.TableId, ["System", "Distance", "Bodies", "FurthestBody"]);
        }

        var galaxy = new Galaxy();
        var (panel, window) = SearchPanelHosting.ShowSearchForm(
            TestSurface.Settings(), galaxy, new GalaxySearchBoard(), new Quiet(), SystemSearchPage.RootKey, arrangements, headset);

        await panel.GetVisualDescendants().OfType<GalaxySearchPage>().Single()
            .RunAsync(new Dictionary<string, string> { ["allegiance"] = "Federation" });
        Dispatcher.UIThread.RunJobs();

        return (panel, window, galaxy);
    }

    private static T Named<T>(Control root, string name)
        where T : Control =>
        root.GetVisualDescendants().OfType<T>().First(control => control.Name == name);

    private static void Press(Control root, string name) => ControlReading.Press(Named<Button>(root, name));

    private static List<TableGrid> Grids(Control root) =>
        [.. root.GetVisualDescendants().OfType<TableGrid>().Where(grid => grid.Layout.Id == SystemSearchPage.TableId)];

    private static List<string> Texts(IEnumerable<Control> roots) =>
        [.. roots.SelectMany(root => root.GetVisualDescendants().OfType<TextBlock>()).Select(block => block.Text ?? string.Empty)];

    private static string? Words(Control root) =>
        root.GetVisualDescendants().OfType<TextBlock>().FirstOrDefault(block => block.Name == GalaxySearchPage.SortedName)?.Text;

    private static List<string> Order(Control root) =>
        [.. Texts(Grids(root))
            .Select(text => Found.FirstOrDefault(system => string.Equals(system.Name, text, StringComparison.OrdinalIgnoreCase))?.Name)
            .OfType<string>()];

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AddAColumnListsBothAndNeitherIsDrawnByDefault(bool headset)
    {
        var (panel, window, _) = await Asked(headset, added: false);

        var drawn = Grids(panel).First(grid => grid.IsHeader).Layout.Columns.Select(column => column.Key).ToList();
        Assert.DoesNotContain("Bodies", drawn);
        Assert.DoesNotContain("FurthestBody", drawn);

        Press(panel, ColumnArranger.NameOf(SystemSearchPage.TableId, "Tile"));
        Press(panel, ColumnArranger.NameOf(SystemSearchPage.TableId, "Add"));

        Assert.False(Named<CheckBox>(panel, ColumnArranger.NameOf(SystemSearchPage.TableId, "Show.Bodies")).IsChecked);
        Assert.False(Named<CheckBox>(panel, ColumnArranger.NameOf(SystemSearchPage.TableId, "Show.FurthestBody")).IsChecked);

        window.Close();
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EachRowShowsItsCountAndItsFurthestBodyOrADash(bool headset)
    {
        var (panel, window, _) = await Asked(headset, added: true);
        var figures = Texts(Grids(panel)).Where(text => text is "—" or "1" or "1,240" || text.EndsWith(" LS", StringComparison.Ordinal));

        Assert.Equal(["—", "—", "1", "0 LS", "1,240", "4,913 LS"], figures);

        window.Close();
    }

    [AvaloniaFact]
    public async Task PressingBodiesAsksForTheMostBodiesThenTheFewest()
    {
        var (panel, window, galaxy) = await Asked(headset: false, added: true);

        Press(panel, "SystemHead.Bodies");
        Assert.Equal(2, galaxy.Asked.Count);
        Assert.Equal("body_count", galaxy.Asked[^1].Sort!.Field.Field);
        Assert.True(galaxy.Asked[^1].Sort!.Descending);
        Assert.Equal("· MOST BODIES FIRST", Words(panel));

        Press(panel, "SystemHead.Bodies");
        Assert.False(galaxy.Asked[^1].Sort!.Descending);
        Assert.Equal("· FEWEST BODIES FIRST", Words(panel));

        window.Close();
    }

    [AvaloniaFact]
    public async Task PressingFurthestBodySortsTheRowsFetchedWithUnknownDistancesLast()
    {
        var (panel, window, galaxy) = await Asked(headset: false, added: true);

        Press(panel, "SystemHead.Furthestbody");
        Assert.Equal(["Wide Pair", "Lone Star", "Unsurveyed"], Order(panel));
        Assert.Equal("· THESE 3 SORTED BY FURTHEST BODY", Words(panel));

        Press(panel, "SystemHead.Furthestbody");
        Assert.Equal(["Lone Star", "Wide Pair", "Unsurveyed"], Order(panel));
        Assert.Single(galaxy.Asked);

        window.Close();
    }
}
