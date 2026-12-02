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
using D47.Core.Journal;
using D47.Core.Knowledge;

namespace D47.App.Panel;

/// <summary>The Galaxy map's right-click menu in the window, Pin here and Remove pin, and the row under the map that a pin search takes (#2788).</summary>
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
    public const string FindingNearest = "Finding the system nearest that point…";
    public const string PinNotAdded = "Pin not added";
    public const string SearchFailed = "Galaxy search did not answer, so d47 could not find the system nearest that point.";
    public const string NoSystemNear = "Galaxy search has no system near that point. No pin was added.";
    public const string Retry = "Retry";
    public const string ClearPinRowName = "Clear";

    public const double MenuWidth = 216;
    public const double MenuWidthWithReason = 236;

    private static readonly Dictionary<string, string> NoCriteria = [];

    private readonly Border _menu = new() { IsVisible = false, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
    private readonly Border _pinRow = new() { IsVisible = false, Height = TypeScale.MinimumTarget, VerticalAlignment = VerticalAlignment.Top };
    private readonly WaitingState _pinWait = new(WaitForm.Line, FindingNearest) { IsVisible = false, Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
    private readonly DockPanel _pinFailed = new() { IsVisible = false };
    private readonly DockPanel _pinNone = new() { IsVisible = false };
    private StarPosition? _pinPoint;
    private bool _pinSearching;

    private void BuildPinRow()
    {
        AutomationProperties.SetName(_menu, MenuName);
        ThemeInk.Bind(_menu, Border.BackgroundProperty, ThemeManager.BarKey);
        ThemeInk.Bind(_menu, Border.BorderBrushProperty, ThemeManager.AKey);
        _menu.BorderThickness = new Thickness(1);
        _menu.Padding = new Thickness(2);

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
            TickPins();
            return;
        }

        Refresh();
    }

    /// <summary>Puts Pins on the map ticked, over the layers as last saved by any surface, and turns the rail to it.</summary>
    private void TickPins()
    {
        if (_memory is not null)
        {
            _layers = _memory.Read();
            _range.SelectedIndex = _layers.Range;
        }

        _layers.Tick(StarChartKind.Pins, true);
        ChooseLayers([.. _layers.OnMap, StarChartKind.Pins]);

        _railPage = GalaxyMapRailPages.PageOf(_layers.OnMap.Count, _layers.OnMap.ToList().IndexOf(StarChartKind.Pins));
        Rail();
    }

    private bool InsideTheGalaxy(StarPosition at)
    {
        var extent = GalacticRegions.Extent;

        return at.X >= extent.X0 && at.X <= extent.X1 && at.Z >= extent.Z0 && at.Z <= extent.Z1;
    }

    /// <summary>Opens the menu at <paramref name="at"/>: what is under the pointer, and Pin here or Remove pin.</summary>
    private void OpenMenu(Point at)
    {
        var under = _map.Under(at);
        var plane = _map.Viewport.OnPlane(at.X, at.Y, _map.Bounds.Width, _map.Bounds.Height);
        var fid = _commander()?.Identity.FrontierId ?? string.Empty;

        string? reason = null;

        if (!under.Pin)
        {
            reason = plane is null ? EdgeOnReason
                : plane is { } point && !InsideTheGalaxy(point) ? OutsideReason
                : fid.Length == 0 || _pins is null ? NoCommanderReason
                : under.Star is null && _galaxy() is null ? NoSearchReason
                : _pinSearching ? StillSearchingReason
                : null;
        }

        var row = Press(under.Pin ? RemovePin : PinHere, MenuWidth);
        row.Width = double.NaN;
        row.HorizontalAlignment = HorizontalAlignment.Stretch;
        row.HorizontalContentAlignment = HorizontalAlignment.Left;
        row.Padding = new Thickness(12, 0);
        row.IsEnabled = reason is null;

        if (under.Pin)
        {
            row.Classes.Add("destructive");
        }

        row.Click += (_, _) =>
        {
            CloseMenu();

            if (under.Pin && under.Star is { } pinned)
            {
                _pins?.Remove(fid, pinned.Name);
            }
            else if (under.Star is { } drawn)
            {
                AddPin(new Pin(drawn.Name, AddressOf(drawn.Name), drawn.At, _now()));
            }
            else if (plane is { } point)
            {
                _ = SearchForPinAsync(point);
            }
        };

        var lines = new StackPanel { Spacing = 2, Children = { MenuHead(under, plane), row } };

        if (reason is not null)
        {
            var why = RoutingKit.Ink(reason, 13, ThemeManager.GreyKey, wrap: true);
            why.FontFamily = new FontFamily(Fonts.ProseFamily);
            why.MaxWidth = double.PositiveInfinity;
            why.LineHeight = 13 * 1.4;
            why.Margin = new Thickness(10, 4, 10, 8);
            lines.Children.Add(why);
        }

        _menu.Child = lines;
        _menu.Width = reason is null ? MenuWidth : MenuWidthWithReason;
        _menu.IsVisible = true;
        _menu.Measure(new Size(_menu.Width, double.PositiveInfinity));

        var size = _menu.DesiredSize;
        var left = at.X + size.Width > _map.Bounds.Width ? at.X - size.Width : at.X;
        var top = at.Y + size.Height > _map.Bounds.Height ? at.Y - size.Height : at.Y;

        _menu.Margin = new Thickness(Math.Max(0, left), Math.Max(0, top), 0, 0);

        if (!_pinSearching && _pinPoint is null)
        {
            _map.PlanePoint = under.Star is null ? plane : null;
        }
    }

    /// <summary>The 24 px line naming what is under the pointer.</summary>
    private Control MenuHead(GalaxyMapUnder under, StarPosition? plane)
    {
        var head = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Height = 24, Margin = new Thickness(10, 0) };

        if (under.Pin)
        {
            head.Children.Add(HeadWord(PinWord));
        }

        if (under.Star is { } star)
        {
            var here = _current is not null && string.Equals(star.Name, _current, StringComparison.OrdinalIgnoreCase);
            var name = Chrome(TypeScale.Meta, here ? ThemeManager.CyanKey : ThemeManager.AKey);
            name.Text = star.Name.ToUpperInvariant();
            name.TextTrimming = TextTrimming.CharacterEllipsis;
            name.MaxWidth = MenuWidth - 20 - (under.Pin ? 40 : 0);
            head.Children.Add(name);

            return head;
        }

        head.Children.Add(HeadWord(plane is null ? NoPointOnThePlane : InsideTheGalaxy(plane.Value) ? OnThePlane : OutsideTheGalaxy));

        return head;
    }

    private static TextBlock HeadWord(string word)
    {
        var text = Chrome(TypeScale.MetaSmall, ThemeManager.GreyKey);
        text.Text = word.ToUpperInvariant();
        text.LetterSpacing = TypeScale.MetaSmall * Fonts.ChromeTracking;

        return text;
    }

    private void CloseMenu()
    {
        if (!_menu.IsVisible)
        {
            return;
        }

        _menu.IsVisible = false;
        _menu.Child = null;

        if (!_pinSearching && _pinPoint is null)
        {
            _map.PlanePoint = null;
        }
    }

    /// <summary>A press anywhere but on the menu closes it; a press on the map then acts as it would.</summary>
    private void CloseMenuOutside(PointerPressedEventArgs e)
    {
        if (_menu.IsVisible && !(e.Source is Visual source && (ReferenceEquals(source, _menu) || _menu.IsVisualAncestorOf(source))))
        {
            CloseMenu();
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
            TickPins();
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
