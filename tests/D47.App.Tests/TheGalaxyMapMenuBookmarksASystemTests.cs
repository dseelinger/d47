using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D47.App.Panel;
using D47.Core;
using D47.Core.Configuration;
using D47.Core.Conversation;
using D47.Core.Interface;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using static D47.App.Tests.TheGalaxyMapDrawsWhereTheCommanderHasBeenTests;
using static D47.App.Tests.TheGalaxyMapMenuPinsASystemTests;

namespace D47.App.Tests;

/// <summary>The Galaxy map's menu in the window bookmarks a system, and edits or deletes the bookmarks in it; a bookmark replaces a pin (#2800).</summary>
public class TheGalaxyMapMenuBookmarksASystemTests
{
    private static readonly StarPosition Wregoe = new(-40.6, 37.2, 75.3);

    private static readonly StarPosition Hop4 = new(Wregoe.X - 72, Wregoe.Y, Wregoe.Z + 56 + (8 * Math.Sin(4)));

    private const string Here = "Wregoe TC-X b29-0";

    private static readonly DateTimeOffset Then = new(2026, 10, 1, 12, 0, 0, TimeSpan.Zero);

    private static IReadOnlyList<string> RowNames(GalaxyMapPage page) =>
        [.. Rows(page).Select(row => AutomationProperties.GetName(row) ?? string.Empty)];

    private static GalaxyMapLayersMemory Memory() =>
        new(new ViewStateStore(new AppPaths("memory"), new MemoryFileSystem(), NullLogger<ViewStateStore>.Instance));

    /// <summary>Layers with Pins on the map and ticked, as the first pin leaves them.</summary>
    private static GalaxyMapLayersMemory WithPins()
    {
        var memory = Memory();
        var layers = memory.Read();
        layers.Tick(StarChartKind.Pins, true);
        layers.Choose([.. layers.OnMap, StarChartKind.Pins]);
        memory.Write(layers);

        return memory;
    }

    private static GalaxyMapLayersMemory WithoutBookmarks()
    {
        var memory = Memory();
        var layers = memory.Read();
        layers.Choose(layers.OnMap.Where(kind => kind != StarChartKind.Bookmarks));
        memory.Write(layers);

        return memory;
    }

    [AvaloniaFact]
    public void ADrawnSystemOffersPinHereAndBookmarkAndEmptyMapGreysBookmark()
    {
        var game = Played();
        var (_, _, page) = InWindow(game);
        var map = page.Map();

        RightClick(map, map.Projected(Hop4));

        Assert.Equal([GalaxyMapPage.PinHere, GalaxyMapPage.Bookmark], RowNames(page));
        Assert.True(Row(page, GalaxyMapPage.Bookmark).IsEnabled);
        Assert.Equal(GalaxyMapPage.MenuWidth, Menu(page).Width);

        RightClick(map, new(map.Bounds.Width - 60, 60));

        Assert.Equal([GalaxyMapPage.PinHere, GalaxyMapPage.Bookmark], RowNames(page));
        Assert.False(Row(page, GalaxyMapPage.Bookmark).IsEnabled);
        Assert.Equal(GalaxyMapPage.NoSystemToBookmarkReason, Reason(page, GalaxyMapPage.Bookmark));
        Assert.Equal(GalaxyMapPage.MenuWidthWithReason, Menu(page).Width);
    }

    [AvaloniaFact]
    public void BookmarkOnADrawnSystemStoresItsNameAddressAndDrawnPositionAndSelectsIt()
    {
        var game = Played();
        var (window, _, page) = InWindow(game);
        var map = page.Map();

        RightClick(map, map.Projected(Wregoe));
        Press(window, Row(page, GalaxyMapPage.Bookmark));

        var bookmark = Assert.Single(game.Bookmarks.For("F1"));
        Assert.Equal(Here, bookmark.Name);
        Assert.Equal(Here, bookmark.System);
        Assert.Equal(Wregoe, bookmark.At);
        Assert.NotNull(bookmark.SystemAddress);
        Assert.Equal(game.Travel.Steps("F1").Last(step => step.System == Here).SystemAddress, bookmark.SystemAddress);

        Assert.False(Menu(page).IsVisible);
        Assert.Equal(Here, map.Selected!.Name);
        Assert.Equal($"Bookmarked {Here}.", page.StripReply());
        Assert.Empty(page.StripKinds());
        Assert.Contains(GalaxyMapMarkKind.Bookmark, map.Drawn.MarkKinds);
    }

