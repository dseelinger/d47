using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using D47.App.Panel;
using D47.Core.Capabilities.Builtin;
using D47.Core.Journal;
using D47.Core.Knowledge;
using Xunit;

namespace D47.App.Tests;

/// <summary>One expedition's page: progress, the action tiles and a row per stop with its presses (#2824).</summary>
public sealed class AnExpeditionPageShowsItsStopsInOrderTests
{
    private static ExpeditionPanel Opened(
        ExpeditionBook book, Expedition expedition, bool headset = false, RecordingClipboard? clipboard = null, TravelLog? travel = null)
    {
        var surface = ExpeditionPanel.Open(book, headset, clipboard: clipboard, travel: travel);
        surface.Panel.Nav.Drill(ExpeditionPages.ExpeditionCrumb(expedition));
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        return surface;
    }

    [AvaloniaFact]
    public void DistanceLeftCountsOnlyTheOpenLegsAndSaysHowManyHaveADistance()
    {
        var expedition = new Expedition
        {
            Stops =
            [
                new ExpeditionStop("Sol") { Position = new StarPosition(0, 0, 0), ArrivedAt = ExpeditionPanel.Now },
                new ExpeditionStop("A") { Position = new StarPosition(10, 0, 0) },
                new ExpeditionStop("B") { Position = new StarPosition(30, 0, 0), Skipped = true },
                new ExpeditionStop("C") { Position = new StarPosition(60, 0, 0) },
                new ExpeditionStop("Nowhere"),
                new ExpeditionStop("D") { Position = new StarPosition(100, 0, 0) },
            ],
        };

        var (distance, covered, legs) = ExpeditionPage.DistanceLeft(expedition);

        Assert.Equal(40, distance, 3);
        Assert.Equal(2, covered);
        Assert.Equal(4, legs);
    }

    [AvaloniaFact]
    public void ThePageDrawsProgressTheLegsAndEachStopsState()
    {
        var book = ExpeditionPanel.NewBook();
        var expedition = ExpeditionPanel.Written(
            book,
            "Colonia run",
            new ExpeditionStop("Sol") { Position = ExpeditionPanel.Sol, Note = "Leave from Galileo." },
            new ExpeditionStop("Maia") { Position = ExpeditionPanel.Maia },
            new ExpeditionStop("Kashyapa Reach"),
            new ExpeditionStop("Colonia") { Position = ExpeditionPanel.Colonia });
        book.SetSkipped(expedition.Id, 1, true, ExpeditionPanel.Fid);
        book.Restart(expedition.Id, ExpeditionPanel.Now, new D47.Core.Journal.JournalLocation("Sol", null, false, null), ExpeditionPanel.Fid);
        book.SetSkipped(expedition.Id, 1, true, ExpeditionPanel.Fid);

        var surface = Opened(book, expedition);

        Assert.True(surface.Shows("1 of 4"));
        Assert.True(surface.Shows("1 skipped"));
        Assert.True(surface.Shows("DISTANCE LEFT · 0 OF 2 LEGS"));
        Assert.True(surface.Shows("2 legs have no distance yet"));
        Assert.True(surface.Shows("✓ ARRIVED · YOU ARE HERE"));
        Assert.True(surface.Shows("SKIPPED"));
        Assert.True(surface.Shows("NEXT"));
        Assert.True(surface.Shows("NO POSITION"));
        Assert.True(surface.Shows("No note."));
        Assert.True(surface.Shows(ExpeditionLegOf(ExpeditionPanel.Sol, ExpeditionPanel.Maia)));
        Assert.Contains(surface.Texts(), text => text == "—");
        surface.Window.Close();
    }

