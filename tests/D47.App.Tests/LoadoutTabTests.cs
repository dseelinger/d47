using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D47.App.Panel;
using D47.Core.Checklists;
using D47.Core.Interface;
using D47.Core.Journal;
using D47.Core.Ships;
using D47.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.App.Tests;

/// <summary>The Loadout tab: Fleet, then a ship, then a slot.</summary>
[Collection(nameof(ShipArtCollection))]
public class LoadoutTabTests
{
    private sealed record Surface(
        Window Window,
        PanelView Panel,
        ShipPlanService Ships,
        ChecklistService Checklists,
        Sitting In,
        D47.Core.Capabilities.Builtin.RecordingClipboard Clipboard)
    {
        /// <summary>The Commander gets into a ship, as the journal would say so.</summary>
        public void Board(CommanderGameState state) => In.State = state;
    }

    /// <summary>What the panel reads the game state through, so a test can move it after the page is
    /// open.</summary>
    private sealed class Sitting
    {
        public CommanderGameState? State { get; set; }
    }

    private static Surface Open(bool flying = true, bool checklist = false, bool engineered = false)
    {
        var root = TestSurface.MemoryFolder("d47-loadout-tests");

        var checklists = TestSurface.Checklists(root);

        var sitting = new Sitting { State = flying ? Flying(engineered) : null };
        var ships = TestSurface.ShipPlans(checklists, root, () => sitting.State);

        var panel = new PanelView { DataContext = new PanelViewModel() };
        var clipboard = new D47.Core.Capabilities.Builtin.RecordingClipboard();

        panel.EnableCopy(clipboard);
        panel.EnableLoadout(ships, checklists, () => sitting.State);

        // A second tab, for the tests that need somewhere to go and come back from.
        if (checklist)
        {
            panel.EnableChecklist(checklists);
        }

        var window = new Window { Content = panel, Width = 1180, Height = 700 };
        window.Show();

        panel.Nav.Show(PanelTabNames.AssetsRoot);
        Dispatcher.UIThread.RunJobs();

        return new Surface(window, panel, ships, checklists, sitting, clipboard);
    }

    private static CommanderGameState Flying(bool engineered = false)
    {
        var store = new GameStateStore();

        foreach (var line in new[]
                 {
                     """{"timestamp":"2026-08-18T09:00:00Z","event":"Commander","FID":"F1","Name":"Jameson"}""",
                     """{"timestamp":"2026-08-18T09:00:00Z","event":"StoredShips","StarSystem":"Shinrarta Dezhra","StationName":"Jameson Memorial","ShipsHere":[{"ShipID":7,"ShipType":"anaconda","ShipType_Localised":"Anaconda","Name":"Big Slow","Value":150000000}],"ShipsRemote":[]}""",
                     """{"timestamp":"2026-08-18T09:00:00Z","event":"EngineerProgress","Engineers":[{"Engineer":"Felicity Farseer","EngineerID":300100,"Progress":"Unlocked","Rank":5}]}""",
                     """{"timestamp":"2026-08-18T09:00:00Z","event":"Loadout","Ship":"python","ShipID":12,"ShipName":"Bad Idea","ShipIdent":"BI-01","MaxJumpRange":34.25,"CargoCapacity":128,"UnladenMass":350.5,"HullValue":55000000,"ModulesValue":45000000,"Rebuy":5000000,"HullHealth":0.87,"Modules":[{"Slot":"MainEngines","Item":"int_engine_size5_class5","On":true,"Priority":0,"Health":1.0},{"Slot":"LifeSupport","Item":"int_lifesupport_size4_class2","On":true,"Priority":0,"Health":1.0},{"Slot":"Radar","Item":"int_sensors_size6_class2","On":true,"Priority":0,"Health":1.0},{"Slot":"LargeHardpoint1","Item":"hpt_pulselaser_gimbal_large","On":true,"Priority":0,"Health":1.0ENGINEERING},{"Slot":"PaintJob","Item":"paintjob_python_metallic_gold","On":true,"Priority":0,"Health":1.0},{"Slot":"VesselVoice","Item":"voicepack_verity","On":true,"Priority":0,"Health":1.0},{"Slot":"PlanetaryApproachSuite","Item":"int_planetapproachsuite_advanced","On":true,"Priority":0,"Health":1.0}]}""",
                 })
        {
            // A rolled module where the test asks for one, so the mark that says "this has been engineered"
            // has something to be drawn against.
            var written = line.Replace(
                "ENGINEERING",
                engineered
                    ? ""","Engineering":{"BlueprintName":"Weapon_LongRange","Level":5,"Quality":0.9,"Engineer":"Felicity Farseer"}"""
                    : string.Empty,
                StringComparison.Ordinal);

            Assert.True(JournalEvent.TryParse(written, NullLogger.Instance, out var parsed));
            store.Apply(parsed!);
        }

        return store.Active!;
    }

    private static IReadOnlyList<string> Text(PanelView panel) =>
        [.. panel.GetVisualDescendants().OfType<TextBlock>().Select(block => block.Text ?? Said(block))];

    private static string Said(TextBlock block) =>
        string.Concat((block.Inlines ?? []).Select(inline => inline switch
        {
            Avalonia.Controls.Documents.Run run => run.Text,
            Avalonia.Controls.Documents.InlineUIContainer { Child: Decorator { Child: Button { Content: Border { Child: TextBlock name } } } } => name.Text,
            _ => string.Empty,
        }));

    private static Control Modal(PanelView panel) =>
        panel.GetControl<Border>("ModalPane");

    private static IReadOnlyList<string> Offered(PanelView panel) =>
        [.. Modal(panel).GetVisualDescendants().OfType<TextBlock>()
            .Select(block => block.Text ?? string.Empty)];

    private static Button Pick(PanelView panel, string label) =>
        Modal(panel).GetVisualDescendants().OfType<Button>()
            .First(button => button.GetVisualDescendants().OfType<TextBlock>()
                .Any(text => text.Text == label));

    private static Button Press(PanelView panel, string label) =>
        panel.GetVisualDescendants().OfType<Button>()
            .First(button => button.GetVisualDescendants().OfType<TextBlock>()
                .Any(text => text.Text is { } said && said.Contains(label, StringComparison.Ordinal)));

    /// <summary>The ctrl-drag as it really arrives: pressed on one row, moved over another, and released on the row it was pressed on, because the pointer is captured there.</summary>
    private static void CtrlDrag(PanelView panel, Button from, Button to)
    {
        var pointer = new Pointer(1, PointerType.Mouse, isPrimary: true);
        var over = Centre(panel, to);

        from.RaiseEvent(new PointerPressedEventArgs(
            from,
            pointer,
            panel,
            Centre(panel, from),
            0,
            new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed),
            KeyModifiers.Control));

