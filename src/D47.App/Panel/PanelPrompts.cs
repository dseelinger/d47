using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D47.App.Controls;
using D47.App.Theming;
using D47.Core.Interface;

namespace D47.App.Panel;

/// <summary>
/// The two questions the panel can put to the Commander — pick one of these, and say or type this — and
/// the two places either can be drawn (Phase 25, "Choosing takes the panel" and "Say it, or type it").
/// </summary>
public sealed class PanelPrompts : IHearsText
{
    private readonly PanelNavigator _nav;
    private readonly Avalonia.Controls.Panel _layer;

    /// <summary>The keys, in rows, as they are drawn.</summary>
    public static readonly string[] Keys =
        ["1234567890", "qwertyuiop", "asdfghjkl", "zxcvbnm-_.", " "];

    /// <summary>True in every listening mode, and what is shown until a host says something better.</summary>
    internal const string WaitingFallback = "Say it, or type it instead.";

    /// <summary>
    /// What a prompt waiting on speech says about itself — set by the surface from <see
    /// cref="PanelViewModel.ListeningPrompt"/>, which the host fills from the listening settings
    /// (remediation.md 10, item 12).
    /// </summary>
    public PanelNavigator Nav => _nav;

    public Func<string?>? Waiting { get; set; }

    /// <summary>The memory a table picker stores its columns in, read when the picker opens.</summary>
    public Func<ColumnArrangementMemory?>? ColumnArrangements { get; set; }

    /// <summary>The memory a table picker keeps its dragged column widths in; null where columns are not resized.</summary>
    public Func<ColumnWidthMemory?>? ColumnWidths { get; set; }

    /// <summary>What each open prompt is, by the crumb key it was pushed as.</summary>
    private readonly Dictionary<string, Func<Control>> _pages = [];

    /// <summary>The prompt currently taking speech, if any.</summary>
    private Action<Heard>? _listening;

    /// <summary>Raised whenever the in-tree layer opens or closes, so the host can hide its own page
    /// bar while the layer covers it (#325).</summary>
    public event Action? LayerChanged;

    public PanelPrompts(PanelNavigator nav, Avalonia.Controls.Panel layer)
    {
        _nav = nav;
        _layer = layer;

        // A chooser on the layer holds this surface where it is while the others move; closing it lets it follow.
        var held = false;

        nav.Holds = () => _layer.Children.Count > 0;
        LayerChanged += () =>
        {
            var was = held;

            held = _layer.Children.Count > 0;

            // Posted, so the surface finishes whatever closed the chooser before it is moved.
            if (was && !held)
            {
                Dispatcher.UIThread.Post(_nav.Refresh);
            }
        };
    }

    /// <summary>Puts a question to the Commander and calls back with what they picked.</summary>
    public void Choose(ChoiceRequest request, Action<ChoiceOption> chosen)
    {
        Control Build() => Frame(
            request.Title,
            request.Context,
            Rows(
                request,
                option =>
                {
                    Dismiss(request.Key, request.Surface);
                    chosen(option);
                },
                ColumnArrangements?.Invoke(),
                ColumnWidths?.Invoke()),
            () => Dismiss(request.Key, request.Surface),
            request.Surface);

        Open(request.Key, request.Word, request.Surface == ChoiceSurface.Page, Build, request.Help);
    }

    /// <summary>Asks a keep-or-act question on the layer and calls <paramref name="acted"/> only for the act option.</summary>
    public static void Confirm(
        PanelPrompts prompts, string id, string shortLabel, string title, string body,
        ChoiceOption keep, ChoiceOption act, Action acted)
    {
        prompts.Choose(
            new ChoiceRequest(id, shortLabel, title, body, [keep, act], null, ChoiceSurface.Layer),
            option =>
            {
                if (option.Key == act.Key)
                {
                    acted();
                }
            });
    }

    /// <summary>Shows <paramref name="text"/> under <paramref name="title"/> on the layer, with a Close button.</summary>
    public void Tell(string title, string text) =>
        Open(
            "tell",
            title,
            page: false,
            () => Frame(
                title,
                null,
                new ScrollViewer
                {
                    Content = Typeset.Text(text, TypeScale.Body, ThemeManager.WhiteKey, wrap: true),
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                },
                CloseLayer,
                ChoiceSurface.Layer,
                "Close"));

    /// <summary>Asks the Commander for a value, by voice or by keyboard, and calls back once with it.</summary>
    public void Enter(EntryRequest request, Action<string> done)
    {
        Open(request.Key, request.Word, page: true, () => Answering(request, value =>
        {
            Dismiss(request.Key, ChoiceSurface.Page);
            done(value);
        }));
    }

    /// <summary>
    /// Opens a settings picker as a page, calling back once with what was chosen and not at all when the
    /// Commander leaves it.
    /// </summary>
    /// <param name="onListed">Called once the page is in a tree with its list built.</param>
    public void Pick(
        string key, string word, PickerRequest request, Action<PickerResult> chosen, Action? onListed = null)
    {
        // Built once: the panel asks for the page again on every navigation, and the page holds the filter,
        // the highlight and any audition in flight.
        PickerPage? page = null;

        Open(key, word, page: true, () => page ??= PickerPage.For(
            request,
            result =>
            {
                Dismiss(key, ChoiceSurface.Page);
                chosen(result);
            },
            () => Dismiss(key, ChoiceSurface.Page),
            onListed));
    }

    /// <summary>
    /// The page that takes the answer: a row of buttons for a small fixed set, a picker where the caller
    /// could name every value it would accept, and the box-and-keyboard everywhere else (#282).
    /// </summary>
    private Control Answering(EntryRequest request, Action<string> done) => request switch
    {
        { Buttons.Count: > 0 } => new ButtonPage(this, request, done),
        { Suggestions.Count: > 0 } => new PickPage(this, request, done),
        _ => new EntryPage(this, request, done),
    };

