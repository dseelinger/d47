using D47.Core.Adventures;
using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Conversation;
using D47.Core.Stories;
using D47.Core.Tests.Conversation;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using static D47.Core.Tests.Adventures.AdventureFixtures;
using static D47.Core.Tests.Stories.StoryFixtures;

namespace D47.Core.Tests.Stories;

/// <summary>"How do I do this objective" says how to complete the objective a story is waiting on, without a model.</summary>
public sealed class TheCommanderCanAskHowToDoTheObjectiveTests
{
    private static readonly AdventureTrigger Collect = new() { Kind = TriggerKind.Mission, MissionFamily = "Mission_Collect", Count = 4 };

    private static readonly AdventureTrigger Bounties = new() { Kind = TriggerKind.Bounty, Count = 5 };

    private static readonly AdventureTrigger Resist =
        new() { Kind = TriggerKind.Event, Event = "Interdiction", Task = "resist an interdiction", Count = 2 };

    private static Adventure ShortStory(string key, string name, AdventureTrigger trigger) =>
        LanternRoute() with { Key = key, Name = name, StoryId = null, Beats = [Beat("The Work", null, trigger, "Done.")] };

    private static void Start(StoryFixtures fixtures, string key, string name, AdventureTrigger trigger)
    {
        Assert.Null(fixtures.Book.Write("F1", ShortStory(key, name, trigger)));
        Assert.Null(fixtures.Book.Begin("F1", key, Accepted));
    }

    public static TheoryData<AdventureTrigger> Described() =>
    [
        Collect,
        new AdventureTrigger { Kind = TriggerKind.Rescue, Count = 2 },
        new AdventureTrigger { Kind = TriggerKind.Bond, Count = 3 },
        .. CarrierStock.Steps(CarrierStock.Goods[0], 12, null),
    ];

    [Theory]
    [MemberData(nameof(Described))]
    public void TheHandOffAndTheNowLineGiveTheSameDescription(AdventureTrigger trigger)
    {
        using var fixtures = StoryFixtures.ScriptedWith();
        Start(fixtures, "the-work", "The Work", trigger);

        var how = ObjectiveHowTo.For(trigger);

        Assert.NotNull(how);
        Assert.EndsWith(" " + how, trigger.HandOff(), StringComparison.Ordinal);
        Assert.Contains($" {how}", AdventureContext.NowLine(fixtures.Book.Standing("F1", "the-work")!), StringComparison.Ordinal);
        Assert.Equal((how, (string?)null), fixtures.Director.ObjectiveSteps("F1"));
    }

    [Fact]
    public void AMissionFamilyIsDescribedWithTheStatesThatOfferIt()
    {
        var family = D47.Core.Knowledge.MissionCatalogue.All
            .Select(name => name.Family)
            .First(family => MissionHowTo.For(family) is not null && MissionHowTo.StatesLine(family) is not null);

        Assert.Equal(
            $"{MissionHowTo.For(family)} {MissionHowTo.StatesLine(family)}",
            ObjectiveHowTo.For(new AdventureTrigger { Kind = TriggerKind.Mission, MissionFamily = family, Count = 1 }));
    }

    [Fact]
    public void AnObjectiveWithNoDescriptionSaysItsProgressAndThatThereAreNoSteps()
    {
        using var fixtures = StoryFixtures.ScriptedWith();
        Start(fixtures, "the-work", "The Work", Resist);

        Assert.Null(ObjectiveHowTo.For(Resist));
        Assert.Equal(
            ($"Next: {Resist.Describe()}. {Resist.Progress(0)}. I have no steps written for that one.", (string?)null),
            fixtures.Director.ObjectiveSteps("F1"));
    }

    public static TheoryData<AdventureTrigger> DescribedOnlyWhenAsked() =>
        [Bounties, new AdventureTrigger { Kind = TriggerKind.Mission, Count = 2 }];

    [Theory]
    [MemberData(nameof(DescribedOnlyWhenAsked))]
    public void AnObjectiveWhoseHandOffHasNoDescriptionStillSaysIt(AdventureTrigger trigger)
    {
        using var fixtures = StoryFixtures.ScriptedWith();
        Start(fixtures, "the-work", "The Work", trigger);

        var how = ObjectiveHowTo.For(trigger)!;

        Assert.DoesNotContain(how, trigger.HandOff(), StringComparison.Ordinal);
        Assert.Equal((how, (string?)null), fixtures.Director.ObjectiveSteps("F1"));
    }

    [Fact]
    public void WithNoStoryUnderWayItSaysSo()
    {
        using var fixtures = StoryFixtures.ScriptedWith();

        Assert.Equal((null, "No story is under way."), fixtures.Director.ObjectiveSteps("F1"));
    }

    [Fact]
    public void TwoShortStoriesAreRefusedByName()
    {
        using var fixtures = StoryFixtures.ScriptedWith();
        Start(fixtures, "the-work", "The Work", Collect);
        Start(fixtures, "the-hunt", "The Hunt", Bounties);

        var (said, refusal) = fixtures.Director.ObjectiveSteps("F1");

        Assert.Null(said);
        Assert.Contains("The Work", refusal);
        Assert.Contains("The Hunt", refusal);
    }

    [Fact]
    public async Task APausedStockStoryIsToldToResume()
    {
        using var fixtures = StoryFixtures.ScriptedWith(Lines());
        Assert.Null(await fixtures.Director.PickAsync("F1", Id, Now, TestContext.Current.CancellationToken));
        Assert.Null(fixtures.Director.SetOn("F1", false, Now.AddMinutes(3)));

        var (said, refusal) = fixtures.Director.ObjectiveSteps("F1");

        Assert.Null(said);
        Assert.Contains("Resume it first", refusal);
    }

    [Theory]
    [InlineData("how do I do this objective")]
    [InlineData("How do I do this objective?")]
    [InlineData("how do I complete this objective")]
    [InlineData("explain this objective")]
    public async Task EachPhraseIsAnsweredWithNoModelCall(string said)
    {
        var steps = new AdventureCapability.ObjectiveSteps { Resolve = () => ("Fly there.", null) };
        var registry = CapabilityRegistry.Build([AdventureCapability.Create(objectiveSteps: steps)]);
        var loop = new TurnLoop(
            registry,
            new KeywordRouter(registry),
            new LlmAvailabilityState(providerConfigured: true),
            new SpendTracker(),
            PriceTable.Default,
            NullLogger<TurnLoop>.Instance,
            FakeLlmProvider.Answering("The model answered."));

        List<TurnEvent> events = [];

        await foreach (var turnEvent in loop.RunAsync(said, cancellationToken: TestContext.Current.CancellationToken))
        {
            events.Add(turnEvent);
        }

        Assert.Equal("Fly there.", string.Concat(events.OfType<TurnEvent.TextDelta>().Select(delta => delta.Text)));
    }

    [Theory]
    [InlineData("how do I do this objective")]
    [InlineData("how do I complete this objective")]
    [InlineData("explain this objective")]
    public void EachPhraseReachesTheToolAmongEveryCapability(string said) =>
        Assert.Equal(AdventureCapability.ExplainObjectiveTool, TestSurface.For(new MemoryInstall()).Router.MatchToolCommand(said)?.ToolName);

    [Fact]
    public async Task TheModelIsRefusedIt()
    {
        var registry = CapabilityRegistry.Build([AdventureCapability.Create()]);

        var result = await registry.InvokeAsync(
            AdventureCapability.ExplainObjectiveTool, ToolArguments.Empty, caller: ToolCaller.Model, cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(result.IsError);
    }
}
