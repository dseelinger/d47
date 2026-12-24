using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Configuration;
using Xunit;

namespace D47.Core.Tests.Callouts;

public class TheVariationsRowSetsHowOftenLinesAreRewordedTests
{
    private static SettingRow Row() =>
        TestSurface.For(new MemoryInstall()).Settings.Find(CalloutCapability.VariationsKey)!;

    private static D47Settings At(int percent) => new() { Llm = new LlmSettings { RewordPercent = percent } };

    [Fact]
    public void ItIsAPercentageThatDefaultsToSeventyFive()
    {
        var row = Row();

        Assert.Equal("Variations", row.Label);
        Assert.Equal(SettingKind.Number, row.Kind);
        Assert.Equal("%", row.Unit);
        Assert.Equal(0, row.Minimum);
        Assert.Equal(100, row.Maximum);
        Assert.Equal("75", row.DefaultDisplay);
        Assert.Equal(75, new D47Settings().Llm.RewordPercent);
        Assert.Equal("75", row.Binding!.Read(new D47Settings()));
    }

    [Theory]
    [InlineData("0", 0)]
    [InlineData("40", 40)]
    [InlineData("100", 100)]
    [InlineData("-5", 0)]
    [InlineData("250", 100)]
    [InlineData("often", 30)]
    [InlineData("", 30)]
    [InlineData(null, 30)]
    public void AWrittenValueIsClampedAndTextThatIsNotANumberChangesNothing(string? written, int stored)
    {
        Assert.Equal(stored, Row().Binding!.Write!(At(30), written).Llm.RewordPercent);
    }

    [Fact]
    public void ItShowsWithoutShowEverySetting()
    {
        Assert.False(Row().Advanced);
    }

    [Fact]
    public void ItIsAbsentWhileSpeakWithoutBeingAskedIsOff()
    {
        var on = new D47Settings();

        Assert.True(Row().AppliesWhen!(on));
        Assert.False(Row().AppliesWhen!(on with { Callouts = on.Callouts with { Enabled = false } }));
    }

    [Fact]
    public void ItIsGreyedOutWhilePersonalityIsOff()
    {
        var on = new D47Settings();

        Assert.False(Row().DisabledWhen!(on));
        Assert.True(Row().DisabledWhen!(on with { Llm = on.Llm with { PersonalityEnabled = false } }));
    }
}
