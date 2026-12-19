using D47.Core.Tests.Conversation;
using D47.Core.Stories;
using Xunit;
using static D47.Core.Tests.Stories.StoryFixtures;

namespace D47.Core.Tests.Stories;

/// <summary>The running story's introduced cast is listed (#2163).</summary>
public sealed class EveryIntroducedCastMemberIsListedTests
{
    [Fact]
    public async Task BothIntroducedMembersAreListedInIntroductionOrderAndAnUnmetOneIsNot()
    {
        using var fixtures = new StoryFixtures();

        Assert.Null(await fixtures.Director.PickAsync("F1", Id, Now, CancellationToken.None));
        fixtures.Director.Introduced("F1", Id, "pat");
        Assert.Equal(["pat"], fixtures.Director.IntroducedCast("F1").Select(member => member.Shown.Id));

        fixtures.Director.Introduced("F1", Id, "dock-hand");

        Assert.Equal(["pat", "dock-hand"], fixtures.Director.IntroducedCast("F1").Select(member => member.Shown.Id));
    }

    [Fact]
    public void NoCurrentStoryListsNobody()
    {
        using var fixtures = new StoryFixtures();

        Assert.Empty(fixtures.Director.IntroducedCast("F1"));
    }
}
