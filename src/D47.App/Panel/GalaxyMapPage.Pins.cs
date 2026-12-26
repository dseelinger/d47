using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D47.App.Controls;
using D47.App.Theming;
using D47.Core.Conversation;
using D47.Core.Journal;
using D47.Core.Knowledge;

namespace D47.App.Panel;

/// <summary>The Galaxy map's right-click menu in the window, its pin and bookmark rows, and the row under the map that a pin search takes (#2788).</summary>
public sealed partial class GalaxyMapPage
{
    public const string MenuName = "Galaxy map";
    public const string PinHere = "Pin here";
    public const string RemovePin = "Remove pin";
    public const string PinWord = "Pin";
    public const string OnThePlane = "On the galactic plane";
    public const string NoPointOnThePlane = "No point on the plane";
    public const string OutsideTheGalaxy = "Outside the galaxy";
    public const string EdgeOnReason = "The view is edge-on. Tilt it to pin a point.";
    public const string OutsideReason = "That point is past the galaxy's edge.";
    public const string NoCommanderReason = "Pins are kept per Commander, and d47 does not know yet who is flying.";
    public const string NoSearchReason = "Finding the nearest system needs galaxy search, which is off. A system drawn on the map can still be pinned.";
    public const string StillSearchingReason = "Still finding the nearest system for the last pin.";
    public const string NoSystemToBookmarkReason = "A bookmark needs a system the map draws.";
    public const string NoCommanderToBookmarkReason = "Bookmarks are kept per Commander, and d47 does not know yet who is flying.";
    public const string EditWord = "Edit";
    public const string DeleteWord = "Delete";
    public const string FindingNearest = "Finding the system nearest that point…";
    public const string PinNotAdded = "Pin not added";
    public const string SearchFailed = "Galaxy search did not answer, so d47 could not find the system nearest that point.";
    public const string NoSystemNear = "Galaxy search has no system near that point. No pin was added.";
    public const string Retry = "Retry";
    public const string ClearPinRowName = "Clear";

    public const double MenuWidth = PointerMenu.PlainWidth;
    public const double MenuWidthWithReason = PointerMenu.ReasonWidth;

    private static readonly Dictionary<string, string> NoCriteria = [];

    private readonly PointerMenu _menu = new(MenuName);
    private readonly Border _pinRow = new() { IsVisible = false, Height = TypeScale.MinimumTarget, VerticalAlignment = VerticalAlignment.Top };
    private readonly WaitingState _pinWait = new(WaitForm.Line, FindingNearest) { IsVisible = false, Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
    private readonly DockPanel _pinFailed = new() { IsVisible = false };
    private readonly DockPanel _pinNone = new() { IsVisible = false };
    private StarPosition? _pinPoint;
    private bool _pinSearching;

    private void BuildPinRow()
    {
        _menu.Closed += ClearPlanePoint;

        var label = Chrome(TypeScale.Meta, ThemeManager.RedKey);
        label.Text = PinNotAdded.ToUpperInvariant();
        label.FontWeight = FontWeight.SemiBold;
        label.LetterSpacing = TypeScale.Meta * Fonts.ChromeTracking;

        var text = RoutingKit.Ink(SearchFailed, Notice.TextSize, ThemeManager.WhiteKey);
        text.VerticalAlignment = VerticalAlignment.Center;
        text.TextTrimming = TextTrimming.CharacterEllipsis;
        ToolTip.SetTip(text, SearchFailed);

        var notice = new Border
        {
            BorderThickness = new Thickness(3, 0, 0, 0),
            Padding = new Thickness(11, 0, 10, 0),
            Child = new DockPanel { Children = { label, text } },
        };
        label.Margin = new Thickness(0, 0, 8, 0);
        DockPanel.SetDock(label, Dock.Left);
        ThemeInk.Bind(notice, Border.BorderBrushProperty, ThemeManager.RedKey);
        ThemeInk.Bind(notice, Border.BackgroundProperty, ThemeManager.RedGroundKey);
        AutomationProperties.SetName(notice, PinNotAdded);

        var retry = Press(Retry, 96);
        retry.Click += (_, _) => RetryPin();

        Ended(_pinFailed, new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, Margin = new Thickness(2, 0, 0, 0), Children = { retry, ClearTile() } }, notice);

        var none = RoutingKit.Ink(NoSystemNear, TypeScale.Secondary, ThemeManager.GreyKey);
        none.VerticalAlignment = VerticalAlignment.Center;
        none.TextTrimming = TextTrimming.CharacterEllipsis;
        none.Margin = new Thickness(12, 0, 0, 0);
        Ended(_pinNone, ClearTile(), none);

        _pinWait.PropertyChanged += (_, e) =>
        {
            if (e.Property == IsVisibleProperty)
            {
                ShowPinRow();
            }
        };

        _pinRow.Child = new Avalonia.Controls.Panel { Children = { _pinWait, _pinFailed, _pinNone } };
        ThemeInk.Bind(_pinRow, Border.BackgroundProperty, ThemeManager.SlabKey);
    }

