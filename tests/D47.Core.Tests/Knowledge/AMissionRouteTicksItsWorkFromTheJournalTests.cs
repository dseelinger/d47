using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Storage;
using D47.Core.Tests.Journal;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Knowledge;

public class AMissionRouteTicksItsWorkFromTheJournalTests
{
    private const string Path = "mission-route.json";

    private const string Fid = "F1";

    private static readonly DateTimeOffset Start = new(2026, 12, 11, 9, 0, 0, TimeSpan.Zero);

    private readonly MemoryFileSystem _files = new();

    /// <summary>A store read from the file, as at a start of d47.</summary>
    private MissionRouteBook Book(ILogger<MissionRouteBook>? logger = null)
    {
        var book = new MissionRouteBook(Path, _files, logger ?? NullLogger<MissionRouteBook>.Instance, () => Fid);
        book.Load();
        return book;
    }

    private MissionRouteBook BookWith(params MissionRouteStop[] stops)
    {
        var book = Book();
        book.Record(Plan(stops), Fid);
        return book;
    }

    private static MissionRoutePlan Plan(params MissionRouteStop[] stops) => new() { WorkedOutAt = Start, From = "Home", Stops = stops };

    private static MissionRouteStop Stop(string system, params MissionWorkLine[] work) => new(system, $"{system} Port", 10, work);

    private static MissionRouteStop Space(string system, params MissionWorkLine[] work) => new(system, null, 10, work);

    private static MissionWorkLine Buy(string symbol, int tonnes) => Goods(MissionWork.Buy, null, symbol, tonnes);

    private static MissionWorkLine Load(long id, string symbol, int tonnes) => Goods(MissionWork.Load, id, symbol, tonnes);

    private static MissionWorkLine HandIn(long id, string symbol, int tonnes) => Goods(MissionWork.HandIn, id, symbol, tonnes);

    private static MissionWorkLine HandIn(long id) => new(MissionWork.HandIn, id, $"Mission {id}");

    private static MissionWorkLine GoTo(long id) => new(MissionWork.GoTo, id, $"Mission {id}");

    private static MissionWorkLine See(long id) => new(MissionWork.See, id, $"Mission {id}");

    private static MissionWorkLine Goods(MissionWork kind, long? id, string symbol, int tonnes) =>
        new(kind, id, id is null ? null : $"Mission {id}") { Symbol = symbol, Commodity = symbol, Tonnes = tonnes };

    private static JournalEvent Event(int minute, string kind, string fields = "")
    {
        var line = $$"""{ "timestamp":"{{Start.AddMinutes(minute):yyyy-MM-ddTHH:mm:ssZ}}", "event":"{{kind}}"{{(fields.Length == 0 ? "" : ", " + fields)}} }""";

        return JournalEvent.TryParse(line, NullLogger.Instance, out var parsed)
            ? parsed!
            : throw new InvalidOperationException("bad journal fixture");
    }

    private static JournalEvent Bought(int minute, string type, int count) =>
        Event(minute, "MarketBuy", $"\"MarketID\":128, \"Type\":\"{type}\", \"Count\":{count}, \"BuyPrice\":10, \"TotalCost\":{count * 10}");

    private static JournalEvent Depot(int minute, long id, string update, string type, int count) =>
        Event(minute, "CargoDepot", $"\"MissionID\":{id}, \"UpdateType\":\"{update}\", \"CargoType\":\"{type}\", \"Count\":{count}");

    private static JournalEvent Mission(int minute, string kind, long id) => Event(minute, kind, $"\"MissionID\":{id}");

    private static JournalEvent Redirected(int minute, long id, string system, string station) =>
        Event(minute, "MissionRedirected", $"\"MissionID\":{id}, \"NewDestinationStation\":\"{station}\", \"NewDestinationSystem\":\"{system}\"");

    private static JournalEvent Jump(int minute, string system) => Event(minute, "FSDJump", $"\"StarSystem\":\"{system}\", \"SystemAddress\":1");

    private static JournalEvent Beacon(int minute) => Event(minute, "DataScanned", "\"Type\":\"$Datascan_TouristBeacon;\"");

    private static JournalEvent Login(int minute, string fid) => Event(minute, "LoadGame", $"\"FID\":\"{fid}\", \"Commander\":\"Fixture {fid}\"");

