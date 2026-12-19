using D47.Core.Adventures;
using D47.Core.Knowledge;
using D47.Core.Tests.Conversation;
using Xunit;

namespace D47.Core.Tests.Adventures;

public sealed class ASearchOutageIsRetriedNotRefusedTests
{
    [Fact]
    public async Task AFailedLookupIsRetriedAfterTheDelayAndLeavesNoOutage()
    {
        var time = new ManualTime();
        var galaxy = new StoryGalaxy { SystemOutages = 1 };
        var resolver = new AdventureResolver(galaxy) { Time = time };

        var system = await PumpAsync(
            resolver.SystemAsync("Dyson's Hollow", CancellationToken.None), time);

        Assert.NotNull(system);
        Assert.Null(resolver.Outage);
    }

    private static async Task<T> PumpAsync<T>(Task<T> task, ManualTime time)
    {
        for (var pass = 0; pass < 200 && !task.IsCompleted; pass++)
        {
            time.Advance(AdventureResolver.OutageRetryDelay);
            await Task.WhenAny(task, Task.Delay(10, TestContext.Current.CancellationToken));
        }

        return await task.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
    }
}
