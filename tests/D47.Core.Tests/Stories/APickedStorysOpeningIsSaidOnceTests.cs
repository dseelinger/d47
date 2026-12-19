using D47.Core.Journal;
using D47.Core.Persona;
using D47.Core.Stories;
using D47.Core.Tests.Conversation;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using static D47.Core.Tests.Stories.StoryFixtures;

namespace D47.Core.Tests.Stories;

/// <summary>The story waking on the tick: a picked story's opening is started once.</summary>
public sealed class APickedStorysOpeningIsSaidOnceTests
{
    private static readonly IReadOnlyList<StoryLine> Opening = [new("The comms crackle.", StorySpeaker.Narrator)];

    private static StoryFixtures Week() => new(
        new RoundScriptedLlmProvider(RoundScriptedLlmProvider.Saying(Lines())),
        Secret with { Opening = Opening },
        Card with { Length = StoryPacing.OneWeek.Key });

    private static StoryWaking Waking(StoryFixtures fixtures, FakeVoice voice) =>
        new(fixtures.Director, fixtures.Stories, fixtures.Book, CommanderF1(), voice);

    private static GameStateStore CommanderF1()
    {
        var store = new GameStateStore();

        Assert.True(JournalEvent.TryParse(
            """{ "timestamp":"2026-09-30T11:00:00Z", "event":"Commander", "FID":"F1", "Name":"Jameson" }""",
            NullLogger.Instance,
            out var commander));
        store.Apply(commander!);

        return store;
    }

    [Fact]
    public async Task ThePickedStorysOpeningIsStartedOnTheNextTickAndNotAgain()
    {
        using var fixtures = Week();
        var voice = new FakeVoice();
        var waking = Waking(fixtures, voice);

        Assert.Null(await fixtures.Director.PickAsync("F1", Id, Now, CancellationToken.None));

        waking.Tick([], Now);
        waking.Tick([], Now.AddSeconds(5));

        Assert.Equal(Opening, Assert.Single(voice.Started).Lines);
        Assert.Empty(voice.Woke);
    }

    /// <summary>Records what the waking starts and wakes.</summary>
    private sealed class FakeVoice : IStoryWakingVoice
    {
        public List<StoryOpeningDue> Started { get; } = [];

        public List<CoreWaking> Woke { get; } = [];

        public void NarrateStart(StoryOpeningDue opening, string? commander) => Started.Add(opening);

        public void CoresWoke(CoreWaking waking, D47.Core.Persona.Persona? storyCore) => Woke.Add(waking);

        public void ReadmitIfTheHoldChanged()
        {
        }

        public void SayAside(string line)
        {
        }
    }
}