    /// <summary>Hands the panel what was heard, for whichever prompt is listening.</summary>
    public void Hear(Heard heard) => _listening?.Invoke(heard);

    /// <summary>Drops whatever prompt is open, committing nothing (remediation.md 13, item 5).</summary>
    public void Abandon()
    {
        Attend(null);

        _layer.Children.Clear();
        _layer.IsVisible = false;
        LayerChanged?.Invoke();

        // Every prompt level, not only the top one: a chooser can open a chooser, and a tab press means the
        // Commander is done with the whole stack of them.
        while (_nav.Trail.Count > 0 && _nav.Trail[^1].Modal)
        {
            _pages.Remove(_nav.Trail[^1].Key);
            _nav.Back();
        }
    }

    /// <summary>Whether any prompt is open on this surface.</summary>
    public bool IsOpen => _layer.Children.Count > 0 || (_nav.Trail.Count > 0 && _nav.Trail[^1].Modal);

    /// <summary>Whether a prompt is waiting on speech, so the host knows to route it here.</summary>
    public bool IsListening => _listening is not null;

    /// <summary>
    /// The control for a level that takes the panel, or null for a crumb that is not one of these.
    /// </summary>
    public Control? Build(NavCrumb crumb) =>
        _pages.TryGetValue(crumb.Key, out var build) ? build() : null;

    private void Open(string key, string word, bool page, Func<Control> build, string? help = null)
    {
        if (page)
        {
            _pages[key] = build;
            _nav.Take(new NavCrumb(key, word) { Help = help });
            return;
        }

        // The in-tree layer.
        _layer.Children.Clear();
        _layer.Children.Add(build());
        _layer.IsVisible = true;
        LayerChanged?.Invoke();
    }

    private void Dismiss(string key, ChoiceSurface surface)
    {
        Attend(null);

        if (surface == ChoiceSurface.Layer)
        {
            CloseLayer();
            return;
        }

        _pages.Remove(key);

        // Only if it is still the level showing.
        if (_nav.Trail.Count > 0 && _nav.Trail[^1].Key == key)
        {
            _nav.Back();
        }
    }

    private void CloseLayer()
    {
        _layer.Children.Clear();
        _layer.IsVisible = false;
        LayerChanged?.Invoke();
    }

    /// <summary>Points what is heard next at one prompt, or at none.</summary>
    private void Attend(Action<Heard>? heard) => _listening = heard;

    /// <summary>The card's width on the layer, where it sits over the dimmed page rather than filling
    /// the content region (#325).</summary>
    private const double LayerCardMaxWidth = 420;

    /// <summary>
    /// The shape both prompts share: a header saying what this is for, the body, and one way out.
    /// A page chooser already sits inside <c>ModalPane</c>, which is opaque and sized, so only the
    /// layer needs its card centred and capped (#325).
    /// </summary>
    private static Control Frame(
        string title, string? context, Control body, Action dismissed,
        ChoiceSurface surface = ChoiceSurface.Page, string leave = "Back")
    {
        var heading = new TextBlock
        {
            FontWeight = FontWeight.SemiBold,
            TextWrapping = TextWrapping.Wrap,
        };

        TitleText.Style(heading, TypeScale.Heading, TitleRank.Group, sentence: true);
        TitleText.Show(heading, title, sentence: true);

        var header = new StackPanel { Spacing = 3, Children = { TitleText.GroupRow(heading) } };

        if (!string.IsNullOrWhiteSpace(context))
        {
            var second = new TextBlock
            {
                Text = context,
                FontSize = TypeScale.Secondary,
                TextWrapping = TextWrapping.Wrap,
            };

            ThemeInk.Bind(second, TextBlock.ForegroundProperty, ThemeManager.GreyKey);

            header.Children.Add(second);
        }

        // The one way out, and it is the same affordance every level has: back.
        var back = new Button
        {
            Content = leave,
            Padding = new Thickness(16, 7),
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 12, 0, 0),
        };

        back.Click += (_, _) => dismissed();

        var frame = new DockPanel { LastChildFill = true, Margin = new Thickness(16) };

        DockPanel.SetDock(header, Dock.Top);
        DockPanel.SetDock(back, Dock.Bottom);

        header.Margin = new Thickness(0, 0, 0, 14);

        frame.Children.Add(header);
        frame.Children.Add(back);
        frame.Children.Add(body);

        var card = new Border { Child = frame };

        CardChrome.Card(card);

        if (surface == ChoiceSurface.Layer)
        {
            card.HorizontalAlignment = HorizontalAlignment.Center;
            card.MaxWidth = LayerCardMaxWidth;
        }

