using D47.Core.Journal;
using D47.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Journal;

/// <summary>A route plotted while d47 runs is named by the last hop of the route file rewritten for its <c>NavRoute</c> event (#2984).</summary>
public sealed class ARoutePlottedLiveNamesItsLastHopTests
{
    private static readonly DateTimeOffset Plotted = new(2026, 12, 21, 12, 0, 0, 500, TimeSpan.Zero);

    private static JournalEvent Event(string kind, DateTimeOffset at)
    {
        Assert.True(JournalEvent.TryParse(
            $$"""{"timestamp":"{{at.ToUniversalTime():yyyy-MM-dd'T'HH:mm:ss'Z'}}","event":"{{kind}}"}""",
            NullLogger.Instance,
            out var parsed));
        return parsed!;
    }

    private static NavRoute RouteOf(DateTimeOffset readAt, params string[] systems) => new()
    {
        Hops = [.. systems.Select((system, index) => new RouteHop(system, "G") { SystemAddress = 100 + index })],
        ReadAt = readAt,
    };

    private static readonly NavRoute OldFile = RouteOf(Plotted.AddMinutes(-5), "Achenar", "Sol");

    [Fact]
    public void TheLastHopOfAFileWrittenInTheEventsSecondIsThePlottedDestination()
    {
        var course = new PlottedCourse();

        var plotted = course.Fold([Event("NavRoute", Plotted)], RouteOf(Plotted.AddMilliseconds(-400), "Alpha", "Beta", "Tionisla"), live: true);

        Assert.NotNull(plotted);
        Assert.Equal(("Tionisla", 102L), (plotted.Value.Destination.StarSystem, plotted.Value.Destination.SystemAddress));
        Assert.Equal(Event("NavRoute", Plotted).Timestamp, plotted.Value.At);
    }

    [Fact]
    public void AFileReadATickAfterTheEventStillNamesTheDestinationOnce()
    {
        var course = new PlottedCourse();

        Assert.Null(course.Fold([Event("NavRoute", Plotted)], OldFile, live: true));

        var newFile = RouteOf(Plotted.AddSeconds(1), "Alpha", "Tionisla");

        Assert.Equal("Tionisla", course.Fold([], newFile, live: true)?.Destination.StarSystem);
        Assert.Null(course.Fold([], newFile, live: true));
    }

    [Fact]
    public void AnEventReadInTheBacklogPlotsNothing()
    {
        var course = new PlottedCourse();

        Assert.Null(course.Fold([Event("NavRoute", Plotted)], RouteOf(Plotted, "Tionisla"), live: false));
        Assert.Null(course.Fold([], RouteOf(Plotted.AddSeconds(1), "Tionisla"), live: true));
    }

    [Fact]
    public void AClearedRouteBeforeTheFileIsReadPlotsNothing()
    {
        var course = new PlottedCourse();

        Assert.Null(course.Fold([Event("NavRoute", Plotted), Event("NavRouteClear", Plotted.AddSeconds(1))], OldFile, live: true));
        Assert.Null(course.Fold([], RouteOf(Plotted.AddSeconds(2)), live: true));
    }

    [Fact]
    public void TheRouteFileGivesEachHopItsSystemAddress()
    {
        var files = new MemoryFileSystem();
        files.WriteText(
            Path.Combine(JournalTickFixture.Root, NavRouteReader.FileName),
            """{ "timestamp":"2026-12-21T12:00:00Z", "event":"NavRoute", "Route":[ { "StarSystem":"Alpha", "SystemAddress":11, "StarPos":[0,0,0], "StarClass":"K" }, { "StarSystem":"Tionisla", "SystemAddress":12, "StarPos":[1,0,0], "StarClass":"G" } ] }""");

        var reader = new NavRouteReader(JournalTickFixture.Root, files, NullLogger.Instance);

        Assert.True(reader.Poll());
        Assert.Equal([11L, 12L], reader.Current.Hops.Select(hop => hop.SystemAddress));
    }

    [Fact]
    public void TheJournalTickRaisesARoutePlottedLiveOnceAndNotOneFromTheBacklog()
    {
        // The file system's stamps start on 1 January 2000, so events from that second are older than every file.
        const string LoadGame = """{"timestamp":"2000-01-01T00:00:00Z","event":"LoadGame","FID":"F1","Commander":"Fixture","Credits":1000}""";
        const string Plot = """{"timestamp":"2000-01-01T00:00:00Z","event":"NavRoute"}""";
        var routeFile = Path.Combine(JournalTickFixture.Root, NavRouteReader.FileName);

        void Route(string last) => _fixture.Files.WriteText(
            routeFile,
            $$"""{ "timestamp":"2000-01-01T00:00:00Z", "event":"NavRoute", "Route":[ { "StarSystem":"Alpha", "SystemAddress":11, "StarPos":[0,0,0], "StarClass":"K" }, { "StarSystem":"{{last}}", "SystemAddress":12, "StarPos":[1,0,0], "StarClass":"G" } ] }""");

        var raised = new List<string>();
        _fixture.Tick.CoursePlotted += (destination, _) => raised.Add(destination.StarSystem);

        _fixture.Write(LoadGame, Plot);
        Route("Sol");
        _fixture.Tick.Fold(_fixture.Next());

        Assert.Empty(raised);

        _fixture.Write(Plot);
        Route("Tionisla");
        _fixture.Tick.Fold(_fixture.Next());
        _fixture.Tick.Fold(_fixture.Next());

        Assert.Equal(["Tionisla"], raised);
    }

    private readonly JournalTickFixture _fixture = new();
}
