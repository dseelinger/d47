using System.Reflection;
using Avalonia.Headless.XUnit;
using D47.App.Panel;
using D47.Core.Conversation;
using D47.Core.Interface;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.App.Tests;

/// <summary>The Galaxy map draws the shown Commander's active expedition in place of the plotted route (#2822).</summary>
public class TheGalaxyMapDrawsTheActiveExpeditionTests
{
    private const string Fid = "F1";

    private static readonly DateTimeOffset Now = new(2026, 12, 11, 12, 0, 0, TimeSpan.Zero);

    private static readonly StarPosition Sol = new(0, 0, 0);

    private static readonly StarPosition Maia = new(-81.78, -149.44, -343.38);

    private static readonly StarPosition Colonia = new(-9530.5, -910.28, 19808.1);

    private static ExpeditionBook Book() => new(
        "expeditions.json", new MemoryFileSystem(), NullLogger<ExpeditionBook>.Instance, () => Fid);

    private static Expedition Written(ExpeditionBook book, params ExpeditionStop[] stops)
    {
        var expedition = book.Create("Colonia run", Now);

        foreach (var stop in stops)
        {
            expedition = book.AddStop(expedition.Id, stop, Now, null)!;
        }

        return expedition;
    }

    private static GalaxyMapPage Page(ExpeditionBook book)
    {
        var state = new CommanderGameState(new CommanderIdentity(Fid, "Kestrel Vane"));
        var travel = new TravelLog(new MemoryFileSystem(), NullLogger.Instance);
        var page = new GalaxyMapPage(
            () => travel, () => state, () => NavRoute.None, () => null, _ => null, () => Now, headset: false,
            expeditions: book);

        PageText.Of(page, 700);

        return page;
    }

    private static GalaxyMapScene Scene(GalaxyMapPage page) =>
        (GalaxyMapScene)typeof(GalaxyMapView).GetField("_scene", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(page.Map())!;

    [AvaloniaFact]
    public void TheStopsAreDrawnInOrderAndTheBandNamesTheExpedition()
    {
        var book = Book();
        Written(book, new ExpeditionStop("Sol") { Position = Sol }, new ExpeditionStop("Maia") { Position = Maia }, new ExpeditionStop("Colonia") { Position = Colonia });
        var page = Page(book);

        page.ShowExpedition();

        Assert.Equal(["Sol", "Maia", "Colonia"], Scene(page).Route!.Select(stop => stop.System));
        Assert.True(page.PlanBand().IsVisible);
        Assert.Equal("EXPEDITION: Colonia run", page.PlanName());
    }

    [AvaloniaFact]
    public void AStopWithNoPositionIsLeftOffTheLine()
    {
        var book = Book();
        Written(book, new ExpeditionStop("Sol") { Position = Sol }, new ExpeditionStop("Unplaced"), new ExpeditionStop("Colonia") { Position = Colonia });
        var page = Page(book);

        page.ShowExpedition();

        Assert.Equal("EXPEDITION: Colonia run", page.PlanName());
        Assert.Equal(["Sol", "Unplaced", "Colonia"], Scene(page).Route!.Select(stop => stop.System));
        Assert.Equal(2, Scene(page).Route!.Count(stop => stop.Position is not null));
    }

    [AvaloniaFact]
    public void WithNoActiveExpeditionThePlottedRouteIsShown()
    {
        var book = Book();
        var page = Page(book);

        page.ShowExpedition();

        Assert.False(page.PlanBand().IsVisible);
        Assert.Equal(string.Empty, page.PlanName());
    }

    [AvaloniaFact]
    public void ArrivingAtTheNextStopMovesTheReachedMarkWithoutReopeningThePage()
    {
        var book = Book();
        var expedition = Written(book, new ExpeditionStop("Sol") { Position = Sol }, new ExpeditionStop("Maia") { Position = Maia }, new ExpeditionStop("Colonia") { Position = Colonia });
        var page = Page(book);

        page.ShowExpedition();
        Assert.Equal(-1, Scene(page).Reached);

        book.SetSkipped(expedition.Id, 0, true);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Assert.Equal(0, Scene(page).Reached);
    }

    [AvaloniaFact]
    public void ThePlottedRoutePressReturnsToThePlottedRoute()
    {
        var book = Book();
        Written(book, new ExpeditionStop("Sol") { Position = Sol }, new ExpeditionStop("Maia") { Position = Maia });
        var page = Page(book);

        page.ShowExpedition();
        ThePlanPageOffersTheGalaxyMapTests.Press(page.PlottedRoute());

        Assert.False(page.PlanBand().IsVisible);
    }
}
