using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Knowledge;

public class EachExpeditionIsKeptAsItWasWrittenTests
{
    private const string Path = "expeditions.json";

    private static readonly DateTimeOffset At = new(2026, 12, 11, 9, 0, 0, TimeSpan.Zero);

    private readonly MemoryFileSystem _files = new();

    private string _shown = "F1";

    /// <summary>A store read from the file, as at a start of d47.</summary>
    private ExpeditionBook Book()
    {
        var book = new ExpeditionBook(Path, _files, NullLogger<ExpeditionBook>.Instance, () => _shown);
        book.Load();
        return book;
    }

    private static Expedition Written(ExpeditionBook book, string name, params string[] systems)
    {
        var expedition = book.Create(name, At);

        foreach (var system in systems)
        {
            expedition = book.AddStop(expedition.Id, new ExpeditionStop(system), At, null)!;
        }

        return expedition;
    }

    private static JournalEvent Jump(string system) =>
        JournalEvent.TryParse(
            $$"""{"timestamp":"{{At.AddMinutes(5):O}}","event":"FSDJump","StarSystem":"{{system}}","SystemAddress":7,"StarPos":[1.5,-2.25,3]}""",
            NullLogger.Instance,
            out var parsed)
            ? parsed!
            : throw new InvalidOperationException("bad journal fixture");

    private static IEnumerable<string> Systems(Expedition? expedition) => expedition!.Stops.Select(stop => stop.System);

    [Fact]
    public void ASecondExpeditionLeavesTheFirstUnchangedAcrossARestart()
    {
        var book = Book();
        var first = Written(book, "First", "Sol", "Maia", "Colonia");
        book.SetNote(first.Id, 1, "Refuel here");
        book.SetSkipped(first.Id, 1, true);
        book.Apply([Jump("Sol")], "F1");
        var before = book.Get(first.Id)!;

        var second = Written(book, "Second", "Sol");
        var again = Book();

        var kept = again.Get(first.Id)!;
        Assert.Equal(before.Stops, kept.Stops);
        Assert.Equal(new StarPosition(1.5, -2.25, 3), kept.Stops[0].Position);
        Assert.Equal(At.AddMinutes(5), kept.Stops[0].ArrivedAt);
        Assert.Equal("Refuel here", kept.Stops[1].Note);
        Assert.True(kept.Stops[1].Skipped);
        Assert.Equal(("First", At, "F1"), (kept.Name, kept.StartedAt, kept.FrontierId));
        Assert.Equal([first.Id, second.Id], again.For().Select(expedition => expedition.Id));
        Assert.Equal(second.Id, again.Active()!.Id);
    }

    [Fact]
    public void OnlyOneExpeditionIsActive()
    {
        var book = Book();
        var first = Written(book, "First");
        var second = Written(book, "Second");
        Assert.Equal(second.Id, book.Active()!.Id);

        Assert.True(book.Activate(first.Id, At, null)!.Active);

        Assert.Equal([first.Id], book.For().Where(expedition => expedition.Active).Select(expedition => expedition.Id));
    }

    [Fact]
    public void EachCommanderHasTheirOwnExpeditions()
    {
        var book = Book();
        var mine = Written(book, "Mine");
        _shown = "F2";
        var theirs = Written(book, "Theirs");

        Assert.Equal([theirs.Id], book.For().Select(expedition => expedition.Id));
        Assert.Null(book.Get(mine.Id));
        Assert.Null(book.Rename(mine.Id, "Taken"));
        Assert.Null(book.Activate(mine.Id, At, null));
        Assert.False(book.Delete(mine.Id));
        Assert.Equal(mine.Id, book.Active("F1")!.Id);
        Assert.Equal(theirs.Id, book.Active()!.Id);
    }

    [Fact]
    public void ADeletedExpeditionIsGoneAfterARestartAndNoneTakesItsPlace()
    {
        var book = Book();
        var first = Written(book, "First");
        var second = Written(book, "Second");

        Assert.True(book.Delete(second.Id));

        var again = Book();
        Assert.Equal([first.Id], again.For().Select(expedition => expedition.Id));
        Assert.Null(again.Active());
    }

    [Fact]
    public void ANameIsTrimmedAndCanBeChanged()
    {
        var book = Book();
        var expedition = book.Create("  Core  ", At);

        Assert.Equal("Core", expedition.Name);
        Assert.Equal("Core and back", book.Rename(expedition.Id, " Core and back ")!.Name);
        Assert.Throws<ArgumentException>(() => book.Rename(expedition.Id, " "));
        Assert.Throws<ArgumentException>(() => book.Create(string.Empty, At));
    }

