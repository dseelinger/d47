using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using D47.App.Controls;
using D47.App.Theming;
using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Interface;
using D47.Core.Knowledge;

namespace D47.App.Panel;

/// <summary>
/// Astrometrics › Expeditions › one expedition: progress, the actions, and its stops in order, each with a leg, a
/// state and presses to move, skip, note and remove it.
/// </summary>
public sealed class ExpeditionPage : UserControl, IPageSummary
{
    public const string PageSummary = "One expedition: its stops in order, and what is left to fly.";

    public const string StopsHint = "In the order you fly them. Each leg is the straight line from the stop before.";

    public const string MakeActiveFirst = "Make this expedition active to plot its next stop.";

    public const string NoStops = "No stops yet. Press Add a stop, or Import a list.";

    public const string NoNote = "No note.";

    public const string RemoveQuestion = "Remove this stop?";

    /// <summary>Names the pager readout, for a test to find it.</summary>
    public const string PageReadoutName = "ExpeditionStopsPage";

    private readonly RoutingSurface _surface;
    private readonly ExpeditionBook _book;
    private readonly PanelNavigator _nav;
    private readonly bool _headset;
    private readonly ExpeditionMemory _memory;
    private readonly string _id;
    private readonly Action<string>? _showOnMap;
    private readonly StackPanel _body = new() { Spacing = 20 };
    private readonly TextBox _note = new() { MinHeight = TypeScale.MinimumTarget, VerticalContentAlignment = VerticalAlignment.Center };
    private int? _removing;
    private int? _noting;
    private bool _restarting;
    private int _page;
    private bool _redrawPending;

    internal ExpeditionPage(
        RoutingSurface surface,
        ExpeditionBook book,
        PanelNavigator nav,
        bool headset,
        ExpeditionMemory memory,
        string id,
        Action<string>? showOnMap)
    {
        _surface = surface;
        _book = book;
        _nav = nav;
        _headset = headset;
        _memory = memory;
        _id = id;
        _showOnMap = showOnMap;

        _note.PlaceholderText = "Why you are stopping here";
        _note.KeyDown += (_, e) =>
        {
            if (e.Key == Avalonia.Input.Key.Enter)
            {
                e.Handled = true;
                SaveNote();
            }
        };

        Content = ExpeditionPages.Page(_body, double.PositiveInfinity);
        Draw();
    }

    string IPageSummary.Summary => PageSummary;

    public event EventHandler? SummaryChanged
    {
        add { }
        remove { }
    }

