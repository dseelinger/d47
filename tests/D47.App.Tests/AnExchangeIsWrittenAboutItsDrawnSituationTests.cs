using D47.App.Voice;
using D47.Core;
using D47.Core.Audio;
using D47.Core.Callouts;
using D47.Core.Configuration;
using D47.Core.Conversation;
using D47.Core.Journal;
using D47.Core.Persona;
using D47.Core.Storage;
using D47.Core.Stories;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.App.Tests;

[Trait("Category", "Integration")]
public sealed class AnExchangeIsWrittenAboutItsDrawnSituationTests
{
    private static IReadOnlyList<LlmStreamEvent> Reply(string script) =>
        [new LlmStreamEvent.TextDelta(script), new LlmStreamEvent.Completed(LlmUsage.None, LlmStopReason.Completed)];

    [Fact]
    public async Task EachExchangeAsksForItsOwnSituationAndRefusesTheNamesOfTheLast()
    {
        var paths = new AppPaths(TestSurface.MemoryFolder("d47-chatter-situation"));
        var surface = AdventureFixture.Surface(paths);
        var stories = StoryStore.Open(Path.Combine(paths.Data, "story.json"), TestSurface.FilesFor(paths), NullLogger<StoryStore>.Instance);
        var director = new StoryDirector(
            stories, surface.Book, () => new StoryCatalog([], () => []), surface.Generator.GenerateAsync, () => null, _ => { }, NullLogger.Instance);
        var (settings, _, _, registry, _) = TestSurface.CreateFull();
        var spend = new SpendTracker();
        var model = new RecordingModel(
            Reply("Marsh: Morning, Voss.\nVoss: Morning. Busy lane."),
            Reply("Okafor: Late again.\nBrandt: You or me?"));
        var turns = new TurnLoop(
            registry,
            new KeywordRouter(registry),
            new LlmAvailabilityState(providerConfigured: true),
            spend,
            PriceTable.Default,
            NullLogger<TurnLoop>.Instance,
            model);
        var views = new ViewStateStore(new AppPaths("memory"), new MemoryFileSystem(), NullLogger<ViewStateStore>.Instance);

        var writer = new LineWriter(
            settings,
            new PersonaHost(),
            new GameStateStore(),
            turns,
            spend,
            NullLogger.Instance,
            director,
            surface.Book,
            () => null,
            new NearbyFight(),
            new SceneTracker(),
            () => GameStatus.Unknown,
            _ => false,
            _ => null,
            _ => new VoiceCast(),
            () => false,
            _ => null,
            new StoryReactionCallout(new NearbyFight()),
            new ChatterMemory(views, new Random(1)));

        await writer.WriteAsync(new Announcement(NpcChatter.KeyPrefix + "passersby", string.Empty) { Variant = 0 });
        await writer.WriteAsync(new Announcement(NpcChatter.KeyPrefix + "passersby", string.Empty) { Variant = 1 });

        var used = views.Load().Chatter;
        var situations = used.Situations.Select(key => ChatterSituations.All.Single(situation => situation.Key == key).Text).ToList();

        Assert.Equal(["Marsh", "Voss", "Okafor", "Brandt"], used.Names);
        Assert.Equal(2, situations.Count);
        Assert.Contains($"about {situations[0]}.", model.Asked[0], StringComparison.Ordinal);
        Assert.DoesNotContain("used lately", model.Asked[0], StringComparison.Ordinal);
        Assert.Contains($"about {situations[1]}.", model.Asked[1], StringComparison.Ordinal);
        Assert.Contains("give none of them to a new speaker: Marsh, Voss.", model.Asked[1], StringComparison.Ordinal);
    }
}
