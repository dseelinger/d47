using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using D47.App.Controls;
using D47.App.Theming;
using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Journal;
using D47.Core.Powerplay;

namespace D47.App.Panel;

/// <summary>What the Powerplay page reads, and the registry it calls the order tools through.</summary>
public sealed record PowerplaySources(
    Func<CommanderGameState?> State,
    Func<PowerplayOrdersSnapshot?> Orders,
    PowerplayOrderStore OrderStore,
    PowerplayAssignmentStore Assignments,
    CapabilityRegistry Tools)
{
    public Func<DateTimeOffset> Now { get; init; } = () => DateTimeOffset.UtcNow;
}

/// <summary>
/// Commander › Powerplay: the pledged Power's ranked orders, the order taken and the week's assignments as last read.
/// It reads the orders snapshot and the two stores and computes nothing; its tiles call the order tools as the Commander.
/// </summary>
public sealed class PowerplayPage : UserControl, IPageSummary, IPageSection, IFilterablePage
{
    public const string RootKey = "powerplay";

    public const string OrdersTableId = "Commander.Powerplay.Orders";
    public const string AssignmentsTableId = "Commander.Powerplay.Assignments";
    public const string OrdersHeadName = "PowerplayOrdersHead";
    public const string AssignmentsHeadName = "PowerplayAssignmentsHead";
    public const string SectionsName = "PowerplaySections";
    public const string NoticeName = "PowerplayNotice";
    public const string MessageName = "PowerplayMessage";
    public const string TakenName = "PowerplayTaken";
    public const string NextOrderName = "PowerplayNextOrder";
    public const string DropOrderName = "PowerplayDropOrder";
    public const string TakeTopName = "PowerplayTakeTop";
    public const string NoneTakenName = "PowerplayNoneTaken";
    public const string PreviousName = "PowerplayPrevious";
    public const string NextName = "PowerplayNext";
    public const string WaitingName = "PowerplayWaiting";

    /// <summary>The name of the TAKE tile on an order's row.</summary>
    public static string TakeName(PowerplayOrder order) => $"PowerplayTake.{order.System}";

    private const double ProseWidth = 900;

    private readonly PowerplaySources _sources;
    private readonly bool _headset;
    private readonly ColumnWidthMemory? _columnWidths;
    private readonly Func<string, Task<bool>>? _copy;
    private readonly ColumnArrangementMemory? _arrangements;
    private readonly CampaignNote _note;
    private readonly StackPanel _body = new() { Spacing = 20 };
    private readonly Segment _segment;
    private readonly Border _sectionSlot = new();
    private readonly PageSectionWord _sectionWord = new();
    private readonly PanelPrompts? _prompts;

    private ArrangedTable<PowerplayOrderRow>? _orderColumns;
    private ArrangedTable<PowerplayAssignment>? _assignmentColumns;
    private string _query = string.Empty;
    private int _section;
    private int _page;
    private bool _pledgedShown;

    private object? _seen;
    private long _seenMinute;

    private CommanderGameState? _state;
    private DateTimeOffset _now;
    private string? _power;
    private PowerplayOrdersSnapshot? _held;
    private PowerplayOrdersSnapshot? _usable;
    private TakenOrder? _taken;
    private IReadOnlyList<PowerplayAssignment> _assignments = [];

    public PowerplayPage(
        PowerplaySources sources,
        bool headset = false,
        ColumnWidthMemory? columnWidths = null,
        Func<string, Task<bool>>? copy = null,
        CampaignNote? note = null,
        ColumnArrangementMemory? columnArrangements = null,
        PanelPrompts? prompts = null)
    {
        _prompts = prompts;
        _sources = sources;
        _note = note ?? new CampaignNote();
        _headset = headset;
        _columnWidths = columnWidths;
        _copy = headset ? null : copy;
        _arrangements = columnArrangements;

        _segment = new Segment
        {
            Name = SectionsName,
            ItemsSource = PowerplayModel.Sections,
            SelectedIndex = PowerplayModel.OrdersSection,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Height = headset ? TypeScale.MinimumTarget : Segment.StatusHeight,
        };
        _segment.SelectionChanged += (_, _) =>
        {
            _sectionWord.Choose();
            ShowSection(_segment.SelectedIndex);
        };

        Margin = new Thickness(14);
        Content = LoadoutPages.Scrolling(_body);
        Draw();
    }

