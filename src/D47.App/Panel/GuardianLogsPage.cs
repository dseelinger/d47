using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using D47.App.Controls;
using D47.App.Theming;
using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Journal;
using D47.Core.Knowledge;

namespace D47.App.Panel;

/// <summary>
/// Commander › Ledgers › Guardian logs: the Ram Tah logs the Commander has marked decoded, the logs the last site
/// approached gives, and the nearest sites for the rest.
/// </summary>
public sealed class GuardianLogsPage : UserControl, IPageChrome
{
    public const string PageKey = "guardian-logs";

    public const string SummaryText = "Ram Tah's logs you have decoded, and where the rest are.";

    public const string OnlyRemainingLabel = "Only what remains";

    public const string LastSiteTitle = "Last site approached";

    public const string NearestTitle = "Nearest sites for what remains";

    public const string HintText = "Tick each log as its obelisk gives it to you. D47 keeps the record for this Commander.";

    public const string UnknownSiteText = "D47 has no record of which logs this site gives.";

    public const string NoPositionText = "D47 does not know where you are, so it cannot say which sites are nearest.";

    public const string NoCommanderText =
        "No Elite Dangerous journal has been detected yet, so there is no Commander to keep Guardian logs for.";

    public const string NotSavedLabel = "Log not saved";

    public const string NotSavedText = "D47 could not save the Guardian log record, so nothing has changed.";

    public const string TableId = "GuardianLogsNearest";

    /// <summary>How many sites the nearest table lists.</summary>
    public const int NearestListed = 5;

    private const double BlockGap = 24;

    private const double SectionGap = 10;

    private const double CountsWidth = 900;

    private readonly Func<CommanderGameState?> _state;
    private readonly GuardianLogStore _store;
    private readonly bool _headset;
    private readonly Func<string, Task<bool>>? _copy;
    private readonly Segment _kinds = new() { Name = "GuardianLogKinds", ItemsSource = ["Ruins", "Structures"], SelectedIndex = 0 };
    private readonly CheckBox _onlyRemaining = LabeledCheckBox.Caps(OnlyRemainingLabel);
    private readonly ArrangedTable<GuardianLogsFound> _nearest;
    private readonly StackPanel _body = new() { Spacing = BlockGap };
    private readonly PanelPrompts? _prompts;

    private Seen? _seen;
    private long? _here;
    private string? _notSavedIn;

    /// <summary>What the page drew from; the marks compare by reference, since the store replaces the set when one changes.</summary>
    private sealed record Seen(
        string? FrontierId,
        IReadOnlySet<GuardianLogName> Decoded,
        RamTahMissions Live,
        GuardianApproach? Ruin,
        GuardianApproach? Structure,
        long? SystemAddress,
        string? StarSystem,
        StarPosition? At);

    public GuardianLogsPage(
        Func<CommanderGameState?> state,
        GuardianLogStore store,
        bool headset = false,
        ColumnWidthMemory? columnWidths = null,
        Func<string, Task<bool>>? copy = null,
        ColumnArrangementMemory? columnArrangements = null,
        PanelPrompts? prompts = null)
    {
        _prompts = prompts;
        _state = state;
        _store = store;
        _headset = headset;
        _copy = copy;

        _nearest = new ArrangedTable<GuardianLogsFound>(
            TableId, Fields(), columnArrangements, headset ? null : columnWidths, headset ? 12 : 16, sortedByDefault: "Distance");
        _nearest.Changed += Draw;

        if (headset)
        {
            _kinds.Height = TypeScale.MinimumTarget;
        }

        _kinds.SelectionChanged += (_, _) =>
        {
            _notSavedIn = null;
            Draw();
        };

        _onlyRemaining.IsCheckedChanged += (_, _) => Draw();

        Content = new StackPanel { Spacing = BlockGap, Children = { _kinds, _body } };
        Open();
    }

    public Control? BarTool => _onlyRemaining;

    public string? HelpTopic => GuardianLogsCapability.Id;

