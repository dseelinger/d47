using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D47.App.Panel;
using D47.App.Theming;
using D47.Core.Interface;
using D47.Core.Loadout;
using D47.Core.Ships;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.App.Tests;

/// <summary>A right-click on a slot row in the window opens a menu that plans the slot, removes its engineering or clears its plan (#3035).</summary>
[Trait("Category", "Integration")]
public class RightClickingASlotRowOpensItsMenuTests
{
    private const string Hardpoint = "Large Hardpoint 1";
    private const string Slot = "LargeHardpoint1";

    private static readonly SlotPlan Engineered = new(Slot, "Overcharged Weapon", 5, "Corrosive Shell", "Multi-Cannon") { Priority = 3 };

    private static SlotBench OnTheShip(SlotPlan? plan = null, double height = 1600)
    {
        var bench = SlotBench.Open(height: height);

        bench.OpenShip();

        if (plan is not null)
        {
            bench.Ships.Plan(Build(bench).Id, plan);
            Dispatcher.UIThread.RunJobs();
        }

        return bench;
    }

    private static ShipBuild Build(SlotBench bench) => bench.Ships.BuildFor(12, "python", "Bad Idea");

    private static void RightClick(SlotBench bench, Point at)
    {
        bench.Window.MouseDown(at, MouseButton.Right);
        bench.Window.MouseUp(at, MouseButton.Right);
        Dispatcher.UIThread.RunJobs();
    }

    private static Point RightClick(SlotBench bench, string row)
    {
        var at = At(bench, row, 12);
        RightClick(bench, at);

        return at;
    }

    /// <summary>A point in the row, scrolled into view, this far from its left edge or, when negative, its right.</summary>
    private static Point At(SlotBench bench, string label, double across)
    {
        bench.Row(label).BringIntoView();
        Dispatcher.UIThread.RunJobs();

        var row = bench.Row(label);

        return row.TranslatePoint(new Point(across < 0 ? row.Bounds.Width + across : across, row.Bounds.Height / 2), bench.Window)!.Value;
    }

    private static Border Menu(SlotBench bench) =>
        bench.Panel.GetVisualDescendants().OfType<Border>().Single(border => AutomationProperties.GetName(border) == ItemPage.MenuName);

    private static bool IsOpen(SlotBench bench) => Menu(bench).IsVisible;

    private static ItemPage Page(SlotBench bench) => bench.Panel.GetVisualDescendants().OfType<ItemPage>().Single();

    /// <summary>The menu's lines after the head: a row's label, or a reason, "-" before a greyed row.</summary>
    private static string[] Lines(SlotBench bench) =>
    [
        .. ((StackPanel)Menu(bench).Child!).Children.Skip(1).Select(line => line is Button row
            ? (row.IsEnabled ? string.Empty : "-") + AutomationProperties.GetName(row)
            : ((TextBlock)line).Text!),
    ];

    private static Button Pressable(SlotBench bench, string label) =>
        Menu(bench).GetVisualDescendants().OfType<Button>().Single(row => AutomationProperties.GetName(row) == label);

    private static void Press(SlotBench bench, string label) => bench.Click(bench.Centre(Pressable(bench, label)));

    private static string[] SlotPresses(SlotBench bench) =>
    [
        .. bench.Panel.GetVisualDescendants().OfType<SlotPage>().Single().GetVisualDescendants().OfType<Button>()
            .Where(button => button.IsEffectivelyVisible)
            .Select(button => button.Content)
            .OfType<string>()
            .Where(label => label.EndsWith("plan", StringComparison.Ordinal) || label.EndsWith("slot", StringComparison.Ordinal) || label.EndsWith("engineering", StringComparison.Ordinal) || label.EndsWith("module", StringComparison.Ordinal)),
    ];

