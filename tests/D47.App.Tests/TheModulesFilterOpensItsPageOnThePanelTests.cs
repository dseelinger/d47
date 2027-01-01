using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D47.App.Controls;
using D47.App.Panel;
using D47.App.Theming;
using D47.Core;
using D47.Core.Configuration;
using D47.Core.Knowledge;
using D47.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.App.Tests;

/// <summary>On Engineers, FILTER then MODULES AND GRADES opens a page of the modules, and its ticks stay on the table after it closes (#3095).</summary>
public class TheModulesFilterOpensItsPageOnThePanelTests
{
    private const string Module = "Frame Shift Drive";

    private static readonly string ModulesCell = EngineerDirectoryPage.HeadName + ".Filter.Modules";

    private static (Window Window, PanelView Panel) Open(bool headset)
    {
        var look = AppLook.Put();
        var state = EngineersTabTests.State();
        var (checklists, _, _, ships, onFoot, unlocks) = PlanBench.Over(TestSurface.MemoryFolder("d47-modules-filter-tests"), () => state);
        var views = new ViewStateStore(new AppPaths("memory"), new MemoryFileSystem(), NullLogger<ViewStateStore>.Instance);

        var panel = new PanelView { DataContext = new PanelViewModel() };
        panel.EnableColumnArrangements(new ColumnArrangementMemory(views, headset));

        if (headset)
        {
            panel.Classes.Add("headset");
        }

        panel.EnableEngineers(unlocks, ships, () => state, onFoot, checklists: checklists);

        var window = new Window { Content = panel, Width = 1400, Height = 900 };
        window.Closed += (_, _) => look.Dispose();
        window.Show();
        panel.Nav.Show(EngineersPages.DirectoryRoot);
        Dispatcher.UIThread.RunJobs();

        return (window, panel);
    }

    private static void Press(PanelView panel, string name)
    {
        var button = panel.GetVisualDescendants().OfType<Button>().First(button => button.Name == name && button.IsEffectivelyVisible);
        Assert.True(button.IsEffectivelyEnabled, $"{name} is disabled.");
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
    }

    private static string Part(string part) => ColumnFilter.NameOf(EngineerDirectoryPage.TableId, part);

    private static PickerPage Page(PanelView panel) =>
        Assert.Single(panel.GetVisualDescendants().OfType<PickerPage>(), page => page.IsEffectivelyVisible);

    private static string[] Listed(PanelView panel) =>
        [.. panel.GetVisualDescendants().OfType<Button>()
            .Where(button => button.Classes.Contains(ListRow.Class) && button.IsEffectivelyVisible)
            .Select(button => AutomationProperties.GetName(button)!)
            .Order(StringComparer.Ordinal)];

    private static string? Said(PanelView panel, string header) =>
        AutomationProperties.GetName(panel.GetVisualDescendants().OfType<Button>().First(button => button.Name == header));

    private static void Capture(Window window, string name, bool headset)
    {
        using var frame = window.CaptureRenderedFrame()!;
        frame.SaveCapture($"{name}{(headset ? "-headset" : string.Empty)}.png");
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void TickingOneModuleLeavesTheEngineersWhoModifyIt(bool headset)
    {
        var (window, panel) = Open(headset);
        string[] modify =
        [
            .. EngineerDirectory.All
                .Where(engineer => engineer.Specialities.Any(speciality => speciality.Kind == Module))
                .Select(engineer => engineer.Name)
                .Order(StringComparer.Ordinal),
        ];
        Assert.NotEmpty(modify);

        Press(panel, Part("Tile"));
        Press(panel, ModulesCell);

        Assert.Equal("Filter by Modules and grades", panel.Nav.Trail[^1].Word);
        Assert.Equal(ColumnFilter.ListCount, Page(panel).GetControl<TextBlock>("HelpText").Text);

        Press(panel, "UntickAllButton");
        Page(panel).GetControl<TextBox>("FilterBox").Text = "frame shift drive";
        Dispatcher.UIThread.RunJobs();

        var box = Page(panel).GetVisualDescendants().OfType<CheckBox>()
            .First(box => box.GetVisualDescendants().OfType<TextBlock>().Any(text => text.Text == Module));
        box.IsChecked = true;
        Dispatcher.UIThread.RunJobs();

        Capture(window, "engineers-modules-page", headset);
        Press(panel, "AcceptButton");

        Assert.Equal(EngineersPages.DirectoryRoot, panel.Nav.Trail[^1].Key);
        var filtered = Said(panel, ModulesCell)!;
        Assert.StartsWith("Modules and grades, filtered: 1 of ", filtered, StringComparison.Ordinal);

        Press(panel, ModulesCell);
        Press(panel, "TickAllButton");
        Press(panel, "BackButton");
        Assert.Equal(filtered, Said(panel, ModulesCell));

        Press(panel, Part("Done"));
        Assert.Equal(modify, Listed(panel));
        Capture(window, "engineers-modules-filtered", headset);
        window.Close();
    }

    [AvaloniaFact]
    public void AColumnWithFewValuesListsThemInTheBar()
    {
        var (window, panel) = Open(headset: false);

        Press(panel, Part("Tile"));
        Press(panel, EngineerDirectoryPage.HeadName + ".Filter.Status");

        Assert.Equal(EngineersPages.DirectoryRoot, panel.Nav.Trail[^1].Key);
        Assert.Contains(panel.GetVisualDescendants().OfType<CheckBox>(), box =>
            box.Name == ColumnFilter.ValueName(EngineerDirectoryPage.TableId, "Status", 0, "Unlocked at grade 5"));
        window.Close();
    }
}
