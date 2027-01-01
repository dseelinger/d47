using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Reactive;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D47.App.Controls;
using D47.App.Theming;
using D47.Core.Engineers;
using D47.Core.Interface;
using D47.Core.Knowledge;

namespace D47.App.Panel;

/// <summary>Commander › Assets › Engineers (Phase 28).</summary>
public static class EngineersPages
{
    /// <summary>The root: everybody, in the order they can be acted on.</summary>
    public const string DirectoryRoot = "engineers.directory";

    /// <summary>The solver, a level drilled from the directory.</summary>
    public const string RouteKey = "engineers.route";

    /// <summary>The crumb the directory's Route tile pushes.</summary>
    public static NavCrumb RouteCrumb { get; } =
        new(RouteKey, "Route")
        {
            Help = D47.Core.Capabilities.Builtin.EngineerCapability.Id,
            Spoken = ["engineers route", "engineer route"],
            SpokenOnly = true,
        };

    /// <summary>Whether a crumb is one of these pages rather than another root's.</summary>
    public static bool Owns(NavCrumb crumb) => crumb.Key.StartsWith("engineers.", StringComparison.Ordinal);

    /// <summary>How one engineer's crumb is keyed, so a page rebuilds from the trail alone.</summary>
    public const string WhoPrefix = "engineers.who:";

    /// <summary>Draws whichever level a crumb names.</summary>
    public static Control Build(
        NavCrumb crumb,
        EngineerSource source,
        PanelNavigator nav,
        EngineerDirectoryMemory? memory = null,
        Func<string, Task<bool>>? copy = null,
        bool headset = false,
        ColumnWidthMemory? columnWidths = null,
        ColumnArrangementMemory? columnArrangements = null,
        PanelPrompts? prompts = null)
    {
        if (crumb.Key.StartsWith(WhoPrefix, StringComparison.Ordinal))
        {
            return new EngineerPage(source, crumb.Key[WhoPrefix.Length..], nav, copy);
        }

        return crumb.Key == RouteKey
            ? new EngineerRoutePage(source, nav, memory)
            : new EngineerDirectoryPage(source, nav, memory, headset, columnWidths, columnArrangements, copy, prompts);
    }

    /// <summary>Whether the two checkbox filters leave this engineer on the list (#132).</summary>
    internal static bool Shown(EngineerDirectoryMemory? memory, Engineer engineer) =>
        memory is null || !memory.Hides(engineer);

    /// <summary>The crumb for one engineer, keyed on the id the journal writes rather than a name.</summary>
    public static NavCrumb Crumb(Engineer engineer) =>
        new(WhoPrefix + engineer.Id.ToString(CultureInfo.InvariantCulture), engineer.Name)
        {
            Level = WhoPrefix,
        };

    /// <summary>An engineer's name, pressable, wherever it is shown (remediation.md 12, item 7).</summary>
    internal static Control Name(
        Engineer engineer, PanelNavigator nav, double size, FontWeight weight = FontWeight.Normal)
    {
        var label = new TextBlock
        {
            Text = engineer.Name,
            FontSize = size,
            FontWeight = weight,
            TextWrapping = TextWrapping.Wrap,
        };

        ThemeInk.Bind(label, TextBlock.ForegroundProperty, ThemeManager.WhiteKey);

        var button = new Button
        {
            Content = label,
            Background = Brushes.Transparent,
            Padding = new Thickness(0, 2),
            HorizontalAlignment = HorizontalAlignment.Left,
            MinHeight = TypeScale.MinimumTarget,
        };

        button.Click += (_, _) => nav.Drill(Crumb(engineer));

        return button;
    }

    /// <summary>
    /// The control that adds every unmet line of an engineer's prerequisites to the checklist in one
    /// press, or null where every line is already met — there is no per-line control (#257).
    /// </summary>
    internal static Button? AddPrerequisitesControl(
        Engineer engineer, IReadOnlyList<UnlockCriterion> criteria, EngineerSource source, Action refresh)
    {
        if (criteria.Count == 0 || criteria.All(criterion => criterion.Met == true))
        {
            return null;
        }

        return LoadoutPages.Press("Add to checklist", () =>
        {
            source.AddPrerequisites(engineer);
            refresh();
        });
    }

    /// <summary>
    /// The "Unlock Prerequisites" section heading, with the add control on the same row where there is
    /// one to add (#257).
    /// </summary>
    internal static Control PrerequisitesHeader(
        Engineer engineer,
        IReadOnlyList<UnlockCriterion> criteria,
        EngineerSource source,
        Action refresh,
        bool compact = false)
    {
        if (AddPrerequisitesControl(engineer, criteria, source, refresh) is not { } button)
        {
            return LoadoutPages.Section("Unlock Prerequisites", compact);
        }

        var heading = new SelectableTextBlock { VerticalAlignment = VerticalAlignment.Bottom };

        TitleText.Style(heading, TypeScale.Section, TitleRank.Group);
        TitleText.Show(heading, "Unlock Prerequisites");

        var row = new DockPanel();
        DockPanel.SetDock(button, Dock.Right);
        row.Children.Add(button);
        row.Children.Add(heading);

        var section = TitleText.GroupRow(row);
        section.Margin = compact ? new Thickness(0, 4, 0, 2) : new Thickness(0, 14, 0, 6);

        return section;
    }

