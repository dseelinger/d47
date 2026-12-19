using D47.Core.Adventures;
using D47.Core.Capabilities.Builtin;
using D47.Core.Persona;
using Xunit;
using static D47.Core.Tests.Adventures.AdventureFixtures;

namespace D47.Core.Tests.Adventures;

/// <summary>The story block tells the model what the Commander can say when an objective will not complete.</summary>
public sealed class AStuckCommanderIsToldHowToMoveTheStoryOnTests
{
    private static readonly DateTimeOffset Now = Accepted.AddHours(1);

    private static string Block(Adventure adventure) =>
        AdventureContext.Describe([AdventureFold.Start(adventure)], _ => null, Now)!;

    private static Adventure Chapter() => LanternRoute(Accepted) with { StoryId = "a-stock-story" };

    [Fact]
    public void ARunningChapterNamesOnlyMarkDoneAndSaysTheModelCannotMoveIt()
    {
        var block = Block(Chapter());

        Assert.Contains($"\"{AdventureCapability.MarkDonePhrase}\"", block);
        Assert.Contains("Mark done", block);
        Assert.DoesNotContain("Change objective", block);
        Assert.DoesNotContain("Never ask this", block);
        Assert.Contains("you cannot complete, skip or change one", block);
    }

    [Fact]
    public void ThePhraseTheBlockNamesIsAPhraseOfItsTool()
    {
        var definition = AdventureCapability.Create().Tools.Single(candidate => candidate.Name == AdventureCapability.MarkDoneTool);

        Assert.Contains(definition.Commands, command => command.Phrase == AdventureCapability.MarkDonePhrase);
        Assert.Contains($"\"{AdventureCapability.MarkDonePhrase}\"", Block(Chapter()));
    }
}