    public string Summary { get; private set; } = string.Empty;

    public event EventHandler? SummaryChanged;

    public string OpenSection => _sectionWord.Word;

    public string OpenSectionId => _sectionWord.Id;

    bool IPageSection.SectionChosen => _sectionWord.Chosen;

    public event EventHandler? OpenSectionChanged
    {
        add => _sectionWord.Changed += value;
        remove => _sectionWord.Changed -= value;
    }

    public bool OpenSectionById(string id)
    {
        var index = PowerplayModel.Sections.ToList().IndexOf(id);

        if (index < 0)
        {
            return false;
        }

        _sectionWord.Unchoose();

        if (index != _section)
        {
            _segment.SelectedIndex = index;
            ShowSection(index);
        }

        return true;
    }

    public bool Filters => _power is not null && (_section == PowerplayModel.OrdersSection ? _usable?.Orders.Count > 0 : _assignments.Count > 0);

    public string FilterPlaceholder => "Search system";

    public void Filter(string? query)
    {
        if (PageKit.Retarget(query, ref _query))
        {
            _page = 0;
            FillSection();
        }
    }

    /// <summary>Redraws when the orders, the order taken, the assignments, the Power, the message or the minute has changed.</summary>
    public bool Tick()
    {
        Read();

        if (Key().Equals(_seen) && PageKit.Minute(_now) == _seenMinute)
        {
            return false;
        }

        Draw();

        return true;
    }

    private void Read()
    {
        _state = _sources.State();
        _now = _sources.Now();
        _power = _state?.Pledge is { IsPledged: true } pledge ? pledge.Power : null;

        var frontier = _state?.Identity.FrontierId;
        var snapshot = _sources.Orders();

        _held = _power is not null
            && snapshot is not null
            && string.Equals(snapshot.FrontierId, frontier, StringComparison.Ordinal)
            && string.Equals(snapshot.Power, _power, StringComparison.OrdinalIgnoreCase)
                ? snapshot
                : null;
        _usable = _held is { ListsFetchedAt: not null } ? _held : null;
        _taken = PowerplayOrderTaking.Current(_state, _sources.OrderStore, _now);

        _assignments = _power is not null && frontier is { Length: > 0 }
            ? _sources.Assignments.Assignments(frontier, PowerplayCapability.CycleStart(_now))
            : [];
    }

    private (string?, PowerplayOrdersSnapshot?, TakenOrder?, string?, string, string) Key() =>
        (_power, _held, _taken, _note.Text, Signature(_assignments), _state?.Location.StarSystem ?? string.Empty);

    private static string Signature(IReadOnlyList<PowerplayAssignment> rows) =>
        string.Join('|', rows.Select(row => $"{row.Row}:{row.Activity}:{row.System}:{row.Progress}/{row.Target}:{row.Read.ToUnixTimeSeconds()}"));

    private void ShowSection(int index)
    {
        StopArranging();
        _section = index;
        _page = 0;
        FillSection();
        ReportSection();
    }

    private void ReportSection()
    {
        var section = _pledgedShown && _segment.Parent is not null && _section >= 0 && _section < PowerplayModel.Sections.Count
            ? PowerplayModel.Sections[_section]
            : string.Empty;
        _sectionWord.Set(this, section, section);
    }

    private void StopArranging()
    {
        _orderColumns?.Reopen();
        _assignmentColumns?.Reopen();
    }