    /// <summary>
    /// A criterion's word on the status ladder and its ink — the same words wherever a criterion is shown
    /// (#126).
    /// </summary>
    internal static (string Word, string Key) Ladder(UnlockCriterion criterion) => criterion.State switch
    {
        UnlockCriterionState.Met => ("✓ MET", ThemeManager.BlueKey),
        UnlockCriterionState.Unknown => ("? UNKNOWN", ThemeManager.WhiteKey),
        UnlockCriterionState.InProgress => ("IN PROGRESS", ThemeManager.AKey),
        _ => ("NOT MET", ThemeManager.GreyKey),
    };

    /// <summary>One prerequisite as a Slab tile: its ladder word, the criterion, and its reading and gauge where it has them.</summary>
    internal static Control CriterionLine(UnlockCriterion criterion)
    {
        var (word, key) = Ladder(criterion);

        var box = new TextBlock
        {
            Text = word,
            FontFamily = new FontFamily(Fonts.ChromeFamily),
            FontSize = TypeScale.Meta,
            FontWeight = FontWeight.SemiBold,
            LetterSpacing = TypeScale.Meta * Fonts.ChromeTracking,
            VerticalAlignment = VerticalAlignment.Center,
        };
        ThemeInk.Bind(box, TextBlock.ForegroundProperty, key);

        var said = new SelectableTextBlock
        {
            Text = criterion.Text,
            FontSize = TypeScale.Body,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center,
        };
        ThemeInk.Bind(said, TextBlock.ForegroundProperty, ThemeManager.WhiteKey);

        var grid = new Grid
        {
            ColumnDefinitions = [new ColumnDefinition(96, GridUnitType.Pixel), new ColumnDefinition(GridLength.Star)],
            RowDefinitions = [new RowDefinition(GridLength.Auto)],
            ColumnSpacing = 12,
            RowSpacing = 4,
        };

        grid.Children.Add(box);
        Grid.SetColumn(said, 1);
        grid.Children.Add(said);

        var below = new List<Control>();

        if (criterion.Reading is { Length: > 0 } reading)
        {
            below.Add(LoadoutPages.Toned(reading, ThemeManager.AKey));
        }

        // A met line draws full even where the reading behind it fell short of the target — the journal
        // may have settled it some other way (#17).
        if (criterion.Measure is { } measure)
        {
            below.Add(LoadoutPages.MeasureBar(criterion.Met == true ? 1 : measure.Fill));
        }

        foreach (var child in below)
        {
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            Grid.SetRow(child, grid.RowDefinitions.Count - 1);
            Grid.SetColumn(child, 1);
            grid.Children.Add(child);
        }

        var tile = new Border { Padding = new Thickness(14, 10), Child = grid };
        ThemeInk.Bind(tile, Border.BackgroundProperty, ThemeManager.SlabKey);

        return tile;
    }

    /// <summary>Criteria as ladder tiles, 2px apart.</summary>
    internal static Control Criteria(IEnumerable<UnlockCriterion> criteria)
    {
        var stack = new StackPanel { Spacing = StatTile.Gap };

        foreach (var criterion in criteria)
        {
            stack.Children.Add(CriterionLine(criterion));
        }

        return stack;
    }
}

/// <summary>
/// A page that redraws when the plans or the Commander's position move underneath it, and lets go of
/// the source when it is detached — the same arrangement <see cref="LoadoutPage"/> makes, and
/// forgetting it once is a page that keeps redrawing after its tab has gone.
/// </summary>
public abstract class EngineerPageBase : UserControl
{
    protected EngineerPageBase(EngineerSource source) => Source = source;

    private IDisposable? _sized;

    protected EngineerSource Source { get; }

    /// <summary>Whether the panel is drawing mini, where headings are compact.</summary>
    protected bool Mini { get; private set; }

    protected abstract void Refresh();

    /// <summary>The page's line for the title line; a root page declares <see cref="IPageSummary"/>.</summary>
    public string Summary { get; private set; } = string.Empty;

    public event EventHandler? SummaryChanged;

    protected void Summarise(string summary)
    {
        if (summary == Summary)
        {
            return;
        }

        Summary = summary;
        SummaryChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Attach to detach, for the reason <see cref="LoadoutPage"/> spells out (remediation.md 13, item
    /// 1).
    /// </summary>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);

        Source.Changed += OnChanged;

        var panel = this.GetSelfAndVisualAncestors().OfType<PanelView>().FirstOrDefault();
        Mini = panel?.Mode == PanelMode.Mini;

        Refresh();

        _sized = panel?.GetObservable(PanelView.ModeProperty).Subscribe(new AnonymousObserver<PanelMode>(OnSurface));
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        Source.Changed -= OnChanged;
        _sized?.Dispose();
        _sized = null;
    }

    private void OnSurface(PanelMode mode)
    {
        var mini = mode == PanelMode.Mini;

        if (mini != Mini)
        {
            Mini = mini;
            Refresh();
        }
    }

    private void OnChanged() => Dispatcher.UIThread.Post(Refresh);
}

/// <summary>The directory (Phase 28, "Who can roll this"): one sortable table.</summary>
public sealed class EngineerDirectoryPage : EngineerPageBase, IFilterablePage, IPageSummary
{
    public const string TableId = "Engineers.Directory";
    public const string HeadName = "EngineersHead";
    public const string PreviousName = "EngineersPrevious";
    public const string NextName = "EngineersNext";

