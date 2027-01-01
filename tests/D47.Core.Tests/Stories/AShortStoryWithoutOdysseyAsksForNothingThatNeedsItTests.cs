using D47.Core.Adventures;
using D47.Core.Conversation;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Stories;
using D47.Core.Tests.Adventures;
using D47.Core.Tests.Conversation;
using Xunit;

namespace D47.Core.Tests.Stories;

/// <summary>A short story written while the last LoadGame ran without Odyssey has only objectives that can be met without it.</summary>
public sealed class AShortStoryWithoutOdysseyAsksForNothingThatNeedsItTests
{
    private const uint Seeds = 150;

    private const string LeftOut = "Elite last ran without Odyssey, so I left out what needs it: analyse organic samples.";

    private const string AsksForSamples = """{"home": false, "system": null, "activities": [{"activity": "organic", "count": 4}, {"activity": "bounty", "count": 7}], "ship": null, "changes": true}""";

    private static readonly DateTimeOffset Now = new(2026, 11, 1, 12, 0, 0, TimeSpan.Zero);

    private static readonly AdventureTrigger Organic = new() { Kind = TriggerKind.Organic, Count = 3 };

    private static CommanderGameState State(bool? odyssey)
    {
        var state = PlannedChapterWorld.State();

        state.Apply(OdysseySupport.LoadGame(Now, odyssey));
        Assert.Equal(odyssey, state.Session.Odyssey);

        return state;
    }

    private static AdventureGenerator Generator(bool? odyssey, ILlmProvider? provider = null, PlannedChapterWorld.Galaxy? galaxy = null)
    {
        var state = State(odyssey);

        return PlannedChapterWorld.Generator(provider, galaxy ?? PlannedChapterWorld.Roomy(), () => state);
    }

    private static RoundScriptedLlmProvider Answering(params string[] answers) =>
        new([.. answers.Select(answer => RoundScriptedLlmProvider.Saying(answer))]);

    private static bool NeedsOdyssey(AdventureTrigger trigger) =>
        ChapterActivities.Find(trigger.Kind, trigger.MissionFamily, trigger.Organic) is { } row && OdysseyNeeds.Is(row);

    private static IEnumerable<AdventureTrigger> Steps(ChapterPlan plan) => plan.Objectives.SelectMany(objective => objective.Steps);

    private static IEnumerable<AdventureTrigger> Steps(Adventure draft) => draft.Beats.SelectMany(beat => beat.Steps).Select(step => step.Trigger);

    private static async Task<IReadOnlyList<ChapterPlan>> PlansAsync(bool? odyssey, PlannedChapterWorld.Galaxy? galaxy = null)
    {
        var generator = Generator(odyssey, galaxy: galaxy);
        var ask = new AdventureAsk(AdventureReach.Session, AdventureLength.Long);
        var facts = AdventureGenerator.Facts.Of(State(odyssey), ask);
        var plans = new List<ChapterPlan>();

        for (var seed = 1u; seed <= Seeds; seed++)
        {
            var planned = await generator.ShortPlanAsync(ask, facts, AdventureGenerator.ShortWants.None, seed, TestContext.Current.CancellationToken);

            Assert.True(planned.Succeeded, planned.Refusal?.Text);
            plans.Add(planned.Plan!);
        }

        return plans;
    }

    private static string Describe(ChapterPlan plan) => string.Join("; ", Steps(plan).Select(step => step.Describe()));

    [Fact]
    public async Task NoDrawnActivityNeedsOdyssey()
    {
        Assert.Contains((await PlansAsync(true)).SelectMany(Steps), NeedsOdyssey);
        Assert.DoesNotContain((await PlansAsync(false)).SelectMany(Steps), NeedsOdyssey);
    }

    [Fact]
    public async Task AnUnknownFlagPlansWhatOdysseyDoes() =>
        Assert.Equal((await PlansAsync(true)).Select(Describe), (await PlansAsync(null)).Select(Describe));

    [Fact]
    public async Task NoStopDocksAtAnOdysseySettlementOrLandsOnABodyWithAnAtmosphere()
    {
        var galaxy = PlannedChapterWorld.Roomy();

        galaxy.MoreStations.Add(new StationSummary
        {
            Name = "Fixture Farm", SystemName = "Farm", SystemAddress = 980, MarketId = 9800, Position = new StarPosition(115, 0, 0), Type = "Settlement", LargePads = 1,
        });
        galaxy.MoreBodies.Add(new BodySummary
        {
            Name = "Misty 1", SystemName = "Misty", SystemAddress = 981, BodyId = 1, Position = new StarPosition(115, 5, 0), IsLandable = true, Atmosphere = "Thin Carbon dioxide",
        });
        galaxy.MoreBodies.Add(new BodySummary
        {
            Name = "Bare 1", SystemName = "Bare", SystemAddress = 982, BodyId = 1, Position = new StarPosition(115, 6, 0), IsLandable = true, Atmosphere = "No atmosphere",
        });

        static bool Farm(AdventureTrigger step) => step is { Kind: TriggerKind.Dock, Station: "Fixture Farm" };
        static bool Misty(AdventureTrigger step) => step is { Kind: TriggerKind.Land, Body: "Misty 1" };

        var with = (await PlansAsync(true, galaxy)).SelectMany(Steps).ToList();
        var without = (await PlansAsync(false, galaxy)).SelectMany(Steps).ToList();

        Assert.Contains(with, Farm);
        Assert.Contains(with, Misty);
        Assert.DoesNotContain(without, Farm);
        Assert.DoesNotContain(without, Misty);
        Assert.Contains(without, step => step is { Kind: TriggerKind.Land, Body: "Bare 1" });
        Assert.Contains(without, step => step is { Kind: TriggerKind.Scan, Body: "Misty 1" });
    }

