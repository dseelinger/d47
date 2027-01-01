using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D47.App.Controls;
using D47.App.Panel;
using D47.App.Theming;
using D47.Core.Adventures;
using D47.Core.Capabilities.Builtin;
using D47.Core.Interface;
using D47.Core.Stories;
using Xunit;
using static D47.App.Tests.NotForMeGroupFixture;

namespace D47.App.Tests;

/// <summary>An objective with a description is a link that shows it in a popup, in all three places it is drawn, in the window and in the headset.</summary>
[Trait("Category", "Integration")]
public sealed class PressingAnObjectiveShowsItsStepsTests
{
    private static readonly AdventureTrigger Collect = new() { Kind = TriggerKind.Mission, MissionFamily = "Mission_Collect", Count = 4 };

    private static readonly AdventureTrigger Bounties = new() { Kind = TriggerKind.Bounty, Count = 5 };

    private static readonly AdventureTrigger Resist =
        new() { Kind = TriggerKind.Event, Event = "Interdiction", Task = "resist an interdiction", Count = 5 };

    /// <summary>The first step of a stock objective, which names a system.</summary>
    private static readonly AdventureTrigger Buy =
        CarrierStock.Steps(CarrierStock.Goods.First(good => good.Rare is not null), 12, null)[0];

    private static List<Button> Links(Visual root, bool strip) =>
    [
        .. root.GetVisualDescendants().OfType<Button>().Where(button =>
            AutomationProperties.GetName(button) == AdventuresPage.HowToName
            && button.GetVisualAncestors().OfType<ObjectiveStrip>().Any() == strip),
    ];

    private static void Press(Button button)
    {
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>How many texts on the surface are <paramref name="text"/>; a carrier step also has its description in grey under NEXT.</summary>
    private static int Shown(Visual root, string text) =>
        root.GetVisualDescendants().OfType<TextBlock>().Count(block => block.Text == text);

    private static void OpensAndCloses(PanelView panel, Button link, AdventureTrigger trigger)
    {
        var how = ObjectiveHowTo.For(trigger)!;
        var before = Shown(panel, how);
        var tab = panel.Tab;
        var trail = panel.Nav.Trail.Select(crumb => crumb.Key).ToList();

        Press(link);

        Assert.True(panel.Prompts.IsOpen);
        Assert.Equal(before + 1, Shown(panel, how));
        Assert.Null(Pressable(panel, "Back"));

        Press(Assert.IsAssignableFrom<Button>(Pressable(panel, "Close")));

        Assert.False(panel.Prompts.IsOpen);
        Assert.Equal(before, Shown(panel, how));
        Assert.Equal(tab, panel.Tab);
        Assert.Equal(trail, panel.Nav.Trail.Select(crumb => crumb.Key));
    }

    [AvaloniaFact]
    public void TheStripTheStoriesTabAndTheChapterPageEachOpenIt()
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);

        var surface = Open(TriggerKind.Mission, trigger: Collect);
        Save(surface.Window, "objective-steps-stories.png");

        OpensAndCloses(surface.Panel, Assert.Single(Links(surface.Panel, strip: true)), Collect);
        OpensAndCloses(surface.Panel, Assert.Single(Links(surface.Panel, strip: false)), Collect);

        ReadChapter(surface);
        Save(surface.Window, "objective-steps-chapter.png");

        var link = Assert.Single(Links(surface.Panel, strip: false));
        OpensAndCloses(surface.Panel, link, Collect);

        Press(link);
        Save(surface.Window, "objective-steps-popup.png");
        Press(Assert.IsAssignableFrom<Button>(Pressable(surface.Panel, "Close")));

        surface.Panel.Tab = PanelTab.Commander;
        Dispatcher.UIThread.RunJobs();
        OpensAndCloses(surface.Panel, Assert.Single(Links(surface.Panel, strip: true)), Collect);