    /// <summary>The name prefix of a row's face; the engineer's id follows.</summary>
    public const string PortraitPrefix = "EngineerPortrait.";

    private const int StatusColumn = 2;

    private readonly PanelNavigator _nav;
    private readonly bool _headset;
    private readonly Func<string, Task<bool>>? _copy;

    private readonly StackPanel _list = new() { Spacing = Gaps.Tile };
    private readonly EngineerDirectoryMemory? _memory;

    private readonly CheckBox _colonia;
    private readonly CheckBox _onFoot;

    private readonly ArrangedTable<EngineerEntry> _table;
    private readonly PanelPrompts? _prompts;

    private string? _query;
    private int _page;

    public EngineerDirectoryPage(
        EngineerSource source,
        PanelNavigator nav,
        EngineerDirectoryMemory? memory = null,
        bool headset = false,
        ColumnWidthMemory? columnWidths = null,
        ColumnArrangementMemory? columnArrangements = null,
        Func<string, Task<bool>>? copy = null,
        PanelPrompts? prompts = null)
        : base(source)
    {
        _prompts = prompts;
        _copy = copy;
        _nav = nav;
        _memory = memory;
        _headset = headset;
        _table = new ArrangedTable<EngineerEntry>(
            TableId, Fields(), columnArrangements, headset ? null : columnWidths, headset ? 12 : 16, "Status", HeadName);

        _colonia = LabeledCheckBox.Caps("Hide the Colonia eight");
        _onFoot = LabeledCheckBox.Caps("Hide on-foot engineers");

        _colonia.IsChecked = memory?.HideColonia ?? false;
        _onFoot.IsChecked = memory?.HideOnFoot ?? false;

        // The checkbox owns the flag rather than mirroring it back — so a redraw never writes the
        // box back and there is no loop to break.
        _colonia.IsCheckedChanged += (_, _) =>
        {
            _memory?.RememberColonia(_colonia.IsChecked == true);
            _page = 0;
            Refresh();
        };

        _onFoot.IsCheckedChanged += (_, _) =>
        {
            _memory?.RememberOnFoot(_onFoot.IsChecked == true);
            _page = 0;
            Refresh();
        };

        var checks = new WrapPanel
        {
            ItemSpacing = 2,
            LineSpacing = 2,
            Margin = new Thickness(0, 0, 0, 10),
            Children = { _colonia, _onFoot, LoadoutPages.Press("Route", () => nav.Drill(EngineersPages.RouteCrumb)) },
        };

        _table.Sorted += () => _page = 0;
        _table.FilterChanged += () => _page = 0;
        _table.Changed += Refresh;

        var root = new DockPanel { Margin = new Thickness(14) };
        var say = LoadoutPages.SayLine("who should I unlock next");

        DockPanel.SetDock(checks, Dock.Top);
        DockPanel.SetDock(say, Dock.Bottom);

        root.Children.Add(checks);
        root.Children.Add(say);
        root.Children.Add(LoadoutPages.Scrolling(_list));

        Content = root;

        Refresh();
    }

    /// <summary>Status ascending, which is the order the directory comes in.</summary>
    public static readonly SortOrder DefaultOrder = new(StatusColumn, SortDirection.Ascending);

    /// <summary>The table's columns. Portrait does not sort.</summary>
    public static IReadOnlyList<SortColumn<EngineerEntry>> Heads() =>
    [
        SortColumn<EngineerEntry>.Plain(string.Empty),
        SortColumn<EngineerEntry>.Text("Engineer", entry => entry.Engineer.Name),
        SortColumn<EngineerEntry>.Figure("Status", entry => (int?)StatusRank(entry.Reach), SortDirection.Ascending),
        SortColumn<EngineerEntry>.Figure("Modules and grades", entry => (int?)entry.Engineer.Specialities.Count, SortDirection.Descending),
        SortColumn<EngineerEntry>.Figure("Planned", entry => entry.Wanted > 0 ? entry.Wanted : (int?)null, SortDirection.Descending) with { Second = "Modules" },
        SortColumn<EngineerEntry>.Figure("Opens", entry => entry.Gate.Count > 0 ? entry.Gate.Count : (int?)null, SortDirection.Descending),
        SortColumn<EngineerEntry>.Figure("Distance", entry => entry.LightYears, SortDirection.Ascending),
    ];

    /// <summary>Ready for Unlock, then Unlocked, then Needs a Referral.</summary>
    public static int StatusRank(EngineerReach reach) => reach switch
    {
        EngineerReach.WithinReach => 0,
        EngineerReach.Unlocked => 1,
        _ => 2,
    };

    /// <summary>The Status cell's words.</summary>
    public static string StatusText(EngineerEntry entry) => entry.Reach switch
    {
        EngineerReach.WithinReach => "Ready for Unlock",
        EngineerReach.Unlocked => entry.Standing?.Rank is { } rank
            ? $"Unlocked at grade {rank.ToString(CultureInfo.InvariantCulture)}"
            : "Unlocked",
        _ => "Needs a Referral",
    };

