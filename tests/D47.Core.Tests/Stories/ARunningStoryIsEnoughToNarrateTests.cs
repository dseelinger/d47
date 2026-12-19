using D47.Core.Callouts;
using D47.Core.Journal;
using Xunit;
using static D47.Core.Tests.Stories.StoryFixtures;

namespace D47.Core.Tests.Stories;

/// <summary>A running, switched-on stock story gives the Narrator something to tell with no character sheet, About me or scenario.</summary>
[Trait("Category", "Integration")]
public sealed class ARunningStoryIsEnoughToNarrateTests
{
    private static readonly TimeSpan Gap = TimeSpan.FromMinutes(30);

    [Fact]
    public void APickedStoryIsRunningUntilItIsSwitchedOff()
    {
        using var fixtures = PauseSupport.Picked(out _);

        Assert.True(fixtures.Director.IsRunning("F1"));

        fixtures.Director.SetOn("F1", false, Now);

        Assert.False(fixtures.Director.IsRunning("F1"));
        Assert.False(fixtures.Director.IsRunning("F2"));
    }

    private static CalloutContext At(DateTimeOffset now) =>
        new(now, false, null, GameStatus.Unknown with { Flags = StatusFlags.Docked | StatusFlags.InMainShip }, NavRoute.None, [], null);
}
