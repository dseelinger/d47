using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using D47.App.Theming;

namespace D47.App.Controls;

/// <summary>One line of an <see cref="InlinePicker"/>'s list.</summary>
public abstract record InlinePickerEntry;

/// <summary>
/// A choice, its label drawn in <paramref name="InkKey"/> unless it is the current one, with an optional
/// <paramref name="Detail"/> in Grey chrome at the right.
/// </summary>
public sealed record InlinePickerOption(string Id, string Label, string InkKey, string? Detail = null) : InlinePickerEntry;

/// <summary>A small uppercase heading over the options that follow it.</summary>
public sealed record InlinePickerHeading(string Text) : InlinePickerEntry;

/// <summary>A line of grey text on Slab where a run of options is empty.</summary>
public sealed record InlinePickerNote(string Text) : InlinePickerEntry;

/// <summary>Blank space between two runs of options.</summary>
public sealed record InlinePickerSpace(double Height) : InlinePickerEntry;

/// <summary>
/// A dropdown whose list opens inside the page, under the button, and pushes what follows it down. No
/// popup or flyout, which the headset overlay does not draw. Picking an option raises
/// <see cref="Picked"/> and closes the list.
/// </summary>
public sealed class InlinePicker : ContentControl
{
    /// <summary>Marks the button that shows the value and opens the list, for a test to find it.</summary>
    public const string ButtonName = "InlinePickerButton";

    /// <summary>Marks the open list, for a test to find it.</summary>
    public const string ListName = "InlinePickerList";

    /// <summary>Marks one option in the list.</summary>
    public const string OptionClass = "inline-picker-option";

    /// <summary>How many columns the list has when <see cref="FourColumns"/> is set.</summary>
    public const int FourColumnCount = 4;

    /// <summary>Raised with the option's id when the Commander picks one.</summary>
    public event EventHandler<string>? Picked;

    private readonly Button _button;
    private readonly TextBlock _value = new()
    {
        Name = "InlinePickerValue",
        FontFamily = new FontFamily(Fonts.ChromeFamily),
        FontSize = TypeScale.Tip,
        FontWeight = FontWeight.Medium,
        VerticalAlignment = VerticalAlignment.Center,
        TextTrimming = TextTrimming.CharacterEllipsis,
    };

    private readonly Border _list;
    private readonly ScrollViewer _scroll;
    private readonly StackPanel _options = new() { Spacing = 2 };
    private readonly Avalonia.Controls.Primitives.UniformGrid _grid = new() { Columns = FourColumnCount };
    private readonly StackPanel _stack;
    private readonly TextBlock _caret;
    private bool _fourColumns;
    private string _valueInk = ThemeManager.WhiteKey;
    private IDisposable? _valuePaint;
    private readonly List<IDisposable> _openInks = [];
    private readonly List<IDisposable> _inks = [];
    private IDisposable? _openInk;

    public InlinePicker()
    {
        var caret = _caret = new TextBlock
        {
            Text = "▼",
            FontSize = TypeScale.Caption,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 0, 0),
        };
        ThemeInk.Bind(caret, TextBlock.ForegroundProperty, ThemeManager.AKey);

        var layout = new DockPanel();
        DockPanel.SetDock(caret, Dock.Right);
        layout.Children.Add(caret);
        layout.Children.Add(_value);

        _button = new Button
        {
            Name = ButtonName,
            Content = layout,
            Height = TypeScale.MinimumTarget,
            MinHeight = TypeScale.MinimumTarget,
            Padding = new Thickness(12, 0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Center,
        };
        _button.Classes.Add(ListRow.Class);
        _button.Click += (_, _) => IsOpen = !IsOpen;

        _list = new Border
        {
            Name = ListName,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(2),
            Margin = new Thickness(0, 2, 0, 0),
            IsVisible = false,
            Child = _scroll = new ScrollViewer
            {
                Content = _options,
                VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            },
        };
        ThemeInk.Bind(_list, Border.BackgroundProperty, ThemeManager.BarKey);
        ThemeInk.Bind(_list, Border.BorderBrushProperty, ThemeManager.AKey);

        Content = _stack = new StackPanel { Children = { _button, _list } };
    }