    /// <summary>Every module the engineer modifies with its top grade, in table order; the Modules and grades tooltip.</summary>
    public static string ModulesText(EngineerEntry entry) =>
        string.Join(" · ", entry.Engineer.Specialities.Select(speciality => speciality.IsGraded
            ? $"{speciality.Kind} {speciality.MaxGrade.ToString(CultureInfo.InvariantCulture)}"
            : speciality.Kind));

    /// <summary>The Opens cell's words, or null where the engineer opens nobody.</summary>
    public static string? OpensText(EngineerEntry entry) =>
        entry.GateLine is { Length: > 0 } line ? char.ToUpperInvariant(line[0]) + line[1..] : null;

    /// <summary>The panel keeps a drilled page; opening it again returns the table to its default order.</summary>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _table.Reopen();
        base.OnAttachedToVisualTree(e);
    }

    /// <summary>
    /// Thirty-eight people with ten specialities each is a scroll hunt, so the query takes rows away
    /// rather than only colouring them.
    /// </summary>
    public bool Filters => true;

    public void Filter(string? query)
    {
        _query = string.IsNullOrWhiteSpace(query) ? null : query.Trim();
        _page = 0;
        Refresh();
    }

    protected override void Refresh()
    {
        var report = Source.Read();

        Summarise(report.Summary());
        _list.Children.Clear();

        _table.Refresh();

        IReadOnlyList<EngineerEntry> matching = [.. report.Directory.Where(Matches).Where(NotHidden)];
        _list.Children.Add(LedgerTables.Arranger(_table, matching, _prompts));

        var table = new StackPanel { Spacing = Gaps.Tile };
        table.Children.Add(LedgerTables.Head(_table, new Thickness(14, 0)));

        var sorted = _table.Shown(matching);

        if (ColumnFilter.Empty(_table, matching) is { } hidden)
        {
            _list.Children.Add(LedgerTables.Sideways(_table, table));
            _list.Children.Add(hidden);

            return;
        }

        if (sorted.Count == 0)
        {
            _list.Children.Add(LedgerTables.Sideways(_table, table));
            _list.Children.Add(LoadoutPages.Muted(_query is null
                ? "No engineers on record, which should not be possible."
                : $"Nothing matches “{_query}”."));

            return;
        }

        IReadOnlyList<EngineerEntry> shown = sorted;

        if (_headset)
        {
            _page = FactionModel.ClampPage(_page, sorted.Count);
            shown = [.. sorted.Skip(_page * FactionModel.PageSize).Take(FactionModel.PageSize)];
        }

        foreach (var entry in shown)
        {
            var view = RowView(entry);
            view.IsVisible = !ColumnFilter.HidesRows(_table);
            table.Children.Add(view);
        }

        _list.Children.Add(LedgerTables.Sideways(_table, table));

        if (_headset && sorted.Count > FactionModel.PageSize)
        {
            _list.Children.Add(Pager(sorted.Count));
        }
    }

    /// <summary>The portrait is a control column at the left; System, Station and Referred by are offered and not shown until added.</summary>
    private IReadOnlyList<TableField<EngineerEntry>> Fields()
    {
        var heads = Heads();

        return
        [
            LedgerTables.Control<EngineerEntry>(new TableColumn("Portrait", ColumnFit.Fixed) { Fixed = TypeScale.MinimumTarget }, PortraitCell),
            StarSystemPage.Headed(heads[1], new TableColumn("Engineer", ColumnFit.Fill), NameCell),
            StarSystemPage.Headed(heads[2], new TableColumn("Status"), entry => StatusCell(entry, Showing(entry)))
                with { Filters = [ValueLists.One<EngineerEntry>("Status", StatusText, "No status")] },
            StarSystemPage.Headed(heads[3], new TableColumn("Modules", ColumnFit.Fill) { Min = 160 }, entry => ModulesCell(entry, Showing(entry)))
                with { Filters = [ValueLists.Many<EngineerEntry>("Modules", entry => entry.Engineer.Specialities.Select(speciality => speciality.Kind), "No modules")] },
            StarSystemPage.Headed(heads[4], new TableColumn("Planned"), entry => PlannedCell(entry, Showing(entry)), right: true),
            StarSystemPage.Headed(heads[5], new TableColumn("Opens"), entry => OpensCell(entry, Showing(entry)))
                with { Filters = [ValueLists.Many<EngineerEntry>("Opens", entry => entry.Gate.Select(engineer => engineer.Name), "Opens nobody")] },
            StarSystemPage.Headed(heads[6], new TableColumn("Distance"), entry => DistanceCell(entry, Showing(entry)), right: true),
            LedgerTables.Added<EngineerEntry>(
                "System",
                new TableColumn("System", ColumnFit.Fill),
                entry => CopyGlyph.LinkBeside(TableCells.Text(entry.Engineer.System), entry.Engineer.System, _copy),
                SortColumn<EngineerEntry>.Text("System", entry => entry.Engineer.System))
                with { Filters = [ValueLists.One<EngineerEntry>("System", entry => entry.Engineer.System, "No system")] },
            LedgerTables.Added<EngineerEntry>(
                "Station",
                new TableColumn("Station", ColumnFit.Fill),
                entry => TableCells.Text(entry.Engineer.Station),
                SortColumn<EngineerEntry>.Text("Station", entry => entry.Engineer.Station)),
            LedgerTables.Added<EngineerEntry>(
                "ReferredBy",
                new TableColumn("ReferredBy", ColumnFit.Fill) { Min = 140 },
                entry => TableCells.List(entry.Engineer.ReferredBy),
                SortColumn<EngineerEntry>.Figure<int>("Referred by", entry => entry.Engineer.ReferredBy.Count, SortDirection.Descending))
                with { Filters = [ValueLists.Many<EngineerEntry>("Referred by", entry => entry.Engineer.ReferredBy, "Not referred")] },
        ];
    }

