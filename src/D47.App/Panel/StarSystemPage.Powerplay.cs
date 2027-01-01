using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using D47.App.Controls;
using D47.App.Theming;
using D47.Core.Knowledge;

namespace D47.App.Panel;

/// <summary>A state filter the NEARBY POWERPLAY SYSTEMS list offers.</summary>
public sealed record PowerplayStateFilter(string Label, string? State)
{
    public static readonly IReadOnlyList<PowerplayStateFilter> All =
    [
        new("All", null),
        new("Exploited", "Exploited"),
        new("Fortified", "Fortified"),
        new("Stronghold", "Stronghold"),
    ];

    public bool Holds(PowerplayNeighbour system) =>
        State is null || string.Equals(system.State, State, StringComparison.OrdinalIgnoreCase);
}

public sealed partial class StarSystemPage
{
    public const string NoPowerplay = "This system has no Powerplay presence.";

    public const string NoNeighbours = "No Powerplay system is listed here.";

    public const string PowerplayTable = "StarSystem.Powerplay";

    private enum Nearby
    {
        None,
        Asking,
        Ready,
        Failed,
    }

    /// <summary>The neighbours table's columns, each sortable from its header.</summary>
    public static readonly IReadOnlyList<SortColumn<PowerplayNeighbour>> NeighbourHeads =
    [
        SortColumn<PowerplayNeighbour>.Text("System", system => system.Name),
        SortColumn<PowerplayNeighbour>.Figure("Distance", system => (double?)system.Distance, SortDirection.Ascending),
        SortColumn<PowerplayNeighbour>.Text("State", system => system.State),
        SortColumn<PowerplayNeighbour>.Text("Controlling power", system => system.ControllingPower),
        SortColumn<PowerplayNeighbour>.Figure("Control progress", system => system.ControlProgress, SortDirection.Descending),
    ];

    /// <summary>The default order: nearest first, as Spansh returns it.</summary>
    public static readonly SortOrder ByDistance = new(1, SortDirection.Ascending);

    private ArrangedTable<PowerplayNeighbour>? _neighbourColumns;
    private Nearby _nearby;
    private PowerplayNeighbourhood? _neighbours;
    private string? _neighbourFailure;
    private double _reach;
    private int _stateFilter;
    private CancellationTokenSource? _nearbyRequest;
    private Border? _neighbourList;

    /// <summary>"6.12 ly", two decimals.</summary>
    public static string DistanceText(double lightYears) =>
        lightYears.ToString("0.00", CultureInfo.InvariantCulture) + " ly";

    /// <summary>"53.6%", one decimal.</summary>
    public static string ProgressText(double? progress) => InfluenceText(progress);

    private static string Number(long? value) =>
        value is { } figure ? figure.ToString("N0", CultureInfo.InvariantCulture) : Dash;

    private void ResetNearby()
    {
        _nearbyRequest?.Cancel();
        _nearbyRequest?.Dispose();
        _nearbyRequest = null;
        _nearby = Nearby.None;
        _neighbours = null;
        _neighbourFailure = null;
        _stateFilter = 0;
    }

    /// <summary>Asks for the neighbours when none are held or in flight for this system.</summary>
    private void AskNearby(StarSystemProfile profile)
    {
        if (_nearby is Nearby.Asking or Nearby.Ready)
        {
            return;
        }

        _reach = PowerplayNeighbourhood.PowerplayReach(profile.Powerplay?.State);
        _nearby = Nearby.Asking;
        _neighbourFailure = null;

        var request = _nearbyRequest = new CancellationTokenSource();
        _ = FetchNearby(profile.Name, _reach, request);
    }

