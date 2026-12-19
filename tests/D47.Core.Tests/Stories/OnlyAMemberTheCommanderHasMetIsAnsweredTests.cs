using D47.Core.Stories;
using D47.Core.Tests.Conversation;
using Xunit;
using static D47.Core.Tests.Stories.StoryFixtures;

namespace D47.Core.Tests.Stories;

/// <summary>A cast member is not answered until the Commander has met them.</summary>
public sealed class OnlyAMemberTheCommanderHasMetIsAnsweredTests
{
    [Fact]
    public void AMemberNotYetMetIsNotAnswered()
    {
        using var fixtures = PauseSupport.Picked(out _);

        Assert.Null(fixtures.Director.Answering("F1", DockHand));
    }

    [Fact]
    public void OnceMetTheMemberIsAnswered()
    {
        using var fixtures = PauseSupport.Picked(out _);

        fixtures.Director.Introduced("F1", Id, DockHand);

        var answering = fixtures.Director.Answering("F1", DockHand);

        Assert.NotNull(answering);
        Assert.Equal("the dock hand who signs the Commander's berth", answering.Role);
    }
}