    [Fact]
    public void AStopIsAddedAtAnIndexOrAtTheEnd()
    {
        var book = Book();
        var expedition = Written(book, "Run", "Sol", "Colonia");

        Assert.Equal(["Sol", "Maia", "Colonia"], Systems(book.AddStop(expedition.Id, new ExpeditionStop(" Maia "), At, null, 1)));
        Assert.Equal(["Sol", "Maia", "Colonia", "Sol"], Systems(book.AddStop(expedition.Id, new ExpeditionStop("Sol"), At, null)));
        Assert.Null(book.AddStop(expedition.Id, new ExpeditionStop("Sol"), At, null, 5));
        Assert.Null(book.AddStop(expedition.Id, new ExpeditionStop("Sol"), At, null, -1));
    }

    [Fact]
    public void AnAddedStopIsOpen()
    {
        var book = Book();
        var expedition = Written(book, "Run");

        var added = book.AddStop(expedition.Id, new ExpeditionStop("Sol") { ArrivedAt = At, Skipped = true, Note = " " }, At, null)!;

        Assert.Equal(new ExpeditionStop("Sol"), added.Next);
    }

    [Fact]
    public void AStopIsRemoved()
    {
        var book = Book();
        var expedition = Written(book, "Run", "Sol", "Maia", "Colonia");

        Assert.Equal(["Sol", "Colonia"], Systems(book.RemoveStop(expedition.Id, 1)));
        Assert.Null(book.RemoveStop(expedition.Id, 2));
    }

    [Theory]
    [InlineData(0, 2, "Maia,Colonia,Sol")]
    [InlineData(2, 0, "Colonia,Sol,Maia")]
    [InlineData(1, 1, "Sol,Maia,Colonia")]
    public void AMovedStopTakesTheIndexGiven(int from, int to, string order)
    {
        var book = Book();
        var expedition = Written(book, "Run", "Sol", "Maia", "Colonia");

        Assert.Equal(order.Split(','), Systems(book.MoveStop(expedition.Id, from, to)));
        Assert.Null(book.MoveStop(expedition.Id, from, 3));
        Assert.Null(book.MoveStop(expedition.Id, -1, to));
    }

    [Fact]
    public void ABlankNoteClearsTheNote()
    {
        var book = Book();
        var expedition = Written(book, "Run", "Sol");

        Assert.Equal("Sell data", book.SetNote(expedition.Id, 0, " Sell data ")!.Stops[0].Note);
        Assert.Null(book.SetNote(expedition.Id, 0, " ")!.Stops[0].Note);
        Assert.Null(book.SetNote(expedition.Id, 1, "Nowhere"));
        Assert.Null(book.SetSkipped(expedition.Id, 1, true));
    }

    [Fact]
    public void RestartingOpensEveryStopAndKeepsTheRest()
    {
        var book = Book();
        var expedition = Written(book, "Run", "Sol", "Maia");
        book.SetNote(expedition.Id, 1, "Refuel here");
        book.SetSkipped(expedition.Id, 1, true);
        book.Apply([Jump("Sol")], "F1");

        var restarted = book.Restart(expedition.Id, At.AddHours(1), null)!;

        Assert.All(restarted.Stops, stop => Assert.True(stop.IsOpen));
        Assert.Equal(At.AddHours(1), restarted.StartedAt);
        Assert.Equal(7, restarted.Stops[0].SystemAddress);
        Assert.Equal("Refuel here", restarted.Stops[1].Note);
    }

    [Fact]
    public void ALegIsMeasuredWhereBothEndsHaveAPosition()
    {
        var expedition = new Expedition
        {
            Stops =
            [
                new ExpeditionStop("Sol") { Position = StarPosition.Origin },
                new ExpeditionStop("Near") { Position = new StarPosition(3, 4, 0) },
                new ExpeditionStop("Unplaced"),
                new ExpeditionStop("Far") { Position = new StarPosition(0, 0, 10) },
            ],
        };

        Assert.Equal([5.0, null, null], expedition.LegDistances());
        Assert.Empty(new Expedition { Stops = [new ExpeditionStop("Sol")] }.LegDistances());
        Assert.Empty(new Expedition().LegDistances());
    }

    [Fact]
    public void EachChangeIsWrittenAndRaisesChanged()
    {
        var book = Book();
        var raised = 0;
        book.Changed += () => raised++;

        var id = book.Create("Run", At).Id;
        book.AddStop(id, new ExpeditionStop("Sol"), At, null);
        book.RemoveStop(id, 4);
        Assert.Equal(2, raised);
        Assert.Equal(["Sol"], Systems(Book().Get(id)));

        book.Delete(id);
        Assert.Equal(3, raised);
        Assert.Empty(Book().For());
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("""{ "expeditions": null, "lastArrivals": null }""")]
    [InlineData("""{ "expeditions": [null, { "id": null }, { "id": "a", "stops": null }], "lastArrivals": { "F1": null } }""")]
    public void AFileWithNothingReadableIsStartedAgain(string text)
    {
        _files.WriteText(Path, text);

        var book = Book();

        Assert.Empty(book.For());
        Assert.Equal("Run", book.Create("Run", At).Name);
        Assert.Single(Book().For());
    }
}
