using D47.Core.Checklists;
using D47.Core.Conversation;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Storage;
using D47.Core.Tests.Characters;
using D47.Core.Watches;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Adventures;

/// <summary>Each list store raises a typed event from the method that made the change, and not from a rename, an edit or a load (#2980).</summary>
public sealed class AListChangeRaisesItsActivityTests
{
    private static readonly DateTimeOffset At = DateTimeOffset.Parse("2026-12-21T19:00:00Z", System.Globalization.CultureInfo.InvariantCulture);

    private readonly MemoryFileSystem _files = new();

    private readonly MemoryInstall _install = new();

    private BookmarkStore Bookmarks() => new(@"C:\d47\data\bookmarks.json", _files, NullLogger<BookmarkStore>.Instance);

    [Fact]
    public void ABookmarkAddedOrDeletedIsRaisedAndARenameIsNot()
    {
        var store = Bookmarks();
        var added = new List<Bookmark>();
        var deleted = new List<Bookmark>();
        store.Added += added.Add;
        store.Deleted += deleted.Add;

        Assert.True(store.Add("F1", new Bookmark(" Home ", "Tionisla", At, BookmarkKind.Station, "Ray Gateway", SystemAddress: 1)));
        Assert.False(store.Add("F1", new Bookmark("Home", "Sol", At)));
        Assert.True(store.Rename("F1", "Home", "Work"));
        Assert.True(store.Update("F1", "Work", new Bookmark("Work", "Tionisla", At, Note: "Shipyard")));

        var bookmark = Assert.Single(added);
        Assert.Equal(("Home", "Tionisla", 1L), (bookmark.Name, bookmark.System, bookmark.SystemAddress!.Value));
        Assert.Empty(deleted);

        Assert.True(store.Delete("F1", "Work"));
        Assert.False(store.Delete("F1", "Work"));

        Assert.Equal("Tionisla", Assert.Single(deleted).System);
    }

    [Fact]
    public void LoadingBookmarksRaisesNothing()
    {
        Assert.True(Bookmarks().Add("F1", new Bookmark("Home", "Tionisla", At)));

        var reloaded = Bookmarks();
        var raised = 0;
        reloaded.Added += _ => raised++;
        reloaded.Load();

        Assert.Single(reloaded.For("F1"));
        Assert.Equal(0, raised);
    }

    [Fact]
    public void AnExpeditionCreatedAndAStopAddedAreRaisedAndARenameIsNot()
    {
        var book = new ExpeditionBook(@"C:\d47\data\expeditions.json", _files, NullLogger<ExpeditionBook>.Instance);
        var created = new List<Expedition>();
        var stops = new List<ExpeditionStop>();
        book.Created += created.Add;
        book.StopAdded += stops.Add;

        var expedition = book.Create("Out west", At, "F1");
        book.Rename(expedition.Id, "Further west", "F1");
        Assert.NotNull(book.AddStop(expedition.Id, new ExpeditionStop(" Tionisla ") { SystemAddress = 1 }, At, current: null, frontierId: "F1"));
        Assert.Null(book.AddStop(expedition.Id, new ExpeditionStop("Sol"), At, current: null, index: 9, frontierId: "F1"));
        Assert.Null(book.AddStop("missing", new ExpeditionStop("Sol"), At, current: null, frontierId: "F1"));

        Assert.Equal(expedition.Id, Assert.Single(created).Id);
        var stop = Assert.Single(stops);
        Assert.Equal(("Tionisla", 1L), (stop.System, stop.SystemAddress!.Value));
    }

    [Fact]
    public void AWatchAddedIsRaisedAndARefusedOrUpdatedOneIsNot()
    {
        var store = new WatchStore(@"C:\d47\data\watches.json", _files, NullLogger<WatchStore>.Instance);
        var added = new List<Watch>();
        store.Added += added.Add;

        var watch = new Watch(Guid.NewGuid(), "New Community Goal", WatchKind.NewCommunityGoal);
        Assert.Null(store.Add(watch));
        Assert.NotNull(store.Add(watch));
        Assert.Null(store.Update(watch with { Name = "Goals" }));

        Assert.Equal(watch.Id, Assert.Single(added).Id);
    }