    private bool Showing(EngineerEntry entry) =>
        _nav.Trail.Count > 0
        && string.Equals(_nav.Trail[^1].Key, EngineersPages.Crumb(entry.Engineer).Key, StringComparison.Ordinal);

    private static Border PortraitCell(EngineerEntry entry)
    {
        var portrait = new Border { Width = TypeScale.MinimumTarget, Height = TypeScale.MinimumTarget };
        ThemeInk.Bind(portrait, Border.BackgroundProperty, ThemeManager.SlabKey);
        var engineerId = entry.Engineer.Id;
        var faceBitmap = EngineerPictures.Face(engineerId);

        if (faceBitmap is not null)
        {
            var face = new Image
            {
                Name = PortraitPrefix + engineerId,
                Source = faceBitmap,
                Stretch = Stretch.UniformToFill,
                Width = TypeScale.MinimumTarget,
                Height = TypeScale.MinimumTarget,
            };
            SpeakerPictureViewer.Enlarges(face, () => EngineerPictures.Whole(engineerId));
            portrait.Child = face;
        }

        return portrait;
    }

    private TextBlock NameCell(EngineerEntry entry)
    {
        var name = ListRow.Name(new TextBlock { Text = entry.Engineer.Name, TextWrapping = TextWrapping.Wrap });
        Watched(name, entry.Engineer.Name);

        return name;
    }

    private TextBlock StatusCell(EngineerEntry entry, bool showing)
    {
        var status = StatusText(entry).ToUpperInvariant();
        var statusKey = entry.Reach switch
        {
            EngineerReach.WithinReach => ThemeManager.CyanKey,
            EngineerReach.Unlocked => ThemeManager.BlueKey,
            _ => ThemeManager.GreyKey,
        };

        var statusCell = Typeset.Chrome(
            status,
            TypeScale.Meta,
            statusKey,
            weight: FontWeight.SemiBold,
            tracking: TypeScale.Meta * Fonts.ChromeTracking,
            trimming: TextTrimming.CharacterEllipsis);
        Watched(statusCell, status);

        return Followed(statusCell, showing, secondary: false);
    }

    private static Control PlannedCell(EngineerEntry entry, bool showing) =>
        entry.Wanted > 0
            ? Followed(
                Typeset.Mono(
                    entry.Wanted.ToString(CultureInfo.InvariantCulture),
                    TypeScale.Small,
                    ThemeManager.AKey,
                    horizontal: HorizontalAlignment.Right,
                    align: TextAlignment.Right),
                showing,
                secondary: false)
            : new Border();

    private Control OpensCell(EngineerEntry entry, bool showing)
    {
        if (OpensText(entry) is not { } opens)
        {
            return new Border();
        }

        var cell = Typeset.Prose(opens, TypeScale.Small, ThemeManager.WhiteKey, trimming: TextTrimming.CharacterEllipsis);
        Watched(cell, opens);

        return Followed(cell, showing, secondary: false);
    }

    private Button RowView(EngineerEntry entry)
    {
        // Which row the right pane is drawing, and it is one comparison rather than a second piece of
        // state to keep in step (#110).
        var crumb = EngineersPages.Crumb(entry.Engineer);
        var showing = Showing(entry);

        var grid = _table.Row(entry);
        grid.VerticalAlignment = VerticalAlignment.Center;

        var button = ListRow.Dress(
            new Button
            {
                Content = grid,
                MinHeight = TypeScale.MinimumTarget,
                Padding = new Thickness(14, 6),
                HorizontalAlignment = HorizontalAlignment.Stretch,
            },
            showing);

        Avalonia.Automation.AutomationProperties.SetName(button, entry.Engineer.Name);
        button.Classes.Set(LoadoutPages.ShowingClass, showing);
        button.Click += (_, _) => _nav.Drill(crumb);

        return button;
    }

