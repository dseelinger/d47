using D47.Core.Stories;
using Xunit;

namespace D47.Core.Tests.Stories;

/// <summary>The story so far, in a written story, is the lines of the last objective reached (#2940).</summary>
public sealed class AWrittenStorysLastLinesAreHeardAgainTests
{
    private const string Commander = WrittenStoryWorld.Commander;

    private static IEnumerable<string> Heard(WrittenStoryWorld world) => world.Director.LastHeard(Commander).Select(line => line.Line.Text);

    [Fact]
    public async Task NothingIsHeardAgainBeforeTheFirstLine()
    {
        var world = new WrittenStoryWorld();
        Assert.Empty(Heard(world));

        Assert.Null(await world.PickAsync());

        Assert.Empty(Heard(world));
    }

    [Fact]
    public async Task TheOpeningIsHeardAgainUntilAnObjectiveIsReached()
    {
        var world = new WrittenStoryWorld();
        Assert.Null(await world.PickAsync());
        await world.TickAsync();

        Assert.NotEmpty(world.Said);
        Assert.Equal(world.Said, Heard(world));
    }

    [Fact]
    public async Task OnlyTheLinesOfTheLastObjectiveReachedAreHeardAgain()
    {
        var world = new WrittenStoryWorld();
        Assert.Null(await world.PickAsync());
        await world.TickAsync();
        var opening = world.Said.Count;

        await world.MarkDoneAsync();

        Assert.True(world.Said.Count > opening);
        Assert.Equal(world.Said.Skip(opening), Heard(world));
        Assert.All(world.Director.LastHeard(Commander), line => Assert.NotEmpty(line.Voice.Recording!.Line));
    }

    [Fact]
    public async Task ANewChaptersOpeningDoesNotReplaceTheLastObjective()
    {
        var world = new WrittenStoryWorld();
        Assert.Null(await world.PickAsync());
        await world.TickAsync();
        await world.MarkDoneAsync();
        var before = world.Said.Count;
        await world.MarkDoneAsync();
        await world.TickAsync();

        Assert.Equal(2, world.Current!.Chapters.Count);
        Assert.Contains("O2 ends", Heard(world));
        Assert.DoesNotContain("C2 starts", Heard(world));
        Assert.Contains("C2 starts", world.Said.Skip(before));
    }
}
