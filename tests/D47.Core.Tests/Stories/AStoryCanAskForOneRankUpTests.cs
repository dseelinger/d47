using D47.Core.Adventures;
using D47.Core.Stories;
using Xunit;
using static D47.Core.Tests.Adventures.AdventureFixtures;

namespace D47.Core.Tests.Stories;

/// <summary>A rank objective written as +1 is done by the next promotion in its career, whatever rank the Commander has.</summary>
public sealed class AStoryCanAskForOneRankUpTests
{
    private const string CombatUp = "do: rank\ncareer: Combat\nrank: +1";

    private static string Asking(string objective) => WrittenStories.With("do: bounty\ncount: 3", objective);

    private static AdventureTrigger TriggerOf(string document) =>
        StoryDocument.Parse(document).Story.Chapters[0].Objectives[0].Steps[0].Trigger;

    private static AdventureTrigger Up(string career) => new() { Kind = TriggerKind.Rank, Career = career, RankUp = true };

    private static Adventure RankUp(string career) => new()
    {
        Key = "rank-up",
        Name = "Rank Up",
        Source = AdventureSource.Generated,
        Beats = [Beat("Promotion", "finale", Up(career), "Well.")],
        AcceptedAt = Accepted,
    };

    [Fact]
    public void PlusOneIsAcceptedAndKept()
    {
        var document = Asking(CombatUp);
        var trigger = TriggerOf(document);

        Assert.Empty(StoryDocument.Parse(document).Faults);
        Assert.Equal(TriggerKind.Rank, trigger.Kind);
        Assert.Equal("Combat", trigger.Career);
        Assert.True(trigger.RankUp);
        Assert.Null(trigger.Rank);
    }

    [Fact]
    public void EveryCareerAndNavyTakesPlusOne()
    {
        foreach (var career in Careers.Keys)
        {
            Assert.Empty(AdventureValidation.Problems(RankUp(career)));
        }
    }

    [Theory]
    [InlineData("+2")]
    [InlineData("+0")]
    [InlineData("-1")]
    public void NoOtherRelativeRankIsAccepted(string rank)
    {
        var faults = StoryDocument.Parse(Asking($"do: rank\ncareer: Combat\nrank: {rank}")).Faults;

        Assert.Contains(faults, fault => fault.Text.Contains("+1 for one rank up", StringComparison.Ordinal));
    }

    [Fact]
    public void APowerPlayRankIsNotWrittenAsPlusOne()
    {
        var faults = StoryDocument.Parse(Asking("do: powerrank\nrank: +1")).Faults;

        Assert.Contains(faults, fault => fault.Text.Contains("a PowerPlay rank is written as its number", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(9)]
    public void APromotionInTheCareerAtAnyRankFinishesIt(int rank)
    {
        var standing = AdventureFold.Apply(AdventureFold.Start(RankUp("Combat")), Promotion("Combat", rank, Accepted.AddMinutes(1)));

        Assert.True(standing.IsDone);
    }

    [Fact]
    public void APromotionInAnotherCareerDoesNot()
    {
        var standing = AdventureFold.Apply(AdventureFold.Start(RankUp("Combat")), Promotion("Trade", 4, Accepted.AddMinutes(1)));

        Assert.False(standing.IsDone);
    }

    [Fact]
    public void APromotionOfTwoRanksAtOnceFinishesIt()
    {
        var start = AdventureFold.Apply(AdventureFold.Start(RankUp("Exobiologist")), Promotion("Exobiologist", 0, Accepted.AddMinutes(-5)));
        var standing = AdventureFold.Apply(start, Promotion("Exobiologist", 2, Accepted.AddMinutes(1)));

        Assert.True(standing.IsDone);
    }

    [Fact]
    public void APromotionBeforeTheObjectiveAppearedDoesNotCount()
    {
        var standing = AdventureFold.Apply(AdventureFold.Start(RankUp("Combat")), Promotion("Combat", 5, Accepted.AddMinutes(-1)));

        Assert.False(standing.IsDone);
    }

    [Fact]
    public void ThePanelSaysOneRankUpInTheCareersWord()
    {
        Assert.Equal("raise your Combat rank by one", Up("Combat").Describe());
        Assert.Equal("raise your Exploration rank by one", Up("Explore").Describe());
        Assert.Equal("raise your Federal Navy rank by one", Up("Federation").Describe());
        Assert.Equal("You raised your Combat rank by one.", Up("Combat").Done());
    }

    [Fact]
    public void AnAbsoluteRankReadsAsBefore()
    {
        var trigger = TriggerOf(Asking("do: rank\ncareer: Combat\nrank: 4"));

        Assert.False(trigger.RankUp);
        Assert.Equal("reach Combat Rank 4 of 13, Expert", trigger.Describe());
    }

    [Fact]
    public void TheStoreKeepsPlusOne()
    {
        var stored = AdventureStore.FromTrigger(AdventureStore.ToTrigger(Up("Combat")), TriggerKind.Rank);

        Assert.True(stored.RankUp);
        Assert.Null(AdventureStore.ToTrigger(new AdventureTrigger { Kind = TriggerKind.Rank, Career = "Combat", Rank = 4 }).RankUp);
    }
}
