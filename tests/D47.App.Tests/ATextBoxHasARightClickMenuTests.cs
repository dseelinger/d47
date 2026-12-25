using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D47.App.Controls;
using D47.App.Windowing;
using Xunit;

namespace D47.App.Tests;

/// <summary>Right-clicking a text box opens Cut, Copy, Paste and Select all without ending the edit (#3033).</summary>
public sealed class ATextBoxHasARightClickMenuTests
{
    private static void Jobs() => Dispatcher.UIThread.RunJobs();

    [AvaloniaFact]
    public void TheMenuListsFourItemsEachWithItsShortcut()
    {
        using var look = AppLook.Put();
        var box = new TextBox { Text = "Alpha" };
        var window = Shown(box);

        RightClick(window, box);

        Assert.Equal(
            ["Cut Ctrl+X", "Copy Ctrl+C", "Paste Ctrl+V", "Select all Ctrl+A"],
            Items(box).Select(item => $"{item.Header} {item.InputGesture}"));

        TopLevel.GetTopLevel(Items(box)[0])!.CaptureRenderedFrame()!.SaveCapture("text-box-menu.png");
        window.Close();
    }

    [AvaloniaTheory]
    [InlineData("Alpha", false, false, false, "Paste,Select all")]
    [InlineData("Alpha", true, false, false, "Cut,Copy,Paste,Select all")]
    [InlineData("Alpha", true, true, false, "Paste,Select all")]
    [InlineData("Alpha", true, false, true, "Copy,Select all")]
    [InlineData("", false, false, false, "Paste")]
    public void AnItemThatCannotBeUsedIsGreyed(string text, bool selected, bool masked, bool readOnly, string usable)
    {
        using var look = AppLook.Put();
        var box = new TextBox { Text = text, PasswordChar = masked ? '•' : '\0', IsReadOnly = readOnly };
        var window = Shown(box);
        box.Focus();

        if (selected)
        {
            box.SelectAll();
        }

        RightClick(window, box);

        Assert.Equal(4, Items(box).Count);
        Assert.Equal(usable, string.Join(",", Items(box).Where(item => item.IsEffectivelyEnabled).Select(item => item.Header)));

        window.Close();
    }

    [AvaloniaFact]
    public async Task PastingIntoAnAmountLeavesItOpenWithThePastedText()
    {
        using var look = AppLook.Put();
        var amount = new Amount { Value = 500 };
        var window = Shown(amount);
        var commits = 0;
        amount.ValueCommitted += (_, _) => commits++;
        await window.Clipboard!.SetTextAsync("750");

        amount.BeginEdit();
        Jobs();
        var box = Box(amount);

        RightClick(window, box);
        Assert.True(box.IsVisible);

        box.SelectAll();
        Click(box, "Paste");

        Assert.False(TextBoxMenu.IsOpenOn(box));
        Assert.True(box.IsVisible);
        Assert.True(box.IsFocused);
        Assert.Equal("750", box.Text);
        Assert.Equal(0, commits);

        Leave(window);

        Assert.False(box.IsVisible);
        Assert.Equal(750, amount.Value);
        Assert.Equal(1, commits);

        window.Close();
    }

    [AvaloniaFact]
    public void EscapeClosesTheMenuAndNotTheEdit()
    {
        using var look = AppLook.Put();
        var amount = new Amount { Value = 500 };
        var window = Shown(amount);

        amount.BeginEdit();
        Jobs();
        var box = Box(amount);
        box.Text = "75";

        RightClick(window, box);
        Press(box, Key.Down);
        Press(box, Key.Down);
        Press(box, Key.Escape);

        Assert.False(TextBoxMenu.IsOpenOn(box));
        Assert.True(box.IsVisible);
        Assert.True(box.IsFocused);
        Assert.Equal("75", box.Text);
        Assert.Equal(500, amount.Value);

        window.Close();
    }

    [AvaloniaFact]
    public void ABoxLeavesOnceWhenFocusMovesOnAfterTheMenu()
    {
        using var look = AppLook.Put();
        var box = new TextBox { Text = "Alpha" };
        var window = Shown(box);
        var left = 0;
        box.LostFocus += (_, _) => left++;

        RightClick(window, box);
        Click(box, "Select all");

        Assert.Equal("Alpha", box.SelectedText);
        Assert.True(box.IsFocused);
        Assert.Equal(0, left);

        Leave(window);

        Assert.Equal(1, left);

        window.Close();
    }