        from.RaiseEvent(new PointerEventArgs(
            InputElement.PointerMovedEvent,
            from,
            pointer,
            panel,
            over,
            0,
            new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.Other),
            KeyModifiers.Control));

        from.RaiseEvent(new PointerReleasedEventArgs(
            from,
            pointer,
            panel,
            over,
            0,
            new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.LeftButtonReleased),
            KeyModifiers.Control,
            MouseButton.Left));

        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>The middle of a control, in another visual's coordinates.</summary>
    private static Point Centre(Visual within, Control control) =>
        control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), within)
        ?? throw new InvalidOperationException("That control is not in the same visual tree.");

    /// <summary>A row by what it is called.</summary>
    private static Button Row(PanelView panel, string label) =>
        panel.GetVisualDescendants().OfType<Button>()
            .First(button => AutomationProperties.GetName(button) == label
                             || button.GetVisualDescendants().OfType<TextBlock>()
                                 .Any(text => text.Text == label));

    /// <summary>The crumb the ship page opens for one slot of a build: the slot row's key under the slot prefix.</summary>
    private static NavCrumb Slot(string buildId, string slot) => new($"{LoadoutPages.SlotPrefix}{buildId}|{slot}", slot);

    /// <summary>Commander › Assets arrives when the host furnishes it, on both surfaces.</summary>
    [AvaloniaFact]
    public void TheTabIsThereOnceTheHostGivesIt()
    {
        var panel = new PanelView { DataContext = new PanelViewModel() };

        Assert.False(panel.FindControl<Control>("CommanderTab")!.IsVisible);
        Assert.DoesNotContain(panel.Nav.Roots(PanelTab.Commander), root => root.Key == PanelTabNames.AssetsRoot);

        var surface = Open();

        Assert.True(surface.Panel.FindControl<Control>("CommanderTab")!.IsVisible);
        Assert.Contains(surface.Panel.Nav.Roots(PanelTab.Commander), root => root.Key == PanelTabNames.AssetsRoot);

        surface.Window.Close();
    }

    /// <summary>
    /// The fleet is a root rather than a level, and it earns being landed on by answering where each
    /// ship is before anything is drilled.
    /// </summary>
    [AvaloniaFact]
    public void TheFleetOpensOnWhereEachShipIs()
    {
        var surface = Open();

        Assert.True(surface.Panel.Nav.AtPage);
        Assert.Equal("Ships", surface.Panel.Nav.Trail[^1].Word);

        var shown = Text(surface.Panel);

        // The name upper case on its own line, and the hull on its own line beneath it (#278).
        Assert.Contains("BAD IDEA", shown);
        Assert.Contains("Python", shown);
        Assert.Contains("CURRENT SHIP", shown);
        Assert.DoesNotContain(shown, line => line.Contains("flying", StringComparison.Ordinal));

        surface.Window.Close();
    }

    /// <summary>
    /// A hull the Commander does not own appears in the list and says it is not bought yet — acquiring
    /// it is the plan's first step rather than a precondition sitting outside it.
    /// </summary>
    [AvaloniaFact]
    public void AHullYouDoNotOwnSaysSo()
    {
        var surface = Open();

        surface.Ships.Intend("Anaconda");
        Dispatcher.UIThread.RunJobs();

        var shown = Text(surface.Panel);

        Assert.Contains("Anaconda", shown);
        Assert.Contains(shown, line => line.Contains("not bought yet", StringComparison.Ordinal));

        surface.Window.Close();
    }

    [AvaloniaFact]
    public void ATabThatHasBeenLeftStillDrills()
    {
        var surface = Open(checklist: true);

        // The name upper case, and the hull on its own line beneath it (#278).
        Assert.Contains("BAD IDEA", Text(surface.Panel));

        surface.Panel.Tab = PanelTab.Commander;
        Dispatcher.UIThread.RunJobs();

        surface.Panel.Nav.Show(PanelTabNames.AssetsRoot);
        Dispatcher.UIThread.RunJobs();

        Row(surface.Panel, "Bad Idea (Python)").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        // The ship's slot index, which only exists if the pane followed the click.
        Assert.NotNull(Row(surface.Panel, "Thrusters"));

        surface.Window.Close();
    }

    /// <summary>Fleet, then the ship, then the slot — one stack, with the breadcrumb behind it.</summary>
    [AvaloniaFact]
    public void DrillingGoesFleetThenShipThenSlot()
    {
        var surface = Open();

        Row(surface.Panel, "Bad Idea (Python)").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(["Assets", "Ships", "Bad Idea"], surface.Panel.Nav.Trail.Select(crumb => crumb.Word));

        // The slot index: one line each, for every slot the hull has rather than only the ones the journal
        // mentioned, and said in words rather than in Frontier's spelling.
        Row(surface.Panel, "Thrusters").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(
            ["Assets", "Ships", "Bad Idea", "Thrusters"],
            surface.Panel.Nav.Trail.Select(crumb => crumb.Word));

        surface.Window.Close();
    }

    /// <summary>
    /// Fitted and planned are two blocks and never one merged line, because a plan is a second thing
    /// the Commander wants rather than an edit to the truth.
    /// </summary>
    [AvaloniaFact]
    public void FittedAndPlannedAreTwoBlocks()
    {
        var surface = Open();

        var build = surface.Ships.BuildFor(12, "python", "Bad Idea");

        surface.Ships.Plan(
            build.Id, new SlotPlan("MainEngines", "Dirty Drive Tuning", 5));

        surface.Panel.Nav.GoTo(
            LoadoutPages.Ship(surface.Ships.Fleet()[0]),
            Slot(build.Id, "MainEngines"));

        Dispatcher.UIThread.RunJobs();

        var shown = Text(surface.Panel);

        Assert.Contains("FITTED", shown);
        Assert.Contains("PLANNED", shown);

        // What is actually there, and what is wanted, each on its own.
        Assert.Contains(shown, line => line.Contains("Engine", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(shown, line => line.Contains("Dirty Drive Tuning", StringComparison.Ordinal));

        // And the cost of this plan, on this slot, with held and needed both.
        Assert.Contains("WHAT IT COSTS", shown);

        surface.Window.Close();
    }

    /// <summary>
    /// A plan carries the journal's verdict and no tick: a derived item's progress is a diff
    /// against live state, and a tick would be undone or left standing and lying by the next read.
    /// </summary>
    [AvaloniaFact]
    public void APlanCarriesAVerdictAndNoTick()
    {
        var surface = Open();

        var build = surface.Ships.BuildFor(12, "python", "Bad Idea");

        surface.Ships.Plan(build.Id, new SlotPlan("MainEngines", "Dirty Drive Tuning", 5));

        surface.Panel.Nav.GoTo(
            LoadoutPages.Ship(surface.Ships.Fleet()[0]),
            Slot(build.Id, "MainEngines"));

        Dispatcher.UIThread.RunJobs();

        Assert.Empty(Ticks.On(surface.Panel));

        // The engines are fitted and unengineered, so the verdict is that it is not done - said, rather than
        // left blank.
        Assert.Contains(
            Text(surface.Panel),
            line => line.Contains("no engineering", StringComparison.OrdinalIgnoreCase)
                    || line.Contains("not", StringComparison.OrdinalIgnoreCase));

        surface.Window.Close();
    }

    /// <summary>
    /// A ship the Commander is not flying reports no modules at all, and the page says so rather than
    /// showing a blank that implies disagreement.
    /// </summary>
    [AvaloniaFact]
    public void AShipYouAreNotFlyingSaysNothingCanBeSaid()
    {
        var surface = Open(flying: false);

        var build = surface.Ships.Intend("Python")!;

        surface.Ships.Plan(build.Id, new SlotPlan("MainEngines", "Dirty Drive Tuning", 5));

        surface.Panel.Nav.GoTo(
            new NavCrumb(LoadoutPages.ShipPrefix + build.Id, "Python"),
            Slot(build.Id, "MainEngines"));

        Dispatcher.UIThread.RunJobs();

        Assert.Contains(
            Text(surface.Panel),
            line => line.Contains("sitting in", StringComparison.Ordinal));

        surface.Window.Close();
    }

    /// <summary>
    /// The ray points and the voice edits, so every page carries the phrase for what it is showing — a
    /// page that offers no phrase is one whose faster half is invisible.
    /// </summary>
    [AvaloniaFact]
    public void EveryPageCarriesItsSayLine()
    {
        var surface = Open();

        Assert.Contains(Text(surface.Panel), line => line.StartsWith("Say:", StringComparison.Ordinal));

        Row(surface.Panel, "Bad Idea (Python)").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Assert.Contains(Text(surface.Panel), line => line.StartsWith("Say:", StringComparison.Ordinal));

        surface.Window.Close();
    }

    /// <summary>
    /// Promoting from the ship page proposes rather than writing, which is the trust boundary the whole
    /// phase turns on: the plan owns what, the checklist owns when.
    /// </summary>
    [AvaloniaFact]
    public void PromotingFromThePagePutsItOnTheChecklist()
    {
        var surface = Open();

        var build = surface.Ships.BuildFor(12, "python", "Bad Idea");

        surface.Ships.Plan(build.Id, new SlotPlan("MainEngines", "Dirty Drive Tuning", 5));

        surface.Panel.Nav.Drill(LoadoutPages.Ship(surface.Ships.Fleet()[0]));
        Dispatcher.UIThread.RunJobs();

        Row(surface.Panel, "Put this build on my checklist")
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

        Dispatcher.UIThread.RunJobs();

        // The button's own words are the contract.
        Assert.NotEmpty(surface.Checklists.Document.Items);
        Assert.Empty(surface.Checklists.Proposals.Pending);

        surface.Window.Close();
    }

    /// <summary>The page at the size the headset renders it, for a human to look at.</summary>
    [AvaloniaFact]
    [Trait("Category", "Integration")]
    public void TheLoadoutTabRendersToACapture()
    {
        using var art = AppLook.HullArt();

        var surface = Open();

        var build = surface.Ships.BuildFor(12, "python", "Bad Idea");

        surface.Ships.Plan(build.Id, new SlotPlan("MainEngines", "Dirty Drive Tuning", 5));
        surface.Ships.Intend("Anaconda");

        surface.Window.Width = 1024;
        surface.Window.Height = 640;

        Dispatcher.UIThread.RunJobs();

        surface.Window.CaptureRenderedFrame()!.SaveCapture("loadout-fleet.png");

        surface.Window.Close();
    }

    /// <summary> The module list is the outfitting screen's four blocks, in its order. </summary>
    [AvaloniaFact]
    public void TheModuleListIsGroupedTheWayOutfittingIs()
    {
        var surface = Open();

        Row(surface.Panel, "Bad Idea (Python)").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        var shown = Text(surface.Panel).ToList();

        foreach (var heading in new[]
                 {
                     "HARDPOINTS", "UTILITY MOUNTS", "CORE INTERNAL", "OPTIONAL INTERNAL",
                 })
        {
            Assert.Contains(heading, shown);
        }

        // In that order, and the utility mounts under their own heading rather than among the hardpoints —
        // which is where the journal's name for them would have put them.
        Assert.True(shown.IndexOf("HARDPOINTS") < shown.IndexOf("UTILITY MOUNTS"));
        Assert.True(shown.IndexOf("UTILITY MOUNTS") < shown.IndexOf("CORE INTERNAL"));
        Assert.True(shown.IndexOf("CORE INTERNAL") < shown.IndexOf("OPTIONAL INTERNAL"));

        // A utility mount is drawn under its own heading.
        var mounts = surface.Panel.GetVisualDescendants().OfType<TextBlock>()
            .First(block => block.Text == "UTILITY MOUNTS");

        Assert.True(
            Row(surface.Panel, "Utility Mount 1").TranslatePoint(default, surface.Panel)!.Value.Y
            > mounts.TranslatePoint(default, surface.Panel)!.Value.Y,
            "a utility mount is drawn under Utility Mounts");

        surface.Window.Close();
    }

    [AvaloniaFact]
    public void AnEmptySlotIsStillASlot()
    {
        var surface = Open();

        Row(surface.Panel, "Bad Idea (Python)").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        var shown = Text(surface.Panel).ToList();

        // A Python has three large hardpoints and two medium; one of them is fitted.
        Assert.NotNull(Row(surface.Panel, "Large Hardpoint 1"));
        Assert.NotNull(Row(surface.Panel, "Large Hardpoint 2"));
        Assert.NotNull(Row(surface.Panel, "Medium Hardpoint 1"));

        // And the empty ones say so, rather than carrying a blank that reads as d47 having nothing to say
        // about them.
        Assert.Contains("empty", shown);

        // The size leads the row, and a Python's large hardpoints are size 3.
        Assert.Contains("3", shown);

        surface.Window.Close();
    }

    [AvaloniaFact]
    public void NothingCosmeticReachesTheModuleList()
    {
        var surface = Open();

        Row(surface.Panel, "Bad Idea (Python)").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        var shown = string.Join("\n", Text(surface.Panel));

        Assert.DoesNotContain("PaintJob", shown, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("paintjob", shown, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("VesselVoice", shown, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("voicepack", shown, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("PlanetaryApproachSuite", shown, StringComparison.OrdinalIgnoreCase);

        surface.Window.Close();
    }

 /// <summary>A module is named the way the outfitting screen names it.</summary>
    [AvaloniaFact]
    public void AFittedModuleIsNamedRatherThanSpelt()
    {
        var surface = Open();

        Row(surface.Panel, "Bad Idea (Python)").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        var shown = Text(surface.Panel).ToList();
        var joined = string.Join("\n", shown);

        // The slot itself is already named Thrusters, so the module cell does not repeat the word.
        Assert.Contains("Thrusters", shown);
        Assert.Contains("5A", shown);
        Assert.Contains("3E Pulse Laser, gimballed", shown);

        Assert.DoesNotContain("int_engine", joined, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("int engine", joined, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("class5", joined, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("class 5", joined, StringComparison.OrdinalIgnoreCase);

        surface.Window.Close();
    }

    [AvaloniaFact]
    public void CtrlDraggingASlotPlanCopiesItToAnotherSlot()
    {
        var surface = Open();

        var build = surface.Ships.BuildFor(12, "python", "Bad Idea");

        surface.Ships.Plan(build.Id, new SlotPlan("LargeHardpoint2", "Lightweight Mount", 5));
        Dispatcher.UIThread.RunJobs();

        Row(surface.Panel, "Bad Idea (Python)").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        var from = Row(surface.Panel, "Large Hardpoint 2");
        var to = Row(surface.Panel, "Large Hardpoint 1");

        CtrlDrag(surface.Panel, from, to);

        var slots = surface.Ships.Store.Builds.SelectMany(each => each.Slots).ToList();

        Assert.Equal("Lightweight Mount", slots.Single(slot => slot.Slot == "LargeHardpoint1").Blueprint);

        // A copy rather than a move: the slot it came from still has its plan.
        Assert.Equal("Lightweight Mount", slots.Single(slot => slot.Slot == "LargeHardpoint2").Blueprint);

        surface.Window.Close();
    }

    [AvaloniaFact]
    public void ADragThatIsTurnedDownSaysWhy()
    {
        var surface = Open();

        Row(surface.Panel, "Bad Idea (Python)").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        // Fitted with a pulse laser and planned with nothing.
        var from = Row(surface.Panel, "Large Hardpoint 1");
        var to = Row(surface.Panel, "Large Hardpoint 2");

        CtrlDrag(surface.Panel, from, to);

        var shown = Text(surface.Panel);

        Assert.Contains(shown, line => line.Contains("Nothing is planned in LargeHardpoint1", StringComparison.Ordinal));

        // And it says what to do about it, rather than only that it declined.
        Assert.Contains(shown, line => line.Contains("Plan that slot first", StringComparison.Ordinal));

        surface.Window.Close();
    }

    /// <summary>
 /// A ship page open while the journal moves under it follows along.
    /// </summary>
    [AvaloniaFact]
    public void ASwapUnderAnOpenPageIsFollowed()
    {
        var surface = Open();

        // The parked one.
        Row(surface.Panel, "Big Slow (Anaconda)").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Assert.Contains("Use ship to refresh", Text(surface.Panel));

        surface.Board(Boarded("anaconda", 7));
        surface.Panel.TickLoadout();
        Dispatcher.UIThread.RunJobs();

        // The same page, still open, now answering from the ship underneath the Commander.
        Assert.DoesNotContain("Use ship to refresh", Text(surface.Panel));
        Assert.Contains("empty", Text(surface.Panel));

        surface.Window.Close();
    }

    private static IReadOnlyList<string?> CardNames(PanelView panel) =>
        [.. panel.GetVisualDescendants().OfType<Button>().Select(AutomationProperties.GetName)];

    [AvaloniaFact]
    public void AShipStoredUnderAnOpenFleetPageAppears()
    {
        var surface = Open();

        // The first tick records what it sees; only a later change can redraw the page.
        surface.Panel.TickLoadout();
        Dispatcher.UIThread.RunJobs();

        Assert.DoesNotContain(CardNames(surface.Panel), name => name is not null && name.StartsWith("Late Arrival (", StringComparison.Ordinal));

        var stored = """{"timestamp":"2026-08-18T11:00:00Z","event":"StoredShips","StarSystem":"Shinrarta Dezhra","StationName":"Jameson Memorial","ShipsHere":[{"ShipID":7,"ShipType":"anaconda","ShipType_Localised":"Anaconda","Name":"Big Slow","Value":150000000},{"ShipID":9,"ShipType":"cobramkiii","ShipType_Localised":"Cobra Mk III","Name":"Late Arrival","Value":1000000}],"ShipsRemote":[]}""";

        Assert.True(JournalEvent.TryParse(stored, NullLogger.Instance, out var parsed));
        surface.In.State!.Apply(parsed!);

        Assert.True(surface.Panel.TickLoadout());
        Dispatcher.UIThread.RunJobs();

        Assert.Contains(CardNames(surface.Panel), name => name is not null && name.StartsWith("Late Arrival (", StringComparison.Ordinal));

        surface.Window.Close();
    }

    /// <summary>The Commander in a different ship of the fleet, with that ship's loadout read.</summary>
    private static CommanderGameState Boarded(string hull, int shipId)
    {
        var store = new GameStateStore();

        foreach (var line in new[]
                 {
                     """{"timestamp":"2026-08-18T09:00:00Z","event":"Commander","FID":"F1","Name":"Jameson"}""",
                     """{"timestamp":"2026-08-18T09:00:00Z","event":"StoredShips","StarSystem":"Shinrarta Dezhra","StationName":"Jameson Memorial","ShipsHere":[{"ShipID":7,"ShipType":"anaconda","ShipType_Localised":"Anaconda","Name":"Big Slow","Value":150000000}],"ShipsRemote":[]}""",
                     $$"""{"timestamp":"2026-08-18T10:00:00Z","event":"Loadout","Ship":"{{hull}}","ShipID":{{shipId}},"ShipName":"Big Slow","Modules":[{"Slot":"MainEngines","Item":"int_engine_size6_class5","On":true,"Priority":0,"Health":1.0}]}""",
                 })
        {
            Assert.True(JournalEvent.TryParse(line, NullLogger.Instance, out var parsed));
            store.Apply(parsed!);
        }

        return store.Active!;
    }

    /// <summary>
 /// The gear sits after the module name rather than in front of it.
    /// </summary>
    [AvaloniaFact]
    public void TheGearFollowsTheModuleNameAndTheDotDoesNot()
    {
        var surface = Open(engineered: true);

        Row(surface.Panel, "Bad Idea (Python)").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        // The gear follows the *module's* name now, not the slot's — the row leads with the size and the
        // module, so the module is what the mark belongs to.
        var label = surface.Panel.GetVisualDescendants().OfType<TextBlock>()
            .First(block => block.Inlines is { Count: > 0 } inlines
                && inlines[0] is Run named
                && named.Text is { } said
                && said.StartsWith("3E Pulse Laser", StringComparison.Ordinal));

        // The name, then the mark, in that order and in one block.
        Assert.Equal(" ⚙", ((Run)label.Inlines![1]).Text);

        // And it is not a glyph of its own anywhere on the row: the gear travels with the last word of the
        // name rather than sitting in a column.
        var row = label.GetVisualAncestors().OfType<Button>().First();

        Assert.DoesNotContain(
            row.GetVisualDescendants().OfType<TextBlock>(),
            block => block.Text == "⚙");

        surface.Window.Close();
    }

    [AvaloniaFact]
    public void KeepingWhatIsFittedListsThatModulesRolls()
    {
        var surface = Open();

        Row(surface.Panel, "Bad Idea (Python)").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        // The one with the gimballed large pulse laser in it.
        Row(surface.Panel, "Large Hardpoint 1").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Press(surface.Panel, "Plan this slot").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        // The row names what is in the slot, which is the whole reason the question below has an answer to
        // fall back on.
        Assert.Contains(Offered(surface.Panel), line => line.StartsWith("Keep the 3E Pulse Laser", StringComparison.Ordinal));

        Modal(surface.Panel).GetVisualDescendants().OfType<Button>()
            .First(button => button.GetVisualDescendants().OfType<TextBlock>()
                .Any(text => text.Text?.StartsWith("Keep the 3E Pulse Laser", StringComparison.Ordinal) == true))
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

        Dispatcher.UIThread.RunJobs();

        var rolls = Offered(surface.Panel);

        Assert.Contains("Focused Weapon", rolls);
        Assert.Contains("Long Range Weapon", rolls);

        // The reported symptom.
        Assert.DoesNotContain("Ammo Capacity", rolls);

        // It also says what it is asking about, which the fallback could not.
        Assert.Contains(rolls, line => line.Contains("Pulse Laser", StringComparison.Ordinal));

        surface.Window.Close();
    }

    /// <summary>Anaconda, Utility Mount 5 to Utility Mount 6.</summary>
    [AvaloniaFact]
    public void CtrlDraggingCopiesBetweenUtilityMounts()
    {
        var surface = Open();

        var build = surface.Ships.BuildFor(7, "anaconda", "Big Slow");

        surface.Ships.Plan(
            build.Id,
            new SlotPlan("TinyHardpoint5", "Heavy Duty", 5) { Experimental = "Super Capacitor" });

        Dispatcher.UIThread.RunJobs();

        Row(surface.Panel, "Big Slow (Anaconda)").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        var from = Row(surface.Panel, "Utility Mount 5");
        var to = Row(surface.Panel, "Utility Mount 6");

        CtrlDrag(surface.Panel, from, to);

        var copied = surface.Ships.Store.Builds
            .SelectMany(each => each.Slots)
            .SingleOrDefault(slot => slot.Slot == "TinyHardpoint6");

        Assert.NotNull(copied);
        Assert.Equal("Heavy Duty", copied.Blueprint);
        Assert.Equal("Super Capacitor", copied.Experimental);

        surface.Window.Close();
    }

    [AvaloniaFact]
    public void KeepingWhatIsFittedStillAsksAboutTheExperimentalEffect()
    {
        var surface = Open();

        Row(surface.Panel, "Bad Idea (Python)").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Row(surface.Panel, "Large Hardpoint 1").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Press(surface.Panel, "Plan this slot").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Modal(surface.Panel).GetVisualDescendants().OfType<Button>()
            .First(button => button.GetVisualDescendants().OfType<TextBlock>()
                .Any(text => text.Text?.StartsWith("Keep the 3E Pulse Laser", StringComparison.Ordinal) == true))
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

        Dispatcher.UIThread.RunJobs();

        // The roll, which worked before this fix and must go on working.
        Pick(surface.Panel, "Long Range Weapon").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        // The step that was skipped.
        var effects = Offered(surface.Panel);

        Assert.Contains("No effect", effects);

        // A pulse laser's own, from the shipped table.
        Assert.Contains("Thermal Shock", effects);
        Assert.Contains("Scramble Spectrum", effects);

        // And not one belonging to something else.
        Assert.DoesNotContain("Ammo Capacity", effects);

        surface.Window.Close();
    }

    /// <summary> Planning a slot offers the valid choices for it, and never asks for a spelling. </summary>
    [AvaloniaFact]
    public void PlanningASlotOffersWhatFitsIt()
    {
        var surface = Open();

        Row(surface.Panel, "Bad Idea (Python)").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Row(surface.Panel, "Large Hardpoint 2").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Press(surface.Panel, "Plan this slot").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        var offered = Offered(surface.Panel);

        // A large hardpoint takes weapons, and it says which slot it is choosing for.
        Assert.Contains("Pulse Laser", offered);
        Assert.Contains("Plasma Accelerator", offered);
        Assert.Contains(offered, line => line.Contains("Large Hardpoint 2", StringComparison.Ordinal));

        // And nothing that goes somewhere else: a shield generator is an optional internal and a shield
        // booster is a utility mount.
        Assert.DoesNotContain("Shield Generator", offered);
        Assert.DoesNotContain("Shield Booster", offered);

        // And nothing twice.
        var names = offered.Where(line => line.Length > 0).ToList();

        Assert.Equal(
            names.Distinct(StringComparer.OrdinalIgnoreCase).Count(),
            names.Distinct(StringComparer.Ordinal).Count());

        Pick(surface.Panel, "Pulse Laser").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        // Then which one of it, in the words a Commander uses rather than the code the outfitting screen
 // files it under.
        var variants = Offered(surface.Panel);

        Assert.Contains("LARGE, GIMBALLED", variants);
        Assert.Contains("SMALL, FIXED", variants);
        Assert.Contains("0.92 MW", variants);
        Assert.Contains("140,600 cr", variants);

        // Nothing bigger than the slot, and the decline is still a real plan.
        Assert.DoesNotContain("HUGE, FIXED", variants);
        Assert.Contains("Any Pulse Laser — I do not mind which", variants);

        // **And it never claims the size or the mount is irrelevant**.
        Assert.DoesNotContain(variants, said => said.Contains("do not matter", StringComparison.Ordinal));

        Pick(surface.Panel, "LARGE, GIMBALLED").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        // Then the rolls that apply to a pulse laser, rather than every blueprint in the game.
        var rolls = Offered(surface.Panel);

        Assert.Contains("Lightweight Mount", rolls);
        Assert.DoesNotContain("Increased FSD Range", rolls);

        Pick(surface.Panel, "Lightweight Mount").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

 // **No grade page at all**.
        var grades = Text(surface.Panel).ToList();

        Assert.DoesNotContain("Grade 5", grades);
        Assert.DoesNotContain("Any grade", grades);

 // And then the experimental effects a pulse laser supports.
        var effects = Offered(surface.Panel);

        Assert.Contains("Concordant Sequence", effects);
        Assert.Contains("No effect", effects);

        Pick(surface.Panel, "No effect").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        var plan = surface.Ships.Store.Builds
            .SelectMany(build => build.Slots)
            .Single(slot => slot.Slot == "LargeHardpoint2");

        Assert.Equal("Pulse Laser", plan.Module);
        Assert.Equal("hpt_pulselaser_gimbal_large", plan.Variant);
        Assert.Equal("Lightweight Mount", plan.Blueprint);
        Assert.Equal(5, plan.Grade);
        Assert.Null(plan.Experimental);

        surface.Window.Close();
    }

    [AvaloniaFact]
    public void TheGradeReadsLastAndTheStepperFollowsIt()
    {
        var surface = Open();

        Row(surface.Panel, "Bad Idea (Python)").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Row(surface.Panel, "Large Hardpoint 2").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Press(surface.Panel, "Plan this slot").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        foreach (var choice in new[] { "Pulse Laser", "LARGE, GIMBALLED", "Lightweight Mount", "No effect" })
        {
            Pick(surface.Panel, choice).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
        }

        var line = surface.Panel.GetVisualDescendants().OfType<StackPanel>()
            .First(panel => panel.Children.OfType<TextBlock>()
                .Any(block => block.Text == "Grade 5"));

        var order = line.Children.ToList();

        // The sentence, then the grade, then the two arrows — in that order and nothing between.
        var said = Assert.IsAssignableFrom<TextBlock>(order[0]);

        var sentence = said.Text ?? said.Inlines?.Text ?? string.Empty;

        Assert.Contains("Lightweight Mount", sentence, StringComparison.Ordinal);
        Assert.DoesNotContain("grade 5", sentence, StringComparison.Ordinal);

        Assert.Equal("Grade 5", Assert.IsType<TextBlock>(order[1]).Text);
        Assert.Equal("▲", Assert.IsType<Button>(order[2]).Content);
        Assert.Equal("▼", Assert.IsType<Button>(order[3]).Content);

        surface.Window.Close();
    }

 /// <summary>The chooser narrows as the Commander types.</summary>
    [AvaloniaFact]
    public void TheChooserNarrowsAsYouType()
    {
        var surface = Open();

        Row(surface.Panel, "Bad Idea (Python)").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Row(surface.Panel, "Compartment 1 (size 6)").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Press(surface.Panel, "Plan this slot").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Assert.Contains("Fuel Scoop", Offered(surface.Panel));
        Assert.Contains("Cargo Rack", Offered(surface.Panel));

        var box = surface.Panel.GetVisualDescendants().OfType<TextBox>()
            .Single(found => found.PlaceholderText == "Search");

        box.Text = "cargo";
        Dispatcher.UIThread.RunJobs();

        var narrowed = Offered(surface.Panel);

        Assert.Contains("Cargo Rack", narrowed);
        Assert.DoesNotContain("Fuel Scoop", narrowed);

        // And it is a filter rather than a spelling test: emptying it brings the list back.
        box.Text = string.Empty;
        Dispatcher.UIThread.RunJobs();

        Assert.Contains("Fuel Scoop", Offered(surface.Panel));

        surface.Window.Close();
    }

    /// <summary> A module the plan names can be kept while only the engineering changes. </summary>
    [AvaloniaFact]
    public void APlannedModuleCanBeKeptWhileTheRollChanges()
    {
        var surface = Open();

        // A medium hardpoint with a plan on it and nothing fitted — the state a drag-copy leaves, and the
        // state every slot of a ship being designed is in.
        var build = surface.Ships.BuildFor(12, "python", "Bad Idea");

        surface.Ships.Plan(build.Id, new SlotPlan("MediumHardpoint1")
        {
            Blueprint = "Overcharged Weapon",
            Grade = 5,
            Experimental = "Auto Loader",
            Module = "Multi-cannon",
            Variant = "hpt_multicannon_fixed_medium",
        });

        Row(surface.Panel, "Bad Idea (Python)").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Row(surface.Panel, "Medium Hardpoint 1").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Press(surface.Panel, "Change the plan").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        // Named with its class and rating, so it is the module they planned rather than a category.
        Assert.Contains(
            Offered(surface.Panel),
            line => line.StartsWith("Keep the 2E Multi-Cannon", StringComparison.Ordinal)
                    && line.Contains("only want the engineering", StringComparison.Ordinal));

        Modal(surface.Panel).GetVisualDescendants().OfType<Button>()
            .First(button => button.GetVisualDescendants().OfType<TextBlock>()
                .Any(text => text.Text?.StartsWith("Keep the 2E Multi-Cannon", StringComparison.Ordinal) == true))
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

        Dispatcher.UIThread.RunJobs();

        // Straight to the roll, with no second variant question: the plan already answered it.
        Assert.Contains(Offered(surface.Panel), line => line.Contains("Overcharged", StringComparison.Ordinal));

        surface.Window.Close();
    }

    /// <summary>And keeping it does not silently drop it.</summary>
    [AvaloniaFact]
    public void KeepingAPlannedModuleCarriesItThrough()
    {
        var surface = Open();

        var build = surface.Ships.BuildFor(12, "python", "Bad Idea");

        surface.Ships.Plan(build.Id, new SlotPlan("MediumHardpoint1")
        {
            Blueprint = "Overcharged Weapon",
            Grade = 5,
            Module = "Multi-cannon",
            Variant = "hpt_multicannon_fixed_medium",
        });

        Row(surface.Panel, "Bad Idea (Python)").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        Row(surface.Panel, "Medium Hardpoint 1").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        Press(surface.Panel, "Change the plan").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Modal(surface.Panel).GetVisualDescendants().OfType<Button>()
            .First(button => button.GetVisualDescendants().OfType<TextBlock>()
                .Any(text => text.Text?.StartsWith("Keep the 2E Multi-Cannon", StringComparison.Ordinal) == true))
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

        Dispatcher.UIThread.RunJobs();

        Pick(surface.Panel, "Overcharged Weapon").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        var after = surface.Ships.Store.Builds.Single(candidate => candidate.ShipId == 12).For("MediumHardpoint1");

        Assert.NotNull(after);
        Assert.Equal("Multi-cannon", after.Module);
        Assert.Equal("hpt_multicannon_fixed_medium", after.Variant);

        surface.Window.Close();
    }

    /// <summary> A module the ship already carries its limit of is not offered again. </summary>
    [AvaloniaFact]
    public void ASecondFuelScoopIsNotOffered()
    {
        var surface = Open();
        var build = surface.Ships.BuildFor(12, "python", "Bad Idea");

        surface.Ships.Plan(build.Id, new SlotPlan("Slot01_Size6")
        {
            Module = "Fuel Scoop",
            Variant = "int_fuelscoop_size6_class5",
        });

        Row(surface.Panel, "Bad Idea (Python)").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Row(surface.Panel, "Compartment 2 (size 6)").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Press(surface.Panel, "Plan this slot").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        var offered = Offered(surface.Panel);

        Assert.DoesNotContain(offered, line => line == "Fuel Scoop");

        // Narrowed, not emptied — the rule must leave the rest of the list alone.
        Assert.Contains(offered, line => line == "Cargo Rack");

        surface.Window.Close();
    }

    /// <summary>
    /// And the slot that holds it still offers it, which is the Commander's own condition: replacing
    /// the fuel scoop that is already there must still offer fuel scoops.
    /// </summary>
    [AvaloniaFact]
    public void TheSlotHoldingTheOnlyOneStillOffersIt()
    {
        var surface = Open();
        var build = surface.Ships.BuildFor(12, "python", "Bad Idea");

        surface.Ships.Plan(build.Id, new SlotPlan("Slot01_Size6")
        {
            Module = "Fuel Scoop",
            Variant = "int_fuelscoop_size6_class5",
        });

        Row(surface.Panel, "Bad Idea (Python)").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Row(surface.Panel, "Compartment 1 (size 6)").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Press(surface.Panel, "Change the plan").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Assert.Contains(Offered(surface.Panel), line => line == "Fuel Scoop");

        surface.Window.Close();
    }

    /// <summary> A planned experimental says what it does, as a planned blueprint already did. </summary>
    [AvaloniaFact]
    public void APlannedExperimentalSaysWhatItDoes()
    {
        var surface = Open();
        var build = surface.Ships.BuildFor(12, "python", "Bad Idea");

        surface.Ships.Plan(build.Id, new SlotPlan("MediumHardpoint1")
        {
            Blueprint = "Overcharged Weapon",
            Grade = 5,
            Experimental = "Auto Loader",
            Module = "Multi-Cannon",
            Variant = "hpt_multicannon_fixed_medium",
        });

        Row(surface.Panel, "Bad Idea (Python)").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Row(surface.Panel, "Medium Hardpoint 1").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        var shown = Text(surface.Panel);

        // Named, because two sentences under one heading are two claims about the same slot and the Commander
        // is trying to tell them apart.
        Assert.Contains(shown, line => line.StartsWith("Auto Loader:", StringComparison.Ordinal));

        // And the blueprint's own sentence is still there, unchanged.
        Assert.Contains(shown, line => line.Contains("at the cost of", StringComparison.Ordinal));

        surface.Window.Close();
    }

    /// <summary>
    /// An experimental with no blueprint under it needs no name in front of it: the heading has already
    /// said what the sentence is about.
    /// </summary>
    [AvaloniaFact]
    public void AnExperimentalOnItsOwnIsNotPrefixed()
    {
        var surface = Open();
        var build = surface.Ships.BuildFor(12, "python", "Bad Idea");

        surface.Ships.Plan(build.Id, new SlotPlan("MediumHardpoint1")
        {
            Experimental = "Auto Loader",
            Module = "Multi-Cannon",
            Variant = "hpt_multicannon_fixed_medium",
        });

        Row(surface.Panel, "Bad Idea (Python)").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        Row(surface.Panel, "Medium Hardpoint 1").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        var shown = Text(surface.Panel);

        Assert.Contains(shown, line => line == "EFFECT");
        Assert.DoesNotContain(shown, line => line.StartsWith("Auto Loader:", StringComparison.Ordinal));

        surface.Window.Close();
    }

    /// <summary> The experimental chooser says what each effect does. </summary>
    [AvaloniaFact]
    public void EachExperimentalEffectSaysWhatItDoes()
    {
        var surface = Open();

        Row(surface.Panel, "Bad Idea (Python)").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Row(surface.Panel, "Large Hardpoint 1").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Press(surface.Panel, "Plan this slot").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        // Keep the pulse laser, take a roll, then the experimental page.
        Modal(surface.Panel).GetVisualDescendants().OfType<Button>()
            .First(button => button.GetVisualDescendants().OfType<TextBlock>()
                .Any(text => text.Text?.StartsWith("Keep the 3E Pulse Laser", StringComparison.Ordinal) == true))
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

        Dispatcher.UIThread.RunJobs();

        Pick(surface.Panel, "Efficient Weapon").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        var offered = Offered(surface.Panel);

        // The decline is still first and still bare — there is nothing for it to describe.
        Assert.Contains(offered, line => line == "No effect");

        // And at least one effect now carries a sentence derived from its own figures.
        Assert.Contains(offered, line => line.Contains("at the cost of", StringComparison.Ordinal));

        surface.Window.Close();
    }

    [AvaloniaFact]
    public void ACompartmentSaysItsSizeOnce()
    {
        var surface = Open();

        Row(surface.Panel, "Bad Idea (Python)").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Row(surface.Panel, "Compartment 1 (size 6)").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Press(surface.Panel, "Plan this slot").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Assert.DoesNotContain(
            Offered(surface.Panel),
            line => line.Contains("(size 6) (size 6)", StringComparison.Ordinal));

        surface.Window.Close();
    }

    /// <summary> A searchable chooser is ready to be typed into. </summary>
    [AvaloniaFact]
    public void TheChoosersSearchBoxTakesFocus()
    {
        var surface = Open();

        Row(surface.Panel, "Bad Idea (Python)").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Row(surface.Panel, "Compartment 1 (size 6)").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Press(surface.Panel, "Plan this slot").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        var box = Modal(surface.Panel).GetVisualDescendants().OfType<TextBox>().First();

        Assert.True(box.IsFocused, "the chooser's search box did not take focus");

        surface.Window.Close();
    }

    /// <summary> The variant page offers the module already in the slot. </summary>
    [AvaloniaTheory]
    [InlineData("Life Support", "4D Life Support")]
    [InlineData("Sensors", "6D Sensors")]
    public void TheVariantPageOffersTheOneAlreadyFitted(string slot, string named)
    {
        var surface = Open();

        Row(surface.Panel, "Bad Idea (Python)").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Row(surface.Panel, slot).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Press(surface.Panel, "Plan this slot").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        var offered = Offered(surface.Panel);

        Assert.Contains(offered, line => line == $"Keep the {named} — the one fitted now");

        // Once, not twice: it is lifted out of the list rather than added beside it.
        Assert.DoesNotContain(offered, line => line == "Size 4, rating D" || line == "Size 6, rating D");

        // And the decline is still there, because "I do not mind which" is a real plan.
        Assert.Contains(offered, line => line.StartsWith("Any ", StringComparison.Ordinal));

        surface.Window.Close();
    }

    /// <summary>The row draws both names, not merely models them (the Commander's ruling, 2026-08-20).</summary>
    [AvaloniaFact]
    public void TheRowDrawsWhatIsFittedAndWhatIsPlanned()
    {
        var surface = Open();
        var build = surface.Ships.BuildFor(12, "python", "Bad Idea");

        // MainEngines holds a 5A Thrusters.
        surface.Ships.Plan(build.Id, new SlotPlan("MainEngines")
        {
            Blueprint = "Dirty Drive Tuning",
            Grade = 5,
            Module = "Thrusters",
            Variant = "int_engine_size5_class3",
        });

        Row(surface.Panel, "Bad Idea (Python)").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        var drawn = surface.Panel.GetVisualDescendants().OfType<TextBlock>()
            .Select(block => block.Inlines is { Count: > 0 } inlines
                ? string.Concat(inlines.OfType<Run>().Select(run => run.Text))
                : block.Text ?? string.Empty)
            .ToList();

        // The slot itself is already named Thrusters, so each cell keeps only its own size and rating.
        Assert.Contains(drawn, line => line.StartsWith("5A", StringComparison.Ordinal));
        Assert.Contains(drawn, line => line.StartsWith("5C", StringComparison.Ordinal));

        // And never both in one cell, which is the shape this replaced.
        Assert.DoesNotContain(drawn, line =>
            line.Contains("5A", StringComparison.Ordinal)
            && line.Contains("5C", StringComparison.Ordinal));

        surface.Window.Close();
    }

 /// <summary>A ship you are not flying says what it is and where it is.</summary>
    [AvaloniaFact]
    public void AnOwnedShipShowsItsDetails()
    {
        var surface = Open();

        Row(surface.Panel, "Big Slow (Anaconda)").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        var shown = Text(surface.Panel);

        // Where it is, from the journal, and what it is worth.
        Assert.Contains("Parked at Jameson Memorial, Shinrarta Dezhra.", shown);
        Assert.Contains("150,000,000 cr", shown);

        // And what the hull is, from the shipped table — true of every Anaconda ever built, which is why it
        // can be said for a ship in another dock. Figures are stat tiles, their labels in capitals.
        Assert.Contains("THE SHIP", shown);
        Assert.Contains("Anaconda, by Faulcon DeLacy", shown);
        Assert.Contains("large", shown);
        Assert.Contains("180 m/s", shown);
        Assert.Contains("BOOST", shown);
        Assert.Contains("240 m/s", shown);

        // What it cannot say, and why.
        Assert.Contains(shown, line => line.Contains(
            "only known once you have been in it", StringComparison.Ordinal));

        Assert.DoesNotContain("AS IT IS FITTED", shown);

        surface.Window.Close();
    }

    [AvaloniaFact]
    public void AShipNeverBoardedShowsThePlansHoldAndTheHullsMost()
    {
        var surface = Open(flying: false);

        var build = surface.Ships.Intend("explorer_nx")!;

        surface.Ships.Plan(build.Id, new SlotPlan("Slot03_Size6", Module: "Cargo Rack") { Variant = "int_cargorack_size6_class1" });

        foreach (var slot in new[]
                 {
                     "Slot01_Size7", "Slot02_Size6", "Slot04_Size5", "Slot09_Size4", "Slot10_Size3",
                     "Slot11_Size2", "Slot12_Size1", "Slot13_Size1", "Slot14_Size1",
                 })
        {
            surface.Ships.Plan(build.Id, new SlotPlan(slot, Module: "Fuel Scoop"));
        }

        surface.Panel.Nav.GoTo(new NavCrumb(LoadoutPages.ShipPrefix + build.Id, "Caspian Explorer"));
        Dispatcher.UIThread.RunJobs();

        var shown = Text(surface.Panel);

        Assert.Contains("WITH THE PLAN", shown);
        Assert.Contains("PLANNED HOLD", shown);
        Assert.Contains("64 t", shown);
        Assert.Contains("4 compartments have no plan, so they count as empty.", shown);
        Assert.Contains("MOST HOLD", shown);
        Assert.Contains("434 t", shown);

        surface.Window.CaptureRenderedFrame()!.SaveCapture("ship-page-planned-hold.png");
        surface.Window.Close();
    }

    [AvaloniaFact]
    public void AShipThatHasBeenBoardedKeepsItsHoldLine()
    {
        var surface = Open();

        Row(surface.Panel, "Bad Idea (Python)").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        var shown = Text(surface.Panel);

        Assert.Contains("HOLD", shown);
        Assert.Contains("128 t", shown);
        Assert.Contains("MOST HOLD", shown);
        Assert.DoesNotContain("PLANNED HOLD", shown);

        surface.Window.CaptureRenderedFrame()!.SaveCapture("ship-page-fitted-hold.png");
        surface.Window.Close();
    }

    /// <summary>
    /// The system a ship is parked in can be taken away on the clipboard, to be pasted into Elite's
 /// Galaxy Map search.
    /// </summary>
    [AvaloniaFact]
    public void TheSystemAShipIsInCanBeCopiedForTheGalaxyMap()
    {
        var surface = Open();

        Row(surface.Panel, "Big Slow (Anaconda)").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        var copy = surface.Panel.GetVisualDescendants().OfType<Button>()
            .Single(button => D47.App.Controls.CopyGlyph.GetCopies(button) == "Shinrarta Dezhra" && button.GetVisualAncestors().OfType<ItemPage>().Any());

        copy.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        // Not the station, which is on the same line and which the Galaxy Map does not take.
        Assert.Equal(["Shinrarta Dezhra"], surface.Clipboard.Written);

        surface.Window.Close();
    }

    /// <summary>
    /// And the one you are flying adds the figures that depend on what is fitted, because those are the
 /// ones Elite actually reports.
    /// </summary>
    [AvaloniaFact]
    public void TheShipYouAreFlyingAddsWhatIsFitted()
    {
        var surface = Open();

        Row(surface.Panel, "Bad Idea (Python)").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        var shown = Text(surface.Panel);

        Assert.Contains("You are flying it.", shown);
        Assert.Contains("AS IT IS FITTED", shown);
        // 34.25 formats to 34.2, not 34.3: N1 rounds a midpoint to the even digit.
        Assert.Contains("34.2 ly", shown);
        Assert.Contains("128 t", shown);
        Assert.Contains("100,000,000 cr", shown);
        Assert.Contains("REBUY", shown);
        Assert.Contains("5,000,000 cr", shown);
        Assert.Contains("HULL INTEGRITY", shown);
        Assert.Contains("87%", shown);

        surface.Window.Close();
    }

    /// <summary> A row stays one line and trims, however much there is to say. </summary>
    [AvaloniaFact]
    public void ARowStaysOneLineAndTrimsRatherThanWrapping()
    {
        var surface = Open(engineered: true);

        var build = surface.Ships.BuildFor(12, "python", "Bad Idea");

        surface.Ships.Plan(
            build.Id,
            new SlotPlan("LargeHardpoint1", "Overcharged Weapon", 5, Experimental: "Flow Control")
            {
                Module = "Pulse Laser",
                Variant = "hpt_pulselaser_gimbal_large",
            });

        Row(surface.Panel, "Bad Idea (Python)").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        foreach (var width in new[] { 1400d, 900d, 620d })
        {
            surface.Window.Width = width;
            Dispatcher.UIThread.RunJobs();

            var row = Row(surface.Panel, "Large Hardpoint 1");

            // One line, at every width.
            Assert.True(
                row.Bounds.Height <= 60,
                $"the row is {row.Bounds.Height:N0} pixels tall at {width:N0}");

            // Nothing in it wraps, and nothing spills past it.
            foreach (var block in row.GetVisualDescendants().OfType<TextBlock>())
            {
                Assert.NotEqual(TextWrapping.Wrap, block.TextWrapping);

                Assert.True(
                    block.Bounds.Width <= row.Bounds.Width,
                    $"“{block.Text}” is {block.Bounds.Width:N0} wide in a {row.Bounds.Width:N0} row");
            }
        }

        surface.Window.Close();
    }

    private static IReadOnlyList<Button> Outlined(PanelView panel) =>
        [.. panel.GetVisualDescendants().OfType<Button>().Where(button => button.Classes.Contains("showing"))];

    /// <summary>The slot the right pane is drawing is outlined, and moving to another slot moves it (#248).</summary>
    [AvaloniaFact]
    public void TheOpenSlotIsTheOutlinedRow()
    {
        var surface = Open();

        Row(surface.Panel, "Bad Idea (Python)").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Assert.Empty(Outlined(surface.Panel));

        Row(surface.Panel, "Thrusters").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        var outlined = Outlined(surface.Panel);

        Assert.Single(outlined);
        Assert.Equal("Thrusters", AutomationProperties.GetName(outlined[0]));

        Row(surface.Panel, "Large Hardpoint 1").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        var moved = Outlined(surface.Panel);

        Assert.Single(moved);
        Assert.Equal("Large Hardpoint 1", AutomationProperties.GetName(moved[0]));

        surface.Panel.Nav.Back();
        Dispatcher.UIThread.RunJobs();

        Assert.Empty(Outlined(surface.Panel));

        surface.Window.Close();
    }
}
