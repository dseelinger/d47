using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;
using D47.App.Controls;
using D47.App.Theming;
using D47.Core.Capabilities.Builtin;
using D47.Core.Interface;
using D47.Core.Knowledge;

namespace D47.App.Panel;

/// <summary>Astrometrics › Expeditions: the Commander's expeditions, with new, rename, delete, make active and open.</summary>
public sealed class ExpeditionsPage : UserControl, IPageSummary
{
    public const string PageSummary = "Your expeditions, and how far along each one is.";

    public const string Summary = "Systems you have put in the order you mean to fly them. D47 marks a stop when you arrive.";

    public const string StartHint = "Start with no stops and add them, or bring in a list of system names.";

    public const string NoneYet = "Press New expedition and add stops, or import a list of system names.";

    public const string NamePlaceholder = "Name this expedition";

    private readonly RoutingSurface _surface;
    private readonly ExpeditionBook _book;
    private readonly PanelNavigator _nav;
    private readonly StackPanel _body = new() { Spacing = 20 };
    private readonly TextBox _newName = NameBox("New expedition name");
    private readonly TextBox _rename = NameBox("Expedition name");
    private readonly Button _create = ExpeditionPages.Tile("CREATE", "Create the expedition");
    private readonly Button _save = ExpeditionPages.Tile("SAVE", "Save the name");
    private bool _naming;
    private string? _renaming;
    private string? _asking;
    private bool _redrawPending;

    internal ExpeditionsPage(RoutingSurface surface, ExpeditionBook book, PanelNavigator nav)
    {
        _surface = surface;
        _book = book;
        _nav = nav;

        _newName.PlaceholderText = NamePlaceholder;
        _newName.TextChanged += (_, _) => _create.IsEnabled = CanName(_newName.Text, null);
        _rename.TextChanged += (_, _) => _save.IsEnabled = CanName(_rename.Text, _renaming);
        _create.Click += (_, _) => Create();
        _save.Click += (_, _) => Rename();
        _newName.KeyDown += (_, e) => OnEnter(e, Create);
        _rename.KeyDown += (_, e) => OnEnter(e, Rename);

        Content = ExpeditionPages.Page(_body);
        Draw();
    }

    string IPageSummary.Summary => PageSummary;

    public event EventHandler? SummaryChanged
    {
        add { }
        remove { }
    }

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

    private static void OnEnter(Avalonia.Input.KeyEventArgs e, Action act)
    {
        if (e.Key == Avalonia.Input.Key.Enter)
        {
            e.Handled = true;
            act();
        }
    }

    private static TextBox NameBox(string name)
    {
        var box = new TextBox { Height = TypeScale.MinimumTarget, VerticalContentAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(box, name);

        return box;
    }

    private bool CanName(string? name, string? except) =>
        !string.IsNullOrWhiteSpace(name)
        && ExpeditionPages.FrontierId(_surface) is { } fid
        && !ExpeditionPages.Taken(_book, fid, name, except);

    private void Draw()
    {
        ExpeditionPages.Loose(_newName);
        ExpeditionPages.Loose(_rename);
        _body.Children.Clear();
        _body.Children.Add(TitleText.Screen("Expeditions"));
        _body.Children.Add(ExpeditionPages.Line(Summary, TypeScale.Body, ThemeManager.WhiteKey));

        if (ExpeditionPages.FrontierId(_surface) is not { } fid)
        {
            _body.Children.Add(RoutingKit.Section("Nobody is flying"));
            _body.Children.Add(ExpeditionPages.Line(ExpeditionCapability.NoCommander, TypeScale.Body, ThemeManager.WhiteKey));

            return;
        }

        var start = ExpeditionPages.Tile("NEW EXPEDITION", "New expedition");
        start.Click += (_, _) =>
        {
            _naming = true;
            _renaming = null;
            _asking = null;
            _newName.Text = string.Empty;
            Draw();
            _newName.Focus();
        };

        var import = ExpeditionPages.Tile("IMPORT A LIST", "Import a list");
        import.Click += (_, _) => _nav.Drill(ExpeditionPages.ImportCrumb);

        var hint = RoutingKit.Prose(StartHint, TypeScale.Small);
        hint.VerticalAlignment = VerticalAlignment.Center;
        hint.Margin = new Thickness(10, 0, 0, 0);

        _body.Children.Add(ExpeditionPages.Tiles(start, import, hint));

        var expeditions = _book.For(fid);
        var rows = new StackPanel { Spacing = Gaps.Tile };

        if (_naming)
        {
            _create.IsEnabled = CanName(_newName.Text, null);
            rows.Children.Add(FieldRow(_newName, _create, () => _naming = false));
        }

        foreach (var expedition in expeditions)
        {
            rows.Children.Add(expedition.Id == _renaming
                ? FieldRow(_rename, _save, () => _renaming = null)
                : Row(fid, expedition));
        }

        if (expeditions.Count == 0 && !_naming)
        {
            _body.Children.Add(new StackPanel
            {
                Spacing = 10,
                Children =
                {
                    RoutingKit.Section("No expeditions yet"),
                    ExpeditionPages.Line(NoneYet, TypeScale.Body, ThemeManager.WhiteKey),
                },
            });

            return;
        }

        _body.Children.Add(new StackPanel { Spacing = 10, Children = { RoutingKit.Section("Your expeditions"), rows } });
    }

    private Control FieldRow(TextBox box, Button take, Action close)
    {
        var cancel = ExpeditionPages.Tile("CANCEL", "Cancel");
        cancel.Click += (_, _) =>
        {
            close();
            Draw();
        };

        var tiles = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = Gaps.Tile,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(12, 0, 0, 0),
            Children = { take, cancel },
        };

        var row = new DockPanel { MinHeight = TypeScale.MinimumTarget };
        DockPanel.SetDock(tiles, Dock.Right);
        row.Children.Add(tiles);
        row.Children.Add(box);

        return ListRow.Dress(new Border { Child = row });
    }

