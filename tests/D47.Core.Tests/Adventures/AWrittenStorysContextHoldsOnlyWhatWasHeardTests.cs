using D47.Core.Adventures;
using D47.Core.Stories;
using D47.Core.Tests.Stories;
using Xunit;

namespace D47.Core.Tests.Adventures;

/// <summary>The model reads the lines of a written story played so far and the current objective, and none the Commander has not reached (#2938).</summary>
public sealed class AWrittenStorysContextHoldsOnlyWhatWasHeardTests
{
    private const string Commander = WrittenStoryWorld.Commander;

    private static string Block(WrittenStoryWorld world) =>
        AdventureContext.Describe(world.Book.Audible(Commander, world.Now), _ => null, world.Now, world.Director.Played(Commander))!;

    [Fact]
    public async Task EveryLineSaidIsThereAndNoLineToCome()
    {
        var world = new WrittenStoryWorld();
        await world.PickAsync();
        var lines = StoryDocument.LinesOf(world.Written).Select(line => line.Text).ToList();

        while (world.Current is not null && !world.Chapter.IsDone)
        {
            await world.TickAsync();
            var block = Block(world);

            foreach (var line in lines)
            {
                Assert.Equal(world.Said.Contains(line), block.Contains($": {line}\n", StringComparison.Ordinal) || block.Contains($": {line}\r", StringComparison.Ordinal) || block.EndsWith(line, StringComparison.Ordinal));
            }

            await world.MarkDoneAsync();
        }

        Assert.Null(world.Current);
    }

    [Fact]
    public async Task LaterObjectivesTitlesAndReasonsAreNotThere()
    {
        var world = new WrittenStoryWorld();
        await world.PickAsync();
        await world.TickAsync();

        var block = Block(world);

        Assert.StartsWith(AdventureContext.WrittenLabel, block, StringComparison.Ordinal);
        Assert.Contains("O1 why", block, StringComparison.Ordinal);
        Assert.DoesNotContain("O2 why", block, StringComparison.Ordinal);
        Assert.DoesNotContain("foreshadow", block, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("mark this objective done", block, StringComparison.Ordinal);
        Assert.DoesNotContain("never ask", block, StringComparison.OrdinalIgnoreCase);
    }
}
