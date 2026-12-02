using System.Globalization;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.TextFormatting;
using Avalonia.Platform;
using D47.App.Theming;
using D47.Core.Journal;
using D47.Core.Knowledge;

namespace D47.App.Panel;

/// <summary>A system the map can select.</summary>
public sealed record GalaxyMapStar(string Name, StarPosition At);

/// <summary>The kinds of marker the map draws beside the travels, in the order a row of them runs.</summary>
public enum GalaxyMapMarkKind
{
    Engineer,
    Bookmark,
    Pin,
    Carrier,
    Ships,
    GuardianBeacon,
    GuardianSite,
    FarmingSite,
    Mission,
    FirstDiscovery,
    Death,
    SystemResult,
    StationResult,
    BodyResult,
    SignalResult,
    OutfittingResult,
    RaresResult,
}

/// <summary>One kind of marker in one system, with the names the strip lists and an optional note after them; one mark is drawn however many names it holds.</summary>
public sealed record GalaxyMapMark(GalaxyMapMarkKind Kind, string System, StarPosition At, IReadOnlyList<string> Names, string? Note = null);

/// <summary>What the galaxy map draws; a null part is not drawn.</summary>
/// <param name="Reached">The index in <paramref name="Route"/> of the stop the Commander is on, or -1.</param>
/// <param name="Visited">The systems drawn as visited, by name; selectable while <paramref name="Travels"/> is drawn.</param>
/// <param name="Marks">
/// The markers to draw; engineers and first discoveries only while the view is <see cref="GalaxyMapView.DetailAcross"/>
/// across or less, a first discovery drawn wider as a Blue square in place of its visited square.
/// </param>
/// <param name="Unvisited">Systems the Commander has not visited, drawn and selectable while the view is <see cref="GalaxyMapView.DetailAcross"/> across or less.</param>
/// <param name="Exobiology">Whether each region's ground is filled by its step of <see cref="ExobiologyCatalogue.RegionSteps"/>; borders and names stay with <paramref name="Regions"/>.</param>
/// <param name="StarDensity">Whether the Estimated stars picture is drawn over the ground.</param>
/// <param name="ReportedSystems">Whether the Reported systems picture is drawn over the ground and the Estimated stars.</param>
public sealed record GalaxyMapScene(
    bool Regions,
    TravelPicture? Travels,
    IReadOnlyList<RouteMapStop>? Route,
    int Reached,
    StarPosition? Commander,
    string? Here,
    IReadOnlyList<GalaxyMapStar>? Visited = null,
    IReadOnlyList<GalaxyMapMark>? Marks = null,
    IReadOnlyList<GalaxyMapStar>? Unvisited = null,
    bool Exobiology = false,
    bool StarDensity = false,
    bool ReportedSystems = false)
{
    public static GalaxyMapScene Empty { get; } = new(true, null, null, -1, null, null);
}

/// <summary>What is under a point of the map: a drawn system, and whether that is a pin's mark; no system over empty map.</summary>
public sealed record GalaxyMapUnder(GalaxyMapStar? Star, bool Pin);

/// <summary>What the last rebuild put in view, for the legend under the map.</summary>
public sealed record GalaxyMapDrawn(
    bool Travels,
    bool Route,
    bool You,
    bool Start,
    bool Destination,
    bool StopsHidden,
    bool RegionNames,
    IReadOnlyList<RouteStar> Stars,
    bool EngineersHidden = false,
    bool Unvisited = false)
{
    /// <summary>The mark kinds with a mark drawn inside the view, in <see cref="GalaxyMapMarkKind"/> order.</summary>
    public IReadOnlyList<GalaxyMapMarkKind> MarkKinds { get; init; } = [];

    /// <summary>Whether a first discovery is drawn as a square inside the view.</summary>
    public bool DiscoveredSquares { get; init; }

    /// <summary>Whether the regions are filled by how many exobiology species are known in each.</summary>
    public bool Exobiology { get; init; }

    /// <summary>Whether the Estimated stars picture is drawn.</summary>
    public bool StarDensity { get; init; }

    /// <summary>Whether the Reported systems picture is drawn.</summary>
    public bool ReportedSystems { get; init; }

    public static GalaxyMapDrawn Nothing { get; } = new(false, false, false, false, false, false, false, []);
}

/// <summary>
/// The galaxy through a <see cref="GalaxyViewport"/> at its heading and tilt (#1406): Elite's regions on the plane, the
/// Commander's travels, the plotted route and the Commander. Geometry is rebuilt when the scene, the viewport or the size changes.
/// </summary>
/// <remarks>
/// On the desktop the wheel zooms one step, a left drag turns and tilts the map as the hull viewer's does, and a right
/// or middle drag pans. A left press and release at one point, on the desktop or the
/// big panel, selects the nearest system drawn whose centre is inside a <see cref="TapSide"/> px square
/// on the tap, or clears the selection. The selection stays while its system is not drawn. A right press and
/// release at one point on the desktop raises <see cref="MenuAsked"/>.
/// </remarks>
public sealed class GalaxyMapView : Control
{
    /// <summary>The widest view that draws route stops and system names, and the narrowest that draws region names.</summary>
    public const double DetailAcross = 6_400;

    public const double TapSide = 44;

    private const double NameOffset = 16;
    private const double EdgeMargin = 4;
    /// <summary>The side of a visited system's square.</summary>
    public const double VisitedSide = 3;
    private const double ScaleInset = 12;
    private const double DragStart = 4;
    private const double AngleBaseline = 20;
    private const double PlaneInset = 10;
    private const double PlaneGap = 6;
    private const double PlatePadAcross = 6;
    private const double PlatePadUp = 2;
    private const double BracketHalf = 12;
    private const double BracketLeg = 6;
    private const double BracketGap = 8;
    private const int RegionNameWrap = 14;
    private const double NameGap = 2;
    private const double BracketClear = 5;
    private const double CountGap = 9;

    private static readonly (double X, double Y)[] CrossHalo = [(-3, -7), (3, -7), (3, -3), (7, -3), (7, 3), (3, 3), (3, 7), (-3, 7), (-3, 3), (-7, 3), (-7, -3), (-3, -3)];
    private static readonly (double X, double Y)[] Cross = [(-1.5, -5.5), (1.5, -5.5), (1.5, -1.5), (5.5, -1.5), (5.5, 1.5), (1.5, 1.5), (1.5, 5.5), (-1.5, 5.5), (-1.5, 1.5), (-5.5, 1.5), (-5.5, -1.5), (-1.5, -1.5)];
    private static readonly (double X, double Y)[] RibbonHalo = [(-5.5, -7), (5.5, -7), (5.5, 8.5), (0, 4.5), (-5.5, 8.5)];
    private static readonly (double X, double Y)[] Ribbon = [(-4, -5.5), (4, -5.5), (4, 5.5), (0, 2), (-4, 5.5)];
    private static readonly (double X, double Y)[] TackHalo = [(-6, -8), (6, -8), (6, -2.5), (3, -2.5), (3, 0.5), (1.5, 8), (-1.5, 8), (-3, 0.5), (-3, -2.5), (-6, -2.5)];

