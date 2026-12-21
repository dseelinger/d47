using D47.Core.Adventures;
using D47.Core.Journal;
using D47.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using static D47.Core.Tests.Adventures.AdventureFixtures;

namespace D47.Core.Tests.Adventures;

/// <summary>A course objective is done by a route plotted after it appeared that ends in its system, or by arriving there (#2984).</summary>
public sealed class ACourseObjectiveIsDoneByARouteToItsSystemTests
{
    private const string Key = "the-lantern-route";

    private const long Tionisla = 9_468_121_064_873;

    private static readonly string Folder = Path.Combine(MemoryInstall.FakeRoot, "courses");
    private static readonly string AdventuresFile = Path.Combine(Folder, "adventures.json");

    private static readonly AdventureTrigger ToTionisla = new() { Kind = TriggerKind.Course, System = "Tionisla", SystemAddress = Tionisla };

    private readonly MemoryFileSystem _files = new();
    private AdventureStore _store;
    private AdventureBook _book;

    public ACourseObjectiveIsDoneByARouteToItsSystemTests()
    {
        (_store, _book) = Open();
    }

    private (AdventureStore, AdventureBook) Open()
    {
        var store = new AdventureStore(AdventuresFile, _files, NullLogger<AdventureStore>.Instance);
        store.Poll();
        return (store, new AdventureBook(store, NullLogger<AdventureBook>.Instance));
    }

    private static DateTimeOffset At(int minutes) => Accepted.AddMinutes(minutes);

    /// <summary>Arrive at the Lantern; then set the course; then fly home.</summary>
    private static Adventure Waiting(AdventureTrigger trigger)
    {
        var route = LanternRoute(Accepted);

        return route with { Beats = [route.Beats[0], Beat("The Course", "catalyst", trigger, "Plotted."), route.Beats[4]] };
    }

    private static D47Event PlottedTo(string system, long? address, int minutes) =>
        D47Event.Plotted(new RouteHop(system, "G") { SystemAddress = address }, At(minutes));

    private void Written(Adventure adventure)
    {
        Assert.Null(_book.Write("F1", adventure));
        _book.CatchUp([]);
    }

    private void AtTheStep()
    {
        Written(Waiting(ToTionisla));
        _book.Observe(Jump(Lantern, At(1)), "F1");
        Assert.Equal(1, Standing().Current);
    }

    private AdventureStanding Standing() => _book.Standing("F1", Key)!;

    private string Journal(params JournalEvent[] events)
    {
        var path = Path.Combine(Folder, "Journal.2026-08-22T190000.01.log");
        _files.WriteText(path, string.Join('\n', events.Select(e => e.Raw.GetRawText())) + "\n");
        return path;
    }

    [Fact]
    public void ARouteEndingInTheSystemDoesItAtThePlotsTime()
    {
        AtTheStep();

        _book.Record("F1", PlottedTo("Tionisla", Tionisla, 2));

        Assert.Equal(2, Standing().Current);
        Assert.Equal(At(2), Standing().StepFires[^1].At);
        Assert.Equal([D47Event.CoursePlotted], _store.Find("F1", Key)!.Events.Select(made => made.Name));
    }

    [Fact]
    public void ARouteThatEndsElsewhereDoesNotDoIt()
    {
        AtTheStep();

        _book.Record("F1", PlottedTo("Beyond Tionisla", 42, 2));

        Assert.Equal(1, Standing().Current);
    }

    [Fact]
    public void ARouteFileWithNoAddressIsMatchedByName()
    {
        AtTheStep();

        _book.Record("F1", PlottedTo("tionisla", null, 2));

        Assert.Equal(2, Standing().Current);
    }

    [Fact]
    public void ARoutePlottedBeforeTheObjectiveAppearedDoesNotDoIt()
    {
        Written(Waiting(ToTionisla));

        _book.Record("F1", PlottedTo("Tionisla", Tionisla, 1));
        _book.Observe(Jump(Lantern, At(2)), "F1");

        Assert.Equal(1, Standing().Current);
    }

    [Theory]
    [InlineData("FSDJump")]
    [InlineData("Location")]
    [InlineData("CarrierJump")]
    public void ArrivingInTheSystemDoesIt(string kind)
    {
        AtTheStep();

        _book.Observe(Event($$"""{ "timestamp":"{{Stamp(At(2))}}", "event":"{{kind}}", "StarSystem":"Tionisla", "SystemAddress":{{Tionisla}} }"""), "F1");

        Assert.Equal(2, Standing().Current);
    }

    [Fact]
    public void AnFsdTargetForTheSystemDoesNotDoIt()
    {
        AtTheStep();

        _book.Observe(Event($$"""{ "timestamp":"{{Stamp(At(2))}}", "event":"FSDTarget", "Name":"Tionisla", "SystemAddress":{{Tionisla}}, "StarClass":"G", "RemainingJumpsInRoute":1 }"""), "F1");

        Assert.Equal(1, Standing().Current);
    }

    [Fact]
    public void ACatchUpWalkGivesTheStandingTheLiveRunGave()
    {
        AtTheStep();

        _book.Record("F1", PlottedTo("Tionisla", Tionisla, 3));

        var live = Standing();

        var journal = Journal(Commander("F1", Accepted.AddMinutes(-1)), Jump(Lantern, At(1)), Event($$"""{ "timestamp":"{{Stamp(At(3))}}", "event":"NavRoute" }"""));
        (_store, _book) = Open();
        _book.CatchUp([journal]);

        var walked = Standing();
        Assert.Equal(2, walked.Current);
        Assert.Equal(live.StepFires.Select(fire => (fire.Beat, fire.Step, fire.At)), walked.StepFires.Select(fire => (fire.Beat, fire.Step, fire.At)));
    }

    [Fact]
    public void ARouteNotRecordedLiveDoesNotDoItAfterARestart()
    {
        AtTheStep();

        var journal = Journal(Commander("F1", Accepted.AddMinutes(-1)), Jump(Lantern, At(1)), Event($$"""{ "timestamp":"{{Stamp(At(3))}}", "event":"NavRoute" }"""));
        (_store, _book) = Open();
        _book.CatchUp([journal]);

        Assert.Equal(1, Standing().Current);
    }

    [Fact]
    public void TheObjectiveOffersItsSystemAsTheCourse()
    {
        var standing = new AdventureStanding { Adventure = Waiting(ToTionisla), Fired = [At(1)] };

        Assert.Equal("Tionisla", standing.Destination);
    }

    [Fact]
    public void TheObjectiveIsDescribedAndAcknowledged()
    {
        Assert.Equal("plot a course to Tionisla", ToTionisla.Describe());
        Assert.Equal("You plotted a course to Tionisla.", ToTionisla.Done());
        Assert.False(ToTionisla.IsCounted);
        Assert.False((ToTionisla with { SystemAddress = null }).IsResolved);
    }

    [Fact]
    public void TheCheckReportsACourseWithNoSystem()
    {
        var problems = AdventureValidation.Problems(Waiting(new AdventureTrigger { Kind = TriggerKind.Course }));

        Assert.Contains(problems, problem => problem.Contains("plots a course nowhere: it names no system.", StringComparison.Ordinal));
    }
}