    private static JournalEvent Listed(int minute, params long[] ids) =>
        Event(minute, "Missions", $"\"Active\":[{string.Join(",", ids.Select(id => $"{{\"MissionID\":{id},\"Name\":\"Mission_Courier\"}}"))}], \"Failed\":[], \"Complete\":[]");

    private static bool[] Done(MissionRouteBook book) => [.. book.For()!.Plan.Stops.Select(stop => stop.IsDone)];

    [Fact]
    public void ABuyLineIsDoneWhenPurchasesAddUpToItsTonnes()
    {
        var book = BookWith(Stop("Alpha", Buy("consumertechnology", 48)), Stop("Beta", HandIn(1, "consumertechnology", 48)));

        book.Apply([Bought(1, "ConsumerTechnology", 20)], Fid);
        Assert.Equal([false, false], Done(book));
        Assert.Equal(20, book.For()!.Plan.Stops[0].Work[0].DoneTonnes);

        book.Apply([Bought(2, "tea", 28)], Fid);
        Assert.Equal([false, false], Done(book));

        book.Apply([Bought(3, "$ConsumerTechnology_Name;", 28)], Fid);
        Assert.Equal([true, false], Done(book));
        Assert.Equal("Beta", book.For()!.Next!.System);
    }

    [Fact]
    public void ALoadLineIsDoneWhenCollectionsAddUpToItsTonnes()
    {
        var book = BookWith(Stop("Alpha", Load(1, "tea", 30)), Stop("Beta", HandIn(1, "tea", 30)));

        book.Apply([Depot(1, 1, "Collect", "Tea", 10), Depot(2, 2, "Collect", "Tea", 30)], Fid);
        Assert.Equal([false, false], Done(book));

        book.Apply([Depot(3, 1, "Collect", "Tea", 20)], Fid);
        Assert.Equal([true, false], Done(book));
    }

    [Fact]
    public void AGoToLineIsDoneWhenEliteRedirectsTheMission()
    {
        var book = BookWith(Space("Alpha", GoTo(1), GoTo(2)), Stop("Home", HandIn(1), HandIn(2)));

        book.Apply([Redirected(1, 1, "Home", "Home Port")], Fid);
        Assert.Equal([true, false], book.For()!.Plan.Stops[0].Work.Select(line => line.Done));
        Assert.Equal([false, false], Done(book));

        book.Apply([Redirected(2, 2, "HOME", "HOME PORT")], Fid);
        Assert.Equal([true, false], Done(book));
        Assert.False(book.For()!.MissionsChanged);
    }

    [Fact]
    public void ASightIsDoneWhenATouristBeaconIsScannedInItsSystem()
    {
        var book = BookWith(Space("Alpha", See(1)), Space("Beta", See(1), GoTo(2)), Stop("Home", HandIn(1)));

        book.Apply([Jump(1, "Beta"), Beacon(2)], Fid);

        Assert.Equal([false, false, false], Done(book));
        Assert.Equal([true, false], book.For()!.Plan.Stops[1].Work.Select(line => line.Done));

        book.Apply([Jump(3, "Alpha")], Fid);
        book.Apply([Beacon(4)], Fid);

        Assert.Equal([true, false, false], Done(book));
    }

    [Fact]
    public void ARedirectToTheHandInFinishesTheSightsLeft()
    {
        var book = BookWith(Space("Alpha", See(1)), Space("Beta", See(1)), Stop("Home", HandIn(1)));

        book.Apply([Redirected(1, 1, "Home", "Home Port")], Fid);

        Assert.Equal([true, true, false], Done(book));
    }

    [Fact]
    public void ACargoHandInIsDoneWhenDeliveriesAddUpToItsTonnes()
    {
        var book = BookWith(Stop("Alpha", HandIn(1, "tea", 10)), Stop("Beta", Buy("tea", 20)), Stop("Alpha", HandIn(1, "tea", 20)));

        book.Apply([Depot(1, 1, "Deliver", "Tea", 15)], Fid);
        Assert.Equal([true, false, false], Done(book));
        Assert.Equal(5, book.For()!.Plan.Stops[2].Work[0].DoneTonnes);

        book.Apply([Depot(2, 1, "Deliver", "Tea", 15)], Fid);
        Assert.Equal([true, false, true], Done(book));
        Assert.Equal("Beta", book.For()!.Next!.System);
    }

    [Fact]
    public void AHandInWithNoTonnesIsDoneOnlyWhenTheMissionIsCompleted()
    {
        var book = BookWith(Stop("Alpha", HandIn(1)));

        book.Apply([Depot(1, 1, "Deliver", "Gold", 15)], Fid);
        Assert.Equal([false], Done(book));

        book.Apply([Mission(2, "MissionCompleted", 1)], Fid);
        Assert.Equal([true], Done(book));
        Assert.Null(book.For()!.Next);
    }

    [Fact]
    public void CompletingAMissionFinishesAllItsWorkButNotAPurchase()
    {
        var book = BookWith(
            Stop("Alpha", Load(1, "tea", 30)),
            Stop("Beta", Buy("fish", 10)),
            Space("Gamma", GoTo(1)),
            Stop("Delta", HandIn(1, "tea", 30)),
            Stop("Delta", HandIn(2)));

        book.Apply([Mission(1, "MissionCompleted", 1)], Fid);

        Assert.Equal([true, false, true, true, false], Done(book));
        Assert.False(book.For()!.MissionsChanged);
    }

    [Theory]
    [InlineData("FSDJump")]
    [InlineData("CarrierJump")]
    [InlineData("Location")]
    [InlineData("Docked")]
    public void ArrivingFinishesNothing(string kind)
    {
        var book = BookWith(Space("Alpha", GoTo(1), See(2)), Stop("Alpha", Buy("tea", 5), HandIn(1)));
        var before = book.For();

        book.Apply([Event(1, kind, "\"StarSystem\":\"Alpha\", \"SystemAddress\":1, \"StationName\":\"Alpha Port\", \"Docked\":true")], Fid);

        Assert.Same(before, book.For());
    }

    [Fact]
    public void AStationBoughtAtTwiceHasItsFirstVisitDoneAndItsSecondOpen()
    {
        var book = BookWith(
            Stop("Alpha", Buy("tea", 40)), Stop("Beta", HandIn(1, "tea", 40)),
            Stop("Alpha", Buy("tea", 30)), Stop("Beta", HandIn(1, "tea", 30)));

        book.Apply([Bought(1, "tea", 40)], Fid);

        Assert.Equal([true, false, false, false], Done(book));
    }

    [Fact]
    public void BuyingMoreThanAStopAsksForCountsTowardsTheNext()
    {
        var book = BookWith(Stop("Alpha", Buy("tea", 40), Buy("fish", 5)), Stop("Beta", Buy("tea", 30)));

        book.Apply([Bought(1, "tea", 50)], Fid);

        Assert.Equal([false, false], Done(book));
        Assert.True(book.For()!.Plan.Stops[0].Work[0].Done);
        Assert.Equal(10, book.For()!.Plan.Stops[1].Work[0].DoneTonnes);

        book.Apply([Bought(2, "tea", 20)], Fid);

        Assert.Equal([false, true], Done(book));
    }

    [Fact]
    public void AnEventNoLaterThanTheRouteChangesNothing()
    {
        var book = BookWith(Stop("Alpha", Buy("tea", 40)));
        var before = book.For();

        book.Apply([Bought(-1, "tea", 40), Mission(-1, "MissionAccepted", 9), Bought(0, "tea", 40)], Fid);

        Assert.Same(before, book.For());
    }

    [Fact]
    public void WorkDoneWhileTheRouteWasBeingWorkedOutCounts()
    {
        var book = Book();
        book.Apply([Bought(-1, "tea", 40), Jump(1, "Beta"), Bought(2, "tea", 15), Beacon(3)], Fid);
        book.Apply([Bought(3, "tea", 40)], "F2");

        book.Record(Plan(Stop("Alpha", Buy("tea", 40)), Space("Beta", See(1))), Fid);

        Assert.Equal(15, book.For()!.Plan.Stops[0].Work[0].DoneTonnes);
        Assert.Equal([false, true], Done(book));
    }

    [Fact]
    public void AcceptingAnotherMissionChangesTheMissions()
    {
        var book = BookWith(Stop("Alpha", HandIn(1)));

        book.Apply([Mission(1, "MissionAccepted", 2)], Fid);

        Assert.True(book.For()!.MissionsChanged);
    }

    [Theory]
    [InlineData("MissionFailed")]
    [InlineData("MissionAbandoned")]
    public void AMissionThatEndsUndoneLosesItsLinesAndItsEmptyStops(string kind)
    {
        var book = BookWith(Space("Alpha", GoTo(1)), Stop("Beta", HandIn(1), HandIn(2)), Stop("Gamma", Buy("tea", 5)));

        book.Apply([Mission(1, kind, 1)], Fid);

        var route = book.For()!;
        Assert.True(route.MissionsChanged);
        Assert.Equal(["Beta", "Gamma"], route.Plan.Stops.Select(stop => stop.System));
        Assert.Equal(2, Assert.Single(route.Plan.Stops[0].Work).MissionId);
        Assert.Equal([null, 10d], route.Plan.Stops.Select(stop => stop.Distance));
    }

    [Fact]
    public void AMissionNotOnTheRouteCanFailWithoutChangingIt()
    {
        var book = BookWith(Stop("Alpha", HandIn(1)));
        var before = book.For();

        book.Apply([Mission(1, "MissionFailed", 7), Mission(2, "MissionCompleted", 8), Redirected(3, 9, "Beta", "Beta Port")], Fid);

        Assert.Same(before, book.For());
    }

    [Fact]
    public void AMissionMissingFromTheLoginListChangesTheMissions()
    {
        var book = BookWith(Stop("Alpha", HandIn(1), HandIn(2)));

        book.Apply([Listed(1, 1, 2)], Fid);
        Assert.False(book.For()!.MissionsChanged);

        book.Apply([Listed(2, 1)], Fid);
        Assert.True(book.For()!.MissionsChanged);
        Assert.Equal(2, book.For()!.Plan.Stops[0].Work.Count);
    }

    [Fact]
    public void ACompletedMissionMissingFromTheLoginListIsNotAChange()
    {
        BookWith(Stop("Alpha", HandIn(1), HandIn(2))).Apply([Mission(1, "MissionCompleted", 1)], Fid);
        var book = Book();

        book.Apply([Listed(2, 2)], Fid);

        Assert.False(book.For()!.MissionsChanged);
    }

    [Fact]
    public void AMissionAcceptedWhileD47WasClosedChangesTheMissions()
    {
        var book = Book();
        book.Record(Plan(Stop("Alpha", HandIn(1))) with { LeftOut = [new MissionLeftOut(5, "Mission 5", MissionGap.NoDestination)] }, Fid);

        book.Apply([Listed(1, 1, 5)], Fid);
        Assert.False(book.For()!.MissionsChanged);

        book.Apply([Listed(2, 1, 5, 6)], Fid);
        Assert.True(book.For()!.MissionsChanged);
    }

    [Fact]
    public void AnOperationsMissionListIsNotRead()
    {
        var book = BookWith(Stop("Alpha", HandIn(1)));

        book.Apply([Listed(1) with { InOperation = true }], Fid);

        Assert.False(book.For()!.MissionsChanged);
    }

    [Theory]
    [InlineData("Home", "Other Port")]
    [InlineData("Beta", "Home Port")]
    [InlineData("Beta", "")]
    public void ARedirectToAnotherStationThanTheHandInChangesTheMissions(string system, string station)
    {
        var book = BookWith(Space("Alpha", GoTo(1)), Stop("Home", HandIn(1), HandIn(2)), Stop("Beta", HandIn(2)));

        book.Apply([Redirected(1, 1, system, station)], Fid);

        Assert.True(book.For()!.MissionsChanged);
        Assert.Equal([true, false, false], Done(book));
    }

    [Fact]
    public void ARedirectOfAMissionWithNoHandInOnTheRouteChangesTheMissions()
    {
        var book = BookWith(Space("Alpha", GoTo(1)));

        book.Apply([Redirected(1, 1, "Alpha", "Alpha Port")], Fid);

        Assert.True(book.For()!.MissionsChanged);
    }

    [Fact]
    public void TheRouteAndItsProgressSurviveARestartAndNoEventCountsTwice()
    {
        JournalEvent[] journal = [Login(-5, Fid), Jump(-4, "Alpha"), Bought(1, "tea", 15), Mission(2, "MissionAccepted", 9), Bought(3, "tea", 10)];
        var plan = Plan(Stop("Alpha", Buy("tea", 40)), Space("Alpha", See(2)), Stop("Beta", HandIn(1))) with
        {
            LeftOut = [new MissionLeftOut(5, "Mission 5", MissionGap.Expired)],
            Short = [new MissionShortfall(1, "Mission 1", "fish", 4, MissionGap.MarketsUnavailable)],
            Measured = false,
            HoldRead = false,
            Exact = false,
        };
        var first = Book();
        first.Record(plan, Fid);
        first.Apply(journal, Fid);

        var book = Book();
        var stored = book.For()!;
        Assert.Equal(25, stored.Plan.Stops[0].Work[0].DoneTonnes);
        Assert.True(stored.MissionsChanged);
        Assert.Equal((Start, "Home"), (stored.Plan.WorkedOutAt, stored.Plan.From));
        Assert.Equal(("Alpha", "Alpha Port", 10d), (stored.Plan.Stops[0].System, stored.Plan.Stops[0].Station, stored.Plan.Stops[0].Distance));
        Assert.Equal(plan.LeftOut, stored.Plan.LeftOut);
        Assert.Equal(plan.Short, stored.Plan.Short);
        Assert.Equal((false, false, false), (stored.Plan.Measured, stored.Plan.HoldRead, stored.Plan.Exact));

        book.Apply([.. journal, Bought(10, "tea", 5)], Fid);
        Assert.Equal(30, book.For()!.Plan.Stops[0].Work[0].DoneTonnes);

        // The system comes from the jump read again.
        book.Apply([Bought(10, "tea", 10), Beacon(11)], Fid);
        Assert.Equal([true, true, false], Done(book));
    }

    [Fact]
    public void EventsInTheSameSecondAllCountWhenReadAgainAtStartup()
    {
        BookWith(Stop("Alpha", Buy("tea", 10), Buy("fish", 10)));
        var book = Book();

        book.Apply([Bought(1, "tea", 10), Bought(1, "fish", 10)], Fid);

        Assert.Equal([true], Done(book));
    }

    [Fact]
    public void EachCommandersEventsMoveOnlyTheirOwnRoute()
    {
        var book = BookWith(Stop("Alpha", Buy("tea", 10)));
        book.Record(Plan(Stop("Beta", Buy("tea", 20))), "F2");

        book.Apply([Bought(1, "tea", 20)], "F2");

        Assert.Equal([false], Done(book));
        Assert.True(book.For("F2")!.Plan.Stops[0].IsDone);

        var again = Book();
        Assert.Equal([false], Done(again));
        Assert.True(again.For("F2")!.Plan.Stops[0].IsDone);
    }

    [Fact]
    public void EventsBeforeALoginInTheSameReadBelongToTheCommanderBeforeIt()
    {
        var book = BookWith(Stop("Alpha", Buy("tea", 10)));
        book.Record(Plan(Stop("Beta", Buy("tea", 10))), "F2");

        book.Apply([Login(1, Fid), Bought(2, "tea", 3), Login(3, "F2"), Bought(4, "tea", 4)], "F2");
        book.Apply([Bought(5, "tea", 5), Login(6, Fid)], Fid);

        Assert.Equal(3, book.For(Fid)!.Plan.Stops[0].Work[0].DoneTonnes);
        Assert.Equal(9, book.For("F2")!.Plan.Stops[0].Work[0].DoneTonnes);
    }

    [Fact]
    public void AnotherRouteReplacesTheLastAndOneWithNoStopsDoesNot()
    {
        var book = BookWith(Stop("Alpha", Buy("tea", 10)));
        book.Apply([Bought(1, "tea", 4)], Fid);
        var before = book.For();

        book.Record(Plan() with { WorkedOutAt = Start.AddMinutes(2) }, Fid);
        Assert.Same(before, book.For());

        book.Record(Plan(Stop("Beta", Buy("tea", 6))) with { WorkedOutAt = Start.AddMinutes(2) }, Fid);
        Assert.Equal(0, Assert.Single(book.For()!.Plan.Stops).Work[0].DoneTonnes);
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("""{"routes":[{"frontierId":"F1","plan":{"stops":7}}]}""")]
    public void AnUnreadableFileIsLoggedAndTheNextRouteRewritesIt(string text)
    {
        _files.WriteText(Path, text);
        var logger = new Warnings();

        var book = Book(logger);
        Assert.Null(book.For());
        Assert.Equal(1, logger.Count);

        book.Record(Plan(Stop("Alpha", HandIn(1))), Fid);
        Assert.NotNull(Book().For());
    }

    [Fact]
    public void OnlyAReadThatChangesTheRouteReplacesTheRecord()
    {
        var book = BookWith(Stop("Alpha", Buy("tea", 10)));
        var before = book.For();

        book.Apply([Bought(1, "tea", 4), Bought(2, "tea", 4)], Fid);
        var after = book.For();
        Assert.NotSame(before, after);

        book.Apply([Bought(3, "fish", 4), Jump(4, "Beta")], Fid);
        Assert.Same(after, book.For());
    }

    private sealed class Warnings : ILogger<MissionRouteBook>
    {
        public int Count { get; private set; }

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Warning)
            {
                Count++;
            }
        }
    }
}
