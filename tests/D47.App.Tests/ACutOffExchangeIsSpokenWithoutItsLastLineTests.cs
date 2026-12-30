using D47.App.Voice;
using D47.Core;
using D47.Core.Audio;
using D47.Core.Callouts;
using D47.Core.Conversation;
using D47.Core.Journal;
using D47.Core.Persona;
using D47.Core.Stories;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.App.Tests;

/// <summary>Invented chatter that stopped at the token ceiling is spoken up to its last complete line.</summary>
[Trait("Category", "Integration")]
public sealed class ACutOffExchangeIsSpokenWithoutItsLastLineTests
{
    private static async Task<IEnumerable<string>> Spoken(string script, LlmStopReason stop)
    {
        var paths = new AppPaths(TestSurface.MemoryFolder("d47-cut-off-chatter"));
        var surface = AdventureFixture.Surface(paths);
        var stories = StoryStore.Open(Path.Combine(paths.Data, "story.json"), TestSurface.FilesFor(paths), NullLogger<StoryStore>.Instance);
        var director = new StoryDirector(
            stories, surface.Book, () => new StoryCatalog([], () => []), surface.Generator.GenerateAsync, () => null, _ => { }, NullLogger.Instance);
        var (settings, _, _, registry, _) = TestSurface.CreateFull();
        var spend = new SpendTracker();
        var turns = new TurnLoop(
            registry,
            new KeywordRouter(registry),
            new LlmAvailabilityState(providerConfigured: true),
            spend,
            PriceTable.Default,
            NullLogger<TurnLoop>.Instance,
            new RecordingModel([new LlmStreamEvent.TextDelta(script), new LlmStreamEvent.Completed(LlmUsage.None, stop)]));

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
            new ChatterMemory());

        return (await writer.WriteAsync(new Announcement(NpcChatter.KeyPrefix + "passersby", string.Empty))).Select(line => line.Text);
    }

    [Fact]
    public async Task TheUnfinishedLineIsDropped() =>
        Assert.Equal(
            ["Morning, Voss.", "Morning. Busy lane."],
            await Spoken("Marsh: Morning, Voss.\nVoss: Morning. Busy lane.\nMarsh: Thanks. Could the hangar f", LlmStopReason.MaxTokens));

    [Fact]
    public async Task AFinishedExchangeIsSpokenWhole() =>
        Assert.Equal(
            ["Morning, Voss.", "Morning. Busy lane"],
            await Spoken("Marsh: Morning, Voss.\nVoss: Morning. Busy lane", LlmStopReason.Completed));
}