        return card;
    }

    /// <summary>
    /// The options, one pressable row each, with what is fitted now marked rather than selected.
    /// </summary>
    private static Control Rows(
        ChoiceRequest request,
        Action<ChoiceOption> chosen,
        ColumnArrangementMemory? arrangement = null,
        ColumnWidthMemory? widths = null)
    {
        var rows = new StackPanel { Spacing = 3 };
        var pinned = new StackPanel { Spacing = 3 };
        var query = string.Empty;

        var columns = request.Columns is { Count: > 0 } given ? given : null;
        var byKey = request.Options.GroupBy(option => option.Key).ToDictionary(group => group.Key, group => group.First());
        ArrangedTable<string>? table = null;
        var header = new Border { Margin = new Thickness(12, 0, 12, 2) };
        var arranger = new StackPanel();

        if (columns is not null)
        {
            table = new ArrangedTable<string>(
                request.TableId ?? request.Key,
                PickTable.Fields(columns, key => TableName(request, byKey[key]), firstRequired: true),
                arrangement,
                widths,
                spacing: 12,
                sortedByDefault: null,
                headName: "ChoiceHead");
        }

        void DrawHeader()
        {
            var grid = table!.Header();
            grid.MinHeight = TypeScale.MinimumTarget;
            header.Child = grid;

            arranger.Children.Clear();

            if (ColumnArranger.Line(table) is { } line)
            {
                arranger.Children.Add(line);
            }

            if (ColumnArranger.Bar(table) is { } bar)
            {
                arranger.Children.Add(bar);
            }
        }

        void Draw()
        {
            rows.Children.Clear();
            pinned.Children.Clear();

            var shown = request.Options
                .Where(option => Matches(option, query)
                    || (columns is not null && !option.Pinned && PickTable.Matches(option.Key, query.Trim(), columns)))
                .ToList();

            if (table is not null)
            {
                foreach (var option in shown.Where(option => option.Pinned))
                {
                    pinned.Children.Add(Option(request, option, chosen));
                }

                var tabled = table.Sort([.. shown.Where(option => !option.Pinned).Select(option => option.Key)]);

                if (shown.Count == 0)
                {
                    rows.Children.Add(Nothing(query));
                    return;
                }

                foreach (var key in tabled)
                {
                    // Dressed as a list row: its cells take their ink from the row's NameBrush and SecondaryBrush.
                    var row = ListRow.Dress(new Button
                    {
                        Content = table.Row(key),
                        HorizontalAlignment = HorizontalAlignment.Stretch,
                        HorizontalContentAlignment = HorizontalAlignment.Stretch,
                        MinHeight = TypeScale.MinimumTarget,
                        Padding = new Thickness(12, 6),
                    });

                    var option = byKey[key];
                    row.Click += (_, _) => chosen(option);
                    rows.Children.Add(row);
                }

                return;
            }

            if (shown.Count == 0)
            {
                rows.Children.Add(Nothing(query));
                return;
            }

            // A heading wherever the group changes, and only over options that survived the search — so
            // narrowing the list cannot leave a heading standing over nothing.
            var group = (string?)null;

            foreach (var option in shown)
            {
                if (option.Group is { Length: > 0 } heading && heading != group)
                {
                    group = heading;
                    rows.Children.Add(Heading(heading));
                }

                rows.Children.Add(Option(request, option, chosen));
            }
        }

        if (table is not null)
        {
            DrawHeader();
            table.Changed += () =>
            {
                DrawHeader();
                Draw();
            };
        }

        Draw();

        var list = new ScrollViewer
        {
            Content = rows,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        };

        Control content = list;

        if (table is not null)
        {
            // The header stands over the rows' columns: narrowed by the list's scroll bar.
            list.LayoutUpdated += (_, _) =>
            {
                if (list.Bounds.Width <= 0 || list.Viewport.Width <= 0)
                {
                    return;
                }

                var right = 12 + Math.Max(0, list.Bounds.Width - list.Viewport.Width);

                if (Math.Abs(header.Margin.Right - right) > 0.5)
                {
                    header.Margin = new Thickness(12, 0, right, 2);
                }
            };

            var top = new StackPanel { Children = { pinned, arranger, header } };
            var frame = new DockPanel { LastChildFill = true };

            DockPanel.SetDock(top, Dock.Top);
            frame.Children.Add(top);
            frame.Children.Add(list);
            content = frame;
        }

        if (!request.Searchable)
        {
            return content;
        }

        var box = new TextBox
        {
            PlaceholderText = "Search",
            FontSize = TypeScale.Body,
            Padding = new Thickness(10, 8),
        };

        // Focused once it is actually in a tree, so a Commander who opened a chooser to look something up can
        // simply type it — reported against the module chooser as "I should not have to click it"
        // (remediation 15 item 3).
        box.AttachedToVisualTree += (_, _) =>
            Dispatcher.UIThread.Post(() => box.Focus(), DispatcherPriority.Input);

        var board = new StackPanel { Spacing = 6, IsVisible = false, Margin = new Thickness(0, 8, 0, 0) };

        void Typed(string text)
        {
            query = text;

            if (box.Text != text)
            {
                box.Text = text;
                box.CaretIndex = text.Length;
            }

            Draw();
        }

        box.TextChanged += (_, _) =>
        {
            query = box.Text ?? string.Empty;
            Draw();
        };

        board.Children.Add(Board(
            character => Typed(query + character),
            () => Typed(query.Length > 0 ? query[..^1] : query),
            () => Typed(string.Empty)).Control);

        var (swap, _) = LabeledCheckBox.Build("Keyboard");
        swap.IsCheckedChanged += (_, _) => board.IsVisible = swap.IsChecked == true;

        var head = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };

        DockPanel.SetDock(swap, Dock.Right);
        swap.Margin = new Thickness(8, 0, 0, 0);

        head.Children.Add(swap);
        head.Children.Add(box);

        var body = new DockPanel { LastChildFill = true };

        DockPanel.SetDock(head, Dock.Top);
        DockPanel.SetDock(board, Dock.Bottom);

        body.Children.Add(head);
        body.Children.Add(board);
        body.Children.Add(content);

        return body;
    }

    private static TextBlock Nothing(string query)
    {
        var nothing = new TextBlock
        {
            Text = $"Nothing here matches “{query}”.",
            FontSize = TypeScale.Body,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(12, 6),
        };

        ThemeInk.Bind(nothing, TextBlock.ForegroundProperty, ThemeManager.GreyKey);

        return nothing;
    }

    /// <summary>A table row's first cell: the label, the detail under it where there is one, and the current word.</summary>
    private static Control TableName(ChoiceRequest request, ChoiceOption option)
    {
        var stack = new StackPanel
        {
            Spacing = 1,
            Children = { ListRow.Name(new TextBlock { Text = option.Label, TextWrapping = TextWrapping.Wrap }) },
        };

        if (!string.IsNullOrWhiteSpace(option.Detail))
        {
            var detail = new TextBlock
            {
                Text = option.Detail,
                FontSize = TypeScale.Secondary,
                TextWrapping = TextWrapping.Wrap,
            };

            detail.Classes.Add(ListRow.DetailClass);
            stack.Children.Add(detail);
        }

        if (option.Key == request.Current)
        {
            stack.Children.Add(ListRow.Sub(new TextBlock { Text = request.CurrentWord }));
        }

        return stack;
    }

    /// <summary>Whether a row survives the query.</summary>
    private static bool Matches(ChoiceOption option, string query) =>
        query.Trim().Length == 0
        || option.Label.Contains(query.Trim(), StringComparison.OrdinalIgnoreCase)
        || (option.Detail?.Contains(query.Trim(), StringComparison.OrdinalIgnoreCase) ?? false);

    /// <summary>One option, as the pressable row it is drawn as.</summary>
    private static Control Heading(string text)
    {
        var said = new TextBlock
        {
            Text = text,
            FontSize = TypeScale.Secondary,
            FontWeight = FontWeight.Bold,
            Margin = new Thickness(12, 10, 12, 4),
        };

        ThemeInk.Bind(said, TextBlock.ForegroundProperty, ThemeManager.GreyKey);

        return said;
    }

    private static Control Option(
        ChoiceRequest request, ChoiceOption option, Action<ChoiceOption> chosen)
    {
        var current = option.Key == request.Current;

        var label = new TextBlock
        {
            Text = option.Label,
            FontSize = TypeScale.Body,
            FontWeight = current ? FontWeight.SemiBold : FontWeight.Normal,
            TextWrapping = TextWrapping.Wrap,
        };

        var stack = new StackPanel { Spacing = 1, Children = { label } };

        if (!string.IsNullOrWhiteSpace(option.Detail))
        {
            var detail = new TextBlock
            {
                Text = option.Detail,
                FontSize = TypeScale.Secondary,
                TextWrapping = TextWrapping.Wrap,
            };

            ThemeInk.Bind(detail, TextBlock.ForegroundProperty, ThemeManager.GreyKey);

            stack.Children.Add(detail);
        }

        if (current)
        {
            // Said rather than only coloured.
            var word = new TextBlock
            {
                Text = request.CurrentWord,
                FontSize = TypeScale.Small,
            };

            ThemeInk.Bind(word, TextBlock.ForegroundProperty, ThemeManager.AKey);
            stack.Children.Add(word);
        }

        var row = new Button
        {
            Content = stack,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,

            MinHeight = TypeScale.MinimumTarget,
            Padding = new Thickness(12, 6),
        };

        row.Click += (_, _) => chosen(option);

        return row;
    }

    /// <summary>
    /// Every key of the drawn board, so a spelled word can press the one it named (#51).
    /// </summary>
    /// <param name="Control">The board itself.</param>
    private sealed record BoardKeys(
        Control Control,
        IReadOnlyDictionary<char, Button> Characters,
        Button Delete,
        Button Clear);

    /// <summary>
    /// The drawn keyboard, as a control rather than as a method on the page that first needed one.
    /// </summary>
    /// <summary>A key's width and height; its padding is zero so the glyph gets the whole key.</summary>
    private const double KeySize = 46;

    private static BoardKeys Board(Action<char> pressed, Action back, Action clear)
    {
        var board = new StackPanel { Spacing = Gaps.Tile };
        var characters = new Dictionary<char, Button>();

        foreach (var row in Keys)
        {
            var line = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = Gaps.Tile,
                HorizontalAlignment = HorizontalAlignment.Center,
            };

            foreach (var key in row)
            {
                var character = key;

                var button = new Button
                {
                    Content = character == ' ' ? "space" : character.ToString(),
                    Width = character == ' ' ? 220 : KeySize,
                    Height = KeySize,
                    MinHeight = KeySize,
                    Padding = new Thickness(0),
                    HorizontalContentAlignment = HorizontalAlignment.Center,
                    VerticalContentAlignment = VerticalAlignment.Center,
                };

                button.Click += (_, _) => pressed(character);

                characters[character] = button;
                line.Children.Add(button);
            }

            board.Children.Add(line);
        }

        var erase = new Button { Content = "delete", Height = KeySize, MinHeight = KeySize, Padding = new Thickness(16, 0) };
        var empty = new Button { Content = "clear", Height = KeySize, MinHeight = KeySize, Padding = new Thickness(16, 0) };

        erase.Click += (_, _) => back();
        empty.Click += (_, _) => clear();

        board.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = Gaps.Tile,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 4, 0, 0),
            Children = { erase, empty },
        });

        return new BoardKeys(board, characters, erase, empty);
    }

    /// <summary>
    /// One value being said or typed, with the correction loop around it (Phase 25, "Say it, or type
    /// it").
    /// </summary>
    private sealed class EntryPage : UserControl
    {
        private readonly PanelPrompts _host;
        private readonly EntryRequest _request;
        private readonly Action<string> _done;

        private readonly TextBox _shown;
        private readonly TextBlock _state;
        private readonly StackPanel _board = new() { Spacing = 6 };
        private readonly CheckBox _swap;
        private readonly Button _accept;

        /// <summary>The keys, so a spelled word can press the one it named (#51).</summary>
        private readonly BoardKeys _keys;

        /// <summary>The one way out, which the Back button raises and the cancel key says.</summary>
        private readonly Action _dismiss;

        /// <summary>
        /// The visible listening state, and it has to be visible or the Commander is talking at a blank
        /// page (Phase 25).
        /// </summary>
        private string Waiting => _host.Waiting?.Invoke() is { Length: > 0 } said
            ? said
            : WaitingFallback;

        private string _typed;
        private bool _keyboard;

        /// <summary>
        /// Whether the box is being filled from <see cref="_typed"/> rather than the other way round.
        /// </summary>
        private bool _writingBack;

        public EntryPage(PanelPrompts host, EntryRequest request, Action<string> done)
        {
            _host = host;
            _request = request;
            _done = done;
            _typed = request.Initial;

            // Writable, which it was not (remediation.md 10, item 11).
            _shown = new TextBox
            {
                Text = _typed,
                FontSize = TypeScale.Heading,
                Padding = new Thickness(12, 10),
                Margin = new Thickness(0, 0, 0, 10),
            };

            // The box is the value when the Commander types into it.
            _shown.TextChanged += (_, _) =>
            {
                if (!_writingBack)
                {
                    _typed = _shown.Text ?? string.Empty;
                }
            };

            _shown.KeyDown += (_, e) =>
            {
                if (e.Key == Avalonia.Input.Key.Enter)
                {
                    Commit(_typed);
                    e.Handled = true;
                }
            };

            _state = new TextBlock
            {
                FontSize = TypeScale.Secondary,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 12),
            };

            ThemeInk.Bind(_state, TextBlock.ForegroundProperty, ThemeManager.GreyKey);

            (_swap, _) = LabeledCheckBox.Build("Keyboard");
            _swap.IsCheckedChanged += (_, _) =>
            {
                var keyboard = _swap.IsChecked == true;

                if (keyboard != _keyboard)
                {
                    Show(keyboard);
                }
            };

            _keys = BuildBoard();

            _accept = new Button
            {
                Content = "Done",
                Padding = new Thickness(18, 7),
            };

            _accept.Click += (_, _) => Commit(_typed);

            var actions = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = Gaps.Tile,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 12, 0, 0),
                Children = { _swap, _accept },
            };

            var body = new DockPanel { LastChildFill = true };
            DockPanel.SetDock(_shown, Dock.Top);
            DockPanel.SetDock(_state, Dock.Top);
            DockPanel.SetDock(actions, Dock.Bottom);

            body.Children.Add(_shown);
            body.Children.Add(_state);
            body.Children.Add(actions);
            body.Children.Add(new ScrollViewer
            {
                Content = _board,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            });

            _dismiss = () => _host.Dismiss(request.Key, ChoiceSurface.Page);

            Content = Frame(request.Title, request.Context, body, _dismiss);

            Show(request.Surface == EntrySurface.Keyboard || request.Spelled);

            // Focused once it is in a tree, so a Commander at a desk can simply type or paste
            // (remediation.md 10, item 11). Posted, because focusing during the attach event runs before
            // the page under it has finished building and whatever settles focus last wins.
            AttachedToVisualTree += (_, _) =>
                Dispatcher.UIThread.Post(() => _shown.Focus(), DispatcherPriority.Input);
        }

        /// <summary>Swaps between listening and typing, and says which one is on.</summary>
        /// <param name="say">
        /// What to put above the board instead of the standing line, for the keyboard coming back on its
        /// own.
        /// </param>
        private void Show(bool keyboard, string? say = null)
        {
            _keyboard = keyboard;

            _board.IsVisible = keyboard;
            _swap.IsChecked = keyboard;

            // Listening either way (#51): with the keys drawn, what is heard is spelled onto them.
            _state.Text = say ?? (keyboard ? Spelling.Shape : Waiting);
            _host.Attend(OnHeard);
        }

        /// <summary>Puts the value into the box without the box putting it back.</summary>
        private void WriteBack()
        {
            _writingBack = true;

            try
            {
                _shown.Text = _typed;
                _shown.CaretIndex = _typed.Length;
            }
            finally
            {
                _writingBack = false;
            }
        }

        private void OnHeard(Heard heard)
        {
            // With the keys drawn, an utterance is spelling before it is anything else (#51).
            if (_keyboard)
            {
                Spell(heard);
                return;
            }

            // A partial is shown and never committed.
            if (!heard.Final)
            {
                _state.Text = string.IsNullOrWhiteSpace(heard.Text)
                    ? Waiting
                    : $"{Waiting} {heard.Text}";

                return;
            }

            if (TextEntryLoop.Judge(heard, _request.Validate, out var verdict) is { } fallback)
            {
                Show(keyboard: true, TextEntryLoop.Explain(fallback, verdict?.Complaint));
                return;
            }

            Commit(heard.Text.Trim());
        }

        /// <summary>
        /// What was heard while the keys are drawn: pressed onto them when every word is a key, and
        /// taken whole as the value when any word is not. Presses go through the same <see
        /// cref="Button.Click"/> a press on the drawn key raises (#51).
        /// </summary>
        private void Spell(Heard heard)
        {
            var read = Spelling.Hear(heard);

            switch (read.Outcome)
            {
                case SpelledOutcome.Waiting:
                    _state.Text = read.Text.Length > 0 ? read.Text : Spelling.Shape;
                    return;

                case SpelledOutcome.NotCaught:
                    _state.Text = read.Say;
                    return;

                case SpelledOutcome.Dictation:
                    _state.Text = read.Say;
                    _typed = read.Text;
                    WriteBack();
                    return;

                default:
                    _state.Text = read.Text;
                    break;
            }

            foreach (var key in read.Keys)
            {
                if (key.Press == SpelledPress.Cancel)
                {
                    _dismiss();
                    return;
                }

                var button = key.Press switch
                {
                    SpelledPress.Delete => _keys.Delete,
                    SpelledPress.Clear => _keys.Clear,
                    SpelledPress.Done => _accept,
                    _ => _keys.Characters.GetValueOrDefault(key.Character),
                };

                if (button is null)
                {
                    continue;
                }

                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent) { Source = button });

                // Done takes the value, and there is nothing left to press into.
                if (key.Press == SpelledPress.Done)
                {
                    return;
                }
            }
        }

        /// <summary>Takes the value, once, having asked whatever the caller wanted asking.</summary>
        private void Commit(string value)
        {
            if (_request.Validate?.Invoke(value) is { Accepted: false } refused)
            {
                Show(keyboard: true, TextEntryLoop.Explain(EntryFallback.DidNotResolve, refused.Complaint));
                return;
            }

            _host.Attend(null);
            _done(value);
        }

        /// <summary>The one board, drawn by the host rather than here (remediation.md 12, item 5).</summary>
        private BoardKeys BuildBoard()
        {
            var keys = Board(
                character =>
                {
                    _typed += character;
                    WriteBack();
                },
                () =>
                {
                    _typed = _typed.Length > 0 ? _typed[..^1] : _typed;
                    WriteBack();
                },
                () =>
                {
                    _typed = string.Empty;
                    WriteBack();
                });

            _board.Children.Add(keys.Control);

            return keys;
        }
    }

    /// <summary>
    /// One value picked from a list that stays open (#282): a press or an arrow key moves the highlight,
    /// and only the commit button, Enter or saying the value takes it (#274).
    /// </summary>
    private sealed class PickPage : UserControl
    {
        private readonly PanelPrompts _host;
        private readonly EntryRequest _request;
        private readonly Action<string> _done;

        private readonly IReadOnlyList<string> _suggestions;
        private readonly TextBox _filter;
        private readonly ListBox _list;
        private readonly TextBlock _empty;
        private readonly Button _commit;
        private readonly TextBlock _state;
        private readonly ArrangedTable<string>? _table;
        private readonly Border? _header;
        private readonly StackPanel _arranger = new();
        private string? _pressed;

        public PickPage(PanelPrompts host, EntryRequest request, Action<string> done)
        {
            _host = host;
            _request = request;
            _done = done;
            _suggestions = request.Suggestions!;

            _filter = new TextBox
            {
                PlaceholderText = "Type to narrow",
                FontSize = TypeScale.Body,
                Padding = new Thickness(10, 8),
                Margin = new Thickness(0, 0, 0, 8),
            };

            AutomationProperties.SetName(_filter, "Filter");

            if (request.Columns is { Count: > 0 } columns)
            {
                _table = new ArrangedTable<string>(
                    request.Key,
                    PickTable.Fields(columns, value => Row(value, request)),
                    host.ColumnArrangements?.Invoke(),
                    host.ColumnWidths?.Invoke(),
                    spacing: 12,
                    sortedByDefault: columns[0].Label,
                    headName: "PickHead");
                _header = new Border { Margin = new Thickness(12, 0, 12, 2) };
                _table.Changed += () =>
                {
                    DrawHeader();
                    DrawArranger();
                    Narrow(rebuild: true);
                };
                DrawHeader();
                DrawArranger();
            }

            _list = new ListBox
            {
                ItemsSource = Shown(),
                SelectionMode = SelectionMode.Single,
                FontSize = TypeScale.Body,
                MinWidth = 300,

                // Not virtualized: the VR surface lays out a window that is never shown, so a virtualizing
                // panel is never told its viewport and realizes no rows there.
                ItemsPanel = new Avalonia.Controls.Templates.FuncTemplate<Avalonia.Controls.Panel?>(() => new StackPanel()),

                ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<string>((value, _) =>
                    _table is null ? Row(value, request) : _table.Row(value!)),

                // Opens on what was already said or typed, and on nothing otherwise.
                SelectedItem = _suggestions.FirstOrDefault(value =>
                    string.Equals(value, request.Initial, StringComparison.OrdinalIgnoreCase)),
            };

            AutomationProperties.SetName(_list, request.Word);

            // The rows take the list's width, as the header does, so both lay out the same columns.
            if (_table is not null)
            {
                ScrollViewer.SetHorizontalScrollBarVisibility(_list, ScrollBarVisibility.Disabled);
                _list.LayoutUpdated += (_, _) => FitHeader();
            }

            _empty = Muted("Nothing matches that. Clear the filter, or say it.");
            _empty.IsVisible = false;
            _empty.Margin = new Thickness(12, 6);

            _commit = new Button
            {
                Content = request.CommitLabel ?? "Use this",
                VerticalContentAlignment = VerticalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(14, 0, 0, 0),
            };

            _commit.Click += (_, _) => CommitHighlighted();

            _state = Muted(string.Empty);

            _list.SelectionChanged += (_, _) => Sync();
            _list.AddHandler(
                InputElement.PointerPressedEvent,
                OnRowPressed,
                RoutingStrategies.Tunnel,
                handledEventsToo: true);
            _list.KeyDown += (_, e) =>
            {
                if (e.Key == Avalonia.Input.Key.Enter)
                {
                    CommitHighlighted();
                    e.Handled = true;
                }
            };

            _filter.TextChanged += (_, _) => Narrow();
            _filter.KeyDown += (_, e) =>
            {
                switch (e.Key)
                {
                    case Avalonia.Input.Key.Enter:
                        CommitHighlighted();
                        e.Handled = true;
                        break;

                    case Avalonia.Input.Key.Down when _list.ItemCount > 0:
                        _list.SelectedIndex = Math.Max(_list.SelectedIndex, 0);
                        _list.ContainerFromIndex(_list.SelectedIndex)?.Focus();
                        e.Handled = true;
                        break;
                }
            };

            var footer = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };

            DockPanel.SetDock(_commit, Dock.Right);

            footer.Children.Add(_commit);
            footer.Children.Add(new StackPanel
            {
                Spacing = 2,
                VerticalAlignment = VerticalAlignment.Center,
                Children = { Muted("Moving the highlight changes nothing."), _state },
            });

            var body = new DockPanel { LastChildFill = true };

            DockPanel.SetDock(_filter, Dock.Top);
            DockPanel.SetDock(footer, Dock.Bottom);

            body.Children.Add(_filter);

            if (_header is not null)
            {
                DockPanel.SetDock(_arranger, Dock.Top);
                body.Children.Add(_arranger);
                DockPanel.SetDock(_header, Dock.Top);
                body.Children.Add(_header);
            }

            body.Children.Add(footer);
            body.Children.Add(new Avalonia.Controls.Panel { Children = { _list, _empty } });

            Content = Frame(
                request.Title,
                request.Context,
                body,
                () => _host.Dismiss(request.Key, ChoiceSurface.Page));

            _host.Attend(OnHeard);
            Sync();

            // Focused once it is in a tree, and posted for the reason the searchable chooser's box already
            // is: focusing during the attach event runs before the page under it has finished building, and
            // whatever settles focus last wins.
            AttachedToVisualTree += (_, _) =>
                Dispatcher.UIThread.Post(() => _filter.Focus(), DispatcherPriority.Input);
        }

        private static TextBlock Muted(string text)
        {
            var block = new TextBlock
            {
                Text = text,
                FontSize = TypeScale.Secondary,
                TextWrapping = TextWrapping.Wrap,
            };

            ThemeInk.Bind(block, TextBlock.ForegroundProperty, ThemeManager.GreyKey);

            return block;
        }

        /// <summary>A suggestion, with its description under it where the request carries one, and the current
        /// word where it is the current value.</summary>
        private static Control Row(string? value, EntryRequest request)
        {
            var stack = new StackPanel
            {
                Spacing = 1,
                Children = { ListRow.Name(new TextBlock { Text = value, TextWrapping = TextWrapping.Wrap }) },
            };

            if (value is not null && request.Descriptions?.GetValueOrDefault(value) is { Length: > 0 } description)
            {
                var detail = new TextBlock
                {
                    Text = description,
                    FontSize = TypeScale.Secondary,
                    TextWrapping = TextWrapping.Wrap,
                };

                detail.Classes.Add(ListRow.DetailClass);
                stack.Children.Add(detail);
            }

            if (request.CurrentWord is { Length: > 0 } word
                && string.Equals(value, request.Initial, StringComparison.OrdinalIgnoreCase))
            {
                stack.Children.Add(ListRow.Sub(new TextBlock { Text = word }));
            }

            return stack;
        }

        /// <summary>The header row, redrawn so the sorted column's arrow follows the sort.</summary>
        private void DrawHeader()
        {
            var grid = _table!.Header();
            grid.MinHeight = TypeScale.MinimumTarget;
            _header!.Child = grid;
        }

        /// <summary>The COLUMNS tile and, while it is open, its bar.</summary>
        private void DrawArranger()
        {
            _arranger.Children.Clear();

            if (ColumnArranger.Line(_table!) is { } line)
            {
                _arranger.Children.Add(line);
            }

            if (ColumnArranger.Bar(_table!) is { } bar)
            {
                _arranger.Children.Add(bar);
            }
        }

        /// <summary>Narrows the header by the list's scroll bar, so its columns stand over the rows' columns.</summary>
        private void FitHeader()
        {
            if (_list.Scroll is not { } scroll || _list.Bounds.Width <= 0 || scroll.Viewport.Width <= 0)
            {
                return;
            }

            var right = 12 + Math.Max(0, _list.Bounds.Width - scroll.Viewport.Width);

            if (Math.Abs(_header!.Margin.Right - right) > 0.5)
            {
                _header.Margin = new Thickness(12, 0, right, 2);
            }
        }

        /// <summary>The suggestions holding the filter's text, in the header's sort.</summary>
        private IReadOnlyList<string> Shown()
        {
            var query = _filter.Text?.Trim() ?? string.Empty;
            var columns = _request.Columns ?? [];

            var shown = query.Length == 0
                ? _suggestions
                : _suggestions.Where(value => PickTable.Matches(value, query, columns)).ToList();

            return _table?.Sort(shown) ?? shown;
        }

        /// <summary>Shows only the suggestions holding the filter's text, keeping the highlight where it is still shown.</summary>
        private void Narrow(bool rebuild = false)
        {
            var kept = _list.SelectedItem as string;
            var shown = Shown();

            // Assigning the list it already has redraws nothing, and the rows must follow a new layout.
            if (rebuild)
            {
                _list.ItemsSource = null;
            }

            _list.ItemsSource = shown;

            // When one suggestion is left, Enter takes it.
            _list.SelectedItem = kept is not null && shown.Contains(kept)
                ? kept
                : shown.Count == 1 ? shown[0] : null;

            _empty.IsVisible = shown.Count == 0;
            Sync();
        }

        private void Sync() => _commit.IsEnabled = _list.SelectedItem is string;

        /// <summary>The second left press of a double-click on a row takes that row, as the commit button would.</summary>
        private void OnRowPressed(object? sender, PointerPressedEventArgs args)
        {
            if (!args.GetCurrentPoint(_list).Properties.IsLeftButtonPressed
                || (args.Source as Visual)?.FindAncestorOfType<ListBoxItem>(includeSelf: true) is not { Content: string value })
            {
                _pressed = null;
                return;
            }

            if (args.ClickCount == 1)
            {
                _pressed = value;
                return;
            }

            var first = _pressed;
            _pressed = null;

            if (args.ClickCount == 2
                && !args.KeyModifiers.HasFlag(KeyModifiers.Control)
                && string.Equals(first, value, StringComparison.Ordinal))
            {
                Commit(value);
            }
        }

        private void CommitHighlighted()
        {
            if (_list.SelectedItem is string picked)
            {
                Commit(picked);
            }
        }

        private void OnHeard(Heard heard)
        {
            // A partial is shown and never committed, which is the visible listening state doing its job —
            // the words appearing as they are said is how a Commander knows the microphone is on them.
            if (!heard.Final)
            {
                _state.Text = heard.Text;

                return;
            }

            if (TextEntryLoop.Judge(heard, _request.Validate, out var verdict) is { } fallback)
            {
                // Said, and then the list is the way out.
                _state.Text = TextEntryLoop.Explain(fallback, verdict?.Complaint);
                return;
            }

            Commit(heard.Text.Trim());
        }

        /// <summary>Takes the value, once.</summary>
        private void Commit(string value)
        {
            if (_request.Validate?.Invoke(value) is { Accepted: false } refused)
            {
                _state.Text = TextEntryLoop.Explain(EntryFallback.DidNotResolve, refused.Complaint);
                return;
            }

            _host.Attend(null);
            _done(value);
        }
    }

    /// <summary>The sort and filter of a picker drawn as a table, over its suggestions.</summary>
    internal static class PickTable
    {
        /// <summary>A table field per entry column, keyed on its label: the first drawn by <paramref name="first"/>, the rest one cell each.</summary>
        public static IReadOnlyList<TableField<string>> Fields(IReadOnlyList<EntryColumn> columns, Func<string, Control> first, bool firstRequired = false)
        {
            var sorts = SortColumns(columns);

            return
            [
                .. columns.Select((column, i) => new TableField<string>(
                    column.Label,
                    new TableColumn(column.Label, i == 0 ? ColumnFit.Fill : ColumnFit.Content) { Whole = i > 0 },
                    i == 0 ? first : value => Cell(column, value))
                {
                    Label = column.Label,
                    Sort = sorts[i],
                    Filters = [],
                    Alignment = column.Right ? HorizontalAlignment.Right : HorizontalAlignment.Left,
                    Required = firstRequired && i == 0,
                    ByDefault = column.ShownByDefault,
                }),
            ];
        }

        private static Control Cell(EntryColumn column, string value)
        {
            var text = column.Text(value);

            return column.Right
                ? ListRow.NameInk(new TextBlock
                {
                    Text = text,
                    FontFamily = new FontFamily(Fonts.MonoFamily),
                    FontSize = TypeScale.Body,
                    TextAlignment = TextAlignment.Right,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Center,
                })
                : ListRow.Aside(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
        }

        /// <summary>A sort column per entry column: by figure where it has one, smallest first unless the column sets Descending, otherwise A–Z.</summary>
        public static IReadOnlyList<SortColumn<string>> SortColumns(IReadOnlyList<EntryColumn> columns) =>
        [
            .. columns.Select(column => column.Figure is { } figure
                ? SortColumn<string>.Figure(column.Label, figure, column.Descending ? SortDirection.Descending : SortDirection.Ascending)
                : SortColumn<string>.Text(column.Label, column.Text)),
        ];

        /// <summary>Whether <paramref name="query"/> is in the suggestion or in any column's text for it.</summary>
        public static bool Matches(string value, string query, IReadOnlyList<EntryColumn> columns) =>
            value.Contains(query, StringComparison.OrdinalIgnoreCase)
            || columns.Any(column => column.Text(value).Contains(query, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// One value from a small fixed set, one button each, where a press or saying the value commits it.
    /// </summary>
    private sealed class ButtonPage : UserControl
    {
        private readonly PanelPrompts _host;
        private readonly EntryRequest _request;
        private readonly Action<string> _done;
        private readonly TextBlock _state;

        public ButtonPage(PanelPrompts host, EntryRequest request, Action<string> done)
        {
            _host = host;
            _request = request;
            _done = done;

            var row = new WrapPanel { Orientation = Orientation.Horizontal };

            foreach (var choice in request.Buttons!)
            {
                var button = new Button
                {
                    Content = choice.Label,
                    MinWidth = 64,
                    MinHeight = 56,
                    Margin = new Thickness(0, 0, 8, 8),
                    HorizontalContentAlignment = HorizontalAlignment.Center,
                    VerticalContentAlignment = VerticalAlignment.Center,
                };

                AutomationProperties.SetName(button, choice.Label);

                // The value already planned, outlined in Cyan.
                if (request.Initial.Length > 0
                    && string.Equals(choice.Value, request.Initial, StringComparison.OrdinalIgnoreCase))
                {
                    button.BorderThickness = new Thickness(2);
                    ThemeInk.Bind(button, BorderBrushProperty, ThemeManager.CyanKey);
                }

                button.Click += (_, _) => Commit(choice.Value);
                row.Children.Add(button);
            }

            _state = new TextBlock
            {
                Text = "Press one, or say it.",
                FontSize = TypeScale.Secondary,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 6, 0, 0),
            };

            ThemeInk.Bind(_state, TextBlock.ForegroundProperty, ThemeManager.GreyKey);

            var body = new StackPanel { Children = { row, _state } };

            Content = Frame(
                request.Title,
                request.Context,
                body,
                () => _host.Dismiss(request.Key, ChoiceSurface.Page));

            _host.Attend(OnHeard);
        }

        private void OnHeard(Heard heard)
        {
            if (!heard.Final)
            {
                _state.Text = heard.Text;
                return;
            }

            if (TextEntryLoop.Judge(heard, validate: null, out _) is { } fallback)
            {
                _state.Text = TextEntryLoop.Explain(fallback, complaint: null);
                return;
            }

            if (EntryButton.Named(heard.Text, _request.Word, _request.Buttons!) is { } named)
            {
                Commit(named.Value);
                return;
            }

            var reduced = EntryButton.Reduce(heard.Text, _request.Word);

            _state.Text = TextEntryLoop.Explain(
                EntryFallback.DidNotResolve,
                _request.Validate?.Invoke(reduced).Complaint
                ?? $"Say one of {string.Join(", ", _request.Buttons!.Select(button => button.Label))}.");
        }

        /// <summary>Takes the value, once.</summary>
        private void Commit(string value)
        {
            _host.Attend(null);
            _done(value);
        }
    }
}
