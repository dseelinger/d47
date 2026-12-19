using D47.Core.Adventures;
using D47.Core.Tests.Adventures;
using D47.Core.Tests.Conversation;
using Xunit;
using static D47.Core.Tests.Adventures.AdventureFixtures;

namespace D47.Core.Tests.Stories;

/// <summary>"Choose option one" acts on the running stock story whose choice is open, and on nothing else.</summary>
public sealed class TheChoicePhrasesActOnTheStoryWaitingOnAChoiceTests
{
    /// <summary>A begun chapter whose choice is open.</summary>
    private static StoryFixtures AtTheChoice(string? storyId)
    {
        var fixtures = new StoryFixtures(new RoundScriptedLlmProvider());

        if (storyId is not null)
        {
            fixtures.SaveRunning(["active"]);
        }

        Assert.Null(fixtures.Book.Write("F1", AChapterCanOfferAChoiceTests.Chapter() with { Key = "active", StoryId = storyId }));
        fixtures.Book.CatchUp([]);
        fixtures.Book.Observe(AChapterCanOfferAChoiceTests.Accept(1), "F1");
        fixtures.Book.Offered("F1", "active", 1, Accepted.AddMinutes(2));

        return fixtures;
    }

    [Fact]
    public void TheRunningStorysOpenChoiceIsChosen()
    {
        using var fixtures = AtTheChoice(StoryFixtures.Id);

        Assert.True(fixtures.Director.ChoiceOpen("F1"));
        Assert.Null(fixtures.Director.Choose("F1", 0, Accepted.AddMinutes(4)).Refusal);
        Assert.Single(fixtures.Book.Store.Find("F1", "active")!.Choices);
    }

    [Fact]
    public void AChoiceOutsideAStoryIsNotChosen()
    {
        using var fixtures = AtTheChoice(null);

        Assert.False(fixtures.Director.ChoiceOpen("F1"));
        Assert.Equal(AdventureChoiceOutcome.NoChoice, fixtures.Director.Choose("F1", 0, Accepted.AddMinutes(4)).Refusal);
        Assert.Empty(fixtures.Book.Store.Find("F1", "active")!.Choices);
    }

    [Fact]
    public void WithNoChoiceOpenThePhrasesAreNotLive()
    {
        using var fixtures = new StoryFixtures(new RoundScriptedLlmProvider());

        Assert.False(fixtures.Director.ChoiceOpen("F1"));
        Assert.Equal(AdventureChoiceOutcome.NoChoice, fixtures.Director.Choose("F1", 0, Accepted).Refusal);
    }
}
