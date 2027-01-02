using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using D47.App.Controls;
using D47.App.Theming;
using D47.Core.Capabilities;
using D47.Core.Conversation;
using D47.Core.Interface;
using D47.Core.Journal;
using D47.Core.Knowledge;

namespace D47.App.Panel;

/// <summary>Commander › Missions › Optimum route: the stored route's stops in flying order, each marked done as its work is done.</summary>
internal sealed class MissionRoutePage : UserControl, IPageSummary
{
    public const string PageKey = "missions.route";

    public const string NoRoute = "No route has been worked out for your missions.";

    public const string PageReadoutName = "MissionRouteStopsPage";

    private const double Cap = 900;

    /// <summary>The width of a row's copy glyph and Plot tile, kept free on a row without them so the legs line up.</summary>
    private const double PressesWidth = TypeScale.MinimumTarget + Gaps.Tile + PlotWidth;

    private const double PlotWidth = 68;

    /// <summary>The width of a work line's verb.</summary>
    private const double VerbWidth = 76;

    /// <summary>The space between a work line's columns.</summary>
    private const double ColumnGap = 12;

    private readonly Func<CommanderGameState?> _state;
    private readonly Func<DateTimeOffset> _now;
    private readonly MissionRouteRun? _run;
    private readonly CapabilityRegistry? _registry;
    private readonly Func<string, Task<bool>>? _copy;
    private readonly bool _headset;
    private readonly StackPanel _body = new() { Spacing = 18 };
    private readonly StatusLine _plotted = RoutingKit.Status();

    private MissionRoute? _seenRoute;
    private MissionBoard? _seenBoard;
    private JournalLocation? _seenLocation;
    private long _seenMinute;
    private long _seenRun;
    private int? _page;
    private bool _plotting;
    private bool _plotAnswered;

    public MissionRoutePage(
        Func<CommanderGameState?> state,
        Func<DateTimeOffset> now,
        MissionRouteRun? run,
        CapabilityRegistry? registry,
        Func<string, Task<bool>>? copy,
        bool headset)
    {
        _state = state;
        _now = now;
        _run = run;
        _registry = registry;
        _copy = copy;
        _headset = headset;

        Content = ExpeditionPages.Page(_body, double.PositiveInfinity);
        Draw();
    }

    public static NavCrumb Crumb { get; } = new(PageKey, "Optimum route") { Whole = true };

    public string Summary { get; private set; } = string.Empty;

