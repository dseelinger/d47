using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using D47.App.Controls;
using D47.App.Theming;
using D47.Core.Engineers;
using D47.Core.Interface;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Loadout;

namespace D47.App.Panel;

/// <summary>
/// Fleet › Materials: a list of views over the gap, the ship-material ledgers and the farming route, opening on
/// Needed by plans.
/// </summary>
public sealed partial class MaterialsPage : UserControl
{

    /// <summary>The footer's phrase; it carries a <c>get_build_gap</c> keyword.</summary>
    public const string Phrase = "what am I short of";

    public const string NeededView = "needed";

    public const string NeededHead =
        "What every live plan still needs, for ships, suits and weapons, against what you hold.";

    public const string NoPlans = "No live plan needs a material.";

    public const string LedgerHead = "Each held against the storage cap for its grade. Choose one to see where to find it.";

    /// <summary>How a material detail crumb is keyed: the prefix, then the material's symbol.</summary>
    public const string DetailPrefix = "loadout.material:";

    public const string Met = "✓ MET";

    public const string FarmingView = "farming";

    public const string FarmingHead = "Known farming sites, nearest to you first.";

    public const string PositionUnknown = "Your position is not known yet, so the sites are in the table's order.";

    public const string Here = "HERE";

    public const string BackpackView = "backpack";

    public const string LockerView = "locker";

    public const string BackpackHead = "What you carry on foot right now. The game doesn't give backpack caps, so these are counts.";

    public const string LockerHead = "Everything stored aboard, against the locker cap for each kind.";

    public const string NothingCarried = "Nothing on foot is held here.";

    /// <summary>How an on-foot detail crumb is keyed: the prefix, then the resource's symbol.</summary>
    public const string OnFootPrefix = "loadout.onfoot:";

    /// <summary>The order the Backpack and Ship locker views list Elite's four kinds in.</summary>
    public static readonly IReadOnlyList<string> OnFootKinds = ["Items", "Components", "Data", "Consumables"];

    /// <summary>The farming route's filter, in the order the Segmented control shows it; the first is no filter.</summary>
    public static readonly IReadOnlyList<string> FarmingFilters = ["All", "Raw", "Manufactured", "Encoded"];

    /// <summary>Names the click-outside layer, for a test to press without aiming at the dialog itself.</summary>
    internal const string DetailBackdropName = "MaterialsDetailBackdrop";

    public const string NeededTable = "Materials.Needed";

    private const double GaugeColumn = 200;

    /// <summary>The order a Guardian or Thargoid ledger lists its journal categories in.</summary>
    private static readonly string[] Categories = ["Raw", "Manufactured", "Encoded"];

    /// <summary>The Needed by plans table's columns, each sortable from its header; the sort orders rows within each plan.</summary>
    public static readonly IReadOnlyList<SortColumn<GapBuildLine>> ColumnHeadings =
    [
        SortColumn<GapBuildLine>.Text("Material", line => line.Material.Name),
        SortColumn<GapBuildLine>.Text("Category", line => LedgerOf(line.Material)),
        SortColumn<GapBuildLine>.Figure("Held / need", line => (int?)line.Held, SortDirection.Descending),
        SortColumn<GapBuildLine>.Figure("Short", line => (int?)line.Short, SortDirection.Descending),
    ];

    private readonly ArrangedTable<GapBuildLine> _needed;
    private readonly GapSource _gap;
    private readonly EngineerSource? _engineers;
    private readonly PanelNavigator? _nav;
    private readonly Func<string, Task<bool>>? _copy;
    private readonly Func<SystemSearchLink?>? _systemSearch;
    private readonly Action<GalaxyMapStar>? _showOnMap;
    private readonly ContentControl _list = new();
    private readonly StackPanel _body = new();
    private readonly Avalonia.Controls.Panel _detailLayer = new() { IsVisible = false };
    private readonly StackPanel _sites = new() { Spacing = 2, Margin = new Thickness(0, 18, 0, 0) };
    private readonly ContentControl _farmingTop = new();
    private readonly PanelPrompts? _prompts;
    private int _farmingFilter;
    private Segment? _filter;

    public MaterialsPage(
        GapSource gap,
        JournalClock clock,
        EngineerSource? engineers = null,
        PanelNavigator? nav = null,
        Func<string, Task<bool>>? copy = null,
        ColumnWidthMemory? columnWidths = null,
        ColumnArrangementMemory? columnArrangements = null,
        Func<SystemSearchLink?>? systemSearch = null,
        Action<GalaxyMapStar>? showOnMap = null,
        PanelPrompts? prompts = null)
    {
        _prompts = prompts;
        _showOnMap = showOnMap;
        _systemSearch = systemSearch;
        _needed = new ArrangedTable<GapBuildLine>(NeededTable, Fields(), columnArrangements, columnWidths, columnArrangements?.Headset == true ? 12 : 16, headName: "MaterialsHead");
        _gap = gap;
        _engineers = engineers;
        _nav = nav;
        _copy = copy;
        _needed.Changed += Refresh;

        var root = PageFooter.Shell(_list, _body, Phrase, clock);

        _detailLayer.HorizontalAlignment = HorizontalAlignment.Stretch;
        _detailLayer.VerticalAlignment = VerticalAlignment.Stretch;

        Content = new Avalonia.Controls.Panel { Children = { root, _detailLayer } };

        Refresh();
    }

    /// <summary>Redraws against the live plans and the live inventory.</summary>
    public void Refresh()
    {
        CloseDetail();
        _needed.Refresh();

        var report = _gap.Report();
        var ledgers = _gap.Tracker(report).Ship;

        var suit = _gap.State()?.Suit ?? SuitInventory.Empty;
        var needs = NeedsOf(_gap.Tracker(report));

        _list.Content = ListOf(report, ledgers, suit, needs, _gap.View, Select);

        SeekTraders(TraderKinds(_gap.View, _farmingFilter));

        _body.Children.Clear();

        if (ledgers.FirstOrDefault(card => ViewOf(card) == _gap.View) is { } ledger)
        {
            Ledger(ledger);
            return;
        }

        if (_gap.View == FarmingView)
        {
            Farming();
            return;
        }

        if (_gap.View is BackpackView or LockerView)
        {
            OnFoot(_gap.View == LockerView, suit, needs);
            return;
        }

        Head(TitleText.Build("Needed by plans", TypeScale.Title, TitleRank.Screen), NeededHead, _body.Children);

        var notes = Notes(report);

        if (notes.Count > 0)
        {
            var stack = new StackPanel { Spacing = IndexPage.ListGap, Margin = new Thickness(0, 18, 0, 0) };

            foreach (var note in notes)
            {
                stack.Children.Add(note);
            }

            _body.Children.Add(stack);
        }

        if (report.Builds.Count == 0)
        {
            _body.Children.Add(Hint(NoPlans, new Thickness(0, 18, 0, 0)));
            return;
        }

        IReadOnlyList<GapBuildLine> lines = [.. report.Builds.SelectMany(build => build.Lines)];
        _body.Children.Add(LedgerTables.Arranger(_needed, lines, _prompts));

        if (ColumnFilter.Empty(_needed, lines) is { } hidden)
        {
            _body.Children.Add(hidden);

            return;
        }

        foreach (var build in report.Builds)
        {
            _body.Children.Add(Group(build, Open));
        }
    }

