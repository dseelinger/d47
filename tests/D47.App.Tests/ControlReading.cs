using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D47.App.Controls;
using D47.App.Panel;
using Xunit;

namespace D47.App.Tests;

/// <summary>Reads and presses controls in a rendered tree.</summary>
internal static class ControlReading
{
    /// <summary>Presses <paramref name="button"/>, then runs the dispatcher until no search on its window is in flight.</summary>
    public static void Press(Button button)
    {
        var window = TopLevel.GetTopLevel(button);
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Settle(window);
    }

    /// <summary>Runs the dispatcher until no search under <paramref name="root"/> is in flight; some searches answer from the thread pool.</summary>
    public static void Settle(Control? root)
    {
        var stop = DateTime.UtcNow.AddSeconds(10);
        Dispatcher.UIThread.RunJobs();

        while (Searching(root) && DateTime.UtcNow < stop)
        {
            Thread.Sleep(5);
            Dispatcher.UIThread.RunJobs();
        }

        Assert.False(Searching(root), "A search was still in flight ten seconds after it started.");
    }

    private static bool Searching(Control? root) =>
        root is not null && root.GetVisualDescendants().OfType<GalaxySearchPage>().Any(page => !page.CanRun);

    public static Button Named(Control root, string name) =>
        root.GetVisualDescendants().OfType<Button>().Single(button => button.Name == name);

    public static List<Control> Rows(Control root) =>
        [.. root.GetVisualDescendants().OfType<Control>().Where(control => control.Classes.Contains(GalaxySearchPage.RowClass))];

    public static List<string> VisibleText(Control root) =>
        [.. root.GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible).Select(text => text.Text ?? string.Empty)];
}
