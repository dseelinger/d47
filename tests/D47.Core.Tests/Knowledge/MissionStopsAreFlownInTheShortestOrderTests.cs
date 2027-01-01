using D47.Core.Knowledge;
using Xunit;

namespace D47.Core.Tests.Knowledge;

public class MissionStopsAreFlownInTheShortestOrderTests
{
    private static MissionPlace Port(string system, double? x, double y = 0) =>
        new(system, system + " Port", x is { } at ? (at, y, 0) : null);

    private static MissionPlace Space(string system, double x, double y = 0) => new(system, null, (x, y, 0));

    private static MissionErrand Courier(long id, int place, int? jumpsLeft = null) => new(id, (int)id, [], place, jumpsLeft);

    private static MissionFreight Collect(long id, string commodity, int tonnes, int place, int? jumpsLeft = null) =>
        new(id, (int)id, commodity, tonnes, place, jumpsLeft);

    private static MissionRouteProblem Problem(params MissionPlace[] places) => new() { Start = (0, 0, 0), Places = places, JumpRange = 10 };

    private static string Said(MissionRouteProblem problem, MissionOrder order) =>
        string.Join("; ", order.Visits.Select(visit => string.Join(' ',
            visit.Takes.Select(take => $"+{take.Tonnes}{take.Commodity}")
                .Concat(visit.Visited.Select(id => $"go{id}"))
                .Concat(visit.HandedIn.Select(id => $"end{id}"))
                .Concat(visit.Drops.Select(drop => $"{drop.Tonnes}/{drop.Owed}for{drop.Id}"))
                .Prepend(problem.Places[visit.Place].System))));

    [Fact]
    public void AnErrandIsVisitedBeforeItIsHandedIn()
    {
        var problem = Problem(Port("Home", 5), Space("Target", 20), Port("Between", 12, 1)) with
        {
            JumpRange = null,
            Errands = [new MissionErrand(1, 1, [1], 0, null), Courier(2, 2)],
        };

        var order = MissionOrder.Of(problem);

        Assert.Equal("Between end2; Target go1; Home end1", Said(problem, order));
        Assert.Equal(15, order.Visits[2].Distance);
        Assert.True(order.Exact);
    }

    [Fact]
    public void TwoPurchasesThatFitTogetherAreMadeBeforeEitherIsHandedIn()
    {
        var problem = Problem(Port("TeaShop", 10), Port("FishShop", 20), Port("TeaBuyer", 30), Port("FishBuyer", 40)) with
        {
            Freight = [Collect(1, "tea", 30, 2), Collect(2, "fish", 30, 3)],
            Supplies = [new(0, "tea", 100, 500), new(1, "fish", 100, 500)],
            FreeHold = 64,
        };

        Assert.Equal("TeaShop +30tea; FishShop +30fish; TeaBuyer 30/30for1; FishBuyer 30/30for2", Said(problem, MissionOrder.Of(problem)));
    }

    [Fact]
    public void CargoOverTheFreeHoldIsSplitAcrossVisits()
    {
        var problem = Problem(Port("Shop", 10), Port("Buyer", 20)) with
        {
            Freight = [Collect(1, "tea", 48, 1), Collect(2, "fish", 40, 1)],
            Supplies = [new(0, "tea", 1500, 500), new(0, "fish", 450, 500)],
            FreeHold = 64,
        };

        Assert.Equal(
            "Shop +48tea +16fish; Buyer 48/48for1 16/40for2; Shop +24fish; Buyer 24/24for2",
            Said(problem, MissionOrder.Of(problem)));
    }

    [Fact]
    public void CargoAboardIsUsedFirst()
    {
        var problem = Problem(Port("Shop", 10), Port("Buyer", 20)) with
        {
            Freight = [Collect(1, "tea", 30, 1)],
            Supplies = [new(0, "tea", 100, 500)],
            Aboard = new Dictionary<string, int> { ["tea"] = 20 },
            FreeHold = 10,
        };

        Assert.Equal("Shop +10tea; Buyer 30/30for1", Said(problem, MissionOrder.Of(problem)));
    }