    [AvaloniaFact]
    public void ABoxRemovedUnderItsMenuIsLeft()
    {
        using var look = AppLook.Put();
        var box = new TextBox { Text = "Alpha" };
        var window = Shown(box);
        var left = 0;
        box.LostFocus += (_, _) => left++;

        RightClick(window, box);
        ((StackPanel)window.Content!).Children.Remove(box);
        Jobs();

        Assert.False(TextBoxMenu.IsOpenOn(box));
        Assert.Equal(1, left);

        window.Close();
    }

    [AvaloniaFact]
    public async Task TheFieldInsideANumericUpDownPastesWithoutCommitting()
    {
        using var look = AppLook.Put();
        var number = new NumericUpDown { Value = 50, Minimum = 0, Maximum = 1000 };
        var window = Shown(number);
        await window.Clipboard!.SetTextAsync("7");
        var box = Box(number);
        box.Focus();
        Jobs();
        box.Text = "-";

        RightClick(window, box);
        Assert.Equal("-", box.Text);

        box.SelectAll();
        Click(box, "Paste");

        Assert.Equal("7", box.Text);
        Assert.True(box.IsFocused);

        Leave(window);

        Assert.Equal(7, number.Value);

        window.Close();
    }

    [AvaloniaFact]
    public void AMenuOpenedInADialogKeepsFocusAndEscapeLeavesTheDialogOpen()
    {
        using var look = AppLook.Put();
        var box = new TextBox { Text = "Alpha" };
        var host = new ModalHost();
        var window = new Window { Content = host, Width = 600, Height = 400 };
        window.Show();
        var dialog = new BoxDialog(box);
        _ = host.Show(dialog);
        Jobs();

        RightClick(window, box);
        Press(box, Key.Down);

        Assert.IsType<MenuItem>(TopLevel.GetTopLevel(Items(box)[0])!.FocusManager!.GetFocusedElement());

        Press(box, Key.Escape);

        Assert.False(TextBoxMenu.IsOpenOn(box));
        Assert.True(box.IsFocused);
        Assert.NotNull(TopLevel.GetTopLevel(dialog));

        window.Close();
    }

    private sealed class BoxDialog : ModalDialog
    {
        public BoxDialog(TextBox box) => Content = box;
    }

    private static Window Shown(Control content)
    {
        var window = new Window
        {
            Content = new StackPanel { Children = { content, new Button { Name = "Elsewhere", Content = "Elsewhere" } } },
            Width = 600,
            Height = 300,
            Background = Brushes.Black,
        };
        window.Show();
        Jobs();

        return window;
    }

    private static TextBox Box(Control control) => control.GetVisualDescendants().OfType<TextBox>().Single();

    private static List<MenuItem> Items(TextBox box) => ((TextBoxMenu)box.ContextFlyout!).Items.OfType<MenuItem>().ToList();

    private static void RightClick(Window window, TextBox box)
    {
        var at = box.TranslatePoint(new Point(20, box.Bounds.Height / 2), window)!.Value;
        window.MouseMove(at);
        window.MouseDown(at, MouseButton.Right);
        Jobs();
        window.MouseUp(at, MouseButton.Right);
        Jobs();

        Assert.True(TextBoxMenu.IsOpenOn(box));
    }

    private static void Click(TextBox box, string header)
    {
        var item = Items(box).Single(item => (string?)item.Header == header);
        var root = TopLevel.GetTopLevel(item)!;
        var at = item.TranslatePoint(new Point(item.Bounds.Width / 2, item.Bounds.Height / 2), root)!.Value;
        root.MouseMove(at);
        Jobs();
        root.MouseDown(at, MouseButton.Left);
        Jobs();
        root.MouseUp(at, MouseButton.Left);
        Jobs();
    }

    /// <summary>Presses a key in the open menu.</summary>
    private static void Press(TextBox box, Key key)
    {
        var root = TopLevel.GetTopLevel(Items(box)[0])!;
        root.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, null);
        Jobs();
    }

    private static void Leave(Window window)
    {
        window.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "Elsewhere").Focus();
        Jobs();
    }
}