    [AvaloniaFact]
    public void AnUnplannedSlotOffersToPlanItOrRemoveItsModuleAndSaysWhyNotTheRest()
    {
        // Tall enough for the menu to open below the row.
        var bench = OnTheShip(height: 2000);
        var at = RightClick(bench, Hardpoint);

        Assert.True(IsOpen(bench));
        Assert.Equal("LARGE HARDPOINT 1", ((StackPanel)((StackPanel)Menu(bench).Child!).Children[0]).Children.OfType<TextBlock>().Single().Text);
        Assert.Equal(
            [
                LoadoutPages.PlanSlot,
                "-" + LoadoutPages.RemoveEngineering, LoadoutPages.NoEngineeringReason,
                LoadoutPages.RemoveModule,
                "-" + LoadoutPages.ClearPlan, LoadoutPages.NoPlanReason,
            ],
            Lines(bench));

        var corner = Menu(bench).TranslatePoint(default, bench.Window)!.Value;
        Assert.Equal(at.X, corner.X, 0.5);
        Assert.Equal(at.Y, corner.Y, 0.5);

        Press(bench, LoadoutPages.PlanSlot);

        Assert.False(IsOpen(bench));
        Assert.True(bench.AskingForAModule());
        Assert.Contains(bench.Panel.Nav.Trail, crumb => crumb.Key.EndsWith("|" + Slot, StringComparison.Ordinal));

        bench.Window.Close();
    }

    [AvaloniaFact]
    public void RemovingTheEngineeringKeepsTheModuleAndStaysOnThePage()
    {
        var bench = OnTheShip(Engineered);
        var trail = bench.Panel.Nav.Trail.Count;

        RightClick(bench, Hardpoint);
        Assert.Equal([LoadoutPages.ChangePlan, LoadoutPages.RemoveEngineering, LoadoutPages.RemoveModule, LoadoutPages.ClearPlan], Lines(bench));

        Press(bench, LoadoutPages.RemoveEngineering);

        Assert.False(IsOpen(bench));
        Assert.Equal(new SlotPlan(Slot, Module: "Multi-Cannon") { Priority = 3 }, Build(bench).For(Slot));
        Assert.Equal(trail, bench.Panel.Nav.Trail.Count);
        Assert.DoesNotContain(
            bench.Row(Hardpoint).GetVisualDescendants().OfType<TextBlock>(),
            text => (text.Inlines?.Text ?? text.Text)?.Contains("Overcharged", StringComparison.OrdinalIgnoreCase) == true);

        RightClick(bench, Hardpoint);
        Assert.Equal([LoadoutPages.ChangePlan, "-" + LoadoutPages.RemoveEngineering, LoadoutPages.NoEngineeringReason, LoadoutPages.RemoveModule, LoadoutPages.ClearPlan], Lines(bench));

        Press(bench, LoadoutPages.ClearPlan);
        Assert.Null(Build(bench).For(Slot));

        bench.Window.Close();
    }