    public event EventHandler? SummaryChanged;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Draw();
    }

    /// <summary>Redraws when the route, the board, the location or a lookup has changed, or the minute has; true when anything drawn moved.</summary>
    public bool Tick()
    {
        var answered = _plotAnswered;
        _plotAnswered = false;

        var state = _state();

        if (ReferenceEquals(_run?.Route, _seenRoute)
            && ReferenceEquals(state?.Missions, _seenBoard)
            && ReferenceEquals(state?.Location, _seenLocation)
            && (_run?.Version ?? 0) == _seenRun
            && PageKit.Minute(_now()) == _seenMinute)
        {
            return answered;
        }

        Draw();
        return true;
    }

    private void Draw()
    {
        var state = _state();
        var route = _run?.Route;
        var board = state?.Missions ?? MissionBoard.Empty;
        var here = state?.Location.StarSystem;
        var now = _now();

        if (!ReferenceEquals(route, _seenRoute))
        {
            _plotted.Clear();
        }

        if (route?.Plan.WorkedOutAt != _seenRoute?.Plan.WorkedOutAt)
        {
            _page = null;
        }

        _seenRoute = route;
        _seenBoard = state?.Missions;
        _seenLocation = state?.Location;
        _seenMinute = PageKit.Minute(now);
        _seenRun = _run?.Version ?? 0;

        Summarise(route is null ? "No route worked out." : MissionRouteModel.Summary(route));

        _body.Children.Clear();
        _body.Children.Add(Title(route, now));

        if (route is null)
        {
            _body.Children.Add(Typeset.Prose(NoRoute, TypeScale.Body, ThemeManager.WhiteKey, wrap: true));
        }
        else
        {
            _body.Children.Add(Slabs(route));
        }

        if (_run is not null)
        {
            _body.Children.Add(Tiles(_run, route, board, here));
        }

        if (route is not null)
        {
            foreach (var notice in MissionRouteModel.Notices(route, board))
            {
                _body.Children.Add(Capped(Drawn(notice)));
            }

            _body.Children.Add(Section("Stops", "In flying order", Stops(route, board, here, now)));

            if (MissionRouteModel.NotOnTheRoute(route, board) is { Count: > 0 } left)
            {
                _body.Children.Add(Section("Not on the route", ExpeditionPages.Plural(left.Count, "mission", "missions"), left.Select(LeftOut)));
            }
        }

        _body.Children.Add(Typeset.Prose(
            $"Say: “optimum route for missions”, or “{MissionStopOffer.FirstPhrase}”", TypeScale.Tip, ThemeManager.GreyKey, wrap: true));
    }

    private void Summarise(string summary)
    {
        if (summary != Summary)
        {
            Summary = summary;
            SummaryChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private static StackPanel Title(MissionRoute? route, DateTimeOffset now)
    {
        var title = new StackPanel { Spacing = 6, Children = { TitleText.Build("Optimum route", TypeScale.Title, TitleRank.Screen) } };

        if (route is not null)
        {
            title.Children.Add(Typeset.Prose(MissionRouteModel.Provenance(route, now), TypeScale.Small, ThemeManager.GreyKey, wrap: true));
        }

        return title;
    }

    private static Grid Slabs(MissionRoute route)
    {
        var stops = route.Plan.Stops;
        var done = MissionRouteModel.Done(route);
        var all = done == stops.Count;
        var next = new StackPanel { Spacing = 2 };

        if (route is { Next: { } stop, NextIndex: { } index })
        {
            next.Children.Add(Figure(stop.Station ?? stop.System, ThemeManager.WhiteKey));

            string?[] under = [$"stop {index + 1}", stop.Station is null ? null : stop.System, stop.Distance is { } leg ? ExpeditionPages.LightYears(leg) : null];
            next.Children.Add(Typeset.Mono(string.Join(" · ", under.OfType<string>()), TypeScale.Meta, ThemeManager.GreyKey, wrap: true));
        }
        else
        {
            next.Children.Add(Figure("None left", ThemeManager.GreyKey));
        }

        return Capped(StatTile.Grid(
            [
                StatTile.Tile("Stops done", MonoFigure($"{(all ? "✓ " : string.Empty)}{done} of {stops.Count}", all ? ThemeManager.CyanKey : ThemeManager.AKey)),
                StatTile.Tile("Distance left", MonoFigure(MissionRouteModel.DistanceLeft(route), ThemeManager.AKey)),
                StatTile.Tile("Next stop", next),
            ],
            3));

        static TextBlock Figure(string text, string key) => Typeset.Chrome(text, StatTile.ValueSize, key, FontWeight.Medium, wrap: true);

        static TextBlock MonoFigure(string text, string key) => Typeset.Mono(text, StatTile.ValueSize, key, FontWeight.Medium, wrap: true);
    }

    /// <summary>Plot next stop and Work it out again, then the lookup's wait or failure, over what the last plot answered.</summary>
    private StackPanel Tiles(MissionRouteRun run, MissionRoute? route, MissionBoard board, string? here)
    {
        var plot = MissionRouteRun.Tile("Plot next stop", () =>
        {
            if (run.Route?.Next is { } next)
            {
                _ = PlotAsync(next.System);
            }
        });
        plot.IsEnabled = _registry is not null && route?.Next is { } open && !RoutingKit.IsHere(open.System, here);

        var again = MissionRouteRun.Tile(route is null ? "Optimum route" : MissionRouteModel.Again, WorkOut);
        again.IsEnabled = !run.IsRunning && MissionRouteModel.NamesAPlace(board);

        var tiles = ExpeditionPages.Tiles(plot, again);
        var row = new WrapPanel { ItemSpacing = 14, LineSpacing = Gaps.Tile, Children = { tiles } };

        if (run.IsRunning)
        {
            tiles.Children.Add(MissionRouteRun.Tile("Cancel", run.Cancel));
            var mark = ExpeditionPages.Loose(run.Mark);
            mark.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(mark);
        }
        else if (run.Failure is { } why)
        {
            row.Children.Add(MissionRouteRun.FailureNotice(why, (string)again.Content!));
        }

        return new StackPanel { Spacing = 8, Children = { row, ExpeditionPages.Loose(_plotted) } };
    }

    /// <summary>Works the route out again; the page redraws when the lookup starts here and on the tick after it ends.</summary>
    private void WorkOut()
    {
        _ = _run?.WorkOutAsync();
        Draw();
    }

    private async Task PlotAsync(string system)
    {
        if (_registry is not { } registry || _plotting)
        {
            return;
        }

        _plotting = true;

        try
        {
            var result = await MissionsPage.Plot(registry, system);
            RoutingKit.Say(_plotted, result.Spoken, result.IsError);
            _plotAnswered = true;
        }
        finally
        {
            _plotting = false;
        }
    }

    private Notice Drawn(MissionRouteNotice notice)
    {
        var drawn = new Notice(notice.Level) { Label = notice.Label, Text = notice.Text };

        if (notice.Tile is { } word)
        {
            var tile = MissionRouteRun.Tile(word, WorkOut);
            tile.IsEnabled = _run is { IsRunning: false };
            drawn.Actions.Add(tile);
        }

        return drawn;
    }

    private static StackPanel Section(string head, string aside, IEnumerable<Control> rows)
    {
        var heading = TitleText.Build(head, TypeScale.Section, TitleRank.Group);
        heading.VerticalAlignment = VerticalAlignment.Bottom;
        var beside = TitleText.Context(aside);
        beside.VerticalAlignment = VerticalAlignment.Bottom;

        var top = TitleText.GroupRow(new WrapPanel { ItemSpacing = 12, Children = { heading, beside } });
        top.Margin = new Thickness(0, 0, 0, 6);

        var section = new StackPanel { Spacing = Gaps.Tile, Children = { top } };
        section.Children.AddRange(rows);

        return section;
    }

    private static Border LeftOut((string Title, string Reason) mission)
    {
        var slab = new Border
        {
            Padding = new Thickness(14, 10),
            Child = new StackPanel
            {
                Spacing = 3,
                Children =
                {
                    Typeset.Prose(mission.Title, TypeScale.Description, ThemeManager.WhiteKey, wrap: true),
                    Typeset.Prose(mission.Reason, TypeScale.Small, ThemeManager.GreyKey, wrap: true),
                },
            },
        };
        ThemeInk.Bind(slab, Border.BackgroundProperty, ThemeManager.SlabKey);

        return slab;
    }

    /// <summary>The stop rows; on the headset, the page of them showing and its pager when they fill more than one.</summary>
    private IEnumerable<Control> Stops(MissionRoute route, MissionBoard board, string? here, DateTimeOffset now)
    {
        var total = route.Plan.Stops.Count;

        if (!_headset || total <= FactionModel.PageSize)
        {
            return Enumerable.Range(0, total).Select(index => StopRow(route, index, board, here, now));
        }

        var page = FactionModel.ClampPage(_page ?? ((route.NextIndex ?? 0) / FactionModel.PageSize), total);
        _page = page;

        return Enumerable.Range(0, total)
            .Skip(page * FactionModel.PageSize)
            .Take(FactionModel.PageSize)
            .Select(index => (Control)StopRow(route, index, board, here, now))
            .Append(ExpeditionPages.Pager(page, total, PageReadoutName, turned =>
            {
                _page = turned;
                Draw();
            }));
    }

    private Border StopRow(MissionRoute route, int index, MissionBoard board, string? here, DateTimeOffset now)
    {
        var stop = route.Plan.Stops[index];
        var standing = RoutingKit.IsHere(stop.System, here);
        var done = stop.IsDone;

        var number = Typeset.Mono(
            (index + 1).ToString(CultureInfo.InvariantCulture), TypeScale.Small, ThemeManager.GreyKey, vertical: VerticalAlignment.Top);
        number.LineHeight = TypeScale.MinimumTarget;

        var lines = new StackPanel { Children = { FirstLine(route, index, standing) } };
        Grid.SetColumn(lines, 1);

        if (!done)
        {
            foreach (var work in stop.Work)
            {
                lines.Children.Add(WorkRow(route, index, work, board, now));
                lines.Children.AddRange(MissionRouteModel.MissingFrom(route, index, work, board).Select(Missing));
            }
        }

        var row = new Border
        {
            Padding = new Thickness(14, 4, 4, done ? 4 : 8),
            Child = new Grid { ColumnDefinitions = new ColumnDefinitions("28,*"), ColumnSpacing = 12, Children = { number, lines } },
        };
        ThemeInk.Bind(row, Border.BackgroundProperty, ThemeManager.SlabKey);

        return row;
    }

    /// <summary>The station, its system and the marks, then the leg, then the presses or where the Commander is.</summary>
    private Grid FirstLine(MissionRoute route, int index, bool here)
    {
        var stop = route.Plan.Stops[index];
        var done = stop.IsDone;
        var systemInk = RoutingKit.SystemKey(stop.System, here ? stop.System : null, behind: done);
        var words = new WrapPanel { ItemSpacing = 10, LineSpacing = 2, VerticalAlignment = VerticalAlignment.Center };

        if (stop.Station is { } station)
        {
            words.Children.Add(Typeset.Chrome(station, TypeScale.Body, done ? ThemeManager.GreyKey : ThemeManager.WhiteKey, FontWeight.Medium, wrap: true));
        }

        words.Children.Add(SystemLink.Of(
            Typeset.Chrome(stop.System, stop.Station is null ? TypeScale.Body : TypeScale.Description, systemInk, FontWeight.Medium), stop.System));

        if (!done && MissionRouteModel.VisitOf(route.Plan.Stops, index) is { } visit)
        {
            words.Children.Add(Mark($"Visit {visit.Visit} of {visit.Of}", ThemeManager.GreyKey));
        }

        if (done)
        {
            words.Children.Add(Mark("✓ Done", ThemeManager.CyanKey));
        }
        else if (index == route.NextIndex)
        {
            words.Children.Add(Mark("Next", ThemeManager.AKey));
        }

        foreach (var word in words.Children)
        {
            word.VerticalAlignment = VerticalAlignment.Center;
        }

        var leg = Typeset.Mono(
            stop.Distance is { } ly ? ExpeditionPages.LightYears(ly) : FactionModel.Dash,
            TypeScale.Small,
            done ? ThemeManager.GreyKey : ThemeManager.AKey,
            vertical: VerticalAlignment.Center);
        Grid.SetColumn(leg, 1);

        var end = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = Gaps.Tile,
            MinWidth = PressesWidth,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(end, 2);

        if (here && !done)
        {
            end.Children.Add(YouAreHere());
        }
        else if (!done)
        {
            if (_copy is { } copy)
            {
                end.Children.Add(CopyGlyph.For(stop.System, copy));
            }

            if (_registry is not null)
            {
                end.Children.Add(PlotTile(stop.System));
            }
        }

        return new Grid
        {
            MinHeight = TypeScale.MinimumTarget,
            ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"),
            ColumnSpacing = 12,
            Children = { words, leg, end },
        };
    }

    private static TextBlock YouAreHere()
    {
        var mark = Mark("You are here", ThemeManager.CyanKey);
        mark.Margin = new Thickness(0, 0, 12, 0);

        return mark;
    }

    private Button PlotTile(string system)
    {
        var plot = MissionRouteRun.Tile("Plot", () => _ = PlotAsync(system));
        plot.Width = PlotWidth;
        plot.Padding = default;
        plot.HorizontalContentAlignment = HorizontalAlignment.Center;
        AutomationProperties.SetName(plot, $"Plot {system}");

        return plot;
    }

    /// <summary>A sentence under a mission's last line, from the title's column to the row's right edge.</summary>
    private static TextBlock Missing(string sentence)
    {
        var said = Typeset.Prose(sentence, TypeScale.Small, ThemeManager.GreyKey, wrap: true);
        said.Margin = new Thickness(VerbWidth + ColumnGap, 0, 0, 3);

        return said;
    }

    /// <summary>
    /// One thing to do at a stop: the verb, the mission or the commodity, the tonnes, and the price or the time left.
    /// All grey once it is done.
    /// </summary>
    private static Grid WorkRow(MissionRoute route, int index, MissionWorkLine line, MissionBoard board, DateTimeOffset now)
    {
        var what = new WrapPanel
        {
            ItemSpacing = 8,
            Children = { Typeset.Prose((line.Kind == MissionWork.Buy ? line.Commodity : line.Title) ?? string.Empty, TypeScale.Description, Ink(ThemeManager.WhiteKey), wrap: true) },
        };
        Grid.SetColumn(what, 1);

        if (line.Done)
        {
            what.Children.Add(Mark("✓ Done", ThemeManager.CyanKey));
        }
        else if (MissionRouteModel.IsPartDone(line))
        {
            what.Children.Add(Mark("Part done", ThemeManager.CyanKey));
        }

        if (!line.Done && IsLate(route, index, line))
        {
            what.Children.Add(Mark("Expected late", ThemeManager.WarnKey));
        }

        var tonnes = Value(MissionRouteModel.TonnesOf(line), Ink(ThemeManager.AKey));
        Grid.SetColumn(tonnes, 2);

        var last = line.Kind == MissionWork.Buy
            ? Value($"{line.UnitPrice.ToString("N0", CultureInfo.InvariantCulture)} CR/t", Ink(ThemeManager.AKey))
            : TimeLeft(board.Missions.FirstOrDefault(mission => mission.Id == line.MissionId)?.Expiry, now);
        Grid.SetColumn(last, 3);

        return new Grid
        {
            Margin = new Thickness(0, 3),
            ColumnDefinitions =
            [
                new ColumnDefinition(new GridLength(VerbWidth)),
                new ColumnDefinition(GridLength.Star) { MaxWidth = 420 },
                new ColumnDefinition(new GridLength(96)),
                new ColumnDefinition(new GridLength(112)),
            ],
            ColumnSpacing = ColumnGap,
            Children = { Mark(MissionRouteModel.Verb(line.Kind), Ink(ThemeManager.AKey)), what, tonnes, last },
        };

        string Ink(string key) => line.Done ? ThemeManager.GreyKey : key;

        static TextBlock Value(string text, string key) =>
            Typeset.Mono(text, TypeScale.Small, key, vertical: VerticalAlignment.Center, horizontal: HorizontalAlignment.Right);

        TextBlock TimeLeft(DateTimeOffset? expiry, DateTimeOffset now) =>
            expiry is not { } at ? Value(string.Empty, ThemeManager.GreyKey)
            : at <= now ? Value("Expired", Ink(ThemeManager.RedKey))
            : Value($"{MissionCountdown.Format(at, now)} left", at - now < MissionBoard.SoonWindow ? Ink(ThemeManager.WarnKey) : ThemeManager.GreyKey);
    }

    /// <summary>Whether the line is the last one of a mission expected late.</summary>
    private static bool IsLate(MissionRoute route, int index, MissionWorkLine line) =>
        MissionRouteModel.Late(route).Any(late => late.Mission.Id == line.MissionId) && MissionRouteModel.IsLastLine(route, index, line);

    private static TextBlock Mark(string text, string key)
    {
        var mark = ExpeditionPages.Mark(text, key);
        mark.FontWeight = FontWeight.SemiBold;
        mark.VerticalAlignment = VerticalAlignment.Center;

        return mark;
    }

    /// <summary>The control at the content's width, up to <see cref="Cap"/>.</summary>
    private static Grid Capped(Control control) => new()
    {
        ColumnDefinitions = [new ColumnDefinition(GridLength.Star) { MaxWidth = Cap }],
        Children = { control },
    };
}
