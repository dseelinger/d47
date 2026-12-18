using D47.Core.Tests.Conversation;
using D47.Core.Stories;
using Xunit;
using static D47.Core.Tests.Stories.StoryFixtures;

namespace D47.Core.Tests.Stories;

/// <summary>A cast member marked <c>recorded</c> is heard only in recordings or messages: never answered, never a reactor (#1727).</summary>
public sealed class ARecordedCastMemberNeverSpeaksLiveTests
{
    private const string DockHand = "dock-hand";

    private static StorySecret With(bool recorded) => Secret with
    {
        Cast = [Secret.Cast[0] with { Primary = true, Recorded = recorded, Role = "the dock hand who signs the Commander's berth" }],
    };

    private static StoryFixtures Picked(bool recorded)
    {
        var fixtures = new StoryFixtures(
            new RoundScriptedLlmProvider(RoundScriptedLlmProvider.Saying(Lines())),
            With(recorded));

        Assert.Null(fixtures.Director.PickAsync("F1", Id, Now, CancellationToken.None).GetAwaiter().GetResult());
        fixtures.Director.Introduced("F1", Id, DockHand);
        return fixtures;
    }

    [Fact]
    public void ARecordedMemberIsNotAnswered()
    {
        using var fixtures = Picked(recorded: true);

        Assert.Null(fixtures.Director.Answering("F1", DockHand));
    }

    [Fact]
    public void AMemberNotMarkedRecordedIsAnsweredAsBefore()
    {
        using var fixtures = Picked(recorded: false);

        Assert.NotNull(fixtures.Director.Answering("F1", DockHand));
    }

    [Fact]
    public void ARecordedPrimaryMemberIsNotAReactor()
    {
        using var recorded = Picked(recorded: true);
        using var live = Picked(recorded: false);

        Assert.Empty(recorded.Director.ReactionCast("F1", new StoryReactionDue(Id, 0)));
        Assert.Single(live.Director.ReactionCast("F1", live.Director.ReactionWindow("F1")!.Due));
    }

    [Fact]
    public void ARecordedMemberStaysInTheirStorysCast()
    {
        using var fixtures = Picked(recorded: true);

        var member = Assert.Single(fixtures.Director.PrimaryCast(Id));

        Assert.True(member.Recorded);
    }
}