    [Fact]
    public void ADearerSellerThatSavesALandingIsChosen()
    {
        var problem = Problem(Port("Cheap", 10), Port("Courier", 10, 1), Port("Buyer", 20)) with
        {
            Errands = [Courier(1, 1)],
            Freight = [Collect(2, "tea", 10, 2)],
            Supplies = [new(0, "tea", 1, 500), new(1, "tea", 9_000, 500)],
        };

        Assert.Equal("Courier +10tea end1; Buyer 10/10for2", Said(problem, MissionOrder.Of(problem)));
    }

    [Fact]
    public void OfTwoSellersInOneSystemTheCheaperIsChosen()
    {
        var problem = Problem(new MissionPlace("Shops", "Dear", (10, 0, 0)), new MissionPlace("Shops", "Cheap", (10, 0, 0)), Port("Buyer", 20)) with
        {
            Freight = [Collect(1, "tea", 10, 2)],
            Supplies = [new(0, "tea", 900, 500), new(1, "tea", 100, 500)],
        };

        Assert.Equal(1, MissionOrder.Of(problem).Visits[0].Place);
    }

    [Fact]
    public void AnExpiringMissionGoesBeforeANearerOne()
    {
        var problem = Problem(Port("Near", 10), Port("Urgent", -20)) with { Errands = [Courier(1, 0), Courier(2, 1, jumpsLeft: 2)] };

        var order = MissionOrder.Of(problem);

        Assert.Equal("Urgent end2; Near end1", Said(problem, order));
        Assert.Empty(order.Late);
    }

    [Fact]
    public void AMissionNoOrderCanSaveIsRoutedAndNamedLate()
    {
        var problem = Problem(Port("Near", 10), Port("Far", 90)) with { Errands = [Courier(1, 1, jumpsLeft: 3), Courier(2, 0, jumpsLeft: 1)] };

        var order = MissionOrder.Of(problem);

        Assert.Equal("Near end2; Far end1", Said(problem, order));
        Assert.Equal([1], order.Late);
    }

    [Fact]
    public void AStopAtTheStationTheCommanderIsDockedAtCostsNoLanding()
    {
        // Buying at the dock takes one landing fewer than buying at the shop on the way.
        var problem = Problem(new MissionPlace("Home", "Dock", (0, 0, 0)), Port("Shop", 5), Port("Buyer", 9)) with
        {
            DockedAt = 0,
            Freight = [Collect(1, "tea", 10, 2)],
            Supplies = [new(0, "tea", 900, 500), new(1, "tea", 1, 500)],
        };

        Assert.Equal("Home +10tea; Buyer 10/10for1", Said(problem, MissionOrder.Of(problem)));
    }

    [Fact]
    public void WorkWithoutAPositionComesLastSoonestFirst()
    {
        var problem = Problem(Port("Later", null), Port("Sooner", null), Port("Known", 30)) with
        {
            Errands = [Courier(1, 1), Courier(2, 0), Courier(3, 2)],
        };

        var order = MissionOrder.Of(problem);

        Assert.Equal("Known end3; Sooner end1; Later end2", Said(problem, order));
        Assert.Equal([30.0, null, null], order.Visits.Select(visit => visit.Distance));
    }

    [Fact]
    public void WithNoPositionsAtAllThePurchaseStillComesBeforeTheHandIn()
    {
        var problem = Problem(Port("Shop", null), Port("Buyer", null), Port("Soon", null)) with
        {
            Errands = [Courier(1, 2)],
            Freight = [Collect(2, "tea", 100, 1)],
            Supplies = [new(0, "tea", 5, 500)],
            FreeHold = 64,
        };

        Assert.Equal(
            "Soon end1; Shop +64tea; Buyer 64/100for2; Shop +36tea; Buyer 36/36for2",
            Said(problem, MissionOrder.Of(problem)));
    }

