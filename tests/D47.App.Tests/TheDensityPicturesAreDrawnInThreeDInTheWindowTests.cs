using System.Diagnostics;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using D47.App.Panel;
using D47.App.Theming;
using D47.Core.Interface;
using D47.Core.Journal;
using D47.Core.Knowledge;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.App.Tests;

/// <summary>
/// In the window, at 1,600 to 6,400 ly across and a tilt of 45° or more, Star density and Reported systems are drawn in
/// 3D from the voxel grids (#2797); everywhere else, and on the big panel, they are flat, and nothing edge-on. Captures
/// go to <see cref="TestSurface.CaptureDirectory"/>.
/// </summary>
public class TheDensityPicturesAreDrawnInThreeDInTheWindowTests
{
    private const int Side = 400;

    public static TheoryData<double, double, bool> Views()
    {
        var views = new TheoryData<double, double, bool>();

        foreach (var across in new double[] { 100, 400, 1_600, 6_400, 25_600, 102_400 })
        {
            foreach (var tilt in new double[] { 0, 15, 30, 44.9, 45, 60, 75, 90 })
            {
                views.Add(across, tilt, false);
                views.Add(across, tilt, true);
            }
        }

        return views;
    }

    [Theory]
    [MemberData(nameof(Views))]
    public void OnlyTheWindowAt1600Or6400AcrossAndATiltOf45OrMoreIsDrawnIn3D(double across, double tilt, bool bigPanel)
    {
        var threeD = !bigPanel && across is 1_600 or 6_400 && tilt >= 45;
        var expected = threeD ? DensityDrawing.ThreeD : tilt == 90 ? DensityDrawing.None : DensityDrawing.Flat;

        Assert.Equal(expected, GalaxyMapSlab.For(across, tilt, bigPanel));
    }

    [Theory]
    [InlineData(1_000, DensityDrawing.Flat)]
    [InlineData(1_599, DensityDrawing.Flat)]
    [InlineData(3_200, DensityDrawing.ThreeD)]
    [InlineData(6_401, DensityDrawing.Flat)]
    public void AFittedViewBetweenTheStepsIs3DOnlyBetween1600And6400(double across, DensityDrawing expected) =>
        Assert.Equal(expected, GalaxyMapSlab.For(across, 60, false));

    [Fact]
    public void TheVoxelAlphasAreTheCardsIn255ths()
    {
        Assert.Equal(new[] { 0, 1, 1, 1, 1, 1, 2, 2, 2, 3, 3, 3, 4, 4, 5, 5 }, GalaxyMapSlab.StarDensityAlphas);
        Assert.Equal(new[] { 0, 2, 2, 2, 2, 2, 2, 3, 3, 3, 4, 4, 5, 5, 6, 7 }, GalaxyMapSlab.ReportedSystemsAlphas);
        Assert.All(GalaxyMapSlab.ReportedSystemsAlphas.Skip(1), alpha => Assert.True(alpha >= 2));
    }

    [Theory]
    [InlineData(0, SliceAxis.AcrossZ)]
    [InlineData(44, SliceAxis.AcrossZ)]
    [InlineData(46, SliceAxis.AcrossX)]
    [InlineData(90, SliceAxis.AcrossX)]
    [InlineData(150, SliceAxis.AcrossZ)]
    [InlineData(260, SliceAxis.AcrossX)]
    public void TheSlicesRunAcrossTheAxisThatFacesTheViewMore(double heading, SliceAxis expected) =>
        Assert.Equal(expected, GalaxyMapSlab.AxisFor(heading));

    [Fact]
    public void TheBoxReachesNoFurtherThanHalfTheViewsWidthInFrontOfAndBehindTheCentre()
    {
        var volume = StarDensityVolume.Of(DensityGrid.EstimatedStars);
        var viewport = Sol(6_400) with { Tilt = 90 };
        var box = GalaxyMapSlab.BoxFor(volume, viewport, new Size(Side, Side));
        var deep = (box.Iz1 - box.Iz0) * volume.VoxelLy;

        Assert.InRange(deep, 6_400, 6_400 + (2 * volume.VoxelLy));
    }

    private static GalaxyViewport Sol(double across) => new(0, 0, across);

    private static (Window Window, GalaxyMapView Map) Shown(GalaxyMapScene scene, GalaxyViewport viewport)
    {
        new ThemeManager(Application.Current!, NullLogger<ThemeManager>.Instance).Apply(ThemeCatalog.Elite);

        var map = new GalaxyMapView { Width = Side, Height = Side };
        map.Show(scene);
        map.View(viewport);

        var window = new Window { Width = Side, Height = Side, Content = map };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        return (window, map);
    }

    private static byte[] Pixels(WriteableBitmap frame)
    {
        using var buffer = frame.Lock();
        var bytes = new byte[Side * Side * 4];

        for (var row = 0; row < Side; row++)
        {
            Marshal.Copy(buffer.Address + (row * buffer.RowBytes), bytes, row * Side * 4, Side * 4);
        }

        return bytes;
    }

    private static byte[] Drawn(GalaxyMapScene scene, GalaxyViewport viewport)
    {
        var (window, _) = Shown(scene, viewport);
        using var frame = window.CaptureRenderedFrame()!;
        var pixels = Pixels(frame);

        window.Close();

        return pixels;
    }