    private static List<DrawnActivity> Events(bool odyssey, StepEventCatalogue catalogue, int seeds) =>
    [
        .. Enumerable.Range(0, seeds).SelectMany(seed => ChapterDraw.Draw(
                CareerWeights.From(null, CareerStatistics.Empty), RankState.Empty, new ShipLoadout { Type = "cobramkiii", CargoCapacity = 64, Modules = [] }, odyssey,
                [], null, comfort: false, CareerStatistics.Empty, 0, (uint)seed, events: catalogue))
            .Where(slot => slot.Kind == TriggerKind.Event),
    ];

    [Fact]
    public void ACrimeStepNamesNoOnFootCrimeAndStillNamesOthers()
    {
        var catalogue = StepEventCatalogue.Parse(
            "journal\tCommitCrime\tyes\t\tCrime\tA crime was recorded.\n",
            "CommitCrime\tCrimeType\tstring\t\tyes\nCommitCrime\tCrimeType\tstring\tassault\tyes\nCommitCrime\tCrimeType\tstring\tonFoot_assault\tyes\nCommitCrime\tCrimeType\tstring\tonFoot_murder\tyes\n");

        static IReadOnlyList<string?> Crimes(IEnumerable<DrawnActivity> slots) => [.. slots.SelectMany(slot => slot.Where).Select(pair => pair.Value).Distinct().Order(StringComparer.Ordinal)];

        Assert.Equal(["assault", "onFoot_assault", "onFoot_murder"], Crimes(Events(true, catalogue, 600)));
        Assert.Equal(["assault"], Crimes(Events(false, catalogue, 600)));
    }

    [Fact]
    public void NoShippedEventStepNeedsOdyssey()
    {
        string[] onFoot =
        [
            "BackpackChange", "BookDropship", "BookTaxi", "BuyMicroResources", "BuySuit", "BuyWeapon", "CollectItems", "Disembark", "DropItems", "DropshipDeploy", "Embark",
            "FCMaterials", "ScanOrganic", "SellOrganicData", "SuitLoadout", "SwitchSuitLoadout", "TransferMicroResources", "UpgradeSuit", "UpgradeWeapon", "UseConsumable",
        ];

        Assert.Contains(Events(true, StepEventCatalogue.Default, 4000), slot => onFoot.Contains(slot.Event));

        var without = Events(false, StepEventCatalogue.Default, 4000);

        Assert.NotEmpty(without);
        Assert.DoesNotContain(without, slot => onFoot.Contains(slot.Event));
        Assert.DoesNotContain(without, slot => slot.Where.Any(pair => OdysseyNeeds.IsValue(slot.Event!, pair.Field, pair.Value!)));
    }

    [Fact]
    public async Task AnActivityAskedForThatNeedsOdysseyIsLeftOutAndTheDraftSaysSo()
    {
        var provider = Answering(AsksForSamples, PlannedChapterWorld.ShortLines(), PlannedChapterWorld.NoObjections);
        var ask = new AdventureAsk(AdventureReach.Session, Brief: "Four samples and seven bounties.");

        var outcome = await Generator(false, provider).GenerateAsync(ask, Now, TestContext.Current.CancellationToken);

        Assert.True(outcome.Succeeded, outcome.Refusal);
        Assert.DoesNotContain(Steps(outcome.Draft!), NeedsOdyssey);
        Assert.Contains(Steps(outcome.Draft!), step => step is { Kind: TriggerKind.Bounty, Count: 7 });
        Assert.StartsWith(LeftOut, outcome.Reply, StringComparison.Ordinal);
        Assert.Contains(LeftOut, outcome.Notes);
        Assert.Contains(LeftOut, provider.Requests[1].Prompt.History[0].Text);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(null)]
    public async Task WithOdysseyOrBeforeALoadGameTheActivityAskedForIsKept(bool? odyssey)
    {
        var provider = Answering(AsksForSamples, PlannedChapterWorld.ShortLines(), PlannedChapterWorld.NoObjections);
        var ask = new AdventureAsk(AdventureReach.Session, Brief: "Four samples and seven bounties.");

        var outcome = await Generator(odyssey, provider).GenerateAsync(ask, Now, TestContext.Current.CancellationToken);

        Assert.True(outcome.Succeeded, outcome.Refusal);
        Assert.Contains(Steps(outcome.Draft!), step => step is { Kind: TriggerKind.Organic, Count: 4 });
        Assert.DoesNotContain("Odyssey", outcome.Reply, StringComparison.Ordinal);
        Assert.Empty(outcome.Notes);
    }

