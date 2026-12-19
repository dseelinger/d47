using D47.Core.Adventures;
using Xunit;
using static D47.Core.Tests.Adventures.AdventureFixtures;

namespace D47.Core.Tests.Adventures;

public class OnlyAStoryChapterNotUnderWayCanBeBegunTests
{
    private static Adventure Chapter(bool story, bool begun, bool abandoned = false) => LanternRoute(begun ? Accepted : null) with
    {
        Source = AdventureSource.Commander,
        StoryId = story ? "journeyman" : null,
        AbandonedAt = abandoned ? Accepted.AddMinutes(1) : null,
    };

    private static AdventureStanding Standing(Adventure adventure, int fired = 0) =>
        new() { Adventure = adventure, Fired = [.. Enumerable.Repeat(Accepted, fired)] };

    [Fact]
    public void AChapterNotBegunOffersBegin() =>
        Assert.Equal("Begin", Standing(Chapter(story: true, begun: false)).BeginLabel());

    [Fact]
    public void AnAbandonedChapterOffersBeginAgain() =>
        Assert.Equal("Begin again", Standing(Chapter(story: true, begun: true, abandoned: true)).BeginLabel());

    [Fact]
    public void AChapterUnderWayOrFinishedOffersNothing()
    {
        var adventure = Chapter(story: true, begun: true);

        Assert.Null(Standing(adventure).BeginLabel());
        Assert.Null(Standing(adventure, fired: adventure.Beats.Count).BeginLabel());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void AnAdventureOutsideAStoryOffersNothing(bool begun, bool abandoned) =>
        Assert.Null(Standing(Chapter(story: false, begun: begun, abandoned: abandoned)).BeginLabel());
}
