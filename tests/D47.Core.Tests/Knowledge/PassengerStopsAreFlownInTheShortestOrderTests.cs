using D47.Core.Knowledge;
using Xunit;

namespace D47.Core.Tests.Knowledge;

public class PassengerStopsAreFlownInTheShortestOrderTests
{
    private static readonly (double X, double Y, double Z) Origin = (0, 0, 0);

    private static PassengerStop Sight(string system, double? x, double y = 0) =>
        new(system, null, x is { } at ? (at, y, 0) : null);

    private static PassengerStop Port(string system, double? x, double y = 0) =>
        new(system, $"{system} Port", x is { } at ? (at, y, 0) : null);

    private static PassengerJob Job(long id, int? handIn, int? jumpsLeft = null, params int[] sights) =>
        new(id, sights, handIn, jumpsLeft);

    private static List<string> Names(PassengerPlan plan, IReadOnlyList<PassengerStop> stops) =>
        [.. plan.Legs.Select(leg => stops[leg.Stop].System)];

    [Fact]
    public void TheShortestOrderIsNotTheOrderGiven()
    {
        PassengerStop[] stops = [Port("Far", 30), Port("Near", 10), Port("Middle", 20)];

        var plan = PassengerRoute.Order(Origin, stops, [Job(1, 0), Job(2, 1), Job(3, 2)], null);

        Assert.Equal(["Near", "Middle", "Far"], Names(plan, stops));
        Assert.Equal([10d, 10d, 10d], plan.Legs.Select(leg => leg.Distance!.Value));
        Assert.True(plan.Exact);
        Assert.Empty(plan.Late);
    }

    [Fact]
    public void AnotherMissionsStopCanFallBetweenTwoSightsAndTheirHandIn()
    {
        PassengerStop[] stops = [Sight("First", 10), Sight("Second", 30), Port("Home", 40), Port("Between", 20)];

        var plan = PassengerRoute.Order(Origin, stops, [Job(1, 2, null, 0, 1), Job(2, 3)], null);

        Assert.Equal(["First", "Between", "Second", "Home"], Names(plan, stops));
        Assert.Equal([false, true, false, true], plan.Legs.Select(leg => leg.IsHandIn));
    }

    [Fact]
    public void EverySightComesBeforeItsOwnHandInEvenWhenThatIsLonger()
    {
        PassengerStop[] stops = [Port("Home", 1), Sight("First", 10), Sight("Second", 20)];

        var plan = PassengerRoute.Order(Origin, stops, [Job(1, 0, null, 1, 2)], null);

        Assert.Equal("Home", Names(plan, stops)[^1]);
        Assert.Equal(3, plan.Legs.Count);
    }

    [Fact]
    public void AMissionTheShortestOrderDeliversLateIsMovedEarlier()
    {
        // Left first is 10 then 30; right first is 20 then 30.
        PassengerStop[] stops = [Port("Left", -10), Port("Right", 20)];

        Assert.Equal(["Left", "Right"], Names(PassengerRoute.Order(Origin, stops, [Job(1, 0), Job(2, 1)], 10), stops));

        var plan = PassengerRoute.Order(Origin, stops, [Job(2, 1, 2), Job(1, 0, 5)], 10);

        Assert.Equal(["Right", "Left"], Names(plan, stops));
        Assert.Empty(plan.Late);
    }

    [Fact]
    public void WhenNoOrderIsInTimeTheFewestAreLateAndTheyAreStillRouted()
    {
        PassengerStop[] stops = [Port("Left", -10), Port("Right", 20)];

        var plan = PassengerRoute.Order(Origin, stops, [Job(1, 0, 0), Job(2, 1, 2)], 10);

        Assert.Equal(["Right", "Left"], Names(plan, stops));
        Assert.Equal([1L], plan.Late);
    }

    [Fact]
    public void WithNoJumpRangeExpiryIsIgnored()
    {
        PassengerStop[] stops = [Port("Left", -10), Port("Right", 20)];

        var plan = PassengerRoute.Order(Origin, stops, [Job(2, 1, 2), Job(1, 0, 5)], null);

        Assert.Equal(["Left", "Right"], Names(plan, stops));
        Assert.Empty(plan.Late);
    }