    [AvaloniaFact]
    public void APressOutsideEscapeScrollingAndLeavingThePageEachCloseIt()
    {
        var bench = OnTheShip();

        RightClick(bench, Hardpoint);
        bench.Window.MouseDown(new Point(3, 3), MouseButton.Left);
        bench.Window.MouseUp(new Point(3, 3), MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
        Assert.False(IsOpen(bench));

        RightClick(bench, Hardpoint);
        var trail = bench.Panel.Nav.Trail.Count;
        bench.Window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        Dispatcher.UIThread.RunJobs();
        Assert.False(IsOpen(bench));
        Assert.Equal(trail, bench.Panel.Nav.Trail.Count);

        var at = RightClick(bench, Hardpoint);
        Assert.True(IsOpen(bench));
        bench.Window.MouseWheel(at + new Point(20, 20), new Vector(0, -1));
        Dispatcher.UIThread.RunJobs();
        Assert.False(IsOpen(bench));

        var menu = Menu(bench);
        RightClick(bench, Hardpoint);
        Assert.True(menu.IsVisible);
        bench.Panel.Nav.Show(OnFootMode.Root);
        Dispatcher.UIThread.RunJobs();
        Assert.False(menu.IsVisible);

        bench.Window.Close();
    }

    [AvaloniaFact]
    public void NearTheRightEdgeItOpensToTheLeftOfThePointer()
    {
        var bench = OnTheShip();
        var at = At(bench, Hardpoint, -6);

        RightClick(bench, at);

        var corner = Menu(bench).TranslatePoint(default, bench.Window)!.Value;
        Assert.Equal(at.X, corner.X + Menu(bench).Bounds.Width, 0.5);

        bench.Window.Close();
    }

    [AvaloniaFact]
    public void AnOpenMenuFollowsAPlanChangedElsewhere()
    {
        var bench = OnTheShip();

        RightClick(bench, Hardpoint);
        bench.Ships.Plan(Build(bench).Id, Engineered);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal([LoadoutPages.ChangePlan, LoadoutPages.RemoveEngineering, LoadoutPages.RemoveModule, LoadoutPages.ClearPlan], Lines(bench));

        bench.Window.Close();
    }

    [AvaloniaFact]
    public void ASuitsRowLeavesTheEngineeringOut()
    {
        var bench = SlotBench.Open();

        bench.OpenSuit();
        RightClick(bench, "MOD 1");

        Assert.Equal([LoadoutPages.PlanSlot, "-" + LoadoutPages.ClearPlan, LoadoutPages.NoPlanReason], Lines(bench));

        bench.Window.Close();
    }

    [AvaloniaFact]
    public void TheHeadsetAndTheMiniPanelDrawNoMenu()
    {
        var bench = OnTheShip(Engineered);

        bench.Panel.Classes.Add("headset");
        RightClick(bench, Hardpoint);
        Assert.False(IsOpen(bench));

        bench.Panel.Classes.Remove("headset");
        RightClick(bench, Hardpoint);
        Assert.True(IsOpen(bench));

        bench.Panel.Mode = PanelMode.Mini;
        Dispatcher.UIThread.RunJobs();
        Assert.DoesNotContain(
            bench.Panel.GetVisualDescendants().OfType<Border>(),
            border => AutomationProperties.GetName(border) == ItemPage.MenuName && border.IsVisible);

        bench.Window.Close();
    }

    [AvaloniaFact]
    public void TheSlotPageHasTheSameActions()
    {
        var bench = OnTheShip(Engineered);

        bench.OpenASlot(Hardpoint);
        Assert.Equal([LoadoutPages.ChangePlan, LoadoutPages.RemoveEngineering, LoadoutPages.RemoveModule, LoadoutPages.ClearPlan], SlotPresses(bench));

        bench.Panel.GetVisualDescendants().OfType<Button>()
            .Single(button => button.Content as string == LoadoutPages.RemoveEngineering)
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Assert.False(Build(bench).For(Slot)!.HasEngineering);
        Assert.Equal([LoadoutPages.ChangePlan, LoadoutPages.RemoveModule, LoadoutPages.ClearPlan], SlotPresses(bench));

        bench.Window.Close();
    }

    [AvaloniaFact]
    public void EveryRowLabelFitsTheMenu()
    {
        new ThemeManager(Application.Current!, NullLogger<ThemeManager>.Instance).Apply(ThemeCatalog.Elite);
        Application.Current!.Styles.Add(new StyleInclude((Uri?)null) { Source = new Uri("avares://d47/Theming/ControlKitTheme.axaml") });

        var bench = OnTheShip(Engineered);
        bench.Window.Background = (IBrush)Application.Current!.Resources[ThemeManager.BgKey]!;

        RightClick(bench, Hardpoint);
        Capture(bench, "slot-menu-planned.png");

        var labels = Menu(bench).GetVisualDescendants().OfType<Button>().Select(row => (TextBlock)row.Content!).ToList();

        Assert.Equal(4, labels.Count);
        Assert.All(labels, label => Assert.False(label.TextLayout.TextLines[0].HasCollapsed));

        bench.Ships.Clear(Build(bench).Id, Slot);
        Dispatcher.UIThread.RunJobs();
        Assert.True(IsOpen(bench));
        Capture(bench, "slot-menu-unplanned.png");

        bench.Window.Close();
    }

    private static void Capture(SlotBench bench, string name)
    {
        using var frame = bench.Window.CaptureRenderedFrame()!;
        frame.SaveCapture(name);
    }
}