    private Control Row(string fid, Expedition expedition)
    {
        var stops = expedition.Stops;
        var arrived = stops.Count(stop => stop.ArrivedAt is not null);
        var asking = expedition.Id == _asking;

        var first = new WrapPanel { ItemSpacing = 10, LineSpacing = 2 };
        first.Children.Add(Typeset.Chrome(expedition.Name, TypeScale.Body, ThemeManager.WhiteKey, Avalonia.Media.FontWeight.Medium));

        if (expedition.Active)
        {
            first.Children.Add(ExpeditionPages.Mark("Active", ThemeManager.CyanKey));
        }

        first.Children.Add(stops.Count == 0
            ? ExpeditionPages.Mono("no stops", ThemeManager.GreyKey)
            : expedition.Next is null
                ? ExpeditionPages.Mono($"✓ {arrived} of {stops.Count} stops", ThemeManager.CyanKey)
                : ExpeditionPages.Mono($"{arrived} of {stops.Count} stops", ThemeManager.AKey));

        first.Children.Add(ExpeditionPages.Mono("started " + ExpeditionPages.Date(expedition.StartedAt), ThemeManager.GreyKey));

        foreach (var child in first.Children)
        {
            child.VerticalAlignment = VerticalAlignment.Center;
        }

        Control second;

        if (asking)
        {
            second = ExpeditionPages.Line(DeleteQuestion(stops.Count), TypeScale.Description, ThemeManager.WhiteKey);
        }
        else if (expedition.Next is { } next)
        {
            second = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 4,
                Children =
                {
                    Middle(Typeset.Prose("Next stop", TypeScale.Small, ThemeManager.GreyKey)),
                    SystemName(next.System, TypeScale.Small),
                },
            };
        }
        else
        {
            second = ExpeditionPages.Line(
                stops.Count == 0 ? "No stops yet. Open it to add some." : "Every stop is arrived or skipped.",
                TypeScale.Small,
                ThemeManager.GreyKey);
        }

        var words = new StackPanel { Spacing = 4, VerticalAlignment = VerticalAlignment.Center, Children = { first, second } };

        var tiles = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = Gaps.Tile,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(12, 0, 0, 0),
        };

        if (asking)
        {
            var delete = ExpeditionPages.Tile("DELETE", $"Delete {expedition.Name}", destructive: true);
            delete.Click += (_, _) =>
            {
                _asking = null;
                _book.Delete(expedition.Id, fid);
                Draw();
            };

            var keep = ExpeditionPages.Tile("KEEP", $"Keep {expedition.Name}");
            keep.Click += (_, _) =>
            {
                _asking = null;
                Draw();
            };

            tiles.Children.Add(delete);
            tiles.Children.Add(keep);
        }
        else
        {
            if (!expedition.Active)
            {
                var activate = ExpeditionPages.Tile("MAKE ACTIVE", $"Make {expedition.Name} active");
                activate.Click += (_, _) =>
                {
                    _book.Activate(expedition.Id, _surface.Now(), _surface.Commander?.Invoke()?.Location, fid);
                    Draw();
                };
                tiles.Children.Add(activate);
            }

            var open = ExpeditionPages.Tile("OPEN", $"Open {expedition.Name}");
            open.Click += (_, _) => _nav.Drill(ExpeditionPages.ExpeditionCrumb(expedition));

            var rename = ExpeditionPages.Tile("RENAME", $"Rename {expedition.Name}");
            rename.Click += (_, _) =>
            {
                _renaming = expedition.Id;
                _naming = false;
                _asking = null;
                _rename.Text = expedition.Name;
                Draw();
                _rename.Focus();
            };

            var delete = ExpeditionPages.Tile("DELETE", $"Delete {expedition.Name}", destructive: true);
            delete.Click += (_, _) =>
            {
                _asking = expedition.Id;
                Draw();
            };

            tiles.Children.Add(open);
            tiles.Children.Add(rename);
            tiles.Children.Add(delete);
        }

        var row = new DockPanel { MinHeight = TypeScale.MinimumTarget };
        DockPanel.SetDock(tiles, Dock.Right);
        row.Children.Add(tiles);
        row.Children.Add(words);

        return ListRow.Dress(new Border { Child = row });
    }

    private static TextBlock Middle(TextBlock text)
    {
        text.VerticalAlignment = VerticalAlignment.Center;

        return text;
    }

    private Control SystemName(string system, double size)
    {
        var name = Typeset.Chrome(system, size, ThemeManager.AKey);

        return RoutingPages.Copy(_surface) is { } copy ? CopyGlyph.LinkBeside(name, system, copy) : name;
    }

    internal static string DeleteQuestion(int stops) =>
        stops == 0 ? "Delete this expedition?" : $"Delete this expedition and its {ExpeditionPages.Plural(stops, "stop", "stops")}?";

    private void Create()
    {
        if (ExpeditionPages.FrontierId(_surface) is not { } fid || !CanName(_newName.Text, null))
        {
            return;
        }

        _naming = false;
        _book.Create(_newName.Text!.Trim(), _surface.Now(), fid);
        Draw();
    }

    private void Rename()
    {
        if (ExpeditionPages.FrontierId(_surface) is not { } fid || _renaming is not { } id || !CanName(_rename.Text, id))
        {
            return;
        }

        _renaming = null;
        _book.Rename(id, _rename.Text!, fid);
        Draw();
    }
}