    [Fact]
    public void AMissionToASharedStationIsHandedInFirstOnlyWhenWaitingForTheSightsMakesItLate()
    {
        PassengerStop[] stops = [Port("Home", 10), Sight("Sight", 50)];

        var together = PassengerRoute.Order(Origin, stops, [Job(1, 0, 100), Job(2, 0, 100, 1)], 10);

        Assert.Equal(["Sight", "Home"], Names(together, stops));
        Assert.Equal([1L, 2L], together.Legs[^1].Jobs);

        var apart = PassengerRoute.Order(Origin, stops, [Job(1, 0, 1), Job(2, 0, 100, 1)], 10);

        Assert.Equal(["Home", "Sight", "Home"], Names(apart, stops));
        Assert.Equal([1L], apart.Legs[0].Jobs);
        Assert.Equal([2L], apart.Legs[^1].Jobs);
        Assert.Empty(apart.Late);
    }

    [Fact]
    public void AStopWithNoPositionGoesLastWithAnUnknownDistance()
    {
        PassengerStop[] stops = [Port("Lost", null), Port("Far", 30), Port("Near", 10)];

        var plan = PassengerRoute.Order(Origin, stops, [Job(1, 0), Job(2, 1), Job(3, 2)], null);

        Assert.Equal(["Near", "Far", "Lost"], Names(plan, stops));
        Assert.Null(plan.Legs[^1].Distance);
    }

    [Fact]
    public void AHandInWaitsForASightWithNoPosition()
    {
        PassengerStop[] stops = [Port("Home", 5), Sight("Lost", null), Sight("Seen", 20)];

        var plan = PassengerRoute.Order(Origin, stops, [Job(1, 0, null, 1, 2)], null);

        Assert.Equal(["Seen", "Lost", "Home"], Names(plan, stops));
        Assert.Equal([20d, null, null], plan.Legs.Select(leg => leg.Distance));
    }

    [Fact]
    public void WithNoPositionsTheStopsAreInExpiryOrder()
    {
        PassengerStop[] stops = [Port("Soonest", null), Sight("Sight", null), Port("Home", null), Port("Last", null)];

        var plan = PassengerRoute.Order(null, stops, [Job(1, 0), Job(2, 2, null, 1), Job(3, 3)], 10);

        Assert.Equal(["Soonest", "Sight", "Home", "Last"], Names(plan, stops));
    }

    [Fact]
    public void AboveTheLimitTheNearestAllowedStopComesNext()
    {
        PassengerStop[] stops = [Port("Home", 1), .. Enumerable.Range(1, 9).Select(n => Sight($"Sight {n}", n * 10))];

        var plan = PassengerRoute.Order(
            Origin, stops, [.. Enumerable.Range(1, 9).Select(n => Job(n, 0, null, n))], null);

        Assert.False(plan.Exact);
        Assert.Equal(10, plan.Legs.Count);
        Assert.Equal([.. Enumerable.Range(1, 9).Select(n => $"Sight {n}"), "Home"], Names(plan, stops));
        Assert.Equal(9, plan.Legs[^1].Jobs.Count);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void TheSearchMatchesEveryOrderTriedInTurn(int seed)
    {
        var random = new Random(seed);
        PassengerStop[] stops =
        [
            .. Enumerable.Range(0, 3).Select(n => Port($"Port {n}", random.Next(-50, 50), random.Next(-50, 50))),
            .. Enumerable.Range(0, 3).Select(n => Sight($"Sight {n}", random.Next(-50, 50), random.Next(-50, 50))),
        ];
        PassengerJob[] jobs = [Job(1, 0, 8), Job(2, 1, 14, 3, 4), Job(3, 2, 14, 5)];

        var plan = PassengerRoute.Order(Origin, stops, jobs, 10);

        var best = Permutations([0, 1, 2, 3, 4, 5])
            .Where(order => jobs.All(job => job.Sights.All(sight => order.IndexOf(sight) < order.IndexOf(job.HandIn!.Value))))
            .Select(order => Cost(order))
            .Min();

        Assert.Equal(best.Late, plan.Late.Count);
        Assert.Equal(best.Distance, plan.Legs.Sum(leg => leg.Distance!.Value), 6);

        (int Late, double Distance) Cost(List<int> order)
        {
            var (at, distance, jumps, late) = (Origin, 0d, 0, 0);

            foreach (var stop in order)
            {
                var to = stops[stop].Position!.Value;
                var leg = Math.Sqrt(Math.Pow(at.X - to.X, 2) + Math.Pow(at.Y - to.Y, 2));
                distance += leg;
                jumps += (int)Math.Ceiling(leg / 10);
                late += jobs.Count(job => job.HandIn == stop && job.JumpsLeft < jumps);
                at = to;
            }

            return (late, distance);
        }
    }

    private static IEnumerable<List<int>> Permutations(List<int> items) =>
        items.Count <= 1
            ? [items]
            : items.SelectMany(first => Permutations([.. items.Where(item => item != first)]).Select(rest => (List<int>)[first, .. rest]));
}