    private void Draw()
    {
        Read();
        _seen = Key();
        _seenMinute = PageKit.Minute(_now);

        var summary = PowerplayModel.Summary(_power, _headset);

        if (summary != Summary)
        {
            Summary = summary;
            SummaryChanged?.Invoke(this, EventArgs.Empty);
        }

        if (_segment.Parent is Avalonia.Controls.Panel owner)
        {
            owner.Children.Remove(_segment);
        }

        if (_sectionSlot.Parent is Avalonia.Controls.Panel slotOwner)
        {
            slotOwner.Children.Remove(_sectionSlot);
        }

        _body.Children.Clear();
        _sectionSlot.Child = null;
        _pledgedShown = _power is not null;

        var column = new StackPanel { Spacing = 20, MaxWidth = _headset ? double.PositiveInfinity : ProseWidth, HorizontalAlignment = HorizontalAlignment.Left };
        _body.Children.Add(column);

        if (_power is null)
        {
            column.Children.Add(Grey(PowerplayModel.NotPledgedText));
            _sectionWord.Set(this, string.Empty, string.Empty);

            return;
        }

        column.Children.Add(Frame());

        if (_note.Text is { } message)
        {
            var line = Typeset.Prose(message, TypeScale.Description, ThemeManager.WarnKey, wrap: true);
            line.Name = MessageName;
            column.Children.Add(line);
        }

        _body.Children.Add(_segment);
        _body.Children.Add(_sectionSlot);
        FillCounts();
        FillSection();
        ReportSection();
    }

    private Control Frame()
    {
        var grid = new Grid { ColumnSpacing = Gaps.Tile, ColumnDefinitions = new ColumnDefinitions("*,*,*") };

        Place(grid, 0, Datum("Pledged to", Typeset.Chrome(_power!, TypeScale.Body, ThemeManager.WhiteKey, weight: FontWeight.Medium, trimming: TextTrimming.CharacterEllipsis)));

        if (_section == PowerplayModel.AssignmentsSection)
        {
            var read = _assignments.Count == 0 ? (DateTimeOffset?)null : _assignments.Max(row => row.Read);

            Place(grid, 1, Datum("Assignments read", Mono(read is { } at ? $"{PowerplayModel.Clock(at)} · THIS CYCLE" : PowerplayModel.Dash, read is null)));
            Place(grid, 2, Datum(
                "Rows read",
                Mono(_assignments.Count == 0 ? PowerplayModel.Dash : $"{_assignments.Count} OF {PowerplayAssignmentStore.Rows}", _assignments.Count == 0)));
        }
        else
        {
            Place(grid, 1, Datum("Lists fetched", Mono(PowerplayModel.TimeAndAge(_usable?.ListsFetchedAt, _now), _usable is null)));
            Place(grid, 2, Datum("Orders ranked", Mono(PowerplayModel.TimeAndAge(_usable?.ComputedAt, _now), _usable?.ComputedAt is null)));
        }

        return grid;
    }

    private static TextBlock Mono(string text, bool grey) =>
        Typeset.Mono(text, TypeScale.Small, grey ? ThemeManager.GreyKey : ThemeManager.WhiteKey);

    private void FillCounts()
    {
        if (_headset)
        {
            return;
        }

        var orders = _usable?.Orders.Count ?? 0;

        _segment.Statuses =
        [
            new ChoiceStatus(PowerplayModel.OrdersCount(orders), ChoiceTone.Grey),
            new ChoiceStatus(PowerplayModel.AssignmentsCount(_assignments.Count), ChoiceTone.Grey),
        ];
    }

    private void FillSection()
    {
        if (_power is null)
        {
            return;
        }

        if (_body.Children.FirstOrDefault() is StackPanel { Children.Count: > 0 } top && top.Children[0] is Grid)
        {
            top.Children[0] = Frame();
        }

        _sectionSlot.Child = _section == PowerplayModel.AssignmentsSection ? AssignmentsSection() : OrdersSection();
    }

    private StackPanel OrdersSection()
    {
        var panel = new StackPanel { Spacing = 20 };

        if (_held is { Failure: { } failure } failed)
        {
            panel.Children.Add(new Notice(NoticeLevel.Warning)
            {
                Name = NoticeName,
                Label = PowerplayModel.FailedLabel,
                Text = PowerplayModel.FailedText(failed, _now),
                Detail = failure,
            });
        }

        if (_usable is not { } snapshot)
        {
            panel.Children.Add(NothingFetched());

            return panel;
        }

        var rows = PowerplayModel.OrderRows(snapshot, _taken);

        if (_taken is not null || rows.Count > 0)
        {
            panel.Children.Add(TakenBlock(rows));
        }

        if (rows.Count == 0)
        {
            panel.Children.Add(Grey(PowerplayModel.NoOrdersText(snapshot.Power)));

            return panel;
        }

        panel.Children.Add(OrdersTable(rows));

        if (!_headset || rows.Count <= FactionModel.PageSize)
        {
            panel.Children.Add(Grey(PowerplayModel.OrdersHint(snapshot.Power, snapshot.Around, _headset), TypeScale.Description));
        }

        return panel;
    }

