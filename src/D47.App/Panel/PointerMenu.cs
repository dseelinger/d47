using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using D47.App.Theming;

namespace D47.App.Panel;

/// <summary>One row of a <see cref="PointerMenu"/>; a row with a reason is greyed and says it underneath.</summary>
internal sealed record PointerMenuRow(string Label, Action Pressed, string? Reason = null, bool Destructive = false);

/// <summary>
/// The right-click menu a page in the window draws over itself at the pointer: a head line, 44 px rows, and a reason
/// line under each greyed row. The page adds it above its content and closes it.
/// </summary>
internal sealed class PointerMenu : Border
{
    public const double PlainWidth = 216;
    public const double ReasonWidth = 236;

    private readonly double _plainWidth;
    private readonly double _reasonWidth;
    private readonly bool _watchesWindow;
    private TopLevel? _window;

    /// <param name="watchesWindow">Whether a press anywhere else in the window, and Escape, close the menu without the page's help.</param>
    public PointerMenu(string name, double plainWidth = PlainWidth, double reasonWidth = ReasonWidth, bool watchesWindow = false)
    {
        _watchesWindow = watchesWindow;
        _plainWidth = plainWidth;
        _reasonWidth = reasonWidth;

        IsVisible = false;
        HorizontalAlignment = HorizontalAlignment.Left;
        VerticalAlignment = VerticalAlignment.Top;
        BorderThickness = new Thickness(1);
        Padding = new Thickness(2);
        AutomationProperties.SetName(this, name);
        ThemeInk.Bind(this, BackgroundProperty, ThemeManager.BarKey);
        ThemeInk.Bind(this, BorderBrushProperty, ThemeManager.AKey);
    }

    protected override Type StyleKeyOverride => typeof(Border);

    /// <summary>Raised when an open menu closes, before the pressed row acts.</summary>
    public event Action? Closed;

    /// <summary>
    /// Opens the menu with its corner at <paramref name="at"/>, or to the left of or above that point where it would
    /// pass the edge of <paramref name="within"/>, the size of the area the menu lies over.
    /// </summary>
    public void Open(Point at, Size within, Control head, IReadOnlyList<PointerMenuRow> rows)
    {
        var lines = new StackPanel { Spacing = 2, Children = { head } };

        foreach (var row in rows)
        {
            lines.Children.Add(Tile(row));

            if (row.Reason is { } reason)
            {
                var why = RoutingKit.Ink(reason, 13, ThemeManager.GreyKey, wrap: true);
                why.FontFamily = new FontFamily(Fonts.ProseFamily);
                why.MaxWidth = double.PositiveInfinity;
                why.LineHeight = 13 * 1.4;
                why.Margin = new Thickness(10, 4, 10, 8);
                lines.Children.Add(why);
            }
        }

        Child = lines;
        Width = rows.Any(row => row.Reason is not null) ? _reasonWidth : _plainWidth;
        IsVisible = true;
        Measure(new Size(Width, double.PositiveInfinity));

        // The margin of an earlier opening is part of the desired size.
        var width = DesiredSize.Width - Margin.Left - Margin.Right;
        var height = DesiredSize.Height - Margin.Top - Margin.Bottom;
        var left = at.X + width > within.Width ? at.X - width : at.X;
        var top = at.Y + height > within.Height ? at.Y - height : at.Y;

        Margin = new Thickness(Math.Max(0, left), Math.Max(0, top), 0, 0);
    }

    public void Close()
    {
        if (!IsVisible)
        {
            return;
        }

        IsVisible = false;
        Child = null;
        Closed?.Invoke();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);

        if (_watchesWindow)
        {
            _window = TopLevel.GetTopLevel(this);
            _window?.AddHandler(PointerPressedEvent, OnWindowPressed, RoutingStrategies.Tunnel, handledEventsToo: true);
            _window?.AddHandler(KeyDownEvent, OnWindowKeyDown, RoutingStrategies.Tunnel);
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);

        _window?.RemoveHandler(PointerPressedEvent, OnWindowPressed);
        _window?.RemoveHandler(KeyDownEvent, OnWindowKeyDown);
        _window = null;
    }

    private void OnWindowPressed(object? sender, PointerPressedEventArgs e) => CloseOutside(e);

    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && IsVisible)
        {
            e.Handled = true;
            Close();
        }
    }

    /// <summary>Closes the menu for a press anywhere but on it.</summary>
    public void CloseOutside(PointerPressedEventArgs e)
    {
        if (IsVisible && !(e.Source is Visual source && (ReferenceEquals(source, this) || this.IsVisualAncestorOf(source))))
        {
            Close();
        }
    }

    /// <summary>The 24 px line naming what the menu acts on.</summary>
    public static StackPanel Head(params Control[] words)
    {
        var head = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Height = 24, Margin = new Thickness(10, 0) };
        head.Children.AddRange(words);

        return head;
    }

    /// <summary>A name in the head line, trimmed past <paramref name="maxWidth"/>.</summary>
    public static TextBlock HeadName(string name, string key, double maxWidth)
    {
        var text = Chrome(TypeScale.Meta, key);
        text.Text = name.ToUpperInvariant();
        text.TextTrimming = TextTrimming.CharacterEllipsis;
        text.MaxWidth = maxWidth;

        return text;
    }

    /// <summary>A grey word in the head line.</summary>
    public static TextBlock HeadWord(string word)
    {
        var text = Chrome(TypeScale.MetaSmall, ThemeManager.GreyKey);
        text.Text = word.ToUpperInvariant();
        text.LetterSpacing = TypeScale.MetaSmall * Fonts.ChromeTracking;

        return text;
    }

    private static TextBlock Chrome(double size, string key)
    {
        var text = RoutingKit.Ink(string.Empty, size, key);
        text.FontFamily = new FontFamily(Fonts.ChromeFamily);
        text.FontWeight = FontWeight.Medium;
        text.VerticalAlignment = VerticalAlignment.Center;

        return text;
    }

    /// <summary>A 44 px row the menu's width, its label at the left and trimmed when long.</summary>
    private Button Tile(PointerMenuRow row)
    {
        var tile = new Button
        {
            Content = new TextBlock { Text = row.Label.ToUpperInvariant(), TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center },
            Height = TypeScale.MinimumTarget,
            Padding = new Thickness(12, 0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            VerticalContentAlignment = VerticalAlignment.Center,
            IsEnabled = row.Reason is null,
        };

        if (row.Destructive)
        {
            tile.Classes.Add("destructive");
        }

        AutomationProperties.SetName(tile, row.Label);
        ToolTip.SetTip(tile, row.Label);
        tile.Click += (_, _) =>
        {
            Close();
            row.Pressed();
        };

        return tile;
    }
}
