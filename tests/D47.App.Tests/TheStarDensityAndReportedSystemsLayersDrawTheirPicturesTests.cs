using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D47.App.Panel;
using D47.App.Theming;
using D47.Core.Capabilities;
using D47.Core.Interface;
using D47.Core.Knowledge;
using Xunit;
using static D47.App.Tests.TheGalaxyMapDrawsWhereTheCommanderHasBeenTests;

namespace D47.App.Tests;

/// <summary>Star density and Reported systems each draw a picture of the region grid over the ground, in their own ink.</summary>
public class TheStarDensityAndReportedSystemsLayersDrawTheirPicturesTests
{
    private static readonly Color White = Color.FromRgb(255, 255, 255);

    private static byte[] Pixels(DensityGrid grid)
    {
        using var bitmap = GalaxyMapView.DensityPixels(grid, White);
        using var frame = bitmap.Lock();
        var bytes = new byte[bitmap.PixelSize.Width * bitmap.PixelSize.Height * 4];

        for (var row = 0; row < bitmap.PixelSize.Height; row++)
        {
            Marshal.Copy(frame.Address + (row * frame.RowBytes), bytes, row * bitmap.PixelSize.Width * 4, bitmap.PixelSize.Width * 4);
        }

        return bytes;
    }

    private static int Inked(byte[] bytes) => Enumerable.Range(0, bytes.Length / 4).Count(pixel => bytes[(pixel * 4) + 3] > 0);

    private static int Cells(DensityGrid grid) => StarDensity.Rows(grid).Sum(row => row.ToArray().Count(level => level > 0));

    [AvaloniaTheory]
    [InlineData(DensityGrid.EstimatedStars)]
    [InlineData(DensityGrid.ReportedSystems)]
    public void ThePictureHasInkWhereTheGridHasALevelAndNoneWhereItHasNot(DensityGrid grid)
    {
        var inked = Inked(Pixels(grid));

        Assert.True(inked > 0);
        Assert.Equal(Cells(grid), inked);
        Assert.True(inked < StarDensity.Cells(grid).Columns * StarDensity.Cells(grid).Rows);
    }

    [AvaloniaFact]
    public void TheTwoPicturesAreNotTheSamePicture()
    {
        Assert.NotEqual(Pixels(DensityGrid.EstimatedStars), Pixels(DensityGrid.ReportedSystems));
    }

    [AvaloniaFact]
    public void TheFifteenOpacitiesOfEachRiseWithTheLevel()
    {
        foreach (var opacities in new[] { GalaxyMapView.StarDensityOpacities, GalaxyMapView.ReportedSystemsOpacities })
        {
            Assert.Equal(StarDensity.TopLevel + 1, opacities.Count);
            Assert.Equal(0, opacities[0]);
            Assert.Equal(opacities.Order(), opacities);
        }

        Assert.Equal(0.38, GalaxyMapView.StarDensityOpacities[15]);
        Assert.Equal(0.62, GalaxyMapView.ReportedSystemsOpacities[15]);
    }

    [AvaloniaFact]
    public void ThePicturesFitTheRegionGrid()
    {
        var extent = GalacticRegions.Extent;

        foreach (var grid in new[] { DensityGrid.EstimatedStars, DensityGrid.ReportedSystems })
        {
            var (columns, rows) = StarDensity.Cells(grid);

            Assert.Equal(Math.Round((extent.X1 - extent.X0) / GalacticRegions.CellLy), columns);
            Assert.Equal(Math.Round((extent.Z1 - extent.Z0) / GalacticRegions.CellLy), rows);
        }
    }

