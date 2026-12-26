using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D47.App.Panel;
using D47.App.Theming;
using D47.Core.Interface;
using D47.Core.Journal;
using D47.Core.Ships;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.App.Tests;

/// <summary>Remove the module, on a slot's menu and page, plans the slot to be left empty (#3036).</summary>
[Trait("Category", "Integration")]
public class AModuleIsRemovedByPlanningItsSlotEmptyTests
{
    private const string Hardpoint = "Large Hardpoint 1";
    private const string Slot = "LargeHardpoint1";

    private static SlotBench OnTheShip()
    {
        new ThemeManager(Application.Current!, NullLogger<ThemeManager>.Instance).Apply(ThemeCatalog.Elite);

        var bench = SlotBench.Open();
        bench.Window.Background = (IBrush)Application.Current!.Resources[ThemeManager.BgKey]!;
        bench.OpenShip();

        return bench;
    }

    private static ShipBuild Build(SlotBench bench) => bench.Ships.BuildFor(12, "python", "Bad Idea");

    private static Border Menu(SlotBench bench) =>
        bench.Panel.GetVisualDescendants().OfType<Border>().Single(border => AutomationProperties.GetName(border) == ItemPage.MenuName);

    private static void RightClick(SlotBench bench, string label)
    {
        bench.Row(label).BringIntoView();
        Dispatcher.UIThread.RunJobs();

        var row = bench.Row(label);
        var at = row.TranslatePoint(new Point(12, row.Bounds.Height / 2), bench.Window)!.Value;

        bench.Window.MouseDown(at, MouseButton.Right);
        bench.Window.MouseUp(at, MouseButton.Right);
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>The Remove the module row, and the reason under it when it is greyed.</summary>
    private static (Button Row, string? Reason) RemoveRow(SlotBench bench)
    {
        var lines = ((StackPanel)Menu(bench).Child!).Children;
        var row = lines.OfType<Button>().Single(button => AutomationProperties.GetName(button) == LoadoutPages.RemoveModule);
        var next = lines.IndexOf(row) + 1;

        return (row, next < lines.Count && lines[next] is TextBlock why ? why.Text : null);
    }

    private static Button Pressable(SlotBench bench, string label) =>
        bench.Panel.GetVisualDescendants().OfType<Button>()
            .First(button => button.IsEffectivelyVisible
                             && (button.Content as string == label
                                 || button.GetVisualDescendants().OfType<TextBlock>().Any(text => text.Text?.StartsWith(label, StringComparison.Ordinal) == true)));

    private static void Press(SlotBench bench, string label)
    {
        Pressable(bench, label).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
    }

    private static void AssertWhite(IBrush? brush) =>
        Assert.Equal(((ISolidColorBrush)Application.Current!.Resources[ThemeManager.WhiteKey]!).Color, ((ISolidColorBrush)brush!).Color);

    [AvaloniaFact]
    public void TheMenuRowPlansTheSlotEmptyAndThePlanCellSaysSoInThePlannedModulesInk()
    {
        var bench = OnTheShip();

        RightClick(bench, Hardpoint);
        var (row, reason) = RemoveRow(bench);

        Assert.True(row.IsEnabled);
        Assert.Null(reason);

        bench.Click(bench.Centre(row));

        Assert.Equal(SlotPlan.ToLeaveEmpty(Slot), Build(bench).For(Slot));

        var cell = bench.Row(Hardpoint).GetVisualDescendants().OfType<TextBlock>().Single(text => text.Text == SlotPlan.LeaveEmptyWords);

        AssertWhite(cell.Foreground);
        Capture(bench, "slot-planned-empty.png");

        RightClick(bench, Hardpoint);
        (row, reason) = RemoveRow(bench);

        Assert.False(row.IsEnabled);
        Assert.Equal("This slot is already planned empty.", reason);
        Capture(bench, "slot-planned-empty-menu.png");

        bench.Window.Close();
    }

    /// <summary>The PLAN column stops narrowing before it cuts "leave empty" short.</summary>
    [AvaloniaTheory]
    [InlineData(1400, true)]
    [InlineData(1100, true)]
    [InlineData(900, false)]
    [InlineData(620, false)]
    [InlineData(512, false)]
    public void ANarrowPaneShowsAllOfLeaveEmpty(double width, bool besideASlot)
    {
        var bench = OnTheShip();
        bench.Ships.LeaveEmpty(Build(bench).Id, Slot);

        if (besideASlot)
        {
            bench.OpenASlot("Thrusters");
        }

        bench.Window.Width = width;
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
        Capture(bench, $"slot-planned-empty-{width:0}.png");

        var row = bench.Row(Hardpoint);
        var cell = row.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Text == SlotPlan.LeaveEmptyWords);
        var right = cell.TranslatePoint(new Point(cell.Bounds.Width, 0), row)!.Value.X;

        Assert.False(Assert.Single(cell.TextLayout.TextLines).HasCollapsed);
        Assert.True(right <= row.Bounds.Width, $"the cell ends at {right:0} in a {row.Bounds.Width:0} px row");

        bench.Window.Close();
    }

    [AvaloniaFact]
    public void ACoreInternalAndAnEmptySlotAreGreyedWithTheirReasons()
    {
        var bench = OnTheShip();

        RightClick(bench, "Thrusters");
        Assert.Equal((false, "A core internal cannot be left empty."), (RemoveRow(bench).Row.IsEnabled, RemoveRow(bench).Reason));

        RightClick(bench, "Large Hardpoint 2");
        Assert.Equal((false, "No module is fitted here."), (RemoveRow(bench).Row.IsEnabled, RemoveRow(bench).Reason));

        bench.Window.Close();
    }

