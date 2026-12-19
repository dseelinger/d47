using Xunit;
using static D47.Core.Tests.Stories.OdysseySupport;
using static D47.Core.Tests.Stories.StoryFixtures;

namespace D47.Core.Tests.Stories;

/// <summary>A cast member can be answered while their story runs, and not while it is paused, switched off or without Odyssey.</summary>
[Trait("Category", "Integration")]
public sealed class ACastMemberIsAnswerableOnlyWhileTheStoryRunsTests
{
    /// <summary>A picked story whose dock hand has been introduced.</summary>
    private static StoryFixtures Met()
    {
        var fixtures = PauseSupport.Picked(out _);
        fixtures.Director.Introduced("F1", Id, DockHand);

        return fixtures;
    }

    [Fact]
    public void ARunningStorysMemberIsAnswerableAsTheCommanderMeetsThem()
    {
        using var fixtures = Met();

        var member = fixtures.Director.Answering("F1", DockHand);

        Assert.NotNull(member);
        Assert.Equal("Ren", member.Name);
        Assert.Equal("A tired dock hand, short words.", member.Who);
        Assert.Null(fixtures.Director.Answering("F1", "nobody"));
    }

    [Fact]
    public void ASwitchedOffStorysMemberIsNot()
    {
        using var fixtures = Met();

        fixtures.Director.SetOn("F1", false, Now);

        Assert.Null(fixtures.Director.Answering("F1", DockHand));
    }

    [Fact]
    public void APausedStorysMemberIsNot()
    {
        using var fixtures = Met();

        fixtures.Stories.Update("F1", Id, story => story.Paused());

        Assert.Null(fixtures.Director.Answering("F1", DockHand));
    }

    [Fact]
    public void AMemberIsNotAnswerableWithoutOdyssey()
    {
        using var fixtures = Met();

        fixtures.Director.Observe(LoadGame(Now.AddHours(1), odyssey: false), "F1");

        Assert.Null(fixtures.Director.Answering("F1", DockHand));
    }
}
