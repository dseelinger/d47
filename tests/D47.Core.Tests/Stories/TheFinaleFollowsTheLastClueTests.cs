using D47.Core.Stories;
using D47.Core.Tests.Conversation;
using Xunit;
using static D47.Core.Tests.Stories.StoryFixtures;

namespace D47.Core.Tests.Stories;

/// <summary>The finale begins with the first chapter written after the last clue, and its clue is due as it begins.</summary>
public sealed class TheFinaleFollowsTheLastClueTests
{
    private static readonly Story AllGiven = new()
    {
        Id = Id,
        Title = Card.Title,
        PublicLayer = Card.Describe(),
        PickedAt = Now,
        BeaconScanAt = Now,
        CluesGiven = 14,
        ClueChapter = 15,
    };

    private static IReadOnlyList<string> Handed(Story story, int finaleChapter, int finaleFrom) =>
        StoryClues.ChapterBeatKeys(story, StoryStage.Finale, true, finaleChapter, finaleFrom);

    [Fact]
    public void TheFinaleWaitsForEveryClueAndNothingElse()
    {
        Assert.False(StoryClues.FinaleDue(AllGiven with { CluesGiven = 13 }));
        Assert.True(StoryClues.FinaleDue(AllGiven));
        Assert.False(StoryClues.FinaleDue(AllGiven with { FinaleFrom = 16 }));
    }

    [Fact]
    public void AFinaleThatFollowsTheLastClueCarriesTheStageThatClueLedTo()
    {
        Assert.Equal(["darkNightOfTheSoul", "breakIntoThree", "finale"], Handed(AllGiven, 1, 16));
        Assert.Equal(["breakIntoThree", "finale"], Handed(AllGiven, 2, 16));
    }

    [Fact]
    public void AFinaleAfterATripThatStayedOpenDoesNotRepeatThatStage() =>
        Assert.Equal(["breakIntoThree", "finale"], Handed(AllGiven, 1, 17));

    [Trait("Category", "Integration")]
    [Fact]
    public async Task TheFirstChapterAfterTheLastClueOpensTheFinale()
    {
        using var fixtures = new StoryFixtures(new RoundScriptedLlmProvider(
            RoundScriptedLlmProvider.Saying(Lines()),
            RoundScriptedLlmProvider.Saying(NothingObjected),
            RoundScriptedLlmProvider.Saying(NextLines),
            RoundScriptedLlmProvider.Saying(NothingObjected)));

        await fixtures.PickAndScanTheBeaconAsync(Now);
        fixtures.Finish("F1", fixtures.Stories.Current("F1")!.CurrentChapter!, Now);
        fixtures.Stories.Update("F1", Id, story => story with { CluesGiven = 14 });

        Assert.Null(fixtures.Director.ClueDue("F1"));
        Assert.Null(await fixtures.Director.Tick("F1", Now.AddMinutes(20))!);

        var story = fixtures.Stories.Current("F1")!;

        Assert.Equal(2, story.FinaleFrom);
        Assert.Equal(1, story.FinaleChapter);
        Assert.Equal(1, fixtures.Asks[^1].Story!.FinaleChapter);

        var prompt = fixtures.Provider.Requests[3].Prompt.History[0].Text;

        Assert.Contains("this is finale chapter 1 of 4.", prompt);
        Assert.Contains($"- darkNightOfTheSoul: {Secret.Beats.DarkNightOfTheSoul}", prompt);

        // Due as the chapter begins, and it does not move the chapter the last clue was given for.
        var due = fixtures.Director.ClueDue("F1");

        Assert.Equal(new StoryClueDue(Id, 14, Finale: true), due);
        Assert.Equal((Card.Title, Secret.Finale[0].Text), fixtures.Director.Clue("F1", due!));

        fixtures.Director.ClueGiven("F1", due!);

        Assert.Null(fixtures.Director.ClueDue("F1"));
        Assert.Equal(1, fixtures.Stories.Current("F1")!.ClueChapter);
        Assert.Contains(Secret.Finale[0].Text, fixtures.Director.HiddenBrief("F1")!);
    }

    [Trait("Category", "Integration")]
    [Fact]
    public async Task ItIsInTheBlackWhenTheStageItCarriesIs()
    {
        using var fixtures = new StoryFixtures(
            new RoundScriptedLlmProvider(RoundScriptedLlmProvider.Saying(Lines()), RoundScriptedLlmProvider.Saying(NothingObjected)),
            Secret with { Black = [new StoryBlackSpan("darkNightOfTheSoul", "breakIntoThree")] });

        await fixtures.PickAndScanTheBeaconAsync(Now);
        fixtures.Finish("F1", fixtures.Stories.Current("F1")!.CurrentChapter!, Now);
        fixtures.Stories.Update("F1", Id, story => story with { CluesGiven = 14 });
        await fixtures.Director.Tick("F1", Now.AddMinutes(20))!;

        var asked = fixtures.Asks[^1].Story!;

        Assert.Equal(1, asked.FinaleChapter);
        Assert.True(asked.InTheBlack);
    }
}