    private static void Ended(DockPanel row, Control end, Control rest)
    {
        DockPanel.SetDock(end, Dock.Right);
        row.Children.Add(end);
        row.Children.Add(rest);
    }

    private Button ClearTile()
    {
        var clear = Press("✕", TypeScale.MinimumTarget);
        clear.FontSize = TypeScale.ControlLarge;
        AutomationProperties.SetName(clear, ClearPinRowName);
        clear.Click += (_, _) => ClearPinRow();

        return clear;
    }

    /// <summary>The row shows while the wait mark, the failure or the no-system sentence does; it covers what the strip covers.</summary>
    private void ShowPinRow()
    {
        _pinRow.IsVisible = _pinWait.IsVisible || _pinFailed.IsVisible || _pinNone.IsVisible;
        _strip.Opacity = _pinRow.IsVisible ? 0 : 1;
        Cover();
    }

    /// <summary>Hides what the strip and the pin row are drawn over while either shows.</summary>
    private void Cover()
    {
        var covering = _map.Selected is not null || _pinRow.IsVisible;

        foreach (var covered in _replaced)
        {
            covered.Opacity = covering ? 0 : 1;
        }
    }

    /// <summary>Takes the failure or no-system sentence off the row, and the plane point off the map.</summary>
    private void ClearPinRow()
    {
        _pinFailed.IsVisible = false;
        _pinNone.IsVisible = false;

        if (!_pinSearching)
        {
            _pinPoint = null;
            _map.PlanePoint = null;
        }

        ShowPinRow();
    }

    private void OnPinsChanged()
    {
        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(OnPinsChanged);
            return;
        }

        // Another surface put Pins on the map; this one follows.
        if (_memory is { } memory && !_layers.Ticked(StarChartKind.Pins) && memory.Read().Ticked(StarChartKind.Pins))
        {
            TickLayer(StarChartKind.Pins);
            return;
        }

