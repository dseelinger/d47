using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D47.App.Controls;
using D47.App.Panel;
using D47.Core.Conversation;
using D47.Core.Interface;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.App.Tests;

/// <summary>Add a stop and Import a list, below Expeditions (#2824).</summary>
public sealed class AStopIsAddedOrImportedFromItsOwnPageTests
{
    private static ExpeditionPanel OpenedAt(ExpeditionBook book, NavCrumb crumb, IStarSystemService? systems = null, bool headset = false, TravelLog? travel = null, BookmarkStore? bookmarks = null)
    {
        var surface = ExpeditionPanel.Open(book, headset, systems, travel: travel, bookmarks: bookmarks);

        if (crumb.Key != ExpeditionPages.ImportKey)
        {
            var id = crumb.Key[(crumb.Key.IndexOf(':', StringComparison.Ordinal) + 1)..];
            surface.Panel.Nav.Drill(ExpeditionPages.ExpeditionCrumb(book.Get(id, ExpeditionPanel.Fid)!));
        }

        surface.Panel.Nav.Drill(crumb);
        Dispatcher.UIThread.RunJobs();

        return surface;
    }

    private static TextBox Box(ExpeditionPanel surface, string name) =>
        surface.Panel.GetVisualDescendants().OfType<TextBox>().First(box =>
            Avalonia.Automation.AutomationProperties.GetName(box) == name);

    [AvaloniaFact]
    public void ATypedNameIsLookedUpAndPlacedBeforeTheStopChosen()
    {
        var book = ExpeditionPanel.NewBook();
        var expedition = ExpeditionPanel.Written(book, "Colonia run", new ExpeditionStop("Sol"), new ExpeditionStop("Colonia"));
        var surface = OpenedAt(book, ExpeditionPages.AddStopCrumb(expedition), new Systems());

        Box(surface, "System, required").Text = "maia";
        Dispatcher.UIThread.RunJobs();

        Pick(surface.Panel.GetVisualDescendants().OfType<InlinePicker>().Single(), "Before stop 2, Colonia");

        Assert.True(surface.Shows("Adds maia as stop 2 of 3."));

        Box(surface, "Note").Text = "The Pleiades.";
        surface.Press("ADD");

        ExpeditionPanel.Until(() => book.Get(expedition.Id, ExpeditionPanel.Fid)!.Stops.Count == 3);

        var added = book.Get(expedition.Id, ExpeditionPanel.Fid)!.Stops[1];
        Assert.Equal("Maia", added.System);
        Assert.Equal(ExpeditionPanel.Maia, added.Position);
        Assert.Equal("The Pleiades.", added.Note);
        surface.Window.Close();
    }

    [AvaloniaFact]
    public void WhereIAmAddsTheCurrentSystemAtTheEnd()
    {
        var book = ExpeditionPanel.NewBook();
        var expedition = ExpeditionPanel.Written(book, "Colonia run", new ExpeditionStop("Maia"));
        var surface = OpenedAt(book, ExpeditionPages.AddStopCrumb(expedition));

        surface.Panel.GetVisualDescendants().OfType<Segment>().Single().PressOption(3);
        Dispatcher.UIThread.RunJobs();

        Assert.True(surface.Shows("CURRENT SYSTEM"));

        surface.Press("ADD");

        ExpeditionPanel.Until(() => book.Get(expedition.Id, ExpeditionPanel.Fid)!.Stops.Count == 2);
        Assert.Equal("Sol", book.Get(expedition.Id, ExpeditionPanel.Fid)!.Stops[1].System);
        surface.Window.Close();
    }

    [AvaloniaFact]
    public void TheBookmarkChoicesListTheMostVisitedSystemFirst()
    {
        var bookmarks = new BookmarkStore("bookmarks.json", new MemoryFileSystem(), NullLogger<BookmarkStore>.Instance);
        bookmarks.Add(ExpeditionPanel.Fid, "Often", "Deciat", ExpeditionPanel.Now.AddDays(-1));
        bookmarks.Add(ExpeditionPanel.Fid, "Never", "Maia", ExpeditionPanel.Now);

        var travel = new TravelLog(new MemoryFileSystem(), NullLogger.Instance);
        travel.Fold(
        [
            "{\"timestamp\":\"2026-12-01T09:00:00Z\",\"event\":\"LoadGame\",\"FID\":\"" + ExpeditionPanel.Fid + "\"}",
            "{\"timestamp\":\"2026-12-01T10:00:00Z\",\"event\":\"FSDJump\",\"StarSystem\":\"Deciat\",\"SystemAddress\":5,\"StarPos\":[1,2,3]}",
        ]);
        travel.FoldHistory([]);

        var book = ExpeditionPanel.NewBook();
        var expedition = ExpeditionPanel.Written(book, "Colonia run", new ExpeditionStop("Sol"));
        var surface = OpenedAt(book, ExpeditionPages.AddStopCrumb(expedition), travel: travel, bookmarks: bookmarks);

        surface.Panel.GetVisualDescendants().OfType<Segment>().Single().PressOption(1);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(
            ["Often", "Never"],
            surface.Panel.GetVisualDescendants().OfType<Button>()
                .Select(Avalonia.Automation.AutomationProperties.GetName)
                .Where(name => name is "Often" or "Never"));
        surface.Window.Close();
    }