    /// <summary>The pin's ink: a flat head on a shaft that ends in a point.</summary>
    internal static readonly (double X, double Y)[] Tack = [(-4.5, -6.5), (4.5, -6.5), (4.5, -4), (1.5, -4), (1.5, 0.5), (0, 6.5), (-1.5, 0.5), (-1.5, -4), (-4.5, -4)];
    private static readonly (double X, double Y)[] HullHalo = [(-8.5, -1.5), (-3.5, -1.5), (-3.5, -5.5), (3.5, -5.5), (3.5, -1.5), (8.5, -1.5), (8.5, 5.5), (-8.5, 5.5)];
    private static readonly (double X, double Y)[] Hull = [(-7, 0), (-2, 0), (-2, -4), (2, -4), (2, 0), (7, 0), (7, 4), (-7, 4)];
    private static readonly (double X, double Y)[] ChevronHalo = [(0, -8.5), (7.5, 6.5), (0, 3.8), (-7.5, 6.5)];
    private static readonly (double X, double Y)[] Chevron = [(0, -6), (5.5, 5), (0, 2), (-5.5, 5)];
    private static readonly (double X, double Y)[] PylonHalo = [(0, -9.6), (4.6, -5), (4.6, 7.6), (-4.6, 7.6), (-4.6, -5)];
    private static readonly (double X, double Y)[] Pylon = [(0, -7), (3, -4), (3, 6), (-3, 6), (-3, -4)];
    private static readonly (double X, double Y)[] TowerHalo = [(0, -9.6), (4.6, -5), (4.6, 1), (7.6, 1), (7.6, 7.6), (-7.6, 7.6), (-7.6, 1), (-4.6, 1), (-4.6, -5)];
    private static readonly (double X, double Y)[] Tower = [(0, -7), (3, -4), (3, 2.5), (6, 2.5), (6, 6), (-6, 6), (-6, 2.5), (-3, 2.5), (-3, -4)];
    private static readonly (double X, double Y)[] HexHalo = [(0, -7.2), (6.3, -3.6), (6.3, 3.6), (0, 7.2), (-6.3, 3.6), (-6.3, -3.6)];
    private static readonly (double X, double Y)[] FlagHalo = [(-6, -7.5), (-2, -7.5), (8.5, -2.5), (-1, 2.6), (-1, 7.5), (-6, 7.5)];
    private static readonly (double X, double Y)[] SparkHalo = [(0, -8), (2.8, -2.8), (8, 0), (2.8, 2.8), (0, 8), (-2.8, 2.8), (-8, 0), (-2.8, -2.8)];
    private static readonly (double X, double Y)[] Spark = [(0, -6), (1.6, -1.6), (6, 0), (1.6, 1.6), (0, 6), (-1.6, 1.6), (-6, 0), (-1.6, -1.6)];
    private static readonly (double X, double Y)[] CrossedHalo = [(-7.2, -4.3), (-4.3, -7.2), (0, -2.9), (4.3, -7.2), (7.2, -4.3), (2.9, 0), (7.2, 4.3), (4.3, 7.2), (0, 2.9), (-4.3, 7.2), (-7.2, 4.3), (-2.9, 0)];
    private static readonly (double X, double Y)[] Crossed = [(-5.5, -3.8), (-3.8, -5.5), (0, -1.7), (3.8, -5.5), (5.5, -3.8), (1.7, 0), (5.5, 3.8), (3.8, 5.5), (0, 1.7), (-3.8, 5.5), (-5.5, 3.8), (-1.7, 0)];
    private static readonly (double X, double Y)[] Flag = [(-4.5, -6), (-2.5, -6), (5.5, -2.5), (-2.5, 1), (-2.5, 6), (-4.5, 6)];
    private static readonly (double X, double Y)[] Hex = [(0, -5.5), (4.8, -2.75), (4.8, 2.75), (0, 5.5), (-4.8, 2.75), (-4.8, -2.75)];
    private static readonly (double X, double Y)[] Triangle = [(0, -5), (5.5, 4.5), (-5.5, 4.5)];
    private static readonly (double X, double Y)[] Box = [(-6, -4), (6, -4), (6, 4), (-6, 4)];
    private static readonly (double X, double Y)[] Slot = [(-3, -0.75), (3, -0.75), (3, 0.75), (-3, 0.75)];
    private static readonly (double X, double Y)[] Octagon = [(-2.2, -5.25), (2.2, -5.25), (5.25, -2.2), (5.25, 2.2), (2.2, 5.25), (-2.2, 5.25), (-5.25, 2.2), (-5.25, -2.2)];

    private static readonly (double X, double Y)[] SignalSquare = [(-1.5, -1.5), (1.5, -1.5), (1.5, 1.5), (-1.5, 1.5)];
    private static readonly (double X, double Y)[][] SignalAngles = [[(-3.5, -4), (-6.5, 0), (-3.5, 4)], [(3.5, -4), (6.5, 0), (3.5, 4)]];
    private static readonly (double X, double Y)[] Notched = [(-4.75, -4.75), (1.75, -4.75), (4.75, -1.75), (4.75, 4.75), (-4.75, 4.75)];
    private static readonly (double X, double Y)[] Gem = [(-3, -4.75), (3, -4.75), (5.5, -1.5), (0, 5.25), (-5.5, -1.5)];
    private static readonly (double X, double Y)[][] GemLine = [[(-5.5, -1.5), (5.5, -1.5)]];

    private const double HollowPen = 1.5;
    private const double HollowHalo = 4.5;

    /// <summary>The px past each side of the view a border is still drawn from; more than the pen's half width and its anti-aliasing.</summary>
    private const double BorderSlack = 2;

    private static (Color Colour, Color[]? Steps, WriteableBitmap Image)? _plainGround;
    private static (Color Colour, Color[]? Steps, WriteableBitmap Image)? _filledGround;
    private static readonly (Color Colour, WriteableBitmap Image)?[] _densityImages = new (Color, WriteableBitmap)?[2];
    private static IReadOnlyList<(int Id, string Name, StarPosition At)>? _regionNames;

    private GalaxyMapScene _scene = GalaxyMapScene.Empty;
    private GalaxyViewport _viewport = GalaxyViewport.WholeGalaxy;

    private StreamGeometry? _borders;
    private (double Heading, double Tilt, Rect Seen) _bordersFor;
    private StreamGeometry? _legs;
    private (double Heading, double Tilt) _legsFor;
    private StreamGeometry? _visited;
    private StreamGeometry? _unvisited;
    private StreamGeometry? _discovered;
    private readonly GalaxyMapPictures.Buffer _pictureBuffer = new();
    private readonly GalaxyMapSlab _starSlab = new(DensityGrid.EstimatedStars);
    private readonly GalaxyMapSlab _reportedSlab = new(DensityGrid.ReportedSystems);
    private GalaxyMapLayout _layout = GalaxyMapLayout.Empty;
    private Size _builtFor;
    private bool _stale = true;
    private GalaxyMapStar? _selected;
    private Point? _selectedAt;
    private bool _selectedDrawn;
    private bool _selectedVisited;
    private double _bottomInset;
    private double? _fitInset;
    private bool _fitEachAxis;

    private Point? _pressedAt;
    private MouseButton _pressedButton;
    private GalaxyViewport? _pressedView;
    private bool _dragging;
    private StarPosition? _planePoint;

    public GalaxyMapView()
    {
        ClipToBounds = true;
        Focusable = false;

        ResourcesChanged += (_, _) => InvalidateVisual();
        ActualThemeVariantChanged += (_, _) => InvalidateVisual();
    }

    /// <summary>Raised when the wheel or a drag moves the view.</summary>
    public event Action<GalaxyViewport>? ViewportChanged;

    /// <summary>Raised when a tap or <see cref="Clear"/> changes the selection.</summary>
    public event Action<GalaxyMapStar?>? Picked;

    /// <summary>Raised after each rebuild, with what is in view.</summary>
    public event Action<GalaxyMapDrawn>? Redrawn;

    /// <summary>Raised on the desktop when the right button is released where it was pressed, with the point.</summary>
    public event Action<Point>? MenuAsked;

    /// <summary>The point of the galactic plane marked with four legs; null for none. Not drawn edge-on.</summary>
    public StarPosition? PlanePoint
    {
        get => _planePoint;
        set
        {
            if (_planePoint == value)
            {
                return;
            }

            _planePoint = value;
            InvalidateVisual();
        }
    }

    /// <summary>Pixels at the bottom of the map that something else covers; the scale bar sits above them.</summary>
    public double BottomInset
    {
        get => _bottomInset;
        set
        {
            if (_bottomInset == value)
            {
                return;
            }

            _bottomInset = value;
            InvalidateVisual();
        }
    }

    public GalaxyViewport Viewport => _viewport;

    public GalaxyMapDrawn Drawn { get; private set; } = GalaxyMapDrawn.Nothing;

    public GalaxyMapStar? Selected => _selected;

    /// <summary>Whether the Commander has arrived at the selected system; the centre point of a system no layer draws reads it.</summary>
    public void SelectedWasVisited(bool visited)
    {
        if (_selectedVisited == visited)
        {
            return;
        }

        _selectedVisited = visited;
        InvalidateVisual();
    }

    /// <summary>Selects <paramref name="star"/>: the drawn target of that name where there is one, else the system at its own position.</summary>
    public void Select(GalaxyMapStar star)
    {
        _selected = star;
        Reselect();
        InvalidateVisual();
        Picked?.Invoke(_selected);
    }

