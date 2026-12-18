using D47.Core.Stories;
using Xunit;
using static D47.Core.Tests.Stories.StoryFixtures;

namespace D47.Core.Tests.Stories;

/// <summary>A card's <c>black</c> is none, part or most, and the catalogue filter keeps the stories with any (#1844).</summary>
public sealed class ACardSaysHowMuchOfTheStoryIsInTheBlackTests
{
    [Fact]
    public void ACardWithoutTheFieldReadsAsNone()
    {
        Assert.Null(Card.Black);
        Assert.Equal(StoryBlackAmount.None, Card.InTheBlack);
        Assert.Equal(StoryBlackAmount.None, (Card with { Black = "sideways" }).InTheBlack);
    }

    [Fact]
    public void TheFilterKeepsOnlyStoriesInTheBlack()
    {
        var cards = new[] { Card, Card with { Id = "p", Black = "part" }, Card with { Id = "m", Black = "most" }, Card with { Id = "n", Black = "none" } };
        var filter = new StoryFilter(InTheBlack: true);

        Assert.Equal(["p", "m"], cards.Where(filter.Matches).Select(card => card.Id));
        Assert.False(filter.IsDefault);
        Assert.NotEqual(new StoryFilter(), filter);
    }
}