    [Fact]
    public async Task ASecondDraftAgainstTheSamePlanStillSaysWhatWasLeftOut()
    {
        var provider = Answering(AsksForSamples, "I cannot write that.", PlannedChapterWorld.ShortLines(), PlannedChapterWorld.NoObjections);
        var ask = new AdventureAsk(AdventureReach.Session, Brief: "Four samples and seven bounties.");

        var outcome = await Generator(false, provider).DraftAsync(ask, Now, null, TestContext.Current.CancellationToken);

        Assert.True(outcome.Succeeded, outcome.Refusal);
        Assert.StartsWith(LeftOut, outcome.Reply, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ARevisedDraftLeavesOutAnActivityThatNeedsOdysseyAndSaysSo()
    {
        var provider = Answering(
            PlannedChapterWorld.ShortLines(), PlannedChapterWorld.NoObjections, AsksForSamples, PlannedChapterWorld.ShortLines(), PlannedChapterWorld.NoObjections);
        var generator = Generator(false, provider);
        var ask = new AdventureAsk(AdventureReach.Session);
        var draft = (await generator.GenerateAsync(ask, Now, TestContext.Current.CancellationToken)).Draft!;

        var revised = await generator.ReviseAsync(draft, ask, [], "Add some samples.", Now, TestContext.Current.CancellationToken);

        Assert.True(revised.Succeeded, revised.Refusal);
        Assert.DoesNotContain(Steps(revised.Draft!), NeedsOdyssey);
        Assert.StartsWith(LeftOut, revised.Reply, StringComparison.Ordinal);
    }

    /// <summary>A short story on its first objective, a bounty, with organic samples after it.</summary>
    private static AdventureAsk Changing(string? remark, AdventureStory? story = null) => new(AdventureReach.Session, Story: story)
    {
        Rewrite = new AdventureRewrite(
            StoryFixtures.GeneratedChapter("the-run", "The Run", null, new AdventureSpine { Premise = "A run.", Want = "Out.", Stake = "All.", Turn = "It turns.", Ending = "Home." },
                Beat("Blood", "setup", new AdventureTrigger { Kind = TriggerKind.Bounty, Count = 1 }),
                Beat("Samples", "complication", Organic),
                Beat("Salvage", "resolution", new AdventureTrigger { Kind = TriggerKind.Salvage, Count = 2 })),
            0,
            Remark: remark),
    };

    private static AdventureBeat Beat(string title, string function, AdventureTrigger trigger) => AdventureFixtures.Beat(title, function, trigger, title);

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(null, true)]
    public void AChangedObjectiveKeepsNoLaterActivityThatNeedsOdyssey(bool? odyssey, bool kept)
    {
        var inputs = AdventureGenerator.RewriteInputs(State(odyssey), Changing(null), null);

        Assert.Equal(kept, inputs.Slots.Any(slot => slot.Kind == TriggerKind.Organic));
        Assert.Contains(inputs.Slots, slot => slot.Kind == TriggerKind.Salvage);
        Assert.Equal(kept, inputs.Odyssey);
    }

    [Fact]
    public async Task AChangedObjectiveAskingOnlyForAnActivityThatNeedsOdysseyIsAnsweredWithWhy()
    {
        var provider = Answering("""{"home": false, "system": null, "activity": "organic", "count": 3, "reply": "Samples it is."}""");

        var outcome = await Generator(false, provider).GenerateAsync(Changing("I would rather take samples."), Now, TestContext.Current.CancellationToken);

        Assert.Null(outcome.Draft);
        Assert.Equal(LeftOut, outcome.Message);
    }

    [Fact]
    public void AStockStoryIsUnchangedWithoutOdyssey()
    {
        var ask = PlannedChapterWorld.Ask();

        Assert.True(OdysseyNeeds.Allowed(State(false), ask));
        Assert.True(ChapterInputs.Of(State(false), ask).Odyssey);
    }

    [Fact]
    public async Task AClosedDockMovesToNoOdysseySettlement()
    {
        var galaxy = new PlannedChapterWorld.Galaxy();

        galaxy.MoreStations.Add(new StationSummary
        {
            Name = "Fixture Farm", SystemName = "Farm", SystemAddress = 980, MarketId = 9800, Position = new StarPosition(115, 0, 0), Type = "Settlement", LargePads = 1,
        });

        async Task<string?> Nearest(bool odyssey) =>
            (await new AdventureResolver(galaxy, null) { ClosedMarketId = 200, Odyssey = odyssey }
                .OpenDockNearAsync("Fixture Prime", 50, null, (_, _) => false, TestContext.Current.CancellationToken))?.Station;

        Assert.Equal("Fixture Farm", await Nearest(true));
        Assert.Null(await Nearest(false));
    }
}
