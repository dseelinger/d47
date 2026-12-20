using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using D47.App.Controls;
using D47.App.Theming;
using D47.Core.Capabilities;
using D47.Core.Knowledge;
using static D47.App.Panel.SystemSearchPage;

namespace D47.App.Panel;

/// <summary>Search › Commodities: every commodity with its prices across the galaxy, through <c>list_commodities</c>.</summary>
public sealed class CommoditiesPage : UserControl, IPageSummary
{
    public const string RootKey = "search.commodities";

    public const string SummaryText = "Prices across the galaxy. Choose a commodity to find its stations.";

    public const string TableId = "Search.Commodities";

    public const string HeadName = "CommodityHead";

    public const string RowsName = "CommodityRows";

    public const string RowName = "CommodityRow";

    public const string HeadingClass = "commodity-heading";

    public const string CountName = "CommodityCount";

    public const string DateName = "CommodityPricesAt";

    public const string AveragesName = "CommodityAverages";

    public const string PreviousName = "CommodityPrevious";

    public const string NextName = "CommodityNext";

    public const string AllCategories = "All categories";

    public const string NoAveragesSentence = "No galactic averages yet: open a commodity market at a station to read them.";

    public const string AveragesSentence = "Galactic averages are from the last commodity markets you opened.";

    public const string NoPricesText =
        "The price list could not be downloaded, so only the galactic averages show. D47 tries again when you open this page an hour or more from now.";

    /// <summary>The rows a page of the big panel draws.</summary>
    public const int RowsPerPage = 25;

    private const string Dash = "—";

    private readonly GalaxySearchSurface _searches;
    private readonly Action<string> _openMarket;
    private readonly bool _headset;
    private readonly D47.App.Voice.WaitSound? _waitSound;
    private readonly WaitingState _waiting = new(WaitForm.Body, "Downloading the commodity prices…") { IsVisible = false };
    private readonly ContentControl _answer = new();
    private readonly InlinePicker _filter = new()
    {
        Name = "CommodityCategory",
        Label = "Category",
        DetailMono = true,
        FourColumns = true,
        Width = 260,
        HorizontalAlignment = HorizontalAlignment.Left,
    };
    private readonly SearchTableFields _sortFields = new(GalaxySearchKind.Commodities);
    private ArrangedTable<object>? _table;
    private GalaxySearchPosting? _shown;
    private CancellationTokenSource? _inFlight;
    private (string Text, DateTimeOffset At)? _failure;
    private object? _seen;
    private int _first;
    private bool _categoryUnderName;
    private DateTimeOffset? _focused;
    private readonly Dictionary<string, Control> _rowFor = new(StringComparer.Ordinal);

    public CommoditiesPage(GalaxySearchSurface searches, Action<string> openMarket, bool headset, D47.App.Voice.WaitSound? waitSound = null)
    {
        _searches = searches;
        _openMarket = openMarket;
        _headset = headset;
        _waitSound = waitSound;

        _filter.Picked += (_, id) => _ = RunAsync(Asked(id.Length == 0 ? null : id));
        Content = new Border { Padding = new Thickness(0, 16, 0, 0), Child = _answer };
    }

    public event EventHandler? SummaryChanged
    {
        add { }
        remove { }
    }

    public string Summary => SummaryText;

    public ColumnWidthMemory? ColumnWidths { get; init; }

    /// <summary>Where the columns the table shows are remembered; null keeps the table's own.</summary>
    public ColumnArrangementMemory? ColumnArrangements { get; init; }

    /// <summary>The answers this surface has drawn, so a posting is drawn on opening only the first time.</summary>
    public HashSet<DateTimeOffset> Drawn { get; init; } = [];

    /// <summary>What is drawn where the commodities go.</summary>
    public GalaxySearchView View { get; private set; }

    /// <summary>The commodities drawn, in order.</summary>
    public IReadOnlyList<CommodityListingRow> Rows { get; private set; } = [];

    /// <summary>The category the page is filtered to; null for all.</summary>
    public string? Category => _shown?.Arguments.GetValueOrDefault("category");