    private Control NothingFetched()
    {
        if (_held is { Failure: null } && _state?.Location.StarSystem is { Length: > 0 })
        {
            var mark = new WaitingState(WaitForm.Body, PowerplayModel.FetchingText(_power!)) { Name = WaitingName };

            return mark;
        }

        return Grey(PowerplayModel.NothingFetchedText(_power!));
    }

    private Control TakenBlock(IReadOnlyList<PowerplayOrderRow> rows)
    {
        if (_taken is not { } taken)
        {
            var top = rows[0].Order.System;
            var tile = Tile(TakeTopName, "TAKE THE TOP ORDER", PowerplayCapability.TakeOrderTool);

            var none = new StackPanel
            {
                Name = NoneTakenName,
                Spacing = 12,
                Children =
                {
                    Typeset.Chrome("NO ORDER TAKEN", TypeScale.Meta, ThemeManager.GreyKey, weight: FontWeight.SemiBold, tracking: TypeScale.Meta * Fonts.ChromeTracking),
                    _headset
                        ? tile
                        : Tiles(tile, null, PowerplayModel.NoPhrases(top)),
                },
            };

            if (_headset)
            {
                tile.HorizontalAlignment = HorizontalAlignment.Left;
            }

            return none;
        }

        var row = rows.FirstOrDefault(each => each.Taken);
        var kind = (row?.Order.Kind ?? taken.Kind).ToString();
        var distance = row?.Distance is { } ly ? CampaignModel.DistanceText(ly) : null;
        var next = Tile(NextOrderName, "NEXT ORDER", PowerplayCapability.NextOrderTool);
        var drop = Tile(DropOrderName, "DROP THE ORDER", PowerplayCapability.DropOrderTool);

        if (_headset)
        {
            return HeadsetBlock(kind, taken.System, distance, row?.Order.Reason ?? PowerplayModel.NotAmongOrdersText, row is null, next, drop);
        }

        var slab = new StackPanel { Spacing = 10 };
        slab.Children.Add(OrderLine(kind, taken.System, distance, row?.Order is { } order ? PowerplayModel.AgeText(order, _now) : null, row?.Order.OwnReading == true));
        slab.Children.Add(Typeset.Prose(
            row?.Order.Reason ?? PowerplayModel.NotAmongOrdersText,
            TypeScale.Body,
            row is null ? ThemeManager.GreyKey : ThemeManager.WhiteKey,
            wrap: true));

        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        head.Children.Add(Typeset.Chrome("ORDER TAKEN", TypeScale.Meta, ThemeManager.GreyKey, weight: FontWeight.SemiBold, tracking: TypeScale.Meta * Fonts.ChromeTracking));
        var aside = Typeset.Mono(PowerplayModel.TakenAside(taken), TypeScale.Meta, ThemeManager.GreyKey);
        Grid.SetColumn(aside, 1);
        head.Children.Add(aside);

        var border = new Border { Padding = new Thickness(18, 16), Child = slab };
        ThemeInk.Bind(border, Border.BackgroundProperty, ThemeManager.SlabKey);

        return new StackPanel
        {
            Name = TakenName,
            Spacing = 12,
            Children = { head, border, Tiles(next, drop, PowerplayModel.OrderTakenPhrases) },
        };
    }

