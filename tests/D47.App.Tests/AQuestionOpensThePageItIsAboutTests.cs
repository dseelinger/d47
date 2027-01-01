using D47.App.Panel;
using D47.Core.Capabilities;
using D47.Core.Interface;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Ships;
using Xunit;

namespace D47.App.Tests;

/// <summary>A page named by a turn opens on every surface, past whatever each was showing (#575).</summary>
public class AQuestionOpensThePageItIsAboutTests
{
    private static readonly Engineer Farseer = EngineerDirectory.ByName("Felicity Farseer")!;

    private static readonly Engineer Tani = EngineerDirectory.ByName("Hera Tani")!;

    private static readonly FleetEntry Runner =
        new(null, new StoredShip(4, "krait_mkii", "Fixture Runner", "Fixture Nebula Point"), IsActive: false);

    private static PanelNavigator Surface()
    {
        var nav = new PanelNavigator();

        nav.Register(PanelTab.Transcript, new NavCrumb("transcript", "Transcript"));
        AssetsNav.Pages(nav, (LoadoutPages.FleetRoot, "Ships"), (EngineersPages.DirectoryRoot, "Engineers"));
        nav.Register(PanelTab.Search, new NavCrumb(StarSystemPage.RootKey, "System"));

        return nav;
    }

    private static void Open(PageRef page, params PanelNavigator[] navs) =>
        Open(page, _ => { }, navs);

    private static void Open(PageRef page, Action<long> openSystem, params PanelNavigator[] navs) =>
        PageTrail.OpenEverywhere(
            page,
            navs.Select(nav => (nav, (Action<Action>)(action => action()), (Action<long>?)openSystem, (Action<StarChartKind>?)null)),
            () => [Runner]);

    [Fact]
    public void AnEngineerOpensOnEverySurface()
    {
        var first = Surface();
        var second = Surface();

        Open(PageRef.Engineer(Farseer.Id), first, second);

        Assert.All([first, second], nav =>
        {
            Assert.Equal(PanelTab.Commander, nav.Tab);
            Assert.Equal(EngineersPages.WhoPrefix + Farseer.Id, nav.Trail[^1].Key);
            Assert.Equal(EngineersPages.DirectoryRoot, nav.PageKeyOf(PanelTab.Commander));
        });
    }

    [Fact]
    public void AnotherEngineersPageIsReplaced()
    {
        var nav = Surface();
        nav.Show(EngineersPages.DirectoryRoot);
        nav.Drill(EngineersPages.Crumb(Tani));

        Open(PageRef.Engineer(Farseer.Id), nav);

        Assert.Equal(
            [PanelTabNames.AssetsRoot, EngineersPages.DirectoryRoot, EngineersPages.WhoPrefix + Farseer.Id],
            nav.Trail.Select(crumb => crumb.Key));
    }

    [Fact]
    public void AShipOpensItsFleetPage()
    {
        var nav = Surface();

        Open(PageRef.Ship(4), nav);

        Assert.Equal(LoadoutPages.FleetRoot, nav.PageKeyOf(PanelTab.Commander));
        Assert.Equal(LoadoutPages.Ship(Runner).Key, nav.Trail[^1].Key);
    }

    [Fact]
    public void ASurfaceHoldingAModalPageDoesNotMove()
    {
        var held = Surface();
        held.Take(new NavCrumb("chooser", "Chooser"));
        var free = Surface();

        Open(PageRef.Engineer(Farseer.Id), held, free);

        Assert.Equal(PanelTab.Transcript, held.Tab);
        Assert.Equal("chooser", held.Trail[^1].Key);
        Assert.Equal(EngineersPages.WhoPrefix + Farseer.Id, free.Trail[^1].Key);
    }

    [Fact]
    public void ASavedRouteOpensBelowTheSavedRoutesList()
    {
        var nav = Surface();
        nav.Register(PanelTab.Astrometrics, new NavCrumb(RoutingPages.PlanRoot, "Plan"));
        nav.Declare(RoutingPages.PlanRoot, RoutingPages.SavedRoutesCrumb);

        Open(PageRef.SavedRoute("abc", "Tritium loop"), nav);

        Assert.Equal(PanelTab.Astrometrics, nav.Tab);
        Assert.Equal(
            [RoutingPages.PlanRoot, RoutingPages.SavedRoutesKey, RoutingPages.SavedPrefix + "abc"],
            nav.Trail.Select(crumb => crumb.Key));
    }

    [Fact]
    public void AShipNotInTheFleetMovesNothing()
    {
        var nav = Surface();

        Open(PageRef.Ship(99), nav);

        Assert.Equal(PanelTab.Transcript, nav.Tab);
        Assert.True(nav.AtRoot);
    }

    [Fact]
    public void ASystemOpensTheSystemRootOnEverySurface()
    {
        var first = Surface();
        var second = Surface();
        second.Show(EngineersPages.DirectoryRoot);
        var opened = new List<long>();

        Open(PageRef.System(633608311522), opened.Add, first, second);

        Assert.All([first, second], nav =>
        {
            Assert.Equal(PanelTab.Search, nav.Tab);
            Assert.Equal([StarSystemPage.RootKey], nav.Trail.Select(crumb => crumb.Key));
        });
        Assert.Equal([633608311522L, 633608311522L], opened);
    }

    [Fact]
    public void ASurfaceHoldingAModalPageOpensNoSystem()
    {
        var held = Surface();
        held.Take(new NavCrumb("chooser", "Chooser"));
        var opened = new List<long>();

        Open(PageRef.System(633608311522), opened.Add, held);

        Assert.Equal(PanelTab.Transcript, held.Tab);
        Assert.Empty(opened);
    }

    [Fact]
    public void ASurfaceWithNoSystemPageOpensNoSystem()
    {
        var nav = new PanelNavigator();
        nav.Register(PanelTab.Transcript, new NavCrumb("transcript", "Transcript"));
        var opened = new List<long>();

        Open(PageRef.System(633608311522), opened.Add, nav);

        Assert.Equal(PanelTab.Transcript, nav.Tab);
        Assert.Empty(opened);
    }
}