    [AvaloniaFact]
    public void TheNoticeNamesTheFirstThreeStopsWithNoPositionAndCountsTheRest()
    {
        var expedition = new Expedition
        {
            Stops =
            [
                new ExpeditionStop("Kashyapa Reach"),
                new ExpeditionStop("Gandarvi"),
                new ExpeditionStop("Sol") { Position = ExpeditionPanel.Sol },
                new ExpeditionStop("Skaudai CH-B d14"),
                new ExpeditionStop("Fourth"),
                new ExpeditionStop("Fifth"),
            ],
        };

        var notice = ExpeditionPage.NoPositionNotice(expedition, unanswered: false)!.Value;

        Assert.Equal("5 stops have no position", notice.Label);
        Assert.StartsWith("D47 found no system called Kashyapa Reach, Gandarvi, Skaudai CH-B d14 and 2 more.", notice.Text, StringComparison.Ordinal);
        Assert.Equal(ExpeditionPages.LookupUnanswered, ExpeditionPage.NoPositionNotice(expedition, unanswered: true)!.Value.Text);
        Assert.Null(ExpeditionPage.NoPositionNotice(new Expedition { Stops = [new ExpeditionStop("Sol") { Position = ExpeditionPanel.Sol }] }, false));
    }

    [AvaloniaFact]
    public void AnExpeditionThatIsNotActiveOffersMakeActiveFirstAndCannotPlot()
    {
        var book = ExpeditionPanel.NewBook();
        var expedition = ExpeditionPanel.Written(book, "Colonia run", new ExpeditionStop("Sol"));
        ExpeditionPanel.Written(book, "Another");

        var surface = Opened(book, expedition);
        var tiles = surface.Panel.GetVisualDescendants().OfType<Button>().Select(button => button.Content as string).ToList();

        Assert.True(tiles.IndexOf("MAKE ACTIVE") < tiles.IndexOf("PLOT NEXT STOP"));
        Assert.False(surface.Buttons("PLOT NEXT STOP")[0].IsEnabled);
        Assert.True(surface.Shows(ExpeditionPage.MakeActiveFirst));

        surface.Press("MAKE ACTIVE");

        Assert.True(book.Get(expedition.Id, ExpeditionPanel.Fid)!.Active);
        Assert.True(surface.Buttons("PLOT NEXT STOP")[0].IsEnabled);
        surface.Window.Close();
    }

    [AvaloniaFact]
    public void PlotNextStopAnswersInTheLineUnderTheTiles()
    {
        var book = ExpeditionPanel.NewBook();
        var expedition = ExpeditionPanel.Written(book, "Colonia run", new ExpeditionStop("Maia"));
        var surface = Opened(book, expedition);

        surface.Press("PLOT NEXT STOP");

        ExpeditionPanel.Until(() => surface.Shows("Navigation isn't available."));
        surface.Window.Close();
    }

    [AvaloniaFact]
    public void EachStopMovesSkipsTakesANoteAndAsksBeforeItIsRemoved()
    {
        var book = ExpeditionPanel.NewBook();
        var expedition = ExpeditionPanel.Written(book, "Colonia run", new ExpeditionStop("Sol"), new ExpeditionStop("Maia"), new ExpeditionStop("Colonia"));
        var surface = Opened(book, expedition);
        IReadOnlyList<string> Order() => [.. book.Get(expedition.Id, ExpeditionPanel.Fid)!.Stops.Select(stop => stop.System)];

        Assert.False(surface.Named("Move stop 1 up").IsEnabled);
        Assert.False(surface.Named("Move stop 3 down").IsEnabled);

        ExpeditionPanel.Click(surface.Named("Move stop 1 down"));
        Assert.Equal(["Maia", "Sol", "Colonia"], Order());

        ExpeditionPanel.Click(surface.Named("Skip stop 2"));
        Assert.True(book.Get(expedition.Id, ExpeditionPanel.Fid)!.Stops[1].Skipped);
        ExpeditionPanel.Click(surface.Named("Un-skip stop 2"));
        Assert.False(book.Get(expedition.Id, ExpeditionPanel.Fid)!.Stops[1].Skipped);

        ExpeditionPanel.Click(surface.Named("Edit the note for stop 3"));
        surface.Page<ExpeditionPage>().GetVisualDescendants().OfType<TextBox>().Single().Text = "Jaques Station.";
        surface.Press("SAVE");
        Assert.Equal("Jaques Station.", book.Get(expedition.Id, ExpeditionPanel.Fid)!.Stops[2].Note);

        ExpeditionPanel.Click(surface.Named("Remove stop 1"));
        Assert.True(surface.Shows(ExpeditionPage.RemoveQuestion));
        Assert.Equal(3, Order().Count);

        surface.Press("KEEP");
        Assert.Equal(3, Order().Count);

        ExpeditionPanel.Click(surface.Named("Remove stop 1"));
        ExpeditionPanel.Click(surface.Named("Remove stop 1"));
        Assert.Equal(["Sol", "Colonia"], Order());
        surface.Window.Close();
    }