    public void Clear()
    {
        if (_selected is null)
        {
            return;
        }

        _selected = null;
        _selectedAt = null;
        _selectedDrawn = false;
        InvalidateVisual();
        Picked?.Invoke(null);
    }

    public void Show(GalaxyMapScene scene)
    {
        _scene = scene;
        _legs = null;
        Invalidate();
    }

    /// <summary>Frames the scene's route with <paramref name="inset"/> px clear each side at any width, refitted on resize; <paramref name="eachAxis"/> fits width and height separately and a single stop.</summary>
    public void Fit(double inset, bool eachAxis = false)
    {
        _fitInset = inset;
        _fitEachAxis = eachAxis;
        Invalidate();
    }

    public void View(GalaxyViewport viewport)
    {
        _viewport = viewport;
        Invalidate();
    }

    private void Invalidate()
    {
        _stale = true;
        Rebuild();
        InvalidateVisual();
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        Invalidate();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _starSlab.Drop();
        _reportedSlab.Drop();
    }

    private double Scale => Math.Min(Bounds.Width, Bounds.Height) / _viewport.LightYearsAcross;

    private bool Wide => _viewport.LightYearsAcross >= DetailAcross;

    private (double Heading, double Tilt) Angles => (_viewport.Heading, _viewport.Tilt);

    /// <summary>True at tilt 90, where the plane has no height on screen.</summary>
    private bool EdgeOn => Math.Cos(_viewport.Tilt * Math.PI / 180) < 1e-6;

    private Point Screen(StarPosition at)
    {
        var (x, y) = _viewport.ToScreen(at, Bounds.Width, Bounds.Height);

        return new Point(x, y);
    }

    private bool InView(Point at, double slack) =>
        at.X >= -slack && at.Y >= -slack && at.X <= Bounds.Width + slack && at.Y <= Bounds.Height + slack;

    private void Rebuild()
    {
        if (!_stale || Bounds.Width <= 0 || Bounds.Height <= 0)
        {
            return;
        }

        _stale = false;
        _builtFor = Bounds.Size;

        _layout = GalaxyMapLayout.Of(_scene, _viewport, Bounds.Size, _fitInset, _fitEachAxis);
        _viewport = _layout.Viewport;

        if (_scene.Travels is { } travels && (_legs is null || _legsFor != Angles))
        {
            _legs = Legs(travels, _viewport);
            _legsFor = Angles;
        }

        _visited = _scene.Travels is { } picture ? Squares(picture.Systems.Select(Screen)) : null;
        _discovered = _layout.Discovered.Count > 0 ? Squares(_layout.Discovered.Select(star => star.At)) : null;
        _unvisited = _layout.Unvisited.Count > 0 ? Outlines(_layout.Unvisited.Select(star => star.At)) : null;

        Drawn = _layout.Drawn;

        Reselect();

        Redrawn?.Invoke(Drawn);
    }

    /// <summary>Follows the selected system to where it is drawn now, or to its own position while no layer draws it.</summary>
    private void Reselect()
    {
        if (_selected is not { } was)
        {
            return;
        }

        var found = _layout.Targets.FirstOrDefault(target => string.Equals(target.Star.Name, was.Name, StringComparison.OrdinalIgnoreCase));

        _selected = found.Star ?? was;
        _selectedDrawn = found.Star is not null;
        _selectedAt = Screen(_selected.At);
    }

    /// <summary>What is under <paramref name="at"/>: a pin's mark within the <see cref="TapSide"/> px square, else the system a tap there selects.</summary>
    public GalaxyMapUnder Under(Point at)
    {
        var pins = _layout.Marks.Where(mark => mark.Kind == GalaxyMapMarkKind.Pin && Near(mark.At, at)).ToList();

        if (GalaxyMapHit.Nearest([.. pins.Select(mark => (mark.At.X, mark.At.Y))], (at.X, at.Y), double.MaxValue) is { } pin)
        {
            return new GalaxyMapUnder(pins[pin].Star, true);
        }

        return new GalaxyMapUnder(Nearest(at), false);
    }

    private static bool Near(Point target, Point at) => Math.Abs(target.X - at.X) <= TapSide / 2 && Math.Abs(target.Y - at.Y) <= TapSide / 2;

    /// <summary>The nearest system drawn whose centre is inside the <see cref="TapSide"/> px square on <paramref name="at"/>, or null.</summary>
    private GalaxyMapStar? Nearest(Point at)
    {
        var near = _layout.Targets.Where(target => Near(target.At, at)).ToList();
        var index = GalaxyMapHit.Nearest([.. near.Select(target => (target.At.X, target.At.Y))], (at.X, at.Y), double.MaxValue);

        return index is { } i ? near[i].Star : null;
    }

    private void Pick(Point at)
    {
        _selected = Nearest(at);
        _selectedAt = _selected is { } star ? Screen(star.At) : null;
        _selectedDrawn = true;

        InvalidateVisual();
        Picked?.Invoke(_selected);
    }

    /// <summary>Every leg in the view's face coordinates at the viewport's angles.</summary>
    private static StreamGeometry Legs(TravelPicture travels, GalaxyViewport viewport)
    {
        var geometry = new StreamGeometry();

        using var open = geometry.Open();

        foreach (var line in travels.Lines.Where(line => line.Count >= 2))
        {
            open.BeginFigure(Faced(viewport, line[0]), false);

            foreach (var at in line.Skip(1))
            {
                open.LineTo(Faced(viewport, at));
            }

            open.EndFigure(false);
        }

        return geometry;
    }

    private StreamGeometry Squares(IEnumerable<Point> points)
    {
        var geometry = new StreamGeometry();
        const double Half = VisitedSide / 2;

        using var open = geometry.Open();

        foreach (var at in points)
        {
            if (!InView(at, VisitedSide))
            {
                continue;
            }

            open.BeginFigure(new Point(at.X - Half, at.Y - Half), true);
            open.LineTo(new Point(at.X + Half, at.Y - Half));
            open.LineTo(new Point(at.X + Half, at.Y + Half));
            open.LineTo(new Point(at.X - Half, at.Y + Half));
            open.EndFigure(true);
        }

        return geometry;
    }

    /// <summary>A 5 px square outline, 1 px wide, on whole pixels round each point.</summary>
    private static StreamGeometry Outlines(IEnumerable<Point> points)
    {
        var geometry = new StreamGeometry();
        const double Inner = GalaxyMapLayout.UnvisitedSide - 1;

        using var open = geometry.Open();

        foreach (var at in points)
        {
            var left = Math.Floor(at.X - (GalaxyMapLayout.UnvisitedSide / 2)) + 0.5;
            var top = Math.Floor(at.Y - (GalaxyMapLayout.UnvisitedSide / 2)) + 0.5;

            open.BeginFigure(new Point(left, top), false);
            open.LineTo(new Point(left + Inner, top));
            open.LineTo(new Point(left + Inner, top + Inner));
            open.LineTo(new Point(left, top + Inner));
            open.EndFigure(true);
        }

        return geometry;
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);

        if (Bounds.Size != _builtFor)
        {
            _stale = true;
            Rebuild();
        }

        var size = Bounds.Size;
        context.DrawRectangle(Brush(ThemeManager.BgKey), null, new Rect(size));

        var scale = Scale;
        var centre = _viewport.Face(new StarPosition(_viewport.CentreX, _viewport.CentreY, _viewport.CentreZ));
        var toScreen = new Matrix(
            scale, 0,
            0, -scale,
            (size.Width / 2) - (centre.Across * scale),
            (size.Height / 2) + (centre.Up * scale));

        var density = Density;
        var pictures = DrawPictures(context, size, density);
        var borders = _scene.Regions && !EdgeOn ? Borders(Seen(size, scale, centre)) : null;

        if (pictures is not null)
        {
            context.Custom(pictures.Finish);
        }

        if (density == DensityDrawing.ThreeD)
        {
            if (_scene.StarDensity)
            {
                _starSlab.Draw(context, _viewport, size, Colour(InkKey(DensityGrid.EstimatedStars)), Screen, InvalidateVisual);
            }

            if (_scene.ReportedSystems)
            {
                _reportedSlab.Draw(context, _viewport, size, Colour(InkKey(DensityGrid.ReportedSystems)), Screen, InvalidateVisual);
            }
        }

