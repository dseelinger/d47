using D47.Core.Adventures;
using D47.Core.Goals;
using D47.Core.Journal;
using D47.Core.Stories;
using D47.Core.Tests.Adventures;
using D47.Core.Tests.Conversation;
using Xunit;
using static D47.Core.Tests.Conversation.RoundScriptedLlmProvider;
using static D47.Core.Tests.Stories.StoryFixtures;

namespace D47.Core.Tests.Stories;

/// <summary>With Raise my weakest areas on, a chapter between act one and the finale carries at most one step in a Goals area.</summary>
public sealed class AStoryRaisesTheWeakestAreaTests
{
    /// <summary>A Commander whose Combat rank is a quarter or less from the next, with every other career known and further on.</summary>
    private static CommanderGameState NearACombatRank()
    {
        var game = Loaded(1_000_000, cargo: 4);

        foreach (var json in new[]
        {
            $$"""{ "timestamp":"{{AdventureFixtures.Stamp(Now)}}", "event":"Location", "StarSystem":"Somewhere", "StarPos":[0,0,100], "SystemAddress":7, "Docked":false }""",
            $$"""{ "timestamp":"{{AdventureFixtures.Stamp(Now)}}", "event":"Rank", "Combat":1, "Trade":5, "Explore":2, "Soldier":5, "Exobiologist":5, "Empire":9, "Federation":9, "CQC":0 }""",
            $$"""{ "timestamp":"{{AdventureFixtures.Stamp(Now)}}", "event":"Progress", "Combat":80, "Trade":10, "Explore":10, "Soldier":10, "Exobiologist":10, "Empire":10, "Federation":10, "CQC":0 }""",
        })
        {
            game.Apply(AdventureFixtures.Event(json));
        }

        return game;
    }

    private static StoryFixtures Fixtures(bool raising, Func<Story, Story>? change = null, params string[] answers)
    {
        string[] rounds = answers.Length > 0 ? answers : [Lines(), NothingObjected, NextLines, NothingObjected];

        // The fixture story's second chapter opens a span, which needs a place out in the black to end at.
        var fixtures = new StoryFixtures(
            new RoundScriptedLlmProvider([.. rounds.Select(round => Saying(round))]), stations: ADrawnSpanPutsChaptersInTheBlackUntilItClosesTests.OnTheWayOut());
        var game = NearACombatRank();
        var story = new Story { Id = Id, Title = Card.Title, PublicLayer = Card.Describe(), PickedAt = Now, BeaconScanAt = Now };

        fixtures.Director.Game = () => game;
        fixtures.Director.Ratings = () => new D47.Core.Configuration.CareerRatingSettings
        {
            Combat = 1, Trading = 0, Mining = 0, Exploration = 100, Exobiology = 0, Passengers = 0, SearchAndRescue = 0, Crime = 0,
        };
        fixtures.Director.RaiseWeakestAreas = () => raising;
        fixtures.Stories.Save("F1", change is null ? story : change(story));

        return fixtures;
    }

    private static async Task<AdventureStory> WriteAsync(StoryFixtures fixtures, int days = 0)
    {
        var refusal = await fixtures.Director.WriteNextAsync("F1", Now.AddDays(days), CancellationToken.None);

        Assert.True(refusal is null, $"{refusal} {fixtures.LastRefusal}");

        return fixtures.Asks[^1].Story!;
    }

    [Fact]
    public async Task OffNoChapterCarriesAStep()
    {
        using var fixtures = Fixtures(raising: false);

        Assert.Null((await WriteAsync(fixtures)).Goal);
        Assert.Empty(fixtures.Stories.Current("F1")!.AreasWorked);
    }