    /// <summary>Compared with a search that tries every tonnage at every stop.</summary>
    [Fact]
    public void AShortRouteIsTheBestThereIs()
    {
        var random = new Random(3101);

        for (var round = 0; round < 10; round++)
        {
            var problem = RandomProblem(random);
            var order = MissionOrder.Of(problem);

            if (order.Visits.Count > MissionOrder.ExactLimit)
            {
                continue;
            }

            Assert.True(order.Exact, $"Round {round} was not searched to the end.");

            var (late, hops, distance, cost) = EveryOrder.Best(problem);

            Assert.True(
                (late, hops, Math.Round(distance, 3), cost) == (order.Late.Count, Hops(problem, order), Distance(order), Cost(order)),
                $"Round {round}: best is {late} late, {hops} hops, {distance:0.000} ly, {cost} cr; "
                    + $"got {order.Late.Count} late, {Hops(problem, order)} hops, {Distance(order)} ly, {Cost(order)} cr: {Said(problem, order)}");
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void ALongRouteIsNeverLongerThanTheNearestStopEachTime(int seed)
    {
        var random = new Random(seed);
        MissionPlace[] places = [.. Enumerable.Range(0, 24).Select(n => Port($"P{n}", random.Next(-90, 90), random.Next(-90, 90)))];

        var problem = Problem(places) with
        {
            Errands = [.. Enumerable.Range(0, 12).Select(n => new MissionErrand(n + 1, n, n % 2 == 0 ? [n * 2] : [], (n * 2) + 1, null))],
        };

        var order = MissionOrder.Of(problem);

        Assert.False(order.Exact);
        Assert.Equal(12, order.Visits.Sum(visit => visit.HandedIn.Count));
        Assert.True(Hops(problem, order) <= NearestHops(problem));
    }

    [Fact]
    public void ALongRouteStillAllowsForExpiry()
    {
        // The nearest stop each time flies right for ten stops first.
        var problem = Problem([.. Enumerable.Range(1, 10).Select(n => Port($"Right {n}", n * 10)), Port("Left", -15)]) with
        {
            Errands = [.. Enumerable.Range(0, 10).Select(n => Courier(n + 1, n)), Courier(11, 10, jumpsLeft: 2)],
        };

        var order = MissionOrder.Of(problem);

        Assert.Empty(order.Late);
        Assert.Equal("Left", problem.Places[order.Visits[0].Place].System);
        Assert.False(order.Exact);
    }

    [Theory]
    [InlineData(6)]
    [InlineData(1)]
    public void TwentyMissionsNeverOverfillTheHold(int handIns)
    {
        var problem = OrderingTwentyMissionsIsQuickTests.TwentyMissions(handIns);
        var order = MissionOrder.Of(problem);

        Assert.Equal(problem.Errands.Count, order.Visits.Sum(visit => visit.HandedIn.Count));
        Assert.Equal(problem.Freight.Sum(freight => freight.Tonnes), order.Visits.Sum(visit => visit.Drops.Sum(drop => drop.Tonnes)));
        AssertHoldIsNeverOverfilled(problem, order);
    }

    private static void AssertHoldIsNeverOverfilled(MissionRouteProblem problem, MissionOrder order)
    {
        var aboard = 0;

        foreach (var visit in order.Visits)
        {
            aboard += visit.Takes.Sum(take => take.Tonnes) - visit.Drops.Sum(drop => drop.Tonnes);
            Assert.InRange(aboard, 0, problem.FreeHold!.Value);
        }

        Assert.Equal(0, aboard);
    }

    private static double Distance(MissionOrder order) => Math.Round(order.Visits.Sum(visit => visit.Distance!.Value), 3);

    private static long Cost(MissionOrder order) => order.Visits.Sum(visit => visit.Takes.Sum(take => (long)take.UnitPrice * take.Tonnes));

    private static int Hops(MissionRouteProblem problem, MissionOrder order)
    {
        var at = -1;

        return order.Visits.Sum(visit =>
        {
            var (jumps, _, landing) = EveryOrder.Leg(problem, at, visit.Place);
            at = visit.Place;

            return jumps + landing;
        });
    }

    private static int NearestHops(MissionRouteProblem problem)
    {
        var (at, hops) = (-1, 0);
        var open = problem.Errands.Select(errand => (Visits: errand.Visits.ToHashSet(), HandIn: errand.HandIn!.Value)).ToList();

        while (open.Count > 0)
        {
            var next = open
                .SelectMany(errand => errand.Visits.Count > 0 ? errand.Visits.ToList() : [errand.HandIn])
                .MinBy(place => EveryOrder.Leg(problem, at, place).Distance);

            var (jumps, _, landing) = EveryOrder.Leg(problem, at, next);
            hops += jumps + landing;
            open.ForEach(errand => errand.Visits.Remove(next));
            open.RemoveAll(errand => errand.Visits.Count == 0 && errand.HandIn == next);
            at = next;
        }

        return hops;
    }

    private static MissionRouteProblem RandomProblem(Random random)
    {
        MissionPlace[] places =
        [
            .. Enumerable.Range(0, 6).Select(n => new MissionPlace($"S{random.Next(5)}-{n}", n == 5 ? null : $"Port {n}", (random.Next(-30, 30), random.Next(-30, 30), 0))),
        ];

        var errands = Enumerable.Range(0, random.Next(0, 3))
            .Select(n => new MissionErrand(n + 1, n, random.Next(2) == 0 ? [] : [3 + random.Next(3)], random.Next(3), random.Next(4) == 0 ? random.Next(2, 12) : null))
            .ToList();

        var freight = Enumerable.Range(0, random.Next(1, 4))
            .Select(n => Collect(n + 10, random.Next(2) == 0 ? "tea" : "fish", random.Next(1, 4), random.Next(3), random.Next(4) == 0 ? random.Next(3, 14) : null))
            .ToList();

        return new MissionRouteProblem
        {
            Start = (0, 0, 0),
            Places = places,
            Errands = errands,
            Freight = freight,
            Supplies =
            [
                new(3, "tea", random.Next(1, 9), random.Next(1, 9)),
                new(4, "tea", random.Next(1, 9), 99),
                new(3, "fish", random.Next(1, 9), 99),
                new(4, "fish", random.Next(1, 9), random.Next(1, 9)),
            ],
            Aboard = new Dictionary<string, int> { ["tea"] = random.Next(0, 3) },
            FreeHold = 2,
            JumpRange = random.Next(2) == 0 ? 15 : null,
        };
    }

    /// <summary>The best score over every order of stops and every whole tonnage bought and handed in.</summary>
    private static class EveryOrder
    {
        public static (int Jumps, double Distance, int Landing) Leg(MissionRouteProblem problem, int from, int to)
        {
            var a = from < 0 ? problem.Start!.Value : problem.Places[from].Position!.Value;
            var b = problem.Places[to].Position!.Value;
            var distance = Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2));
            var jumps = distance == 0 ? 0 : problem.JumpRange is { } range ? (int)Math.Ceiling(distance / range) : 1;

            return (jumps, distance, from == to || problem.Places[to].Station is null ? 0 : 1);
        }

        private sealed record Stand(int Place, int Seen, int Done, int Jumps, int[] Owed, int[] Carried, int[] Old, int[] Stock)
        {
            public string Key => $"{Place}|{Seen}|{Done}|{string.Join(',', Owed)}|{string.Join(',', Carried)}|{string.Join(',', Old)}|{string.Join(',', Stock)}";
        }

        public static (int Late, int Hops, double Distance, long Cost) Best(MissionRouteProblem problem)
        {
            string[] goods = ["tea", "fish"];
            var timed = problem.Errands.Any(errand => errand.JumpsLeft is not null) || problem.Freight.Any(freight => freight.JumpsLeft is not null);
            var queue = new PriorityQueue<Stand, (int Late, int Hops, double Distance, long Cost)>();
            var settled = new Dictionary<string, int>();

            var first = new Stand(
                -1, 0, 0, 0,
                [.. problem.Freight.Select(freight => freight.Tonnes)],
                [0, 0],
                [.. goods.Select(name => problem.Aboard.GetValueOrDefault(name))],
                [.. problem.Supplies.Select(supply => supply.Tonnes)]);

            queue.Enqueue(first, (0, 0, 0, 0));

            while (queue.TryDequeue(out var at, out var score))
            {
                // A later arrival with the same work left is only worth following when it has made fewer jumps.
                if (settled.TryGetValue(at.Key, out var fewest) && fewest <= at.Jumps)
                {
                    continue;
                }

                settled[at.Key] = at.Jumps;

                if (at.Done == (1 << problem.Errands.Count) - 1 && at.Owed.All(owed => owed == 0))
                {
                    return score;
                }

                for (var place = 0; place < problem.Places.Count; place++)
                {
                    if (place == at.Place)
                    {
                        continue;
                    }

                    var (jumps, distance, landing) = Leg(problem, at.Place, place);
                    var (seen, done, late) = (at.Seen | (1 << place), at.Done, score.Late);
                    var flown = at.Jumps + jumps;

                    for (var n = 0; n < problem.Errands.Count; n++)
                    {
                        var errand = problem.Errands[n];

                        if ((done & (1 << n)) == 0 && errand.HandIn == place && errand.Visits.All(visit => (seen & (1 << visit)) != 0))
                        {
                            done |= 1 << n;
                            late += errand.JumpsLeft < flown ? 1 : 0;
                        }
                    }

                    var arrived = at with { Place = place, Seen = seen, Done = done, Jumps = timed ? flown : 0 };

                    foreach (var (stand, more, cost) in Trade(problem, goods, arrived, flown, 0))
                    {
                        queue.Enqueue(stand, (late + more, score.Hops + jumps + landing, Math.Round(score.Distance + distance, 6), score.Cost + cost));
                    }
                }
            }

            throw new InvalidOperationException("No order does everything.");
        }

        /// <summary>Every way to hand in and then buy at a stop, a freight or a supply at a time.</summary>
        private static IEnumerable<(Stand Stand, int Late, long Cost)> Trade(MissionRouteProblem problem, string[] goods, Stand stand, int flown, int step)
        {
            if (step < problem.Freight.Count)
            {
                var freight = problem.Freight[step];
                var good = Array.IndexOf(goods, freight.Commodity);
                var most = freight.HandIn == stand.Place ? Math.Min(stand.Owed[step], stand.Old[good] + stand.Carried[good]) : 0;

                for (var tonnes = 0; tonnes <= most; tonnes++)
                {
                    var old = Math.Min(tonnes, stand.Old[good]);
                    var after = stand with
                    {
                        Owed = Less(stand.Owed, step, tonnes),
                        Old = Less(stand.Old, good, old),
                        Carried = Less(stand.Carried, good, tonnes - old),
                    };

                    var late = tonnes > 0 && after.Owed[step] == 0 && freight.JumpsLeft < flown ? 1 : 0;

                    foreach (var (next, more, cost) in Trade(problem, goods, after, flown, step + 1))
                    {
                        yield return (next, late + more, cost);
                    }
                }
            }
            else if (step - problem.Freight.Count is var index && index < problem.Supplies.Count)
            {
                var supply = problem.Supplies[index];
                var good = Array.IndexOf(goods, supply.Commodity);
                var wanted = problem.Freight.Select((freight, n) => freight.Commodity == supply.Commodity ? stand.Owed[n] : 0).Sum() - stand.Old[good] - stand.Carried[good];
                var most = supply.Place == stand.Place ? Math.Min(wanted, Math.Min(stand.Stock[index], problem.FreeHold!.Value - stand.Carried.Sum())) : 0;

                for (var tonnes = 0; tonnes <= Math.Max(0, most); tonnes++)
                {
                    var after = stand with { Stock = supply.Tonnes == 99 ? stand.Stock : Less(stand.Stock, index, tonnes), Carried = Less(stand.Carried, good, -tonnes) };

                    foreach (var (next, more, cost) in Trade(problem, goods, after, flown, step + 1))
                    {
                        yield return (next, more, cost + ((long)supply.UnitPrice * tonnes));
                    }
                }
            }
            else
            {
                yield return (stand, 0, 0);
            }
        }

        private static int[] Less(int[] from, int index, int by)
        {
            var copy = (int[])from.Clone();
            copy[index] -= by;

            return copy;
        }
    }
}
