using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;
using D47.App.Controls;
using D47.App.Theming;
using D47.Core.Conversation;
using D47.Core.Interface;
using D47.Core.Knowledge;

namespace D47.App.Panel;

/// <summary>
/// Astrometrics › Expeditions › one expedition › Add a stop: a system taken from a typed name, a bookmark, a pin or
/// where the Commander is, placed at the end or before a stop, with a note.
/// </summary>
public sealed class ExpeditionStopPage : UserControl, IPageSummary
{
    public const string NameHint = "Look up a system as you type. A name D47 cannot find is still added, with no position.";

    public const string EndId = "end";

    /// <summary>Where the stop is taken from, in the order the Segment shows them.</summary>
    public static readonly IReadOnlyList<string> Sources = ["System name", "Bookmark", "Pin", "Where I am"];

    private readonly RoutingSurface _surface;
    private readonly ExpeditionBook _book;
    private readonly PanelNavigator _nav;
    private readonly ExpeditionMemory _memory;
    private readonly Expedition _expedition;
    private readonly StackPanel _body = new() { Spacing = 20 };
    private readonly Border _from = new();
    private readonly TextBox _system = Box("System, required", 480);
    private readonly TextBox _note = Box("Note", 480);
    private readonly InlinePicker _where = new() { Label = "Where it goes", Width = 480, HorizontalAlignment = HorizontalAlignment.Left };
    private readonly TextBlock _says = RoutingKit.Prose(string.Empty, TypeScale.Small);
    private readonly Button _add = ExpeditionPages.Tile("ADD", "Add the stop");
    private readonly SystemNameSuggestions<SystemNameMatch>? _suggestions;
    private int _source;
    private SystemNameMatch? _picked;
    private Bookmark? _bookmark;
    private Pin? _pin;
    private int? _before;
    private CancellationTokenSource? _adding;

    internal ExpeditionStopPage(
        RoutingSurface surface,
        ExpeditionBook book,
        PanelNavigator nav,
        Expedition expedition,
        ExpeditionMemory memory)
    {
        _surface = surface;
        _book = book;
        _nav = nav;
        _memory = memory;
        _expedition = expedition;

        _note.PlaceholderText = "Why you are stopping here";
        _note.MaxLength = BookmarkFormPage.MaxNoteLength;

        if (surface.PrefixNames is { } lookup)
        {
            _suggestions = new SystemNameSuggestions<SystemNameMatch>(
                _system,
                lookup,
                match => match.Name,
                () => true,
                match =>
                {
                    _suggestions!.SetText(match.Name);
                    _picked = match;
                    Refresh();
                },
                surface.SuggestionPause,
                FromYou);
        }

        _system.TextChanged += (_, _) =>
        {
            if (_picked is { } picked && !string.Equals(picked.Name, _system.Text, StringComparison.Ordinal))
            {
                _picked = null;
            }

            Refresh();
        };

        _where.Picked += (_, id) =>
        {
            _before = id == EndId ? null : int.Parse(id, CultureInfo.InvariantCulture);
            ShowWhere();
            Refresh();
        };

        _add.Click += (_, _) => _ = AddAsync();

        Build();
        ShowWhere();
        ShowFrom();
        Refresh();
    }

    string IPageSummary.Summary => $"A new stop for {_expedition.Name}.";

    public event EventHandler? SummaryChanged
    {
        add { }
        remove { }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _adding?.Cancel();
    }

    private static TextBox Box(string name, double width)
    {
        var box = new TextBox { Width = width, HorizontalAlignment = HorizontalAlignment.Left };
        AutomationProperties.SetName(box, name);

        return box;
    }

    private string? FromYou(SystemNameMatch match) =>
        _surface.Commander?.Invoke()?.Location.StarPos is { } here
            ? ExpeditionPages.LightYears(here.DistanceTo(match.Position)) + " from you"
            : null;

