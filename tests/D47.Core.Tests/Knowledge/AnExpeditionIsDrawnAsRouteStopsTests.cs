using D47.Core.Journal;
using D47.Core.Knowledge;
using Xunit;

namespace D47.Core.Tests.Knowledge;

public class AnExpeditionIsDrawnAsRouteStopsTests
{
    private static Expedition Of(params ExpeditionStop[] stops) => new() { Name = "Run", Stops = stops };

    private static ExpeditionStop Open(string system) => new(system) { Position = new StarPosition(1, 2, 3) };

    private static ExpeditionStop Arrived(string system) => Open(system) with { ArrivedAt = DateTimeOffset.UnixEpoch };

    [Fact]
    public void EachStopIsDrawnInOrderWithNoMarks()
    {
        var stops = RouteMapStop.From(Of(Open("A"), new ExpeditionStop("B"), Open("C")));

        Assert.Equal(["A", "B", "C"], stops.Select(stop => stop.System));
        Assert.Null(stops[1].Position);
        Assert.All(stops, stop => Assert.Equal(RouteStopMarks.None, stop.Marks));
    }

    [Fact]
    public void ReachedIsTheStopBeforeTheNextOpenOne()
    {
        Assert.Equal(-1, RouteMapStop.ReachedIndex(Of(Open("A"), Open("B"))));
        Assert.Equal(1, RouteMapStop.ReachedIndex(Of(Arrived("A"), Arrived("B"), Open("C"))));
    }

    [Fact]
    public void ReachedIsTheLastIndexWhenNoStopIsOpen()
    {
        Assert.Equal(1, RouteMapStop.ReachedIndex(Of(Arrived("A"), Arrived("B"))));
    }

    [Fact]
    public void AStopArrivedAtBeyondTheNextOpenStopIsAhead()
    {
        Assert.Equal(0, RouteMapStop.ReachedIndex(Of(Arrived("A"), Open("B"), Arrived("C"))));
        Assert.Equal(-1, RouteMapStop.ReachedIndex(Of(Open("A"), Arrived("B"))));
    }
}