    private static byte[] Drawn(GalaxyMapScene scene, double heading = 0, double tilt = 0)
    {
        new ThemeManager(Application.Current!, Microsoft.Extensions.Logging.Abstractions.NullLogger<ThemeManager>.Instance).Apply(ThemeCatalog.Elite);

        var view = new GalaxyMapView { Width = 400, Height = 400 };
        view.Show(scene);

        if (heading != 0 || tilt != 0)
        {
            view.View(view.Viewport with { Heading = heading, Tilt = tilt });
        }

        var window = new Window { Width = 400, Height = 400, Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        using var frame = window.CaptureRenderedFrame()!;
        using var buffer = frame.Lock();
        var bytes = new byte[400 * 400 * 4];

        for (var row = 0; row < 400; row++)
        {
            Marshal.Copy(buffer.Address + (row * buffer.RowBytes), bytes, row * 400 * 4, 400 * 4);
        }

        window.Close();

        return bytes;
    }

    [AvaloniaFact]
    public void EachTickedLayerChangesTheMapAndTheTwoChangeItDifferently()
    {
        var plain = Drawn(GalaxyMapScene.Empty with { Regions = false });
        var stars = Drawn(GalaxyMapScene.Empty with { Regions = false, StarDensity = true });
        var reported = Drawn(GalaxyMapScene.Empty with { Regions = false, ReportedSystems = true });
        var both = Drawn(GalaxyMapScene.Empty with { Regions = false, StarDensity = true, ReportedSystems = true });

        Assert.NotEqual(plain, stars);
        Assert.NotEqual(plain, reported);
        Assert.NotEqual(stars, reported);
        Assert.NotEqual(stars, both);
        Assert.NotEqual(reported, both);
    }

    [AvaloniaFact]
    public void ThePicturesAreDrawnOnTheTurnedPlaneAndNotEdgeOn()
    {
        var plain = Drawn(GalaxyMapScene.Empty with { Regions = false }, 30, 40);
        var turned = Drawn(GalaxyMapScene.Empty with { Regions = false, StarDensity = true }, 30, 40);
        var edgeOnPlain = Drawn(GalaxyMapScene.Empty with { Regions = false }, 0, 90);
        var edgeOn = Drawn(GalaxyMapScene.Empty with { Regions = false, StarDensity = true, ReportedSystems = true }, 0, 90);

        Assert.NotEqual(plain, turned);
        Assert.Equal(edgeOnPlain, edgeOn);
    }

    private static (Window Window, GalaxyMapPage Page) Opened()
    {
        var game = Played();
        game.Layers = SavedLayers();
        var (window, panel, _) = InWindow(game);
        var routing = new PanelRouting(() => false, () => []);
        routing.RouteNavigation(panel.Nav, action => action(), leads: true, openChart: panel.OpenChart);

        routing.Open(PageRef.StarChart(StarChartKind.StarDensity));
        Dispatcher.UIThread.RunJobs();

        var page = panel.GetVisualDescendants().OfType<GalaxyMapPage>().Single();

        page.ChooseLayers([StarChartKind.Travels, StarChartKind.Regions, StarChartKind.StarDensity, StarChartKind.ReportedSystems]);
        Dispatcher.UIThread.RunJobs();

        return (window, page);
    }

    [AvaloniaFact]
    public void TheLegendCarriesEachScaleWhileItsLayerIsTicked()
    {
        var (_, page) = Opened();
        var entries = page.LegendEntries();

        Assert.Contains("STARS ESTIMATED: FEWER MORE", entries);
        Assert.Contains(entries, entry => entry.StartsWith("SYSTEMS REPORTED AS OF " + GalaxyMapPage.DumpDateWords(), StringComparison.Ordinal) && entry.EndsWith("FEWER MORE", StringComparison.Ordinal));

        page.Switch("Star density").IsChecked = false;
        page.Switch("Reported systems").IsChecked = false;
        Dispatcher.UIThread.RunJobs();

        Assert.DoesNotContain(page.LegendEntries(), entry => entry.Contains("FEWER", StringComparison.Ordinal));
    }

    [AvaloniaFact]
    public void TheDumpDateIsWrittenAsDayMonthYear()
    {
        Assert.Matches(@"^\d{2} [A-Z]{3} \d{4}$", GalaxyMapPage.DumpDateWords());
    }
}