    [AvaloniaFact]
    public void TheSlotPageHasThePressAndSaysLeaveEmpty()
    {
        var bench = OnTheShip();
        bench.Ships.Plan(Build(bench).Id, new SlotPlan(Slot, "Overcharged Weapon", 5));
        bench.OpenASlot(Hardpoint);
        Capture(bench, "slot-page-before.png");

        // The four presses wrap rather than run past the page's edge.
        var clear = Pressable(bench, LoadoutPages.ClearPlan);
        Assert.True(clear.TranslatePoint(new Point(clear.Bounds.Width, 0), bench.Window)!.Value.X <= bench.Window.Width);

        Press(bench, LoadoutPages.RemoveModule);

        Assert.True(Build(bench).For(Slot)!.LeaveEmpty);

        var page = bench.Panel.GetVisualDescendants().OfType<SlotPage>().Single();
        var inlines = page.GetVisualDescendants().OfType<TextBlock>()
            .Single(text => (text.Inlines is { Count: > 0 } runs ? runs.Text : text.Text) == SlotPlan.LeaveEmptyWords);

        AssertWhite(inlines.Inlines is [Run run, ..] ? run.Foreground : inlines.Foreground);
        Assert.Contains(
            page.GetVisualDescendants().OfType<TextBlock>(),
            text => text.Text?.EndsWith("is fitted in Large Hardpoint 1.", StringComparison.Ordinal) == true);
        Assert.DoesNotContain(page.GetVisualDescendants().OfType<Button>(), button => button.Content as string == LoadoutPages.RemoveModule);
        Capture(bench, "slot-page-planned-empty.png");

        Press(bench, LoadoutPages.ClearPlan);
        Assert.Null(Build(bench).For(Slot));

        bench.Window.Close();
    }

    [AvaloniaFact]
    public void KeepingTheFittedModuleWithoutEngineeringRemovesTheEmptyPlan()
    {
        var bench = OnTheShip();
        bench.Ships.LeaveEmpty(Build(bench).Id, Slot);
        bench.OpenASlot(Hardpoint);

        Press(bench, LoadoutPages.ChangePlan);
        Assert.True(bench.AskingForAModule());

        Press(bench, "Keep the");
        Press(bench, "No engineering");

        Assert.Null(Build(bench).For(Slot));

        bench.Window.Close();
    }

    [AvaloniaFact]
    public void DraggingAnEmptyPlanCopiesNothingAndSaysWhy()
    {
        var checklists = TestSurface.Checklists(TestSurface.MemoryFolder("d47-empty-drag"));
        var state = JournalScript.State(
            """{"timestamp":"2026-08-20T09:00:00Z","event":"Commander","FID":"F1","Name":"Jameson"}""",
            """
            {"timestamp":"2026-08-20T09:00:00Z","event":"Loadout","Ship":"python","ShipID":12,
             "Modules":[{"Slot":"LargeHardpoint1","Item":"hpt_pulselaser_gimbal_large","On":true}]}
            """);
        var ships = TestSurface.ShipPlans(checklists, TestSurface.MemoryFolder("d47-empty-drag"), () => state);
        var id = ships.BuildFor(12, "python").Id;
        var mode = new ShipsMode(ships, checklists, () => state);

        mode.LeaveEmpty(id, Slot);

        Assert.False(mode.CanCopy(id, Slot, "LargeHardpoint2"));
        Assert.StartsWith("Large Hardpoint 1 is planned to be left empty, so there is no module to copy.", mode.Copy(id, Slot, "LargeHardpoint2"), StringComparison.Ordinal);
        Assert.Null(ships.Store.Find(id)!.For("LargeHardpoint2"));
    }

    [AvaloniaFact]
    public void AMetEmptyPlanShowsTheTickAndClearCompletedClearsIt()
    {
        var store = new GameStateStore();

        void Fly(string modules)
        {
            Assert.True(JournalEvent.TryParse(
                $$"""{"timestamp":"2026-08-20T09:00:00Z","event":"Loadout","Ship":"python","ShipID":12,"Modules":[{"Slot":"MainEngines","Item":"int_engine_size5_class5","On":true}{{modules}}]}""",
                NullLogger.Instance,
                out var parsed));
            store.Apply(parsed!);
        }

        Assert.True(JournalEvent.TryParse("""{"timestamp":"2026-08-20T09:00:00Z","event":"Commander","FID":"F1","Name":"Jameson"}""", NullLogger.Instance, out var who));
        store.Apply(who!);
        Fly(""",{"Slot":"LargeHardpoint1","Item":"hpt_pulselaser_gimbal_large","On":true}""");

        var root = TestSurface.MemoryFolder("d47-empty-met");
        var checklists = TestSurface.Checklists(root);
        var ships = TestSurface.ShipPlans(checklists, root, () => store.Active);
        var id = ships.BuildFor(12, "python").Id;
        var mode = new ShipsMode(ships, checklists, () => store.Active);

        LoadoutRow Row() => mode.Slots(id).Single(row => row.Key.EndsWith("|" + Slot, StringComparison.Ordinal));

        mode.LeaveEmpty(id, Slot);

        Assert.False(Row().Parts!.Met);
        Assert.True(Row().Marked);
        Assert.Null(mode.ClearMetLabel(id));

        Fly(string.Empty);

        Assert.True(Row().Parts!.Met);
        Assert.False(Row().Marked);
        Assert.Equal("Clear completed", mode.ClearMetLabel(id));

        mode.ClearMet(id);
        Assert.False(mode.HasPlan(id, Slot));
    }

    private static void Capture(SlotBench bench, string name)
    {
        using var frame = bench.Window.CaptureRenderedFrame()!;
        frame.SaveCapture(name);
    }
}
