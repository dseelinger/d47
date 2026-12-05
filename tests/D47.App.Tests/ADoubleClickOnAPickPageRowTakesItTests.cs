using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D47.App.Panel;
using D47.Core.Interface;
using Xunit;

namespace D47.App.Tests;

/// <summary>A double-click on a pick page row takes it, as the commit button does with the row highlighted.</summary>
public class ADoubleClickOnAPickPageRowTakesItTests
{
    private static readonly PixelSize Quad = new(1024, 640);

    private static readonly IReadOnlyList<string> Hulls = ["Adder", "Anaconda", "Asp Explorer"];

    private static (PanelView Panel, OffscreenSurface Surface) Open(EntryRequest request, Action<string> done)
    {
        var panel = new PanelView { DataContext = new PanelViewModel() };
        var surface = new OffscreenSurface(panel, Quad);

        panel.Prompts.Enter(request, done);
        Dispatcher.UIThread.RunJobs();
        surface.Render();

        return (panel, surface);
    }

    private static EntryRequest Request(Func<string, EntryVerdict>? validate = null, bool table = false) =>
        new(
            "test.pick",
            "Ship",
            "Which ship?",
            null,
            string.Empty,
            EntrySurface.Voice,
            validate,
            Suggestions: Hulls,
            CommitLabel: "Plan this hull")
        {
            Columns = table ? [new EntryColumn("Hull", value => value), new EntryColumn("Pad", _ => "Large")] : null,
        };

    private static Control Row(OffscreenSurface surface, string value) =>
        surface.Root.GetVisualDescendants().OfType<ListBoxItem>().Single(item => (item.Content as string) == value);

    private static void Press(Control target, int clickCount, KeyModifiers modifiers = KeyModifiers.None)
    {
        target.RaiseEvent(new PointerPressedEventArgs(
            target,
            new Pointer(1, PointerType.Mouse, isPrimary: true),
            target,
            new Point(target.Bounds.Width / 2, target.Bounds.Height / 2),
            0,
            new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed),
            modifiers,
            clickCount));
        Dispatcher.UIThread.RunJobs();
    }

    private static void DoubleClick(Control target)
    {
        Press(target, 1);
        Press(target, 2);
    }

    [AvaloniaFact]
    public void ADoubleClickOnARowOfAPlainPickPageAnswersWithIt()
    {
        string? answered = null;
        var (_, surface) = Open(Request(), value => answered = value);
        using var _ = surface;

        DoubleClick(Row(surface, "Anaconda"));

        Assert.Equal("Anaconda", answered);
    }

    [AvaloniaFact]
    public void ADoubleClickOnARowOfATablePickPageAnswersWithIt()
    {
        string? answered = null;
        var (_, surface) = Open(Request(table: true), value => answered = value);
        using var _ = surface;

        DoubleClick(Row(surface, "Asp Explorer"));

        Assert.Equal("Asp Explorer", answered);
    }

    [AvaloniaFact]
    public void ASinglePressOnlyHighlightsTheRow()
    {
        string? answered = null;
        var (_, surface) = Open(Request(), value => answered = value);
        using var _ = surface;

        Press(Row(surface, "Anaconda"), 1);

        Assert.Null(answered);
    }

    [AvaloniaFact]
    public void ADoubleClickWhoseFirstPressWasOnAnotherRowAnswersNothing()
    {
        string? answered = null;
        var (_, surface) = Open(Request(), value => answered = value);
        using var _ = surface;

        Press(Row(surface, "Adder"), 1);
        Press(Row(surface, "Anaconda"), 2);

        Assert.Null(answered);
    }

    [AvaloniaFact]
    public void ADoubleClickWithControlHeldAnswersNothing()
    {
        string? answered = null;
        var (_, surface) = Open(Request(), value => answered = value);
        using var _ = surface;

        var row = Row(surface, "Anaconda");

        Press(row, 1);
        Press(row, 2, KeyModifiers.Control);

        Assert.Null(answered);
    }

    [AvaloniaFact]
    public void ADoubleClickOnTheListWhereThereIsNoRowAnswersNothing()
    {
        string? answered = null;
        var (_, surface) = Open(Request(), value => answered = value);
        using var _ = surface;

        var list = surface.Root.GetVisualDescendants().OfType<ListBox>().Single();

        Press(Row(surface, "Anaconda"), 1);
        DoubleClick(list);

        Assert.Null(answered);
    }

    [AvaloniaFact]
    public void ADoubleClickOnARowTheRequestRefusesAnswersNothingAndSaysWhy()
    {
        string? answered = null;
        var (_, surface) = Open(
            Request(value => value == "Adder" ? new EntryVerdict(false, "The Adder is not for sale here.") : new EntryVerdict(true)),
            value => answered = value);
        using var _ = surface;

        DoubleClick(Row(surface, "Adder"));
        surface.Render();

        Assert.Null(answered);
        Assert.Contains(
            surface.Root.GetVisualDescendants().OfType<TextBlock>(),
            block => block.Text?.Contains("The Adder is not for sale here.", StringComparison.Ordinal) == true);
    }
}