    private TextBlock ModulesCell(EngineerEntry entry, bool showing)
    {
        var cell = new TextBlock
        {
            FontFamily = new FontFamily(Fonts.ProseFamily),
            FontSize = TypeScale.Small,
            TextWrapping = TextWrapping.Wrap,
        };

        if (showing)
        {
            ListRow.NameInk(cell);
        }
        else
        {
            ThemeInk.Bind(cell, TextBlock.ForegroundProperty, ThemeManager.WhiteKey);
        }

        var inlines = cell.Inlines!;
        var first = true;

        foreach (var speciality in entry.Engineer.Specialities)
        {
            if (!first)
            {
                var separator = new Run(" · ");

                if (!showing)
                {
                    ThemeInk.Bind(separator, TextElement.ForegroundProperty, ThemeManager.GreyKey);
                }

                inlines.Add(separator);
            }

            first = false;
            inlines.Add(new Run(speciality.Kind));

            if (speciality.IsGraded)
            {
                inlines.Add(new Run(" " + speciality.MaxGrade.ToString(CultureInfo.InvariantCulture))
                {
                    FontFamily = new FontFamily(Fonts.MonoFamily),
                });
            }
        }

        Watched(cell, ModulesText(entry));

        return cell;
    }

    private static StackPanel DistanceCell(EngineerEntry entry, bool showing)
    {
        var cell = new StackPanel { HorizontalAlignment = HorizontalAlignment.Right };

        cell.Children.Add(Followed(
            Typeset.Mono(
                EngineerSay.Distance(entry.LightYears),
                TypeScale.Small,
                entry.LightYears is null ? ThemeManager.GreyKey : ThemeManager.WhiteKey,
                horizontal: HorizontalAlignment.Right,
                align: TextAlignment.Right),
            showing,
            secondary: entry.LightYears is null));

        if (entry.Jumps is { } jumps)
        {
            cell.Children.Add(Followed(
                Typeset.Prose(
                    EngineerSay.Jumps(jumps),
                    TypeScale.Meta,
                    ThemeManager.GreyKey,
                    horizontal: HorizontalAlignment.Right,
                    align: TextAlignment.Right),
                showing,
                secondary: true));
        }

        return cell;
    }

    /// <summary>On the row of the engineer on show the inks follow the selected row's, not the cell's own.</summary>
    private static TextBlock Followed(TextBlock block, bool showing, bool secondary)
    {
        if (showing)
        {
            _ = secondary ? ListRow.SecondaryInk(block) : ListRow.NameInk(block);
        }

        return block;
    }

    private void Watched(TextBlock cell, string full)
    {
        if (!_headset)
        {
            TruncationTip.Watch(cell, () => full);
        }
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
            Refresh();
        };
        next.Click += (_, _) =>
        {
            _page++;
            Refresh();
        };

        var tiles = new StackPanel { Orientation = Orientation.Horizontal, Spacing = Gaps.Tile, Children = { previous, next } };
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 8, 0, 0) };
        Grid.SetColumn(tiles, 1);
        grid.Children.Add(readout);
        grid.Children.Add(tiles);

        return grid;
    }

    /// <summary>Whether this engineer survives the two checkbox filters (#132).</summary>
    private bool NotHidden(EngineerEntry entry) => EngineersPages.Shown(_memory, entry.Engineer);

    private bool Matches(EngineerEntry entry) =>
        _query is not { } query
        || entry.Engineer.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
        || (entry.Engineer.System?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false)
        || entry.Engineer.Specialities.Any(speciality =>
            speciality.Kind.Contains(query, StringComparison.OrdinalIgnoreCase));
}

/// <summary>One engineer (Phase 28, "Who can roll this").</summary>
public sealed class EngineerPage : EngineerPageBase
{
    private const int PlannedShown = 8;

    private readonly string _id;
    private readonly PanelNavigator _nav;
    private readonly Func<string, Task<bool>>? _copy;
    private readonly StackPanel _body = new() { Spacing = 2 };

    public EngineerPage(EngineerSource source, string id, PanelNavigator nav, Func<string, Task<bool>>? copy = null)
        : base(source)
    {
        _id = id;
        _nav = nav;
        _copy = copy;

        var root = new DockPanel { Margin = new Thickness(14) };
        var say = LoadoutPages.SayLine("where is Felicity Farseer");

        DockPanel.SetDock(say, Dock.Bottom);

        root.Children.Add(say);
        root.Children.Add(LoadoutPages.Scrolling(_body));

        Content = root;

        Refresh();
    }

