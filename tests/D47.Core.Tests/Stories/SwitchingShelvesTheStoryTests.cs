using D47.Core.Messages;
using D47.Core.Stories;
using Xunit;
using static D47.Core.Tests.Stories.StoryFixtures;

namespace D47.Core.Tests.Stories;

/// <summary>Switch and No story shelve the active story, and picking it again makes the same run active, at the objective it was on.</summary>
public sealed class SwitchingShelvesTheStoryTests
{
    [Fact]
    public async Task SwitchingShelvesTheActiveStoryAndBringsAShelvedOneBackWhereItWas()
    {
        using var fixtures = new StoryFixtures();

        Assert.Null(await fixtures.Director.PickAsync("F1", Id, Now, CancellationToken.None));
        var first = Assert.Single(fixtures.Stories.Current("F1")!.Chapters);

        Assert.Null(await fixtures.Director.SwitchAsync("F1", Other.Id, Now.AddDays(1), CancellationToken.None));

        var shelved = fixtures.Stories.Find("F1", Id)!;
        Assert.Equal(StoryState.Shelved, shelved.State);
        Assert.True(shelved.IsOff);
        Assert.Equal([first], shelved.Chapters);
        Assert.True(fixtures.Book.Store.Find("F1", first)!.IsActive);
        Assert.Equal(Other.Id, fixtures.Stories.Current("F1")!.Id);

        Assert.Null(await fixtures.Director.SwitchAsync("F1", Id, Now.AddDays(2), CancellationToken.None));

        var back = fixtures.Stories.Current("F1")!;
        Assert.Equal(Id, back.Id);
        Assert.Equal(StoryState.Running, back.State);
        Assert.False(back.IsOff);
        Assert.Equal(shelved.PickedAt, back.PickedAt);
        Assert.Equal(StoryState.Shelved, fixtures.Stories.Find("F1", Other.Id)!.State);
        Assert.Equal(2, fixtures.Stories.For("F1").Count);
        Assert.DoesNotContain(fixtures.Stories.For("F1"), story => story.State is StoryState.Abandoned or StoryState.Ended);
        Assert.Equal([first], back.Chapters);
    }

    [Fact]
    public async Task NoStoryShelvesTheStoryAndLeavesNoneActive()
    {
        using var fixtures = new StoryFixtures();

        Assert.Null(await fixtures.Director.PickAsync("F1", Id, Now, CancellationToken.None));
        Assert.NotNull(fixtures.Director.CurrentObjective("F1"));

        Assert.Null(fixtures.Director.ShelveCurrent("F1", Now.AddDays(1)));

        Assert.Null(fixtures.Stories.Current("F1"));
        Assert.Equal(StoryState.Shelved, fixtures.Stories.Find("F1", Id)!.State);
        Assert.Null(fixtures.Director.CurrentObjective("F1"));
        Assert.Null(fixtures.Director.Tick("F1", Now.AddDays(2)));
        Assert.Equal("No story is running.", fixtures.Director.ShelveCurrent("F1", Now.AddDays(2)));
    }

    [Fact]
    public async Task AShelvedStorysLinesAreOwned()
    {
        using var fixtures = new StoryFixtures();

        Assert.Null(await fixtures.Director.PickAsync("F1", Id, Now, CancellationToken.None));
        Assert.Null(fixtures.Director.ShelveCurrent("F1", Now.AddDays(1)));

        Assert.True(MessageOwnership.Owned(StoryLines.KeyPrefix + Id, fixtures.Book.Store, fixtures.Stories, () => fixtures.Director.Catalog));
        Assert.True(MessageOwnership.Owned(fixtures.Stories.Find("F1", Id)!.CurrentChapter!, fixtures.Book.Store, fixtures.Stories, () => fixtures.Director.Catalog));
    }

    [Fact]
    public async Task AnEraseRemovesAShelvedRun()
    {
        using var fixtures = new StoryFixtures();

        Assert.Null(await fixtures.Director.PickAsync("F1", Id, Now, CancellationToken.None));
        Assert.Null(fixtures.Director.ShelveCurrent("F1", Now.AddDays(1)));

        fixtures.Director.ForgetErased("F1", Now.AddDays(2));

        Assert.Empty(fixtures.Stories.For("F1"));
        Assert.Empty(fixtures.Book.Store.For("F1"));
    }
}