    [AvaloniaFact]
    public void RestartAsksInItsPlaceBeforeClearingTheArrivals()
    {
        var book = ExpeditionPanel.NewBook();
        var expedition = ExpeditionPanel.Written(book, "Colonia run", new ExpeditionStop("Sol"), new ExpeditionStop("Maia"), new ExpeditionStop("Colonia"));
        book.Restart(expedition.Id, ExpeditionPanel.Now, new D47.Core.Journal.JournalLocation("Sol", null, false, null), ExpeditionPanel.Fid);
        book.SetSkipped(expedition.Id, 1, true, ExpeditionPanel.Fid);
        var surface = Opened(book, expedition);

        surface.Press("RESTART");

        Assert.True(surface.Shows("Clear all 1 arrival and 1 skip, and start again at stop 1?"));
        Assert.NotNull(book.Get(expedition.Id, ExpeditionPanel.Fid)!.Stops[0].ArrivedAt);

        surface.Press("RESTART");

        Assert.True(book.Get(expedition.Id, ExpeditionPanel.Fid)!.Stops.Skip(1).All(stop => stop.IsOpen));
        surface.Window.Close();
    }

    [AvaloniaFact]
    public void CopyAsTextPutsTheListOnTheClipboardAndSaysSo()
    {
        var book = ExpeditionPanel.NewBook();
        var expedition = ExpeditionPanel.Written(book, "Colonia run", new ExpeditionStop("Sol") { Note = "Start" }, new ExpeditionStop("Maia"));
        var clipboard = new RecordingClipboard();
        var surface = Opened(book, expedition, clipboard: clipboard);

        surface.Press("COPY AS TEXT");

        ExpeditionPanel.Until(() => surface.Shows("Copied 2 stops as text."));
        Assert.Equal("System Name,Note\nSol,Start\nMaia,", clipboard.Last);
        surface.Window.Close();
    }

    [AvaloniaFact]
    public void TheHeadsetShowsTwentyFiveStopsAtATimeWithFilePressesDisabled()
    {
        var book = ExpeditionPanel.NewBook();
        var expedition = ExpeditionPanel.Written(
            book, "Guardian sites loop", [.. Enumerable.Range(1, 33).Select(n => new ExpeditionStop($"Synuefe {n}"))]);
        var surface = Opened(book, expedition, headset: true);

        Assert.True(surface.Shows("Synuefe 25"));
        Assert.False(surface.Shows("Synuefe 26"));
        Assert.True(surface.Shows("1–25 of 33"));
        Assert.False(surface.Buttons("SAVE TO A FILE")[0].IsEnabled);
        Assert.True(surface.Shows(ExpeditionPages.SaveOnDesktop));

        foreach (var button in surface.Page<ExpeditionPage>().GetVisualDescendants().OfType<Button>().Where(button => button.IsEffectivelyVisible && button.TemplatedParent is null))
        {
            Assert.True(button.Bounds.Height >= 44, $"{button.Content} is {button.Bounds.Height}px");
        }

        Assert.Null(ToolTip.GetTip(surface.Named("Move stop 2 up")));

        surface.Press("NEXT ►");

        Assert.True(surface.Shows("Synuefe 33"));
        Assert.True(surface.Shows("26–33 of 33"));
        Assert.False(surface.Buttons("NEXT ►")[0].IsEnabled);
        surface.Window.Close();
    }

