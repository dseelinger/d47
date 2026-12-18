using D47.Core.Journal;
using D47.Core.Stories;
using Xunit;
using static D47.Core.Tests.Stories.StoryFixtures;

namespace D47.Core.Tests.Stories;

/// <summary>A span in the black may name one destination from <see cref="StoryDestinations"/> (#1849).</summary>
public sealed class AStoryBlackSpanCanNameADestinationTests
{
    private static StorySecret Spanning(params StoryBlackSpan[] spans) => Secret with { Black = spans };

    [Fact]
    public void ADestinationIsFoundByNameWhateverTheCase()
    {
        Assert.Equal(StarPosition.Origin, StoryDestinations.PositionOf("sol"));
        Assert.Equal(new StarPosition(25.21875, -20.90625, 25899.96875), StoryDestinations.PositionOf("SAGITTARIUS A*"));
        Assert.Equal(new StarPosition(-1111.5625, -134.21875, 65269.75), StoryDestinations.PositionOf("Beagle Point"));
        Assert.NotNull(StoryDestinations.PositionOf("Colonia"));
        Assert.Null(StoryDestinations.PositionOf("Mars"));
    }

    [Fact]
    public void ASpanWithNoTowardIsUnchanged()
    {
        Assert.Null(TowardOf(Spanning(new StoryBlackSpan("breakIntoTwo", "midpoint")), ["bStory"]));
    }

    [Fact]
    public void TheDestinationOfTheSpanCoveringTheLatestBeatWins()
    {
        var secret = Spanning(
            new StoryBlackSpan("breakIntoTwo", "bStory", "Sol"),
            new StoryBlackSpan("bStory", "midpoint", "Colonia"));

        Assert.Equal("Sol", TowardOf(secret, ["breakIntoTwo"]));
        Assert.Equal("Colonia", TowardOf(secret, ["breakIntoTwo", "bStory"]));
        Assert.Equal("Colonia", TowardOf(secret, ["bStory", "breakIntoTwo"]));
        Assert.Null(TowardOf(secret, ["midpoint"]));
    }

    [Fact]
    public void TheLatestCoveredBeatDecidesEvenWhenALaterBeatIsOutsideEverySpan() =>
        Assert.Equal("Sol", TowardOf(Spanning(new StoryBlackSpan("breakIntoTwo", "bStory", "Sol")), ["breakIntoTwo", "bStory"]));

    private static string? TowardOf(StorySecret secret, IReadOnlyList<string> beats) =>
        StoryBlack.Leg(secret, beats, new Dictionary<int, int>(), null)?.To.System;
}
