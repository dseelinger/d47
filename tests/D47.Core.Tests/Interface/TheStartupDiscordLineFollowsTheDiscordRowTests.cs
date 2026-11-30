using D47.Core.Capabilities.Builtin;
using D47.Core.Configuration;
using D47.Core.Interface;
using Xunit;

namespace D47.Core.Tests.Interface;

/// <summary>The line written to In Ship at each launch, inviting the Commander to the D47 Discord.</summary>
public class TheStartupDiscordLineFollowsTheDiscordRowTests
{
    [Fact]
    public void TheStartupLineLinksTheCommunityPage()
    {
        var place = Community.Find(Community.StartupLine, Community.SourceKey);

        Assert.NotNull(place);
        Assert.Equal(Community.StartupLine.IndexOf(Community.Phrase, StringComparison.Ordinal), place.Start);
        Assert.Equal(Community.Phrase.Length, place.Length);
        Assert.Equal(AboutCapability.CommunityKey, place.SettingKey);
        Assert.Equal(Community.Url, place.Url);
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, false)]
    public void TheLineIsWrittenOnlyWithBothSwitchesOn(bool callouts, bool discord, bool written)
    {
        var settings = new D47Settings
        {
            Callouts = new CalloutSettings { Enabled = callouts, Community = discord },
        };

        Assert.Equal(written, Community.ShowsStartupLine(settings));
    }

    [Fact]
    public void ADefaultInstallWritesTheLine() =>
        Assert.True(Community.ShowsStartupLine(new D47Settings()));
}
