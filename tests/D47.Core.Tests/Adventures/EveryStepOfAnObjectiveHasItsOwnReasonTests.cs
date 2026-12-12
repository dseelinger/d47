using System.Text.Json.Nodes;
using D47.Core.Adventures;
using D47.Core.Storage;
using D47.Core.Stories;
using D47.Core.Tests.Conversation;
using D47.Core.Tests.Stories;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using static D47.Core.Tests.Adventures.AdventureFixtures;

namespace D47.Core.Tests.Adventures;

/// <summary>Each step of a planned objective has a reason that is true of that step, and a hand-off reads the reason of the step it is on.</summary>
public sealed class EveryStepOfAnObjectiveHasItsOwnReasonTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 12, 0, 0, TimeSpan.Zero);

    private const string Heist = "Mission_OnFoot_Heist";

    private const string PlaceReason = "Garrow's note names the lighthouse as the first stop.";

    private const string ActivityReason = "The doubled quota in Garrow's note makes the first two jobs the Commander's own.";

    private static readonly AdventureStory Story = PlannedChapterWorld.Story with
    {
        Slots = [new DrawnActivity(TriggerKind.Mission, Heist, 2) { PlaceBefore = true }],
    };

    private static async Task<(ChapterPlan Plan, int Index)> HeistObjectiveAsync(AdventureAsk ask)
    {
        var plan = await PlannedChapterWorld.PlanAsync(ask);
        var index = plan.Objectives.ToList().FindIndex(objective => objective.Steps is [{ Kind: TriggerKind.Arrive or TriggerKind.Dock }, { Kind: TriggerKind.Mission }]);

        Assert.True(index >= 0, "The plan has no place followed by a heist.");

        return (plan, index);
    }

    private static string Written(int objectives, int heist, params string[] reasons) =>
        PlannedChapterWorld.Lines(objectives, (number, objective) =>
        {
            if (number == heist + 1)
            {
                objective["reasons"] = new JsonArray([.. reasons.Select(reason => (JsonNode)JsonValue.Create(reason)!)]);
            }
        });

    [Fact]
    public async Task EachStepOfAPlaceThenActivityObjectiveKeepsTheReasonWrittenForIt()
    {
        var ask = PlannedChapterWorld.Ask(Story);
        var (plan, heist) = await HeistObjectiveAsync(ask);
        var provider = new RoundScriptedLlmProvider(
            RoundScriptedLlmProvider.Saying(Written(plan.Objectives.Count, heist, PlaceReason, ActivityReason)),
            RoundScriptedLlmProvider.Saying(PlannedChapterWorld.NoObjections));

        var outcome = await PlannedChapterWorld.Generator(provider).GenerateAsync(ask, Now, TestContext.Current.CancellationToken);

        Assert.True(outcome.Succeeded, outcome.Refusal);
        var steps = outcome.Draft!.Beats[heist].Steps;
        Assert.Equal([PlaceReason, ActivityReason], steps.Select(step => step.Reason));
        Assert.Contains("then at any station that offers them, complete 2", provider.Requests[0].Prompt.History[0].Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AReasonOnlyForTheFirstStepOfATwoStepObjectiveIsSentBackNamingTheStep()
    {
        var ask = PlannedChapterWorld.Ask(Story);
        var (plan, heist) = await HeistObjectiveAsync(ask);
        var provider = new RoundScriptedLlmProvider(
            RoundScriptedLlmProvider.Saying(PlannedChapterWorld.Lines(plan.Objectives.Count, (number, objective) =>
            {
                if (number == heist + 1)
                {
                    objective.Remove("reasons");
                    objective["reason"] = PlaceReason;
                }
            })),
            RoundScriptedLlmProvider.Saying(Written(plan.Objectives.Count, heist, PlaceReason, ActivityReason)),
            RoundScriptedLlmProvider.Saying(PlannedChapterWorld.NoObjections));

        var outcome = await PlannedChapterWorld.Generator(provider).GenerateAsync(ask, Now, TestContext.Current.CancellationToken);

        Assert.True(outcome.Succeeded, outcome.Refusal);
        Assert.Equal("story_line_repairs", provider.Requests[1].ResponseSchema?.Name);
        Assert.Contains($"Objective {heist + 1}", provider.Requests[1].Prompt.History[0].Text, StringComparison.Ordinal);
        Assert.Contains("has no \"reason\" for step 2", provider.Requests[1].Prompt.History[0].Text, StringComparison.Ordinal);
        Assert.Equal(ActivityReason, outcome.Draft!.Beats[heist].Steps[1].Reason);
    }

    [Fact]
    public async Task ASingleReasonOnAOneStepObjectiveIsStillRead()
    {
        var ask = PlannedChapterWorld.Ask();
        var plan = await PlannedChapterWorld.PlanAsync(ask);
        var single = plan.Objectives.ToList().FindIndex(objective => objective.Steps.Count == 1);
        var provider = new RoundScriptedLlmProvider(
            RoundScriptedLlmProvider.Saying(PlannedChapterWorld.Lines(plan.Objectives.Count, (number, objective) =>
            {
                if (number == single + 1)
                {
                    objective.Remove("reasons");
                    objective["reason"] = PlaceReason;
                }
            })),
            RoundScriptedLlmProvider.Saying(PlannedChapterWorld.NoObjections));

        var outcome = await PlannedChapterWorld.Generator(provider).GenerateAsync(ask, Now, TestContext.Current.CancellationToken);

        Assert.True(outcome.Succeeded, outcome.Refusal);
        Assert.Equal(PlaceReason, outcome.Draft!.Beats[single].Reason);
    }

    [Fact]
    public void TheNowLineOnTheSecondStepCarriesTheSecondStepsReason()
    {
        var files = new MemoryFileSystem();
        var path = Path.Combine(MemoryInstall.FakeRoot, "step-reasons", "adventures.json");
        var book = new AdventureBook(new AdventureStore(path, files, NullLogger<AdventureStore>.Instance), NullLogger<AdventureBook>.Instance);
        var route = LanternRoute(Accepted);

        Assert.Null(book.Write("F1", route with
        {
            Beats =
            [
                route.Beats[0] with
                {
                    Steps =
                    [
                        new BeatStep { Trigger = new AdventureTrigger { Kind = TriggerKind.Arrive, SystemAddress = Lantern, System = "Ossen's Lantern" }, Reason = PlaceReason },
                        new BeatStep { Trigger = new AdventureTrigger { Kind = TriggerKind.Mission, MissionFamily = Heist, Count = 2 }, Reason = ActivityReason },
                    ],
                },
                .. route.Beats.Skip(1),
            ],
        }));
        book.CatchUp([]);

        Assert.Contains(PlaceReason, AdventureContext.NowLine(book.Standing("F1", route.Key)!), StringComparison.Ordinal);

        book.Observe(Jump(Lantern, Accepted.AddMinutes(1)), "F1");
        var now = AdventureContext.NowLine(book.Standing("F1", route.Key)!);

        Assert.Contains("step 2 of 2", now, StringComparison.Ordinal);
        Assert.Contains(ActivityReason, now, StringComparison.Ordinal);
        Assert.DoesNotContain(PlaceReason, now, StringComparison.Ordinal);
    }
}
