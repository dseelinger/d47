using D47.Core.Adventures;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Tests.Conversation;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using static D47.Core.Tests.Stories.StoryFixtures;

namespace D47.Core.Tests.Stories;

/// <summary>The lines writer is told that a sight objective's reason ties the trip to the chapter, and a chapter with no sight is not told it.</summary>
public sealed class ASightseeingObjectiveIsGivenAStoryReasonTests
{
    private const string NotAReason = "Seeing the sight is not by itself a reason";

    private const string TiedToTheChapter = "ties the trip to the chapter's premise, want or stake, a cast member, or what an earlier objective found";

    private const string TheTurnUnrevealed = "without saying what the turn reveals";

    private static readonly NotablePlace Beta = new("The Beta Spire", "Landmark", "Fixture Beta", 3, new StarPosition(120, 0, 0));

    private static AdventureGenerator Generator(RoundScriptedLlmProvider provider)
    {
        var state = PlannedChapterWorld.State();
        var galaxy = new PlannedChapterWorld.Galaxy();

        return new AdventureGenerator(
            () => provider, () => null, () => "You are the ship.", () => "core", () => null, () => state, () => galaxy, () => new Places(),
            null, null, NullLogger.Instance);
    }

    private static AdventureAsk Ask(params NotablePlace[]? sights) =>
        new(AdventureReach.Session, AdventureLength.Short, Story: PlannedChapterWorld.Story with { Sights = sights });

    [Fact]
    public async Task AChapterWithASightTellsTheWriterSeeingItIsNotAReason()
    {
        var provider = new RoundScriptedLlmProvider(RoundScriptedLlmProvider.Saying(Lines()), RoundScriptedLlmProvider.Saying(NothingObjected));

        var outcome = await Generator(provider).GenerateAsync(Ask(Beta), Now, CancellationToken.None);

        Assert.True(outcome.Succeeded, outcome.Refusal);
        var instruction = provider.Requests[0].Prompt.History[0].Text;
        Assert.Contains("one of the chapter's sights: The Beta Spire.", instruction);
        Assert.Contains(NotAReason, instruction);
        Assert.Contains(TiedToTheChapter, instruction);
        Assert.Contains(TheTurnUnrevealed, instruction);
        Assert.Contains("The reason never says what the line will say", instruction);
    }

    [Fact]
    public async Task AChapterWithoutASightIsNotToldIt()
    {
        var provider = new RoundScriptedLlmProvider(RoundScriptedLlmProvider.Saying(Lines()), RoundScriptedLlmProvider.Saying(NothingObjected));

        var outcome = await Generator(provider).GenerateAsync(Ask(), Now, CancellationToken.None);

        Assert.True(outcome.Succeeded, outcome.Refusal);
        var instruction = provider.Requests[0].Prompt.History[0].Text;
        Assert.DoesNotContain(NotAReason, instruction);
        Assert.DoesNotContain(TheTurnUnrevealed, instruction);
    }

    private sealed class Places : INotablePlacesService
    {
        public Task<IReadOnlyList<NotablePlace>> NearAsync(StarPosition from, double radiusLightYears, int limit, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<NotablePlace>>([]);
    }
}