    protected override void Refresh()
    {
        _body.Children.Clear();

        var report = Source.Read();

        var entry = int.TryParse(_id, CultureInfo.InvariantCulture, out var id)
            ? report.Directory.FirstOrDefault(row => row.Engineer.Id == id)
            : null;

        if (entry is null)
        {
            _body.Children.Add(LoadoutPages.Muted("I have no record of that engineer."));
            return;
        }

        var engineer = entry.Engineer;

        _body.Children.Add(Title(engineer.Name));

        // The workshop has a row of its own, so its copy glyph does not narrow the name to a third of the pane.
        var tiles = new List<Control>();

        if (entry.LightYears is not null)
        {
            tiles.Add(StatTile.Build("Distance", entry.Aside, StatInk.Number));
        }

        tiles.Add(StatTile.Build("Where you stand", entry.Status));

        _body.Children.Add(Workshop(engineer, report.From));
        _body.Children.Add(StatTile.Grid(tiles, maxColumns: 2));

        // Where the pin lives — d47 has no journal event for one, so the Commander says so here (#113).
        var (pinned, _) = LabeledCheckBox.Build("A blueprint is pinned with them");
        pinned.IsChecked = Source.IsPinned(engineer.Id);
        pinned.Margin = new Thickness(0, 8, 0, 0);

        pinned.IsCheckedChanged += (_, _) => Source.Pin(engineer.Id, pinned.IsChecked == true);

        _body.Children.Add(pinned);

        if (entry.GateLine is { Length: > 0 } gate)
        {
            _body.Children.Add(LoadoutPages.Muted(gate));
        }

        // One per line rather than one running clause (remediation.md 16, item 6).
        _body.Children.Add(LoadoutPages.Section("Grades", Mini));

        if (entry.SpecialityLines.Count == 0)
        {
            _body.Children.Add(LoadoutPages.Toned(entry.Specialities, ThemeManager.AKey));
        }
        else
        {
            foreach (var speciality in entry.SpecialityLines)
            {
                _body.Children.Add(LoadoutPages.Toned("•  " + speciality, ThemeManager.AKey));
            }
        }

        // The reason to care about this engineer, before what reaching them costs (#109).
        if (entry.Planned.Count > 0)
        {
            _body.Children.Add(LoadoutPages.Section(
                entry.Reach == EngineerReach.Unlocked ? "Planned work" : "What unlocking them buys",
                Mini));

            foreach (var work in entry.Planned.Take(PlannedShown))
            {
                _body.Children.Add(Listed(ListRow.NameInk(new SelectableTextBlock
                {
                    Text = work.Describe(),
                    FontSize = TypeScale.Body,
                    TextWrapping = TextWrapping.Wrap,
                })));
            }

            if (entry.Planned.Count > PlannedShown)
            {
                _body.Children.Add(LoadoutPages.Muted(
                    $"and {(entry.Planned.Count - PlannedShown).ToString(CultureInfo.InvariantCulture)} more."));
            }
        }

        // Unlock Prerequisites, with what is already done marked (remediation.md 13, item 12).
        if (entry.Reach != EngineerReach.Unlocked && entry.Criteria.Count > 0)
        {
            _body.Children.Add(EngineersPages.PrerequisitesHeader(engineer, entry.Criteria, Source, Refresh, Mini));
            _body.Children.Add(EngineersPages.Criteria(entry.Criteria));
        }

        // The way in, stop by stop.
        if (entry.Chain.IsDone)
        {
            var done = LoadoutPages.Muted("Nothing stands between you and them.");
            done.Margin = new Thickness(0, 10, 0, 0);

            _body.Children.Add(done);
        }
        else
        {
            _body.Children.Add(LoadoutPages.Section("The way in", Mini));

            foreach (var step in entry.Chain.Steps)
            {
                _body.Children.Add(Listed(Stop(step, report.From)));
            }
        }

        // The prose the table carries, last, because it is the part a Commander reads once.
        foreach (var (caption, text) in new[]
                 {
                     ("Earning the invitation", engineer.Meeting),
                     ("The invitation asks for", engineer.Unlock),
                 })
        {
            if (entry.Reach != EngineerReach.Unlocked && text is { Length: > 0 })
            {
                _body.Children.Add(LoadoutPages.Section(caption, Mini));
                _body.Children.Add(LoadoutPages.Muted(text));
            }
        }
    }

    /// <summary>The engineer's name as the screen title block.</summary>
    private Control Title(string name)
    {
        var block = TitleText.Style(
            new SelectableTextBlock { TextWrapping = TextWrapping.Wrap },
            TypeScale.Heading,
            TitleRank.Screen);

        TitleText.Show(block, name);

        var title = TitleText.Block(block);
        title.Margin = new Thickness(0, 0, 0, Mini ? 4 : 10);

        return title;
    }

    /// <summary>Where the engineer works, Cyan where it is the Commander's system, with the copy glyph inside the tile.</summary>
    private Control Workshop(Engineer engineer, string? here)
    {
        var system = engineer.System;
        var ink = Here(system, here) ? StatInk.Here : StatInk.Value;
        var tile = StatTile.Build("Workshop", engineer.Where, ink);

        return CopyGlyph.WithCopy(tile, system, _copy, link: true);
    }

    private static bool Here(string? system, string? here) =>
        system is { Length: > 0 } && string.Equals(system, here, StringComparison.OrdinalIgnoreCase);

    /// <summary>One stop on the way in: the engineer's name opens them, and the rest of the stop stays beside it (remediation.md 12, item 7).</summary>
    private Control Stop(UnlockStep step, string? here)
    {
        var stop = new StackPanel { Spacing = 2 };
        var row = new WrapPanel { Orientation = Orientation.Horizontal };

        row.Children.Add(EngineersPages.Name(step.Engineer, _nav, TypeScale.Body));

        if (step.SystemSplit() is { } split && _copy is { } stopCopy)
        {
            var system = Said(split.System);

            if (Here(split.System, here))
            {
                ThemeInk.Bind(system, TextBlock.ForegroundProperty, ThemeManager.CyanKey);
            }

            if (split.Before.Length > 0)
            {
                row.Children.Add(Said(split.Before));
            }

            row.Children.Add(CopyGlyph.LinkBeside(system, split.System, stopCopy));
            row.Children.Add(Said(split.After));
        }
        else
        {
            row.Children.Add(Said(step.Rest()));
        }

        stop.Children.Add(row);

        if (step.Meeting is { Length: > 0 } meeting)
        {
            stop.Children.Add(LoadoutPages.Muted($"first: {meeting}"));
        }

        if (step.Tribute is { Length: > 0 } tribute)
        {
            stop.Children.Add(LoadoutPages.Muted($"hand over: {tribute}"));
        }

        return stop;
    }