    [Fact]
    public void ACharacterAddedIsRaisedAndAnEditIsNot()
    {
        var store = Characters.Characters.Store(_files);
        var created = new List<string>();
        store.Created += character => created.Add(character.Name);

        var vex = Characters.Characters.Aboard("Vex");
        Assert.Null(store.Set("F1", vex));
        Assert.Null(store.Set("F1", vex with { Notes = "Quiet." }));

        Assert.Equal(["Vex"], created);
    }

    [Fact]
    public void ALineTickedByHandIsRaisedOnce()
    {
        var (_, checklists) = Started();
        var line = Save(checklists, "Buy limpets", watch: null);
        var raised = 0;
        checklists.LineCompleted += () => raised++;

        Assert.True(checklists.Complete(line.Id).Changed);
        checklists.Complete(line.Id);

        Assert.Equal(1, raised);
    }

    [Fact]
    public void ALineTheJournalTicksThisTickIsRaised()
    {
        var (game, checklists) = Started();
        Save(checklists, "Go to LTT 7786", new ChecklistWatch(ChecklistWatchKind.Arrive, "LTT 7786") { Since = At });
        var raised = 0;
        checklists.LineCompleted += () => raised++;

        var jump = Jump(At.AddMinutes(5));
        game.Apply(jump);
        checklists.Poll(events: [jump]);

        Assert.Equal(1, raised);
    }

    [Fact]
    public void ALineFoundCompleteOnThePrimingTickIsNotRaised()
    {
        var game = Commander();
        var checklists = TestSurface.Checklists(_install.Paths, game, _files);
        Save(checklists, "Go to LTT 7786", new ChecklistWatch(ChecklistWatchKind.Arrive, "LTT 7786") { Since = At });
        var raised = 0;
        checklists.LineCompleted += () => raised++;

        var jump = Jump(At.AddMinutes(5));
        game.Apply(jump);
        checklists.Poll(announce: false, events: [jump]);

        Assert.Equal(ChecklistState.Done, Assert.Single(checklists.Document.Items).State);
        Assert.Equal(0, raised);
    }

    [Fact]
    public void ALineCompletedInAListChangedOutsideD47IsNotRaised()
    {
        var (game, checklists) = Started();
        Save(checklists, "Go to LTT 7786", new ChecklistWatch(ChecklistWatchKind.Arrive, "LTT 7786") { Since = At });
        var raised = 0;
        checklists.LineCompleted += () => raised++;

        // Another writer's copy of the store changes the file; this service's next poll reads it as arrived from outside.
        var outside = TestSurface.Checklists(_install.Paths, game, _files);
        outside.List.Save([ChecklistDocument.For("F1", "Jameson") with { Items = [.. checklists.Document.Items, Line("note-2", "Buy limpets", null)] }]);

        var jump = Jump(At.AddMinutes(5));
        game.Apply(jump);
        checklists.Poll(events: [jump]);

        Assert.Equal(0, raised);
    }

    private (GameStateStore Game, ChecklistService Checklists) Started()
    {
        var game = Commander();
        var checklists = TestSurface.Checklists(_install.Paths, game, _files);
        checklists.Poll(announce: false);
        return (game, checklists);
    }

    private static ChecklistItem Line(string key, string text, ChecklistWatch? watch) => new()
    {
        Key = key,
        Scope = ChecklistScope.Universal,
        Kind = ChecklistItemKind.Authored,
        Text = text,
        Watch = watch,
    };

    private static ChecklistItem Save(ChecklistService checklists, string text, ChecklistWatch? watch)
    {
        var item = Line("note-1", text, watch);
        checklists.List.Save([ChecklistDocument.For("F1", "Jameson") with { Items = [item] }]);
        return item;
    }

    private static GameStateStore Commander()
    {
        var game = new GameStateStore();
        game.Apply(Event("""{"timestamp":"2026-12-21T18:00:00Z","event":"Commander","FID":"F1","Name":"Jameson"}"""));
        return game;
    }

    private static JournalEvent Jump(DateTimeOffset when) => Event(
        $$"""
        {"timestamp":"{{when.UtcDateTime:yyyy-MM-ddTHH:mm:ssZ}}","event":"FSDJump","StarSystem":"LTT 7786","SystemAddress":633608311522,
         "StarPos":[7.96875,-41.90625,77.875]}
        """);

    private static JournalEvent Event(string json)
    {
        Assert.True(JournalEvent.TryParse(json.ReplaceLineEndings(" "), NullLogger.Instance, out var parsed));
        return parsed!;
    }
}
