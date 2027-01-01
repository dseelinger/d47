using System.Diagnostics;
using D47.Core.Knowledge;
using Xunit;

namespace D47.Core.Tests.Knowledge;

/// <summary>Keeps the timing apart from the tests that run side by side.</summary>
[CollectionDefinition(nameof(MissionOrderTimingCollection), DisableParallelization = true)]
public sealed class MissionOrderTimingCollection;

[Collection(nameof(MissionOrderTimingCollection))]
public class OrderingTwentyMissionsIsQuickTests
{
    private static readonly string[] Goods = ["tea", "fish", "gold", "coffee", "silver"];

    /// <summary>Ten or more collect missions to the given number of stations, and couriers and other work for the rest.</summary>
    internal static MissionRouteProblem TwentyMissions(int handIns)
    {
        var random = new Random(20);
        var freight = handIns > 3 ? 10 : 20;

        return new MissionRouteProblem
        {
            Start = (0, 0, 0),
            JumpRange = 10,
            FreeHold = 64,
            Places = [.. Enumerable.Range(0, 36).Select(n => new MissionPlace($"P{n}", $"P{n} Port", (random.Next(-90, 90), random.Next(-90, 90), 0)))],
            Errands = [.. Enumerable.Range(0, 20 - freight).Select(n => new MissionErrand(n + 1, n, n % 2 == 0 ? [n] : [], 10 + n, 30 + (n * 10)))],
            Freight = [.. Enumerable.Range(0, freight).Select(n => new MissionFreight(n + 11, n + 11, Goods[n % 5], 5 + (n * (handIns > 3 ? 9 : 1)), 20 + (n % handIns), 40 + (n * 10)))],
            Supplies = [.. Enumerable.Range(0, 20).Select(n => new MissionSupply(26 + (n % 10), Goods[(n + (n / 10)) % 5], 100 + n, 30 + (n * 20)))],
        };
    }

    [Theory]
    [InlineData(6)]
    [InlineData(3)]
    [InlineData(2)]
    [InlineData(1)]
    public void ItTakesUnderTwoSeconds(int handIns)
    {
        var problem = TwentyMissions(handIns);
        var clock = Stopwatch.StartNew();

        MissionOrder.Of(problem);

        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(2), $"It took {clock.Elapsed.TotalSeconds:0.00} seconds.");
    }
}
