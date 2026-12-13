using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Threading;
using D47.App.Panel;
using D47.App.Theming;
using D47.App.Timing;

namespace D47.App.Controls;

/// <summary>
/// The one button that copies to the clipboard: a <c>D47.GlyphButton</c> whose face is two
/// overlapping squares, through the seam every draw site shares (#157).
/// </summary>
public static class CopyGlyph
{
    public const string Name = "Copy";
    public const string Copied = "Copied";
    public const string Failed = "Copy failed";

    /// <summary>The hover label in the window beside a system name; the headset's panel has none.</summary>
    public const string SystemTip = "Copy system name";

    /// <summary>Each square's side, and the stroke drawn inside it.</summary>
    public const double Square = 10;
    public const double Stroke = 2;

    /// <summary>The glyph's side. The back square sits at its top left and the front square at its bottom right.</summary>
    public const double Size = 14;

    private static readonly TimeSpan Shown = TimeSpan.FromSeconds(2);

    /// <summary>What a copy glyph built by <see cref="For"/> puts on the clipboard.</summary>
    public static readonly AttachedProperty<string?> CopiesProperty =
        AvaloniaProperty.RegisterAttached<Button, string?>("Copies", typeof(CopyGlyph));

    public static string? GetCopies(Button button) => button.GetValue(CopiesProperty);

    private static readonly AttachedProperty<IDisposable?> RestoreProperty =
        AvaloniaProperty.RegisterAttached<Button, IDisposable?>("Restore", typeof(CopyGlyph));

    private static readonly AttachedProperty<string?> RestingTipProperty =
        AvaloniaProperty.RegisterAttached<Button, string?>("RestingTip", typeof(CopyGlyph));

