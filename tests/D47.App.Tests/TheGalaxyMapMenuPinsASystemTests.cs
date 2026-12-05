using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D47.App.Controls;
using D47.App.Panel;
using D47.Core;
using D47.Core.Configuration;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using static D47.App.Tests.TheGalaxyMapDrawsWhereTheCommanderHasBeenTests;

namespace D47.App.Tests;

/// <summary>A right-click on the Galaxy map in the window opens a menu whose Pin here pins a system, and whose Remove pin takes it off (#2788).</summary>
public class TheGalaxyMapMenuPinsASystemTests
{
    private static readonly StarPosition Wregoe = new(-40.6, 37.2, 75.3);

    private static readonly StarPosition Hop4 = new(Wregoe.X - 72, Wregoe.Y, Wregoe.Z + 56 + (8 * Math.Sin(4)));

    private static readonly SystemSummary Nearest = new() { Name = "Pyrie Eurk AA-A h12", SystemAddress = 7_267_487_769, Position = new StarPosition(110.5, -14.25, 160.75) };

    /// <summary>A point in the map's top right, where nothing is drawn.</summary>
    private static Point Empty(GalaxyMapView map) => new(map.Bounds.Width - 60, 60);

    [AvaloniaFact]
    public void PinHereOnEmptyMapPinsTheSystemNearestThePlanePointAndSelectsIt()
    {
        var game = Played();
        game.GalaxyOffered = true;
        game.Galaxy.NearestToPoint = [Nearest];
        var (window, _, page) = InWindow(game);
        var map = page.Map();
        var at = Empty(map);
        var plane = map.Viewport.OnPlane(at.X, at.Y, map.Bounds.Width, map.Bounds.Height);

        Assert.Null(map.Under(at).Star);
        Assert.DoesNotContain(page.GetVisualDescendants().OfType<CheckBox>(), box => AutomationProperties.GetName(box) == "Pins");

        RightClick(map, at);

        Assert.Equal(["ON THE GALACTIC PLANE"], Head(page));
        Assert.True(Row(page, GalaxyMapPage.PinHere).IsEnabled);
        Assert.Null(Reason(page, GalaxyMapPage.PinHere));
        Assert.Equal(plane, map.PlanePoint);

        // The disabled Bookmark row's reason line widens the menu (#2800).
        Assert.Equal(GalaxyMapPage.NoSystemToBookmarkReason, Reason(page, GalaxyMapPage.Bookmark));
        Assert.Equal(new Thickness(at.X - GalaxyMapPage.MenuWidthWithReason, at.Y, 0, 0), Menu(page).Margin);

        Press(window, Row(page, GalaxyMapPage.PinHere));
        Until(() => game.Pins.For("F1").Count == 1 && map.Selected is not null);

        var pin = Assert.Single(game.Pins.For("F1"));
        Assert.Equal(Nearest.Name, pin.System);
        Assert.Equal(Nearest.SystemAddress, pin.SystemAddress);
        Assert.Equal(Nearest.Position, pin.At);

        var asked = Assert.Single(game.Galaxy.PointSearches);
        Assert.Equal(plane, asked.ReferencePosition);
        Assert.Null(asked.Sort);

        Assert.False(Menu(page).IsVisible);
        Assert.Null(map.PlanePoint);
        Assert.Equal(Nearest.Name, map.Selected!.Name);
        Assert.Contains("PIN: ", page.StripKinds());
        Assert.True(page.Switch("Pins").IsChecked);
        Assert.Contains(GalaxyMapMarkKind.Pin, map.Drawn.MarkKinds);
        Assert.Contains("PIN", page.LegendEntries());

        // Nine layers page the rail; the page shown holds Pins.
        Assert.True(page.Switch("Pins").IsVisible);
        Assert.Single(page.GetVisualDescendants().OfType<Button>(), button => AutomationProperties.GetName(button) == "Next layers");
    }