    private static SelectableTextBlock Said(string text)
    {
        var block = new SelectableTextBlock
        {
            Text = text,
            FontSize = TypeScale.Body,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center,
        };

        ThemeInk.Bind(block, TextBlock.ForegroundProperty, ThemeManager.AKey);

        return block;
    }

    /// <summary>A read-only list row holding <paramref name="content"/>.</summary>
    private static Border Listed(Control content) =>
        ListRow.Dress(new Border { Child = content });
}

/// <summary>The solver (Phase 28, "The fastest way in").</summary>
public sealed class EngineerRoutePage : EngineerPageBase, IPageSummary
{
    private const int Shown = 5;

    private readonly PanelNavigator _nav;
    private readonly EngineerDirectoryMemory? _memory;

    private readonly StackPanel _body = new() { Spacing = 2 };

    public EngineerRoutePage(EngineerSource source, PanelNavigator nav, EngineerDirectoryMemory? memory = null)
        : base(source)
    {
        _nav = nav;
        _memory = memory;
        var root = new DockPanel { Margin = new Thickness(14) };
        var say = LoadoutPages.SayLine("who should I unlock next");

        DockPanel.SetDock(say, Dock.Bottom);

        root.Children.Add(say);
        root.Children.Add(LoadoutPages.Scrolling(_body));

        Content = root;

        Refresh();
    }

    protected override void Refresh()
    {
        _body.Children.Clear();

        var report = Source.Read();

        Summarise(report.Summary());

        // What the ranking was measured from, said out loud.
        _body.Children.Add(LoadoutPages.Muted(Measured(report)));

        // The Directory's two ticks take rows off this ranking too, without touching the ranking itself
        // (#132) — EngineerPlanService.Describe() reads the same UnlockPlanner.Rank output for the
        // spoken answer, which stays unfiltered.
        var route = report.Route.Where(candidate => EngineersPages.Shown(_memory, candidate.Engineer)).ToList();

        if (route.Count == 0)
        {
            _body.Children.Add(LoadoutPages.Muted(
                "There is nobody left to unlock at the grade your plans ask for."));

            return;
        }

        foreach (var candidate in route.Take(Shown))
        {
            // The ranked name opens that engineer rather than merely heading a block (remediation.md 12, item
            // 7).
            var row = Ranked(candidate);
            row.Margin = new Thickness(0, 12, 0, 0);
            _body.Children.Add(row);

            var unlocked = report.Directory.Any(
                entry => entry.Engineer.Id == candidate.Engineer.Id && entry.Reach == EngineerReach.Unlocked);

            if (!unlocked
                && EngineersPages.AddPrerequisitesControl(candidate.Engineer, candidate.Criteria, Source, Refresh)
                    is { } button)
            {
                button.Margin = new Thickness(0, 2, 0, 0);
                _body.Children.Add(button);
            }

            if (!unlocked && candidate.Criteria.Count > 0)
            {
                _body.Children.Add(EngineersPages.Criteria(candidate.Criteria));
            }

            foreach (var line in candidate.Working())
            {
                _body.Children.Add(LoadoutPages.Muted(line));
            }
        }

        if (route.Count > Shown)
        {
            // Said rather than silently cut.
            var more = LoadoutPages.Muted(
                $"{(route.Count - Shown).ToString(CultureInfo.InvariantCulture)} more ranked "
                + "below these, on the Directory.");
            more.Margin = new Thickness(0, 10, 0, 0);

            _body.Children.Add(more);
        }
    }

    /// <summary>A candidate as a pressable list row: the name, and the ranking's summary under it.</summary>
    private Button Ranked(UnlockCandidate candidate)
    {
        var crumb = EngineersPages.Crumb(candidate.Engineer);
        var showing = _nav.Trail.Count > 0
                      && string.Equals(_nav.Trail[^1].Key, crumb.Key, StringComparison.Ordinal);

        var name = ListRow.Name(new TextBlock { Text = candidate.Engineer.Name, TextWrapping = TextWrapping.Wrap });

        var summary = ListRow.Sub(new TextBlock { Text = candidate.Summary(), TextWrapping = TextWrapping.Wrap });

        var button = ListRow.Dress(
            new Button
            {
                Content = new StackPanel { Spacing = 1, Children = { name, summary } },
                HorizontalAlignment = HorizontalAlignment.Stretch,
            },
            showing);

        button.Click += (_, _) => _nav.Drill(crumb);

        return button;
    }

    private static string Measured(EngineerReport report)
    {
        if (report.From is not { Length: > 0 } here)
        {
            return "I do not know where you are yet, so nothing here is ranked by distance.";
        }

        return report.JumpRange is { } range
            ? $"Measured from {here}, at {range.ToString("N1", CultureInfo.InvariantCulture)} ly a jump."
            : $"Measured from {here}. No jump range reported, so distances are in light years only.";
    }
}