    /// <summary>
    /// Opens the list in four columns, 44px an option and not scrolling, with the button solid A while it is open. The
    /// control then draws only the button; the page places <see cref="List"/> under the line the button is on.
    /// </summary>
    public bool FourColumns
    {
        set
        {
            if (_fourColumns == value)
            {
                return;
            }

            _fourColumns = value;
            _stack.Children.Clear();
            Content = null;
            _list.Margin = value ? new Thickness(0, 6, 0, 0) : new Thickness(0, 2, 0, 0);
            _list.Child = value ? _grid : _scroll;

            if (value)
            {
                Content = _button;
            }
            else
            {
                _stack.Children.Add(_button);
                _stack.Children.Add(_list);
                Content = _stack;
            }
        }
    }

    /// <summary>The open list, for a page that places it apart from the button when <see cref="FourColumns"/> is set.</summary>
    public Border List => _list;

    /// <summary>Whether the list is showing.</summary>
    public bool IsOpen
    {
        get => _list.IsVisible;
        set
        {
            _list.IsVisible = value;
            _openInk?.Dispose();
            _openInk = null;
            _openInks.ForEach(ink => ink.Dispose());
            _openInks.Clear();

            if (value && _fourColumns)
            {
                _button.Classes.Add(ListRow.SelectedClass);
                _openInks.Add(ThemeInk.Bind(_caret, TextBlock.ForegroundProperty, ThemeManager.KnockKey));
            }
            else if (value)
            {
                _openInk = ThemeInk.Bind(_button, Button.BackgroundProperty, ThemeManager.Tile2Key);
            }
            else
            {
                _button.Classes.Remove(ListRow.SelectedClass);
                _button.ClearValue(Button.BackgroundProperty);
            }

            PaintValue();
        }
    }

    /// <summary>The tallest the open list grows before it scrolls.</summary>
    public double ListMaxHeight
    {
        get => _scroll.MaxHeight;
        set => _scroll.MaxHeight = value;
    }

    /// <summary>Draws the value and the options in the mono face, for numbers.</summary>
    public bool Mono { get; set; }

    /// <summary>Draws each option's detail in the mono face, as written.</summary>
    public bool DetailMono { get; set; }

    /// <summary>The name the button is announced by.</summary>
    public string Label
    {
        set => AutomationProperties.SetName(_button, value);
    }

    /// <summary>
    /// Draws the value the button shows, in <paramref name="valueInk"/>, with <paramref name="suffix"/>
    /// after it in Grey, and the list with <paramref name="current"/> marked.
    /// </summary>
    public void Show(IReadOnlyList<InlinePickerEntry> entries, string current, string value, string valueInk, string? suffix)
    {
        _inks.ForEach(ink => ink.Dispose());
        _inks.Clear();

        _value.FontFamily = new FontFamily(Mono ? Fonts.MonoFamily : Fonts.ChromeFamily);

        var shown = new Run(value);
        _valueInk = valueInk;

        if (!_fourColumns)
        {
            _inks.Add(ThemeInk.Bind(shown, TextElement.ForegroundProperty, valueInk));
        }

        _value.Inlines ??= [];
        _value.Inlines.Clear();
        _value.Inlines.Add(shown);

        if (suffix is not null)
        {
            var after = new Run(suffix);
            _inks.Add(ThemeInk.Bind(after, TextElement.ForegroundProperty, ThemeManager.GreyKey));
            _value.Inlines.Add(after);
        }

        PaintValue();
        _options.Children.Clear();
        _grid.Children.Clear();
        Avalonia.Controls.Panel target = _fourColumns ? _grid : _options;

        foreach (var entry in entries)
        {
            target.Children.Add(entry switch
            {
                InlinePickerOption option => Option(option, option.Id == current),
                InlinePickerHeading heading => Heading(heading.Text),
                InlinePickerNote note => Note(note.Text),
                InlinePickerSpace space => new Border { Height = space.Height },
                _ => throw new ArgumentOutOfRangeException(nameof(entries)),
            });
        }
    }

