using D47.Core.Conversation;
using D47.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Conversation;

/// <summary>A global bookmark is in every Commander's list, and a Commander's own bookmark of that name wins (#2792).</summary>
public class AGlobalBookmarkIsSeenByEveryCommanderTests
{
    private static readonly DateTimeOffset At = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly MemoryFileSystem _files = new();

    private string Path_ => Path.Combine(@"C:\d47-test", "bookmarks.json");

    private BookmarkStore Store() => new(Path_, _files, NullLogger<BookmarkStore>.Instance);

    private BookmarkStore Reloaded()
    {
        var store = Store();
        store.Load();

        return store;
    }

    private static Bookmark Global(string name, string system, DateTimeOffset? at = null) =>
        new(name, system, at ?? At, IsGlobal: true);

    [Fact]
    public void AGlobalBookmarkIsInTheListOfTwoFrontierIds()
    {
        var store = Store();

        Assert.True(store.Add("VEGA", Global("Home", "Shinrarta Dezhra")));

        Assert.Equal("Shinrarta Dezhra", Assert.Single(store.For("VEGA")).System);
        Assert.Equal("Shinrarta Dezhra", Assert.Single(store.For("OKAFOR")).System);
        Assert.All(store.For("OKAFOR"), bookmark => Assert.True(bookmark.IsGlobal));
    }

    [Fact]
    public void ACommandersOwnBookmarkOfTheSameNameHidesTheGlobalOne()
    {
        var store = Store();
        store.Add("OKAFOR", new Bookmark("Home", "Colonia", At));
        store.Add("VEGA", Global("Home", "Shinrarta Dezhra", At.AddDays(1)));

        var okafor = Assert.Single(store.For("OKAFOR"));

        Assert.Equal("Colonia", okafor.System);
        Assert.False(okafor.IsGlobal);
        Assert.Equal("Shinrarta Dezhra", Assert.Single(store.For("VEGA")).System);
        Assert.Equal("Shinrarta Dezhra", Assert.Single(store.For("THIRD")).System);
    }

    [Fact]
    public void ANameInTheVisibleListIsRefusedGlobalOnesIncluded()
    {
        var store = Store();
        store.Add("VEGA", Global("Home", "Sol"));

        Assert.False(store.Add("OKAFOR", new Bookmark("home", "Colonia", At)));
        Assert.False(store.Add("OKAFOR", Global("Home", "Colonia")));

        store.Add("OKAFOR", new Bookmark("Dock", "Colonia", At));

        Assert.False(store.Rename("OKAFOR", "Dock", "Home"));
    }

    [Fact]
    public void AnyCommanderCanRenameAGlobalBookmarkForEveryone()
    {
        var store = Store();
        store.Add("VEGA", Global("Home", "Sol"));

        Assert.True(store.Rename("OKAFOR", "Home", "Base"));

        Assert.Equal("Base", Assert.Single(store.For("VEGA")).Name);
        Assert.True(Assert.Single(store.For("OKAFOR")).IsGlobal);
    }

    [Fact]
    public void AnyCommanderCanDeleteAGlobalBookmarkForEveryone()
    {
        var store = Store();
        store.Add("VEGA", Global("Home", "Sol"));

        Assert.True(store.Delete("OKAFOR", "Home"));

        Assert.Empty(store.For("VEGA"));
        Assert.Empty(store.For("OKAFOR"));
    }

    [Fact]
    public void DeletingANameDeletesTheCommandersOwnBookmarkNotTheGlobalOne()
    {
        var store = Store();
        store.Add("OKAFOR", new Bookmark("Home", "Colonia", At));
        store.Add("VEGA", Global("Home", "Sol", At.AddDays(1)));

        Assert.True(store.Delete("OKAFOR", "Home"));

        Assert.Equal("Sol", Assert.Single(store.For("OKAFOR")).System);
        Assert.Equal("Sol", Assert.Single(store.For("VEGA")).System);
    }

    [Fact]
    public void UntickingGlobalMakesItTheBookmarkOfTheCommanderEditing()
    {
        var store = Store();
        store.Add("VEGA", Global("Home", "Sol"));

        Assert.True(store.Update("OKAFOR", "Home", new Bookmark("Home", "Sol", At)));

        Assert.Empty(store.For("VEGA"));
        Assert.False(Assert.Single(store.For("OKAFOR")).IsGlobal);
    }

    [Fact]
    public void TickingGlobalMovesAnOwnBookmarkToEveryone()
    {
        var store = Store();
        store.Add("VEGA", new Bookmark("Home", "Sol", At));

        Assert.True(store.Update("VEGA", "Home", Global("Home", "Sol")));

        Assert.True(Assert.Single(store.For("OKAFOR")).IsGlobal);
        Assert.Single(store.For("VEGA"));
    }

    [Fact]
    public void ANewestFirstListMixesOwnAndGlobalBookmarks()
    {
        var store = Store();
        store.Add("VEGA", new Bookmark("Old", "Sol", At));
        store.Add("OKAFOR", Global("Middle", "Sol", At.AddDays(1)));
        store.Add("VEGA", new Bookmark("New", "Sol", At.AddDays(2)));

        Assert.Equal(["New", "Middle", "Old"], store.For("VEGA").Select(bookmark => bookmark.Name));
    }

    [Fact]
    public void GlobalBookmarksSurviveARestartAndAnEditToAnOwnOne()
    {
        var store = Store();
        store.Add("VEGA", Global("Home", "Sol"));
        store.Add("OKAFOR", new Bookmark("Dock", "Colonia", At));

        var reloaded = Reloaded();
        reloaded.Add("OKAFOR", new Bookmark("Other", "Colonia", At));

        var again = Reloaded();

        Assert.True(Assert.Single(again.For("VEGA")).IsGlobal);
        Assert.Equal(["Dock", "Home", "Other"], again.For("OKAFOR").Select(bookmark => bookmark.Name).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void AFileWithNoGlobalListLoadsEveryBookmarkAsTheCommandersOwn()
    {
        _files.WriteText(
            Path_,
            """{"commanders":[{"frontierId":"F1","bookmarks":[{"name":"Home","system":"Sol","madeAt":"2026-01-01T00:00:00+00:00"}]}]}""");

        var store = Reloaded();

        Assert.False(Assert.Single(store.For("F1")).IsGlobal);
        Assert.Empty(store.For("F2"));
    }
}