    /// <summary>Whether category headings divide the rows: the default order over every category.</summary>
    public bool Headings => Category is null && Order is null or CommodityListing.DefaultOrder;

    private string? Order => _shown?.Arguments.GetValueOrDefault("order_by");

    /// <summary>The arguments the shown answer was asked with.</summary>
    public IReadOnlyDictionary<string, string> Arguments => _shown?.Arguments ?? new Dictionary<string, string>();

    /// <summary>Runs the search; the answer arrives through the board.</summary>
    public async Task RunAsync(IReadOnlyDictionary<string, string> arguments)
    {
        if (_inFlight is not null)
        {
            return;
        }

        var inFlight = _inFlight = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        _failure = null;
        Draw();

        try
        {
            ToolResult? result = null;

            await Waiting.While(
                _waiting,
                _waitSound,
                async () => result = await _searches.Registry
                    .InvokeAsync(
                        "list_commodities",
                        new ToolArguments(new Dictionary<string, string>(arguments, StringComparer.Ordinal)),
                        inFlight.Token,
                        ToolCaller.Commander)
                    .ConfigureAwait(true))
                .ConfigureAwait(true);

            if (result!.IsError)
            {
                _failure = (result.Content, DateTimeOffset.Now);
            }
        }
        catch (OperationCanceledException)
        {
            _failure = ("The price list took too long to answer.", DateTimeOffset.Now);
        }
        finally
        {
            _inFlight = null;
            inFlight.Dispose();
            Draw();
        }
    }