    [AvaloniaFact]
    public void PinHereOnADrawnSystemPinsThatSystemWithNoSearch()
    {
        var game = Played();
        var (window, _, page) = InWindow(game);
        var map = page.Map();
        var at = map.Projected(Hop4);

        RightClick(map, at);

        Assert.Equal(["HOP 4"], Head(page));
        Assert.Null(map.PlanePoint);

        Press(window, Row(page, GalaxyMapPage.PinHere));

        var pin = Assert.Single(game.Pins.For("F1"));
        Assert.Equal("Hop 4", pin.System);
        Assert.Equal(Hop4, pin.At);
        Assert.Empty(game.Galaxy.PointSearches);
        Assert.Equal("Hop 4", map.Selected!.Name);
        Assert.Contains("PIN: ", page.StripKinds());
    }

    [AvaloniaFact]
    public void RemovePinOnAPinDeletesItAtOnce()
    {
        var game = Played();
        var (window, _, page) = InWindow(game);
        var map = page.Map();

        RightClick(map, map.Projected(Hop4));
        Press(window, Row(page, GalaxyMapPage.PinHere));
        map.Clear();
        Dispatcher.UIThread.RunJobs();

        RightClick(map, map.Projected(Hop4));

        Assert.Equal(["PIN", "HOP 4"], Head(page));
        var remove = Row(page, GalaxyMapPage.RemovePin);
        Assert.Contains("destructive", remove.Classes);
        Assert.DoesNotContain(Rows(page), row => AutomationProperties.GetName(row) == GalaxyMapPage.PinHere);

        Press(window, remove);

        Assert.Empty(game.Pins.For("F1"));
        Assert.DoesNotContain(GalaxyMapMarkKind.Pin, map.Drawn.MarkKinds);
    }

    [AvaloniaFact]
    public void PinningASystemThatHasAPinAddsNothingAndSelectsIt()
    {
        var game = Played();
        game.GalaxyOffered = true;
        game.Galaxy.NearestToPoint = [Nearest];
        game.Pins.Add("F1", new Pin(Nearest.Name, Nearest.SystemAddress, Nearest.Position!.Value, DateTimeOffset.UnixEpoch));
        var (window, _, page) = InWindow(game);
        var map = page.Map();

        RightClick(map, Empty(map));
        Press(window, Row(page, GalaxyMapPage.PinHere));
        Until(() => map.Selected is not null);

        Assert.Single(game.Pins.For("F1"));
        Assert.Equal(Nearest.Name, map.Selected!.Name);
        Assert.Contains("PIN: ", page.StripKinds());
    }

    [AvaloniaFact]
    public void AFailedSearchAddsNoPinAndRetryAsksAgainForTheSamePoint()
    {
        var game = Played();
        game.GalaxyOffered = true;
        game.Galaxy.Failing = true;
        var (window, _, page) = InWindow(game);
        var map = page.Map();
        var at = Empty(map);
        var plane = map.Viewport.OnPlane(at.X, at.Y, map.Bounds.Width, map.Bounds.Height);

        RightClick(map, at);
        Press(window, Row(page, GalaxyMapPage.PinHere));
        Until(() => Shown(page, GalaxyMapPage.PinNotAdded));

        Assert.Empty(game.Pins.For("F1"));
        Assert.Equal(plane, map.PlanePoint);
        Assert.True(Shown(page, GalaxyMapPage.Retry));

        game.Galaxy.Failing = false;
        game.Galaxy.NearestToPoint = [Nearest];
        Press(window, Tile(page, GalaxyMapPage.Retry));
        Until(() => game.Pins.For("F1").Count == 1);

        Assert.Equal(2, game.Galaxy.PointSearches.Count);
        Assert.All(game.Galaxy.PointSearches, search => Assert.Equal(plane, search.ReferencePosition));
        Assert.False(Shown(page, GalaxyMapPage.PinNotAdded));
        Assert.Null(map.PlanePoint);
    }