    [Fact]
    public async Task OnEachChapterCarriesOneStepAndTheNextWorksAnotherArea()
    {
        using var fixtures = Fixtures(raising: true);

        var first = await WriteAsync(fixtures);

        Assert.True(first.Goal?.Objective is { Kind: TriggerKind.Rank, Career: "Combat", Rank: 2 });
        Assert.Equal(ChapterDraw.Slots - 1, first.Slots!.Count);

        var story = fixtures.Stories.Current("F1")!;

        Assert.Equal([KeyValuePair.Create(1, "rank.combat")], story.AreasWorked);
        Assert.Contains(fixtures.Book.Store.Find("F1", story.CurrentChapter!)!.Beats.SelectMany(beat => beat.Steps), step => step.Trigger is { Kind: TriggerKind.Rank, Career: "Combat", Rank: 2 });

        fixtures.Finish("F1", story.CurrentChapter!, Now);

        var second = await WriteAsync(fixtures, days: 3);

        Assert.Equal("rank.explore", second.Goal?.Key);
        Assert.Equal("Explore", second.Goal?.Draw);
        Assert.Equal("rank.explore", fixtures.Stories.Current("F1")!.AreasWorked[2]);
        Assert.Equal("rank.combat", fixtures.Stories.Current("F1")!.AreasWorked[1]);
    }

    [Fact]
    public async Task AChapterWrittenAgainDoesNotCountItsOwnAreaAsRecent()
    {
        using var fixtures = Fixtures(raising: true);

        await WriteAsync(fixtures);
        fixtures.Stories.Update("F1", Id, story => story with { Rewrite = new StoryRewrite(story.CurrentChapter!, Now.AddMinutes(5), []) });

        Assert.Equal("rank.combat", (await WriteAsync(fixtures)).Goal?.Key);
        Assert.Equal([KeyValuePair.Create(1, "rank.combat")], fixtures.Stories.Current("F1")!.AreasWorked);
    }