    /// <summary>Redraws when an answer landed; true when it did.</summary>
    public bool Tick()
    {
        if (Equals(Stamp(), _seen))
        {
            return false;
        }

        Draw();

        return true;
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _table?.StopArranging();
        _searches.Board.Posted += OnPosted;

        _shown = null;
        _first = 0;

        // An answer nobody has drawn yet, such as a spoken one, opens the page; otherwise it starts at every category.
        var asked = _searches.Board.Last(GalaxySearchKind.Commodities) is { } last && Drawn.Add(last.AskedAt);

        if (asked)
        {
            _shown = _searches.Board.Last(GalaxySearchKind.Commodities);
        }

        _filter.IsOpen = false;
        Draw();

        if (!asked)
        {
            _ = RunAsync(new Dictionary<string, string>());
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _searches.Board.Posted -= OnPosted;
        base.OnDetachedFromVisualTree(e);
    }

    private void OnPosted(GalaxySearchKind kind)
    {
        if (kind != GalaxySearchKind.Commodities)
        {
            return;
        }

        Dispatcher.UIThread.Post(() =>
        {
            _failure = null;
            _first = 0;
            _shown = _searches.Board.Last(GalaxySearchKind.Commodities);

            if (_shown is { } posting)
            {
                Drawn.Add(posting.AskedAt);
            }

            Draw();
        });
    }

    private Dictionary<string, string> Asked(string? category)
    {
        var arguments = new Dictionary<string, string>(Arguments, StringComparer.Ordinal);
        arguments.Remove("category");

        if (category is not null)
        {
            arguments["category"] = category;
        }

        return arguments;
    }

    private object Stamp() => (_shown?.AskedAt, _inFlight is not null, _failure?.At);

    private void Draw()
    {
        _seen = Stamp();

        var result = _shown?.Result as CommoditySearchResult;
        Rows = result?.Rows ?? [];

        View = _failure is not null ? GalaxySearchView.Unavailable
            : result is null ? (_inFlight is not null ? GalaxySearchView.Running : GalaxySearchView.Unasked)
            : Rows.Count == 0 ? GalaxySearchView.NoResults
            : GalaxySearchView.Answer;

        _categoryUnderName = Category is null && !Headings;
        _rowFor.Clear();

        (_waiting.Parent as Avalonia.Controls.Panel)?.Children.Remove(_waiting);
        (_filter.List.Parent as Avalonia.Controls.Panel)?.Children.Remove(_filter.List);
        (_filter.Parent as Avalonia.Controls.Panel)?.Children.Remove(_filter);

        var top = new StackPanel { Spacing = 8 };

        switch (View)
        {
            case GalaxySearchView.Unavailable:
                top.Children.Add(new Notice(NoticeLevel.Error)
                {
                    Label = "PRICE LIST UNAVAILABLE",
                    Text = _failure!.Value.Text,
                    Detail = _failure.Value.At.ToString("HH:mm", CultureInfo.InvariantCulture),
                });
                _answer.Content = LoadoutPages.Scrolling(top);
                break;

            case GalaxySearchView.Running:
            case GalaxySearchView.Unasked:
                _waiting.IsVisible = true;
                top.Children.Add(_waiting);
                _answer.Content = LoadoutPages.Scrolling(top);
                break;

            default:
                if (result!.NoIndex)
                {
                    top.Children.Add(new Notice(NoticeLevel.Error)
                    {
                        Label = "PRICES NOT KNOWN",
                        Text = NoPricesText,
                    });
                }

                top.Children.Add(Line(result));
                top.Children.Add(_filter.List);
                top.Children.Add(Notes(result));
                _answer.Content = View == GalaxySearchView.NoResults ? LoadoutPages.Scrolling(top) : Table(top, result);
                break;
        }

        FillFilter();
    }

    private void FillFilter()
    {
        var current = Category ?? string.Empty;
        List<InlinePickerEntry> entries =
        [
            new InlinePickerOption(string.Empty, AllCategories, ThemeManager.WhiteKey, CommodityListing.Count(null).ToString(CultureInfo.InvariantCulture)),
            .. CommodityListing.Categories.Select(category => new InlinePickerOption(
                category,
                category,
                ThemeManager.WhiteKey,
                CommodityListing.Count(category).ToString(CultureInfo.InvariantCulture))),
        ];

        _filter.Show(entries, current, current.Length == 0 ? AllCategories : current, ThemeManager.WhiteKey, null);
    }

    /// <summary>The category filter, how many commodities show, and COLUMNS on one line.</summary>
    private Control Line(CommoditySearchResult result)
    {
        var count = Typeset.Mono(
            Rows.Count == 1 ? "1 commodity" : $"{Rows.Count.ToString("N0", CultureInfo.InvariantCulture)} commodities",
            TypeScale.Small,
            ThemeManager.AKey,
            vertical: VerticalAlignment.Center,
            margin: new Thickness(14, 0, 0, 0));
        count.Name = CountName;

        var table = Arranged();
        var columns = ColumnArranger.Line(table) ?? new Border();
        columns.HorizontalAlignment = HorizontalAlignment.Right;

        Grid.SetColumn(count, 1);
        Grid.SetColumn(columns, 2);

        _ = result;

        return new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,Auto,*"),
            Children = { _filter, count, columns },
        };
    }

    private Control Notes(CommoditySearchResult result)
    {
        var notes = new StackPanel { Spacing = 2 };

        if (result.PricesAt is { } at)
        {
            var date = Typeset.Prose(
                $"Prices as of {at.ToString("d MMMM yyyy", CultureInfo.InvariantCulture)}.",
                TypeScale.Tip,
                ThemeManager.GreyKey,
                wrap: true);
            date.Name = DateName;
            notes.Children.Add(date);
        }

        var averages = Typeset.Prose(
            result.NoAverages ? NoAveragesSentence : AveragesSentence,
            TypeScale.Tip,
            result.NoAverages ? ThemeManager.WhiteKey : ThemeManager.GreyKey,
            wrap: true);
        averages.Name = AveragesName;
        notes.Children.Add(averages);

        return notes;
    }