        Refresh();
    }

    /// <summary>Puts <paramref name="kind"/> on the map ticked, over the layers as last saved by any surface, and turns the rail to it.</summary>
    private void TickLayer(StarChartKind kind)
    {
        if (_memory is not null)
        {
            _layers = _memory.Read();
            _range.SelectedIndex = _layers.Range;
        }

        _layers.Tick(kind, true);
        ChooseLayers([.. _layers.OnMap, kind]);

        _railPage = GalaxyMapRailPages.PageOf(_layers.OnMap.Count, _layers.OnMap.ToList().IndexOf(kind));
        Rail();
    }

    private bool InsideTheGalaxy(StarPosition at)
    {
        var extent = GalacticRegions.Extent;

        return at.X >= extent.X0 && at.X <= extent.X1 && at.Z >= extent.Z0 && at.Z <= extent.Z1;
    }

    /// <summary>Opens the menu at <paramref name="at"/>: what is under the pointer, then the pin and bookmark rows for it.</summary>
    private void OpenMenu(Point at)
    {
        var under = _map.Under(at);
        var plane = _map.Viewport.OnPlane(at.X, at.Y, _map.Bounds.Width, _map.Bounds.Height);
        var fid = _commander()?.Identity.FrontierId ?? string.Empty;
        var bookmarks = under.Star is { } system ? BookmarksIn(system.Name) : [];
        var rows = new List<PointerMenuRow>();

        if (bookmarks.Count > 0)
        {
            foreach (var bookmark in bookmarks)
            {
                rows.Add(new($"{EditWord} {bookmark.Name}", () => BookmarkEditAsked?.Invoke(bookmark)));
                rows.Add(new($"{DeleteWord} {bookmark.Name}", () => _bookmarks?.Delete(fid, bookmark.Name), Destructive: true));
            }
        }
        else
        {
            if (!under.Pin)
            {
                var reason = plane is null ? EdgeOnReason
                    : plane is { } point && !InsideTheGalaxy(point) ? OutsideReason
                    : fid.Length == 0 || _pins is null ? NoCommanderReason
                    : under.Star is null && _galaxy() is null ? NoSearchReason
                    : _pinSearching ? StillSearchingReason
                    : null;

                rows.Add(new(
                    PinHere,
                    () =>
                    {
                        if (under.Star is { } drawn)
                        {
                            AddPin(new Pin(drawn.Name, AddressOf(drawn.Name), drawn.At, _now()));
                        }
                        else if (plane is { } point)
                        {
                            _ = SearchForPinAsync(point);
                        }
                    },
                    reason));
            }

            if (_bookmarks is not null)
            {
                rows.Add(new(
                    Bookmark,
                    () =>
                    {
                        if (under.Star is { } drawn)
                        {
                            BookmarkSystem(drawn);
                        }
                    },
                    under.Star is null ? NoSystemToBookmarkReason : fid.Length == 0 ? NoCommanderToBookmarkReason : null));
            }
        }

        if (under.Pin)
        {
            rows.Add(new(
                RemovePin,
                () =>
                {
                    if (under.Star is { } pinned)
                    {
                        _pins?.Remove(fid, pinned.Name);
                    }
                },
                Destructive: true));
        }

        _menu.Open(at, _map.Bounds.Size, MenuHead(under, plane), rows);

        if (!_pinSearching && _pinPoint is null)
        {
            _map.PlanePoint = under.Star is null ? plane : null;
        }
    }

    /// <summary>Raised by a bookmark's Edit row with the bookmark to edit.</summary>
    public event Action<Bookmark>? BookmarkEditAsked;

    /// <summary>The bookmarks the shown Commander has in <paramref name="system"/>, global ones included, newest first.</summary>
    private IReadOnlyList<Bookmark> BookmarksIn(string system)
    {
        var fid = _commander()?.Identity.FrontierId ?? string.Empty;

        return _bookmarks is null || fid.Length == 0
            ? []
            : [.. _bookmarks.For(fid).Where(bookmark => string.Equals(bookmark.System, system, StringComparison.OrdinalIgnoreCase))];
    }

    /// <summary>The line naming what is under the pointer.</summary>
    private Control MenuHead(GalaxyMapUnder under, StarPosition? plane)
    {
        Control what;

        if (under.Star is { } star)
        {
            var here = _current is not null && string.Equals(star.Name, _current, StringComparison.OrdinalIgnoreCase);
            what = PointerMenu.HeadName(star.Name, here ? ThemeManager.CyanKey : ThemeManager.AKey, MenuWidth - 20 - (under.Pin ? 40 : 0));
        }
        else
        {
            what = PointerMenu.HeadWord(plane is null ? NoPointOnThePlane : InsideTheGalaxy(plane.Value) ? OnThePlane : OutsideTheGalaxy);
        }

        return under.Pin ? PointerMenu.Head(PointerMenu.HeadWord(PinWord), what) : PointerMenu.Head(what);
    }

    /// <summary>Takes the menu's plane point off the map, unless a pin search is using it.</summary>
    private void ClearPlanePoint()
    {
        if (!_pinSearching && _pinPoint is null)
        {
            _map.PlanePoint = null;
        }
    }

    /// <summary>The system's address from the Commander's travels; null where they have not been there.</summary>
    private long? AddressOf(string system)
    {
        var fid = _commander()?.Identity.FrontierId ?? string.Empty;

        return (_travel() is { } log && fid.Length > 0 ? log.Steps(fid) : [])
            .LastOrDefault(step => string.Equals(step.System, system, StringComparison.OrdinalIgnoreCase))?.SystemAddress;
    }

    /// <summary>Puts Pins on the map ticked, adds the pin unless its system has one, and selects that system.</summary>
    private void AddPin(Pin pin)
    {
        var fid = _commander()?.Identity.FrontierId ?? string.Empty;

        if (_pins is null || fid.Length == 0)
        {
            return;
        }

        ClearPinRow();

        if (!_layers.Ticked(StarChartKind.Pins))
        {
            TickLayer(StarChartKind.Pins);
        }

        _pins.Add(fid, pin);
        Refresh();

        var held = _pins.Find(fid, pin.System, pin.SystemAddress) ?? pin;
        _map.Select(new GalaxyMapStar(held.System, held.At));
    }

    private void RetryPin()
    {
        if (_pinPoint is { } point && !_pinSearching)
        {
            _ = SearchForPinAsync(point);
        }
    }

    /// <summary>Asks galaxy search for the system nearest <paramref name="point"/> and pins it; the row says what happened when it does not.</summary>
    private async Task SearchForPinAsync(StarPosition point)
    {
        if (_galaxy() is not { } galaxy)
        {
            return;
        }

        _pinPoint = point;
        _map.PlanePoint = point;
        _pinSearching = true;
        _pinFailed.IsVisible = false;
        _pinNone.IsVisible = false;
        ShowPinRow();

        SystemSummary? found = null;
        var failed = false;

        try
        {
            await Waiting.While(_pinWait, PanelView.WaitSoundOf(this), async () => found = await Task.Run(() => NearestAsync(galaxy, point)));
        }
        catch (Exception)
        {
            failed = true;
        }
        finally
        {
            _pinSearching = false;
        }

        if (failed || found is not { Position: { } at } system)
        {
            _pinFailed.IsVisible = failed;
            _pinNone.IsVisible = !failed;
            ShowPinRow();
            return;
        }

        AddPin(new Pin(system.Name, system.SystemAddress, at, _now()));
    }

    private static async Task<SystemSummary?> NearestAsync(IGalaxyService galaxy, StarPosition point)
    {
        if (!GalaxyQuery.TryParse(null, NoCriteria, 1, out var query, out _))
        {
            return null;
        }

        var answer = await galaxy.SearchAsync(query with { ReferencePosition = point }, CancellationToken.None).ConfigureAwait(false);

        return answer.Systems.FirstOrDefault(system => system.Position is not null);
    }
}
