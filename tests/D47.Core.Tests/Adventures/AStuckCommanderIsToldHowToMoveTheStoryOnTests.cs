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

    private static Adventure Chapter(AdventureTrigger? first = null)
    {
        var route = LanternRoute(Accepted) with { StoryId = "a-stock-story" };

        return first is null
            ? route
            : route with { Beats = [route.Beats[0] with { Trigger = first }, .. route.Beats.Skip(1)] };
    }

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
    public void ABeaconScanNamesNoPhraseAndSaysTheScanIsNeeded()
    {
        var beacon = new AdventureTrigger { Kind = TriggerKind.Beacon, SystemAddress = GuardianCores.Beacons.Keys.First(), System = "A beacon" };
        var block = Block(Chapter(beacon));

        Assert.DoesNotContain(AdventureCapability.MarkDonePhrase, block);
        Assert.Contains("the scan itself is the only way past it", block);
    }

    [Fact]
    public void TheOnlyShortStoryNamesTheMarkDonePhrase()
    {
        var block = Block(LanternRoute(Accepted));

        Assert.Contains($"\"{AdventureCapability.MarkDonePhrase}\"", block);
        Assert.Contains("Mark done", block);
    }

    [Fact]
    public void AShortStoryBesideAnotherStoryNamesNoVoicePhrase()
    {
        var block = AdventureContext.Describe(
            [AdventureFold.Start(LanternRoute(Accepted)), AdventureFold.Start(LanternRoute(Accepted) with { Key = "the-quiet-field", Name = "The Quiet Field" })],
            _ => null,
            Now)!;

        Assert.DoesNotContain(AdventureCapability.MarkDonePhrase, block);
        Assert.Contains("press Mark done under NEXT on the short story's page", block);
    }

    [Fact]
    public void ThePhraseTheBlockNamesIsAPhraseOfItsTool()
    {
        var definition = AdventureCapability.Create().Tools.Single(candidate => candidate.Name == AdventureCapability.MarkDoneTool);

        Assert.Contains(definition.Commands, command => command.Phrase == AdventureCapability.MarkDonePhrase);
        Assert.Contains($"\"{AdventureCapability.MarkDonePhrase}\"", Block(Chapter()));
    }
}
