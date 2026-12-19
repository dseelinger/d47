using D47.Core.Journal;
using D47.Core.Stories;
using Xunit;
using static D47.Core.Tests.Stories.OdysseySupport;
using static D47.Core.Tests.Stories.StoryFixtures;

namespace D47.Core.Tests.Stories;

/// <summary>After a LoadGame without Odyssey no story is picked and no chapter starts until one with it.</summary>
public sealed class StoriesWaitForOdysseyTests
{
    [Fact]
    public void TheSessionSummaryReadsTheFlagFromLoadGame()
    {
        Assert.Null(SessionSummary.Empty.Odyssey);
        Assert.False(SessionSummary.Empty.Apply(LoadGame(Now, odyssey: false)).Odyssey);
        Assert.True(SessionSummary.Empty.Apply(LoadGame(Now, odyssey: true)).Odyssey);
        Assert.Null(SessionSummary.Empty.Apply(LoadGame(Now, odyssey: null)).Odyssey);
    }

    [Trait("Category", "Integration")]
    [Fact]
    public async Task PickIsRefusedWithTheReasonWithoutOdyssey()
    {
        using var fixtures = new StoryFixtures();

        fixtures.Director.Observe(LoadGame(Now.AddHours(-1), odyssey: false), "F1");

        Assert.True(fixtures.Director.WithoutOdyssey("F1"));
        Assert.Equal(StoryDirector.NeedsOdyssey, await fixtures.Director.PickAsync("F1", Id, Now, CancellationToken.None));
        Assert.Null(fixtures.Stories.Current("F1"));
    }

    [Trait("Category", "Integration")]
    [Fact]
    public async Task PickWorksBeforeAnyLoadGameIsSeen()
    {
        using var fixtures = new StoryFixtures();

        Assert.False(fixtures.Director.WithoutOdyssey("F1"));
        Assert.Null(await fixtures.Director.PickAsync("F1", Id, Now, CancellationToken.None));
    }

    [Trait("Category", "Integration")]
    [Fact]
    public async Task ARunningStoryStartsNoChapterUntilOdysseyIsBack()
    {
        using var fixtures = new StoryFixtures();

        Assert.Null(await fixtures.Director.PickAsync("F1", Id, Now, CancellationToken.None));

        var chapter = fixtures.Stories.Current("F1")!.CurrentChapter!;

        fixtures.Director.Observe(LoadGame(Now.AddHours(1), odyssey: false), "F1");
        fixtures.Finish("F1", chapter, Now.AddHours(1));

        Assert.Null(fixtures.Director.Tick("F1", Now.AddHours(2)));
        Assert.Equal(StoryDirector.NeedsOdyssey, await fixtures.Director.WriteNextAsync("F1", CancellationToken.None));
        Assert.False(fixtures.Director.WriteFailed("F1"));

        fixtures.Director.Observe(LoadGame(Now.AddDays(1), odyssey: true), "F1");

        var write = fixtures.Director.Tick("F1", Now.AddDays(1));

        Assert.NotNull(write);
        Assert.Null(await write);
        Assert.Equal(2, fixtures.Stories.Current("F1")!.Chapters.Count);
    }

    [Trait("Category", "Integration")]
    [Fact]
    public async Task AStorySwitchedOffStaysOffWhenOdysseyReturns()
    {
        using var fixtures = new StoryFixtures();

        Assert.Null(await fixtures.Director.PickAsync("F1", Id, Now, CancellationToken.None));
        Assert.Null(fixtures.Director.SetOn("F1", on: false, Now.AddHours(1)));

        fixtures.Director.Observe(LoadGame(Now.AddHours(2), odyssey: false), "F1");
        fixtures.Director.Observe(LoadGame(Now.AddDays(1), odyssey: true), "F1");

        Assert.False(fixtures.Director.WithoutOdyssey("F1"));
        Assert.True(fixtures.Stories.Current("F1")!.IsOff);
    }
}
