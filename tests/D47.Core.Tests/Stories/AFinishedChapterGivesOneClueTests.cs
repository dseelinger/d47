using D47.Core.Audio;
using D47.Core.Journal;
using D47.Core.Stories;
using D47.Core.Tests.Conversation;
using D47.Core.Tests.Persona;
using Xunit;
using static D47.Core.Tests.Stories.StoryFixtures;

namespace D47.Core.Tests.Stories;

/// <summary>
/// After act one each finished chapter makes one clue due, whatever the date or the play session, and the next chapter is
/// not started until that clue is given. The hidden layer every speaker reads names only the clues already given.
/// </summary>
public sealed class AFinishedChapterGivesOneClueTests
{
    private static readonly Story ThreeGiven = new()
    {
        Id = Id,
        Title = Card.Title,
        PublicLayer = Card.Describe(),
        PickedAt = Now,
        BeaconScanAt = Now,
        CluesGiven = 3,
        ClueChapter = 4,
        Chapters = ["one", "two", "three", "four", "five"],
    };

    [Fact]
    public void TheNextClueIsDueOnceTheChapterIsFinished()
    {
        Assert.Null(StoryClues.Due(ThreeGiven, chapterDone: false));
        Assert.Equal(new StoryClueDue(Id, 3), StoryClues.Due(ThreeGiven, chapterDone: true));
    }

    [Fact]
    public void AChapterGivesNoSecondClue() =>
        Assert.Null(StoryClues.Due(ThreeGiven with { CluesGiven = 4, ClueChapter = 5 }, chapterDone: true));

    [Fact]
    public void NoClueComesBeforeTheBeaconIsScanned() =>
        Assert.Null(StoryClues.Due(ThreeGiven with { BeaconScanAt = null, CluesGiven = 0, ClueChapter = null }, chapterDone: true));

    [Fact]
    public void TheStageMovesOneStepWithEachClue()
    {
        var eight = ThreeGiven with { CluesGiven = 8 };

        Assert.Equal(StoryStage.FunAndGames, StoryClues.Stage(eight));
        Assert.Equal(StoryStage.Midpoint, StoryClues.Stage(eight with { CluesGiven = 9 }));
    }

    [Fact]
    public void TheHiddenLayerBriefCarriesThePlainWordsRule() =>
        Assert.Contains(PlainWords.Rule, StoryClues.Brief(ThreeGiven, Secret), StringComparison.Ordinal);

    [Fact]
    public void AGivenClueEntersTheHiddenLayerAndALaterOneDoesNot()
    {
        var before = StoryClues.Brief(ThreeGiven with { CluesGiven = 0 }, Secret);

        Assert.Contains(Secret.Secret, before);
        Assert.Contains(StoryClues.Rule, before);
        Assert.DoesNotContain(Secret.Clues[0].Text, before);

        var after = StoryClues.Brief(ThreeGiven with { CluesGiven = 1 }, Secret);

        Assert.Contains(Secret.Clues[0].Text, after);
        Assert.DoesNotContain(Secret.Clues[1].Text, after);
        Assert.DoesNotContain(Secret.Clues[2].Text, after);
    }

