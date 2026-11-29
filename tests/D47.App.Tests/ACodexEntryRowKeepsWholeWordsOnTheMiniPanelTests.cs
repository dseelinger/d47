using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D47.App.Panel;
using D47.Core.Journal;
using Xunit;

namespace D47.App.Tests;

/// <summary>A Codex entry row names its system on whole words, and the mini panel stacks the status and date under it (#2778).</summary>
[Trait("Category", "Integration")]
public class ACodexEntryRowKeepsWholeWordsOnTheMiniPanelTests
{
    private const string System = "Col 285 Sector QU-F c11-17";

    private const double MiniPageWidth = 427;

    private static readonly string[] Lines =
    [
        "{\"timestamp\":\"2026-10-01T09:00:00Z\",\"event\":\"LoadGame\"}",
        "{\"timestamp\":\"2026-10-02T10:00:00Z\",\"event\":\"CodexEntry\",\"EntryID\":101,\"Name\":\"$Codex_Ent_101;\",\"Name_Localised\":\"Entry 101\","
        + "\"Category\":\"$Codex_Category_X;\",\"Category_Localised\":\"Biological and Geological\",\"SubCategory\":\"$Codex_SubCategory_Organic_Structures;\","
        + "\"SubCategory_Localised\":\"Organic structures\",\"Region\":\"$Codex_RegionName_18;\",\"System\":\"" + System
        + "\",\"SystemAddress\":1,\"BodyID\":5,\"IsNewEntry\":true}",
    ];

    private static (Window Window, CodexEntryPage Page) Open(PanelMode mode, double pageWidth)
    {
        var (window, page) = PageHost.Open(
            () => new CodexEntryPage(
                () => JournalScript.Commander("F735466", "John Deparagon", Lines),
                D47.Core.Knowledge.CodexKeys.Of(101),
                18,
                "Entry 101",
                null,
                headset: true),
            width: pageWidth + 28);

        page.OnSurface(mode);
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();

        return (window, page);
    }

    private static TextBlock Name(CodexEntryPage page) =>
        page.GetVisualDescendants().OfType<TextBlock>().First(block => block.Text == System);

    [AvaloniaTheory]
    [InlineData(PanelMode.Mini, MiniPageWidth)]
    [InlineData(PanelMode.Full, 1000)]
    public void TheSystemNameIsNeverNarrowerThanItsLongestWord(PanelMode mode, double width)
    {
        var (window, page) = Open(mode, width);

        var longest = CodexEntryPage.LongestWord(System);
        var name = Name(page);

        Assert.True(longest > 0);
        Assert.True(name.Bounds.Width >= longest, $"the name is {name.Bounds.Width}px wide; its longest word needs {longest}px");
        Assert.True(name.Bounds.Height < name.FontSize * 2.6 * 2, "the name wraps between letters");

        window.Close();
    }

    [AvaloniaFact]
    public void TheMiniRowPutsTheStatusAndTheDateUnderTheName()
    {
        var (window, page) = Open(PanelMode.Mini, MiniPageWidth);

        var name = Name(page);
        var status = page.GetVisualDescendants().OfType<TextBlock>().First(block => block.Text == "NEW");
        var origin = new Point(0, 0);

        Assert.True(status.TranslatePoint(origin, page)!.Value.Y >= name.TranslatePoint(origin, page)!.Value.Y + name.Bounds.Height - 1);
        Assert.True(Name(page).Bounds.Width <= MiniPageWidth);

        window.Close();
    }

    [AvaloniaFact]
    public void TheMiniPictureIsOneHundredAndTwentyPixelsSquare()
    {
        var (window, page) = Open(PanelMode.Mini, MiniPageWidth);

        var slot = page.GetVisualDescendants().OfType<Border>().First(border => border.Width == 120 && border.Height == 120);

        Assert.Equal(120, slot.Bounds.Width);

        window.Close();
    }
}