    [AvaloniaFact]
    public void BookmarkOnAPinReplacesThePin()
    {
        var game = Played();
        game.Layers = WithPins();
        game.Pins.Add("F1", new Pin("Hop 4", 4_444, Hop4, Then));
        var (window, _, page) = InWindow(game);
        var map = page.Map();

        RightClick(map, map.Projected(Hop4));

        Assert.Equal([GalaxyMapPage.Bookmark, GalaxyMapPage.RemovePin], RowNames(page));

        Press(window, Row(page, GalaxyMapPage.Bookmark));

        Assert.Empty(game.Pins.For("F1"));
        var bookmark = Assert.Single(game.Bookmarks.For("F1"));
        Assert.Equal(4_444, bookmark.SystemAddress);
        Assert.Equal(Hop4, bookmark.At);
        Assert.Contains(GalaxyMapMarkKind.Bookmark, map.Drawn.MarkKinds);
        Assert.DoesNotContain(GalaxyMapMarkKind.Pin, map.Drawn.MarkKinds);

        // Deleting the bookmark does not bring the pin back.
        RightClick(map, map.Projected(Hop4));
        Press(window, Row(page, $"{GalaxyMapPage.DeleteWord} Hop 4"));

        Assert.Empty(game.Bookmarks.For("F1"));
        Assert.Empty(game.Pins.For("F1"));
    }

    [AvaloniaFact]
    public void TheStripsBookmarkTileAlsoReplacesThePin()
    {
        var game = Played();
        game.Pins.Add("F1", new Pin("Hop 4", null, Hop4, Then));
        game.Bookmarks.Add("F1", "Hop 4", "Hop 4", Then);
        var (window, _, page) = InWindow(game);
        var map = page.Map();

        map.Select(new GalaxyMapStar("Hop 4", Hop4));
        Dispatcher.UIThread.RunJobs();
        Press(window, Tile(page, GalaxyMapPage.Bookmark));

        Assert.Single(game.Bookmarks.For("F1"));
        Assert.Empty(game.Pins.For("F1"));
        Assert.Equal("Hop 4 is already bookmarked under that name. The Bookmarks page renames it.", page.StripReply());
    }

    [AvaloniaFact]
    public void ABookmarkNamedAfterTheSystemInAnotherSystemLeavesThePin()
    {
        var game = Played();
        game.Pins.Add("F1", new Pin("Hop 4", null, Hop4, Then));
        game.Bookmarks.Add("F1", "Hop 4", "Sol", Then);
        var (window, _, page) = InWindow(game);
        var map = page.Map();

        RightClick(map, map.Projected(Hop4));
        Press(window, Row(page, GalaxyMapPage.Bookmark));

        Assert.Single(game.Pins.For("F1"));
    }

    [AvaloniaFact]
    public void ABookmarkedSystemOffersEditAndDeleteForEachBookmarkNewestFirst()
    {
        var game = Played();
        game.Layers = WithPins();
        game.Pins.Add("F1", new Pin("Hop 4", null, Hop4, Then));
        game.Bookmarks.Add("F1", new Bookmark("Old haunt", "Hop 4", Then, IsGlobal: true));
        game.Bookmarks.Add("F1", new Bookmark("New haunt", "hop 4", Then.AddDays(1)));
        var (window, _, page) = InWindow(game);
        var map = page.Map();

        RightClick(map, map.Projected(Hop4));

        Assert.Equal(["Edit New haunt", "Delete New haunt", "Edit Old haunt", "Delete Old haunt", GalaxyMapPage.RemovePin], RowNames(page));
        Assert.Contains("destructive", Row(page, "Delete Old haunt").Classes);
        Assert.DoesNotContain("destructive", Row(page, "Edit Old haunt").Classes);
        Assert.Equal(GalaxyMapPage.MenuWidth, Menu(page).Width);

        // Both kinds are kept until one is acted on.
        Assert.Single(game.Pins.For("F1"));

        Press(window, Row(page, "Delete Old haunt"));

        Assert.DoesNotContain(game.Bookmarks.For("F2"), bookmark => bookmark.Name == "Old haunt");
        Assert.Equal("New haunt", Assert.Single(game.Bookmarks.For("F1")).Name);
        Assert.Single(game.Pins.For("F1"));
    }