    private Control Table(StackPanel top, CommoditySearchResult result)
    {
        var table = Arranged();
        var rows = Rows;
        var first = 0;
        var count = rows.Count;

        if (_headset)
        {
            if (result.Focus is { } focus && _focused != _shown!.AskedAt)
            {
                _first = Math.Max(0, rows.ToList().FindIndex(row => row.Commodity.Symbol == focus)) / RowsPerPage * RowsPerPage;
            }

            _first = Math.Min(_first, Math.Max(0, (count - 1) / RowsPerPage * RowsPerPage));
            first = _first;
            count = Math.Min(RowsPerPage, rows.Count - first);
        }

        var items = new List<Control>();
        string? group = null;

        for (var at = first; at < first + count; at++)
        {
            var row = rows[at];

            if (Headings && row.Category != group)
            {
                group = row.Category;
                var continued = at == first && at > 0 && rows[at - 1].Category == group;
                items.Add(Heading(group, rows.Count(listed => listed.Category == group), continued));
            }

            var line = Row(row, table);
            _rowFor[row.Commodity.Symbol] = line;
            items.Add(line);
        }

        var list = new ItemsControl { Name = RowsName, ItemsSource = items };

        if (_headset && rows.Count > RowsPerPage)
        {
            top.Children.Add(Pager(first, rows.Count));
        }

        if (ColumnArranger.Bar(table) is { } bar)
        {
            top.Children.Add(bar);
        }

        if (result.Focus is { } symbol && _focused != _shown!.AskedAt)
        {
            _focused = _shown.AskedAt;
            Dispatcher.UIThread.Post(() =>
            {
                if (_rowFor.TryGetValue(symbol, out var line))
                {
                    line.BringIntoView();
                }
            });
        }

        return LoadoutPages.HeaderAndList(top, SearchTableFields.Head(table), list, _headset ? null : table.Layout, out _);
    }