    /// <summary>The head's kind line: <c>Anaconda · 2 plans · 4 SHORT</c>, <c>Suit · grade 5 · 1 SHORT</c>.</summary>
    public static string KindLine(GapBuild build) => $"{KindOf(build)} · {Count(build.Short)} SHORT";

    /// <summary>What the build is: <c>Anaconda · 2 plans</c>, <c>Suit · grade 5</c>.</summary>
    public static string KindOf(GapBuild build) => build.Key.Kind switch
    {
        GapBuildKind.Ship =>
            $"{build.Hull} · {Count(build.Plans)} plan{(build.Plans == 1 ? string.Empty : "s")}",
        _ when build.Grade is { } grade =>
            $"{KindWord(build.Key.Kind)} · grade {Count(grade)}",
        _ => KindWord(build.Key.Kind),
    };

    /// <summary>RAW, MANUFACTURED or ENCODED for a ship material, ON FOOT for a locker item.</summary>
    public static string LedgerOf(MaterialEntry material) => material.Ledger switch
    {
        MaterialLedger.Material => (material.Category ?? "Material").ToUpperInvariant(),
        MaterialLedger.ShipLocker => "ON FOOT",
        MaterialLedger.Cargo or MaterialLedger.RareCargo => "CARGO",
        _ => "UNKNOWN",
    };

    /// <summary>The crumb that drills to one material's detail page.</summary>
    public static NavCrumb DetailCrumb(MaterialEntry material) =>
        new(DetailPrefix + material.Symbol, material.Name) { Level = DetailPrefix, Whole = true };

    /// <summary>The crumb that drills to one on-foot resource's detail page.</summary>
    public static NavCrumb OnFootCrumb(MaterialEntry material) =>
        new(OnFootPrefix + material.Symbol, material.Name) { Level = OnFootPrefix, Whole = true };

    /// <summary>What live plans need of each on-foot resource, by symbol.</summary>
    public static IReadOnlyDictionary<string, int> NeedsOf(MaterialTrackerReport tracker) =>
        tracker.OnFoot
            .SelectMany(card => card.Rows)
            .Where(row => row.Needed > 0)
            .GroupBy(row => row.Material.Symbol, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.Max(row => row.Needed), StringComparer.OrdinalIgnoreCase);

    /// <summary>One held on-foot resource: its name, the catalogue entry where there is one, the count and what plans need.</summary>
    public sealed record OnFootTile(string Name, MaterialEntry? Material, int Held, int Needed);

    /// <summary>
    /// The held items grouped by kind in <see cref="OnFootKinds"/> order, the same resource summed and empty kinds
    /// left out; tiles keep the order Elite wrote them in.
    /// </summary>
    public static IReadOnlyList<(string Kind, int Held, IReadOnlyList<OnFootTile> Tiles)> OnFootGroups(
        IReadOnlyList<SuitItem> items, IReadOnlyDictionary<string, int> needs) =>
        [.. OnFootKinds
            .Select(kind =>
            {
                var tiles = items
                    .Where(item => item.Count > 0 && string.Equals(item.Kind, kind, StringComparison.OrdinalIgnoreCase))
                    .GroupBy(item => JournalJson.Symbol(item.Name) ?? item.Name, StringComparer.OrdinalIgnoreCase)
                    .Select(group =>
                    {
                        var material = MaterialCatalogue.Find(group.Key);
                        var name = material?.Name ?? group.First().Speak();
                        var needed = material is null ? 0 : needs.GetValueOrDefault(material.Symbol);

                        return new OnFootTile(name, material, group.Sum(item => item.Count), needed);
                    })
                    .ToList();

                return (Kind: kind, Held: tiles.Sum(tile => tile.Held), Tiles: (IReadOnlyList<OnFootTile>)tiles);
            })
            .Where(group => group.Tiles.Count > 0)];

    /// <summary>A Backpack group's head figure, <c>4 HELD</c>; the backpack has no cap to draw.</summary>
    public static string BackpackFigure(int held) => $"{Thousands(held)} HELD";

    /// <summary>
    /// A Ship locker group's head figure: <c>647 / 1,000</c> against the per-kind cap, or
    /// <c>66 HELD · CAP 100 EACH</c> for Consumables, whose cap is per item.
    /// </summary>
    public static string LockerFigure(string kind, int held) =>
        kind == "Consumables"
            ? $"{Thousands(held)} HELD · CAP {Thousands(OnFootRules.ConsumableCapacityPerItem)} EACH"
            : $"{Thousands(held)} / {Thousands(OnFootRules.LockerCapacityPerCategory)}";

    internal static string Thousands(int n) => n.ToString("N0", CultureInfo.InvariantCulture);

    /// <summary>
    /// The list every Materials page draws: Needed by plans, the five ship ledgers, the backpack and ship
    /// locker, then the farming route.
    /// </summary>
    internal static ListColumn ListOf(
        GapReport report,
        IReadOnlyList<MaterialCard> ledgers,
        SuitInventory suit,
        IReadOnlyDictionary<string, int> needs,
        string view,
        Action<string> select)
    {
        var needed = report.Builds
            .SelectMany(build => build.Lines)
            .Select(line => line.Material.Symbol)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Count();

        return new ListColumn(
            [
                new SidebarGroup("Plans", [new SidebarItem(NeededView, "Needed by plans", Count(needed))]),
                new SidebarGroup(
                    "Ship materials",
                    [.. ledgers.Select(card => new SidebarItem(ViewOf(card), card.Name, Count(card.Rows.Count)))]),
                new SidebarGroup(
                    "On foot",
                    [
                        new SidebarItem(BackpackView, "Backpack", Count(TileCount(suit.Backpack, needs))),
                        new SidebarItem(LockerView, "Ship locker", Count(TileCount(suit.ShipLocker, needs))),
                    ]),
                new SidebarGroup(
                    "Farming",
                    [new SidebarItem(FarmingView, "Farming route", Count(FarmingRoute.For(null).Stops.Count))]),
            ],
            view,
            select);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _needed.Reopen();
        _gap.Changed -= OnChanged;
        _gap.Changed += OnChanged;
        Refresh();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _gap.Changed -= OnChanged;
        SeekTraders([]);
    }

    /// <summary>
    /// The title block under <c>Materials ›</c> with the view's traders, then <paramref name="head"/>, then the
    /// sentence that stops every trader search where one does.
    /// </summary>
    private void Head(TextBlock title, string head, Avalonia.Controls.Controls into)
    {
        var (figure, line, stopped) = Traders(TraderKinds(_gap.View, _farmingFilter));

        into.Add(TitleWith(title, TitleText.Context("Materials ›"), figure));

        if (line is not null)
        {
            into.Add(line);
        }

        into.Add(Hint(head, new Thickness(0, 10, 0, 0)));

        if (stopped is not null)
        {
            into.Add(Hint(stopped, new Thickness(0, 2, 0, 0)));
        }
    }