    [AvaloniaFact]
    public void ShowOnGalaxyMapDrawsThisExpeditionEvenWhenAnotherIsActive()
    {
        var book = ExpeditionPanel.NewBook();
        var expedition = ExpeditionPanel.Written(
            book, "Colonia run", new ExpeditionStop("Sol") { Position = ExpeditionPanel.Sol }, new ExpeditionStop("Colonia") { Position = ExpeditionPanel.Colonia });
        ExpeditionPanel.Written(book, "Another", new ExpeditionStop("Maia") { Position = ExpeditionPanel.Maia });

        var state = new D47.Core.Journal.CommanderGameState(new D47.Core.Journal.CommanderIdentity(ExpeditionPanel.Fid, "Kestrel Vane"));
        var travel = new TravelLog(new D47.Core.Storage.MemoryFileSystem(), Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance);
        var page = new GalaxyMapPage(
            () => travel, () => state, () => D47.Core.Journal.NavRoute.None, () => null, _ => null, () => ExpeditionPanel.Now, headset: false,
            expeditions: book);
        PageText.Of(page, 700);

        page.ShowExpedition(expedition.Id);

        Assert.Equal("EXPEDITION: Colonia run", page.PlanName());
        Assert.Equal(expedition.Id, page.ChosenExpeditionId);
    }

    [AvaloniaFact]
    public void ShowOnGalaxyMapOpensTheMapOnThisExpedition()
    {
        var book = ExpeditionPanel.NewBook();
        var expedition = ExpeditionPanel.Written(
            book, "Colonia run", new ExpeditionStop("Sol") { Position = ExpeditionPanel.Sol }, new ExpeditionStop("Colonia") { Position = ExpeditionPanel.Colonia });
        ExpeditionPanel.Written(book, "Another", new ExpeditionStop("Maia") { Position = ExpeditionPanel.Maia });
        var surface = Opened(book, expedition, travel: new TravelLog(new D47.Core.Storage.MemoryFileSystem(), Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance));

        surface.Press("SHOW ON GALAXY MAP");

        Assert.Equal(RoutingPages.GalaxyMapRoot, surface.Panel.Nav.TrailOf(D47.Core.Interface.PanelTab.Astrometrics)[^1].Key);
        var map = surface.Page<GalaxyMapPage>();
        Assert.Equal(expedition.Id, map.ChosenExpeditionId);
        Assert.Equal("EXPEDITION: Colonia run", map.PlanName());
        surface.Window.Close();
    }

    [AvaloniaFact]
    public void AnArrivalTickedOffTheUiThreadRedrawsThePageAndKeepsAnOpenNote()
    {
        var book = ExpeditionPanel.NewBook();
        var expedition = ExpeditionPanel.Written(book, "Colonia run", new ExpeditionStop("Sol"), new ExpeditionStop("Maia"), new ExpeditionStop("Colonia"));
        var surface = Opened(book, expedition);

        ExpeditionPanel.Click(surface.Named("Edit the note for stop 3"));
        var note = surface.Page<ExpeditionPage>().GetVisualDescendants().OfType<TextBox>().Single();
        note.Text = "Jaques Station.";

        Task.Run(() => book.SetSkipped(expedition.Id, 0, true, ExpeditionPanel.Fid)).Wait();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        Assert.True(surface.Named("Un-skip stop 1").IsEffectivelyVisible);
        Assert.True(surface.Shows("stop 2"));
        Assert.Equal("Jaques Station.", surface.Page<ExpeditionPage>().GetVisualDescendants().OfType<TextBox>().Single().Text);
        surface.Window.Close();
    }

    private static string ExpeditionLegOf(StarPosition from, StarPosition to) => ExpeditionPages.LightYears(from.DistanceTo(to));
}