    [AvaloniaFact]
    public void ALongBookmarkNameIsTrimmedInsideTheMenu()
    {
        var game = Played();
        game.Bookmarks.Add("F1", "The long way round past every star in the bubble", "Hop 4", Then);
        var (_, _, page) = InWindow(game);
        var map = page.Map();

        RightClick(map, map.Projected(Hop4));

        var row = Row(page, "Edit The long way round past every star in the bubble");
        var label = Assert.IsType<TextBlock>(row.Content);
        Assert.Equal(Avalonia.Media.TextTrimming.CharacterEllipsis, label.TextTrimming);
        Assert.True(row.Bounds.Width <= GalaxyMapPage.MenuWidth);
    }

    [AvaloniaFact]
    public void EditOpensTheBookmarksEditPageAndBackReturnsToTheMap()
    {
        var game = Played();
        game.Bookmarks.Add("F1", "Hop 4", "Hop 4", Then);
        var (window, panel, page) = InWindow(game);
        var map = page.Map();

        RightClick(map, map.Projected(Hop4));
        Press(window, Row(page, $"{GalaxyMapPage.EditWord} Hop 4"));

        Assert.Equal(BookmarksPage.EditKey(game.Bookmarks.For("F1")[0]), panel.Nav.Trail[^1].Key);
        Assert.Single(panel.GetVisualDescendants().OfType<BookmarkFormPage>());

        Assert.True(panel.Nav.Back());
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(RoutingPages.GalaxyMapRoot, panel.Nav.Trail[^1].Key);
        Assert.Single(panel.GetVisualDescendants().OfType<GalaxyMapPage>());
    }

    [AvaloniaFact]
    public void BookmarkPutsBookmarksOnTheMapTickedAndTheHeadsetFollows()
    {
        var game = Played();
        game.Layers = WithoutBookmarks();
        var (window, _, page) = InWindow(game);
        var (surface, _, headset) = OnThePanel(game);
        var map = page.Map();

        RightClick(map, map.Projected(Hop4));
        Press(window, Row(page, GalaxyMapPage.Bookmark));
        surface.Render();

        Assert.True(page.Switch("Bookmarks").IsChecked);
        Assert.True(game.Layers.Read().Ticked(StarChartKind.Bookmarks));
        Assert.Contains(GalaxyMapMarkKind.Bookmark, map.Drawn.MarkKinds);
        Assert.True(headset.Switch("Bookmarks").IsChecked);
        Assert.Contains(GalaxyMapMarkKind.Bookmark, headset.Map().Drawn.MarkKinds);
    }

    [AvaloniaFact]
    public void ABookmarkIsDrawnAtItsStoredPositionWithoutALookup()
    {
        var game = Played();
        game.GalaxyOffered = true;
        game.Bookmarks.Add("F1", new Bookmark("Far away", "Hop 4 Far", Then, At: Hop4 with { Y = 300 }));

        var (_, _, page) = InWindow(game);

        Assert.Contains(GalaxyMapMarkKind.Bookmark, page.Map().Drawn.MarkKinds);
        Assert.DoesNotContain("Hop 4 Far", game.Galaxy.PositionsAsked);
    }

    [AvaloniaFact]
    public void TheMenuOnABookmarkedSystemIsDrawnOverTheMap()
    {
        var game = Played();
        game.Layers = WithPins();
        game.Pins.Add("F1", new Pin("Hop 4", null, Hop4, Then));
        game.Bookmarks.Add("F1", "Hop 4", "Hop 4", Then);
        game.Bookmarks.Add("F1", "A very long bookmark name that will not fit the row", "Hop 4", Then.AddDays(1));
        var (window, _, page) = InWindow(game);
        var map = page.Map();

        RightClick(map, map.Projected(Hop4));

        using var frame = window.CaptureRenderedFrame()!;
        frame.SaveCapture("galaxy-map-menu-bookmarks.png");
    }
}