    /// <summary>The list key of a ledger card: <c>raw</c>, <c>guardian</c>.</summary>
    public static string ViewOf(MaterialCard card) => card.Name.ToLowerInvariant();

    /// <summary>
    /// A ledger's groups, one per grade; Guardian and Thargoid split by journal category first, headed
    /// <c>Manufactured · Grade 3</c>.
    /// </summary>
    public static IReadOnlyList<(string Head, int? Cap, IReadOnlyList<MaterialRow> Rows)> GroupsOf(MaterialCard card)
    {
        var byCategory = card.Name is "Guardian" or "Thargoid";

        return [.. card.Rows
            .GroupBy(row => (Category: byCategory ? row.Material.Category : null, row.Material.Grade))
            .OrderBy(group => group.Key.Category is { } category ? Array.IndexOf(Categories, category) : 0)
            .ThenBy(group => group.Key.Grade)
            .Select(group =>
            {
                var grade = group.Key.Grade is { } g ? $"Grade {Count(g)}" : "Ungraded";
                var head = group.Key.Category is { } category ? $"{category} · {grade}" : grade;

                return (head, group.First().Capacity, (IReadOnlyList<MaterialRow>)[.. group]);
            })];
    }

    private static int TileCount(IReadOnlyList<SuitItem> items, IReadOnlyDictionary<string, int> needs) =>
        OnFootGroups(items, needs).Sum(group => group.Tiles.Count);

    private void OnChanged() => Dispatcher.UIThread.Post(Refresh);

    internal void Select(string view)
    {
        _gap.View = view;
        Refresh();
    }

    /// <summary>Drills to a ship material's or an on-foot resource's detail page; a cargo row opens nothing.</summary>
    internal void Open(MaterialEntry material)
    {
        if (material.Ledger == MaterialLedger.Material)
        {
            _nav?.Drill(DetailCrumb(material));
        }
        else if (material.Ledger == MaterialLedger.ShipLocker)
        {
            _nav?.Drill(OnFootCrumb(material));
        }
    }

    private void OnFoot(bool locker, SuitInventory suit, IReadOnlyDictionary<string, int> needs)
    {
        _body.Children.Add(TitleText.Block(
            TitleText.Build(locker ? "Ship locker" : "Backpack", TypeScale.Title, TitleRank.Screen),
            TitleText.Context("Materials › On foot ›")));
        _body.Children.Add(Hint(locker ? LockerHead : BackpackHead, new Thickness(0, 10, 0, 0)));

        var groups = OnFootGroups(locker ? suit.ShipLocker : suit.Backpack, needs);

        if (groups.Count == 0)
        {
            _body.Children.Add(Hint(NothingCarried, new Thickness(0, 18, 0, 0)));
            return;
        }

        foreach (var (kind, held, tiles) in groups)
        {
            var figure = locker ? LockerFigure(kind, held) : BackpackFigure(held);
            var perItemCap = locker && kind == "Consumables" ? OnFootRules.ConsumableCapacityPerItem : (int?)null;

            _body.Children.Add(TileGroup(kind, figure, [.. tiles.Select(tile => OnFootTileOf(tile, perItemCap))]));
        }
    }

    /// <summary>One held resource: name, <c>NEED n</c> when a plan needs it, and the count, Yellow at a per-item cap.</summary>
    private Border OnFootTileOf(OnFootTile tile, int? cap)
    {
        var border = new Border
        {
            Height = TypeScale.MinimumTarget,
            Padding = new Thickness(12, 0),
            Child = TileWords(tile.Name, tile.Needed, tile.Held, cap is { } limit && tile.Held >= limit),
        };
        Hover(border);

        if (tile.Material is { } material)
        {
            Pressable(border, () => Open(material));
        }

        return border;
    }

    private void Ledger(MaterialCard card)
    {
        Head(TitleText.Build(card.Name, TypeScale.Title, TitleRank.Screen), LedgerHead, _body.Children);

        if (TraderLines.TryGetValue(card.Name, out var lines))
        {
            _body.Children.Add(Trader(card, lines, Open, _systemSearch?.Invoke(), _gap.State()?.Location.StarSystem));
            return;
        }

        foreach (var (head, cap, rows) in GroupsOf(card))
        {
            _body.Children.Add(Grade(head, cap, rows, Open));
        }
    }

    /// <summary>The trader lines of the Raw, Manufactured and Encoded ledgers, top row first.</summary>
    public static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> TraderLines =
        new Dictionary<string, IReadOnlyList<string>>
        {
            ["Raw"] = ["raw-1", "raw-2", "raw-3", "raw-4", "raw-5", "raw-6", "raw-7"],
            ["Manufactured"] =
            [
                "manufactured-chemical", "manufactured-thermic", "manufactured-heat", "manufactured-conductive",
                "manufactured-mechanical-components", "manufactured-capacitors", "manufactured-shielding",
                "manufactured-composite", "manufactured-crystals", "manufactured-alloys",
            ],
            ["Encoded"] =
            [
                "encoded-emission-data", "encoded-wake-scans", "encoded-shield-data", "encoded-encryption-files",
                "encoded-data-archives", "encoded-firmware",
            ],
        };

    /// <summary>The number of grade columns a trader ledger draws.</summary>
    public static int GradeColumns(string ledger) => ledger == "Raw" ? 4 : 5;

    /// <summary>One material at a trader line and grade, or null where the ledger holds none.</summary>
    public static MaterialRow? CellOf(MaterialCard card, string line, int grade) =>
        MaterialCatalogue.InLine(line).FirstOrDefault(entry => entry.Grade == grade) is { } entry
            ? card.Rows.FirstOrDefault(row => string.Equals(row.Material.Symbol, entry.Symbol, StringComparison.OrdinalIgnoreCase))
            : null;

