using D47.App.Panel;
using Xunit;

namespace D47.App.Tests;

/// <summary>The Catalogue's Switch confirmation says the current story is shelved, never abandoned.</summary>
public sealed class TheSwitchConfirmationSaysTheStoryIsShelvedTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheCurrentStoryIsShelved(bool toShelved)
    {
        var body = StoriesView.SwitchBody("The First", "The Second", toShelved, hasBeacon: true, remembers: false);

        Assert.StartsWith("The First is shelved:", body, StringComparison.Ordinal);
        Assert.DoesNotContain("abandon", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void AShelvedStoryComesBackPaused() =>
        Assert.Contains("The Second comes back paused", StoriesView.SwitchBody("The First", "The Second", toShelved: true, hasBeacon: true, remembers: false), StringComparison.Ordinal);

    [Fact]
    public void AStoryWithNoBeaconMentionsNoBeaconAndNoWaitingCores()
    {
        var body = StoriesView.SwitchBody("The First", "The Second", toShelved: false, hasBeacon: false, remembers: false);

        Assert.EndsWith("Your Backstory becomes this story's words, and the core you chose is aboard.", body, StringComparison.Ordinal);
        Assert.DoesNotContain("beacon", body, StringComparison.OrdinalIgnoreCase);
    }
}