    private Control OrderLine(string kind, string system, string? distance, string? age, bool own)
    {
        var line = new DockPanel { LastChildFill = false };

        void Left(Control control)
        {
            control.VerticalAlignment = VerticalAlignment.Center;
            control.Margin = new Thickness(0, 0, 10, 0);
            DockPanel.SetDock(control, Dock.Left);
            line.Children.Add(control);
        }

        Left(Typeset.Chrome(kind.ToUpperInvariant(), TypeScale.Meta, ThemeManager.GreyKey, weight: FontWeight.SemiBold, tracking: TypeScale.Meta * Fonts.ChromeTracking));
        Left(CopyGlyph.LinkBeside(Typeset.Chrome(system, TypeScale.Body, ThemeManager.CyanKey, weight: FontWeight.Medium), system, _copy));

        if (age is not null)
        {
            var text = Typeset.Prose(age, TypeScale.Meta, own ? ThemeManager.CyanKey : ThemeManager.GreyKey, vertical: VerticalAlignment.Center);
            DockPanel.SetDock(text, Dock.Right);
            line.Children.Add(text);
        }

        if (distance is not null)
        {
            var text = Typeset.Mono(distance, TypeScale.Small, ThemeManager.WhiteKey, vertical: VerticalAlignment.Center, margin: new Thickness(0, 0, 10, 0));
            DockPanel.SetDock(text, Dock.Right);
            line.Children.Add(text);
        }

        return line;
    }

    /// <summary>The big panel's order: one compact slab, with the two tiles stacked to its right.</summary>
    private static Control HeadsetBlock(string kind, string system, string? distance, string sentence, bool grey, Button first, Button second)
    {
        var head = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        head.Children.Add(Typeset.Chrome($"ORDER TAKEN · {kind.ToUpperInvariant()}", TypeScale.Meta, ThemeManager.GreyKey, weight: FontWeight.SemiBold, tracking: TypeScale.Meta * Fonts.ChromeTracking, vertical: VerticalAlignment.Center));
        head.Children.Add(Typeset.Chrome(system, TypeScale.Body, ThemeManager.CyanKey, vertical: VerticalAlignment.Center));

        if (distance is not null)
        {
            head.Children.Add(Typeset.Mono(distance, TypeScale.Small, ThemeManager.WhiteKey, vertical: VerticalAlignment.Center));
        }

        var slab = new StackPanel
        {
            Spacing = 6,
            Children = { head, Typeset.Prose(sentence, TypeScale.Description, grey ? ThemeManager.GreyKey : ThemeManager.WhiteKey, wrap: true) },
        };

        var border = new Border { Padding = new Thickness(14, 10), Child = slab };
        ThemeInk.Bind(border, Border.BackgroundProperty, ThemeManager.SlabKey);

        foreach (var tile in new[] { first, second })
        {
            tile.HorizontalAlignment = HorizontalAlignment.Stretch;
            tile.VerticalAlignment = VerticalAlignment.Stretch;
            tile.HorizontalContentAlignment = HorizontalAlignment.Center;
        }

        var tiles = new Grid { RowDefinitions = new RowDefinitions("*,*"), RowSpacing = Gaps.Tile, Width = 170 };
        tiles.Children.Add(first);
        Grid.SetRow(second, 1);
        tiles.Children.Add(second);

        var block = new Grid { Name = TakenName, ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = Gaps.Tile };
        Grid.SetColumn(tiles, 1);
        block.Children.Add(border);
        block.Children.Add(tiles);

        return block;
    }

    private Button Tile(string name, string label, string tool, ToolArguments? arguments = null)
    {
        var tile = new Button { Name = name, Content = label, MinHeight = TypeScale.MinimumTarget, Padding = new Thickness(18, 0), VerticalContentAlignment = VerticalAlignment.Center };
        tile.Click += (_, _) => _ = Call(tool, arguments ?? new ToolArguments(new Dictionary<string, string>(StringComparer.Ordinal)));

        return tile;
    }

    private static StackPanel Tiles(Button first, Button? second, string phrases)
    {
        var line = new StackPanel { Orientation = Orientation.Horizontal, Spacing = Gaps.Tile, Children = { first } };

        if (second is not null)
        {
            line.Children.Add(second);
        }

        line.Children.Add(Typeset.Prose(phrases, TypeScale.Description, ThemeManager.GreyKey, wrap: false, vertical: VerticalAlignment.Center, margin: new Thickness(14, 0, 0, 0)));

        return line;
    }

    /// <summary>Calls an order tool as the Commander. A refusal is shown.</summary>
    private async Task Call(string tool, ToolArguments arguments)
    {
        var result = await _sources.Tools
            .InvokeAsync(tool, arguments, CancellationToken.None, ToolCaller.Commander)
            .ConfigureAwait(true);

        _note.Text = result.IsError ? result.Content : null;
        _ = Tick();
    }

