using D47.Core.Stories;
using Xunit;
using static D47.Core.Tests.Stories.StoryFixtures;

namespace D47.Core.Tests.Stories;

/// <summary>A card's <c>black</c> is none, part or most, (#1844).</summary>
public sealed class ACardSaysHowMuchOfTheStoryIsInTheBlackTests
{
    [Fact]
    public void ACardWithoutTheFieldReadsAsNone()
    {
        Assert.Null(Card.Black);
        Assert.Equal(StoryBlackAmount.None, Card.InTheBlack);
        Assert.Equal(StoryBlackAmount.None, (Card with { Black = "sideways" }).InTheBlack);
    }
}
