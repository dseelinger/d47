using D47.Core.Capabilities.Builtin;
using D47.Core.Configuration;
using Xunit;

namespace D47.Core.Tests.Configuration;

public sealed class RaiseMyWeakestAreasIsPerCommanderTests
{
    private const string Key = AdventureCapability.RaiseWeakestAreasKey;

    [Fact]
    public void ItIsOffUntilACommanderTurnsItOnAndKeptForThatCommander()
    {
        var surface = TestSurface.For(new MemoryInstall());

        surface.Settings.UseCommander("F1", "Alice");
        Assert.False(surface.Settings.Current.RaiseWeakestAreas);
        Assert.True(surface.Settings.Apply(Key, "true", SettingsCaller.Panel).Ok);

        surface.Settings.UseCommander("F2", "Bob");
        Assert.False(surface.Settings.Current.RaiseWeakestAreas);

        surface.Settings.UseCommander("F1", "Alice");
        Assert.True(surface.Settings.Current.RaiseWeakestAreas);
    }

    [Fact]
    public void OneSetBeforeACommanderIsKnownGoesToTheFirstOne()
    {
        var pending = CommanderScope.Pending(new CommanderSettings { CommanderFid = string.Empty }, new D47Settings(), new D47Settings { RaiseWeakestAreas = true });

        Assert.True(CommanderScope.Project(CommanderScope.Adopt(new D47Settings(), "F1", "Alice", pending), "F1").RaiseWeakestAreas);
    }

    [Fact]
    public void TheInstallationsOwnCopyIsNeverWritten()
    {
        var written = CommanderScope.Persist(new D47Settings(), new D47Settings(), new D47Settings { RaiseWeakestAreas = true }, "F1", "Alice");

        Assert.False(written.RaiseWeakestAreas);
        Assert.True(Assert.Single(written.Commanders).RaiseWeakestAreas);
        Assert.Contains(CommanderScope.WithOneFieldForgotten(written, "F1"), candidate => candidate.Commanders.Count == 0);
    }

    [Theory]
    [InlineData("raise my weakest areas", "true")]
    [InlineData("stop raising my weakest areas", "false")]
    public void ItIsSetByVoiceWithoutTheModel(string said, string value)
    {
        var match = TestSurface.For(new MemoryInstall()).Router.MatchSetting(said);

        Assert.Equal(Key, match?.Row.Key);
        Assert.Equal(value, match?.Value);
    }

    [Fact]
    public void TheModelCannotChangeIt()
    {
        var surface = TestSurface.For(new MemoryInstall());

        surface.Settings.UseCommander("F1", "Alice");

        Assert.False(surface.Settings.Apply(Key, "true", SettingsCaller.Model).Ok);
        Assert.False(surface.Settings.Current.RaiseWeakestAreas);
    }
}
