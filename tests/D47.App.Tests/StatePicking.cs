using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D47.App.Controls;
using D47.App.Panel;
using static D47.App.Tests.ControlReading;

namespace D47.App.Tests;

/// <summary>Chooses controlling faction states on a search page through CHOOSE STATES and its PickerPage.</summary>
internal static class StatePicking
{
    /// <summary>Opens the states picker, ticks <paramref name="states"/> and takes them.</summary>
    public static void Choose(Control panel, params string[] states)
    {
        Press(Named(panel, StatesChooser.ChooseName));
        Take(panel, states);
    }

    /// <summary>Ticks rows on the open picker and takes them.</summary>
    public static void Take(Control panel, params string[] states)
    {
        var picker = panel.GetVisualDescendants().OfType<PickerPage>().Single();

        foreach (var state in states)
        {
            picker.GetControl<TextBox>("FilterBox").Text = state;
            Dispatcher.UIThread.RunJobs();

            panel.GetVisualDescendants().OfType<CheckBox>()
                .Single(box => box.Content is TextBlock { Text: { } text } && text == state)
                .IsChecked = true;
        }

        picker.GetControl<TextBox>("FilterBox").Text = string.Empty;
        Dispatcher.UIThread.RunJobs();
        Press(panel.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "AcceptButton"));
    }

    /// <summary>The listed rows ticked on the open picker, among the states it lists; rows scrolled out of view are not drawn.</summary>
    public static IReadOnlyList<string> Ticked(Control panel) =>
        [.. panel.GetVisualDescendants().OfType<CheckBox>()
            .Where(box => box.IsChecked == true && box.Content is TextBlock { Text: { } text } && StatesChooser.Offered.Contains(text))
            .Select(box => ((TextBlock)box.Content!).Text!)];

    /// <summary>The states drawn as tiles under CHOOSE STATES.</summary>
    public static IReadOnlyList<Button> Tiles(Control page) =>
        [.. page.GetVisualDescendants().OfType<Button>().Where(button => button.Classes.Contains(StationSearchPage.ServiceClass) && button.Tag is string tag && StatesChooser.Offered.Contains(tag))];
}
