using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Knowledge;

/// <summary>A Galaxy map pin is kept per Commander in pins.json, with its system's name, address and position (#2788).</summary>
public class APinIsKeptPerCommanderAcrossARestartTests
{
    private static readonly DateTimeOffset At = new(2026, 12, 2, 9, 0, 0, TimeSpan.Zero);

    private static readonly StarPosition Far = new(-1_204.5, 41.25, 3_310.75);

    private readonly MemoryFileSystem _files = new();

    private PinStore Store() => new(Path.Combine(@"C:\d47-test", "pins.json"), _files, NullLogger<PinStore>.Instance);

    [Fact]
    public void APinIsReadBackAfterARestartWithItsAddressAndPosition()
    {
        Assert.True(Store().Add("VEGA", new Pin("Col 285 Sector KM-V d2-91", 3_098_258_786_683, Far, At)));

        var reloaded = Store();
        reloaded.Load();

        var pin = Assert.Single(reloaded.For("VEGA"));
        Assert.Equal("Col 285 Sector KM-V d2-91", pin.System);
        Assert.Equal(3_098_258_786_683, pin.SystemAddress);
        Assert.Equal(Far, pin.At);
        Assert.Equal(At, pin.MadeAt);
    }

    [Fact]
    public void AnotherCommanderHasNoneOfThem()
    {
        var store = Store();

        store.Add("VEGA", new Pin("Deciat", 6_681_123_623_626, new StarPosition(122.6, -0.8, -0.5), At));

        Assert.Empty(store.For("OKAFOR"));
    }

    [Fact]
    public void ASystemAlreadyPinnedIsNotPinnedTwice()
    {
        var store = Store();
        var changes = 0;
        store.Changed += () => changes++;

        Assert.True(store.Add("VEGA", new Pin("Deciat", 6_681_123_623_626, new StarPosition(122.6, -0.8, -0.5), At)));
        Assert.False(store.Add("VEGA", new Pin("DECIAT", null, new StarPosition(122.6, -0.8, -0.5), At)));
        Assert.False(store.Add("VEGA", new Pin("Deciat", 6_681_123_623_626, new StarPosition(122.6, -0.8, -0.5), At)));

        Assert.Single(store.For("VEGA"));
        Assert.Equal(1, changes);
    }

    [Fact]
    public void ARemovedPinIsGoneAfterARestart()
    {
        var store = Store();

        store.Add("VEGA", new Pin("Deciat", null, new StarPosition(122.6, -0.8, -0.5), At));
        store.Add("VEGA", new Pin("Sol", 10_477_373_803, new StarPosition(0, 0, 0), At));

        Assert.True(store.Remove("VEGA", "deciat"));
        Assert.False(store.Remove("VEGA", "Deciat"));

        var reloaded = Store();
        reloaded.Load();

        Assert.Equal("Sol", Assert.Single(reloaded.For("VEGA")).System);
    }
}