    [AvaloniaFact]
    public void ASearchThatFindsNoSystemSaysSoAndTheClearTileTakesTheRowAndThePlanePointAway()
    {
        var game = Played();
        game.GalaxyOffered = true;
        var (window, _, page) = InWindow(game);
        var map = page.Map();

        RightClick(map, Empty(map));
        Press(window, Row(page, GalaxyMapPage.PinHere));
        Until(() => page.Lines().Contains(GalaxyMapPage.NoSystemNear));

        Assert.Empty(game.Pins.For("F1"));
        Assert.NotNull(map.PlanePoint);

        Press(window, Tile(page, GalaxyMapPage.ClearPinRowName));

        Assert.DoesNotContain(GalaxyMapPage.NoSystemNear, page.Lines());
        Assert.Null(map.PlanePoint);
    }

    [AvaloniaFact]
    public void PinHereWaitsWhileTheLastSearchRuns()
    {
        var game = Played();
        game.GalaxyOffered = true;
        game.Galaxy.NearestToPoint = [Nearest];
        game.Galaxy.PointHeld = new TaskCompletionSource();
        var (window, _, page) = InWindow(game);
        var map = page.Map();
        var at = Empty(map);

        RightClick(map, at);
        Press(window, Row(page, GalaxyMapPage.PinHere));
        Until(() => page.GetVisualDescendants().OfType<WaitingState>().Any(wait => wait.IsEffectivelyVisible));

        Assert.NotNull(map.PlanePoint);

        RightClick(map, at - new Point(80, 0));

        Assert.False(Row(page, GalaxyMapPage.PinHere).IsEnabled);
        Assert.Equal(GalaxyMapPage.StillSearchingReason, Reason(page, GalaxyMapPage.PinHere));
        Assert.Equal(GalaxyMapPage.MenuWidthWithReason, Menu(page).Width);

        game.Galaxy.PointHeld.SetResult();
        Until(() => game.Pins.For("F1").Count == 1);
    }

    [AvaloniaFact]
    public void PinHereIsDisabledAndSaysWhyWhenThereIsNothingToPin()
    {
        var game = Played();
        var (_, _, page) = InWindow(game);
        var map = page.Map();

        RightClick(map, Empty(map));
        Assert.Equal(GalaxyMapPage.NoSearchReason, Reason(page, GalaxyMapPage.PinHere));
        Assert.False(Row(page, GalaxyMapPage.PinHere).IsEnabled);

        map.View(map.Viewport with { Tilt = 90 });
        Dispatcher.UIThread.RunJobs();
        RightClick(map, Empty(map));
        Assert.Equal(["NO POINT ON THE PLANE"], Head(page));
        Assert.Equal(GalaxyMapPage.EdgeOnReason, Reason(page, GalaxyMapPage.PinHere));
        Assert.Null(map.PlanePoint);

        RightClick(map, map.Projected(Hop4));
        Assert.Equal(["HOP 4"], Head(page));
        Assert.False(Row(page, GalaxyMapPage.PinHere).IsEnabled);
        Assert.Equal(GalaxyMapPage.EdgeOnReason, Reason(page, GalaxyMapPage.PinHere));

        map.View(GalaxyViewport.WholeGalaxy);
        Dispatcher.UIThread.RunJobs();
        RightClick(map, new Point(4, map.Bounds.Height / 2));
        Assert.Equal(["OUTSIDE THE GALAXY"], Head(page));
        Assert.Equal(GalaxyMapPage.OutsideReason, Reason(page, GalaxyMapPage.PinHere));

        game.Commander = new CommanderGameState(new CommanderIdentity(string.Empty, string.Empty));
        game.GalaxyOffered = true;
        page.Refresh();
        RightClick(map, new Point(map.Bounds.Width / 2, map.Bounds.Height / 2));
        Assert.Equal(GalaxyMapPage.NoCommanderReason, Reason(page, GalaxyMapPage.PinHere));
    }