    /// <summary>Grade heads over one band per trader line, a cell per grade, as the in-game trader lays them out.</summary>
    private static Control Trader(
        MaterialCard card, IReadOnlyList<string> lines, Action<MaterialEntry> open, SystemSearchLink? search, string? here)
    {
        var grades = GradeColumns(card.Name);
        var columns = string.Join(',', Enumerable.Repeat("*", grades));

        var heads = new Grid { ColumnDefinitions = new ColumnDefinitions(columns), ColumnSpacing = 2, Margin = new Thickness(0, 18, 0, 0) };

        for (var grade = 1; grade <= grades; grade++)
        {
            var head = new Border
            {
                Height = TypeScale.MinimumTarget,
                Padding = new Thickness(8, 0),
                Child = new StackPanel
                {
                    VerticalAlignment = VerticalAlignment.Center,
                    Children =
                    {
                        Typeset.Chrome(
                            $"GRADE {Count(grade)}", TypeScale.Meta, ThemeManager.WhiteKey,
                            weight: FontWeight.SemiBold, tracking: TypeScale.Meta * Fonts.ChromeTracking),
                        Typeset.Mono($"CAP {Count(MaterialGrades.CapacityOfGrade(grade) ?? 0)}", TypeScale.MetaSmall, ThemeManager.GreyKey),
                    },
                },
            };
            ThemeInk.Bind(head, Border.BackgroundProperty, ThemeManager.SlabKey);
            Grid.SetColumn(head, grade - 1);
            heads.Children.Add(head);
        }

        var stack = new StackPanel { Children = { heads } };

        foreach (var line in lines)
        {
            var first = MaterialCatalogue.InLine(line).FirstOrDefault();
            var name = Typeset.Chrome(
                first is null ? line : MaterialDetailPage.LineName(first), TypeScale.Meta, ThemeManager.WhiteKey,
                weight: FontWeight.SemiBold);

            var rule = new Border
            {
                BorderThickness = new Thickness(0, 0, 0, 1),
                Margin = new Thickness(0, 12, 0, 2),
                Padding = new Thickness(0, 0, 0, 4),
                Child = name,
            };
            ThemeInk.Bind(rule, Border.BorderBrushProperty, ThemeManager.Line2Key);
            stack.Children.Add(rule);

            var cells = new Grid { ColumnDefinitions = new ColumnDefinitions(columns), ColumnSpacing = 2 };
            var tiles = new Grid { ColumnDefinitions = new ColumnDefinitions(columns), ColumnSpacing = 2, Margin = new Thickness(0, 2, 0, 0) };

            for (var grade = 1; grade <= grades; grade++)
            {
                if (CellOf(card, line, grade) is { } row)
                {
                    var cell = Cell(row, open);
                    Grid.SetColumn(cell, grade - 1);
                    cells.Children.Add(cell);

                    if (search is not null && SearchTile(row, line, grade, search, here) is { } tile)
                    {
                        Grid.SetColumn(tile, grade - 1);
                        tiles.Children.Add(tile);
                    }
                }
            }

            stack.Children.Add(cells);

            if (tiles.Children.Count > 0)
            {
                stack.Children.Add(tiles);
            }
        }

        return stack;
    }