    [AvaloniaFact]
    public void AListOfMoreThanFiveHundredStopsIsRefusedOnTheBox()
    {
        var book = ExpeditionPanel.NewBook();
        var surface = OpenedAt(book, ExpeditionPages.ImportCrumb);

        Box(surface, "Name, required").Text = "Too long";
        Box(surface, "The list, required").Text = string.Join("\n", Enumerable.Range(1, 612).Select(n => $"System {n}"));
        Dispatcher.UIThread.RunJobs();

        Assert.True(surface.Shows(ExpeditionList.Parse(string.Join("\n", Enumerable.Range(1, 612).Select(n => $"System {n}"))).Refusal!));
        Assert.False(surface.Buttons("IMPORT")[0].IsEnabled);
        Assert.Contains(D47.App.Theming.FieldMessage.ErrorClass, Box(surface, "The list, required").Classes);
        surface.Window.Close();
    }

    [AvaloniaFact]
    public void AnImportMakesANewExpeditionAndOpensItWithTheStopsNotFound()
    {
        var book = ExpeditionPanel.NewBook();
        var surface = OpenedAt(book, ExpeditionPages.ImportCrumb, new Systems());

        Box(surface, "Name, required").Text = "Pleiades tour";
        Box(surface, "The list, required").Text = "System Name,Note\nSol,Start here\nMaia,\nKashyapa Reach,Polo Harbour";
        Dispatcher.UIThread.RunJobs();

        Assert.True(surface.Shows("4 lines · 3 stops · 2 with a note"));

        surface.Press("IMPORT 3 STOPS");

        ExpeditionPanel.Until(() => surface.Panel.GetVisualDescendants().OfType<ExpeditionPage>().Any());

        var made = Assert.Single(book.For(ExpeditionPanel.Fid));
        Assert.Equal("Pleiades tour", made.Name);
        Assert.Equal(["Sol", "Maia", "Kashyapa Reach"], made.Stops.Select(stop => stop.System));
        Assert.True(surface.Shows("1 STOP HAS NO POSITION"));
        Assert.True(surface.Shows("D47 found no system called Kashyapa Reach."));
        Assert.Equal(["Expeditions", "Pleiades tour"], surface.Panel.Nav.TrailOf(PanelTab.Astrometrics).Select(crumb => crumb.Word));
        surface.Window.Close();
    }

    [AvaloniaFact]
    public void ACancelledLookupAddsNothing()
    {
        var book = ExpeditionPanel.NewBook();
        var expedition = ExpeditionPanel.Written(book, "Colonia run", new ExpeditionStop("Sol"));
        var systems = new Systems { Hold = new TaskCompletionSource() };
        var surface = OpenedAt(book, ExpeditionPages.ImportIntoCrumb(expedition), systems);

        Box(surface, "The list, required").Text = "Maia\nColonia";
        Dispatcher.UIThread.RunJobs();
        surface.Press("IMPORT 2 STOPS");

        ExpeditionPanel.Until(() => surface.Shows("Looking up 2 systems…"));
        Assert.False(surface.Buttons("IMPORT 2 STOPS")[0].IsEnabled);

        surface.Press("CANCEL");
        systems.Hold.SetResult();
        Thread.Sleep(50);
        Dispatcher.UIThread.RunJobs();

        Assert.Single(book.Get(expedition.Id, ExpeditionPanel.Fid)!.Stops);
        surface.Window.Close();
    }

    [AvaloniaFact]
    public void TheHeadsetDrawsOpenAFileDisabledAndKeepsPaste()
    {
        var book = ExpeditionPanel.NewBook();
        var surface = OpenedAt(book, ExpeditionPages.ImportCrumb, headset: true);

        Assert.False(surface.Buttons("OPEN A FILE")[0].IsEnabled);
        Assert.True(surface.Buttons("PASTE FROM CLIPBOARD")[0].IsEnabled);
        Assert.True(surface.Shows(ExpeditionPages.OpenOnDesktop));
        surface.Window.Close();
    }

    private static void Pick(InlinePicker picker, string label)
    {
        ExpeditionPanel.Click(picker.GetVisualDescendants().OfType<Button>().Single(button => button.Name == InlinePicker.ButtonName));
        ExpeditionPanel.Click(picker.GetVisualDescendants().OfType<Button>().Single(button =>
            button.Classes.Contains(InlinePicker.OptionClass) && Avalonia.Automation.AutomationProperties.GetName(button) == label));
    }

    private sealed class Systems : StubStarSystemService
    {
        public TaskCompletionSource? Hold { get; init; }

        public override async Task<IReadOnlyList<SystemNameMatch>> MatchNamesAsync(string typed, CancellationToken cancellationToken)
        {
            if (Hold is { } hold)
            {
                await hold.Task.WaitAsync(cancellationToken);
            }

            return typed.ToUpperInvariant() switch
            {
                "SOL" => [new SystemNameMatch("Sol", 10477373803, ExpeditionPanel.Sol)],
                "MAIA" => [new SystemNameMatch("Maia", 2, ExpeditionPanel.Maia)],
                _ => [],
            };
        }

        public override Task<IReadOnlyList<SystemNameMatch>> PrefixNamesAsync(string typed, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<SystemNameMatch>>([]);
    }
}
