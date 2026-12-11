using D47.Core.Powerplay;
using Xunit;

namespace D47.Core.Tests.Powerplay;

public sealed class APowerplaySystemsCycleEndStateIsReadFromItsProgressTests
{
    [Theory]
    [InlineData("Exploited", 350_000)]
    [InlineData("Fortified", 650_000)]
    [InlineData("Stronghold", 1_000_000)]
    public void TheThreeStatesGiveTheirSizes(string state, double size) => Assert.Equal(size, PowerplayTiers.Size(state));

    [Fact]
    public void AnyOtherStateOrNoProgressGivesNoOutlook()
    {
        Assert.Null(PowerplayTiers.Size("Unoccupied"));
        Assert.Null(PowerplayTiers.Size(null));
        Assert.Null(PowerplayTiers.Outlook("Unoccupied", 0.5));
        Assert.Null(PowerplayTiers.Outlook(null, 0.5));
        Assert.Null(PowerplayTiers.Outlook("Fortified", null));
    }

    [Fact]
    public void AnUnsignedWrittenProgressIsReadAsNegative()
    {
        var signed = PowerplayTiers.Signed("Fortified", 6607.0);
        Assert.InRange(signed, -1, 0);
        Assert.Equal(6607.0 - 4294967296.0 / 650_000, signed, 6);
    }

    [Fact]
    public void AProgressAlreadyNegativeIsLeftAsItIs() => Assert.Equal(-0.1, PowerplayTiers.Signed("Fortified", -0.1));

    [Fact]
    public void AProgressInsideTheTierIsLeftAsItIs() => Assert.Equal(0.5, PowerplayTiers.Signed("Fortified", 0.5));

    [Fact]
    public void AnExploitedSystemAtHalfEndsExploitedWithPointsToFallAndRise()
    {
        var outlook = PowerplayTiers.Outlook("Exploited", 0.5)!;
        Assert.Equal("Exploited", outlook.CycleEndState);
        Assert.Equal(175_000, outlook.UnderminingBelowZero);
        Assert.Equal(175_000, outlook.ReinforcementPastOne);
        Assert.Equal(0, outlook.ReinforcementToZero);
    }

    [Theory]
    [InlineData("Fortified", "Exploited")]
    [InlineData("Stronghold", "Fortified")]
    [InlineData("Exploited", "Unoccupied")]
    public void BelowZeroTheSystemFallsATier(string state, string ends)
    {
        var outlook = PowerplayTiers.Outlook(state, -0.1)!;
        Assert.Equal(ends, outlook.CycleEndState);
        Assert.Equal(0, outlook.UnderminingBelowZero);
        Assert.Equal((long)Math.Ceiling(0.1 * PowerplayTiers.Size(state)!.Value), outlook.ReinforcementToZero);
    }

    [Theory]
    [InlineData("Exploited", "Fortified")]
    [InlineData("Fortified", "Stronghold")]
    [InlineData("Stronghold", "Stronghold")]
    public void AboveOneTheSystemRisesATier(string state, string ends)
    {
        var outlook = PowerplayTiers.Outlook(state, 1.2)!;
        Assert.Equal(ends, outlook.CycleEndState);
        Assert.Equal(0, outlook.ReinforcementPastOne);
    }

    [Fact]
    public void ZeroAndOneKeepTheState()
    {
        Assert.Equal("Fortified", PowerplayTiers.Outlook("Fortified", 0)!.CycleEndState);
        Assert.Equal("Fortified", PowerplayTiers.Outlook("Fortified", 1)!.CycleEndState);
    }

    [Fact]
    public void ControlPointsAreWholeNumbersRoundedUp()
    {
        var outlook = PowerplayTiers.Outlook("Fortified", 0.3333333)!;
        Assert.Equal(216_667, outlook.UnderminingBelowZero);
        Assert.Equal(433_334, outlook.ReinforcementPastOne);
    }

    [Fact]
    public void AnUnsignedWrittenProgressEndsATierDown()
    {
        var outlook = PowerplayTiers.Outlook("Fortified", 6607.0)!;
        Assert.Equal("Exploited", outlook.CycleEndState);
        Assert.True(outlook.ReinforcementToZero > 0);
    }
}