    private Grid Pager(int first, int count)
    {
        var previous = BooksKit.Tile(PreviousName, "◄ PREVIOUS", "Previous commodities");
        previous.IsEnabled = first > 0;
        previous.Click += (_, _) =>
        {
            _first = Math.Max(0, first - RowsPerPage);
            Draw();
        };

        var next = BooksKit.Tile(NextName, "NEXT ►", "More commodities");
        next.IsEnabled = first + RowsPerPage < count;
        next.Click += (_, _) =>
        {
            _first = first + RowsPerPage;
            Draw();
        };

        var range = Typeset.Mono(
            $"{first + 1}–{Math.Min(count, first + RowsPerPage)} of {count}",
            12,
            ThemeManager.GreyKey,
            vertical: VerticalAlignment.Center);

        Grid.SetColumn(previous, 1);
        Grid.SetColumn(next, 2);

        return new Grid
        {
            ColumnSpacing = Gaps.Tile,
            ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Auto)],
            Children = { range, previous, next },
        };
    }

    private static Control Heading(string category, int count, bool continued)
    {
        var name = new TextBlock
        {
            Text = category.ToUpperInvariant(),
            FontFamily = Fonts.ChromeFamily,
            FontSize = TypeScale.Small,
            FontWeight = FontWeight.SemiBold,
            LetterSpacing = TypeScale.Small * 0.08,
            VerticalAlignment = VerticalAlignment.Bottom,
        };
        ThemeInk.Bind(name, TextBlock.ForegroundProperty, ThemeManager.AKey);

        var number = Typeset.Mono(
            continued ? $"{count} · continued" : count.ToString(CultureInfo.InvariantCulture),
            TypeScale.Small,
            ThemeManager.GreyKey,
            vertical: VerticalAlignment.Bottom);

        var rule = new Border { Height = 1, Margin = new Thickness(0, 6, 0, 0) };
        ThemeInk.Bind(rule, Border.BackgroundProperty, ThemeManager.LineKey);

        var head = new StackPanel
        {
            Margin = new Thickness(12, 10, 12, 2),
            Children =
            {
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { name, number } },
                rule,
            },
        };
        head.Classes.Add(HeadingClass);

        return head;
    }

    private ArrangedTable<object> Arranged()
    {
        if (_table is null)
        {
            _table = new ArrangedTable<object>(TableId, Fields(), ColumnArrangements, _headset ? null : ColumnWidths, 12, headName: HeadName);
            _table.Changed += Draw;
            _table.Sorted += () => _ = RunAsync(Sorted());
        }
        else
        {
            _table.Refresh();
        }

        if (SearchSorts.Read(GalaxySearchKind.Commodities, Arguments) is { } asked
            && _table.ShowSort(KeyOf(asked.Field.Name), asked.Descending ? SortDirection.Descending : SortDirection.Ascending))
        {
            return _table;
        }

        _table.ShowSort("Name", SortDirection.Ascending);

        return _table;
    }

    private static string? KeyOf(string sort) => sort switch
    {
        "name" => "Name",
        "galactic_average" => "Galactic",
        "average_sell" => "AverageSell",
        "average_buy" => "AverageBuy",
        "average_profit" => "AverageProfit",
        "highest_sell" => "HighestSell",
        "lowest_buy" => "LowestBuy",
        "highest_profit" => "HighestProfit",
        _ => null,
    };

    /// <summary>The arguments of the table's sort; name A–Z is the default order, with its category headings.</summary>
    private Dictionary<string, string> Sorted()
    {
        var sorted = _sortFields.Sorted(Arguments, _table!);

        if (sorted.GetValueOrDefault("order_by") == "name" && sorted.GetValueOrDefault("order") == "asc")
        {
            sorted.Remove("order_by");
            sorted.Remove("order");
        }

        return sorted;
    }

    private IReadOnlyList<TableField<object>> Fields() =>
    [
        _sortFields.Field("Name", new TableColumn("Name", ColumnFit.Fill) { Min = 140 }, "Commodity", row => NameCell((CommodityListingRow)row), "name"),
        Figure("Galactic", "Galactic", "Average", "galactic_average", "Galactic average", row => row.GalacticAverage),
        Figure("AverageSell", "Sell", "Average", "average_sell", "Average sell", row => row.AverageSell),
        Figure("AverageBuy", "Buy", "Average", "average_buy", "Average buy", row => row.AverageBuy),
        Figure("AverageProfit", "Profit", "Average", "average_profit", "Average profit", row => row.AverageProfit),
        Figure("HighestSell", "Sell", "Highest", "highest_sell", "Highest sell", row => row.HighestSell),
        Figure("LowestBuy", "Buy", "Lowest", "lowest_buy", "Lowest buy", row => row.LowestBuy),
        Figure("HighestProfit", "Profit", "Highest", "highest_profit", "Highest profit", row => row.HighestProfit),
    ];

    /// <summary>A price column; its minimum holds seven digits, thousands marks and a minus sign.</summary>
    private TableField<object> Figure(string key, string label, string second, string sort, string name, Func<CommodityListingRow, int?> value) =>
        _sortFields.Field(
            key,
            new TableColumn(key) { Min = 92 },
            label,
            row => Centered(Right(Typeset.Mono(
                value((CommodityListingRow)row) is { } figure ? figure.ToString("N0", CultureInfo.InvariantCulture) : Dash,
                TypeScale.Small,
                value((CommodityListingRow)row) is null ? ThemeManager.GreyKey : ThemeManager.AKey))),
            sort,
            second,
            right: true) with
        {
            Name = name,
        };

    private Control NameCell(CommodityListingRow row)
    {
        var name = Typeset.Chrome(row.Name, TypeScale.Tip, ThemeManager.WhiteKey, FontWeight.Medium, wrap: true);
        name.LineHeight = TypeScale.Tip * 1.25;

        if (!_categoryUnderName)
        {
            return Centered(name);
        }

        var category = Typeset.Chrome(
            row.Category.ToUpperInvariant(), TypeScale.MetaSmall, ThemeManager.GreyKey, FontWeight.SemiBold, tracking: TypeScale.MetaSmall * 0.06);

        return Centered(new StackPanel { Spacing = 1, Children = { name, category } });
    }

    private Button Row(CommodityListingRow row, ArrangedTable<object> table)
    {
        var grid = table.Row(row);
        var press = new Button
        {
            Name = RowName,
            Content = grid,
            MinHeight = TypeScale.MinimumTarget,
            Margin = new Thickness(0, 0, 0, 2),
            Padding = new Thickness(12, 4),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Center,
            Tag = row.Commodity.Symbol,
        };
        press.Classes.Add(ListRow.Class);
        press.Classes.Add(GalaxySearchPage.RowClass);
        AutomationProperties.SetName(press, $"{row.Name}, find stations that trade it");
        press.Click += (_, _) => _openMarket(row.Name);

        return press;
    }
}
