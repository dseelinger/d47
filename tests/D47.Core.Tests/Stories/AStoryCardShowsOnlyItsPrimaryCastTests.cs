using D47.Core.Stories;
using Xunit;
using static D47.Core.Tests.Stories.StoryFixtures;

namespace D47.Core.Tests.Stories;

/// <summary>A card lists the pictures of its primary cast members.</summary>
public sealed class AStoryCardShowsOnlyItsPrimaryCastTests
{
    private static readonly string[] Primary = [$"{Id}.dock-hand", $"{Id}.pilot"];

    [Fact]
    public void TheCardNamesThePicturesOfItsPrimaryMembersInCastOrder()
    {
        var card = Card with { Blurb = "Ren and Ila hear a song.", CastPictures = Primary };

        Assert.Equal(Primary, card.PicturesFor(null));
    }

    [Fact]
    public void ACardWithNoPrimaryMemberHasNoPictures()
    {
        Assert.Empty(Card.CastPictures);
        Assert.Empty(Card.PicturesFor(CommanderGender.Woman));
    }
}
