using D47.App.Voice;
using D47.Core.Audio;
using D47.Core.Callouts;
using Xunit;

namespace D47.App.Tests;

/// <summary>The ship says a pronoun for a system it named just before; the Narrator says the name.</summary>
public sealed class ANarratorLineKeepsItsSystemNamesTests
{
    [Theory]
    [InlineData(VoiceRole.ShipAi, true)]
    [InlineData(VoiceRole.Narrator, false)]
    public void OnlyTheNarratorKeepsThem(VoiceRole role, bool takes) =>
        Assert.Equal(takes, Announcer.TakesPronouns(new Announcement("k", "Sol.") { Voice = role }));
}