    /// <summary>Puts a copy glyph for <paramref name="system"/> beside the tile's figures; the tile is unchanged without a system or a clipboard.</summary>
    public static Border WithCopy(Border tile, string? system, Func<string, Task<bool>>? copy, bool link = false)
    {
        if (system is not { Length: > 0 } target || copy is null || tile.Child is not { } figures)
        {
            return tile;
        }

        tile.Child = null;

        if (link && figures is StackPanel { Children: [.., TextBlock value] } stack)
        {
            var at = stack.Children.IndexOf(value);
            stack.Children.RemoveAt(at);
            stack.Children.Insert(at, SystemLink.Of(value, target));
        }

        var glyph = For(target, copy);
        glyph.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(glyph, 1);

        tile.Child = new Grid
        {
            ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto)],
            ColumnSpacing = 6,
            Children = { figures, glyph },
        };

        return tile;
    }

    /// <summary>The name with a copy glyph for <paramref name="system"/> to its right; the name alone without a system or a clipboard.</summary>
    public static Control Beside(Control name, string? system, Func<string, Task<bool>>? copy, Action? showOnMap = null, string tip = SystemTip) =>
        Place(name, system, copy, linked: false, showOnMap, tip);

    /// <summary>As <see cref="Beside"/>, with the name a <see cref="SystemLink"/> that opens Search › System.</summary>
    public static Control LinkBeside(TextBlock name, string? system, Func<string, Task<bool>>? copy, Action? showOnMap = null) =>
        Place(name, system, copy, linked: true, showOnMap);

    /// <summary>The copy glyph and the map glyph for a system, 2 px apart; null where there is neither a clipboard nor a map.</summary>
    public static Control? Glyphs(string? system, Func<string, Task<bool>>? copy, Action? showOnMap, string tip = SystemTip)
    {
        if (system is not { Length: > 0 } target || (copy is null && showOnMap is null))
        {
            return null;
        }

        Control glyph = copy is null ? MapGlyph.For(showOnMap!) : For(target, copy, tip);

        return copy is not null && showOnMap is not null
            ? new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, Children = { glyph, MapGlyph.For(showOnMap) } }
            : glyph;
    }

    /// <summary>A map glyph, when there is one, sits straight after the copy glyph, 2 px apart.</summary>
    private static Control Place(Control name, string? system, Func<string, Task<bool>>? copy, bool linked, Action? showOnMap = null, string tip = SystemTip)
    {
        if (Glyphs(system, copy, showOnMap, tip) is not { } glyph)
        {
            return name;
        }

        var target = system!;
        var link = linked ? SystemLink.Of((TextBlock)name, target) : null;

        name = link ?? name;
        name.VerticalAlignment = VerticalAlignment.Center;
        name.HorizontalAlignment = HorizontalAlignment.Left;

        Grid.SetColumn(glyph, 1);

        var grid = new Grid
        {
            HorizontalAlignment = HorizontalAlignment.Left,
            ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto)],
            ColumnSpacing = 6,
            Children = { name, glyph },
        };

        link?.GetObservable(SystemLink.OpenProperty).Subscribe(new SystemLink.Observer<Action<string>?>(
            open => grid.ColumnSpacing = open is null ? 6 : Gaps.Tile));

        return grid;
    }

    /// <summary>A copy glyph that copies <paramref name="value"/> through <paramref name="copy"/>, with the hover label <paramref name="tip"/>.</summary>
    public static Button For(string value, Func<string, Task<bool>> copy, string tip = SystemTip)
    {
        var button = Dress(new Button { VerticalAlignment = VerticalAlignment.Center });
        GlyphLabel.Tip(button, tip);
        button.SetValue(CopiesProperty, value);

        button.Click += async (_, e) =>
        {
            e.Handled = true;
            bool worked;

            try
            {
                worked = await copy(value);
            }
            catch (Exception)
            {
                worked = false;
            }

            Show(button, worked);
        };

        return button;
    }

    /// <summary>Makes <paramref name="button"/> the copy glyph, named <see cref="Name"/>.</summary>
    public static Button Dress(Button button)
    {
        button.Theme = Application.Current?.FindResource("D47.GlyphButton") as ControlTheme;
        button.Width = Theming.TypeScale.MinimumTarget;
        button.Height = Theming.TypeScale.MinimumTarget;
        button.Content = Face(button);

        AutomationProperties.SetName(button, Name);

        return button;
    }

    /// <summary>
    /// Names a copy's result on <paramref name="button"/>, and goes back to <see cref="Name"/> after two seconds.
    /// In the window the button's label opens with the result for those two seconds, hovered or not. On the
    /// headset's panel the panel draws the result label itself and the tip stays empty.
    /// </summary>
    public static void Show(Button button, bool worked)
    {
        var result = worked ? Copied : Failed;

        AutomationProperties.SetName(button, result);

        var resting = button.GetValue(RestingTipProperty) ?? GlyphLabel.GetTip(button);

        if (resting is { Length: > 0 })
        {
            button.SetValue(RestingTipProperty, resting);
            GlyphLabel.SetTip(button, result);
        }

        if (PanelView.OnHeadset(button))
        {
            PanelView.ShowCopyLabel(button, worked);
        }
        else
        {
            GlyphLabel.SetResult(button, worked);
        }

        button.GetValue(RestoreProperty)?.Dispose();

        var restore = OneShot.Dispatcher(Shown, () =>
        {
            button.SetValue(RestoreProperty, null);
            GlyphLabel.SetResult(button, null);
            PanelView.HideCopyLabel(button);
            AutomationProperties.SetName(button, Name);

            if (button.GetValue(RestingTipProperty) is { } back)
            {
                button.SetValue(RestingTipProperty, null);
                GlyphLabel.SetTip(button, back);
            }
        });

        button.SetValue(RestoreProperty, restore);
    }

    /// <summary>
    /// Two squares outlined in the button's foreground, the front one filled with its background so
    /// it covers the back one's corner on every face state.
    /// </summary>
    private static Canvas Face(Button button)
    {
        var back = Outline(button);
        var front = Outline(button);

        front.Bind(Border.BackgroundProperty, button.GetObservable(TemplatedControl.BackgroundProperty));
        Canvas.SetLeft(front, Size - Square);
        Canvas.SetTop(front, Size - Square);

        return new Canvas
        {
            Width = Size,
            Height = Size,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { back, front },
        };
    }

    private static Border Outline(Button button)
    {
        var square = new Border { Width = Square, Height = Square, BorderThickness = new Thickness(Stroke) };

        square.Bind(Border.BorderBrushProperty, button.GetObservable(TemplatedControl.ForegroundProperty));

        return square;
    }
}
