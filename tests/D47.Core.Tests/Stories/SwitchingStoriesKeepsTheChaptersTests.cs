using D47.Core.Stories;
using Xunit;
using static D47.Core.Tests.Stories.StoryFixtures;

namespace D47.Core.Tests.Stories;

/// <summary>Switch shelves a story and Abandon ends it; both keep its chapters.</summary>
[Trait("Category", "Integration")]
public sealed class SwitchingStoriesKeepsTheChaptersTests
{
    [Fact]
    public async Task SwitchingShelvesTheOldStoryAndKeepsItsChapterOnFile()
    {
        using var fixtures = new StoryFixtures();

        Assert.Null(await fixtures.Director.PickAsync("F1", Id, Now, CancellationToken.None));
        var first = Assert.Single(fixtures.Stories.Current("F1")!.Chapters);

        Assert.Null(await fixtures.Director.SwitchAsync("F1", Other.Id, Now.AddDays(1), CancellationToken.None));

        var old = fixtures.Stories.Find("F1", Id)!;
        Assert.Equal(StoryState.Shelved, old.State);
        Assert.Equal([first], old.Chapters);
        Assert.NotNull(fixtures.Book.Store.Find("F1", first));
        Assert.Empty(fixtures.Director.Archive.For("F1"));

        Assert.Equal(Other.Id, fixtures.Stories.Current("F1")!.Id);
    }

    [Fact]
    public async Task AbandoningEndsTheStoryAndArchivesItsChapter()
    {
        using var fixtures = new StoryFixtures();

        Assert.Null(await fixtures.Director.PickAsync("F1", Id, Now, CancellationToken.None));
        Assert.Null(fixtures.Director.Abandon("F1", Now.AddDays(1)));

        Assert.Null(fixtures.Stories.Current("F1"));
        Assert.Equal(StoryState.Ended, fixtures.Stories.Find("F1", Id)!.State);
        Assert.Empty(fixtures.Book.Store.For("F1"));
        Assert.Single(fixtures.Director.Archive.For("F1"));
    }

    [Fact]
    public async Task PickingWhileAStoryRunsIsRefused()
    {
        using var fixtures = new StoryFixtures();

        Assert.Null(await fixtures.Director.PickAsync("F1", Id, Now, CancellationToken.None));

        var refusal = await fixtures.Director.PickAsync("F1", Other.Id, Now, CancellationToken.None);

        Assert.Equal("The Test Story is your story. Switch to change it.", refusal);
        Assert.Equal(Id, fixtures.Stories.Current("F1")!.Id);
    }
}