    private void Build()
    {
        _body.Children.Add(TitleText.Screen("Add a stop"));

        var source = new Segment { ItemsSource = Sources, SelectedIndex = 0, Width = 640, HorizontalAlignment = HorizontalAlignment.Left };
        AutomationProperties.SetName(source, "Take the stop from");
        source.SelectionChanged += (_, _) =>
        {
            if (source.SelectedIndex >= 0)
            {
                _source = source.SelectedIndex;
                ShowFrom();
                Refresh();
            }
        };

        _body.Children.Add(ExpeditionPages.Field("Take the stop from", FieldNeed.Optional, source));
        _body.Children.Add(_from);
        _body.Children.Add(ExpeditionPages.Field("Where it goes", FieldNeed.Optional, _where));
        _body.Children.Add(ExpeditionPages.Field("Note", FieldNeed.Optional, _note));

        var cancel = ExpeditionPages.Tile("CANCEL", "Cancel");
        cancel.Click += (_, _) => _nav.Back();

        _body.Children.Add(new StackPanel
        {
            Spacing = 8,
            Children = { _says, ExpeditionPages.Tiles(cancel, _add) },
        });

        Content = ExpeditionPages.Page(_body);
    }

    private void ShowWhere()
    {
        var count = _expedition.Stops.Count;
        var end = $"At the end, as stop {count + 1}";
        var entries = new List<InlinePickerEntry> { new InlinePickerOption(EndId, end, ThemeManager.WhiteKey) };

        for (var index = 0; index < count; index++)
        {
            entries.Add(new InlinePickerOption(
                index.ToString(CultureInfo.InvariantCulture),
                $"Before stop {index + 1}, {_expedition.Stops[index].System}",
                ThemeManager.WhiteKey));
        }

        var current = _before is { } before ? before.ToString(CultureInfo.InvariantCulture) : EndId;
        var shown = _before is { } at ? $"Before stop {at + 1}, {_expedition.Stops[at].System}" : end;

        _where.Show(entries, current, shown, ThemeManager.WhiteKey, null);
    }

    private void ShowFrom()
    {
        var fid = ExpeditionPages.FrontierId(_surface);

        ExpeditionPages.Loose(_system);

        if (_suggestions is not null)
        {
            ExpeditionPages.Loose(_suggestions.List);
        }

        _from.Child = _source switch
        {
            1 => Choices(
                "Bookmark",
                fid is not null && _surface.Bookmarks is { } bookmarks ? [.. bookmarks.MostVisitedFirst(fid, _surface.Travel?.Invoke()).Select(BookmarkRow)] : [],
                "You have no bookmarks."),
            2 => Choices(
                "Pin",
                fid is not null && _surface.Pins is { } pins ? [.. pins.For(fid).Select(PinRow)] : [],
                "You have no pins on the Galaxy map."),
            3 => Here(),
            _ => Named(),
        };
    }

    private Control Named()
    {
        var field = new StackPanel { Spacing = 3, Children = { FormField.Label("System", FieldNeed.Required), _system } };

        if (_suggestions is not null)
        {
            _suggestions.List.Width = 480;
            _suggestions.List.HorizontalAlignment = HorizontalAlignment.Left;
            field.Children.Add(_suggestions.List);
        }

        field.Children.Add(RoutingKit.Prose(NameHint, TypeScale.Small));

        return field;
    }

    private static Control Choices(string label, IReadOnlyList<Control> rows, string none)
    {
        var list = new StackPanel { Spacing = Gaps.Tile, Width = 480, HorizontalAlignment = HorizontalAlignment.Left };

        if (rows.Count == 0)
        {
            list.Children.Add(ExpeditionPages.Line(none, TypeScale.Body, ThemeManager.WhiteKey));
        }

        foreach (var row in rows)
        {
            list.Children.Add(row);
        }

        return ExpeditionPages.Field(label, FieldNeed.Required, list);
    }

    private Button Choice(string name, string? sub, DateTimeOffset made, bool selected, Action choose)
    {
        var aside = Typeset.Mono(ExpeditionPages.Date(made), TypeScale.Small, ThemeManager.GreyKey, vertical: VerticalAlignment.Center, margin: new Thickness(10, 0, 0, 0));
        DockPanel.SetDock(aside, Dock.Right);

        var main = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Children = { ListRow.Name(new TextBlock { Text = name, TextTrimming = Avalonia.Media.TextTrimming.CharacterEllipsis }) },
        };

        if (sub is not null)
        {
            main.Children.Add(ListRow.Sub(new TextBlock { Text = sub, TextTrimming = Avalonia.Media.TextTrimming.CharacterEllipsis }));
        }