    [AvaloniaFact]
    public void TheMenuOpensLeftAndAboveThePointerNearTheMapsEdgesAndARightDragOpensNone()
    {
        var game = Played();
        var (window, _, page) = InWindow(game);
        var map = page.Map();
        var corner = new Point(map.Bounds.Width - 10, map.Bounds.Height - 10);

        RightClick(map, corner);

        var menu = Menu(page);
        Assert.Equal(new Thickness(corner.X - menu.Bounds.Width, corner.Y - menu.Bounds.Height, 0, 0), menu.Margin);

        window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        Dispatcher.UIThread.RunJobs();
        Assert.False(menu.IsVisible);

        var from = map.TranslatePoint(Empty(map), window)!.Value;
        window.MouseDown(from, MouseButton.Right);
        window.MouseMove(from - new Point(60, -40), RawInputModifiers.RightMouseButton);
        window.MouseUp(from - new Point(60, -40), MouseButton.Right);
        Dispatcher.UIThread.RunJobs();

        Assert.False(menu.IsVisible);
    }

    [AvaloniaFact]
    public void TheHeadsetDrawsPinsMadeInTheWindowAndHasNoMenu()
    {
        var game = Played();
        game.Layers = new GalaxyMapLayersMemory(new ViewStateStore(new AppPaths("memory"), new MemoryFileSystem(), NullLogger<ViewStateStore>.Instance));
        var (window, _, page) = InWindow(game);
        var (surface, _, headset) = OnThePanel(game);
        var map = page.Map();

        Assert.DoesNotContain(headset.GetVisualDescendants().OfType<Border>(), border => AutomationProperties.GetName(border) == GalaxyMapPage.MenuName);

        RightClick(map, map.Projected(Hop4));
        Press(window, Row(page, GalaxyMapPage.PinHere));
        surface.Render();

        Assert.True(headset.Switch("Pins").IsChecked);
        Assert.Contains(GalaxyMapMarkKind.Pin, headset.Map().Drawn.MarkKinds);
    }

    [AvaloniaFact]
    public void TheMenuThePlanePointTheRowAndThePinAreDrawnOverTheMap()
    {
        var game = Played();
        game.GalaxyOffered = true;
        game.Galaxy.Failing = true;
        var (window, _, page) = InWindow(game);
        var map = page.Map();
        var at = new Point(map.Bounds.Width - 300, 120);

        RightClick(map, at);
        Capture(window, "galaxy-map-menu-plane.png");

        map.View(map.Viewport with { Tilt = 90 });
        Dispatcher.UIThread.RunJobs();
        RightClick(map, at - new Point(40, 40));
        Assert.Equal(GalaxyMapPage.EdgeOnReason, Reason(page, GalaxyMapPage.PinHere));
        Capture(window, "galaxy-map-menu-edge-on.png");

        map.View(map.Viewport with { Tilt = 0 });
        Dispatcher.UIThread.RunJobs();
        window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        RightClick(map, at);
        Press(window, Row(page, GalaxyMapPage.PinHere));
        Until(() => Shown(page, GalaxyMapPage.PinNotAdded));
        Capture(window, "galaxy-map-pin-failed.png");

        Press(window, Tile(page, GalaxyMapPage.ClearPinRowName));
        RightClick(map, map.Projected(Hop4));
        Press(window, Row(page, GalaxyMapPage.PinHere));
        RightClick(map, map.Projected(Hop4));
        Capture(window, "galaxy-map-menu-on-a-pin.png");
    }

    private static void Capture(Window window, string name)
    {
        using var frame = window.CaptureRenderedFrame()!;
        frame.SaveCapture(name);
    }

    [AvaloniaFact]
    public void TheFirstPinKeepsTheLayersAnotherSurfaceSaved()
    {
        var game = Played();
        game.Layers = new GalaxyMapLayersMemory(new ViewStateStore(new AppPaths("memory"), new MemoryFileSystem(), NullLogger<ViewStateStore>.Instance));
        var (window, _, page) = InWindow(game);
        var (surface, _, headset) = OnThePanel(game);
        var map = page.Map();

        page.ChooseLayers([.. game.Layers.Read().OnMap, StarChartKind.Exobiology]);
        RightClick(map, map.Projected(Hop4));
        Press(window, Row(page, GalaxyMapPage.PinHere));
        surface.Render();

        var saved = game.Layers.Read();
        Assert.Contains(StarChartKind.Exobiology, saved.OnMap);
        Assert.True(saved.Ticked(StarChartKind.Pins));
        Assert.True(headset.Switch("Pins").IsChecked);
    }