    private GuardianSiteKind Kind => _kinds.SelectedIndex == 1 ? GuardianSiteKind.Structure : GuardianSiteKind.Ruin;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);

        _nearest.Reopen();
        _onlyRemaining.IsChecked = false;
        Open();
    }

    /// <summary>Redraws when the marks, the missions, the last sites, the Commander or where they are has changed.</summary>
    public bool Tick()
    {
        var now = Read();

        if (now == _seen)
        {
            return false;
        }

        if (now.FrontierId != _seen?.FrontierId)
        {
            Open();
        }
        else
        {
            Draw();
        }

        return true;
    }

    /// <summary>"32 of 101".</summary>
    public static string CountText(int decoded, int total) => string.Create(CultureInfo.InvariantCulture, $"{decoded} of {total}");

    /// <summary>"8 of its 9 logs remain".</summary>
    public static string LeftText(int left, int total) =>
        string.Create(CultureInfo.InvariantCulture, $"{left} of its {total} {(total == 1 ? "log" : "logs")} {Remain(left)}");

    /// <summary>"Guardian Casket · Guardian Urn", or "Guardian Orb ×2" for one item twice.</summary>
    public static string ItemsText(GuardianLog log)
    {
        var first = NameOf(log.First);

        return log.Second is not { } second ? first
            : second == log.First ? $"{first} ×2"
            : $"{first} · {NameOf(second)}";
    }

    /// <summary>The body's name without its system's: "1 b" for "Synuefe XR-H d11-102 1 b".</summary>
    public static string ShortBody(string? system, string body) =>
        system is { Length: > 0 } && body.StartsWith($"{system} ", StringComparison.OrdinalIgnoreCase) ? body[(system.Length + 1)..] : body;

    private static string NameOf(string symbol) => MaterialCatalogue.Find(symbol)?.Name ?? symbol;

    private static string NameOf(GuardianLog log) => string.Create(CultureInfo.InvariantCulture, $"{log.Category} {log.Number}");

    private static string Remain(int count) => count == 1 ? "remains" : "remain";

    private static string NumberText(int count) => count.ToString(CultureInfo.InvariantCulture);

    private Seen Read()
    {
        var state = _state();
        var id = state?.Identity.FrontierId;

        return new Seen(
            string.IsNullOrWhiteSpace(id) ? null : id,
            _store.Decoded(id),
            RamTah.Live(state?.Missions ?? MissionBoard.Empty),
            state?.GuardianRuin,
            state?.GuardianStructure,
            state?.Location.SystemAddress,
            state?.Location.StarSystem,
            state?.Location.StarPos);
    }

    /// <summary>Draws the section whose mission is live, or Ruins where both or neither are.</summary>
    private void Open()
    {
        _notSavedIn = null;
        _kinds.SelectedIndex = Read().Live.Only == GuardianSiteKind.Structure ? 1 : 0;
        Draw();
    }

    private void Draw()
    {
        var seen = _seen = Read();
        _here = seen.SystemAddress;

        var focused = FocusedLog();

        _body.Children.Clear();
        _kinds.IsVisible = _onlyRemaining.IsEnabled = seen.FrontierId is not null;

        if (seen.FrontierId is null)
        {
            _body.Children.Add(Grey(NoCommanderText, TypeScale.Body));
            return;
        }

        ShowStatuses(seen.Decoded);

        var logs = GuardianLogs.All.Where(log => log.Kind == Kind).ToList();

        _body.Children.Add(Counts(seen, logs));
        _body.Children.Add(LastSite(seen));
        _body.Children.Add(Nearest(seen));

        foreach (var category in GuardianLogs.Categories(Kind))
        {
            _body.Children.Add(Category(category, [.. logs.Where(log => log.Category == category)], seen.Decoded));
        }

        Refocus(focused);
    }

    private void ShowStatuses(IReadOnlySet<GuardianLogName> decoded)
    {
        if (_headset)
        {
            return;
        }

        ChoiceStatus?[] statuses =
        [
            .. new[] { GuardianSiteKind.Ruin, GuardianSiteKind.Structure }.Select(kind => new ChoiceStatus(
                $"{CountText(decoded.Count(log => log.Kind == kind), GuardianLogs.All.Count(log => log.Kind == kind))} decoded", ChoiceTone.Grey)),
        ];

        if (!_kinds.Statuses.SequenceEqual(statuses))
        {
            _kinds.Statuses = statuses;
        }
    }

    private Grid Counts(Seen seen, List<GuardianLog> logs)
    {
        var ruin = Kind == GuardianSiteKind.Ruin;
        var live = ruin ? seen.Live.Ruins : seen.Live.Logs;
        var decoded = logs.Count(log => seen.Decoded.Contains(GuardianLogName.Of(log)));

        var grid = StatTile.Grid(
            [
                StatTile.Tile(
                    ruin ? "Ram Tah's ruins mission" : "Ram Tah's logs mission",
                    Typeset.Chrome(live ? "LIVE" : "Not live", StatTile.ValueSize, live ? ThemeManager.CyanKey : ThemeManager.GreyKey, FontWeight.Medium)),
                StatTile.Tile(
                    "Decoded",
                    Typeset.Mono($"✓ {CountText(decoded, logs.Count)}", StatTile.ValueSize, ThemeManager.CyanKey, FontWeight.Medium)),
                StatTile.Build("Remaining", NumberText(logs.Count - decoded), StatInk.Number),
            ],
            maxColumns: 3);

        return new Grid
        {
            ColumnDefinitions = [new ColumnDefinition(GridLength.Star) { MaxWidth = CountsWidth }],
            Children = { grid },
        };
    }

    private StackPanel LastSite(Seen seen)
    {
        var ruin = Kind == GuardianSiteKind.Ruin;

        if ((ruin ? seen.Ruin : seen.Structure) is not { } approach)
        {
            return Section(
                Head(LastSiteTitle),
                Grey(
                    $"No Guardian {(ruin ? "ruin site" : "structure")} approached yet. The next one you reach shows here with the logs its obelisks give.",
                    TypeScale.Body));
        }

        var site = GuardianSiteReport.SiteOf(approach);
        var logs = GuardianLogs.InOrder(site?.Logs.Distinct() ?? []);
        var place = Place(approach, site, seen);

        if (logs.Count == 0)
        {
            return Section(Head(LastSiteTitle), place, Grey(UnknownSiteText, TypeScale.Description));
        }

        var left = logs.Count(log => !seen.Decoded.Contains(GuardianLogName.Of(log)));

        return Section(
            Head(LastSiteTitle, (LeftText(left, logs.Count), ThemeManager.GreyKey)),
            place,
            Grey(HintText, TypeScale.Description),
            NotSaved(LastSiteTitle),
            Tiles(LastSiteTitle, logs, seen.Decoded));
    }

    /// <summary>The site's system with its copy glyph, then its body and type.</summary>
    private WrapPanel Place(GuardianApproach approach, GuardianLogSite? site, Seen seen)
    {
        var current = seen.SystemAddress == approach.Address;
        var system = GuardianLogsNearby.BodyOf(approach.Address, approach.Body)?.System
            ?? GuardianSites.All.FirstOrDefault(known => known.Address == approach.Address)?.System
            ?? (current ? seen.StarSystem : null);
        var type = approach.Kind == GuardianSiteKind.Structure ? GuardianSites.LayoutOf(approach.Name) ?? site?.Type : site?.Type;
        var line = new WrapPanel { ItemSpacing = 12 };

        if (system is not null)
        {
            line.Children.Add(CopyGlyph.LinkBeside(
                Typeset.Chrome(system, TypeScale.Secondary, current ? ThemeManager.CyanKey : ThemeManager.AKey, FontWeight.Medium), system, _copy));
        }

        line.Children.Add(Typeset.Prose(
            $"Body {ShortBody(system, approach.Body)} · {type ?? "Guardian"} {(approach.Kind == GuardianSiteKind.Ruin ? "ruin" : "structure")}",
            TypeScale.Secondary,
            ThemeManager.WhiteKey,
            vertical: VerticalAlignment.Center));

        return line;
    }

    private StackPanel Nearest(Seen seen)
    {
        var head = seen.StarSystem is { Length: > 0 } here && seen.At is not null
            ? Head(NearestTitle, ("From", ThemeManager.GreyKey), (here, ThemeManager.CyanKey))
            : Head(NearestTitle);

        if (GuardianLogs.All.Where(log => log.Kind == Kind).All(log => seen.Decoded.Contains(GuardianLogName.Of(log))))
        {
            return Section(head, Grey($"Every {(Kind == GuardianSiteKind.Ruin ? "ruin" : "structure")} log is decoded.", TypeScale.Description));
        }

        if (seen.At is not { } position)
        {
            return Section(head, Grey(NoPositionText, TypeScale.Description));
        }

        _nearest.Refresh();

        var found = GuardianLogsNearby.Nearest(position, Kind, seen.Decoded, NearestListed);
        var rows = new StackPanel { Children = { Ruled(LedgerTables.Head(_nearest, default), ThemeManager.LineKey) } };

        if (ColumnFilter.Empty(_nearest, found) is { } empty)
        {
            rows.Children.Add(empty);
        }

        foreach (var site in _nearest.Shown(found))
        {
            var row = Ruled(_nearest.Row(site), ThemeManager.Line2Key);
            row.MinHeight = TypeScale.MinimumTarget;
            row.IsVisible = !ColumnFilter.HidesRows(_nearest);
            rows.Children.Add(row);
        }

        var section = Section(head, LedgerTables.Arranger(_nearest, found, _prompts), LedgerTables.Sideways(_nearest, rows));
        section.Spacing = 6;

        return section;
    }

    private static Border Ruled(Control content, string rule)
    {
        var row = new Border { Padding = new Thickness(LedgerTables.RowInset, 0), BorderThickness = new Thickness(0, 0, 0, 1), Child = content };
        ThemeInk.Bind(row, Border.BorderBrushProperty, rule);

        return row;
    }

    private IReadOnlyList<TableField<GuardianLogsFound>> Fields() =>
    [
        StarSystemPage.Headed(
            SortColumn<GuardianLogsFound>.Text("System", found => found.Body.System),
            new TableColumn("System", ColumnFit.Fill) { Min = _headset ? 130 : 220 },
            found => CopyGlyph.LinkBeside(
                Typeset.Chrome(
                    found.Body.System, TypeScale.ControlLarge, found.Body.Address == _here ? ThemeManager.CyanKey : ThemeManager.AKey, FontWeight.Medium),
                found.Body.System,
                _copy)),
        StarSystemPage.Headed(
            SortColumn<GuardianLogsFound>.Text("Body", BodyText),
            new TableColumn("Body"),
            found => Typeset.Mono(BodyText(found), TypeScale.ControlLarge, ThemeManager.WhiteKey)),
        StarSystemPage.Headed(
            SortColumn<GuardianLogsFound>.Text("Type", found => found.Site.Type),
            new TableColumn("Type"),
            found => Typeset.Prose(found.Site.Type, TypeScale.ControlLarge, ThemeManager.WhiteKey))
            with { Filters = [ValueLists.One<GuardianLogsFound>("Type", found => found.Site.Type, "No type")] },
        StarSystemPage.Headed(
            SortColumn<GuardianLogsFound>.Figure<int>("Logs you need", found => found.Logs.Count, SortDirection.Descending),
            new TableColumn("Logs", ColumnFit.Fill) { Min = 140 },
            NeededCell)
            with { Filters = [ValueLists.Many<GuardianLogsFound>("Category", found => found.Logs.Select(log => log.Category), "No category")] },
        StarSystemPage.Headed(
            SortColumn<GuardianLogsFound>.Figure<double>("Distance", found => found.LightYears, SortDirection.Ascending),
            new TableColumn("Distance"),
            found => Typeset.Mono(
                found.LightYears.ToString("N1", CultureInfo.InvariantCulture) + " LY",
                TypeScale.ControlLarge,
                ThemeManager.AKey,
                horizontal: HorizontalAlignment.Right),
            right: true),
    ];

    private static string BodyText(GuardianLogsFound found) => ShortBody(found.Body.System, found.Body.Body);

    /// <summary>The count, then every log still needed, wrapping and never cut.</summary>
    private static TextBlock NeededCell(GuardianLogsFound found)
    {
        var cell = Typeset.Prose(
            string.Empty, TypeScale.ControlLarge, ThemeManager.WhiteKey, wrap: true, margin: new Thickness(0, 6));
        cell.Inlines!.Add(CreditsKit.Colored(NumberText(found.Logs.Count), ThemeManager.AKey));
        cell.Inlines.Add(new Run(" · " + string.Join(", ", found.Logs.Select(NameOf))));

        return cell;
    }

    private StackPanel Category(string category, IReadOnlyList<GuardianLog> logs, IReadOnlySet<GuardianLogName> decoded)
    {
        var left = logs.Where(log => !decoded.Contains(GuardianLogName.Of(log))).ToList();
        var shown = _onlyRemaining.IsChecked == true ? left : logs;

        return Section(
            Head(
                category,
                ($"✓ {NumberText(logs.Count - left.Count)} decoded", ThemeManager.CyanKey),
                ($"{NumberText(left.Count)} {Remain(left.Count)}", ThemeManager.AKey)),
            NotSaved(category),
            shown.Count == 0 ? Grey($"Every {category} log is decoded.", TypeScale.Description) : Tiles(category, shown, decoded));
    }

    private Grid Tiles(string section, IReadOnlyList<GuardianLog> logs, IReadOnlySet<GuardianLogName> decoded)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*"), ColumnSpacing = Gaps.Tile, RowSpacing = Gaps.Tile };

        for (var i = 0; i < logs.Count; i++)
        {
            if (i % 3 == 0)
            {
                grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            }

            var tile = Tile(section, logs[i], decoded.Contains(GuardianLogName.Of(logs[i])));
            Grid.SetColumn(tile, i % 3);
            Grid.SetRow(tile, i / 3);
            grid.Children.Add(tile);
        }

        return grid;
    }

    private CheckBox Tile(string section, GuardianLog log, bool decoded)
    {
        var name = Typeset.Prose(string.Empty, TypeScale.Secondary, ThemeManager.WhiteKey, wrap: true);
        name.Inlines!.Add(new Run(log.Category + " "));
        name.Inlines.Add(CreditsKit.White(NumberText(log.Number)));

        var items = ItemsText(log);
        var tile = new CheckBox
        {
            Content = new StackPanel
            {
                Spacing = 1,
                Margin = new Thickness(0, 6),
                Children = { name, Typeset.Prose(items, TypeScale.Small, ThemeManager.GreyKey, wrap: true) },
            },
            IsChecked = decoded,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            Tag = (section, GuardianLogName.Of(log)),
        };

        tile.Classes.Add("sentence");
        AutomationProperties.SetName(tile, $"{NameOf(log)}, {items}");
        tile.IsCheckedChanged += (_, _) => Mark(section, GuardianLogName.Of(log), tile.IsChecked == true);

        return tile;
    }

    private void Mark(string section, GuardianLogName log, bool decoded)
    {
        if (_state()?.Identity.FrontierId is not { } id || string.IsNullOrWhiteSpace(id) || id != _seen?.FrontierId)
        {
            Tick();
            return;
        }

        _notSavedIn = _store.Mark(id, log, decoded) ? null : section;
        Draw();
    }

    private Notice? NotSaved(string section) =>
        _notSavedIn == section ? new Notice(inline: true) { Label = NotSavedLabel, Text = NotSavedText } : null;

    /// <summary>The log tile with the keyboard focus, and whether the focus shows.</summary>
    private (object Tile, bool Visible)? FocusedLog() =>
        _body.GetVisualDescendants().OfType<CheckBox>().FirstOrDefault(tile => tile.IsFocused) is { Tag: { } tag } focused
            ? (tag, focused.Classes.Contains(":focus-visible"))
            : null;

    private void Refocus((object Tile, bool Visible)? focused)
    {
        if (focused is not { } was)
        {
            return;
        }

        _body.UpdateLayout();

        _body.GetVisualDescendants()
            .OfType<CheckBox>()
            .FirstOrDefault(tile => was.Tile.Equals(tile.Tag))?
            .Focus(was.Visible ? NavigationMethod.Tab : NavigationMethod.Unspecified);
    }

    private static StackPanel Section(params Control?[] parts)
    {
        var section = new StackPanel { Spacing = SectionGap };
        section.Children.AddRange(parts.OfType<Control>());

        return section;
    }

    /// <summary>A section head with its asides after the title, over an A rule.</summary>
    private static Control Head(string title, params (string Text, string Key)[] asides)
    {
        var heading = TitleText.Build(title, TypeScale.Section, TitleRank.Group);
        var line = new WrapPanel { ItemSpacing = 12, Children = { heading } };

        foreach (var (text, key) in asides)
        {
            line.Children.Add(Typeset.Chrome(
                text.ToUpperInvariant(),
                TypeScale.Small,
                key,
                FontWeight.Medium,
                TypeScale.Small * Fonts.ChromeTracking,
                vertical: VerticalAlignment.Bottom));
        }

        return TitleText.GroupRow(line);
    }

    private static TextBlock Grey(string text, double size) => Typeset.Prose(text, size, ThemeManager.GreyKey, wrap: true);
}
