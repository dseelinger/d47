using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D47.App.Panel;
using D47.App.Theming;
using D47.Core.Checklists;
using D47.Core.Knowledge;
using Xunit;

namespace D47.App.Tests;

/// <summary>The Plan table wraps a material name at word breaks and scrolls sideways when its columns do not fit (#2869).</summary>
public class APlanTableWrapsItsNamesWhenTheNarrowPaneHasNoRoomTests
{
    private const string Name = "Chemical Distillery (grade 3)";

    private static PlanShortfall Plan() => new()
    {
        Rows = [new ShortfallRow("Chemical Distillery", MaterialLedger.Material, 3, 2, 10)],
        PlanCount = 1,
    };

    private static Window Show(double width)
    {
        var window = new Window { Content = PlanSection.Build(Plan()), Width = width, Height = 600 };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    private static double Natural(string text)
    {
        var block = new TextBlock { Text = text, FontSize = TypeScale.Secondary };
        block.Measure(Size.Infinity);
        return block.DesiredSize.Width;
    }

    private static double LineHeight()
    {
        var block = new TextBlock { Text = "Chemical", FontSize = TypeScale.Secondary };
        block.Measure(Size.Infinity);
        return block.DesiredSize.Height;
    }

    private static T Only<T>(Window window) where T : Visual =>
        window.GetVisualDescendants().OfType<T>().First();

    [AvaloniaFact]
    public void ANarrowPaneScrollsTheRowsSidewaysAndWrapsTheNameAtWordBreaks()
    {
        var window = Show(380);
        var scroll = Only<TableScroll>(window);
        var grid = Only<TableGrid>(window);
        var name = grid.Children.OfType<TextBlock>().First(block => block.Text == Name);
        var word = Name.Split(' ').Max(part => Natural(part));
        var column = grid.ColumnDefinitions[0].ActualWidth;

        Assert.True(column >= word - 0.5, $"the name column is {column} wide; its longest word is {word}");
        Assert.True(name.Bounds.Height <= (LineHeight() * 2) + 0.5, $"the name is {name.Bounds.Height} tall; a line is {LineHeight()}");
        Assert.True(grid.Bounds.Width > scroll.Bounds.Width, "the rows were squeezed into the pane instead of scrolling");
        window.Close();
    }

    [AvaloniaFact]
    public void AWidePaneGivesTheColumnsTheirDesignWidths()
    {
        var window = Show(900);
        var grid = Only<TableGrid>(window);

        Assert.Equal([130, 110, 90, 220], grid.Layout.Widths.Skip(1));
        window.Close();
    }
}