    [AvaloniaFact]
    public void PinsAreDrawnAfterARestartWithoutAPositionLookup()
    {
        var game = Played();
        game.GalaxyOffered = true;
        game.Layers = new GalaxyMapLayersMemory(new ViewStateStore(new AppPaths("memory"), new MemoryFileSystem(), NullLogger<ViewStateStore>.Instance));
        var layers = game.Layers.Read();
        layers.Tick(StarChartKind.Pins, true);
        layers.Choose([.. layers.OnMap, StarChartKind.Pins]);
        game.Layers.Write(layers);
        game.Pins.Add("F1", new Pin("Hop 4 Far", null, Hop4 with { Y = 300 }, DateTimeOffset.UnixEpoch));

        var (_, _, page) = InWindow(game);

        Assert.Contains(GalaxyMapMarkKind.Pin, page.Map().Drawn.MarkKinds);
        Assert.DoesNotContain("Hop 4 Far", game.Galaxy.PositionsAsked);
    }

    internal static void RightClick(GalaxyMapView map, Point at)
    {
        var window = (Window)TopLevel.GetTopLevel(map)!;
        var inWindow = map.TranslatePoint(at, window)!.Value;

        window.MouseDown(inWindow, MouseButton.Right);
        window.MouseUp(inWindow, MouseButton.Right);
        Dispatcher.UIThread.RunJobs();
    }

    internal static void Press(Window window, Control control)
    {
        var centre = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window)!.Value;

        window.MouseDown(centre, MouseButton.Left);
        window.MouseUp(centre, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    internal static Border Menu(GalaxyMapPage page) =>
        page.GetVisualDescendants().OfType<Border>().Single(border => AutomationProperties.GetName(border) == GalaxyMapPage.MenuName);

    internal static IEnumerable<Button> Rows(GalaxyMapPage page) => Menu(page).GetVisualDescendants().OfType<Button>();

    internal static Button Row(GalaxyMapPage page, string label)
    {
        Assert.True(Menu(page).IsVisible);

        return Rows(page).Single(button => AutomationProperties.GetName(button) == label);
    }

    /// <summary>The head line's words, in order.</summary>
    internal static IReadOnlyList<string> Head(GalaxyMapPage page) =>
        [.. ((StackPanel)((StackPanel)Menu(page).Child!).Children[0]).Children.OfType<TextBlock>().Select(GalaxyMapOnScreen.Words)];

    /// <summary>The line under the row named <paramref name="label"/>, or null.</summary>
    internal static string? Reason(GalaxyMapPage page, string label)
    {
        var lines = ((StackPanel)Menu(page).Child!).Children;
        var row = lines.IndexOf(Row(page, label));

        return row + 1 < lines.Count && lines[row + 1] is TextBlock why ? GalaxyMapOnScreen.Words(why) : null;
    }

    private static Button Tile(GalaxyMapPage page, string name) =>
        page.GetVisualDescendants().OfType<Button>().Single(button => AutomationProperties.GetName(button) == name && button.IsEffectivelyVisible);

    private static bool Shown(GalaxyMapPage page, string name) =>
        page.GetVisualDescendants().OfType<Control>().Any(control => AutomationProperties.GetName(control) == name && control.IsEffectivelyVisible);

    internal static void Until(Func<bool> done)
    {
        var stop = DateTime.UtcNow.AddSeconds(10);

        while (!done() && DateTime.UtcNow < stop)
        {
            Dispatcher.UIThread.RunJobs();
            Thread.Sleep(5);
        }

        Dispatcher.UIThread.RunJobs();
        Assert.True(done());
    }
}