        var row = new Button
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            MinHeight = TypeScale.MinimumTarget,
            Content = new DockPanel { LastChildFill = true, Children = { aside, main } },
        };
        AutomationProperties.SetName(row, name);
        ListRow.Dress(row, selected);
        row.Click += (_, _) =>
        {
            choose();
            ShowFrom();
            Refresh();
        };

        return row;
    }

    private Button BookmarkRow(Bookmark bookmark) =>
        Choice(
            bookmark.Name,
            string.IsNullOrEmpty(bookmark.Place) ? bookmark.System : $"{bookmark.Place} · {bookmark.System}",
            bookmark.MadeAt,
            ReferenceEquals(bookmark, _bookmark) || (_bookmark is { } chosen && chosen.Name == bookmark.Name),
            () => _bookmark = bookmark);

    private Button PinRow(Pin pin) =>
        Choice(
            pin.System,
            null,
            pin.MadeAt,
            _pin is { } chosen && chosen.System == pin.System,
            () => _pin = pin);

    private Control Here()
    {
        var where = _surface.Commander?.Invoke()?.Location.StarSystem;

        var tile = where is { Length: > 0 }
            ? StatTile.Build("Current system", where, StatInk.Here)
            : StatTile.Build("Current system", "Not known yet", StatInk.Value);

        tile.MaxWidth = 480;
        tile.HorizontalAlignment = HorizontalAlignment.Left;

        return tile;
    }

    /// <summary>The stop the chosen source gives, before any lookup; null when nothing is chosen.</summary>
    private ExpeditionStop? Chosen()
    {
        switch (_source)
        {
            case 1:
                return _bookmark is { } bookmark
                    ? new ExpeditionStop(bookmark.System) { SystemAddress = bookmark.SystemAddress, Position = bookmark.At }
                    : null;

            case 2:
                return _pin is { } pin
                    ? new ExpeditionStop(pin.System) { SystemAddress = pin.SystemAddress, Position = pin.At }
                    : null;

            case 3:
                var location = _surface.Commander?.Invoke()?.Location;

                return location?.StarSystem is { Length: > 0 } system
                    ? new ExpeditionStop(system) { SystemAddress = location.SystemAddress, Position = location.StarPos }
                    : null;

            default:
                if (_picked is { } picked)
                {
                    return new ExpeditionStop(picked.Name) { SystemAddress = picked.SystemAddress, Position = picked.Position };
                }

                return (_system.Text ?? string.Empty).Trim() is { Length: > 0 } typed ? new ExpeditionStop(typed) : null;
        }
    }

    private void Refresh()
    {
        var count = _expedition.Stops.Count;
        var number = (_before ?? count) + 1;

        if (Chosen() is { } stop)
        {
            _says.Text = $"Adds {stop.System} as stop {number} of {count + 1}.";
            _add.IsEnabled = _adding is null;
        }
        else
        {
            _says.Text = _source switch
            {
                1 => "Choose a bookmark to add.",
                2 => "Choose a pin to add.",
                3 => "D47 does not know where you are yet.",
                _ => "Type a system to add.",
            };
            _add.IsEnabled = false;
        }
    }

    private async Task AddAsync()
    {
        if (Chosen() is not { } stop || ExpeditionPages.FrontierId(_surface) is not { } fid || _adding is not null)
        {
            return;
        }

        _adding = new CancellationTokenSource();
        _add.IsEnabled = false;

        try
        {
            if (_source == 0 && _picked is null)
            {
                var resolved = await Task.Run(
                    () => ExpeditionList.ResolveAsync([new ListedStop(stop.System, null)], _surface.StarSystems, _adding.Token),
                    _adding.Token);

                if (resolved is null)
                {
                    return;
                }

                stop = resolved.Stops[0];
            }

            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                var note = (_note.Text ?? string.Empty).Trim();
                var index = _before;

                if (_book.AddStop(_expedition.Id, stop with { Note = note.Length == 0 ? null : note }, _surface.Now(), _surface.Commander?.Invoke()?.Location, index, fid) is null)
                {
                    return;
                }

                _memory.Say(_expedition.Id, $"Added {stop.System} as stop {(index ?? _expedition.Stops.Count) + 1}.");
                _nav.Back();
            });
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            _adding?.Dispose();
            _adding = null;
            Refresh();
        }
    }
}