    /// <summary>A four-column button inks its value Knock while the list is open, and the value's own ink otherwise.</summary>
    private void PaintValue()
    {
        _valuePaint?.Dispose();
        _valuePaint = null;

        if (_fourColumns && IsOpen)
        {
            _value.ClearValue(TextBlock.ForegroundProperty);
        }
        else if (_fourColumns)
        {
            _valuePaint = ThemeInk.Bind(_value, TextBlock.ForegroundProperty, _valueInk);
        }
    }

    private Button Option(InlinePickerOption option, bool isCurrent)
    {
        var text = new TextBlock
        {
            Text = option.Label,
            FontFamily = new FontFamily(Mono ? Fonts.MonoFamily : Fonts.ChromeFamily),
            FontSize = TypeScale.Tip,
            FontWeight = FontWeight.Medium,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
        };

        // The current option takes the selected row's Knock ink from the button.
        if (!isCurrent)
        {
            _inks.Add(ThemeInk.Bind(text, TextBlock.ForegroundProperty, option.InkKey));
        }

        Control content = text;

        if (option.Detail is { Length: > 0 } detail)
        {
            var aside = new TextBlock
            {
                Text = DetailMono ? detail : detail.ToUpperInvariant(),
                FontFamily = new FontFamily(DetailMono ? Fonts.MonoFamily : Fonts.ChromeFamily),
                FontSize = DetailMono ? TypeScale.Tip : TypeScale.Caption,
                FontWeight = DetailMono ? FontWeight.Normal : FontWeight.SemiBold,
                LetterSpacing = DetailMono ? 0 : TypeScale.Caption * Fonts.ChromeTracking,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(12, 0, 0, 0),
            };

            if (!isCurrent)
            {
                _inks.Add(ThemeInk.Bind(aside, TextBlock.ForegroundProperty, ThemeManager.GreyKey));
            }

            var row = new DockPanel();
            DockPanel.SetDock(aside, Dock.Right);
            row.Children.Add(aside);
            row.Children.Add(text);
            content = row;
        }

        var button = new Button
        {
            Content = content,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            MinHeight = TypeScale.MinimumTarget,
            Padding = new Thickness(12, 0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Center,
        };
        button.Classes.Add(ListRow.Class);
        button.Classes.Add(OptionClass);

        if (_fourColumns)
        {
            button.Margin = new Thickness(1);
        }

        AutomationProperties.SetName(button, option.Label);

        if (isCurrent)
        {
            button.Classes.Add(ListRow.SelectedClass);
        }

        button.Click += (_, _) =>
        {
            IsOpen = false;
            Picked?.Invoke(this, option.Id);
        };

        return button;
    }

    private TextBlock Heading(string text)
    {
        var heading = new TextBlock
        {
            Text = text.ToUpperInvariant(),
            FontFamily = new FontFamily(Fonts.ChromeFamily),
            FontSize = TypeScale.Caption,
            FontWeight = FontWeight.SemiBold,
            LetterSpacing = TypeScale.Caption * Fonts.ChromeTracking,
            Margin = new Thickness(12, 10, 12, 4),
        };
        _inks.Add(ThemeInk.Bind(heading, TextBlock.ForegroundProperty, ThemeManager.GreyKey));

        return heading;
    }

    private Border Note(string text)
    {
        var words = new TextBlock
        {
            Text = text,
            FontSize = TypeScale.Tip,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _inks.Add(ThemeInk.Bind(words, TextBlock.ForegroundProperty, ThemeManager.GreyKey));

        var note = new Border { MinHeight = 36, Padding = new Thickness(12, 6), Child = words };
        _inks.Add(ThemeInk.Bind(note, Border.BackgroundProperty, ThemeManager.SlabKey));

        return note;
    }

}
