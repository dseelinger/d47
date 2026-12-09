using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D47.App.Panel;
using D47.Core.Interface;
using D47.Core.Journal;
using D47.Core.Ships;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.App.Tests;

[Trait("Category", "Integration")]
public class ASlotPlanningARemovedModuleStillOpensItsPickerTests
{
    [AvaloniaFact]
    public void ThePickerOpensWithNothingSelected()
    {
        var paths = new D47.Core.AppPaths(TempFolders.Create("d47-removed-module-tests"));
        Directory.CreateDirectory(paths.Data);

        var store = new GameStateStore();
        Assert.True(JournalEvent.TryParse(
            """{"timestamp":"2026-10-05T19:00:00Z","event":"Commander","FID":"F1","Name":"Jameson"}""",
            NullLogger.Instance,
            out var parsed));
        store.Apply(parsed!);

        var checklists = TestSurface.Checklists(paths.Data, () => store.Active);
        var ships = TestSurface.ShipPlans(checklists, paths.Data, () => store.Active);
        var build = ships.Intend("python")!;
        ships.Plan(
            build.Id,
            new SlotPlan("TinyHardpoint1", Module: "Kill Warrant Scanner") { Variant = "hpt_crimescanner_size0_class5" });

        var nav = new PanelNavigator();
        nav.Register(PanelTab.Transcript, new NavCrumb("transcript", "Transcript"));
        var prompts = new PanelPrompts(nav, new Avalonia.Controls.Panel());

        new ShipsMode(ships, checklists, () => store.Active).Ask(build.Id, "TinyHardpoint1", prompts, () => { });

        var window = new Window { Content = prompts.Build(nav.Trail[^1]), Width = 640, Height = 900 };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var texts = window.GetVisualDescendants().OfType<TextBlock>().Select(block => block.Text ?? string.Empty).ToList();

        Assert.Contains(texts, text => text.Contains("Chaff Launcher", StringComparison.Ordinal));
        Assert.DoesNotContain(texts, text => text.Contains("planned now", StringComparison.OrdinalIgnoreCase));

        window.Close();
    }
}