        if (_scene.Regions)
        {
            if (borders is not null)
            {
                using (context.PushTransform(toScreen))
                {
                    context.DrawGeometry(null, new Pen(Brush(ThemeManager.Line2Key), 1 / scale), borders);
                }
            }

            if (Wide)
            {
                RegionNames(context, size, AngleBox());
            }
        }

        if (_unvisited is { } unvisited)
        {
            context.DrawGeometry(null, new Pen(Brush(ThemeManager.GreyKey), 1), unvisited);
        }

        if (_legs is { } legs && _scene.Travels is not null)
        {
            using (context.PushTransform(toScreen))
            {
                context.DrawGeometry(null, new Pen(Brush(ThemeManager.Grey2Key), 1 / scale), legs);
            }
        }

        if (_visited is { } visited)
        {
            context.DrawGeometry(Brush(ThemeManager.AKey), null, visited);
        }

        if (_discovered is { } discovered)
        {
            context.DrawGeometry(Brush(ThemeManager.BlueKey), null, discovered);
        }

        var taken = new List<Rect>();

        if (AngleBox() is { } readout)
        {
            taken.Add(readout);
        }

        if (_layout.Route.Count > 0)
        {
            Line(context, [.. _layout.Route.Take(_layout.HereIndex + 1)], ThemeManager.GreyKey);
            Line(context, [.. _layout.Route.Skip(Math.Max(_layout.HereIndex, 0))], ThemeManager.AKey);

            if (_layout.Detailed)
            {
                foreach (var (kind, at) in _layout.Stars)
                {
                    RouteMarks.Star(context, Brush, kind, at, 1);
                }

                RouteMarks.Start(context, Brush, _layout.Route[0]);
                RouteMarks.Destination(context, Brush, _layout.Route[^1]);
            }
        }

        foreach (var mark in _layout.Marks)
        {
            DrawMark(context, mark);
        }

        if (_layout.Detailed)
        {
            if (_layout.You is { } here && !string.IsNullOrEmpty(_scene.Here))
            {
                taken.Add(DrawName(context, _scene.Here, here, ThemeManager.CyanKey, size, taken));
            }

            if (_layout.Route.Count > 0 && !string.IsNullOrEmpty(_layout.Destination))
            {
                DrawName(context, _layout.Destination, _layout.Route[^1], ThemeManager.AKey, size, taken);
            }
        }

        if (_layout.You is { } you)
        {
            RouteMarks.You(context, Brush, you);
        }

        if (_selectedAt is { } picked && _selected is { } star)
        {
            var bounds = SelectionBounds(picked, star.Name);

            Brackets(context, bounds);

            var named = string.Equals(star.Name, _scene.Here, StringComparison.OrdinalIgnoreCase)
                || (_layout.Detailed && _layout.Route.Count > 0 && string.Equals(star.Name, _layout.Destination, StringComparison.OrdinalIgnoreCase));

            if (!named)
            {
                SelectedName(context, star.Name, bounds, size);
            }

            if (!_selectedDrawn)
            {
                CentrePoint(context, picked, _selectedVisited);
            }
        }

        if (PlanePoint is { } plane && !EdgeOn)
        {
            PlaneMark(context, Screen(plane));
        }

        if (_fitInset is null)
        {
            ScaleBar(context, size);
        }
        else if (_layout.Route.Count >= 2)
        {
            FittedScaleBar(context, size);
        }

