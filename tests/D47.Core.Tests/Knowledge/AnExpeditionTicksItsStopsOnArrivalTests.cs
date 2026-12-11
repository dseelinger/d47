using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Storage;
using D47.Core.Tests.Journal;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Knowledge;

public class AnExpeditionTicksItsStopsOnArrivalTests
{
    private const string Path = "expeditions.json";

    private const string Fid = "F1";

    private static readonly DateTimeOffset Start = new(2026, 12, 11, 9, 0, 0, TimeSpan.Zero);

    private static readonly Dictionary<string, (long Address, StarPosition Position)> Places = new()
    {
        ["Sol"] = (10477373803, new StarPosition(0, 0, 0)),
        ["Colonia"] = (3238296097059, new StarPosition(-9530.5, -910.28125, 19808.125)),
        ["Maia"] = (1458309141194, new StarPosition(-81.78125, -149.4375, -343.375)),
    };

    private readonly MemoryFileSystem _files = new();

    private static DateTimeOffset At(int minute) => Start.AddMinutes(minute);

    /// <summary>A store read from the file, as at a start of d47.</summary>
    private ExpeditionBook Book()
    {
        var book = new ExpeditionBook(Path, _files, NullLogger<ExpeditionBook>.Instance, () => Fid);
        book.Load();
        return book;
    }

    private static Expedition Written(ExpeditionBook book, params string[] systems)
    {
        var expedition = book.Create("Run", Start);

        foreach (var system in systems)
        {
            expedition = book.AddStop(expedition.Id, new ExpeditionStop(system), Start, null)!;
        }

        return expedition;
    }

    private static JournalEvent Event(int minute, string system, string kind = "FSDJump", bool placed = true)
    {
        var (address, position) = Places[system];
        var fields = placed
            ? FormattableString.Invariant($", \"SystemAddress\":{address}, \"StarPos\":[{position.X},{position.Y},{position.Z}]")
            : string.Empty;
        var line = $$"""{ "timestamp":"{{At(minute):yyyy-MM-ddTHH:mm:ssZ}}", "event":"{{kind}}", "StarSystem":"{{system}}"{{fields}} }""";

        return JournalEvent.TryParse(line, NullLogger.Instance, out var parsed)
            ? parsed!
            : throw new InvalidOperationException("bad journal fixture");
    }

    private static JournalLocation Standing(string system) =>
        new(system, null, false, null) { SystemAddress = Places[system].Address, StarPos = Places[system].Position };

    /// <summary>The minute each stop was arrived at, null where it was not.</summary>
    private static double?[] Minutes(Expedition? expedition) =>
        [.. expedition!.Stops.Select(stop => (stop.ArrivedAt - Start)?.TotalMinutes)];

    [Theory]
    [InlineData("FSDJump")]
    [InlineData("CarrierJump")]
    [InlineData("Location")]
    public void AnArrivalTicksTheStopAtTheEventsTime(string kind)
    {
        var book = Book();
        Written(book, "Sol", "Colonia");

        book.Apply([Event(5, "Sol", kind)], Fid);

        Assert.Equal([5, null], Minutes(book.Active()));
        Assert.Equal("Colonia", book.Active()!.Next!.System);
    }

    [Fact]
    public void ASystemListedTwiceIsTickedInOrder()
    {
        var book = Book();
        Written(book, "Sol", "Colonia", "Sol");

        book.Apply([Event(5, "Sol")], Fid);
        Assert.Equal([5, null, null], Minutes(book.Active()));

        book.Apply([Event(10, "Colonia"), Event(15, "Sol")], Fid);
        Assert.Equal([5, 10, 15], Minutes(book.Active()));
        Assert.Null(book.Active()!.Next);
    }

    [Fact]
    public void ALaterStopIsTickedAndTheEarlierOnesStayOpen()
    {
        var book = Book();
        Written(book, "Sol", "Maia", "Colonia");

        book.Apply([Event(5, "Colonia")], Fid);

        Assert.Equal([null, null, 5], Minutes(book.Active()));
        Assert.Equal(0, book.Active()!.NextIndex);
    }