    private Control OrdersTable(IReadOnlyList<PowerplayOrderRow> rows)
    {
        var columns = OrderColumns;
        columns.Refresh();

        var matching = string.IsNullOrWhiteSpace(_query)
            ? rows
            : [.. rows.Where(row => row.Order.System.Contains(_query.Trim(), StringComparison.OrdinalIgnoreCase))];

        columns.Observe(rows);

        return Table(columns, rows, columns.Shown(matching), row => columns.Row(row));
    }

    private Control AssignmentsSection()
    {
        var panel = new StackPanel { Spacing = 20 };

        if (_assignments.Count == 0)
        {
            panel.Children.Add(Grey(PowerplayModel.NoAssignmentsText));

            return panel;
        }

        var columns = AssignmentColumns;
        columns.Refresh();

        var matching = string.IsNullOrWhiteSpace(_query)
            ? _assignments
            : [.. _assignments.Where(row => row.System?.Contains(_query.Trim(), StringComparison.OrdinalIgnoreCase) == true)];

        columns.Observe(_assignments);
        panel.Children.Add(Table(columns, _assignments, columns.Shown(matching), row => columns.Row(row)));

        var read = _assignments.Max(row => row.Read);

        panel.Children.Add(Grey(PowerplayModel.AssignmentsHint(read), TypeScale.Description));
        panel.Children.Add(Grey(PowerplayModel.AssignmentsPhrase, TypeScale.Control));

        return panel;
    }

    private Control Table<T>(ArrangedTable<T> columns, IReadOnlyList<T> all, IReadOnlyList<T> sorted, Func<T, TableGrid> row)
    {
        var table = new StackPanel { Spacing = Gaps.Tile };
        var head = columns.Header();

        head.MinHeight = TypeScale.MinimumTarget;
        head.Margin = _headset ? new Thickness(12, 0) : new Thickness(14, 0);
        table.Children.Add(head);

        if (sorted.Count == 0)
        {
            table.Children.Add(ColumnFilter.Empty(columns, all) ?? Grey(PowerplayModel.NoMatchText));
        }

        IReadOnlyList<T> shown = sorted;

        if (_headset)
        {
            _page = FactionModel.ClampPage(_page, sorted.Count);
            shown = [.. sorted.Skip(_page * FactionModel.PageSize).Take(FactionModel.PageSize)];
        }

        if (!ColumnFilter.HidesRows(columns))
        {
            foreach (var each in shown)
            {
                table.Children.Add(RowBorder(row(each)));
            }

            if (_headset && sorted.Count > FactionModel.PageSize)
            {
                table.Children.Add(Pager(sorted.Count));
            }
        }

        return new StackPanel
        {
            Spacing = 20,
            Children =
            {
                LedgerTables.Arranger(columns, all, _prompts),
                _headset ? table : new TableScroll(columns.Layout, table),
            },
        };
    }

    private static Border RowBorder(Control content)
    {
        var border = new Border { MinHeight = 50, Padding = new Thickness(12, 4, 12, 4), Child = content };
        ThemeInk.Bind(border, Border.BackgroundProperty, ThemeManager.TileKey);

        return border;
    }