    /// <summary>One trader cell: the name as written, <c>NEED n</c> and the count under it, the capacity bar along the foot.</summary>
    private static Border Cell(MaterialRow row, Action<MaterialEntry> open)
    {
        var atCap = row.Capacity is { } cap && row.Held >= cap;

        var name = Typeset.Chrome(row.Material.Name, TypeScale.Control, ThemeManager.WhiteKey, weight: FontWeight.Medium, wrap: true);

        var foot = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 2, 0, 4) };
        var count = Mono(Count(row.Held), atCap ? ThemeManager.YellowKey : ThemeManager.AKey);
        Grid.SetColumn(count, 1);
        foot.Children.Add(count);

        if (row.Needed > 0)
        {
            foot.Children.Add(Typeset.Mono($"NEED {Count(row.Needed)}", TypeScale.MetaSmall, NeedKey(row.Held, row.Needed), vertical: VerticalAlignment.Center));
        }

        var bar = CapacityBar(row.Capacity is { } limit and > 0 ? (double)row.Held / limit : 0);
        DockPanel.SetDock(bar, Dock.Bottom);

        var tile = new Border
        {
            MinHeight = TypeScale.MinimumTarget,
            Child = new DockPanel
            {
                Children = { bar, new StackPanel { Margin = new Thickness(8, 6, 8, 0), Children = { name, foot } } },
            },
        };
        Hover(tile);
        Pressable(tile, () => open(row.Material));

        var held = row.Capacity is { } c ? $"{Count(row.Held)} of {Count(c)}" : Count(row.Held);
        AutomationProperties.SetName(
            tile,
            $"{row.Material.Name}, {held}" + (row.Needed > 0 ? $", need {Count(row.Needed)}" : string.Empty));

        return tile;
    }

    /// <summary>The label of an HGE search tile.</summary>
    public const string HgeLabel = "HGE";

    /// <summary>The tile under a High Grade Emission material's cell, or under a grade 4 raw's, or null where the cell has none.</summary>
    private static Border? SearchTile(MaterialRow row, string line, int grade, SystemSearchLink search, string? here)
    {
        if (EmissionRules.Holding(row.Material.Symbol) is { } group)
        {
            return Tile(
                HgeLabel, ThemeManager.AKey, upper: true,
                $"Search HGE systems for {row.Material.Name}",
                () => search.Run(EmissionSearch(group)));
        }

        if (grade == 4
            && FarmingSites.FastestFor(line) is { } site
            && string.Equals(site.MaterialSymbol, row.Material.Symbol, StringComparison.OrdinalIgnoreCase))
        {
            var current = string.Equals(site.System, here, StringComparison.OrdinalIgnoreCase);

            return Tile(
                site.System, current ? ThemeManager.CyanKey : ThemeManager.AKey, upper: false,
                $"Open {site.System} in Search, where {row.Material.Name} is found",
                () => search.OpenSystem(site.System));
        }

        return null;
    }

    private static Dictionary<string, string> EmissionSearch(EmissionGroup group)
    {
        var arguments = new Dictionary<string, string>(EmissionRules.SearchArguments(group), StringComparer.Ordinal);

        if (EmissionRules.MaxReportAgeHours(group) is { } hours)
        {
            arguments["max_report_age_hours"] = hours.ToString(CultureInfo.InvariantCulture);
        }

        return arguments;
    }

    /// <summary>
    /// A search tile: Tile ground, the Search tab's glyph and a label in <paramref name="inkKey"/>; Tile2 on hover and
    /// keyboard focus, solid A with Knock ink while pressed.
    /// </summary>
    private static Border Tile(string label, string inkKey, bool upper, string automationName, Action press)
    {
        var glyph = new Avalonia.Controls.Shapes.Path
        {
            Data = Geometry.Parse(TabGlyph.PathFor(PanelTab.Search)!),
            Width = TabGlyph.Size,
            Height = TabGlyph.Size,
            Stretch = Stretch.None,
            StrokeThickness = 1.6,
            StrokeJoin = PenLineJoin.Miter,
            StrokeLineCap = PenLineCap.Square,
            VerticalAlignment = VerticalAlignment.Center,
        };

        var words = upper
            ? Typeset.Chrome(
                label, TypeScale.Control, inkKey, weight: FontWeight.SemiBold, tracking: TypeScale.Control * Fonts.ChromeTracking,
                vertical: VerticalAlignment.Center)
            : Typeset.Chrome(label, TypeScale.Control, inkKey, weight: FontWeight.Medium, wrap: true, vertical: VerticalAlignment.Center);
        words.Margin = new Thickness(8, 0, 0, 0);
        Grid.SetColumn(words, 1);

        var tile = new Border
        {
            MinHeight = TypeScale.MinimumTarget,
            Padding = new Thickness(8, 0),
            Child = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*"),
                Children = { glyph, words },
            },
        };

        var pointerOver = false;
        var keyboardFocus = false;
        var pressed = false;
        IDisposable? ground = null;
        IDisposable? stroke = null;
        IDisposable? text = null;

        void Refresh()
        {
            ground?.Dispose();
            stroke?.Dispose();
            text?.Dispose();
            var ink = pressed ? ThemeManager.KnockKey : inkKey;
            ground = ThemeInk.Bind(tile, Border.BackgroundProperty, pressed ? ThemeManager.AKey : pointerOver || keyboardFocus ? ThemeManager.Tile2Key : ThemeManager.TileKey);
            stroke = ThemeInk.Bind(glyph, Avalonia.Controls.Shapes.Shape.StrokeProperty, ink);
            text = ThemeInk.Bind(words, TextBlock.ForegroundProperty, ink);
        }

        tile.PointerEntered += (_, _) =>
        {
            pointerOver = true;
            Refresh();
        };
        tile.PointerExited += (_, _) =>
        {
            pointerOver = false;
            pressed = false;
            Refresh();
        };
        tile.PointerPressed += (_, _) =>
        {
            pressed = true;
            Refresh();
        };
        tile.PointerReleased += (_, _) =>
        {
            pressed = false;
            Refresh();
        };
        tile.GotFocus += (_, e) =>
        {
            keyboardFocus = e.NavigationMethod is NavigationMethod.Tab or NavigationMethod.Directional;
            Refresh();
        };
        tile.LostFocus += (_, _) =>
        {
            keyboardFocus = false;
            Refresh();
        };
        Refresh();

        Pressable(tile, press);
        AutomationProperties.SetName(tile, automationName);

        return tile;
    }

    private void Farming()
    {
        _farmingTop.Content = FarmingTop();
        _body.Children.Add(_farmingTop);

        var filter = _filter = new Segment
        {
            ItemsSource = FarmingFilters,
            SelectedIndex = _farmingFilter,
            Height = TypeScale.MinimumTarget,
            MaxWidth = 560,
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 18, 0, 0),
        };
        filter.SelectionChanged += (_, _) => Filter(filter.SelectedIndex);

        _body.Children.Add(filter);
        _body.Children.Add(_sites);

        Sites();
    }

    /// <summary>The farming route's title block, its traders under the filter, and its head line.</summary>
    private StackPanel FarmingTop()
    {
        var top = new StackPanel();
        Head(TitleText.Build("Farming route", TypeScale.Title, TitleRank.Screen), FarmingHead, top.Children);

        return top;
    }

    /// <summary>Narrows the farming route to one of <see cref="FarmingFilters"/>.</summary>
    internal void Filter(int index)
    {
        _farmingFilter = Math.Clamp(index, 0, FarmingFilters.Count - 1);

        if (_filter is { } filter)
        {
            filter.SelectedIndex = _farmingFilter;
        }

        if (_gap.View == FarmingView)
        {
            SeekTraders(TraderKinds(FarmingView, _farmingFilter));
            _farmingTop.Content = FarmingTop();
        }

        Sites();
    }

    /// <summary>Redraws the site cards under the farming route's filter.</summary>
    private void Sites()
    {
        var route = FarmingRoute.For(_gap.State(), _farmingFilter > 0 ? FarmingFilters[_farmingFilter] : null);

        _sites.Children.Clear();

        if (!route.PositionKnown)
        {
            _sites.Children.Add(Hint(PositionUnknown, new Thickness(0, 0, 0, 10)));
        }

        foreach (var stop in route.Stops)
        {
            _sites.Children.Add(SiteCard(stop, _copy, _showOnMap));
        }
    }

    /// <summary>
    /// One site on slab: kinds, the material, system and body with coordinates, and the distance or
    /// <c>HERE</c>; then how to collect, respawn and trade down under a Line2 rule.
    /// </summary>
    private static Border SiteCard(FarmingStop stop, Func<string, Task<bool>>? copy, Action<GalaxyMapStar>? showOnMap = null)
    {
        var kinds = Chrome(stop.Kind ?? "Material", ThemeManager.GreyKey);
        kinds.HorizontalAlignment = HorizontalAlignment.Left;

        var name = new TextBlock
        {
            Text = stop.Material.ToUpperInvariant(),
            FontFamily = Fonts.ChromeFamily,
            FontSize = TypeScale.Subheading,
            FontWeight = FontWeight.SemiBold,
            LetterSpacing = TypeScale.Subheading * Fonts.ChromeTracking,
            Margin = new Thickness(0, 2, 0, 0),
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        ThemeInk.Bind(name, TextBlock.ForegroundProperty, ThemeManager.WhiteKey);

        TextBlock Place(string text)
        {
            var block = new TextBlock
            {
                Text = text,
                FontFamily = Fonts.ChromeFamily,
                FontSize = TypeScale.Control,
                FontWeight = FontWeight.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
            };
            ThemeInk.Bind(block, TextBlock.ForegroundProperty, stop.IsHere ? ThemeManager.CyanKey : ThemeManager.AKey);
            return block;
        }

        var place = Place($"{stop.System} {stop.Body}".ToUpperInvariant());

        var coordinates = new TextBlock
        {
            Text = "· " + stop.Coordinates,
            FontFamily = new FontFamily(Fonts.MonoFamily),
            FontSize = TypeScale.Control,
            Margin = new Thickness(copy is null ? 6 : 0, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        ThemeInk.Bind(coordinates, TextBlock.ForegroundProperty, ThemeManager.GreyKey);

        var where = new StackPanel { Orientation = Orientation.Horizontal, Children = { place } };

        if (copy is not null)
        {
            where.Children.Clear();
            where.Children.Add(SystemLink.Of(Place(stop.System.ToUpperInvariant()), stop.System));

            if (stop.Body is { Length: > 0 } body)
            {
                where.Children.Add(Place(body.ToUpperInvariant()));
            }

            var glyph = CopyGlyph.For(stop.System, copy);
            glyph.VerticalAlignment = VerticalAlignment.Center;
            where.Children.Add(glyph);
        }
        else
        {
            where.Margin = new Thickness(0, 4, 0, 0);
        }

        if (showOnMap is not null)
        {
            where.Children.Add(MapGlyph.For(() => showOnMap(new GalaxyMapStar(stop.System, stop.Site.Position))));
        }

        where.Children.Add(coordinates);

        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        head.Children.Add(new StackPanel { Children = { kinds, name, where } });

        if (Distance(stop) is { } reading)
        {
            var distance = Mono(reading, stop.IsHere ? ThemeManager.CyanKey : ThemeManager.AKey);
            distance.FontSize = TypeScale.Secondary;
            distance.VerticalAlignment = VerticalAlignment.Top;
            distance.Margin = new Thickness(16, 0, 0, 0);
            Grid.SetColumn(distance, 1);
            head.Children.Add(distance);
        }

        var facts = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*"), ColumnSpacing = 24 };
        facts.Children.Add(Fact(0, "How to collect", $"Collect {stop.Material} from the {stop.Method}."));
        facts.Children.Add(Fact(
            1,
            "Respawn",
            stop.NoRelogNeeded
                ?? (stop.RespawnsOnRelog
                    ? "A relog to the main menu respawns it."
                    : "Does not reliably respawn on a relog. Move on to the next cluster or tree.")));
        facts.Children.Add(Fact(2, "Trade down", TradeDownText(stop)));

        var rule = new Border
        {
            BorderThickness = new Thickness(0, 1, 0, 0),
            Margin = new Thickness(0, 12, 0, 0),
            Padding = new Thickness(0, 10, 0, 0),
            Child = facts,
        };
        ThemeInk.Bind(rule, Border.BorderBrushProperty, ThemeManager.Line2Key);

        var card = new Border
        {
            Padding = new Thickness(14, 12),
            Child = new StackPanel { Children = { head, rule } },
        };
        ThemeInk.Bind(card, Border.BackgroundProperty, ThemeManager.TileKey);

        return card;
    }

    /// <summary><c>HERE</c> in the site's system, <c>1,040.8 LY</c> elsewhere, null where the position is not known.</summary>
    public static string? Distance(FarmingStop stop) =>
        stop.IsHere ? Here
        : stop.Distance is { } ly ? ly.ToString("N1", CultureInfo.InvariantCulture) + " LY"
        : null;

    /// <summary>One trade per line, nearest grade first: <c>1 × G4 raw › 3 × G3</c>; a dash when there is none.</summary>
    public static string TradeDownText(FarmingStop stop)
    {
        var top = MaterialCatalogue.Find(stop.Site.MaterialSymbol)?.Grade is { } grade ? Count(grade) : "?";
        var kind = (stop.Kind ?? string.Empty).ToLowerInvariant();

        var lines = stop.TradeDowns
            .OrderByDescending(trade => trade.ToGrade)
            .Select(trade => $"{Count(trade.Give)} × G{top} {kind} › {Count(trade.Get)} × G{Count(trade.ToGrade)}")
            .ToList();

        if (stop.TradesAcross)
        {
            lines.Add("Also 6:1 across into any other encoded group.");
        }

        return lines.Count > 0 ? string.Join('\n', lines) : "—";
    }

    private static StackPanel Fact(int column, string label, string text)
    {
        var heading = Chrome(label, ThemeManager.GreyKey);
        heading.HorizontalAlignment = HorizontalAlignment.Left;

        var value = new TextBlock
        {
            Text = text,
            FontSize = TypeScale.Secondary,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 4, 0, 0),
        };
        ThemeInk.Bind(value, TextBlock.ForegroundProperty, ThemeManager.WhiteKey);

        var fact = new StackPanel { Children = { heading, value } };
        Grid.SetColumn(fact, column);
        return fact;
    }

    private static Control Grade(string head, int? cap, IReadOnlyList<MaterialRow> rows, Action<MaterialEntry> open) =>
        TileGroup(head, cap is { } limit ? $"CAP {Count(limit)}" : null, [.. rows.Select(row => Tile(row, open))]);

    /// <summary>A group head with an optional mono figure, then the tiles in a 3-column grid, 2px apart.</summary>
    private static Control TileGroup(string head, string? figure, IReadOnlyList<Control> tiles)
    {
        var name = TitleText.Build(head, TypeScale.Section, TitleRank.Group);
        name.VerticalAlignment = VerticalAlignment.Center;

        var heading = new WrapPanel { ItemSpacing = 12, LineSpacing = 4, Children = { name } };

        if (figure is not null)
        {
            var figureText = new TextBlock
            {
                Text = figure,
                FontFamily = new FontFamily(Fonts.MonoFamily),
                FontSize = TypeScale.MetaSmall,
                VerticalAlignment = VerticalAlignment.Center,
            };
            ThemeInk.Bind(figureText, TextBlock.ForegroundProperty, ThemeManager.GreyKey);
            heading.Children.Add(figureText);
        }

        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,*,*"),
            ColumnSpacing = 2,
            RowSpacing = 2,
            Margin = new Thickness(0, 10, 0, 0),
        };

        for (var i = 0; i < tiles.Count; i++)
        {
            if (i % 3 == 0)
            {
                grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            }

            var tile = tiles[i];
            Grid.SetRow(tile, i / 3);
            Grid.SetColumn(tile, i % 3);
            grid.Children.Add(tile);
        }

        return new StackPanel
        {
            Margin = new Thickness(0, 28, 0, 0),
            Children = { TitleText.GroupRow(heading), grid },
        };
    }

    /// <summary>One material: name, <c>NEED n</c> when a plan needs it, held in A or Yellow at cap, and a capacity bar.</summary>
    private static Border Tile(MaterialRow row, Action<MaterialEntry> open)
    {
        var atCap = row.Capacity is { } cap && row.Held >= cap;
        var words = new Border { Padding = new Thickness(12, 0), Child = TileWords(row.Material.Name, row.Needed, row.Held, atCap) };

        var bar = CapacityBar(row.Capacity is { } limit and > 0 ? (double)row.Held / limit : 0);
        DockPanel.SetDock(bar, Dock.Bottom);

        var tile = new Border
        {
            Height = TypeScale.MinimumTarget,
            Child = new DockPanel { Children = { bar, words } },
        };
        Hover(tile);
        Pressable(tile, () => open(row.Material));

        return tile;
    }

    /// <summary>A tile's line: the name, <c>NEED n</c> in mono when needed (see <see cref="NeedKey"/>), and the count in A, or Yellow at cap.</summary>
    private static Grid TileWords(string text, int needed, int held, bool atCap)
    {
        var name = new TextBlock
        {
            Text = text.ToUpperInvariant(),
            FontFamily = Fonts.ChromeFamily,
            FontSize = TypeScale.Control,
            FontWeight = FontWeight.SemiBold,
            LetterSpacing = TypeScale.Control * Fonts.ChromeTracking,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        ThemeInk.Bind(name, TextBlock.ForegroundProperty, ThemeManager.WhiteKey);

        var count = Mono(Count(held), atCap ? ThemeManager.YellowKey : ThemeManager.AKey);
        count.Margin = new Thickness(8, 0, 0, 0);
        Grid.SetColumn(count, 2);

        var words = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"), Children = { name, count } };

        if (needed > 0)
        {
            var need = new TextBlock
            {
                Text = $"NEED {Count(needed)}",
                FontFamily = new FontFamily(Fonts.MonoFamily),
                FontSize = TypeScale.MetaSmall,
                Margin = new Thickness(8, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
            };
            ThemeInk.Bind(need, TextBlock.ForegroundProperty, NeedKey(held, needed));
            Grid.SetColumn(need, 1);
            words.Children.Add(need);
        }

        return words;
    }

    /// <summary>A 3px Yellow fill over a YellowTrack ground, clamped to 0–1.</summary>
    internal static Grid CapacityBar(double fill)
    {
        var clamped = Math.Clamp(double.IsFinite(fill) ? fill : 0, 0, 1);

        var bar = new Grid
        {
            Height = 3,
            ColumnDefinitions = new ColumnDefinitions
            {
                new(new GridLength(clamped, GridUnitType.Star)),
                new(new GridLength(1 - clamped, GridUnitType.Star)),
            },
        };

        var ground = new Border();
        ThemeInk.Bind(ground, Border.BackgroundProperty, ThemeManager.YellowTrackKey);
        Grid.SetColumnSpan(ground, 2);

        var filled = new Border();
        ThemeInk.Bind(filled, Border.BackgroundProperty, ThemeManager.YellowKey);

        bar.Children.Add(ground);
        bar.Children.Add(filled);

        return bar;
    }

    /// <summary>Fills a row or tile with <paramref name="restKey"/>, and Tile2 while the pointer is over it or it has keyboard focus.</summary>
    internal static void Hover(Border target, string restKey = ThemeManager.TileKey)
    {
        var fill = ThemeInk.Bind(target, Border.BackgroundProperty, restKey);
        var pointerOver = false;
        var keyboardFocus = false;

        void Refresh()
        {
            fill.Dispose();
            fill = ThemeInk.Bind(target, Border.BackgroundProperty, pointerOver || keyboardFocus ? ThemeManager.Tile2Key : restKey);
        }

        target.PointerEntered += (_, _) =>
        {
            pointerOver = true;
            Refresh();
        };
        target.PointerExited += (_, _) =>
        {
            pointerOver = false;
            Refresh();
        };
        target.GotFocus += (_, e) =>
        {
            keyboardFocus = e.NavigationMethod is NavigationMethod.Tab or NavigationMethod.Directional;
            Refresh();
        };
        target.LostFocus += (_, _) =>
        {
            keyboardFocus = false;
            Refresh();
        };
    }

    private static string KindWord(GapBuildKind kind) => kind switch
    {
        GapBuildKind.Suit => "Suit",
        GapBuildKind.Weapon => "Weapon",
        _ => "Ship",
    };

    /// <summary>Runs the action when the target is pressed, or Enter or Space is pressed on it with focus.</summary>
    internal static void Pressable(Control target, Action press) => ListRow.Opens(target, press);

    internal static string Count(int n) => n.ToString(CultureInfo.InvariantCulture);

    /// <summary>The ink of a plan's need for a material: Cyan once what is held meets it, Red while it is short.</summary>
    internal static string NeedKey(int held, int needed) => held >= needed ? ThemeManager.CyanKey : ThemeManager.RedKey;

    private Control Group(GapBuild build, Action<MaterialEntry> open)
    {
        var name = TitleText.Build(build.Name, TypeScale.Section, TitleRank.Group);
        name.VerticalAlignment = VerticalAlignment.Center;

        var kind = new TextBlock
        {
            Text = KindLine(build),
            FontSize = TypeScale.Small,
            VerticalAlignment = VerticalAlignment.Center,
        };
        ThemeInk.Bind(kind, TextBlock.ForegroundProperty, ThemeManager.GreyKey);

        var head = new WrapPanel { ItemSpacing = 12, LineSpacing = 4, Children = { name, kind } };

        var rows = new StackPanel { Spacing = 2, Margin = new Thickness(0, 2, 0, 0), IsVisible = !ColumnFilter.HidesRows(_needed) };

        foreach (var line in _needed.Shown(build.Lines))
        {
            rows.Children.Add(Row(line, open, _needed));
        }

        return new StackPanel
        {
            Margin = new Thickness(0, 28, 0, 0),
            Children = { TitleText.GroupRow(head), LedgerTables.Sideways(_needed, new StackPanel { Children = { ColumnHeads(), rows } }) },
        };
    }

    private Control ColumnHeads() =>
        new Border { Padding = new Thickness(14, 0), Child = LedgerTables.Head(_needed, default) };

    /// <summary>Grade and Found at are offered and not shown until added; the gauge is a control column at the right.</summary>
    private static IReadOnlyList<TableField<GapBuildLine>> Fields() =>
    [
        StarSystemPage.Headed(ColumnHeadings[0], new TableColumn("Material", ColumnFit.Fill), line => NameCell(line.Material)),
        StarSystemPage.Headed(ColumnHeadings[1], new TableColumn("Ledger"), line => Chrome(LedgerOf(line.Material), ThemeManager.GreyKey))
            with { Filters = [ValueLists.One<GapBuildLine>("Category", line => LedgerOf(line.Material), "No category")] },
        StarSystemPage.Headed(
            ColumnHeadings[2], new TableColumn("HeldNeed"), line => Mono($"{Count(line.Held)} / {Count(line.Needed)}", ThemeManager.WhiteKey), right: true),
        StarSystemPage.Headed(
            ColumnHeadings[3],
            new TableColumn("Short"),
            line => Mono(line.Short > 0 ? Count(line.Short) : Met, NeedKey(line.Held, line.Needed)),
            right: true),
        LedgerTables.Added<GapBuildLine>(
            "Grade",
            new TableColumn("Grade"),
            line => TableCells.Number(line.Material.Grade),
            SortColumn<GapBuildLine>.Figure<int>("Grade", line => line.Material.Grade, SortDirection.Descending)) with { Alignment = HorizontalAlignment.Right },
        LedgerTables.Added<GapBuildLine>(
            "FoundAt",
            new TableColumn("FoundAt", ColumnFit.Fill) { Min = 140 },
            line => TableCells.List(line.Material.Origins),
            SortColumn<GapBuildLine>.Figure<int>("Found at", line => line.Material.Origins.Count, SortDirection.Descending))
            with { Filters = [ValueLists.Many<GapBuildLine>("Found at", line => line.Material.Origins, "Found nowhere")] },
        LedgerTables.Control<GapBuildLine>(new TableColumn("Gauge", ColumnFit.Fixed) { Fixed = GaugeColumn }, GaugeCell),
    ];

    private static TextBlock NameCell(MaterialEntry material)
    {
        var name = new TextBlock
        {
            Text = material.Name,
            FontSize = TypeScale.Secondary,
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
        };
        ThemeInk.Bind(name, TextBlock.ForegroundProperty, ThemeManager.WhiteKey);

        return name;
    }

    private static Control GaugeCell(GapBuildLine line)
    {
        var gauge = Gauge.Track(line.Needed > 0 ? (double)line.Held / line.Needed : 1, ThemeManager.AKey);
        gauge.VerticalAlignment = VerticalAlignment.Center;
        gauge.Margin = new Thickness(16, 0, 0, 0);

        return gauge;
    }

    private static Border Row(GapBuildLine line, Action<MaterialEntry> open, ArrangedTable<GapBuildLine> table)
    {
        var row = new Border
        {
            MinHeight = TypeScale.MinimumTarget,
            Padding = new Thickness(14, 0),
            Child = table.Row(line),
        };
        Hover(row);

        if (line.Material.Ledger is MaterialLedger.Material or MaterialLedger.ShipLocker)
        {
            Pressable(row, () => open(line.Material));
        }

        return row;
    }

    internal static TextBlock Chrome(string text, string key) =>
        Typeset.Chrome(
            text.ToUpperInvariant(), TypeScale.MetaSmall, key,
            weight: FontWeight.Medium, tracking: TypeScale.MetaSmall * Fonts.ChromeTracking, trimming: TextTrimming.CharacterEllipsis, vertical: VerticalAlignment.Center);

    internal static TextBlock Mono(string text, string key) =>
        Typeset.Mono(
            text, TypeScale.Control, key,
            vertical: VerticalAlignment.Center, horizontal: HorizontalAlignment.Right);

    internal static TextBlock Hint(string text, Thickness margin) =>
        Typeset.Text(text, TypeScale.Small, ThemeManager.GreyKey, wrap: true, margin: margin);

    private List<Control> Notes(GapReport report)
    {
        var notes = new List<Control>();

        if (report.Gates.Count > 0)
        {
            notes.Add(GatesNote(report));
        }

        if (report.Uncovered.Count > 0)
        {
            var n = report.Uncovered.Count;

            notes.Add(NoteLine(
                $"{Count(n)} planned slot{(n == 1 ? string.Empty : "s")} "
                + (n == 1 ? "has" : "have") + " no material total",
                () => OpenList("No material total — the reason is on each line", report.Uncovered)));
        }

        if (report.Assumed.Count > 0)
        {
            var n = report.Assumed.Count;

            notes.Add(NoteLine(
                $"{Count(n)} planned slot{(n == 1 ? string.Empty : "s")} "
                + (n == 1 ? "is" : "are") + " costed at the most expensive module",
                () => OpenList("Costed at the most expensive module", report.Assumed)));
        }

        return notes;
    }

    /// <summary>A note as a warning, its SHOW tile opening what <paramref name="open"/> shows.</summary>
    private static Control NoteLine(string text, Action open)
    {
        var show = LoadoutPages.Press("Show", open);

        AutomationProperties.SetName(show, text);

        return new Notice(NoticeLevel.Warning) { Text = text, Actions = { show } };
    }

    /// <summary>
    /// The Gates note: counted and named by job where an <see cref="EngineerSource"/> can say who unblocks
    /// them, the same set the Engineers page ranks (#477); the raw per-slot lines otherwise.
    /// </summary>
    private Control GatesNote(GapReport report)
    {
        if (_engineers is { } source)
        {
            var n = BlockedJobs(source.Read()).Count;

            return NoteLine(
                $"{Count(n)} planned grade{(n == 1 ? string.Empty : "s")} "
                + (n == 1 ? "is" : "are") + " beyond your engineers' ranks",
                () => OpenEngineerGates(source));
        }

        var slots = report.Gates.Count;

        return NoteLine(
            $"{Count(slots)} planned slot{(slots == 1 ? string.Empty : "s")} "
            + (slots == 1 ? "needs" : "need") + " a higher engineer rank",
            () => OpenList("No unlocked engineer offers these grades yet — costed at five rolls", report.Gates));
    }

    /// <summary>Every outstanding job the ranked route covers, across every candidate, grouped by job.</summary>
    private static IReadOnlyList<IReadOnlyList<PlannedWork>> BlockedJobs(EngineerReport report) =>
        [.. report.Route
            .SelectMany(candidate => candidate.Covers)
            .GroupBy(work => work.Job, StringComparer.Ordinal)
            .Select(job => (IReadOnlyList<PlannedWork>)[.. job])];

    /// <summary>One blocked job, readable and counted — "Grade 5 Long Range Weapon · Multi-cannon ×10".</summary>
    private static string DescribeBlockedJob(IReadOnlyList<PlannedWork> job)
    {
        var described = job[0].DescribeJob();
        var capitalised = char.ToUpperInvariant(described[0]) + described[1..];
        var named = job[0].Module is { Length: > 0 } module ? $"{capitalised} · {module}" : capitalised;

        return job.Count > 1 ? $"{named} ×{Count(job.Count)}" : named;
    }

    /// <summary>Where the Commander stands with one engineer — not started, invited, or unlocked at grade N.</summary>
    private static string Standing(EngineerStanding? standing, int needed)
    {
        if (standing is { IsUnlocked: true })
        {
            return $"unlocked at grade {Count(standing.Rank ?? 1)} of {Count(needed)} needed";
        }

        return standing is { IsInvited: true } ? "invited" : "not started";
    }

    /// <summary>Who is needed, which one first, how to get them, and what is still blocked (#477).</summary>
    private void OpenEngineerGates(EngineerSource source)
    {
        var report = source.Read();
        var route = report.Route.Where(candidate => candidate.Covers.Count > 0).ToList();
        var body = new List<Control>();

        if (route.Count == 0)
        {
            body.Add(LoadoutPages.Muted("Nobody left to unlock covers this."));
        }
        else
        {
            body.Add(LoadoutPages.Section("Who you need"));

            foreach (var candidate in route)
            {
                var needed = candidate.Covers.Max(work => work.Rank);
                var entry = report.Directory.FirstOrDefault(e => e.Engineer.Id == candidate.Engineer.Id);

                body.Add(LoadoutPages.Muted($"{candidate.Engineer.Name} — {Standing(entry?.Standing, needed)}"));
            }

            var first = route[0];

            body.Add(LoadoutPages.Section("Which one first"));
            body.Add(LoadoutPages.Muted($"{first.Engineer.Name}: {first.Summary()}"));

            body.Add(LoadoutPages.Section("How to get them"));

            foreach (var line in first.Working())
            {
                body.Add(LoadoutPages.Muted(line));
            }

            if (EngineersPages.AddPrerequisitesControl(
                    first.Engineer, first.Criteria, source, () => OpenEngineerGates(source)) is { } button)
            {
                body.Add(button);
            }
        }

        body.Add(LoadoutPages.Section("What is blocked"));

        foreach (var job in BlockedJobs(report))
        {
            body.Add(LoadoutPages.Muted(DescribeBlockedJob(job)));
        }

        body.Add(LoadoutPages.Muted("Material totals count these at the most rolls their grade can take."));

        OpenDetail("Beyond your engineers' ranks", body);
    }

    private void OpenList(string title, IReadOnlyList<string> lines) =>
        OpenDetail(title, [.. lines.Select(line => (Control)LoadoutPages.Muted(line))]);

    /// <summary>Opens the detail dialog in the page's own visual tree, replacing whatever was open.</summary>
    private void OpenDetail(string title, IReadOnlyList<Control> body)
    {
        var content = new StackPanel { Spacing = 4 };

        foreach (var line in body)
        {
            content.Children.Add(line);
        }

        var panel = new Border
        {
            BorderThickness = new Thickness(1),
            MaxWidth = 480,
            MaxHeight = 420,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Child = Modal.Build("Materials", title, content, [LoadoutPages.Press("Close", CloseDetail)]),
        };

        ThemeInk.Bind(panel, Border.BorderBrushProperty, ThemeManager.AKey);

        var backdrop = new Border { Name = DetailBackdropName };

        ThemeInk.Bind(backdrop, Border.BackgroundProperty, ThemeManager.ScrimKey);

        backdrop.PointerPressed += (_, e) =>
        {
            e.Handled = true;
            CloseDetail();
        };

        _detailLayer.Children.Clear();
        _detailLayer.Children.Add(backdrop);
        _detailLayer.Children.Add(panel);
        _detailLayer.IsVisible = true;
    }

    private void CloseDetail()
    {
        _detailLayer.IsVisible = false;
        _detailLayer.Children.Clear();
    }
}
