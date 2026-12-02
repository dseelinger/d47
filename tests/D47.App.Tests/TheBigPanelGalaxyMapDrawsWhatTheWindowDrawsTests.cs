using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D47.App.Panel;
using D47.App.Theming;
using D47.Core.Interface;
using D47.Core.Knowledge;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.App.Tests;

/// <summary>
/// The Galaxy map rasterised offscreen, as the big panel draws it at any zoom, is the same pixels as the map in a window
/// (#2795). A pixel the map's edge passes through is left out: at a fractional zoom it is shaded slightly differently.
/// A view where the window draws the density pictures in 3D is left out: the big panel draws them flat (#2797).
/// </summary>
public class TheBigPanelGalaxyMapDrawsWhatTheWindowDrawsTests
{
    private const int Width = 640;
    private const int Height = 577;

    public static TheoryData<string, double, double, double, double> Views()
    {
        var views = new TheoryData<string, double, double, double, double>();

        foreach (var scene in new[] { "regions", "grids", "exobiology" })
        {
            foreach (var across in new double[] { 1_600, 6_400, 25_600, 102_400 })
            {
                foreach (var (heading, tilt) in new (double, double)[] { (0, 0), (15, 30), (330, 60), (45, 75) })
                {
                    if (scene != "regions" && GalaxyMapSlab.For(across, tilt, bigPanel: false) == DensityDrawing.ThreeD)
                    {
                        continue;
                    }

                    foreach (var zoom in new[] { 1, 1.37 })
                    {
                        views.Add(scene, across, heading, tilt, zoom);
                    }
                }
            }
        }

        return views;
    }

    private static GalaxyMapScene Scene(string name) => name switch
    {
        "regions" => GalaxyMapScene.Empty,
        "grids" => GalaxyMapScene.Empty with { StarDensity = true, ReportedSystems = true },
        _ => GalaxyMapScene.Empty with { Exobiology = true, StarDensity = true },
    };

    private static GalaxyViewport Viewport(double across, double heading, double tilt) =>
        (across >= 102_400 ? GalaxyViewport.WholeGalaxy : new GalaxyViewport(0, 0, across)) with { Heading = heading, Tilt = tilt };

    [AvaloniaTheory]
    [MemberData(nameof(Views))]
    public void EveryPixelWhollyInsideTheMapIsTheWindows(string scene, double across, double heading, double tilt, double zoom)
    {
        new ThemeManager(Application.Current!, NullLogger<ThemeManager>.Instance).Apply(ThemeCatalog.Elite);

        var viewport = Viewport(across, heading, tilt);

        var window = new Window { Content = Zoomed(scene, viewport, zoom), Width = Width, Height = Height };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        byte[] windowPixels;
        PixelFormat windowFormat;

        using (var frame = window.CaptureRenderedFrame()!)
        using (var locked = frame.Lock())
        {
            Assert.Equal(new PixelSize(Width, Height), locked.Size);
            windowFormat = locked.Format;
            windowPixels = Rows(locked.Address, locked.RowBytes);
        }

        var map = window.GetVisualDescendants().OfType<GalaxyMapView>().Single();
        var edge = new Rect(map.Bounds.Size).TransformToAABB(map.TransformToVisual(window)!.Value);

        window.Close();

        using var surface = new OffscreenSurface(Zoomed(scene, viewport, zoom), new PixelSize(Width, Height));
        var rendered = surface.Render();
        var offscreenPixels = new byte[Width * Height * 4];
        var pinned = GCHandle.Alloc(offscreenPixels, GCHandleType.Pinned);

        try
        {
            surface.CopyInto(pinned.AddrOfPinnedObject(), Width * 4);
        }
        finally
        {
            pinned.Free();
        }

        if (rendered.Format != windowFormat)
        {
            Swap(offscreenPixels);
        }

        var differing = new List<(int X, int Y)>();

        for (var y = (int)Math.Ceiling(edge.Top); y + 1 <= edge.Bottom; y++)
        {
            for (var x = (int)Math.Ceiling(edge.Left); x + 1 <= edge.Right; x++)
            {
                var i = ((y * Width) + x) * 4;

                if (windowPixels[i] != offscreenPixels[i] || windowPixels[i + 1] != offscreenPixels[i + 1] || windowPixels[i + 2] != offscreenPixels[i + 2])
                {
                    differing.Add((x, y));
                }
            }
        }

        Assert.Empty(differing);
    }

    /// <summary>A map short of the edges at a fractional offset, scaled as the big panel's zoom scales it.</summary>
    private static Control Zoomed(string scene, GalaxyViewport viewport, double zoom)
    {
        var map = new GalaxyMapView
        {
            Width = 440,
            Height = 400,
            Margin = new Thickness(3.3, 7.7, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
        };

        map.Show(Scene(scene));
        map.View(viewport);

        return new LayoutTransformControl
        {
            LayoutTransform = new ScaleTransform(zoom, zoom),
            Child = map,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
        };
    }

    private static byte[] Rows(IntPtr address, int rowBytes)
    {
        var pixels = new byte[Width * Height * 4];

        for (var row = 0; row < Height; row++)
        {
            Marshal.Copy(address + (row * rowBytes), pixels, row * Width * 4, Width * 4);
        }

        return pixels;
    }

    private static void Swap(byte[] pixels)
    {
        for (var i = 0; i < pixels.Length; i += 4)
        {
            (pixels[i], pixels[i + 2]) = (pixels[i + 2], pixels[i]);
        }
    }
}
