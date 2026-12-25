using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Input;

namespace D47.App.Controls;

/// <summary>
/// The right-click menu of every text box: Cut, Copy, Paste and Select all. While it is open its box raises
/// no <see cref="InputElement.LostFocus"/> to its handlers, and closing it puts focus back in the box.
/// </summary>
public sealed class TextBoxMenu : MenuFlyout
{
    private readonly MenuItem _cut;
    private readonly MenuItem _copy;
    private readonly MenuItem _paste;
    private readonly MenuItem _selectAll;
    private TextBox? _box;

    static TextBoxMenu()
    {
        InputElement.LostFocusEvent.AddClassHandler<TextBox>(OnBoxLostFocus);
    }

    public TextBoxMenu()
    {
        _cut = Item("Cut", TextBox.CutGesture, box => box.Cut());
        _copy = Item("Copy", TextBox.CopyGesture, box => box.Copy());
        _paste = Item("Paste", TextBox.PasteGesture, box => box.Paste());
        _selectAll = Item("Select all", new KeyGesture(Key.A, KeyModifiers.Control), box => box.SelectAll());
    }

    /// <summary>Whether this menu is open on <paramref name="box"/>, whose edit is then still in progress.</summary>
    public static bool IsOpenOn(TextBox box) => box.ContextFlyout is TextBoxMenu menu && menu._box == box;

    protected override void OnOpening(CancelEventArgs args)
    {
        if (Target is TextBox box)
        {
            // A box right-clicked without focus takes it first, so the field left behind commits.
            box.Focus();
            _box = box;

            _cut.IsEnabled = box.CanCut;
            _copy.IsEnabled = box.CanCopy;
            _paste.IsEnabled = box.CanPaste;
            _selectAll.IsEnabled = !string.IsNullOrEmpty(box.Text);
        }

        base.OnOpening(args);
    }

    protected override void OnClosed()
    {
        base.OnClosed();

        if (_box is not { } box)
        {
            return;
        }

        var refocused = box.Focus();
        _box = null;

        // The box was removed or hidden under the menu: its handlers now see the loss kept from them.
        if (!refocused && !box.IsFocused)
        {
            box.RaiseEvent(new FocusChangedEventArgs(InputElement.LostFocusEvent));
        }
    }

    private static void OnBoxLostFocus(TextBox box, FocusChangedEventArgs e)
    {
        if (IsOpenOn(box))
        {
            e.Handled = true;
        }
    }

    private MenuItem Item(string header, KeyGesture? gesture, Action<TextBox> act)
    {
        var item = new MenuItem { Header = header, InputGesture = gesture };

        item.Click += (_, _) =>
        {
            if (_box is { } box)
            {
                act(box);
            }
        };
        Items.Add(item);

        return item;
    }
}