    private async Task FetchNearby(string system, double reach, CancellationTokenSource request)
    {
        var token = request.Token;
        PowerplayNeighbourhood? found = null;
        string? failure = null;

        try
        {
            found = await Task.Run(() => _surface.Systems.PowerplayNearAsync(system, reach, token), token)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (GalaxyUnavailableException ex)
        {
            failure = ex.Message;
        }
        catch (Exception)
        {
            failure = Unreadable;
        }

        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            if (!ReferenceEquals(request, _nearbyRequest))
            {
                return;
            }

            _nearbyRequest = null;
            request.Dispose();
            _neighbours = found;
            _neighbourFailure = failure;
            _nearby = failure is null ? Nearby.Ready : Nearby.Failed;

            if (_section == Section.Powerplay && _view == View.Ready)
            {
                Draw();
            }
        });
    }

    private StackPanel Powerplay(StarSystemProfile profile)
    {
        var page = new StackPanel { Spacing = 24 };

        page.Children.Add(profile.Powerplay is { } standing
            ? PowerplayFigures(standing)
            : Sentence(NoPowerplay, ThemeManager.WhiteKey));
        page.Children.Add(NearbyGroup());

        return page;
    }

    private static Control PowerplayFigures(PowerplayStanding standing)
    {
        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,*,*"),
            RowDefinitions = new RowDefinitions("Auto,Auto"),
            ColumnSpacing = Gaps.Tile,
            RowSpacing = Gaps.Tile,
        };

        Place(grid, 0, 0, 1, StatTile.Build("Controlling power", standing.ControllingPower ?? Dash, StatInk.Name));
        Place(grid, 0, 1, 1, StatTile.Build("State", standing.State ?? Dash));
        Place(grid, 0, 2, 1, Progress(standing.ControlProgress));
        Place(grid, 1, 0, 1, StatTile.Build("Reinforcement", Number(standing.Reinforcement), StatInk.Number));
        Place(grid, 1, 1, 1, StatTile.Build("Undermining", Number(standing.Undermining), StatInk.Number));
        Place(grid, 1, 2, 1, StatTile.Build(
            "Powers present",
            standing.Powers.Count > 0 ? string.Join(" · ", standing.Powers) : Dash,
            StatInk.Name));

        return grid;
    }

    private static Border Progress(double? progress)
    {
        var figure = new TextBlock
        {
            Text = ProgressText(progress),
            FontFamily = new FontFamily(Fonts.MonoFamily),
            FontSize = StatTile.ValueSize,
            FontWeight = FontWeight.Medium,
        };
        ThemeInk.Bind(figure, TextBlock.ForegroundProperty, ThemeManager.AKey);

        var track = Gauge.Track(progress ?? 0, ThemeManager.AKey);
        track.Margin = new Thickness(0, 4, 0, 0);

        var tile = new Border
        {
            Padding = new Thickness(14, 10),
            Child = new StackPanel { Spacing = 2, Children = { Caption("Control progress", ThemeManager.GreyKey), figure, track } },
        };
        ThemeInk.Bind(tile, Border.BackgroundProperty, ThemeManager.SlabKey);

        return tile;
    }

    private StackPanel NearbyGroup()
    {
        var total = _neighbours?.Total;
        var head = GroupHead(
            "Nearby Powerplay systems",
            $"Within {_reach.ToString("0", CultureInfo.InvariantCulture)} ly. Choose one to open it here.",
            total?.ToString(CultureInfo.InvariantCulture));
        var group = new StackPanel { Spacing = 10, Children = { head } };

        switch (_nearby)
        {
            case Nearby.Failed:
                group.Children.Add(new Notice
                {
                    Label = "The galaxy search didn't answer",
                    Text = _neighbourFailure,
                    MaxWidth = 760,
                    HorizontalAlignment = HorizontalAlignment.Left,
                });
                break;

            case Nearby.Ready when _neighbours is { } near:
                group.Children.Add(StateSwitch(near));
                _neighbourList = new Border { Child = NeighbourTable(near) };
                group.Children.Add(_neighbourList);
                break;

            default:
                group.Children.Add(Sentence(
                    $"Asking for Powerplay systems near {_opened?.Name}.", ThemeManager.WhiteKey));
                break;
        }

        return group;
    }

    private Segment StateSwitch(PowerplayNeighbourhood near)
    {
        var filters = PowerplayStateFilter.All;

        var segment = new Segment
        {
            ItemsSource =
            [
                .. filters.Select(filter =>
                    $"{filter.Label} {near.Systems.Count(filter.Holds).ToString(CultureInfo.InvariantCulture)}"),
            ],
            SelectedIndex = _stateFilter,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        Avalonia.Automation.AutomationProperties.SetName(segment, "Powerplay state");
        segment.SelectionChanged += (_, _) =>
        {
            _stateFilter = segment.SelectedIndex;

            ShowNeighbours();
        };

        return segment;
    }

    /// <summary>Redraws the neighbours table alone, when the state filter or the sort changes.</summary>
    private void ShowNeighbours()
    {
        if (_neighbourList is not null && _neighbours is { } near)
        {
            _neighbourList.Child = NeighbourTable(near);
            _redrawn = true;
        }
    }

    private ArrangedTable<PowerplayNeighbour> NeighbourColumns
    {
        get
        {
            if (_neighbourColumns is null)
            {
                _neighbourColumns = new ArrangedTable<PowerplayNeighbour>(
                    PowerplayTable, NeighbourFields(), ColumnArrangements, Widths, 12, sortedByDefault: "Distance", headName: "NeighbourHead");
                _neighbourColumns.Changed += ShowNeighbours;
            }

            return _neighbourColumns;
        }
    }

    private IReadOnlyList<TableField<PowerplayNeighbour>> NeighbourFields() =>
    [
        Headed(NeighbourHeads[0], new TableColumn("System", ColumnFit.Fill) { Min = 120 }, system => CopyGlyph.LinkBeside(Ellipsed(system.Name, TypeScale.ControlLarge, FontWeight.SemiBold, ThemeManager.AKey), system.Name, _copy)),
        Headed(NeighbourHeads[1], new TableColumn("Distance"), system => Mono(DistanceText(system.Distance), ThemeManager.AKey)),
        Headed(NeighbourHeads[2], new TableColumn("State"), system => Ellipsed(system.State ?? Dash, TypeScale.Control, FontWeight.Medium, ThemeManager.AKey))
            with { Filters = [ValueLists.One<PowerplayNeighbour>("State", system => system.State, "No state")] },
        Headed(NeighbourHeads[3], new TableColumn("Power", ColumnFit.Fill) { Min = 100 }, system => TableCells.Wraps(Ellipsed(system.ControllingPower ?? Dash, TypeScale.Control, FontWeight.Medium, ThemeManager.WhiteKey)))
            with { Filters = [ValueLists.One<PowerplayNeighbour>("Power", system => system.ControllingPower, "No Power")] },
        Headed(NeighbourHeads[4], new TableColumn("Progress"), system => Influence(system.ControlProgress)),
        Added(
            "Powers",
            new TableColumn("Powers", ColumnFit.Fill) { Min = 140 },
            system => TableCells.List(system.Powers),
            SortColumn<PowerplayNeighbour>.Figure<int>("Powers", system => system.Powers.Count, SortDirection.Descending))
            with { Filters = [ValueLists.Many<PowerplayNeighbour>("Powers", system => system.Powers, "No Powers")] },
    ];

    private void CloseColumnBars()
    {
        _factionColumns?.Reopen();
        _stationColumns?.Reopen();
        _neighbourColumns?.Reopen();
    }

    internal StackPanel NeighbourTable(PowerplayNeighbourhood near)
    {
        var columns = NeighbourColumns;
        columns.Refresh();

        IReadOnlyList<PowerplayNeighbour> listed = [.. near.Systems.Where(PowerplayStateFilter.All[_stateFilter].Holds)];
        var shown = columns.Shown(listed);
        var table = new StackPanel { Spacing = Gaps.Tile };

        table.Children.Add(LedgerTables.Arranger(columns, listed, Prompts));

        var header = columns.Header();
        header.MinHeight = TypeScale.MinimumTarget;
        header.Margin = new Thickness(12, 0);

        var rows = new StackPanel { Spacing = Gaps.Tile, Children = { header } };

        if (ColumnFilter.Empty(columns, listed) is { } hidden)
        {
            rows.Children.Add(hidden);
        }

        foreach (var system in shown)
        {
            var row = NeighbourRow(system, columns);
            row.IsVisible = !ColumnFilter.HidesRows(columns);
            rows.Children.Add(row);
        }

        table.Children.Add(columns.Headset ? rows : new TableScroll(columns.Layout, rows));

        if (listed.Count == 0)
        {
            var none = Sentence(NoNeighbours, ThemeManager.WhiteKey);
            none.Margin = new Thickness(0, 10, 0, 0);
            table.Children.Add(none);
        }

        var showing = Caption(
            $"Showing {shown.Count} of {near.Total}. At most {PowerplayNeighbourhood.Limit} are listed.", ThemeManager.GreyKey);
        showing.Margin = new Thickness(0, 8, 0, 0);
        Avalonia.Automation.AutomationProperties.SetName(showing, $"Showing {shown.Count} of {near.Total}");
        table.Children.Add(showing);

        return table;
    }

    private Border NeighbourRow(PowerplayNeighbour system, ArrangedTable<PowerplayNeighbour> columns)
    {
        var row = new Border
        {
            MinHeight = TypeScale.MinimumTarget,
            Padding = new Thickness(12, 0),
            Child = columns.Row(system),
        };
        MaterialsPage.Hover(row);
        MaterialsPage.Pressable(row, () => Look(system.Name));
        Avalonia.Automation.AutomationProperties.SetName(row, system.Name);

        return row;
    }
}