        DrawAngles(context, size);
    }

    /// <summary>"heading 330° · tilt 30°"; the map at rest has no readout.</summary>
    internal static string AngleWords(double heading, double tilt) =>
        string.Create(CultureInfo.InvariantCulture, $"heading {heading:0}° · tilt {tilt:0}°");

    private bool Turned => _viewport.Heading != 0 || _viewport.Tilt != 0;

    private TextLayout AngleText() => Text(AngleWords(_viewport.Heading, _viewport.Tilt), 11, ThemeManager.GreyKey, 0, Fonts.MonoFamily);

    /// <summary>Where the angle readout draws: 12 px in from the left with its baseline 20 px down; null at rest.</summary>
    private Rect? AngleBox()
    {
        if (!Turned)
        {
            return null;
        }

        var text = AngleText();

        return new Rect(ScaleInset, AngleBaseline - text.Baseline, text.Width, text.Height);
    }

    private void DrawAngles(DrawingContext context, Size size)
    {
        if (AngleBox() is not { } box)
        {
            return;
        }

        AngleText().Draw(context, box.TopLeft);

        if (!EdgeOn)
        {
            return;
        }

        var y = Math.Round(Screen(new StarPosition(_viewport.CentreX, 0, _viewport.CentreZ)).Y) + 0.5;

        context.DrawLine(new Pen(Brush(ThemeManager.LineKey), 1), new Point(0, y), new Point(size.Width, y));

        var plane = new TextLayout(
            "GALACTIC PLANE",
            new Typeface(new FontFamily(Fonts.ChromeFamily), FontStyle.Normal, FontWeight.SemiBold),
            11,
            Brush(ThemeManager.GreyKey),
            letterSpacing: 11 * 0.06);

        var at = new Point(PlaneInset, y - PlaneGap - plane.Height);

        context.FillRectangle(Brush(ThemeManager.BgKey), new Rect(at, new Size(plane.Width, plane.Height)).Inflate(new Thickness(PlatePadAcross, PlatePadUp)));
        plane.Draw(context, at);
    }

    /// <summary>
    /// Draws the ground and the density pictures. Offscreen it starts them through <see cref="GalaxyMapPictures"/> and
    /// returns them, to be finished before anything is drawn over them.
    /// </summary>
    private GalaxyMapPictures? DrawPictures(DrawingContext context, Size size, DensityDrawing density)
    {
        if (EdgeOn)
        {
            return null;
        }

        var pictures = new List<GalaxyMapPictures.Picture>();

        if (_scene.Regions || _scene.Exobiology)
        {
            var steps = _scene.Exobiology ? ThemeManager.ExobiologyStepKeys.Select(Colour).ToArray() : null;

            AddGrid(pictures, size, GroundImage(Colour(ThemeManager.MapGroundKey), steps), BitmapInterpolationMode.None);
        }

        if (_scene.StarDensity && density == DensityDrawing.Flat)
        {
            AddGrid(pictures, size, DensityImage(DensityGrid.EstimatedStars, Colour(InkKey(DensityGrid.EstimatedStars))), BitmapInterpolationMode.HighQuality);
        }

        if (_scene.ReportedSystems && density == DensityDrawing.Flat)
        {
            AddGrid(pictures, size, DensityImage(DensityGrid.ReportedSystems, Colour(InkKey(DensityGrid.ReportedSystems))), BitmapInterpolationMode.HighQuality);
        }

        if (OffscreenSurface.GetRasterised(this))
        {
            var started = new GalaxyMapPictures(new Rect(size), Colour(ThemeManager.BgKey), pictures, _pictureBuffer);
            context.Custom(started.Start);

            return started;
        }

        foreach (var picture in pictures)
        {
            using (context.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = picture.Interpolation }))
            {
                if (picture.Transform is not { } transform)
                {
                    context.DrawImage(picture.Image, picture.Source, picture.Dest);
                    continue;
                }

                using (context.PushTransform(transform))
                {
                    context.DrawImage(picture.Image, picture.Source, picture.Dest);
                }
            }
        }

        return null;
    }

    /// <summary>Adds a one-pixel-per-cell picture of the region grid, at rest or turned through the matrix; nothing when none of it is in view at rest.</summary>
    private void AddGrid(List<GalaxyMapPictures.Picture> pictures, Size size, WriteableBitmap image, BitmapInterpolationMode interpolation)
    {
        var cell = GroundCell();
        var x0 = GalacticRegions.X0;
        var z0 = GalacticRegions.Z0;
        var x1 = x0 + (image.PixelSize.Width * cell);
        var z1 = z0 + (image.PixelSize.Height * cell);

        if (_viewport.Heading != 0 || _viewport.Tilt != 0)
        {
            var origin = Screen(new StarPosition(x0, 0, z1));
            var across = Screen(new StarPosition(x0 + cell, 0, z1)) - origin;
            var down = Screen(new StarPosition(x0, 0, z1 - cell)) - origin;
            var pixels = new Rect(0, 0, image.PixelSize.Width, image.PixelSize.Height);

            pictures.Add(new(image, pixels, pixels, new Matrix(across.X, across.Y, down.X, down.Y, origin.X, origin.Y), interpolation));
            return;
        }

        var topLeft = Screen(new StarPosition(x0, 0, z1));
        var bottomRight = Screen(new StarPosition(x1, 0, z0));
        var whole = new Rect(topLeft, bottomRight);
        var shown = whole.Intersect(new Rect(size));

        if (shown.Width <= 0 || shown.Height <= 0)
        {
            return;
        }

        var perPixelX = image.PixelSize.Width / whole.Width;
        var perPixelY = image.PixelSize.Height / whole.Height;
        var source = new Rect(
            (shown.X - whole.X) * perPixelX,
            (shown.Y - whole.Y) * perPixelY,
            shown.Width * perPixelX,
            shown.Height * perPixelY);

        pictures.Add(new(image, source, shown, null, interpolation));
    }

    /// <summary>The Estimated stars opacity of each level, 0 to 15; level 0 is clear.</summary>
    public static readonly IReadOnlyList<double> StarDensityOpacities = [0, 0.03, 0.04, 0.05, 0.07, 0.09, 0.11, 0.14, 0.16, 0.19, 0.22, 0.25, 0.28, 0.31, 0.35, 0.38];

    /// <summary>The Reported systems opacity of each level, 0 to 15; level 0 is clear.</summary>
    public static readonly IReadOnlyList<double> ReportedSystemsOpacities = [0, 0.02, 0.02, 0.03, 0.05, 0.07, 0.10, 0.13, 0.17, 0.22, 0.27, 0.33, 0.39, 0.46, 0.54, 0.62];

    /// <summary>The opacity of each level of <paramref name="grid"/>.</summary>
    public static IReadOnlyList<double> Opacities(DensityGrid grid) =>
        grid == DensityGrid.EstimatedStars ? StarDensityOpacities : ReportedSystemsOpacities;

    /// <summary>The theme key of the ink <paramref name="grid"/> is drawn in.</summary>
    public static string InkKey(DensityGrid grid) =>
        grid == DensityGrid.EstimatedStars ? ThemeManager.WhiteKey : ThemeManager.BlueKey;

    private bool DensityDrawn => Density != DensityDrawing.None && (_scene.StarDensity || _scene.ReportedSystems);

    /// <summary>How the density pictures are drawn in this view; the big panel is drawn offscreen and stays flat.</summary>
    private DensityDrawing Density =>
        GalaxyMapSlab.For(_viewport.LightYearsAcross, _viewport.Tilt, OffscreenSurface.GetRasterised(this) || PanelView.OnHeadset(this));

    /// <summary>Kept per grid and ink colour, so a redraw does not rebuild it.</summary>
    private static WriteableBitmap DensityImage(DensityGrid grid, Color colour)
    {
        var slot = (int)grid;

        if (_densityImages[slot] is { } cached && cached.Colour == colour)
        {
            return cached.Image;
        }

        var image = DensityPixels(grid, colour);

        _densityImages[slot]?.Image.Dispose();
        _densityImages[slot] = (colour, image);

        return image;
    }

    /// <summary>One pixel per cell: the ink at its level's opacity, premultiplied, clear at level 0. The top row is the highest z.</summary>
    internal static WriteableBitmap DensityPixels(DensityGrid grid, Color colour)
    {
        var (columns, rows) = StarDensity.Cells(grid);
        var width = Math.Max(1, columns);
        var height = Math.Max(1, rows);
        var opacities = Opacities(grid);
        var inks = new int[StarDensity.TopLevel + 1];

        for (var level = 1; level <= StarDensity.TopLevel; level++)
        {
            var alpha = (int)Math.Round(opacities[level] * 255);
            inks[level] = (alpha << 24)
                | ((((colour.R * alpha) + 127) / 255) << 16)
                | ((((colour.G * alpha) + 127) / 255) << 8)
                | (((colour.B * alpha) + 127) / 255);
        }

        var pixels = new int[width * height];
        var levels = StarDensity.Rows(grid);

        for (var row = 0; row < levels.Count; row++)
        {
            var span = levels[row].Span;
            var target = (height - 1 - row) * width;

            for (var column = 0; column < span.Length; column++)
            {
                pixels[target + column] = inks[Math.Min((int)span[column], StarDensity.TopLevel)];
            }
        }

        var bitmap = new WriteableBitmap(new PixelSize(width, height), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);

        using (var frame = bitmap.Lock())
        {
            for (var row = 0; row < height; row++)
            {
                Marshal.Copy(pixels, row * width, frame.Address + (row * frame.RowBytes), width);
            }
        }

        return bitmap;
    }

    private Color Colour(string key) => (Brush(key) as ISolidColorBrush)?.Color ?? Colors.Transparent;

    /// <summary>
    /// One pixel per region cell, clear outside the grid. Inside it each region is its exobiology step's colour when
    /// <paramref name="steps"/> is given and it has one, else the ground colour. The plain and the filled image are kept
    /// apart, so views drawing one each do not redraw them; each is drawn once per set of colours.
    /// </summary>
    private static WriteableBitmap GroundImage(Color colour, Color[]? steps)
    {
        var kept = steps is null ? _plainGround : _filledGround;

        if (kept is { } cached && cached.Colour == colour
            && (steps is null || (cached.Steps is not null && steps.SequenceEqual(cached.Steps))))
        {
            return cached.Image;
        }

        var extent = GalacticRegions.Extent;
        var runs = GalacticRegions.Runs();
        var cell = GroundCell();
        var width = Math.Max(1, (int)Math.Round((extent.X1 - extent.X0) / cell));
        var height = Math.Max(1, (int)Math.Round((extent.Z1 - extent.Z0) / cell));
        var pixels = new int[width * height];
        var ink = Packed(colour);
        var fill = steps is null ? null : ExobiologyCatalogue.RegionSteps();
        var stepInks = steps?.Select(Packed).ToArray();

        foreach (var run in runs)
        {
            var row = height - 1 - (int)Math.Round((run.Z0 - extent.Z0) / cell);
            var from = (int)Math.Round((run.X0 - extent.X0) / cell);
            var to = Math.Min(width, (int)Math.Round((run.X1 - extent.X0) / cell));

            if (row >= 0 && row < height && from < to)
            {
                var runInk = fill is not null && stepInks is not null && fill.TryGetValue(run.RegionId, out var step) ? stepInks[step] : ink;

                Array.Fill(pixels, runInk, (row * width) + from, to - from);
            }
        }

        var bitmap = new WriteableBitmap(new PixelSize(width, height), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);

        using (var frame = bitmap.Lock())
        {
            for (var row = 0; row < height; row++)
            {
                Marshal.Copy(pixels, row * width, frame.Address + (row * frame.RowBytes), width);
            }
        }

        kept?.Image.Dispose();

        if (steps is null)
        {
            _plainGround = (colour, null, bitmap);
        }
        else
        {
            _filledGround = (colour, steps, bitmap);
        }

        return bitmap;
    }

    private static int Packed(Color colour) => (colour.A << 24) | (colour.R << 16) | (colour.G << 8) | colour.B;

    /// <summary>The light years one ground pixel covers on each side.</summary>
    private static double GroundCell()
    {
        var runs = GalacticRegions.Runs();

        return runs.Count == 0 ? 1 : runs[0].Z1 - runs[0].Z0;
    }

    private static Point Faced(GalaxyViewport viewport, StarPosition at)
    {
        var (across, up) = viewport.Face(at);

        return new Point(across, up);
    }

    /// <summary>The part of the plane in face coordinates that is on screen, with <see cref="BorderSlack"/> px to spare each side.</summary>
    private static Rect Seen(Size size, double scale, (double Across, double Up) centre)
    {
        var slack = BorderSlack / scale;

        return new Rect(
            centre.Across - (size.Width / 2 / scale) - slack,
            centre.Up - (size.Height / 2 / scale) - slack,
            (size.Width / scale) + (2 * slack),
            (size.Height / scale) + (2 * slack));
    }

    /// <summary>The region borders with any part inside <paramref name="seen"/>, in the view's face coordinates; the last set is kept.</summary>
    private StreamGeometry Borders(Rect seen)
    {
        var key = (_viewport.Heading, _viewport.Tilt, seen);

        if (_borders is { } kept && _bordersFor == key)
        {
            return kept;
        }

        var geometry = new StreamGeometry();

        using (var open = geometry.Open())
        {
            var facing = _viewport.Facing();

            foreach (var edge in GalacticRegions.Borders())
            {
                var (fromAcross, fromUp) = facing.Face(edge.X0, 0, edge.Z0);
                var (toAcross, toUp) = facing.Face(edge.X1, 0, edge.Z1);
                var from = new Point(fromAcross, fromUp);
                var to = new Point(toAcross, toUp);

                if (Math.Max(from.X, to.X) < seen.Left || Math.Min(from.X, to.X) > seen.Right
                    || Math.Max(from.Y, to.Y) < seen.Top || Math.Min(from.Y, to.Y) > seen.Bottom)
                {
                    continue;
                }

                open.BeginFigure(from, false);
                open.LineTo(to);
                open.EndFigure(false);
            }
        }

        _bordersFor = key;

        return _borders = geometry;
    }

    /// <summary>Each region's id, name and label point, largest region first.</summary>
    private static IReadOnlyList<(int Id, string Name, StarPosition At)> RegionLabels() =>
        _regionNames ??= [.. GalacticRegions.Runs()
            .GroupBy(run => run.RegionId)
            .OrderByDescending(region => region.Sum(run => (run.X1 - run.X0) * (run.Z1 - run.Z0)))
            .Select(region => (Id: region.Key, Name: GalacticRegions.NameOf(region.Key), At: GalacticRegions.LabelAt(region.Key)))
            .Where(label => label.Name is not null && label.At is not null)
            .Select(label => (label.Id, label.Name!, label.At!.Value))];

    private void RegionNames(DrawingContext context, Size size, Rect? readout)
    {
        var taken = new List<Rect>();

        if (readout is { } held)
        {
            taken.Add(held);
        }

        var room = new Rect(size).Deflate(EdgeMargin);

        var fill = _scene.Exobiology ? ExobiologyCatalogue.RegionSteps() : null;

        foreach (var (id, name, at) in RegionLabels())
        {
            var centre = Screen(at);
            var key = DensityDrawn || (fill is not null && fill.TryGetValue(id, out var step) && step >= ExobiologyCatalogue.FillSteps - 2)
                ? ThemeManager.WhiteKey
                : ThemeManager.GreyKey;
            var lines = Wrap(name.ToUpperInvariant(), RegionNameWrap)
                .Select(line => Text(line, 10, key, 0.6))
                .ToList();

            var width = lines.Max(line => line.Width);
            var height = lines.Sum(line => line.Height);
            var box = new Rect(centre.X - (width / 2), centre.Y - (height / 2), width, height);

            if (!room.Contains(box) || taken.Any(other => other.Inflate(NameGap).Intersects(box)))
            {
                continue;
            }

            taken.Add(box);

            var y = box.Y;

            foreach (var line in lines)
            {
                line.Draw(context, new Point(centre.X - (line.Width / 2), y));
                y += line.Height;
            }
        }
    }

    /// <summary>Words joined into lines of no more than <paramref name="most"/> characters, a longer word alone.</summary>
    internal static IReadOnlyList<string> Wrap(string text, int most)
    {
        var lines = new List<string>();
        var line = string.Empty;

        foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (line.Length == 0)
            {
                line = word;
            }
            else if (line.Length + 1 + word.Length <= most)
            {
                line += " " + word;
            }
            else
            {
                lines.Add(line);
                line = word;
            }
        }

        if (line.Length > 0)
        {
            lines.Add(line);
        }

        return lines;
    }

    private void Line(DrawingContext context, IReadOnlyList<Point> stops, string key)
    {
        if (stops.Count < 2)
        {
            return;
        }

        var geometry = new StreamGeometry();

        using (var open = geometry.Open())
        {
            open.BeginFigure(stops[0], false);

            foreach (var stop in stops.Skip(1))
            {
                open.LineTo(stop);
            }

            open.EndFigure(false);
        }

        context.DrawGeometry(null, new Pen(Brush(key), 2, lineJoin: PenLineJoin.Round, lineCap: PenLineCap.Round), geometry);
    }

    /// <summary>
    /// The rectangle the selection brackets stand on: 5 px clear of every mark drawn for the system, and at least the
    /// 24 px square round a lone star.
    /// </summary>
    private Rect SelectionBounds(Point at, string name)
    {
        var bounds = new Rect(at.X - BracketHalf, at.Y - BracketHalf, 2 * BracketHalf, 2 * BracketHalf);

        foreach (var mark in _layout.Marks.Where(mark => string.Equals(mark.Star.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            bounds = bounds.Union(MarkBounds(mark).Inflate(BracketClear));
        }

        return bounds;
    }

    private static Rect MarkBounds(GalaxyMapLayout.Mark mark)
    {
        var (left, top, right, bottom) = mark.Kind switch
        {
            GalaxyMapMarkKind.Engineer => (-7.0, -7.0, 7.0, 7.0),
            GalaxyMapMarkKind.Bookmark => (-5.5, -7.0, 5.5, 8.5),
            GalaxyMapMarkKind.Pin => (-6.0, -8.0, 6.0, 8.0),
            GalaxyMapMarkKind.Carrier => (-8.5, -5.5, 8.5, 5.5),
            GalaxyMapMarkKind.GuardianBeacon => (-4.6, -9.6, 4.6, 7.6),
            GalaxyMapMarkKind.GuardianSite => (-7.6, -9.6, 7.6, 7.6),
            GalaxyMapMarkKind.FarmingSite => (-6.3, -7.2, 6.3, 7.2),
            GalaxyMapMarkKind.Mission => (-6.0, -7.5, 8.5, 7.5),
            GalaxyMapMarkKind.FirstDiscovery => (-8.0, -8.0, 8.0, 8.0),
            GalaxyMapMarkKind.Death => (-7.2, -7.2, 7.2, 7.2),
            GalaxyMapMarkKind.SystemResult => (-9.4, -9.5, 9.4, 6.75),
            GalaxyMapMarkKind.StationResult => (-8.25, -6.25, 8.25, 6.25),
            GalaxyMapMarkKind.BodyResult => (-7.5, -7.5, 7.5, 7.5),
            GalaxyMapMarkKind.SignalResult => (-8.75, -6.25, 8.75, 6.25),
            GalaxyMapMarkKind.OutfittingResult => (-7.0, -7.0, 7.0, 7.0),
            GalaxyMapMarkKind.RaresResult => (-7.75, -7.0, 7.75, 7.5),
            _ => (-7.5, -8.5, mark.Count >= 2 ? CountGap + (6 * mark.Count.ToString("N0", CultureInfo.InvariantCulture).Length) + 1.5 : 7.5, 6.5),
        };

        return new Rect(mark.At.X + left, mark.At.Y + top, right - left, bottom - top);
    }

    private void DrawMark(DrawingContext context, GalaxyMapLayout.Mark mark)
    {
        if (Hollow(mark.Kind, mark.At, 1) is { } hollow)
        {
            var haloPen = new Pen(Brush(ThemeManager.BgKey), HollowHalo);

            if (hollow.Outline is { } outline)
            {
                context.DrawGeometry(Brush(ThemeManager.BgKey), haloPen, outline);
            }

            if (hollow.Strokes is { } strokes)
            {
                context.DrawGeometry(null, haloPen, strokes);
            }

            DrawHollow(context, Brush, hollow);
            return;
        }

        var (halo, ink, key) = mark.Kind switch
        {
            GalaxyMapMarkKind.Engineer => (CrossHalo, Cross, ThemeManager.WhiteKey),
            GalaxyMapMarkKind.Bookmark => (RibbonHalo, Ribbon, ThemeManager.CyanKey),
            GalaxyMapMarkKind.Pin => (TackHalo, Tack, ThemeManager.CyanKey),
            GalaxyMapMarkKind.Carrier => (HullHalo, Hull, ThemeManager.YellowKey),
            GalaxyMapMarkKind.GuardianBeacon => (PylonHalo, Pylon, ThemeManager.AKey),
            GalaxyMapMarkKind.GuardianSite => (TowerHalo, Tower, ThemeManager.AKey),
            GalaxyMapMarkKind.FarmingSite => (HexHalo, Hex, ThemeManager.AKey),
            GalaxyMapMarkKind.Mission => (FlagHalo, Flag, ThemeManager.CyanKey),
            GalaxyMapMarkKind.FirstDiscovery => (SparkHalo, Spark, ThemeManager.BlueKey),
            GalaxyMapMarkKind.Death => (CrossedHalo, Crossed, ThemeManager.RedKey),
            _ => (ChevronHalo, Chevron, ThemeManager.YellowKey),
        };

        context.DrawGeometry(Brush(ThemeManager.BgKey), null, Polygon(halo, mark.At));
        context.DrawGeometry(Brush(key), null, Polygon(ink, mark.At));

        if (mark.Kind != GalaxyMapMarkKind.Ships || mark.Count < 2)
        {
            return;
        }

        var count = new FormattedText(
            mark.Count.ToString("N0", CultureInfo.InvariantCulture),
            CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight,
            new Typeface(new FontFamily(Fonts.MonoFamily)),
            10,
            Brush(ThemeManager.YellowKey));

        if (count.BuildGeometry(new Point(mark.At.X + CountGap, mark.At.Y - (count.Height / 2))) is { } glyphs)
        {
            context.DrawGeometry(null, new Pen(Brush(ThemeManager.BgKey), 3, lineJoin: PenLineJoin.Round), glyphs);
            context.DrawGeometry(Brush(ThemeManager.YellowKey), null, glyphs);
        }
    }

    /// <summary>
    /// Draws the map's ink for <paramref name="kind"/> without its halo, centred on <paramref name="at"/> and scaled by
    /// <paramref name="scale"/>: a solid shape, or the outline of an answer from the last search; in <paramref name="key"/>
    /// where given, otherwise in the kind's own ink.
    /// </summary>
    internal static void DrawInk(DrawingContext context, Func<string, IBrush> ink, GalaxyMapMarkKind kind, Point at, double scale, string? key = null)
    {
        if (Hollow(kind, at, scale) is { } hollow)
        {
            DrawHollow(context, key is null ? ink : _ => ink(key), hollow);
            return;
        }

        var (shape, own) = MarkInk(kind, at, scale);
        context.DrawGeometry(ink(key ?? own), null, shape);
    }

    /// <summary>The shapes of an answer from the last search: the closed outline, a filled part and open strokes inside or beside it.</summary>
    private sealed record HollowShape(StreamGeometry? Outline, StreamGeometry? Filled, StreamGeometry? Strokes, double Pen, double StrokePen);

    /// <summary>The shape of an answer from the last search; null for a solid mark.</summary>
    private static HollowShape? Hollow(GalaxyMapMarkKind kind, Point at, double scale)
    {
        (double X, double Y)[] Scaled((double X, double Y)[] points) => [.. points.Select(point => (point.X * scale, point.Y * scale))];

        StreamGeometry Lines((double X, double Y)[][] lines) => Open([.. lines.Select(Scaled)], at);

        var pen = HollowPen * scale;

        return kind switch
        {
            GalaxyMapMarkKind.SystemResult => new(Polygon(Scaled(Triangle), at), null, null, pen, pen),
            GalaxyMapMarkKind.StationResult => new(Polygon(Scaled(Box), at), Polygon(Scaled(Slot), at), null, pen, pen),
            GalaxyMapMarkKind.BodyResult => new(Polygon(Scaled(Octagon), at), null, null, pen, pen),
            GalaxyMapMarkKind.SignalResult => new(null, Polygon(Scaled(SignalSquare), at), Lines(SignalAngles), pen, pen),
            GalaxyMapMarkKind.OutfittingResult => new(Polygon(Scaled(Notched), at), null, null, pen, pen),
            GalaxyMapMarkKind.RaresResult => new(Polygon(Scaled(Gem), at), null, Lines(GemLine), pen, scale),
            _ => null,
        };
    }

    private static void DrawHollow(DrawingContext context, Func<string, IBrush> ink, HollowShape hollow)
    {
        if (hollow.Outline is { } outline)
        {
            context.DrawGeometry(null, new Pen(ink(ThemeManager.AKey), hollow.Pen), outline);
        }

        if (hollow.Strokes is { } strokes)
        {
            context.DrawGeometry(null, new Pen(ink(ThemeManager.AKey), hollow.StrokePen), strokes);
        }

        if (hollow.Filled is { } filled)
        {
            context.DrawGeometry(ink(ThemeManager.AKey), null, filled);
        }
    }

    /// <summary>The map's solid ink for <paramref name="kind"/> without its halo, centred on <paramref name="at"/> and scaled by <paramref name="scale"/>, and the key of its colour.</summary>
    private static (StreamGeometry Ink, string Key) MarkInk(GalaxyMapMarkKind kind, Point at, double scale)
    {
        var (points, key) = kind switch
        {
            GalaxyMapMarkKind.Engineer => (Cross, ThemeManager.WhiteKey),
            GalaxyMapMarkKind.Bookmark => (Ribbon, ThemeManager.CyanKey),
            GalaxyMapMarkKind.Pin => (Tack, ThemeManager.CyanKey),
            GalaxyMapMarkKind.Carrier => (Hull, ThemeManager.YellowKey),
            GalaxyMapMarkKind.GuardianBeacon => (Pylon, ThemeManager.AKey),
            GalaxyMapMarkKind.GuardianSite => (Tower, ThemeManager.AKey),
            GalaxyMapMarkKind.FarmingSite => (Hex, ThemeManager.AKey),
            GalaxyMapMarkKind.Mission => (Flag, ThemeManager.CyanKey),
            GalaxyMapMarkKind.FirstDiscovery => (Spark, ThemeManager.BlueKey),
            GalaxyMapMarkKind.Death => (Crossed, ThemeManager.RedKey),
            _ => (Chevron, ThemeManager.YellowKey),
        };

        return (Polygon([.. points.Select(point => (point.X * scale, point.Y * scale))], at), key);
    }

    private static StreamGeometry Polygon((double X, double Y)[] points, Point at)
    {
        var geometry = new StreamGeometry();

        using var open = geometry.Open();

        open.BeginFigure(new Point(at.X + points[0].X, at.Y + points[0].Y), true);

        foreach (var (x, y) in points.Skip(1))
        {
            open.LineTo(new Point(at.X + x, at.Y + y));
        }

        open.EndFigure(true);

        return geometry;
    }

    private static StreamGeometry Open((double X, double Y)[][] lines, Point at)
    {
        var geometry = new StreamGeometry();

        using var open = geometry.Open();

        foreach (var line in lines)
        {
            open.BeginFigure(new Point(at.X + line[0].X, at.Y + line[0].Y), false);

            foreach (var (x, y) in line.Skip(1))
            {
                open.LineTo(new Point(at.X + x, at.Y + y));
            }

            open.EndFigure(false);
        }

        return geometry;
    }

    /// <summary>Four white corner brackets with 6 px legs on <paramref name="box"/>, on a wider Bg halo.</summary>
    private void Brackets(DrawingContext context, Rect box)
    {
        var geometry = new StreamGeometry();

        using (var open = geometry.Open())
        {
            foreach (var (sx, sy) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
            {
                var x = sx < 0 ? box.Left : box.Right;
                var y = sy < 0 ? box.Top : box.Bottom;

                open.BeginFigure(new Point(x, y - (sy * BracketLeg)), false);
                open.LineTo(new Point(x, y));
                open.LineTo(new Point(x - (sx * BracketLeg), y));
                open.EndFigure(false);
            }
        }

        context.DrawGeometry(null, new Pen(Brush(ThemeManager.BgKey), 3.5, lineCap: PenLineCap.Square), geometry);
        context.DrawGeometry(null, new Pen(Brush(ThemeManager.WhiteKey), 1.5, lineCap: PenLineCap.Square), geometry);
    }

    /// <summary>Four 5 px legs 3 px clear of <paramref name="at"/>, in the selection brackets' pen.</summary>
    private void PlaneMark(DrawingContext context, Point at)
    {
        var geometry = new StreamGeometry();

        using (var open = geometry.Open())
        {
            foreach (var (dx, dy) in new[] { (0, -1), (0, 1), (-1, 0), (1, 0) })
            {
                open.BeginFigure(new Point(at.X + (dx * 3), at.Y + (dy * 3)), false);
                open.LineTo(new Point(at.X + (dx * 8), at.Y + (dy * 8)));
                open.EndFigure(false);
            }
        }

        context.DrawGeometry(null, new Pen(Brush(ThemeManager.BgKey), 3.5, lineCap: PenLineCap.Square), geometry);
        context.DrawGeometry(null, new Pen(Brush(ThemeManager.WhiteKey), 1.5, lineCap: PenLineCap.Square), geometry);
    }

    /// <summary>The strip glyph's centre point on a Bg halo: a 1 px grey square outline 4 px across when not visited, else a 3 px square in the accent.</summary>
    private void CentrePoint(DrawingContext context, Point at, bool visited)
    {
        var halo = Brush(ThemeManager.BgKey);

        if (visited)
        {
            var square = new Rect(at.X - 1.5, at.Y - 1.5, 3, 3);

            context.DrawRectangle(halo, new Pen(halo, 2), square);
            context.DrawRectangle(Brush(ThemeManager.AKey), null, square);

            return;
        }

        var outline = new Rect(at.X - 2, at.Y - 2, 4, 4);

        context.DrawRectangle(halo, new Pen(halo, 2.5), outline);
        context.DrawRectangle(null, new Pen(Brush(ThemeManager.GreyKey), 1), outline);
    }

    /// <summary>The selected system's name beside its brackets, on the left near the right edge, kept inside the map.</summary>
    private void SelectedName(DrawingContext context, string name, Rect box, Size size)
    {
        var text = Text(name.ToUpperInvariant(), 12, ThemeManager.AKey, 0.72);
        var x = box.Right + BracketGap;

        if (x + text.Width > size.Width - BracketGap)
        {
            x = box.Left - BracketGap - text.Width;
        }

        var y = Math.Clamp(box.Center.Y - (text.Height / 2), EdgeMargin, Math.Max(EdgeMargin, size.Height - EdgeMargin - text.Height));
        text.Draw(context, new Point(x, y));
    }

    /// <summary>Draws a system name beside its mark unless it would overlap one already drawn; returns its box.</summary>
    private Rect DrawName(DrawingContext context, string name, Point at, string key, Size size, List<Rect> taken)
    {
        var text = Text(name.ToUpperInvariant(), 12, key, 0.72);
        var x = at.X + NameOffset;

        if (x + text.Width > size.Width - EdgeMargin)
        {
            x = at.X - NameOffset - text.Width;
        }

        var box = new Rect(x, at.Y - (text.Height / 2), text.Width, text.Height);

        if (!taken.Any(other => other.Intersects(box)))
        {
            text.Draw(context, box.TopLeft);
        }

        return box;
    }

    /// <summary>A bracket one pan step long, a quarter of the view, with its length above it.</summary>
    private void ScaleBar(DrawingContext context, Size size)
    {
        var length = Math.Min(size.Width, size.Height) / 4;

        Bracket(context, size, ScaleInset, length, ScaleWords(_viewport.LightYearsAcross), false);
    }

    /// <summary>At the bottom right, a round number of light years no more than a quarter of the shorter side.</summary>
    private void FittedScaleBar(DrawingContext context, Size size)
    {
        var lightYears = RoundScale(_viewport.LightYearsAcross / 4);
        var length = lightYears * Scale;

        Bracket(context, size, size.Width - ScaleInset - length, length, ScaleWords(lightYears * 4), true);
    }

    private void Bracket(DrawingContext context, Size size, double left, double length, string words, bool rightAligned)
    {
        var bottom = size.Height - ScaleInset - BottomInset;
        var pen = new Pen(Brush(ThemeManager.GreyKey), 1);

        var geometry = new StreamGeometry();

        using (var open = geometry.Open())
        {
            open.BeginFigure(new Point(left + 0.5, bottom - 5.5), false);
            open.LineTo(new Point(left + 0.5, bottom));
            open.LineTo(new Point(left + length - 0.5, bottom));
            open.LineTo(new Point(left + length - 0.5, bottom - 5.5));
            open.EndFigure(false);
        }

        context.DrawGeometry(null, pen, geometry);

        var label = Text(words, 11, ThemeManager.GreyKey, 0, Fonts.MonoFamily);
        var x = rightAligned ? left + length - label.Width : left;

        label.Draw(context, new Point(x, bottom - 5.5 - 3 - label.Height));
    }

    /// <summary>The largest of 1, 2, 5, 10, 20, 50 … that is no more than <paramref name="atMost"/>, and never less than 1.</summary>
    internal static double RoundScale(double atMost)
    {
        if (atMost < 2)
        {
            return 1;
        }

        var tens = Math.Pow(10, Math.Floor(Math.Log10(atMost)));
        var lead = Math.Floor(atMost / tens);

        return (lead >= 5 ? 5 : lead >= 2 ? 2 : 1) * tens;
    }

    /// <summary>The scale bar's label for a view this many light years across.</summary>
    internal static string ScaleWords(double across) =>
        $"{(across / 4).ToString("N0", CultureInfo.InvariantCulture)} LY";

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);

        if (PanelView.OnHeadset(this) || e.Delta.Y == 0)
        {
            return;
        }

        e.Handled = true;
        Move(e.Delta.Y > 0 ? _viewport.ZoomIn() : _viewport.ZoomOut());
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);

        var properties = e.GetCurrentPoint(this).Properties;

        _pressedButton = properties.IsLeftButtonPressed ? MouseButton.Left
            : properties.IsRightButtonPressed ? MouseButton.Right
            : properties.IsMiddleButtonPressed ? MouseButton.Middle
            : MouseButton.None;

        if (_pressedButton == MouseButton.None)
        {
            return;
        }

        _pressedAt = e.GetPosition(this);
        _pressedView = _viewport;
        _dragging = false;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);

        if (PanelView.OnHeadset(this) || _pressedAt is not { } from || _pressedView is not { } start)
        {
            return;
        }

        var at = e.GetPosition(this);
        var moved = at - from;

        if (!_dragging && Math.Sqrt((moved.X * moved.X) + (moved.Y * moved.Y)) < DragStart)
        {
            return;
        }

        if (!_dragging)
        {
            _dragging = true;
            e.Pointer.Capture(this);
        }

        Move(_pressedButton == MouseButton.Left
            ? start.Rotated(moved.X * GalaxyViewport.DegreesPerPixel, -moved.Y * GalaxyViewport.DegreesPerPixel)
            : start.Dragged(moved.X, moved.Y, Bounds.Width, Bounds.Height));
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);

        if (_dragging)
        {
            e.Pointer.Capture(null);
        }

        var tapped = !_dragging && _pressedAt is { } from && Distance(from, e.GetPosition(this)) < DragStart;

        _pressedAt = null;
        _pressedView = null;
        _pressedButton = MouseButton.None;
        _dragging = false;

        if (tapped && e.InitialPressMouseButton == MouseButton.Left)
        {
            Pick(e.GetPosition(this));
        }
        else if (tapped && e.InitialPressMouseButton == MouseButton.Right && !PanelView.OnHeadset(this))
        {
            MenuAsked?.Invoke(e.GetPosition(this));
        }
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);

        _pressedAt = null;
        _pressedView = null;
        _pressedButton = MouseButton.None;
        _dragging = false;
    }

    private void Move(GalaxyViewport to)
    {
        if (to == _viewport)
        {
            return;
        }

        View(to);
        ViewportChanged?.Invoke(to);
    }

    private static double Distance(Point a, Point b) => Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2));

    private TextLayout Text(string text, double size, string key, double spacing, string family = Fonts.ChromeFamily) =>
        new(
            text,
            new Typeface(new FontFamily(family), FontStyle.Normal, FontWeight.Medium),
            size,
            Brush(key),
            letterSpacing: spacing);

    private IBrush Brush(string key) =>
        this.TryFindResource(key, ActualThemeVariant, out var found) && found is IBrush brush
            ? brush
            : Brushes.Transparent;
}