    [Fact]
    public async Task TheChapterThatEndsActOneAndTheFinaleCarryNone()
    {
        using var actOne = Fixtures(raising: true, story => story with { BeaconNarrated = true, ClueChapter = 1 });
        using var finale = Fixtures(raising: true, story => story with { CluesGiven = 14 });

        Assert.Null((await WriteAsync(actOne)).Goal);

        var closing = await WriteAsync(finale);

        Assert.Equal(1, closing.FinaleChapter);
        Assert.Null(closing.Goal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OnlyWithTheSettingOffIsAThirdChapterAComfortChapter(bool raising)
    {
        using var fixtures = Fixtures(raising, story => story with { BeaconScanAt = Now.AddDays(-1), Chapters = ["one", "two"] });

        // No rank has been read, so no area gives a step and the draw is the only difference.
        var game = Loaded(1_000_000, statistics: """ "Exobiology":{ "Organic_Data":0 } """);

        fixtures.Director.Game = () => game;
        fixtures.Director.Ratings = () => new D47.Core.Configuration.CareerRatingSettings
        {
            Combat = 0, Trading = 0, Mining = 0, Exploration = 100, Exobiology = 1, Passengers = 0, SearchAndRescue = 0, Crime = 0,
        };

        foreach (var key in new[] { "one", "two" })
        {
            var beat = AdventureFixtures.Beat("There", "setup", new AdventureTrigger { Kind = TriggerKind.Arrive, SystemAddress = 9, System = "There" }, "Go.");

            Assert.Null(fixtures.Book.Write("F1", GeneratedChapter(key, key, Id, DebtSpine, beat)));
        }

        await fixtures.Director.WriteNextAsync("F1", Now, CancellationToken.None);

        var asked = fixtures.Asks[0].Story!;

        Assert.Equal(3, asked.Chapter);
        Assert.Null(asked.Goal);
        Assert.Equal(!raising, asked.Slots![0].Kind == TriggerKind.Organic);
    }

    [Fact]
    public async Task AnAreaTheStoryRefusedGivesWayToTheNext()
    {
        using var fixtures = Fixtures(raising: true, story => story with { AreasRefused = ["rank.combat"] });

        Assert.Equal("rank.explore", (await WriteAsync(fixtures)).Goal?.Key);
    }

    [Fact]
    public async Task RefusingTheChaptersRankObjectiveRefusesItsArea()
    {
        using var fixtures = Fixtures(raising: true, answers: [Lines(), NothingObjected, PlannedChapterWorld.NewWords(), NothingObjected]);

        await WriteAsync(fixtures);

        var key = fixtures.Stories.Current("F1")!.CurrentChapter!;
        var at = Now;

        while (fixtures.Book.Standing("F1", key)!.CurrentTrigger is { Kind: not TriggerKind.Rank } trigger)
        {
            fixtures.Fire("F1", key, trigger, at = at.AddMinutes(1));
        }

        fixtures.Director.Clock = () => at.AddHours(1);

        Assert.Null(await fixtures.Director.RefuseBeatAsync("F1", CancellationToken.None));
        Assert.Equal(["rank.combat"], fixtures.Stories.Current("F1")!.AreasRefused);
        Assert.Empty(fixtures.Stories.Current("F1")!.Refused);
    }

    [Fact]
    public async Task TheWriterIsToldTheAreaAndTheObjective()
    {
        var goal = new GoalClimbStep("rank.combat") { Objective = new AdventureTrigger { Kind = TriggerKind.Rank, Career = "Combat", Rank = 2 } };

        var prompt = await LinesPrompt(goal, PlannedChapterWorld.Bounty);

        Assert.Contains("This chapter works on their Combat rank: it must contain a \"rank\" objective for", prompt);
        Assert.Contains("It is the chapter's step in what the Commander is furthest behind in, their Combat rank.", prompt);
        Assert.DoesNotContain("Elite V", prompt);
    }

    [Fact]
    public async Task TheWriterIsToldWhichDrawnActivityRaisesTheArea()
    {
        var goal = new GoalClimbStep("rank.explore") { Draw = "Explore" };

        var prompt = await LinesPrompt(goal, new DrawnActivity(TriggerKind.Map, null, 2), PlannedChapterWorld.Bounty);

        Assert.Contains("This chapter works on their Exploration rank: the drawn activity to map bodies with the surface mapper raises it.", prompt);
    }

    [Fact]
    public void ASpanOfAKindThisBuildDoesNotHaveIsDroppedAndTheStoryLoads()
    {
        using var fixtures = new StoryFixtures(new RoundScriptedLlmProvider());
        var span = new DrawnSpan(DrawnSpanKind.Sight, "Somewhere", 9, new StarPosition(0, 0, 900), 1, new StarPosition(0, 0, 0), DrawnSpanPhase.Out, 1, 2);

        fixtures.SaveRunning([]);
        fixtures.Stories.Update("F1", Id, story => story with { DrawnSpan = span });

        Assert.Equal(span, Reopened(fixtures).DrawnSpan);

        var saved = fixtures.Files.ReadText(fixtures.StoryPath)!;

        Assert.Contains("\"sight\"", saved, StringComparison.Ordinal);
        fixtures.Files.WriteText(fixtures.StoryPath, saved.Replace("\"sight\"", "\"engineers\"", StringComparison.Ordinal));

        Assert.Null(Reopened(fixtures).DrawnSpan);
    }

    private static Story Reopened(StoryFixtures fixtures) =>
        new StoryFixtures(new RoundScriptedLlmProvider(), reopening: fixtures).Stories.Current("F1")!;

    /// <summary>The prompt of the lines call that writes a planned chapter working <paramref name="goal"/> through <paramref name="slots"/>.</summary>
    private static async Task<string> LinesPrompt(GoalClimbStep goal, params DrawnActivity[] slots)
    {
        var ask = PlannedChapterWorld.Ask(PlannedChapterWorld.Story with { Slots = slots, Goal = goal });
        var plan = await PlannedChapterWorld.PlanAsync(ask);
        var provider = new RoundScriptedLlmProvider(Saying(PlannedChapterWorld.Lines(plan.Objectives.Count)), Saying(PlannedChapterWorld.NoObjections));
        var outcome = await PlannedChapterWorld.Generator(provider).GenerateAsync(ask, Now, CancellationToken.None);

        Assert.True(outcome.Succeeded, outcome.Refusal);

        return provider.Requests[0].Prompt.History[0].Text;
    }
}
