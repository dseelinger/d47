using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D47.App.Controls;
using D47.App.Panel;
using D47.App.Theming;
using D47.Core.Capabilities;
using D47.Core;
using D47.Core.Configuration;
using D47.Core.Conversation;
using D47.Core.Interface;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.App.Tests;

/// <summary>The Astrometrics tab's Galaxy map draws the Commander's travels, position and route, in the window and on the big panel (#1406).</summary>
public class TheGalaxyMapDrawsWhereTheCommanderHasBeenTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 21, 12, 0, 0, TimeSpan.Zero);

    private static readonly StarPosition Wregoe = new(-40.6, 37.2, 75.3);

    internal sealed class Game
    {
        public CommanderGameState Commander { get; set; } = Located("Wregoe TC-X b29-0", Wregoe);

        public NavRoute Route { get; set; } = BubbleRoute();

        public TravelLog Travel { get; } = new(new MemoryFileSystem(), NullLogger.Instance);

        public BookmarkStore Bookmarks { get; } = new("bookmarks.json", new MemoryFileSystem(), NullLogger<BookmarkStore>.Instance);

        public string? OffDuty { get; set; }

        public bool GalaxyOffered { get; set; }

        public Spansh Galaxy { get; } = new();

        public GalaxyMapLookups Lookups { get; } = new();

        public GalaxyMapLayersMemory? Layers { get; set; }

        public GalaxySearchBoard Searches { get; } = new();

        public PinStore Pins { get; } = new("pins.json", new MemoryFileSystem(), NullLogger<PinStore>.Instance);
    }

    private static JournalEvent Event(string line)
    {
        Assert.True(JournalEvent.TryParse(line, NullLogger.Instance, out var parsed));
        return parsed!;
    }

    private static string Arrival(string kind, DateTimeOffset at, long address, string system, StarPosition position) =>
        "{\"timestamp\":\"" + at.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture) + "\",\"event\":\"" + kind
        + "\",\"StarSystem\":\"" + system + "\",\"SystemAddress\":" + address
        + ",\"StarPos\":[" + Coordinate(position.X) + "," + Coordinate(position.Y) + "," + Coordinate(position.Z) + "]}";

    private static string Coordinate(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);

    private static CommanderGameState Located(string system, StarPosition at)
    {
        var state = new CommanderGameState(new CommanderIdentity("F1", "Kestrel Vane"));
        state.Apply(Event(Arrival("Location", Now, 99, system, at)));

        return state;
    }

    private static NavRoute BubbleRoute() => new()
    {
        Hops =
        [
            .. Enumerable.Range(0, 9).Select(index => new RouteHop(
                index == 0 ? "Wregoe TC-X b29-0" : index == 8 ? "Hip 22460" : $"Hop {index}",
                index == 3 ? "N" : index == 5 ? "DA" : index == 6 ? "M" : "G")
            {
                Position = (Wregoe.X - (index * 18), Wregoe.Y, Wregoe.Z + (index * 14) + (8 * Math.Sin(index))),
            }),
        ],
    };

    /// <summary>A career: a bubble wander a year and a half ago, a trip to Colonia this year and a short hop this month.</summary>
    private static IEnumerable<string> Career()
    {
        yield return "{\"timestamp\":\"2025-01-01T09:00:00Z\",\"event\":\"LoadGame\",\"FID\":\"F1\",\"Commander\":\"Kestrel Vane\"}";

        var at = Now.AddDays(-600);
        var address = 1000L;

        yield return Arrival("Location", at, address++, "Sol", new StarPosition(0, 0, 0));

        for (var step = 1; step <= 60; step++)
        {
            at = at.AddHours(3);
            yield return Arrival("FSDJump", at, address++, $"Bubble {step}", new StarPosition(80 * Math.Sin(step / 3.0), 0, 60 * Math.Cos(step / 4.0)));
        }

        at = Now.AddDays(-200);
        yield return Arrival("Location", at, address++, "Shinrarta Dezhra", new StarPosition(55.7, 17.6, 27.2));

        for (var step = 1; step <= 40; step++)
        {
            at = at.AddHours(1);
            yield return Arrival(step % 10 == 0 ? "CarrierJump" : "FSDJump", at, address++, $"Out {step}", new StarPosition(-9530.5 * step / 40, 0, 19808 * step / 40));
        }

        at = Now.AddDays(-10);
        yield return Arrival("Location", at, address++, "Colonia", new StarPosition(-9530.5, -910.3, 19808.1));

        for (var step = 1; step <= 20; step++)
        {
            at = at.AddHours(2);
            var back = Wregoe with { X = -9530.5 + ((Wregoe.X + 9530.5) * step / 20), Z = 19808.1 + ((Wregoe.Z - 19808.1) * step / 20) };
            yield return Arrival("FSDJump", at, address++, step == 20 ? "Wregoe TC-X b29-0" : $"Home {step}", back);
        }
    }

    internal static Game Played(bool folded = true, bool history = true)
    {
        var game = new Game();

        if (history)
        {
            game.Travel.Fold(Career());
        }

        if (folded)
        {
            game.Travel.FoldHistory([]);
        }

        return game;
    }

    private static void Themed()
    {
        new ThemeManager(Application.Current!, NullLogger<ThemeManager>.Instance).Apply(ThemeCatalog.Elite);

        Application.Current!.Styles.Add(new StyleInclude((Uri?)null)
        {
            Source = new Uri("avares://d47/Theming/ControlKitTheme.axaml"),
        });
    }

    /// <summary>The Astrometrics tab with every one of its pages, so its sub-tab row is as long as the app's.</summary>
    internal static PanelView Panel(Game game, bool headset, string root = RoutingPages.GalaxyMapRoot)
    {
        Themed();

        var panel = new PanelView { DataContext = new PanelViewModel() };

        if (headset)
        {
            panel.Classes.Add("headset");
        }

        EnableRouting(panel, game);

        panel.Tab = PanelTab.Astrometrics;
        Assert.True(panel.Nav.SelectRoot(PanelTab.Astrometrics, root) || panel.Nav.Root.Key == root);

        return panel;
    }

    /// <summary>Gives <paramref name="panel"/> the Astrometrics tab with every one of its pages.</summary>
    internal static void EnableRouting(PanelView panel, Game game)
    {
        var folder = TestSurface.MemoryFolder("d47-galaxy-map-tests");
        var files = new MemoryFileSystem();

        panel.EnableRouting(new RoutingSurface(
            () => game.Route,
            () => game.OffDuty is null ? game.Commander.Location.StarSystem : null,
            CapabilityRegistry.Build([]),
            new RoutePlanBook(Path.Combine(folder, "route-plans.json"), files, NullLogger<RoutePlanBook>.Instance),
            Commodities: new CommodityBoard(),
            Settings: TestSurface.Settings(),
            Bookmarks: game.Bookmarks,
            Commander: () => game.Commander,
            Exobiology: () => null,
            Cargo: new BestCargoBoard(),
            OffDuty: what => game.OffDuty is null ? null : $"CMDR {game.OffDuty} is in the game; their {what} shows when they are the Commander shown.")
        {
            Travel = () => game.Travel,
            Now = () => Now,
            Galaxy = () => game.GalaxyOffered ? game.Galaxy : null,
            MapLookups = game.Lookups,
            GalaxyLayers = game.Layers,
            Searches = game.Searches,
            Pins = game.Pins,
        });
    }

    internal static (Window Window, PanelView Panel, GalaxyMapPage Page) Show() => InWindow(Played());

    internal static (Window Window, PanelView Panel, GalaxyMapPage Page) InWindow(Game game)
    {
        var panel = Panel(game, headset: false);
        var window = new Window
        {
            Content = panel,
            Width = 960,
            Height = 930,
            Background = (IBrush)Application.Current!.Resources[ThemeManager.BgKey]!,
        };

        window.Show();
        Dispatcher.UIThread.RunJobs();

        return (window, panel, Page(panel));
    }

    internal static (OffscreenSurface Surface, PanelView Panel, GalaxyMapPage Page) OnThePanel(Game game)
    {
        var panel = Panel(game, headset: true);
        var surface = new OffscreenSurface(panel, new PixelSize(1024, 640));
        surface.Render();

        return (surface, panel, Page(panel));
    }

    private static GalaxyMapPage Page(Control panel) => panel.GetVisualDescendants().OfType<GalaxyMapPage>().Single();

    internal static Button Tile(Control page, string says) =>
        page.GetVisualDescendants().OfType<Button>().Single(button => Avalonia.Automation.AutomationProperties.GetName(button) == says);

    private static CheckBox Box(Control page, string label) => page.Switch(label);

    private static RadioButton Option(Segment segment, string label) => segment.Option(label);

    internal static bool Tap(OffscreenSurface surface, PanelView panel, Control control)
    {
        var centre = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), panel)!.Value;
        var pressed = surface.Click(centre);
        surface.Render();

        return pressed;
    }

    [AvaloniaFact]
    public void GalaxyMapIsTheSecondPageOfTheAstrometricsTab()
    {
        var panel = Panel(Played(), headset: false);

        var roots = panel.Nav.Roots(PanelTab.Astrometrics).Select(root => root.Key).ToList();

        Assert.Equal(8, roots.Count);
        Assert.Equal(RoutingPages.GalaxyMapRoot, roots[1]);
        Assert.Equal("Galaxy map", panel.Nav.Roots(PanelTab.Astrometrics)[1].Word);
    }

    [AvaloniaFact]
    public void TheWindowOpensHereAndDrawsTheWholeGalaxyOnGalaxy()
    {
        var (window, _, page) = InWindow(Played());

        Assert.Equal(1, page.Framing().SelectedIndex);
        Assert.Equal(GalaxyViewport.Around(Wregoe), page.Map().Viewport);
        Assert.True(page.Map().Drawn.Travels);
        Assert.True(page.Map().Drawn.Route);
        Assert.True(page.Map().Drawn.You);
        Assert.True(page.Map().Drawn.Destination);
        Assert.Contains("120 jumps to 123 systems", page.Lines());
        Assert.True(page.Map().Bounds.Height >= GalaxyMapPage.WindowMapHeight);

        var before = page.Map().Bounds.Height;
        window.Height = 1200;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(before + 270, page.Map().Bounds.Height, 1);
        window.Height = 930;
        Dispatcher.UIThread.RunJobs();

        using (var here = window.CaptureRenderedFrame()!)
        {
            here.SaveCapture("galaxy-map-window-here.png");
        }

        Option(page.Framing(), "Galaxy").IsChecked = true;
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(GalaxyViewport.WholeGalaxy, page.Map().Viewport);
        Assert.True(page.Map().Drawn.StopsHidden);

        using var galaxy = window.CaptureRenderedFrame()!;
        galaxy.SaveCapture("galaxy-map-window-galaxy.png");
    }

    [AvaloniaFact]
    public void TheBigPanelFitsThePageAndDrawsBothFramings()
    {
        var (surface, panel, page) = OnThePanel(Played());

        using (surface)
        {
            surface.Render();

            Assert.Equal(GalaxyMapPage.PanelMapHeight, page.Map().Bounds.Height);

            var top = page.TranslatePoint(default, panel)!.Value.Y;
            var lowest = page.GetVisualDescendants().OfType<Control>()
                .Where(control => control.GetSelfAndVisualAncestors().TakeWhile(visual => visual != page).All(visual => visual.IsVisible) && control.Bounds.Height > 0)
                .Max(control => control.TranslatePoint(new Point(0, control.Bounds.Height), panel)!.Value.Y);
            Assert.True(lowest <= top + page.Bounds.Height, $"The page starts at {top}, has {page.Bounds.Height} and draws down to {lowest}.");

            surface.Render().SaveCapture("galaxy-map-panel-here.png");

            Assert.True(Tap(surface, panel, Option(page.Framing(), "Galaxy")));
            Assert.Equal(GalaxyViewport.WholeGalaxy, page.Map().Viewport);

            surface.Render().SaveCapture("galaxy-map-panel-galaxy.png");
        }
    }

    [AvaloniaFact]
    public void EveryControlWorksByOneTapOnTheBigPanel()
    {
        var (surface, panel, page) = OnThePanel(Played());

        using (surface)
        {
            var start = page.Map().Viewport;

            Assert.True(Tap(surface, panel, Tile(page, "Zoom in")));
            Assert.Equal(100, page.Map().Viewport.LightYearsAcross);
            Assert.Equal(-1, page.Framing().SelectedIndex);
            Assert.False(Tile(page, "Zoom in").IsEnabled);

            Assert.True(Tap(surface, panel, Tile(page, "Pan right")));
            Assert.Equal(start.CentreX + 25, page.Map().Viewport.CentreX, 6);

            Assert.True(Tap(surface, panel, Tile(page, "Pan up")));
            Assert.Equal(start.CentreZ + 25, page.Map().Viewport.CentreZ, 6);

            Assert.False(page.Map().Drawn.Destination);
            surface.Render().SaveCapture("galaxy-map-panel-zoomed.png");

            Assert.True(Tap(surface, panel, Tile(page, "Pan left")));
            Assert.True(Tap(surface, panel, Tile(page, "Pan down")));
            Assert.Equal(start.CentreX, page.Map().Viewport.CentreX, 6);
            Assert.Equal(start.CentreZ, page.Map().Viewport.CentreZ, 6);

            Assert.True(Tap(surface, panel, Tile(page, "Zoom out")));
            Assert.Equal(400, page.Map().Viewport.LightYearsAcross);

            Assert.True(Tap(surface, panel, Option(page.Framing(), "Here")));
            Assert.Equal(GalaxyViewport.Around(Wregoe), page.Map().Viewport);

            Assert.True(Tap(surface, panel, Option(page.Framing(), "Route")));
            Assert.Equal(2, page.Framing().SelectedIndex);
            Assert.NotEqual(GalaxyViewport.Around(Wregoe), page.Map().Viewport);

            Assert.True(Tap(surface, panel, Option(page.Range(), "30 days")));
            Assert.Contains("20 jumps to 21 systems", page.Lines());

            Assert.True(Tap(surface, panel, Option(page.Range(), "1 year")));
            Assert.Contains("60 jumps to 62 systems", page.Lines());

            Assert.True(Tap(surface, panel, Box(page, "Travels")));
            Assert.False(page.Map().Drawn.Travels);

            Assert.True(Tap(surface, panel, Box(page, "Route")));
            Assert.False(page.Map().Drawn.Route);

            Assert.True(Tap(surface, panel, Box(page, "Regions")));
            Assert.False(Box(page, "Regions").IsChecked);

            surface.Render().SaveCapture("galaxy-map-panel-switched-off.png");
        }
    }

    [AvaloniaFact]
    public void AGreyedControlTappedOnTheBigPanelDoesNothing()
    {
        var (surface, panel, page) = OnThePanel(Played());

        using (surface)
        {
            Assert.True(Tap(surface, panel, Option(page.Framing(), "Galaxy")));
            Assert.False(Tile(page, "Zoom out").IsEnabled);

            Tap(surface, panel, Tile(page, "Zoom out"));
            Assert.Equal(GalaxyViewport.WholeGalaxy, page.Map().Viewport);

            var game = Played();
            game.Route = NavRoute.None;
            var (bare, barePanel, barePage) = OnThePanel(game);

            using (bare)
            {
                Assert.False(Option(barePage.Framing(), "Route").IsEnabled);

                var before = barePage.Map().Viewport;
                Tap(bare, barePanel, Option(barePage.Framing(), "Route"));

                Assert.Equal(before, barePage.Map().Viewport);
                Assert.Equal(1, barePage.Framing().SelectedIndex);
            }
        }
    }

    [AvaloniaFact]
    public void AJumpAndANewRouteRedrawWithoutMovingTheView()
    {
        var game = Played();
        var (_, _, page) = InWindow(game);

        page.Map().View(page.Map().Viewport.ZoomOut().Pan(1, 0));
        var view = page.Map().Viewport;
        Assert.Contains("120 jumps to 123 systems", page.Lines());

        var next = new StarPosition(Wregoe.X + 30, Wregoe.Y, Wregoe.Z + 10);
        var jump = Arrival("FSDJump", Now.AddMinutes(5), 5000, "Next Door", next);
        game.Travel.Apply([Event("{\"timestamp\":\"2026-10-21T12:01:00Z\",\"event\":\"LoadGame\",\"FID\":\"F1\",\"Commander\":\"Kestrel Vane\"}"), Event(jump)]);
        game.Commander = Located("Next Door", next);

        Assert.True(page.Tick());
        Assert.Equal(view, page.Map().Viewport);
        Assert.Contains("121 jumps to 124 systems", page.Lines());
        Assert.False(page.Tick());

        game.Route = BubbleRoute() with { Hops = [.. BubbleRoute().Hops.Take(4)] };

        Assert.True(page.Tick());
        Assert.Equal(view, page.Map().Viewport);
    }

    [AvaloniaFact]
    public void RegionNamesAreDrawnAtSixThousandFourHundredLightYearsAndWider()
    {
        var (_, _, page) = InWindow(Played());

        page.Map().View(GalaxyViewport.Around(Wregoe) with { LightYearsAcross = 6_400 });
        Assert.True(page.Map().Drawn.RegionNames);
        Assert.True(page.Map().Drawn.Destination);
        Assert.False(page.Map().Drawn.StopsHidden);

        page.Map().View(page.Map().Viewport.ZoomIn());
        Assert.False(page.Map().Drawn.RegionNames);

        page.Map().View(GalaxyViewport.WholeGalaxy);
        Assert.True(page.Map().Drawn.RegionNames);
        Assert.True(page.Map().Drawn.StopsHidden);
    }

    [AvaloniaFact]
    public void FilesFoldedByTheBackfillDoNotRedrawTheMapUntilItFinishes()
    {
        var game = Played(history: false, folded: false);
        var (_, _, page) = InWindow(game);

        game.Travel.Fold(Career().Take(30));
        Assert.False(page.Tick());

        game.Travel.Fold(Career().Take(1).Concat(Career().Skip(30)));
        Assert.False(page.Tick());

        game.Travel.FoldHistory([]);
        Assert.True(page.Tick());
        Assert.Contains("120 jumps to 123 systems", page.Lines());
    }

    [AvaloniaFact]
    public void ACommanderWithNoTravelsSeesTheRegionsAndTheirPositionOnly()
    {
        var game = Played(history: false);
        game.Route = NavRoute.None;
        var (window, _, page) = InWindow(game);

        Assert.Contains(GalaxyMapPage.NoTravels, page.Lines());
        Assert.False(page.Map().Drawn.Travels);
        Assert.False(page.Map().Drawn.Route);
        Assert.True(page.Map().Drawn.You);

        using var frame = window.CaptureRenderedFrame()!;
        frame.SaveCapture("galaxy-map-no-travels.png");
    }

    [AvaloniaFact]
    public void BeforeTheBackfillFinishesThePageSaysEarlierJournalsAreBeingRead()
    {
        var game = Played(folded: false);
        var (_, _, page) = InWindow(game);

        Assert.Contains(GalaxyMapPage.Reading, page.Lines());

        game.Travel.FoldHistory([]);

        Assert.True(page.Tick());
        Assert.Contains("120 jumps to 123 systems", page.Lines());
    }

    [AvaloniaFact]
    public void ARangeWithNoJumpsSaysSo()
    {
        var game = new Game();
        game.Travel.Fold(Career().Take(20));
        game.Travel.FoldHistory([]);
        var (_, _, page) = InWindow(game);

        Option(page.Range(), "30 days").IsChecked = true;
        Dispatcher.UIThread.RunJobs();
        Assert.Contains("No jumps in the last 30 days.", page.Lines());

        Option(page.Range(), "1 year").IsChecked = true;
        Dispatcher.UIThread.RunJobs();
        Assert.Contains("No jumps in the last year.", page.Lines());
    }

    [AvaloniaFact]
    public void TheClosestAndWidestZoomDisableTheirButton()
    {
        var (_, _, page) = InWindow(Played());

        Tile(page, "Zoom in").RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Assert.Equal(100, page.Map().Viewport.LightYearsAcross);
        Assert.False(Tile(page, "Zoom in").IsEnabled);
        Assert.True(Tile(page, "Zoom out").IsEnabled);

        Option(page.Framing(), "Galaxy").IsChecked = true;
        Dispatcher.UIThread.RunJobs();
        Assert.True(Tile(page, "Zoom in").IsEnabled);
        Assert.False(Tile(page, "Zoom out").IsEnabled);
    }

    [Fact]
    public void RegionNamesWrapAtFourteenCharacters()
    {
        Assert.Equal(["OUTER ORION", "SPUR"], GalaxyMapView.Wrap("OUTER ORION SPUR", 14));
        Assert.Equal(["GALACTIC", "CENTRE"], GalaxyMapView.Wrap("GALACTIC CENTRE", 14));
        Assert.Equal(["ELYSIAN SHORE"], GalaxyMapView.Wrap("ELYSIAN SHORE", 14));
    }

    [Fact]
    public void TheScaleBarIsAQuarterOfTheView()
    {
        Assert.Equal("100 LY", GalaxyMapView.ScaleWords(400));
        Assert.Equal("25,600 LY", GalaxyMapView.ScaleWords(102_400));
    }
    private static string HopFour()
    {
        var down = 18 * 4;
        var up = (14 * 4) + (8 * Math.Sin(4));

        return Math.Sqrt((down * down) + (up * up)).ToString("N1", CultureInfo.CurrentCulture);
    }

    /// <summary>Where the fixtures put <paramref name="system"/>: the route's hops, the career's bubble wander and the nearby search's stars.</summary>
    private static StarPosition Position(string system)
    {
        if (string.Equals(system, "Wregoe TC-X b29-0", StringComparison.OrdinalIgnoreCase))
        {
            return Wregoe;
        }

        var number = int.Parse(system[(system.LastIndexOf(' ') + 1)..], CultureInfo.InvariantCulture);

        return system.StartsWith("Hop ", StringComparison.Ordinal)
            ? new StarPosition(Wregoe.X - (number * 18), Wregoe.Y, Wregoe.Z + (number * 14) + (8 * Math.Sin(number)))
            : system.StartsWith("Bubble ", StringComparison.Ordinal)
                ? new StarPosition(80 * Math.Sin(number / 3.0), 0, 60 * Math.Cos(number / 4.0))
                : Spansh.NearAt(number);
    }

    private static Point MapPoint(GalaxyMapPage page, string system) => page.Map().Projected(Position(system));

    /// <summary>
    /// The kind words the strip names for <paramref name="system"/> after a tap on <paramref name="at"/> with Travels off, so the
    /// tap selects a visited system only through a mark drawn there; none when it selects another. Starts and leaves nothing selected.
    /// </summary>
    internal static IReadOnlyList<string> MarkedAt(GalaxyMapPage page, string system, StarPosition at)
    {
        var travels = Box(page, "Travels");
        var wasOn = travels.IsChecked;

        page.Map().Clear();
        travels.IsChecked = false;
        Dispatcher.UIThread.RunJobs();

        var picked = page.Map().TapAt(page.Map().Projected(at));
        IReadOnlyList<string> kinds = string.Equals(picked?.Name, system, StringComparison.OrdinalIgnoreCase)
            ? [.. page.StripKinds().Select(kind => kind[..kind.IndexOf(':', StringComparison.Ordinal)])]
            : [];

        page.Map().Clear();
        travels.IsChecked = wasOn;
        Dispatcher.UIThread.RunJobs();

        return kinds;
    }

    private static IReadOnlyList<string> MarkedAt(GalaxyMapPage page, string system) => MarkedAt(page, system, Position(system));

    /// <summary>The line about items the map could not place, or empty while there is none.</summary>
    private static string UnplacedLine(GalaxyMapPage page) =>
        page.Lines().SingleOrDefault(line => line.Contains(" in a system ", StringComparison.Ordinal) || line.Contains(" in systems ", StringComparison.Ordinal)) ?? string.Empty;

    private static void TapMapInWindow(Window window, GalaxyMapPage page, Point at)
    {
        var inWindow = page.Map().TranslatePoint(at, window)!.Value;
        window.MouseDown(inWindow, Avalonia.Input.MouseButton.Left);
        window.MouseUp(inWindow, Avalonia.Input.MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    private static bool TapMapOnPanel(OffscreenSurface surface, PanelView panel, GalaxyMapPage page, Point at)
    {
        var pressed = surface.Click(page.Map().TranslatePoint(at, panel)!.Value);
        surface.Render();

        return pressed;
    }

    [AvaloniaFact]
    public void ATapOnAStarInTheWindowSelectsItAndATapOnNothingClearsIt()
    {
        var (window, _, page) = InWindow(Played());

        Assert.False(page.StripShown());

        TapMapInWindow(window, page, MapPoint(page, "Hop 4"));

        Assert.True(page.StripShown());
        Assert.Equal("HOP 4", page.StripName());
        Assert.Equal($"{HopFour()} LY away · {GalaxyMapPage.NotVisited}", page.StripFacts());
        Assert.Equal("Hop 4", page.Map().Selected!.Name);

        using (var selected = window.CaptureRenderedFrame()!)
        {
            selected.SaveCapture("galaxy-map-window-selected.png");
        }

        TapMapInWindow(window, page, MapPoint(page, "Hop 4") + new Point(0, 60));
        Assert.False(page.StripShown());
        Assert.Null(page.Map().Selected);

        TapMapInWindow(window, page, MapPoint(page, "Wregoe TC-X b29-0"));
        Assert.Equal("WREGOE TC-X B29-0", page.StripName());
        Assert.StartsWith($"{GalaxyMapPage.YouAreHere} · arrived once, last ", page.StripFacts());
    }

    [AvaloniaFact]
    public void ATapOnAStarOnTheBigPanelSelectsItAndItsButtonsWorkByOneTap()
    {
        var game = Played();
        var (surface, panel, page) = OnThePanel(game);

        using (surface)
        {
            Assert.True(TapMapOnPanel(surface, panel, page, MapPoint(page, "Hop 4")));
            Assert.True(page.StripShown());
            Assert.Equal($"{HopFour()} LY away · {GalaxyMapPage.NotVisited}", page.StripFacts());
            Assert.Equal(TypeScale.MinimumTarget, Tile(page, GalaxyMapPage.CentreHere).Bounds.Height);
            Assert.Equal(TypeScale.MinimumTarget, Tile(page, GalaxyMapPage.Bookmark).Bounds.Height);

            surface.Render().SaveCapture("galaxy-map-panel-selected.png");

            var star = page.Map().Selected!.At;
            var across = page.Map().Viewport.LightYearsAcross;

            Assert.True(Tap(surface, panel, Tile(page, GalaxyMapPage.CentreHere)));
            Assert.Equal(star.X, page.Map().Viewport.CentreX, 6);
            Assert.Equal(star.Z, page.Map().Viewport.CentreZ, 6);
            Assert.Equal(across, page.Map().Viewport.LightYearsAcross);
            Assert.True(page.StripShown());

            Assert.True(Tap(surface, panel, Tile(page, GalaxyMapPage.Bookmark)));
            Assert.Equal("Bookmarked Hop 4.", page.StripReply());

            Assert.True(Tap(surface, panel, Tile(page, GalaxyMapPage.Bookmark)));
            Assert.Equal("Hop 4 is already bookmarked under that name. The Bookmarks page renames it.", page.StripReply());

            surface.Render().SaveCapture("galaxy-map-panel-bookmarked.png");

            Assert.Equal(TypeScale.MinimumTarget, page.Strip().Bounds.Height);

            var top = page.TranslatePoint(default, panel)!.Value.Y;
            var lowest = page.GetVisualDescendants().OfType<Control>()
                .Where(control => control.GetSelfAndVisualAncestors().TakeWhile(visual => visual != page).All(visual => visual.IsVisible) && control.Opacity > 0 && control.Bounds.Height > 0)
                .Max(control => control.TranslatePoint(new Point(0, control.Bounds.Height), panel)!.Value.Y);
            Assert.True(lowest <= top + page.Bounds.Height, $"The page starts at {top}, has {page.Bounds.Height} and draws down to {lowest}.");

            Assert.True(Tap(surface, panel, Tile(page, GalaxyMapPage.ClearSelection)));
            Assert.False(page.StripShown());
            Assert.Null(page.Map().Selected);

            Assert.True(TapMapOnPanel(surface, panel, page, MapPoint(page, "Hop 4") + new Point(20, -20)));
            Assert.Equal("Hop 4", page.Map().Selected!.Name);

            Assert.True(TapMapOnPanel(surface, panel, page, new Point(page.Map().Bounds.Width / 2, 8)));
            Assert.False(page.StripShown());
        }
    }

    [AvaloniaFact]
    public void ASelectionSurvivesARedrawAndALayerSwitchedOffAndLosesOnlyItsBrackets()
    {
        var (window, _, page) = InWindow(Played());

        TapMapInWindow(window, page, MapPoint(page, "Hop 4"));
        page.Refresh();

        Assert.True(page.StripShown());
        Assert.Equal("Hop 4", page.Map().Selected!.Name);

        Box(page, "Route").IsChecked = false;
        Dispatcher.UIThread.RunJobs();

        Assert.True(page.StripShown());
        Assert.Equal("Hop 4", page.Map().Selected!.Name);

        Box(page, "Route").IsChecked = true;
        Option(page.Framing(), "Galaxy").IsChecked = true;
        Dispatcher.UIThread.RunJobs();

        Assert.True(page.StripShown());

        Tile(page, GalaxyMapPage.ClearSelection).RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Assert.False(page.StripShown());

        Option(page.Framing(), "Here").IsChecked = true;
        Box(page, "Route").IsChecked = false;
        Dispatcher.UIThread.RunJobs();

        Assert.NotEqual("Hop 4", page.Map().SelectsAt(Position("Hop 4")));
    }

    private const string Bubble5 = "Bubble 5";
    private const string Bubble9 = "Bubble 9";
    private const string Bubble12 = "Bubble 12";

    /// <summary>A bookmark, the carrier and two stored ships in visited systems, and one of each in a system never visited.</summary>
    internal static Game Keeping()
    {
        var game = Played();

        game.Bookmarks.Add("F1", "Near the bar", Bubble5, Now);
        game.Bookmarks.Add("F1", "Lost cause", "Nowhere Known", Now);

        foreach (var line in new[]
        {
            """{"timestamp":"2026-10-21T11:00:00Z","event":"CarrierStats","CarrierID":3715429376,"CarrierType":"FleetCarrier","Callsign":"BNH-T2F","Name":"Sacred Fire","FuelLevel":792}""",
            """{"timestamp":"2026-10-21T11:00:01Z","event":"CarrierLocation","CarrierType":"FleetCarrier","CarrierID":3715429376,"StarSystem":"Bubble 9","SystemAddress":1009,"BodyID":0}""",
            """{"timestamp":"2026-10-21T11:01:00Z","event":"StoredShips","StarSystem":"Wregoe TC-X b29-0","StationName":"Home Base","ShipsHere":[],"ShipsRemote":[{"ShipID":12,"ShipType":"cobramkv","ShipType_Localised":"Cobra Mk V","Name":"Reaper","Value":1,"StarSystem":"Bubble 12"},{"ShipID":13,"ShipType":"python","ShipType_Localised":"Python","Value":1,"StarSystem":"Bubble 12"},{"ShipID":14,"ShipType":"anaconda","ShipType_Localised":"Anaconda","Name":"Big Slow","Value":1,"StarSystem":"Nowhere Known"}]}""",
        })
        {
            game.Commander.Apply(Event(line));
        }

        return game;
    }

    internal static Engineer BubbleEngineer() => EngineerDirectory.All
        .Where(engineer => engineer.Position is not null && engineer.System is not null)
        .MinBy(engineer => engineer.Position!.Value.DistanceTo(StarPosition.Origin))!;

    private static void KeepCarrierIn(Game game, string system)
    {
        game.Commander.Apply(Event("""{"timestamp":"2026-10-21T11:00:00Z","event":"CarrierStats","CarrierID":3715429376,"CarrierType":"FleetCarrier","Callsign":"BNH-T2F","Name":"Sacred Fire"}"""));
        game.Commander.Apply(Event("{\"timestamp\":\"2026-10-21T11:00:01Z\",\"event\":\"CarrierLocation\",\"CarrierType\":\"FleetCarrier\",\"CarrierID\":3715429376,\"StarSystem\":\"" + system + "\",\"SystemAddress\":1009,\"BodyID\":0}"));
    }

    [AvaloniaFact]
    public void ABookmarkTheCarrierAndStoredShipsInVisitedSystemsAreDrawnAndSelectableInTheWindow()
    {
        var (window, _, page) = InWindow(Keeping());

        Box(page, "Travels").IsChecked = false;
        Dispatcher.UIThread.RunJobs();

        TapMapInWindow(window, page, MapPoint(page, Bubble5));

        Assert.Equal(Bubble5.ToUpperInvariant(), page.StripName());
        Assert.Equal(["BOOKMARK: Near the bar"], page.StripKinds());

        TapMapInWindow(window, page, MapPoint(page, Bubble9));

        Assert.Equal(Bubble9.ToUpperInvariant(), page.StripName());
        Assert.Equal(["YOUR CARRIER: BNH-T2F"], page.StripKinds());

        TapMapInWindow(window, page, MapPoint(page, Bubble12));

        Assert.Equal(["STORED SHIPS: Reaper and Python"], page.StripKinds());

        Box(page, "Travels").IsChecked = true;
        Dispatcher.UIThread.RunJobs();

        using var frame = window.CaptureRenderedFrame()!;
        frame.SaveCapture("galaxy-map-window-markers.png");
    }

    [AvaloniaFact]
    public void TheMarkersAreDrawnAndSelectableOnTheBigPanel()
    {
        var (surface, panel, page) = OnThePanel(Keeping());

        using (surface)
        {
            surface.Render().SaveCapture("galaxy-map-panel-markers.png");

            Assert.True(Tap(surface, panel, Box(page, "Travels")));
            Assert.True(TapMapOnPanel(surface, panel, page, MapPoint(page, Bubble9)));
            Assert.Equal(["YOUR CARRIER: BNH-T2F"], page.StripKinds());

            Assert.True(TapMapOnPanel(surface, panel, page, MapPoint(page, Bubble12)));
            Assert.Equal(["STORED SHIPS: Reaper and Python"], page.StripKinds());

            Assert.True(TapMapOnPanel(surface, panel, page, MapPoint(page, Bubble5)));
            Assert.Equal(Bubble5.ToUpperInvariant(), page.StripName());
            Assert.Equal(["BOOKMARK: Near the bar"], page.StripKinds());

            Assert.True(Tap(surface, panel, Box(page, "Travels")));
            Assert.Equal(Bubble5, page.Map().Selected!.Name);

            surface.Render().SaveCapture("galaxy-map-panel-markers-selected.png");
        }
    }

    [AvaloniaFact]
    public void ItemsInSystemsNeverVisitedAreNotDrawnAndTheCountLineSaysSo()
    {
        var (_, _, page) = InWindow(Keeping());

        Assert.Equal("1 bookmark and 1 stored ship are in systems you have not visited.", UnplacedLine(page));

        page.Switch("Bookmarks").IsChecked = false;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("1 stored ship is in a system you have not visited.", UnplacedLine(page));

        page.Switch("Ships").IsChecked = false;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(string.Empty, UnplacedLine(page));
    }

    [AvaloniaFact]
    public void TheCountLineNamesTheCarrierAndPluralsEachKind()
    {
        var game = Played();
        game.Bookmarks.Add("F1", "A", "Nowhere Known", Now);
        game.Bookmarks.Add("F1", "B", "Nowhere Else", Now);
        KeepCarrierIn(game, "Nowhere Known");
        game.Commander.Apply(Event("""{"timestamp":"2026-10-21T11:01:00Z","event":"StoredShips","StarSystem":"Sol","StationName":"X","ShipsHere":[],"ShipsRemote":[{"ShipID":14,"ShipType":"anaconda","Name":"Big Slow","Value":1,"StarSystem":"Nowhere Known"}]}"""));
        var (_, _, page) = InWindow(game);

        Assert.Equal("2 bookmarks, your carrier and 1 stored ship are in systems you have not visited.", UnplacedLine(page));

        page.Switch("Bookmarks").IsChecked = false;
        page.Switch("Ships").IsChecked = false;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("Your carrier is in a system you have not visited.", UnplacedLine(page));
    }

    [AvaloniaFact]
    public void EachSwitchHidesItsMarkers()
    {
        var (_, _, page) = InWindow(Keeping());

        foreach (var (word, system, box) in new[]
        {
            ("BOOKMARK", Bubble5, page.Switch("Bookmarks")),
            ("YOUR CARRIER", Bubble9, page.Switch("Carrier")),
            ("STORED SHIPS", Bubble12, page.Switch("Ships")),
        })
        {
            box.IsChecked = false;
            Dispatcher.UIThread.RunJobs();
            Assert.DoesNotContain(word, MarkedAt(page, system));

            box.IsChecked = true;
            Dispatcher.UIThread.RunJobs();
            Assert.Contains(word, MarkedAt(page, system));
        }

        var engineer = BubbleEngineer();
        page.Map().View(GalaxyViewport.Around(engineer.Position!.Value));

        Assert.Contains(MarkedAt(page, engineer.System!, engineer.Position!.Value), word => word.StartsWith("ENGINEER", StringComparison.Ordinal));

        page.Switch("Engineers").IsChecked = false;
        Dispatcher.UIThread.RunJobs();
        Assert.DoesNotContain(MarkedAt(page, engineer.System!, engineer.Position!.Value), word => word.StartsWith("ENGINEER", StringComparison.Ordinal));
    }

    [AvaloniaFact]
    public void EngineersDrawAtSixThousandFourHundredLightYearsAndCloserAndTheLegendSaysSo()
    {
        var (_, _, page) = InWindow(Keeping());
        var engineer = BubbleEngineer();

        page.Map().View(GalaxyViewport.Around(engineer.Position!.Value) with { LightYearsAcross = 6_400 });
        Assert.Contains(MarkedAt(page, engineer.System!, engineer.Position!.Value), word => word.StartsWith("ENGINEER", StringComparison.Ordinal));
        Assert.False(page.Map().Drawn.EngineersHidden);

        page.Map().View(page.Map().Viewport.ZoomOut());
        Assert.True(page.Map().Drawn.EngineersHidden);
    }

    [Fact]
    public void WiderThanSixThousandFourHundredLightYearsTheLayoutDropsEngineersAndKeepsOtherMarks()
    {
        var engineer = new StarPosition(100, 0, 100);
        var carrier = new StarPosition(-200, 0, 300);
        var scene = GalaxyMapScene.Empty with
        {
            Marks =
            [
                new GalaxyMapMark(GalaxyMapMarkKind.Engineer, "Workshop", engineer, ["Someone"]),
                new GalaxyMapMark(GalaxyMapMarkKind.Carrier, "Parked", carrier, ["BNH-T2F"]),
            ],
        };
        var size = new Size(600, 600);

        var close = GalaxyMapLayout.Of(scene, GalaxyViewport.Around(engineer) with { LightYearsAcross = 6_400 }, size);
        var wide = GalaxyMapLayout.Of(scene, GalaxyViewport.Around(engineer) with { LightYearsAcross = 12_800 }, size);

        Assert.Equal([GalaxyMapMarkKind.Engineer, GalaxyMapMarkKind.Carrier], close.Marks.Select(mark => mark.Kind).Order());
        Assert.Equal([GalaxyMapMarkKind.Carrier], wide.Marks.Select(mark => mark.Kind));
        Assert.True(wide.Drawn.EngineersHidden);
        Assert.DoesNotContain(wide.Targets, target => target.Star.Name == "Workshop");
    }

    [AvaloniaFact]
    public void MarksInOneSystemAreOneRowAndOneTargetNamingEveryKind()
    {
        var game = Played();
        game.Bookmarks.Add("F1", "Here too", Bubble9, Now);
        KeepCarrierIn(game, Bubble9);
        var (window, _, page) = InWindow(game);

        Box(page, "Travels").IsChecked = false;
        Dispatcher.UIThread.RunJobs();

        TapMapInWindow(window, page, MapPoint(page, Bubble9) + new Point(-7, 0));

        Assert.Equal(["BOOKMARK: Here too", "YOUR CARRIER: BNH-T2F"], page.StripKinds());
    }

    [Fact]
    public void ARowOfMarksIsCentredOnItsSystemFourteenPixelsApartAndLiftedOffYou()
    {
        var at = new StarPosition(10, 0, 20);
        var marks = new[]
        {
            new GalaxyMapMark(GalaxyMapMarkKind.Carrier, "Busy", at, ["BNH-T2F"]),
            new GalaxyMapMark(GalaxyMapMarkKind.Bookmark, "Busy", at, ["Here too"]),
        };
        var view = GalaxyViewport.Around(at);
        var size = new Size(600, 600);

        var alone = GalaxyMapLayout.Of(GalaxyMapScene.Empty with { Marks = marks }, view, size);
        var withYou = GalaxyMapLayout.Of(GalaxyMapScene.Empty with { Marks = marks, Commander = at, Here = "Busy" }, view, size);

        var bookmark = alone.Marks.Single(mark => mark.Kind == GalaxyMapMarkKind.Bookmark).At;
        var carrier = alone.Marks.Single(mark => mark.Kind == GalaxyMapMarkKind.Carrier).At;

        Assert.Equal(14, carrier.X - bookmark.X, 6);
        Assert.Equal(bookmark.Y, carrier.Y, 6);
        Assert.Equal(300, (bookmark.X + carrier.X) / 2, 6);
        Assert.Equal(300, bookmark.Y, 6);
        Assert.Equal(300 - 22, withYou.Marks[0].At.Y, 6);
        Assert.Equal(2, alone.Targets.Count(target => target.Star.Name == "Busy"));
    }

    [AvaloniaFact]
    public void AnotherCommandersCarrierIsNotDrawnAndItsSwitchIsDisabled()
    {
        var game = Keeping();
        var (_, _, page) = InWindow(game);

        Assert.True(page.Switch("Carrier").IsEnabled);

        game.OffDuty = "Jameson";
        Assert.True(page.Tick());
        Dispatcher.UIThread.RunJobs();

        Assert.False(page.Switch("Carrier").IsEnabled);
        Assert.DoesNotContain("YOUR CARRIER", MarkedAt(page, Bubble9));
        Assert.Contains("BOOKMARK", MarkedAt(page, Bubble5));
    }

    [AvaloniaFact]
    public void ABookmarkMadeFromTheStripAppearsAtOnceAndTheReplyKeepsTheSecondLine()
    {
        var game = Played();
        var (window, _, page) = InWindow(game);

        TapMapInWindow(window, page, MapPoint(page, Bubble5));
        Assert.Empty(page.StripKinds());

        Tile(page, GalaxyMapPage.Bookmark).RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Assert.Equal($"Bookmarked {Bubble5}.", page.StripReply());
        Assert.Empty(page.StripKinds());
        Assert.Contains("BOOKMARK", MarkedAt(page, Bubble5));
    }

    /// <summary>Galaxy search as Spansh answers it: the reference and 99 systems within 25 ly of it, and positions for the systems it knows.</summary>
    internal sealed class Spansh : StubGalaxyService, IGalaxyService
    {
        private readonly List<string> _positions = [];
        private int _calls;
        private int _searches;

        public int Calls => Volatile.Read(ref _calls);

        public int Searches => Volatile.Read(ref _searches);

        public IReadOnlyList<string> PositionsAsked
        {
            get
            {
                lock (_positions)
                {
                    return [.. _positions];
                }
            }
        }

        public Dictionary<string, StarPosition> Known { get; } = new(StringComparer.OrdinalIgnoreCase);

        public bool Failing { get; set; }

        public Dictionary<string, string> OnlyNear { get; } = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>What a search centred on a point answers, nearest first.</summary>
        public IReadOnlyList<SystemSummary> NearestToPoint { get; set; } = [];

        /// <summary>Holds each search centred on a point until it is set; null answers at once.</summary>
        public TaskCompletionSource? PointHeld { get; set; }

        /// <summary>The searches centred on a point, in the order asked.</summary>
        public List<GalaxyQuery> PointSearches { get; } = [];

        public static string Near(int index) => $"Wregoe Near {index}";

        public static StarPosition NearAt(int index) => new(
            Wregoe.X + (25 * Math.Sqrt(index / 99.0) * Math.Cos(index * 2.4)),
            Wregoe.Y,
            Wregoe.Z + (25 * Math.Sqrt(index / 99.0) * Math.Sin(index * 2.4)));

        public override Task<GalaxySearchResult> SearchAsync(GalaxyQuery query, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _calls);
            Interlocked.Increment(ref _searches);

            if (query.ReferencePosition is not null)
            {
                return PointSearchAsync(query);
            }

            if (Failing || query.Criteria.Count > 0 || query.Size != GalaxyQuery.MaxSize)
            {
                throw new GalaxyUnavailableException("Not the nearby search.");
            }

            IReadOnlyList<SystemSummary> systems =
            [
                new SystemSummary { Name = query.ReferenceSystem!, Distance = 0, Position = Wregoe },
                .. Enumerable.Range(1, 99).Select(index => new SystemSummary { Name = Near(index), SystemAddress = 50_000 + index, Position = NearAt(index) }),
                .. OnlyNear.TryGetValue(query.ReferenceSystem!, out var only)
                    ? [new SystemSummary { Name = only, SystemAddress = 60_000, Position = new StarPosition(Wregoe.X + 1, Wregoe.Y, Wregoe.Z) }]
                    : Array.Empty<SystemSummary>(),
            ];

            return Task.FromResult(new GalaxySearchResult(query.ReferenceSystem, 100, systems));
        }

        private async Task<GalaxySearchResult> PointSearchAsync(GalaxyQuery query)
        {
            lock (PointSearches)
            {
                PointSearches.Add(query);
            }

            if (PointHeld is { } held)
            {
                await held.Task.ConfigureAwait(false);
            }

            return Failing
                ? throw new GalaxyUnavailableException("The galaxy search reported a server error.")
                : new GalaxySearchResult(null, NearestToPoint.Count, NearestToPoint);
        }

        public Task<StarPosition?> PositionAsync(string system, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _calls);

            lock (_positions)
            {
                _positions.Add(system);
            }

            return Failing
                ? throw new GalaxyUnavailableException("The galaxy search reported a server error.")
                : Task.FromResult(Known.TryGetValue(system, out var at) ? at : (StarPosition?)null);
        }

        public override Task<double?> DistanceAsync(string from, string to, CancellationToken cancellationToken) => Unexpected<double?>();

        public override Task<StationSearchResult> FindStationsAsync(StationQuery query, CancellationToken cancellationToken) => Unexpected<StationSearchResult>();

        public override Task<BodySearchResult> FindBodiesAsync(BodyQuery query, CancellationToken cancellationToken) => Unexpected<BodySearchResult>();

        public override Task<ColonisationScan> ScanForColonisationAsync(ColonisationQuery query, CancellationToken cancellationToken) => Unexpected<ColonisationScan>();

        public override Task<ColonisationScan> ScanSphereAsync(SystemSphere sphere, CancellationToken cancellationToken) => Unexpected<ColonisationScan>();

        public override Task<SystemBiology> SystemBiologyAsync(long systemAddress, CancellationToken cancellationToken) => Unexpected<SystemBiology>();

        public override Task<IReadOnlyList<BodySummary>> SystemBodiesAsync(long systemAddress, CancellationToken cancellationToken) => Unexpected<IReadOnlyList<BodySummary>>();

        public override Task<MissionStationScan> FindMissionStationsAsync(MissionStationQuery query, CancellationToken cancellationToken) => Unexpected<MissionStationScan>();

        private Task<T> Unexpected<T>()
        {
            Interlocked.Increment(ref _calls);

            throw new NotSupportedException();
        }
    }

    /// <summary>A game with galaxy search on, a bookmark in a never-visited system Spansh knows and one in a system it does not.</summary>
    private static Game Searching()
    {
        var game = Played();
        game.GalaxyOffered = true;
        game.Galaxy.Known["Nowhere Known"] = new StarPosition(Wregoe.X + 12, Wregoe.Y, Wregoe.Z - 9);
        game.Bookmarks.Add("F1", "Lost cause", "Nowhere Known", Now);
        game.Bookmarks.Add("F1", "Lost for good", "Nowhere Else", Now);

        return game;
    }

    private static readonly StarPosition NowhereKnown = new(Wregoe.X + 12, Wregoe.Y, Wregoe.Z - 9);

    /// <summary>
    /// Lets the page act on the game, waits until every bookmark's position and, where the page asks for one, the
    /// systems around the Commander have been answered and counted, then lets the page redraw from the tick.
    /// </summary>
    private static void Landed(GalaxyMapPage page, Game game)
    {
        page.Tick();
        Dispatcher.UIThread.RunJobs();

        var systems = game.Bookmarks.For("F1").Select(bookmark => bookmark.System).ToList();
        var here = game.Commander.Location.StarSystem!;
        var asksAround = game.OffDuty is null && !game.Galaxy.Failing && page.Switch("Unvisited").IsChecked == true;

        Assert.True(
            SpinWait.SpinUntil(
                () => systems.All(system => game.Lookups.PositionOf(system).State != GalaxyMapLookup.Waiting)
                    && (!asksAround || game.Lookups.Nearby(here).Count > 0)
                    && game.Lookups.Generation >= game.Galaxy.Calls,
                TimeSpan.FromSeconds(10)),
            "The galaxy search answers did not land.");

        page.Tick();
        Dispatcher.UIThread.RunJobs();
    }

    internal static GalaxyMapLayersMemory SavedLayers() =>
        new(new ViewStateStore(new AppPaths(@"C:\d47-galaxy-layers"), new MemoryFileSystem(), NullLogger<ViewStateStore>.Instance));

    [AvaloniaFact]
    public void WithNothingSavedAllEightLayersAreTickedAndTheRangeIsAll()
    {
        var game = Searching();
        game.Layers = SavedLayers();
        var (_, _, page) = InWindow(game);

        foreach (var kind in StarCharts.Default)
        {
            Assert.True(page.Switch(StarCharts.Info(kind).Title).IsChecked, StarCharts.Info(kind).Title);
        }

        Assert.DoesNotContain(page.GetVisualDescendants().OfType<CheckBox>(), box => Avalonia.Automation.AutomationProperties.GetName(box) == "Guardian beacons");

        Assert.Equal(2, page.Range().SelectedIndex);
    }

    [AvaloniaFact]
    public void UntickedLayersAndTheTravelsRangeAreKeptByTheNextPageBuilt()
    {
        var game = Played();
        game.Layers = SavedLayers();
        var (_, _, first) = InWindow(game);

        first.Switch("Engineers").IsChecked = false;
        first.Switch("Bookmarks").IsChecked = false;
        Option(first.Range(), "1 year").IsChecked = true;
        Dispatcher.UIThread.RunJobs();

        var (_, _, second) = InWindow(game);

        Assert.False(second.Switch("Engineers").IsChecked);
        Assert.False(second.Switch("Bookmarks").IsChecked);
        Assert.True(second.Switch("Travels").IsChecked);
        Assert.True(second.Switch("Carrier").IsChecked);
        Assert.Equal(1, second.Range().SelectedIndex);
    }

    [AvaloniaFact]
    public void UnvisitedTickedWhileGalaxySearchIsOffDrawsOnceSearchIsOnAndIsSavedAsTicked()
    {
        var game = Searching();
        game.GalaxyOffered = false;
        game.Layers = SavedLayers();
        var (_, _, page) = InWindow(game);

        Assert.False(page.Switch("Unvisited").IsEnabled);
        Assert.False(page.Switch("Unvisited").IsChecked);
        Assert.DoesNotContain(StarChartKind.Unvisited, game.Layers.Read().Unticked);

        game.GalaxyOffered = true;
        var (_, _, opened) = InWindow(game);
        Landed(opened, game);

        Assert.True(opened.Switch("Unvisited").IsChecked);
        Assert.True(opened.Map().Drawn.Unvisited);
    }

    [AvaloniaFact]
    public void AnUntickedUnvisitedIsKept()
    {
        var game = Searching();
        game.Layers = SavedLayers();
        var (_, _, first) = InWindow(game);
        Landed(first, game);

        first.Switch("Unvisited").IsChecked = false;
        Dispatcher.UIThread.RunJobs();

        var (_, _, second) = InWindow(game);
        Landed(second, game);

        Assert.False(second.Switch("Unvisited").IsChecked);
        Assert.False(second.Map().Drawn.Unvisited);
    }

    [AvaloniaFact]
    public void WithGalaxySearchOnTheWindowDrawsUnvisitedStarsAndPlacesABookmarkInASystemNeverVisited()
    {
        var game = Searching();
        var (window, _, page) = InWindow(game);

        Landed(page, game);

        Assert.True(page.Map().Drawn.Unvisited);
        Assert.Equal(Spansh.Near(1), page.Map().SelectsAt(Spansh.NearAt(1)));
        Assert.Equal(Spansh.Near(99), page.Map().SelectsAt(Spansh.NearAt(99)));
        Assert.Contains("BOOKMARK", MarkedAt(page, "Nowhere Known", NowhereKnown));
        Assert.True(page.Switch("Unvisited").IsEnabled);
        Assert.True(page.Switch("Unvisited").IsChecked);
        Assert.Equal("1 bookmark is in a system galaxy search does not know.", UnplacedLine(page));
        Assert.Equal(["Nowhere Else", "Nowhere Known"], game.Galaxy.PositionsAsked.Order(StringComparer.Ordinal));

        using var frame = window.CaptureRenderedFrame()!;
        frame.SaveCapture("galaxy-map-window-unvisited.png");
    }

    [AvaloniaFact]
    public void WithGalaxySearchOnTheBigPanelDrawsUnvisitedStarsAndPlacesABookmarkInASystemNeverVisited()
    {
        var game = Searching();
        var (surface, panel, page) = OnThePanel(game);

        using (surface)
        {
            Landed(page, game);
            surface.Render();

            Assert.True(page.Map().Drawn.Unvisited);

            Assert.True(TapMapOnPanel(surface, panel, page, page.Map().Projected(Spansh.NearAt(50))));
            Assert.Equal(Spansh.Near(50), page.Map().Selected?.Name);

            Assert.True(TapMapOnPanel(surface, panel, page, page.Map().Projected(NowhereKnown)));
            Assert.Equal("Nowhere Known", page.Map().Selected?.Name);
            Assert.Equal(["BOOKMARK: Lost cause"], page.StripKinds());

            Assert.True(Tap(surface, panel, Tile(page, GalaxyMapPage.ClearSelection)));
            Assert.True(page.Switch("Unvisited").Bounds.Bottom <= GalaxyMapPage.PanelMapHeight);

            surface.Render().SaveCapture("galaxy-map-panel-unvisited.png");
        }
    }

    [Fact]
    public void TheCommandersOwnSystemIsNotDrawnAsUnvisited()
    {
        var game = Played();
        var fid = game.Commander.Identity.FrontierId;
        IReadOnlyList<SystemSummary> nearby =
        [
            new SystemSummary { Name = "wregoe tc-x b29-0", Position = Wregoe },
            new SystemSummary { Name = "Renamed Here", SystemAddress = game.Travel.Steps(fid)[^1].SystemAddress, Position = Wregoe },
            new SystemSummary { Name = Spansh.Near(1), SystemAddress = 50_001, Position = Spansh.NearAt(1) },
            new SystemSummary { Name = "No Position", SystemAddress = 50_002 },
        ];

        var unvisited = UnvisitedStars.Among(nearby, game.Travel.Steps(fid));

        Assert.Equal([Spansh.Near(1)], unvisited.Select(star => star.Name));
    }

    [AvaloniaFact]
    public void ATapOnAnUnvisitedStarSaysHowFarAwayItIsAndThatItIsNotVisited()
    {
        var game = Searching();
        var (window, _, page) = InWindow(game);

        Landed(page, game);
        TapMapInWindow(window, page, MapPoint(page, Spansh.Near(99)));

        var away = Spansh.NearAt(99).DistanceTo(Wregoe).ToString("N1", CultureInfo.CurrentCulture);

        Assert.Equal(Spansh.Near(99).ToUpperInvariant(), page.StripName());
        Assert.Equal($"{away} LY away · {GalaxyMapPage.NotVisited}", page.StripFacts());

        using var frame = window.CaptureRenderedFrame()!;
        frame.SaveCapture("galaxy-map-window-unvisited-selected.png");
    }

    [AvaloniaFact]
    public void UnvisitedStarsAreNotDrawnWiderThanSixThousandFourHundredLightYears()
    {
        var game = Searching();
        var (_, _, page) = InWindow(game);

        Landed(page, game);
        page.Map().View(GalaxyViewport.Around(Wregoe) with { LightYearsAcross = 6_400 });
        Assert.True(page.Map().Drawn.Unvisited);

        page.Map().View(page.Map().Viewport.ZoomOut());
        Assert.False(page.Map().Drawn.Unvisited);
        Assert.NotEqual(Spansh.Near(1), page.Map().SelectsAt(Spansh.NearAt(1)));
    }

    [AvaloniaFact]
    public void ReopeningThePageInTheSameSystemAsksForNothingAgain()
    {
        var game = Searching();
        var (_, panel, page) = InWindow(game);

        Landed(page, game);
        Assert.Equal(1, game.Galaxy.Searches);
        Assert.Equal(2, game.Galaxy.PositionsAsked.Count);

        Assert.True(panel.Nav.SelectRoot(PanelTab.Astrometrics, RoutingPages.PlanRoot));
        Dispatcher.UIThread.RunJobs();
        Assert.True(panel.Nav.SelectRoot(PanelTab.Astrometrics, RoutingPages.GalaxyMapRoot));
        Dispatcher.UIThread.RunJobs();

        var reopened = Page(panel);
        Landed(reopened, game);

        Assert.Equal(1, game.Galaxy.Searches);
        Assert.Equal(2, game.Galaxy.PositionsAsked.Count);
        Assert.True(reopened.Map().Drawn.Unvisited);
    }

    [AvaloniaFact]
    public void AnArrivalAsksAroundTheNewSystemOnce()
    {
        var game = Searching();
        var (_, _, page) = InWindow(game);

        Landed(page, game);
        game.Commander = Located("Hip 22460", new StarPosition(Wregoe.X - 144, Wregoe.Y, Wregoe.Z + 112));
        Landed(page, game);
        Landed(page, game);

        Assert.Equal(2, game.Galaxy.Searches);
    }

    [AvaloniaFact]
    public void AnArrivalDropsTheUnvisitedStarsAroundThePreviousSystemAndReturningBringsThemBackWithoutASearch()
    {
        var onlyBy = new StarPosition(Wregoe.X + 1, Wregoe.Y, Wregoe.Z);
        var game = Searching();
        game.Galaxy.OnlyNear["Wregoe TC-X b29-0"] = "Only By Wregoe";
        game.Galaxy.OnlyNear["Hip 22460"] = "Only By Hip";
        var (_, _, page) = InWindow(game);

        Landed(page, game);
        Assert.Equal("Only By Wregoe", page.Map().SelectsAt(onlyBy));
        Assert.NotEqual("Only By Hip", page.Map().SelectsAt(onlyBy));

        game.Commander = Located("Hip 22460", new StarPosition(Wregoe.X - 144, Wregoe.Y, Wregoe.Z + 112));
        Landed(page, game);
        Landed(page, game);

        Assert.Equal("Only By Hip", page.Map().SelectsAt(onlyBy));
        Assert.NotEqual("Only By Wregoe", page.Map().SelectsAt(onlyBy));
        Assert.Equal(2, game.Galaxy.Searches);

        game.Commander = Located("Wregoe TC-X b29-0", Wregoe);
        Landed(page, game);
        Landed(page, game);

        Assert.Equal("Only By Wregoe", page.Map().SelectsAt(onlyBy));
        Assert.NotEqual("Only By Hip", page.Map().SelectsAt(onlyBy));
        Assert.Equal(2, game.Galaxy.Searches);
    }

    [AvaloniaFact]
    public void UncheckingUnvisitedHidesTheStarsAndStopsTheNearbySearch()
    {
        var game = Searching();
        var (_, _, page) = InWindow(game);

        Landed(page, game);
        page.Switch("Unvisited").IsChecked = false;
        Dispatcher.UIThread.RunJobs();

        Assert.False(page.Map().Drawn.Unvisited);

        game.Commander = Located("Hip 22460", new StarPosition(Wregoe.X - 144, Wregoe.Y, Wregoe.Z + 112));
        Landed(page, game);

        Assert.Equal(1, game.Galaxy.Searches);
        Assert.False(page.Switch("Unvisited").IsChecked);

        page.Switch("Unvisited").IsChecked = true;
        Landed(page, game);

        Assert.Equal(2, game.Galaxy.Searches);
    }

    [AvaloniaFact]
    public void AtMostTwentyFiveSystemsAreLookedUpPerOpening()
    {
        var game = Played();
        game.GalaxyOffered = true;

        foreach (var index in Enumerable.Range(1, 27))
        {
            var system = $"Far {index:00}";
            game.Bookmarks.Add("F1", system, system, Now);
            game.Galaxy.Known[system] = new StarPosition(Wregoe.X + index, Wregoe.Y, Wregoe.Z);
        }

        var (_, panel, page) = InWindow(game);

        Landed(page, game);

        Assert.Equal(25, game.Galaxy.PositionsAsked.Count);
        Assert.Equal("2 bookmarks are in systems not looked up yet. Open the map again to look them up.", UnplacedLine(page));

        Assert.True(panel.Nav.SelectRoot(PanelTab.Astrometrics, RoutingPages.PlanRoot));
        Dispatcher.UIThread.RunJobs();
        Assert.True(panel.Nav.SelectRoot(PanelTab.Astrometrics, RoutingPages.GalaxyMapRoot));
        Dispatcher.UIThread.RunJobs();

        var reopened = Page(panel);
        Landed(reopened, game);

        Assert.Equal(27, game.Galaxy.PositionsAsked.Count);
        Assert.Equal(string.Empty, UnplacedLine(reopened));
    }

    [AvaloniaFact]
    public void AFailedLookupLeavesTheItemCountedAsNotVisited()
    {
        var game = Searching();
        game.Galaxy.Failing = true;
        var (_, _, page) = InWindow(game);

        Landed(page, game);

        Assert.False(page.Map().Drawn.Unvisited);
        Assert.Equal("2 bookmarks are in systems you have not visited.", UnplacedLine(page));
    }

    [AvaloniaFact]
    public void AnotherCommanderShownSendsNoNearbySearchButTheirItemsArePlaced()
    {
        var game = Searching();
        game.OffDuty = "Jameson";
        var (_, _, page) = InWindow(game);

        Landed(page, game);

        Assert.Equal(0, game.Galaxy.Searches);
        Assert.False(page.Switch("Unvisited").IsEnabled);
        Assert.False(page.Map().Drawn.Unvisited);
        Assert.Equal(2, game.Galaxy.PositionsAsked.Count);
        Assert.Contains("BOOKMARK", MarkedAt(page, "Nowhere Known", NowhereKnown));
    }
}
