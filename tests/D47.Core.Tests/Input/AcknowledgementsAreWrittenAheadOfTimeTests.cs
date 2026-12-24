using D47.Core.Actions;
using D47.Core.Input;
using Xunit;

namespace D47.Core.Tests.Input;

/// <summary>A ship control reply comes from a stock a model wrote earlier, so no command waits for a model.</summary>
public class AcknowledgementsAreWrittenAheadOfTimeTests
{
    private static readonly GameAction Gear = GameActions.Find("landing_gear")!;

    private readonly List<string> _asked = [];

    private string? _core = "aria";

    private int _percent = 100;

    private Acknowledgements Stock() => new(new Random(1))
    {
        Writer = () => _core,
        WrittenPercent = () => _percent,
        Low = _asked.Add,
    };

    [Fact]
    public void TheFirstCommandIsAnsweredAsWrittenAndAsksForAStock()
    {
        var stock = Stock();

        Assert.Contains(stock.For(Gear, DesiredState.On), Acknowledgements.Forms(Gear, DesiredState.On));
        Assert.Equal(["aria"], _asked);

        stock.For(Gear, DesiredState.On);
        Assert.Single(_asked);
    }

    [Fact]
    public void AWrittenFormNamesWhatWasAskedAndIsSaidOnce()
    {
        var stock = Stock();
        stock.For(Gear, DesiredState.On);
        stock.Supply("aria", "Very well, <control>.");

        Assert.Equal("Very well, gear down.", stock.For(Gear, DesiredState.On));
        Assert.NotEqual("Very well, gear down.", stock.For(Gear, DesiredState.On));
    }

    [Fact]
    public void AStockForACoreNoLongerAboardIsDropped()
    {
        var stock = Stock();
        stock.For(Gear, DesiredState.On);
        stock.Supply("aria", "As you wish.");
        _core = "vex";

        Assert.Contains(stock.For(Gear, DesiredState.On), Acknowledgements.Forms(Gear, DesiredState.On));
        stock.Supply("aria", "As you wish.");
        Assert.Contains(stock.For(Gear, DesiredState.On), Acknowledgements.Forms(Gear, DesiredState.On));
        Assert.Equal(["aria", "vex"], _asked);
    }

    [Theory]
    [InlineData(null, 100)]
    [InlineData("aria", 0)]
    public void WithNoWriterOrNoChanceNothingIsAsked(string? core, int percent)
    {
        (_core, _percent) = (core, percent);
        var stock = Stock();

        for (var command = 0; command < 10; command++)
        {
            Assert.Contains(stock.For(Gear, DesiredState.On), Acknowledgements.Forms(Gear, DesiredState.On));
        }

        Assert.Empty(_asked);
    }

    [Fact]
    public void AModelThatWroteNothingUsableRestsBeforeItIsAskedAgain()
    {
        var stock = Stock();
        stock.For(Gear, DesiredState.On);
        stock.Supply("aria", null);

        for (var command = 0; command < Acknowledgements.RestAfterNothing; command++)
        {
            stock.For(Gear, DesiredState.On);
        }

        Assert.Single(_asked);
        stock.For(Gear, DesiredState.On);
        Assert.Equal(2, _asked.Count);
    }

    [Fact]
    public void OnlyShortPlainLinesThatNameNoControlAreKept() =>
        Assert.Equal(
            ["As you wish.", "Very well, <control>.", "Consider it done!"],
            Acknowledgements.Usable(
                """
                Here are twelve answers for you:
                - As you wish
                * Very well, <control>.
                Consider it done!
                Consider it done!
                Gear is down.
                <control> and <control>.
                1. Aye.
                Anything else?
                "Done."
                [calm] Done.
                That has now been done for you.

                """));
}