    /// <summary>Captures until the slices built on the pool have been drawn, or fails after ten seconds.</summary>
    private static byte[] DrawnOnceBuilt(GalaxyMapScene scene, GalaxyViewport viewport, byte[] without, string? capture = null)
    {
        var (window, _) = Shown(scene, viewport);
        var clock = Stopwatch.StartNew();

        try
        {
            while (true)
            {
                Dispatcher.UIThread.RunJobs();

                using var frame = window.CaptureRenderedFrame()!;
                var pixels = Pixels(frame);

                if (!pixels.AsSpan().SequenceEqual(without))
                {
                    Thread.Sleep(200);
                    Dispatcher.UIThread.RunJobs();

                    using var settled = window.CaptureRenderedFrame()!;

                    if (capture is not null)
                    {
                        TestSurface.SaveCapture(settled, capture);
                    }

                    return Pixels(settled);
                }

                Assert.True(clock.Elapsed < TimeSpan.FromSeconds(10), "The slices were not drawn within ten seconds.");
                Thread.Sleep(20);
            }
        }
        finally
        {
            window.Close();
        }
    }

    private static readonly GalaxyMapScene Both = GalaxyMapScene.Empty with { Regions = false, StarDensity = true, ReportedSystems = true };
    private static readonly GalaxyMapScene Plain = GalaxyMapScene.Empty with { Regions = false };

    [AvaloniaTheory]
    [InlineData(6_400, 0, 60)]
    [InlineData(6_400, 30, 90)]
    [InlineData(1_600, 45, 75)]
    public void TheWindowDrawsThePicturesTiltedAndEdgeOnIn3D(double across, double heading, double tilt)
    {
        var viewport = Sol(across) with { Heading = heading, Tilt = tilt };
        var plain = Drawn(Plain, viewport);
        var drawn = DrawnOnceBuilt(Both, viewport, plain, $"galaxy-map-3d-{across:0}-h{heading:0}-t{tilt:0}.png");

        Assert.NotEqual(plain, drawn);
    }

    [AvaloniaTheory]
    [InlineData(400)]
    [InlineData(100)]
    [InlineData(25_600)]
    public void EdgeOnWhereTheFlatPictureWouldBeDrawnNeitherIs(double across)
    {
        var viewport = Sol(across) with { Tilt = 90 };

        Assert.Equal(Drawn(Plain, viewport), Drawn(Both, viewport));
    }

    private static byte[] OnTheBigPanel(GalaxyMapScene scene, GalaxyViewport viewport)
    {
        new ThemeManager(Application.Current!, NullLogger<ThemeManager>.Instance).Apply(ThemeCatalog.Elite);

        var map = new GalaxyMapView { Width = Side, Height = Side };
        map.Show(scene);
        map.View(viewport);

        using var surface = new OffscreenSurface(map, new PixelSize(Side, Side));
        surface.Render();
        Thread.Sleep(200);
        Dispatcher.UIThread.RunJobs();
        surface.Render();

        var pixels = new byte[Side * Side * 4];
        var pinned = GCHandle.Alloc(pixels, GCHandleType.Pinned);

        try
        {
            surface.CopyInto(pinned.AddrOfPinnedObject(), Side * 4);
        }
        finally
        {
            pinned.Free();
        }

        return pixels;
    }

    [AvaloniaFact]
    public void TheBigPanelDrawsNeitherPictureEdgeOnAt6400Across()
    {
        var viewport = Sol(6_400) with { Tilt = 90 };

        Assert.Equal(OnTheBigPanel(Plain, viewport), OnTheBigPanel(Both, viewport));
    }

    [AvaloniaFact]
    public void TheBigPanelDrawsTheFlatPicturesOnItsFirstFrameAt6400AcrossAndTilt60()
    {
        var viewport = Sol(6_400) with { Tilt = 60 };

        Assert.NotEqual(FirstFrameOnTheBigPanel(Plain, viewport), FirstFrameOnTheBigPanel(Both, viewport));
    }

    /// <summary>One render with no wait, so slices built on the pool cannot be in it.</summary>
    private static byte[] FirstFrameOnTheBigPanel(GalaxyMapScene scene, GalaxyViewport viewport)
    {
        new ThemeManager(Application.Current!, NullLogger<ThemeManager>.Instance).Apply(ThemeCatalog.Elite);

        var map = new GalaxyMapView { Width = Side, Height = Side };
        map.Show(scene);
        map.View(viewport);

        using var surface = new OffscreenSurface(map, new PixelSize(Side, Side));
        surface.Render();

        var pixels = new byte[Side * Side * 4];
        var pinned = GCHandle.Alloc(pixels, GCHandleType.Pinned);

        try
        {
            surface.CopyInto(pinned.AddrOfPinnedObject(), Side * 4);
        }
        finally
        {
            pinned.Free();
        }

        return pixels;
    }

    [AvaloniaFact]
    public void TheGalacticPlaneLabelIsOnABackgroundPlateOverTheSlab()
    {
        var viewport = Sol(6_400) with { Tilt = 90 };
        var plain = Drawn(Plain, viewport);
        var drawn = DrawnOnceBuilt(Both, viewport, plain, "galaxy-map-3d-edge-on-plate.png");
        var background = Colour(plain, 2, 2);

        // The label's text sits 10 px in with its foot 6 px above the plane line at the middle of the map; the plate
        // reaches 6 px left of the text, so 6 px in is on the plate and 2 px in is on the slab.
        var y = (Side / 2) - 12;

        Assert.Equal(background, Colour(drawn, 6, y));
        Assert.NotEqual(background, Colour(drawn, 2, y));
    }

    private static (byte, byte, byte) Colour(byte[] pixels, int x, int y)
    {
        var i = ((y * Side) + x) * 4;

        return (pixels[i], pixels[i + 1], pixels[i + 2]);
    }
}