    [Fact]
    public void LoggingInWhereTheCommanderAlreadyArrivedTicksNothing()
    {
        var book = Book();
        Written(book, "Sol", "Colonia", "Sol");

        book.Apply([Event(5, "Sol"), Event(60, "Sol", "Location")], Fid);

        Assert.Equal([5, null, null], Minutes(book.Active()));
    }

    [Fact]
    public void LoggingInAwayFromTheLastArrivalTicksTheNextListingOfThatSystem()
    {
        var book = Book();
        Written(book, "Sol", "Colonia", "Sol");

        book.Apply([Event(5, "Sol"), Event(10, "Colonia"), Event(60, "Sol", "Location")], Fid);

        Assert.Equal([5, 10, 60], Minutes(book.Active()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LoggingInWhereALaterStopWasAddedInPlaceTicksNothing(bool restarted)
    {
        var book = Book();
        var expedition = Written(book, "Colonia");
        book.Apply([Event(5, "Sol")], Fid);
        book.AddStop(expedition.Id, new ExpeditionStop("Sol"), At(6), Standing("Sol"));

        if (restarted)
        {
            book = Book();
        }

        book.Apply([Event(60, "Sol", "Location")], Fid);
        Assert.Equal([null, null], Minutes(book.Active()));

        book.Apply([Event(70, "Colonia"), Event(80, "Sol")], Fid);
        Assert.Equal([70, 80], Minutes(book.Active()));
    }

    [Fact]
    public void LoggingInWhereTheNextStopIsTicksItThoughTheCommanderWasAlreadyThere()
    {
        var book = Book();
        var expedition = Written(book, "Colonia", "Sol");
        book.SetSkipped(expedition.Id, 1, true);
        book.Apply([Event(5, "Sol")], Fid);
        book.SetSkipped(expedition.Id, 1, false);
        book.MoveStop(expedition.Id, 1, 0);

        book.Apply([Event(60, "Sol", "Location")], Fid);

        Assert.Equal([60, null], Minutes(book.Active()));
    }

    [Fact]
    public void ACarrierMovingWithoutTheCommanderTicksNothing()
    {
        var book = Book();
        Written(book, "Sol");

        book.Apply([Event(5, "Sol", "CarrierLocation")], Fid);

        Assert.Equal([null], Minutes(book.Active()));
    }

    [Fact]
    public void ALocationInAnOperationTicksNothing()
    {
        var book = Book();
        Written(book, "Sol");

        book.Apply([Event(5, "Sol", "Location") with { InOperation = true }], Fid);

        Assert.Equal([null], Minutes(book.Active()));
    }

    [Fact]
    public void AnEventFromBeforeTheExpeditionStartedTicksNothing()
    {
        var book = Book();
        Written(book, "Sol");

        book.Apply([Event(-1, "Sol")], Fid);

        Assert.Equal([null], Minutes(book.Active()));
    }

    [Fact]
    public void AnArrivalFillsTheAddressAndPositionTheStopLacks()
    {
        var book = Book();
        var expedition = Written(book, "Colonia");
        var own = new StarPosition(1, 2, 3);
        book.AddStop(expedition.Id, new ExpeditionStop("Maia") { Position = own }, Start, null);

        book.Apply([Event(5, "Colonia"), Event(10, "Maia")], Fid);

        var stops = book.Active()!.Stops;
        Assert.Equal(Places["Colonia"].Address, stops[0].SystemAddress);
        Assert.Equal(Places["Colonia"].Position, stops[0].Position);
        Assert.Equal(Places["Maia"].Address, stops[1].SystemAddress);
        Assert.Equal(own, stops[1].Position);
    }

    [Fact]
    public void ActivatingWhereTheNextStopIsTicksIt()
    {
        var book = Book();
        var expedition = Written(book, "Sol", "Colonia");
        book.Create("Another", At(1));

        book.Activate(expedition.Id, At(5), Standing("Sol"));

        Assert.Equal([5, null], Minutes(book.Active()));
        Assert.Equal(Places["Sol"].Address, book.Active()!.Stops[0].SystemAddress);
        Assert.Equal(Places["Sol"].Position, book.Active()!.Stops[0].Position);
    }

    [Fact]
    public void ActivatingWhereALaterStopIsTicksNothing()
    {
        var book = Book();
        var expedition = Written(book, "Sol", "Colonia");

        book.Activate(expedition.Id, At(5), Standing("Colonia"));

        Assert.Equal([null, null], Minutes(book.Active()));
    }

    [Fact]
    public void RestartingWhereTheFirstStopIsTicksIt()
    {
        var book = Book();
        var expedition = Written(book, "Sol", "Colonia");
        book.Apply([Event(5, "Sol"), Event(10, "Colonia"), Event(15, "Sol")], Fid);

        book.Restart(expedition.Id, At(20), Standing("Sol"));

        Assert.Equal([20, null], Minutes(book.Active()));
    }

    [Fact]
    public void AddingTheSystemTheCommanderIsInTicksItWhenItIsNext()
    {
        var book = Book();
        var expedition = Written(book);

        book.AddStop(expedition.Id, new ExpeditionStop("sol"), At(5), Standing("Sol"));
        book.AddStop(expedition.Id, new ExpeditionStop("Colonia"), At(6), Standing("Sol"));
        book.AddStop(expedition.Id, new ExpeditionStop("Sol"), At(7), Standing("Sol"));

        Assert.Equal([5, null, null], Minutes(book.Active()));
    }

    [Fact]
    public void AnInactiveExpeditionIsNotTickedWhereTheCommanderIs()
    {
        var book = Book();
        var expedition = Written(book, "Sol");
        book.Create("Another", At(1));

        book.Restart(expedition.Id, At(5), Standing("Sol"));
        book.AddStop(expedition.Id, new ExpeditionStop("Colonia"), At(6), Standing("Sol"));

        Assert.Equal([null, null], Minutes(book.Get(expedition.Id)));
    }

    [Fact]
    public void ASkippedStopIsNotNextAndIsNotTicked()
    {
        var book = Book();
        var expedition = Written(book, "Sol", "Colonia");

        book.SetSkipped(expedition.Id, 0, true);
        book.Apply([Event(5, "Sol")], Fid);

        Assert.Equal([null, null], Minutes(book.Active()));
        Assert.Equal("Colonia", book.Active()!.Next!.System);
    }

    [Fact]
    public void UnskippingAStopMakesItOpenAgain()
    {
        var book = Book();
        var expedition = Written(book, "Sol", "Colonia");

        book.SetSkipped(expedition.Id, 0, true);
        book.SetSkipped(expedition.Id, 0, false);
        Assert.Equal("Sol", book.Active()!.Next!.System);

        book.Apply([Event(5, "Sol")], Fid);
        Assert.Equal([5, null], Minutes(book.Active()));
    }

    [Fact]
    public void AStopMatchesByAddressWhenBothSidesHaveOne()
    {
        var book = Book();
        var expedition = Written(book);
        book.AddStop(expedition.Id, new ExpeditionStop("Sol") { SystemAddress = 1 }, Start, null);
        book.AddStop(expedition.Id, new ExpeditionStop("As written") { SystemAddress = Places["Sol"].Address }, Start, null);

        book.Apply([Event(5, "Sol")], Fid);

        Assert.Equal([null, 5], Minutes(book.Active()));
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData(10477373803, false)]
    public void AStopMatchesByNameWhenEitherSideHasNoAddress(long? address, bool placed)
    {
        var book = Book();
        var expedition = Written(book);
        book.AddStop(expedition.Id, new ExpeditionStop("SOL") { SystemAddress = address }, Start, null);

        book.Apply([Event(5, "Sol", placed: placed)], Fid);

        Assert.Equal([5], Minutes(book.Active()));
    }

    [Fact]
    public void AnInactiveExpeditionAndAnotherCommandersDoNotChange()
    {
        var book = Book();
        var inactive = Written(book, "Sol");
        var theirs = book.Create("Theirs", Start, "F2");
        book.AddStop(theirs.Id, new ExpeditionStop("Sol"), Start, null, frontierId: "F2");
        var active = Written(book, "Sol");

        book.Apply([Event(5, "Sol")], Fid);

        Assert.Equal([null], Minutes(book.Get(inactive.Id)));
        Assert.Equal([null], Minutes(book.Get(theirs.Id, "F2")));
        Assert.Equal([5], Minutes(book.Get(active.Id)));
    }

    [Fact]
    public void EventsBeforeAnyCommanderIsKnownTickNothing()
    {
        var book = Book();
        Written(book, "Sol");

        book.Apply([Event(5, "Sol")], null);

        Assert.Equal([null], Minutes(book.Active()));
    }

    [Fact]
    public void ReadingTheSameJournalAfterARestartTicksNothingMore()
    {
        JournalEvent[] journal = [Event(5, "Sol", "Location"), Event(10, "Colonia")];
        var first = Book();
        Written(first, "Sol", "Colonia", "Sol", "Colonia");
        first.Apply(journal, Fid);

        var second = Book();
        second.Apply(journal, Fid);

        Assert.Equal([5, 10, null, null], Minutes(second.Active()));
    }

    [Fact]
    public void AStopAddedAfterAVisitIsNotTickedByReadingThatVisitAgain()
    {
        JournalEvent[] journal = [Event(5, "Colonia"), Event(10, "Maia")];
        var first = Book();
        var expedition = Written(first, "Sol");
        first.Apply(journal, Fid);
        first.AddStop(expedition.Id, new ExpeditionStop("Colonia"), At(15), Standing("Maia"));

        var second = Book();
        second.Apply(journal, Fid);

        Assert.Equal([null, null], Minutes(second.Active()));
    }

    [Fact]
    public void AnExpeditionActivatedAfterAVisitIsNotTickedByReadingThatVisitAgain()
    {
        JournalEvent[] journal = [Event(5, "Colonia"), Event(10, "Maia")];
        var first = Book();
        var expedition = Written(first, "Colonia");
        first.Create("Another", At(1));
        first.Apply(journal, Fid);
        first.Activate(expedition.Id, At(15), Standing("Maia"));

        var second = Book();
        second.Apply(journal, Fid);

        Assert.Equal([null], Minutes(second.Active()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ArrivalsAreTickedAfterAClockThatWasAheadIsCorrected(bool restarted)
    {
        JournalEvent[] ahead = [Event(600, "Sol")];
        var book = Book();
        Written(book, "Sol", "Colonia");
        book.Apply(ahead, Fid);

        if (restarted)
        {
            book = Book();
            book.Apply(ahead, Fid);
        }

        book.Apply([Event(10, "Colonia")], Fid);

        Assert.Equal([600, 10], Minutes(book.Active()));
    }

    [Fact]
    public void AnArrivalWhileD47WasClosedIsTickedWhenTheJournalIsRead()
    {
        var first = Book();
        Written(first, "Sol", "Colonia");
        first.Apply([Event(5, "Sol")], Fid);

        var second = Book();
        second.Apply([Event(5, "Sol"), Event(10, "Colonia")], Fid);

        Assert.Equal([5, 10], Minutes(second.Active()));
    }

    [Fact]
    public void TheFileIsWrittenAndChangedRaisedOnlyWhenAStopIsTicked()
    {
        var book = Book();
        Written(book, "Sol", "Colonia");
        var raised = 0;
        book.Changed += () => raised++;
        var before = _files.Stat(Path);

        book.Apply([Event(5, "Maia"), Event(6, "Sol", "CarrierLocation")], Fid);
        Assert.Equal(0, raised);
        Assert.Equal(before, _files.Stat(Path));

        book.Apply([Event(10, "Sol"), Event(15, "Colonia")], Fid);
        Assert.Equal(1, raised);
        Assert.NotEqual(before, _files.Stat(Path));
    }

    [Fact]
    public void TheJournalTickTicksAStop()
    {
        var fixture = new JournalTickFixture();
        fixture.Write($$"""{ "timestamp":"{{At(0):yyyy-MM-ddTHH:mm:ssZ}}", "event":"Commander", "FID":"{{Fid}}", "Name":"Fixture" }""");
        fixture.Tick.Fold(fixture.Next());
        Written(fixture.Expeditions, "Sol");

        fixture.Write(Event(5, "Sol").Raw.GetRawText());
        fixture.Tick.Fold(fixture.Next());

        Assert.Equal([5], Minutes(fixture.Expeditions.Active(Fid)));
    }
}
