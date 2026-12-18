using System.Text.Json;
using Avalonia.Automation;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D47.App.Panel;
using D47.Core.Checklists;
using D47.Core.Goals;
using D47.Core.Interface;
using D47.Core.Journal;
using D47.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.App.Tests;

/// <summary>Every goal on Commander › Progress shows its whole percent at the right of its name, counts included.</summary>
public class CountGoalsShowTheirPercentTests
{
    private static readonly DateTimeOffset Now = new(3311, 6, 1, 0, 0, 0, TimeSpan.Zero);

    private static Window? _window;

    private static (PanelView Panel, GoalBook Goals) Open(int engineers, int[]? ships)
    {
        var paths = new D47.Core.AppPaths(TestSurface.MemoryFolder("d47-count-goals-tests"));


        var checklists = TestSurface.Checklists(paths.Data);

        checklists.AddNote(ChecklistScope.Universal, "Get a new paint job");
        checklists.AddNote(ChecklistScope.Universal, "Buy limpets");

        var state = new CommanderGameState(new CommanderIdentity("F1", "Jameson"));
        state.Apply(Event("Rank", "\"Combat\":3, \"Trade\":12, \"Explore\":6, \"Empire\":4, \"Federation\":2"));
        state.Apply(Event("Progress", "\"Combat\":20, \"Trade\":56, \"Explore\":10, \"Empire\":30, \"Federation\":70"));

        if (engineers == 0)
        {
            state.Apply(Event("EngineerProgress", "\"Engineers\":[{\"Engineer\":\"A\",\"EngineerID\":1,\"Progress\":\"Invited\"}]"));
        }
        else if (engineers > 0)
        {
            var listed = string.Join(",", D47.Core.Knowledge.EngineerDirectory.All.Take(engineers).Select((engineer, id) =>
                $"{{\"Engineer\":\"{engineer.Name}\",\"EngineerID\":{id + 1},\"Progress\":\"Unlocked\"}}"));

            state.Apply(Event("EngineerProgress", $"\"Engineers\":[{listed}]"));
        }

        if (ships is not null)
        {
            var hulls = string.Join(",", D47.Core.Knowledge.EliteSpecifications.Ships.Take(ships[0]).Select((ship, id) =>
                $"{{\"ShipID\":{id + 1},\"ShipType\":\"{ship.Symbol}\",\"StarSystem\":\"Sol\"}}"));

            state.Apply(Event("StoredShips", $"\"ShipsHere\":[{hulls}],\"ShipsRemote\":[]"));
        }

        var goals = new GoalBook(
            new GoalStore(Path.Combine(paths.Data, "goals.json"), new MemoryFileSystem(), NullLogger<GoalStore>.Instance),
            () => "F1",
            () => state,
            checklists);

        var panel = new PanelView { DataContext = new PanelViewModel() };

        panel.EnableChecklist(checklists, goals);
        panel.EnableStanding(() => state, goals);

        var window = _window = new Window { Content = panel, Width = 820, Height = 1400 };

        window.Show();
        panel.Tab = PanelTab.Commander;
        Dispatcher.UIThread.RunJobs();

        return (panel, goals);
    }

    private static JournalEvent Event(string kind, string fields)
    {
        var text = $"{{ \"timestamp\":\"{Now.UtcDateTime:yyyy-MM-ddTHH:mm:ssZ}\", \"event\":\"{kind}\", {fields} }}";

        return new JournalEvent(Now, kind, JsonDocument.Parse(text).RootElement);
    }

    private static void ToProgress(PanelView panel)
    {
        Assert.True(panel.Nav.SelectRoot(PanelTab.Commander, StandingPage.RootKey));
        Dispatcher.UIThread.RunJobs();
    }

    private static Border Card(PanelView panel, string name) =>
        panel.GetVisualDescendants()
            .OfType<Border>()
            .First(border => AutomationProperties.GetName(border) == name);

    private static List<string?> Texts(PanelView panel, string name) =>
        Card(panel, name).GetVisualDescendants().OfType<TextBlock>().Select(text => text.Text).ToList();

    private static string Percent(GoalStanding standing) =>
        ((int)Math.Floor((double)standing.Fraction! * 100)).ToString(System.Globalization.CultureInfo.InvariantCulture) + "%";

    [AvaloniaFact]
    public void BothCountGoalsShowTheirPercentRoundedDownAtTheRightOfTheirName()
    {
        var (panel, goals) = Open(engineers: 20, ships: [7]);

        ToProgress(panel);

        foreach (var key in new[] { GoalCatalogue.Engineers, GoalCatalogue.Ships })
        {
            var standing = goals.Find(key)!;
            var texts = Texts(panel, standing.Arc.Name);

            Assert.Contains(Percent(standing), texts);
            Assert.DoesNotContain("0%", texts);
        }

        Assert.Equal("52%", Percent(goals.Find(GoalCatalogue.Engineers)!));
    }

    [AvaloniaFact]
    public void TheCountPercentAlsoShowsOnTheHeadOfTheOpenGoal()
    {
        using var look = AppLook.Put();

        var (panel, goals) = Open(engineers: 20, ships: [7]);

        ToProgress(panel);

        var card = Card(panel, goals.Find(GoalCatalogue.Engineers)!.Arc.Name);
        card.BringIntoView();
        Dispatcher.UIThread.RunJobs();
        var center = card.TranslatePoint(new Point(card.Bounds.Width / 2, card.Bounds.Height / 2), _window!)!.Value;

        _window!.MouseDown(center, Avalonia.Input.MouseButton.Left);
        _window!.MouseUp(center, Avalonia.Input.MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        var open = panel.GetVisualDescendants().OfType<StackPanel>()
            .First(stack => AutomationProperties.GetName(stack) == goals.Find(GoalCatalogue.Engineers)!.Arc.Name);

        Assert.Contains("52%", open.GetVisualDescendants().OfType<TextBlock>().Select(text => text.Text));
    }

    [AvaloniaFact]
    public void AKnownCountOfZeroReadsZeroPercent()
    {
        var (panel, goals) = Open(engineers: 0, ships: null);

        ToProgress(panel);

        Assert.Contains("0%", Texts(panel, goals.Find(GoalCatalogue.Engineers)!.Arc.Name));
    }

    [AvaloniaFact]
    public void ACountGoalWhoseFigureIsUnknownShowsNoPercent()
    {
        var (panel, goals) = Open(engineers: -1, ships: null);

        ToProgress(panel);

        foreach (var key in new[] { GoalCatalogue.Engineers, GoalCatalogue.Ships })
        {
            Assert.DoesNotContain(Texts(panel, goals.Find(key)!.Arc.Name), text => text is not null && text.EndsWith('%'));
        }
    }

    [AvaloniaFact]
    public void TheRankGoalsKeepTheirPercent()
    {
        var (panel, _) = Open(engineers: 20, ships: [7]);

        ToProgress(panel);

        Assert.Contains("96%", Texts(panel, "Elite V in Trade"));
    }
}
