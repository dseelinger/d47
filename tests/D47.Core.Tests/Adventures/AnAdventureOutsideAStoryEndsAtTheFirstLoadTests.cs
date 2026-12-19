using D47.Core.Adventures;
using D47.Core.Conversation;
using D47.Core.Logbook;
using D47.Core.Storage;
using D47.Core.Tests.Conversation;
using D47.Core.Tests.Stories;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using static D47.Core.Tests.Adventures.AdventureFixtures;

namespace D47.Core.Tests.Adventures;

/// <summary>An adventure that belongs to no story is removed as a draft and abandoned when begun; a story's chapters are left alone.</summary>
public sealed class AnAdventureOutsideAStoryEndsAtTheFirstLoadTests
{
    private const string Path = "adventures.json";

    private static readonly DateTimeOffset Now = Accepted.AddDays(1);

    private readonly MemoryFileSystem _files = new();
    private readonly AdventureStore _store;
    private readonly AdventureBook _book;

    public AnAdventureOutsideAStoryEndsAtTheFirstLoadTests()
    {
        _store = Opened();
        _book = new AdventureBook(_store, NullLogger<AdventureBook>.Instance);
    }

    private AdventureStore Opened()
    {
        var store = new AdventureStore(Path, _files, NullLogger<AdventureStore>.Instance);
        store.Poll();
        return store;
    }

    private void Keep(string commander, string key, DateTimeOffset? accepted, string? storyId = null) =>
        Assert.Null(_book.Write(commander, LanternRoute(accepted) with { Key = key, StoryId = storyId }));

    private void ReachAll(string commander)
    {
        _book.Observe(Jump(Lantern, Accepted.AddMinutes(1)), commander);
        _book.Observe(Scan(QuietField, 6, Accepted.AddMinutes(2)), commander);
        _book.Observe(Docked(Anchorage, Accepted.AddMinutes(3)), commander);
        _book.Observe(Touchdown(Veyl, 9, Accepted.AddMinutes(4)), commander);
        _book.Observe(Jump(Home, Accepted.AddMinutes(5)), commander);
        _book.Drain();
    }

    [Fact]
    public void DraftsAreRemovedAndBegunOnesAbandonedForEveryCommander()
    {
        Keep("F1", "draft", null);
        Keep("F1", "begun", Accepted);
        Keep("F2", "other-begun", Accepted);

        Assert.Equal(3, _book.EndShortStories(Now));

        var reopened = Opened();
        Assert.Null(reopened.Find("F1", "draft"));
        Assert.Equal(Now, reopened.Find("F1", "begun")!.AbandonedAt);
        Assert.Equal(Now, reopened.Find("F2", "other-begun")!.AbandonedAt);

        Assert.Equal(0, _book.EndShortStories(Now.AddDays(1)));
        Assert.Equal(Now, _store.Find("F1", "begun")!.AbandonedAt);
    }

    [Fact]
    public void AStorysChaptersAreLeftAlone()
    {
        Keep("F1", "waiting-chapter", null, "a-stock-story");
        Keep("F1", "chapter", Accepted, "a-stock-story");

        Assert.Equal(0, _book.EndShortStories(Now));
        Assert.Equal(["waiting-chapter", "chapter"], _store.For("F1").Select(adventure => adventure.Key));
        Assert.All(_store.For("F1"), adventure => Assert.Null(adventure.AbandonedAt));
    }

    [Fact]
    public void OneThatIsFinishedOrAlreadyAbandonedStaysAsItIs()
    {
        Keep("F1", "finished", Accepted);
        ReachAll("F1");
        Assert.Null(_book.Write("F1", LanternRoute(Accepted) with { Key = "abandoned", AbandonedAt = Accepted.AddMinutes(9) }));

        Assert.Equal(0, _book.EndShortStories(Now));
        Assert.Null(_store.Find("F1", "finished")!.AbandonedAt);
        Assert.Equal(Accepted.AddMinutes(9), _store.Find("F1", "abandoned")!.AbandonedAt);
    }

    [Fact]
    public void NoObjectiveFiresOrIsShownAfterwards()
    {
        Keep("F1", "begun", Accepted);
        _book.Observe(Jump(Lantern, Accepted.AddMinutes(1)), "F1");
        _book.Drain();

        _book.EndShortStories(Now);
        _book.Observe(Scan(QuietField, 6, Now.AddMinutes(1)), "F1");

        Assert.Empty(_book.Drain());
        Assert.Empty(_book.Active("F1"));
        Assert.Single(_book.Standing("F1", "begun")!.Fired);
    }

    [Fact]
    public void TheLogStillListsTheObjectivesReachedInIt()
    {
        Keep("F1", "begun", Accepted);
        _book.Observe(Jump(Lantern, Accepted.AddMinutes(1)), "F1");
        _book.Drain();

        _book.EndShortStories(Now);

        Assert.Equal("FSDJump", Assert.Single(LogStoryBeat.From(_book.Standings("F1"), _ => null)).Source.Event);
    }

    [Fact]
    public async Task AnAskWithoutAStoryIsRefusedWithNoModelCall()
    {
        var provider = new RoundScriptedLlmProvider([]);

        var outcome = await PlannedChapterWorld.Generator(provider, PlannedChapterWorld.Roomy())
            .GenerateAsync(new AdventureAsk(), Now, TestContext.Current.CancellationToken);

        Assert.Null(outcome.Draft);
        Assert.Equal("Only a chapter of a story can be written.", outcome.Refusal);
        Assert.Empty(provider.Requests);
    }
}