    private Grid Pager(int total)
    {
        var readout = CreditsKit.Mono(FactionModel.PageReadout(_page, total), TypeScale.Tip, ThemeManager.GreyKey, right: false);
        readout.VerticalAlignment = VerticalAlignment.Center;

        var previous = new Button { Name = PreviousName, Content = "◄ PREVIOUS", Height = TypeScale.MinimumTarget, IsEnabled = _page > 0 };
        var next = new Button
        {
            Name = NextName,
            Content = "NEXT ►",
            Height = TypeScale.MinimumTarget,
            IsEnabled = FactionModel.ClampPage(_page + 1, total) > _page,
        };
        previous.Click += (_, _) =>
        {
            _page--;
            FillSection();
        };
        next.Click += (_, _) =>
        {
            _page++;
            FillSection();
        };

        var tiles = new StackPanel { Orientation = Orientation.Horizontal, Spacing = Gaps.Tile, Children = { previous, next } };
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 8, 0, 0) };
        Grid.SetColumn(tiles, 1);
        grid.Children.Add(readout);
        grid.Children.Add(tiles);

        return grid;
    }

    private ArrangedTable<PowerplayOrderRow> OrderColumns => _orderColumns ??= Arranged(OrdersTableId, OrderFields(), OrdersHeadName, PowerplayModel.OrderHeads()[0].Label);

    private ArrangedTable<PowerplayAssignment> AssignmentColumns =>
        _assignmentColumns ??= Arranged(AssignmentsTableId, AssignmentFields(), AssignmentsHeadName, PowerplayModel.AssignmentHeads()[0].Label);

    private ArrangedTable<T> Arranged<T>(string id, IReadOnlyList<TableField<T>> fields, string headName, string sortedByDefault)
    {
        var table = new ArrangedTable<T>(id, fields, _arrangements, _headset ? null : _columnWidths, _headset ? 14 : 16, sortedByDefault, headName);
        table.Changed += FillSection;
        table.FilterChanged += () => _page = 0;

        return table;
    }

    private IReadOnlyList<TableField<PowerplayOrderRow>> OrderFields()
    {
        var heads = PowerplayModel.OrderHeads();

        return
        [
            StarSystemPage.Headed(heads[0], Fixed("Rank", 48, 44), row => Typeset.Mono(row.Rank.ToString(CultureInfo.InvariantCulture), TypeScale.ControlLarge, ThemeManager.WhiteKey, horizontal: HorizontalAlignment.Right, align: TextAlignment.Right), right: true),
            StarSystemPage.Headed(heads[1], Fixed("Kind", 110, 120), row => Typeset.Prose(row.Order.Kind.ToString(), TypeScale.ControlLarge, ThemeManager.WhiteKey, wrap: true))
                with { Filters = [ValueLists.One<PowerplayOrderRow>("Kind", row => row.Order.Kind.ToString(), "No kind")] },
            StarSystemPage.Headed(heads[2], Filled("System", 150, 120), SystemCell)
                with { Filters = [ValueLists.One<PowerplayOrderRow>("System", row => row.Order.System, "No system")] },
            StarSystemPage.Headed(heads[3], new TableColumn("Distance") { Whole = true }, row => row.Distance is { } ly
                ? Typeset.Mono(CampaignModel.DistanceText(ly), TypeScale.ControlLarge, ThemeManager.AKey, horizontal: HorizontalAlignment.Right, align: TextAlignment.Right)
                : Typeset.Mono(PowerplayModel.Dash, TypeScale.ControlLarge, ThemeManager.GreyKey, horizontal: HorizontalAlignment.Right, align: TextAlignment.Right), right: true),
            StarSystemPage.Headed(heads[4], Filled("Reason", 190, 140), row => Typeset.Prose(row.Order.Reason, TypeScale.ControlLarge, ThemeManager.WhiteKey, wrap: true))
                with { Filters = [ValueLists.One<PowerplayOrderRow>("Reason", row => row.Order.Reason, "No reason")] },
            StarSystemPage.Headed(heads[5], Fixed("Data age", 140, 120), AgeCell, right: true)
                with { ByDefault = !_headset },
            new TableField<PowerplayOrderRow>("Take", Fixed("Take", 96, 110), row => Centred(TakeCell(row))),
        ];
    }

    private Control SystemCell(PowerplayOrderRow row)
    {
        var name = Typeset.Chrome(
            row.Order.System,
            TypeScale.ControlLarge,
            row.Taken ? ThemeManager.CyanKey : ThemeManager.AKey,
            weight: FontWeight.Medium,
            wrap: true);

        return CopyGlyph.LinkBeside(name, row.Order.System, _copy);
    }

    private Control AgeCell(PowerplayOrderRow row) =>
        Typeset.Prose(
            PowerplayModel.AgeText(row.Order, _now),
            TypeScale.Meta,
            row.Order.OwnReading ? ThemeManager.CyanKey : ThemeManager.GreyKey,
            horizontal: HorizontalAlignment.Right,
            align: TextAlignment.Right,
            wrap: true);

    private Control TakeCell(PowerplayOrderRow row)
    {
        if (row.Taken)
        {
            return Typeset.Chrome("TAKEN", TypeScale.Small, ThemeManager.CyanKey, horizontal: HorizontalAlignment.Right, tracking: TypeScale.Small * Fonts.ChromeTracking);
        }

        var take = Tile(
            TakeName(row.Order),
            "TAKE",
            PowerplayCapability.TakeOrderTool,
            new ToolArguments(new Dictionary<string, string>(StringComparer.Ordinal) { ["system"] = row.Order.System }));
        take.HorizontalAlignment = HorizontalAlignment.Right;
        take.Padding = new Thickness(12, 0);

        return take;
    }

    private IReadOnlyList<TableField<PowerplayAssignment>> AssignmentFields()
    {
        var heads = PowerplayModel.AssignmentHeads();

        return
        [
            StarSystemPage.Headed(heads[0], Fixed("Row", 48, 44), row => Typeset.Mono(row.Row.ToString(CultureInfo.InvariantCulture), TypeScale.ControlLarge, ThemeManager.WhiteKey, horizontal: HorizontalAlignment.Right, align: TextAlignment.Right), right: true),
            StarSystemPage.Headed(heads[1], Filled("Activity", 190, 140), row => Typeset.Prose(
                PowerplayModel.ActivityName(row.Activity),
                TypeScale.ControlLarge,
                row.Activity == PowerplayAssignmentStore.Other ? ThemeManager.GreyKey : ThemeManager.WhiteKey,
                wrap: true))
                with { Filters = [ValueLists.One<PowerplayAssignment>("Activity", row => PowerplayModel.ActivityName(row.Activity), "No activity")] },
            StarSystemPage.Headed(heads[2], Filled("Place", 190, 140), PlaceCell)
                with { Filters = [ValueLists.One<PowerplayAssignment>("Place", PowerplayModel.PlaceText, "No place")] },
            StarSystemPage.Headed(heads[3], Fixed("Progress", 190, 170), row => Typeset.Mono(PowerplayModel.ProgressText(row), TypeScale.ControlLarge, ThemeManager.AKey, horizontal: HorizontalAlignment.Right, align: TextAlignment.Right), right: true),
        ];
    }

    private Control PlaceCell(PowerplayAssignment row)
    {
        if (row.System is { Length: > 0 } system)
        {
            return CopyGlyph.LinkBeside(Typeset.Chrome(system, TypeScale.ControlLarge, ThemeManager.AKey, weight: FontWeight.Medium, wrap: true), system, _copy);
        }

        return PowerplayModel.PlaceText(row) is { } type
            ? Typeset.Prose(type, TypeScale.ControlLarge, ThemeManager.WhiteKey, wrap: true)
            : TableCells.Missing();
    }

    private static Control Centred(Control cell)
    {
        cell.VerticalAlignment = VerticalAlignment.Center;

        return cell;
    }

    private TableColumn Fixed(string key, double desktop, double headset) =>
        new(key, ColumnFit.Fixed) { Fixed = _headset ? headset : desktop };

    private TableColumn Filled(string key, double desktop, double headset) =>
        new(key, ColumnFit.Fill) { Min = _headset ? headset : desktop };

    private TextBlock Grey(string text, double size = TypeScale.Body)
    {
        var block = Typeset.Prose(text, size, ThemeManager.GreyKey, wrap: true);

        if (!_headset)
        {
            block.MaxWidth = ProseWidth;
            block.HorizontalAlignment = HorizontalAlignment.Left;
        }

        return block;
    }

    private static Border Datum(string label, TextBlock value)
    {
        var block = new Border
        {
            Padding = new Thickness(14, 12),
            Child = new StackPanel
            {
                Spacing = 4,
                Children =
                {
                    Typeset.Chrome(label.ToUpperInvariant(), TypeScale.Meta, ThemeManager.GreyKey, weight: FontWeight.SemiBold, tracking: TypeScale.Meta * Fonts.ChromeTracking),
                    value,
                },
            },
        };
        ThemeInk.Bind(block, Border.BackgroundProperty, ThemeManager.SlabKey);

        return block;
    }

    private static void Place(Grid grid, int column, Control cell)
    {
        Grid.SetColumn(cell, column);
        grid.Children.Add(cell);
    }
}