    [Trait("Category", "Integration")]
    [Fact]
    public async Task TheChapterWithTheBeaconScanGivesNoClueAndTheOneAfterItDoes()
    {
        using var fixtures = new StoryFixtures(new RoundScriptedLlmProvider(
            RoundScriptedLlmProvider.Saying(Lines()),
            RoundScriptedLlmProvider.Saying(NothingObjected),
            RoundScriptedLlmProvider.Saying(NextLines),
            RoundScriptedLlmProvider.Saying(NothingObjected),
            RoundScriptedLlmProvider.Saying(ThirdLines),
            RoundScriptedLlmProvider.Saying(NothingObjected)));

        await fixtures.PickAndScanTheBeaconAsync(Now);
        Assert.Equal(StoryWait.None, fixtures.Director.Waiting("F1"));
        fixtures.Finish("F1", fixtures.Stories.Current("F1")!.CurrentChapter!, Now);

        Assert.Equal(1, fixtures.Stories.Current("F1")!.ClueChapter);
        Assert.Null(fixtures.Director.ClueDue("F1"));
        Assert.Equal(StoryWait.NextChapter, fixtures.Director.Waiting("F1"));
        Assert.Null(await fixtures.Director.Tick("F1", Now)!);

        Assert.Equal("Break into Two", fixtures.Asks[^1].Story!.Stage);
        Assert.Null(fixtures.Director.ClueDue("F1"));

        fixtures.Finish("F1", fixtures.Stories.Current("F1")!.CurrentChapter!, Now.AddMinutes(30));

        // Due within the same play session, and the next chapter waits for it however long it takes.
        var due = fixtures.Director.ClueDue("F1");

        Assert.Equal(new StoryClueDue(Id, 0), due);
        Assert.Equal(StoryWait.Clue, fixtures.Director.Waiting("F1"));
        Assert.Equal((Card.Title, Secret.Clues[0].Text), fixtures.Director.Clue("F1", due!));
        Assert.DoesNotContain(Secret.Clues[0].Text, fixtures.Director.HiddenBrief("F1")!);
        Assert.Null(fixtures.Director.Tick("F1", Now.AddHours(1)));
        Assert.Null(fixtures.Director.Tick("F1", Now.AddDays(400)));
        Assert.Equal(2, fixtures.Asks.Count);

        fixtures.Director.ClueGiven("F1", due!);

        Assert.Contains(Secret.Clues[0].Text, fixtures.Director.HiddenBrief("F1")!);
        Assert.Null(fixtures.Director.Clue("F1", due!));
        Assert.Null(fixtures.Director.ClueDue("F1"));
        Assert.Null(await fixtures.Director.Tick("F1", Now.AddHours(1))!);

        var story = fixtures.Stories.Current("F1")!;

        Assert.Equal(3, story.Chapters.Count);
        Assert.Equal((1, 2), (story.CluesGiven, story.ClueChapter));
        Assert.Equal("Fun and Games", fixtures.Asks[^1].Story!.Stage);
    }

    [Trait("Category", "Integration")]
    [Fact]
    public async Task AFinishedChapterWaitingForItsClueIsNotAbandonedWhenAVoiceIsLost()
    {
        using var fixtures = StoryFixtures.ScriptedWith(Lines());

        await fixtures.PickAndScanTheBeaconAsync(Now);

        var chapter = fixtures.Stories.Current("F1")!.CurrentChapter!;

        fixtures.Stories.Update("F1", Id, story => story with { ClueChapter = 0 });
        fixtures.Finish("F1", chapter, Now);
        fixtures.Director.VoicesHere = () => new CastVoicesHere(false, false, false);

        Assert.Null(fixtures.Director.Tick("F1", Now.AddMinutes(10)));
        Assert.Equal(StoryState.Running, fixtures.Stories.Current("F1")!.State);
        Assert.True(fixtures.Book.Store.Find("F1", chapter)!.IsActive);
        Assert.Equal(new StoryClueDue(Id, 0), fixtures.Director.ClueDue("F1"));
    }

    [Trait("Category", "Integration")]
    [Fact]
    public async Task ReplayedSessionsAreCountedOnce()
    {
        using var fixtures = StoryFixtures.ScriptedWith(Lines());

        await fixtures.PickAndScanTheBeaconAsync(Now);

        fixtures.Director.Observe(LoadGame(Now.AddDays(1)), "F1");
        fixtures.Director.Observe(LoadGame(Now.AddDays(1)), "F1");

        Assert.Equal(1, fixtures.Stories.Current("F1")!.Sessions);
    }

    private static JournalEvent LoadGame(DateTimeOffset at) => BeaconFixture.Event(
        $$"""{ "timestamp":"{{at.UtcDateTime:yyyy-MM-ddTHH:mm:ssZ}}", "event":"LoadGame", "FID":"F1", "Commander":"Test" }""");
}
