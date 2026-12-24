using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using D47.App.Headset;
using D47.App.Panel;
using D47.App.Settings;
using D47.App.Theming;
using D47.Core.Adventures;
using D47.Core.Capabilities.Builtin;
using D47.Core.Interface;
using D47.Core.Journal;
using D47.Core.Stories;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using static D47.App.Tests.NotForMeGroupFixture;

namespace D47.App.Tests;

/// <summary>The Stock my carrier in stories checkbox, and the objective's instructions on the Stories tab and the chapter's page.</summary>
[Trait("Category", "Integration")]
public sealed class AStoryStocksTheFleetCarrierTests
{
    private const string Commander = """{ "timestamp":"2026-10-14T18:00:00Z", "event":"Commander", "FID":"F1", "Name":"Jameson" }""";

    private const string Carrier =
        """{ "timestamp":"2026-10-14T18:01:00Z", "event":"CarrierStats", "CarrierID":1, "CarrierType":"FleetCarrier", "Callsign":"X9X-9XX", "Name":"TEST", "DockingAccess":"friends" }""";

    private static GameStateStore Store(params string[] lines)
    {
        var store = new GameStateStore();

        foreach (var line in lines)
        {
            Assert.True(JournalEvent.TryParse(line, NullLogger.Instance, out var parsed), line);
            store.Apply(parsed!, null, priming: false);
        }

        return store;
    }

    [AvaloniaFact]
    public void TheCheckboxSitsUnderRaiseMyWeakestAreasOnlyWhileACarrierIsOwned()
    {
        using var look = AppLook.Put();

        var game = Store(Commander);
        var (settings, viewState, _, _, _) = TestSurface.CreateFull(gameState: game);
        var view = new SettingsView();

        viewState.Save(viewState.Load().With("adventures", expanded: true));
        view.Attach(settings, viewState, tabPlaceId: "adventures");

        var window = new Window { Content = view, Width = 640, Height = 900 };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.False(view.ControlFor(settings, AdventureCapability.StockCarrierKey)?.IsEffectivelyVisible == true);

        Assert.True(JournalEvent.TryParse(Carrier, NullLogger.Instance, out var owned));
        game.Apply(owned!, null, priming: false);

        // Leaving the tab and coming back is enough; no setting has changed.
        window.Content = null;
        window.Content = view;
        Dispatcher.UIThread.RunJobs();

        var box = Assert.IsType<CheckBox>(view.ControlFor(settings, AdventureCapability.StockCarrierKey));
        var raise = Assert.IsType<CheckBox>(view.ControlFor(settings, AdventureCapability.RaiseWeakestAreasKey));

        Assert.True(box.IsEffectivelyVisible);
        Assert.False(box.IsChecked);
        Assert.True(raise.TranslatePoint(default, view)!.Value.Y < box.TranslatePoint(default, view)!.Value.Y);

        box.IsChecked = true;
        Dispatcher.UIThread.RunJobs();

        Assert.True(settings.Current.StockCarrier);

        Save(window, "stories-strip-stock-carrier.png");
        window.Close();
    }

    [AvaloniaTheory]
    [InlineData(0, "Dock at Lave Station in", "Lavian Brandy is sold only at Lave Station in Lave.")]
    [InlineData(1, "Lavian Brandy loaded on your fleet carrier: 0 of 12 t", "Dock at your fleet carrier, open Inventory")]
    [InlineData(2, "Park your fleet carrier in", "In Carrier Management, open Navigation")]
    [InlineData(3, "Open a sell order for Lavian Brandy", "In Carrier Management, open Commodity Trading")]
    [InlineData(0, "Meta-Alloys collected: 0 of 4 t", "Meta-Alloys grow on the barnacles at the barnacle forest on Hyades Sector AQ-Y d81 C 2", "metaalloys", 4)]
    public void EachStepSaysHowToDoIt(int step, string objective, string how, string good = "lavianbrandy", int tons = 12)
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);

        var state = Store(Commander, Carrier).Active;
        var surface = Build(TriggerKind.Arrive) with { State = () => state };
        var chapter = surface.Book.Store.Find("F1", ChapterKey)!;

        Assert.Null(surface.Book.Write("F1", chapter with
        {
            Beats = [chapter.Beats[0] with { Steps = [new BeatStep { Trigger = CarrierStock.Steps(CarrierStock.For(good)!, tons, null)[step] }] }],
        }));

        var panel = new PanelView { DataContext = new PanelViewModel(), Mode = PanelMode.Full };
        panel.EnableAdventures(surface);

        var window = new Window { Content = panel, Width = 1280, Height = 860 };
        window.Show();
        panel.Tab = PanelTab.Stories;
        panel.Nav.SelectRoot(StoriesView.RootKey);
        Dispatcher.UIThread.RunJobs();

        Assert.NotNull(Starting(panel, objective));

        var said = Assert.IsType<TextBlock>(Starting(panel, how));

        Assert.Equal(step == 3, said.Text!.Contains("docking access", StringComparison.Ordinal));
        Assert.NotNull(Pressable(panel, "Never ask this"));
        Save(window, $"stock-carrier-{good}-step-{step + 1}.png");

        ReadChapter(new Surface(window, panel, surface));

        Assert.NotNull(Starting(panel, how));
        Save(window, $"stock-carrier-{good}-step-{step + 1}-chapter.png");
        window.Close();
    }
}
