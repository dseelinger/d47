using D47.App.Panel;
using D47.App.Voice;
using D47.Core.Audio;
using D47.Core.Stories;
using Xunit;

namespace D47.App.Tests;

/// <summary>The STORY channel lists every member of the running cast, and the narrator only of a story that is not a written one.</summary>
public sealed class TheStoryChannelListsTheCastAndNoNarratorOfAWrittenStoryTests
{
    private static StoryCastMember Member(string id) => new(
        "salt-road",
        "Salt Road",
        new StorySpeakerShown(id, id, $"salt-road.{id}") { Primary = true },
        new PinnedVoice("edge", "voice"),
        new PinnedVoice("edge", "voice"));
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheNarratorOfAWrittenStoryIsNotOnTheChannel(bool written)
    {
        var story = new RunningCast("salt-road", "Salt Road", [Member("wren")]) { Written = written };

        Assert.Equal(!written, CommsFeed.Inputs(null, [], story, [], narratorAnswers: true).NarratorAnswers);
    }

    [Fact]
    public void AMemberWhoIsNotPrimaryIsOnTheStoryCast()
    {
        var member = Member("halle");
        var nonPrimary = member with { Shown = member.Shown with { Primary = false } };
        var story = new RunningCast("salt-road", "Salt Road", [nonPrimary]);

        Assert.Equal(["halle"], CommsFeed.Inputs(null, [], story, []).StoryCast.Select(m => m.Id));
    }
}