        surface.Window.Close();
    }

    [AvaloniaFact]
    public void AMissionObjectiveOfNoFamilyOpensIt()
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);

        var missions = new AdventureTrigger { Kind = TriggerKind.Mission, Count = 2 };
        var surface = Open(TriggerKind.Mission, trigger: missions);

        OpensAndCloses(surface.Panel, Assert.Single(Links(surface.Panel, strip: true)), missions);
        OpensAndCloses(surface.Panel, Assert.Single(Links(surface.Panel, strip: false)), missions);

        surface.Window.Close();
    }

    [AvaloniaFact]
    public void ABountyObjectiveOpensIt()
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);

        var surface = Open(TriggerKind.Bounty, trigger: Bounties);

        OpensAndCloses(surface.Panel, Assert.Single(Links(surface.Panel, strip: true)), Bounties);
        OpensAndCloses(surface.Panel, Assert.Single(Links(surface.Panel, strip: false)), Bounties);

        surface.Window.Close();
    }

    [AvaloniaFact]
    public void AnObjectiveWithNoDescriptionStaysText()
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);

        var surface = Open(TriggerKind.Event, trigger: Resist);

        Assert.Empty(Links(surface.Panel, strip: true));
        Assert.Empty(Links(surface.Panel, strip: false));
        Assert.NotNull(Starting(surface.Panel, "Resist an interdiction: 0 of 5"));

        ReadChapter(surface);

        Assert.Empty(Links(surface.Panel, strip: false));

        surface.Window.Close();
    }

    [AvaloniaFact]
    public void TheSystemInTheObjectiveStillOpensAndCopies()
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);

        var clipboard = new RecordingClipboard();
        var opened = new List<string>();
        var surface = Open(TriggerKind.Dock, trigger: Buy, clipboard: clipboard);
        SystemLink.SetOpen(surface.Panel, opened.Add);
        Dispatcher.UIThread.RunJobs();
        Save(surface.Window, "objective-steps-system.png");

        var systems = surface.Panel.GetVisualDescendants().OfType<Button>()
            .Where(button => AutomationProperties.GetName(button) == SystemLink.AutomationName)
            .ToList();

        Assert.Equal(2, systems.Count);

        foreach (var system in systems)
        {
            Press(system);
        }

        Assert.Equal([Buy.System!, Buy.System!], opened);
        Assert.False(surface.Panel.Prompts.IsOpen);

        foreach (var glyph in surface.Panel.GetVisualDescendants().OfType<Button>().Where(button => CopyGlyph.GetCopies(button) is not null).ToList())
        {
            Press(glyph);
        }

        Assert.Equal([Buy.System!, Buy.System!], clipboard.Written);

        foreach (var strip in new[] { true, false })
        {
            foreach (var link in Links(surface.Panel, strip))
            {
                OpensAndCloses(surface.Panel, link, Buy);
            }
        }

        surface.Window.Close();
    }

    [AvaloniaFact]
    public void TheHeadsetShowsIt()
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);

        using var vr = NotForMeGroupFixture.Headset(Fleet("d47-objective-steps"), Build(TriggerKind.Mission, trigger: Collect));

        vr.Nav.Select(PanelTab.Stories);
        vr.Nav.SelectRoot(StoriesView.RootKey);
        Dispatcher.UIThread.RunJobs();
        vr.Board.Render();
        Dispatcher.UIThread.RunJobs();
        vr.Board.Render();

        var how = ObjectiveHowTo.For(Collect)!;
        var panel = vr.Board.View.GetSelfAndVisualDescendants().OfType<PanelView>().Single();

        foreach (var strip in new[] { true, false })
        {
            Press(Assert.Single(Links(panel, strip)));
            vr.Board.Render().SaveCapture($"objective-steps-headset-{(strip ? "strip" : "page")}.png");

            Assert.Equal(1, Shown(panel, how));

            Press(Assert.IsAssignableFrom<Button>(Pressable(panel, "Close")));

            Assert.Equal(0, Shown(panel, how));
        }
    }

    [Fact]
    public void TheStripHasNoDescriptionForACampaignActionOrWhileAnObjectiveIsRewritten()
    {
        var shown = Build(TriggerKind.Mission, trigger: Collect).Stories!.CurrentObjective("F1")!;

        Assert.Equal(ObjectiveHowTo.For(Collect), ObjectiveStrip.Describe(shown, null, rewriting: false)!.HowTo);
        Assert.Null(ObjectiveStrip.Describe(shown, null, rewriting: true)!.HowTo);
    }
}
