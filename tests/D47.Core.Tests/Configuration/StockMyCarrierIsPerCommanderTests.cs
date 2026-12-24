using D47.Core.Capabilities.Builtin;
using D47.Core.Configuration;
using D47.Core.Tests.Adventures;
using Xunit;

namespace D47.Core.Tests.Configuration;

/// <summary>Stock my carrier in stories is off by default, kept per Commander, there only with a fleet carrier, and refused to the model.</summary>
public sealed class StockMyCarrierIsPerCommanderTests
{
    private const string Key = AdventureCapability.StockCarrierKey;

    /// <summary>A surface whose Commanders F1 and F2 both own a fleet carrier.</summary>
    private static TestSurface WithCarriers()
    {
        var surface = TestSurface.For(new MemoryInstall());

        foreach (var fid in new[] { "F1", "F2" })
        {
            surface.GameState.Apply(AdventureFixtures.Commander(fid, AdventureFixtures.Accepted), null, priming: false);
            surface.GameState.Apply(AdventureFixtures.Event("""{ "timestamp":"2026-08-22T20:00:00Z", "event":"CarrierStats", "CarrierID":1, "CarrierType":"FleetCarrier", "Callsign":"X9X-9XX", "Name":"TEST" }"""), null, priming: false);
        }

        return surface;
    }

    [Fact]
    public void ItIsOffUntilACommanderTurnsItOnAndKeptForThatCommander()
    {
        var surface = WithCarriers();

        surface.Settings.UseCommander("F1", "Alice");
        Assert.False(surface.Settings.Current.StockCarrier);
        Assert.True(surface.Settings.Apply(Key, "true", SettingsCaller.Panel).Ok);

        surface.Settings.UseCommander("F2", "Bob");
        Assert.False(surface.Settings.Current.StockCarrier);

        surface.Settings.UseCommander("F1", "Alice");
        Assert.True(surface.Settings.Current.StockCarrier);
    }

    [Fact]
    public void ItIsThereOnlyWhileAFleetCarrierIsOwned()
    {
        var without = TestSurface.For(new MemoryInstall());

        Assert.False(without.Settings.Find(Key)!.Applies(without.Settings.Current));
        Assert.False(without.Settings.Apply(Key, "true", SettingsCaller.Panel).Ok);

        var with = WithCarriers();

        Assert.True(with.Settings.Find(Key)!.Applies(with.Settings.Current));
    }

    [Fact]
    public void OneSetBeforeACommanderIsKnownGoesToTheFirstOne()
    {
        var pending = CommanderScope.Pending(new CommanderSettings { CommanderFid = string.Empty }, new D47Settings(), new D47Settings { StockCarrier = true });

        Assert.True(CommanderScope.Project(CommanderScope.Adopt(new D47Settings(), "F1", "Alice", pending), "F1").StockCarrier);
    }

    [Fact]
    public void TheInstallationsOwnCopyIsNeverWritten()
    {
        var written = CommanderScope.Persist(new D47Settings(), new D47Settings(), new D47Settings { StockCarrier = true }, "F1", "Alice");

        Assert.False(written.StockCarrier);
        Assert.True(Assert.Single(written.Commanders).StockCarrier);
        Assert.Contains(CommanderScope.WithOneFieldForgotten(written, "F1"), candidate => candidate.Commanders.Count == 0);
    }

    [Theory]
    [InlineData("stock my carrier in stories", "true")]
    [InlineData("stop stocking my carrier in stories", "false")]
    public void ItIsSetByVoiceWithoutTheModel(string said, string value)
    {
        var match = WithCarriers().Router.MatchSetting(said);

        Assert.Equal(Key, match?.Row.Key);
        Assert.Equal(value, match?.Value);
    }

    [Fact]
    public void TheModelCannotChangeIt()
    {
        var surface = WithCarriers();

        surface.Settings.UseCommander("F1", "Alice");

        Assert.False(surface.Settings.Apply(Key, "true", SettingsCaller.Model).Ok);
        Assert.False(surface.Settings.Current.StockCarrier);
    }
}