    /// <summary>The stops shown 25 at a time on the headset.</summary>
    public static int PageSize => FactionModel.PageSize;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _book.Changed += Changed;
        Draw();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _book.Changed -= Changed;
    }

    private void Changed()
    {
        if (_redrawPending)
        {
            return;
        }

        _redrawPending = true;
        Dispatcher.UIThread.Post(() =>
        {
            _redrawPending = false;
            Draw();
        });
    }

    /// <summary>The distance left, how many legs it covers and how many legs it should cover.</summary>
    internal static (double Distance, int Covered, int Legs) DistanceLeft(Expedition expedition)
    {
        var legs = expedition.LegDistances();
        var distance = 0.0;
        var covered = 0;
        var counted = 0;

        for (var index = 1; index < expedition.Stops.Count; index++)
        {
            if (!expedition.Stops[index].IsOpen)
            {
                continue;
            }

            counted++;

            if (legs[index - 1] is { } leg)
            {
                distance += leg;
                covered++;
            }
        }

        return (distance, covered, counted);
    }

    /// <summary>The question RESTART asks in its place.</summary>
    internal static string RestartQuestion(int arrivals, int skips)
    {
        var parts = new List<string>();

        if (arrivals > 0)
        {
            parts.Add(ExpeditionPages.Plural(arrivals, "arrival", "arrivals"));
        }

        if (skips > 0)
        {
            parts.Add(ExpeditionPages.Plural(skips, "skip", "skips"));
        }

        return parts.Count == 2
            ? $"Clear all {parts[0]} and {parts[1]}, and start again at stop 1?"
            : $"Clear all {parts.FirstOrDefault()} and start again at stop 1?";
    }

    /// <summary>The warning Notice's label and text, or null when every stop has a position.</summary>
    internal static (string Label, string Text)? NoPositionNotice(Expedition expedition, bool unanswered)
    {
        var count = expedition.Stops.Count(stop => stop.Position is null);

        if (count == 0)
        {
            return null;
        }

        var label = count == 1 ? "1 stop has no position" : $"{count} stops have no position";

        if (unanswered)
        {
            return (label, ExpeditionPages.LookupUnanswered);
        }

        var names = ExpeditionPages.Unplaced(expedition);
        var one = names.Count == 1;

        return (label,
            $"D47 found no system called {ExpeditionPages.FirstThree(names)}. "
            + (one
                ? "It is kept as written, and its legs have no distance until you arrive or add the stop again under the right name."
                : "They are kept as written, and their legs have no distance until you arrive or add the stop again under the right name."));
    }

    private string? Fid => ExpeditionPages.FrontierId(_surface);

    private Expedition? Current() => Fid is { } fid ? _book.Get(_id, fid) : null;

    private void Draw()
    {
        ExpeditionPages.Loose(_note);
        _body.Children.Clear();

        if (Current() is not { } expedition)
        {
            _body.Children.Add(ExpeditionPages.Line("That expedition is gone.", TypeScale.Body, ThemeManager.WhiteKey));

            return;
        }

        if (_removing is { } removing && removing >= expedition.Stops.Count)
        {
            _removing = null;
        }

        if (_noting is { } noting && noting >= expedition.Stops.Count)
        {
            _noting = null;
        }

        _body.Children.Add(TitleLine(expedition));
        _body.Children.Add(Slabs(expedition));
        _body.Children.Add(Actions(expedition));

        if (NoPositionNotice(expedition, _memory.Unanswered(_id)) is { } notice)
        {
            _body.Children.Add(new Notice(NoticeLevel.Warning, inline: true)
            {
                Label = notice.Label,
                Text = notice.Text,
                MaxWidth = 900,
                HorizontalAlignment = HorizontalAlignment.Left,
            });
        }
        else
        {
            _memory.SetUnanswered(_id, false);
        }

        _body.Children.Add(MaterialDetailPage.Section("Stops", StopsHint, Stops(expedition)));
    }

    private Control TitleLine(Expedition expedition)
    {
        var line = new WrapPanel { ItemSpacing = 14, LineSpacing = 4 };
        var title = TitleText.Screen(expedition.Name);
        title.VerticalAlignment = VerticalAlignment.Center;
        line.Children.Add(title);

        if (expedition.Active)
        {
            var active = ExpeditionPages.Mark("Active", ThemeManager.CyanKey);
            active.VerticalAlignment = VerticalAlignment.Center;
            line.Children.Add(active);
        }

        var started = ExpeditionPages.Mono("started " + ExpeditionPages.Date(expedition.StartedAt), ThemeManager.GreyKey);
        started.VerticalAlignment = VerticalAlignment.Center;
        line.Children.Add(started);

        return line;
    }

    private static Control Slabs(Expedition expedition)
    {
        var stops = expedition.Stops;
        var arrived = stops.Count(stop => stop.ArrivedAt is not null);
        var skipped = stops.Count(stop => stop.Skipped);
        var done = stops.Count > 0 && expedition.Next is null;

        var arrivedFigure = new StackPanel
        {
            Spacing = 2,
            Children =
            {
                Figure(done ? $"✓ {arrived} of {stops.Count}" : $"{arrived} of {stops.Count}", done ? ThemeManager.CyanKey : ThemeManager.AKey, mono: true),
            },
        };

        if (skipped > 0)
        {
            arrivedFigure.Children.Add(Under($"{skipped} skipped"));
        }

        var (distance, covered, legs) = DistanceLeft(expedition);
        var distanceLabel = covered < legs ? $"Distance left · {covered} of {legs} legs" : "Distance left";
        var distanceFigure = new StackPanel { Spacing = 2 };

        distanceFigure.Children.Add(legs == 0
            ? Figure("0 LY", ThemeManager.GreyKey, mono: true)
            : covered > 0
                ? Figure(ExpeditionPages.LightYears(distance), ThemeManager.AKey, mono: true)
                : Figure("—", ThemeManager.Grey2Key, mono: true));

        if (covered < legs)
        {
            var missing = legs - covered;
            distanceFigure.Children.Add(Under(missing == 1 ? "1 leg has no distance yet" : $"{missing} legs have no distance yet"));
        }

        var nextFigure = new StackPanel { Spacing = 2 };

        if (expedition.NextIndex is { } next)
        {
            nextFigure.Children.Add(Figure(stops[next].System, ThemeManager.AKey, mono: false));

            var leg = next > 0 ? expedition.LegDistances()[next - 1] : null;
            nextFigure.Children.Add(Under(leg is { } ly ? $"stop {next + 1} · {ExpeditionPages.LightYears(ly)}" : $"stop {next + 1}"));
        }
        else
        {
            nextFigure.Children.Add(Figure("None left", ThemeManager.GreyKey, mono: false));
        }

        var grid = StatTile.Grid(
            [
                StatTile.Tile("Stops arrived", arrivedFigure),
                StatTile.Tile(distanceLabel, distanceFigure),
                StatTile.Tile("Next stop", nextFigure),
            ],
            3);

        grid.MaxWidth = 900;
        grid.HorizontalAlignment = HorizontalAlignment.Left;

        return grid;
    }

    private static TextBlock Figure(string text, string key, bool mono)
    {
        var figure = mono
            ? Typeset.Mono(text, StatTile.ValueSize, key, FontWeight.Medium, wrap: true)
            : Typeset.Chrome(text, StatTile.ValueSize, key, FontWeight.Medium, wrap: true);

        return figure;
    }

    private static TextBlock Under(string text) => Typeset.Mono(text, TypeScale.Meta, ThemeManager.GreyKey, wrap: true);

    private Control Actions(Expedition expedition)
    {
        var fid = Fid!;
        var tiles = new List<Control>();

        if (!expedition.Active)
        {
            var activate = ExpeditionPages.Tile("MAKE ACTIVE", "Make this expedition active");
            activate.Click += (_, _) =>
            {
                _book.Activate(_id, _surface.Now(), _surface.Commander?.Invoke()?.Location, fid);
                Draw();
            };
            tiles.Add(activate);
        }

        var plot = ExpeditionPages.Tile("PLOT NEXT STOP", "Plot the next stop");
        plot.IsEnabled = expedition.Active && _surface.Registry is not null;
        plot.Click += (_, _) => _ = PlotAsync(plot);
        tiles.Add(plot);

        var map = ExpeditionPages.Tile("SHOW ON GALAXY MAP", "Show on the galaxy map");
        map.IsEnabled = _showOnMap is not null;
        map.Click += (_, _) => _showOnMap?.Invoke(_id);
        tiles.Add(map);

        var add = ExpeditionPages.Tile("ADD A STOP", "Add a stop");
        add.Click += (_, _) => _nav.Drill(ExpeditionPages.AddStopCrumb(expedition));
        tiles.Add(add);

        var import = ExpeditionPages.Tile("IMPORT A LIST", "Import a list");
        import.Click += (_, _) => _nav.Drill(ExpeditionPages.ImportIntoCrumb(expedition));
        tiles.Add(import);

        var copy = ExpeditionPages.Tile("COPY AS TEXT", "Copy as text");
        copy.IsEnabled = _surface.Clipboard is not null;
        copy.Click += (_, _) => _ = CopyAsync();
        tiles.Add(copy);

        var save = ExpeditionPages.Tile("SAVE TO A FILE", "Save to a file");
        save.IsEnabled = !_headset;
        save.Click += (_, _) => _ = SaveAsync();
        tiles.Add(save);

        var arrivals = expedition.Stops.Count(stop => stop.ArrivedAt is not null);
        var skips = expedition.Stops.Count(stop => stop.Skipped);

        if (_restarting && arrivals + skips > 0)
        {
            var question = ExpeditionPages.Line(RestartQuestion(arrivals, skips), TypeScale.Description, ThemeManager.WhiteKey);
            question.VerticalAlignment = VerticalAlignment.Center;
            question.Margin = new Thickness(12, 0, 10, 0);
            tiles.Add(question);

            var confirm = ExpeditionPages.Tile("RESTART", "Restart the expedition", destructive: true);
            confirm.Click += (_, _) =>
            {
                _restarting = false;
                _book.Restart(_id, _surface.Now(), _surface.Commander?.Invoke()?.Location, fid);
                Draw();
            };

            var keep = ExpeditionPages.Tile("KEEP", "Keep the arrivals");
            keep.Click += (_, _) =>
            {
                _restarting = false;
                Draw();
            };

            tiles.Add(confirm);
            tiles.Add(keep);
        }
        else
        {
            _restarting = false;

            var restart = ExpeditionPages.Tile("RESTART", "Restart");
            restart.IsEnabled = arrivals + skips > 0;
            restart.Click += (_, _) =>
            {
                _restarting = true;
                Draw();
            };
            tiles.Add(restart);
        }

        var block = new StackPanel { Spacing = 8, Children = { ExpeditionPages.Tiles([.. tiles]) } };

        var hints = new List<string>();

        if (!expedition.Active)
        {
            hints.Add(MakeActiveFirst);
        }

        if (_headset)
        {
            hints.Add(ExpeditionPages.SaveOnDesktop);
        }

        if (hints.Count > 0)
        {
            block.Children.Add(RoutingKit.Prose(string.Join(" ", hints), TypeScale.Small));
        }

        if (_memory.Reply(_id) is { Length: > 0 } reply)
        {
            block.Children.Add(ExpeditionPages.Line(reply, TypeScale.Body, ThemeManager.WhiteKey));
        }

        return block;
    }

    private Control Stops(Expedition expedition)
    {
        var rows = new StackPanel { Spacing = Gaps.Tile };

        if (expedition.Stops.Count == 0)
        {
            rows.Children.Add(ExpeditionPages.Line(NoStops, TypeScale.Body, ThemeManager.WhiteKey));

            return rows;
        }

        var legs = expedition.LegDistances();
        var here = _surface.Commander?.Invoke()?.Location;
        var first = 0;
        var count = expedition.Stops.Count;

        if (_headset && count > PageSize)
        {
            _page = FactionModel.ClampPage(_page, count);
            first = _page * PageSize;
            count = Math.Min(PageSize, count - first);
        }

        for (var index = first; index < first + count; index++)
        {
            rows.Children.Add(StopRow(expedition, index, index > 0 ? legs[index - 1] : null, here));
        }

        if (_headset && expedition.Stops.Count > PageSize)
        {
            rows.Children.Add(Pager(expedition.Stops.Count));
        }

        return rows;
    }

    private Control Pager(int total)
    {
        var readout = ExpeditionPages.Mono(FactionModel.PageReadout(_page, total), ThemeManager.GreyKey);
        readout.Name = PageReadoutName;
        readout.VerticalAlignment = VerticalAlignment.Center;

        var previous = ExpeditionPages.Tile("◄ PREVIOUS", "Previous stops");
        previous.IsEnabled = _page > 0;
        previous.Click += (_, _) =>
        {
            _page--;
            Draw();
        };

        var next = ExpeditionPages.Tile("NEXT ►", "Next stops");
        next.IsEnabled = FactionModel.ClampPage(_page + 1, total) > _page;
        next.Click += (_, _) =>
        {
            _page++;
            Draw();
        };

        var tiles = new StackPanel { Orientation = Orientation.Horizontal, Spacing = Gaps.Tile, Children = { previous, next } };
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), MinHeight = TypeScale.MinimumTarget, Margin = new Thickness(14, 0, 0, 0) };
        Grid.SetColumn(tiles, 1);
        grid.Children.Add(readout);
        grid.Children.Add(tiles);

        return grid;
    }

    private static bool IsHere(ExpeditionStop stop, D47.Core.Journal.JournalLocation? here) =>
        here is not null
        && ((stop.SystemAddress is { } address && here.SystemAddress == address)
            || string.Equals(stop.System, here.StarSystem, StringComparison.OrdinalIgnoreCase));

    private Control StopRow(Expedition expedition, int index, double? leg, D47.Core.Journal.JournalLocation? here)
    {
        var stop = expedition.Stops[index];
        var number = index + 1;
        var arrived = stop.ArrivedAt is not null;
        var standing = arrived && IsHere(stop, here);
        var ink = stop.Skipped ? ThemeManager.GreyKey : standing ? ThemeManager.CyanKey : ThemeManager.AKey;

        var first = new WrapPanel { ItemSpacing = 10, LineSpacing = 2 };
        var name = Typeset.Chrome(stop.System, TypeScale.Body, ink, FontWeight.Medium, wrap: true);
        first.Children.Add(RoutingPages.Copy(_surface) is { } copy ? CopyGlyph.LinkBeside(name, stop.System, copy) : name);

        if (arrived)
        {
            first.Children.Add(ExpeditionPages.Mark(standing ? "✓ Arrived · You are here" : "✓ Arrived", ThemeManager.CyanKey));
            first.Children.Add(ExpeditionPages.Mono(ExpeditionPages.Date(stop.ArrivedAt!.Value), ThemeManager.GreyKey));
        }
        else if (stop.Skipped)
        {
            first.Children.Add(ExpeditionPages.Mark("Skipped", ThemeManager.GreyKey));
        }
        else
        {
            if (index == expedition.NextIndex)
            {
                first.Children.Add(ExpeditionPages.Mark("Next", ThemeManager.AKey));
            }

            if (stop.Position is null)
            {
                first.Children.Add(ExpeditionPages.Mark(ExpeditionPages.NoPosition, ThemeManager.WarnKey));
            }
        }

        foreach (var child in first.Children)
        {
            child.VerticalAlignment = VerticalAlignment.Center;
        }

        Control second;

        if (_removing == index)
        {
            second = ExpeditionPages.Line(RemoveQuestion, TypeScale.Description, ThemeManager.WhiteKey);
        }
        else if (_noting == index)
        {
            AutomationProperties.SetName(_note, $"Note for stop {number}");
            second = ExpeditionPages.Loose(_note);
        }
        else
        {
            second = string.IsNullOrWhiteSpace(stop.Note)
                ? ExpeditionPages.Line(NoNote, TypeScale.Small, ThemeManager.GreyKey)
                : ExpeditionPages.Line(stop.Note, TypeScale.Small, stop.Skipped ? ThemeManager.GreyKey : ThemeManager.WhiteKey);
        }

        var words = new StackPanel { Spacing = 3, Margin = new Thickness(0, 4), VerticalAlignment = VerticalAlignment.Center, Children = { first, second } };

        var legText = leg is { } ly
            ? ExpeditionPages.Mono(ExpeditionPages.LightYears(ly), stop.Skipped ? ThemeManager.GreyKey : ThemeManager.AKey)
            : ExpeditionPages.Mono("—", ThemeManager.Grey2Key);
        legText.TextAlignment = TextAlignment.Right;
        legText.HorizontalAlignment = HorizontalAlignment.Right;
        legText.VerticalAlignment = VerticalAlignment.Center;

        var numberText = ExpeditionPages.Mono(number.ToString(System.Globalization.CultureInfo.InvariantCulture), ThemeManager.GreyKey);
        numberText.VerticalAlignment = VerticalAlignment.Center;

        var presses = new StackPanel { Orientation = Orientation.Horizontal, Spacing = Gaps.Tile, VerticalAlignment = VerticalAlignment.Center };

        foreach (var press in Presses(expedition, index, stop))
        {
            presses.Children.Add(press);
        }

        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("32,*,104,Auto"),
            ColumnSpacing = 12,
            MinHeight = 52,
        };

        Grid.SetColumn(words, 1);
        Grid.SetColumn(legText, 2);
        Grid.SetColumn(presses, 3);
        grid.Children.Add(numberText);
        grid.Children.Add(words);
        grid.Children.Add(legText);
        grid.Children.Add(presses);

        var row = new Border { Padding = new Thickness(14, 4, 4, 4), Child = grid };
        ThemeInk.Bind(row, Border.BackgroundProperty, ThemeManager.TileKey);

        return row;
    }

    private IEnumerable<Button> Presses(Expedition expedition, int index, ExpeditionStop stop)
    {
        var fid = Fid!;
        var number = index + 1;

        if (_removing == index)
        {
            var remove = ExpeditionPages.Tile("REMOVE", $"Remove stop {number}", destructive: true);
            remove.Click += (_, _) =>
            {
                _removing = null;
                _book.RemoveStop(_id, index, fid);
                Draw();
            };

            var keep = ExpeditionPages.Tile("KEEP", $"Keep stop {number}");
            keep.Click += (_, _) =>
            {
                _removing = null;
                Draw();
            };

            return [remove, keep];
        }

        if (_noting == index)
        {
            var save = ExpeditionPages.Tile("SAVE", $"Save the note for stop {number}");
            save.Click += (_, _) => SaveNote();

            var cancel = ExpeditionPages.Tile("CANCEL", "Cancel");
            cancel.Click += (_, _) =>
            {
                _noting = null;
                Draw();
            };

            return [save, cancel];
        }

        var up = ExpeditionPages.Glyph("▲", $"Move stop {number} up", _headset);
        up.IsEnabled = index > 0;
        up.Click += (_, _) =>
        {
            _book.MoveStop(_id, index, index - 1, fid);
            Draw();
        };

        var down = ExpeditionPages.Glyph("▼", $"Move stop {number} down", _headset);
        down.IsEnabled = index < expedition.Stops.Count - 1;
        down.Click += (_, _) =>
        {
            _book.MoveStop(_id, index, index + 1, fid);
            Draw();
        };

        var skip = ExpeditionPages.Tile(stop.Skipped ? "UN-SKIP" : "SKIP", stop.Skipped ? $"Un-skip stop {number}" : $"Skip stop {number}");
        skip.Width = 96;
        skip.HorizontalContentAlignment = HorizontalAlignment.Center;
        skip.IsEnabled = stop.ArrivedAt is null;
        skip.Click += (_, _) =>
        {
            _book.SetSkipped(_id, index, !stop.Skipped, fid);
            Draw();
        };

        var note = ExpeditionPages.Tile("NOTE", $"Edit the note for stop {number}");
        note.Click += (_, _) =>
        {
            _noting = index;
            _removing = null;
            _note.Text = stop.Note ?? string.Empty;
            Draw();
            _note.Focus();
        };

        var removeAsk = ExpeditionPages.Tile("REMOVE", $"Remove stop {number}", destructive: true);
        removeAsk.Click += (_, _) =>
        {
            _removing = index;
            _noting = null;
            Draw();
        };

        return [up, down, skip, note, removeAsk];
    }

    private void SaveNote()
    {
        if (_noting is not { } index || Fid is not { } fid)
        {
            return;
        }

        _noting = null;
        _book.SetNote(_id, index, _note.Text, fid);
        Draw();
    }

    private async Task PlotAsync(Button plot)
    {
        if (_surface.Registry is not { } registry)
        {
            return;
        }

        plot.IsEnabled = false;

        var result = await registry.InvokeAsync(
            ExpeditionCapability.PlotNextTool,
            new ToolArguments(new Dictionary<string, string>(StringComparer.Ordinal)),
            CancellationToken.None);

        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            _memory.Say(_id, result.Spoken);
            Draw();
        });
    }

    private async Task CopyAsync()
    {
        if (_surface.Clipboard is not { } clipboard || Current() is not { } expedition)
        {
            return;
        }

        var copied = await clipboard.SetTextAsync(ExpeditionList.Format(expedition));

        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            _memory.Say(_id, copied
                ? $"Copied {ExpeditionPages.Plural(expedition.Stops.Count, "stop", "stops")} as text."
                : "The clipboard could not be written.");
            Draw();
        });
    }

    private async Task SaveAsync()
    {
        if (_headset
            || Current() is not { } expedition
            || TopLevel.GetTopLevel(this)?.StorageProvider is not { CanSave: true } storage)
        {
            return;
        }

        var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Save the expedition",
            SuggestedFileName = expedition.Name + ".csv",
            DefaultExtension = "csv",
            FileTypeChoices = [new FilePickerFileType("Comma-separated text") { Patterns = ["*.csv", "*.txt"] }],
        });

        if (file is null)
        {
            return;
        }

        string said;

        try
        {
            await using var stream = await file.OpenWriteAsync();
            await using var writer = new StreamWriter(stream);
            await writer.WriteAsync(ExpeditionList.Format(expedition));
            said = $"Saved {ExpeditionPages.Plural(expedition.Stops.Count, "stop", "stops")} to {file.Name}.";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            said = $"{file.Name} could not be written.";
        }

        _memory.Say(_id, said);
        Draw();
    }
}
