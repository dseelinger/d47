using D47.Core.Callouts;
using D47.Core.Capabilities.Builtin;
using D47.Core.Journal;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Callouts;

/// <summary>A locked target's unconfirmed bounty, said once per lock (#2875).</summary>
public class ALockedTargetsUnconfirmedBountyIsSaidOncePerLockTests
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 13, 12, 0, 0, TimeSpan.Zero);

    private static JournalEvent Parse(string json)
    {
        Assert.True(JournalEvent.TryParse(json, NullLogger.Instance, out var parsed));
        return parsed!;
    }

    private static string Locked(string at, long faction = 0, long power = 0, string extra = "") =>
        $$"""{"timestamp":"2026-12-13T{{at}}Z","event":"ShipTargeted","TargetLocked":true,"Ship":"python","ScanStage":2,"LocalUnconfirmedFactionBounty":{{faction}},"LocalUnconfirmedPowerBounty":{{power}}{{extra}}}""";

    private static string Dropped(string at) =>
        $$"""{"timestamp":"2026-12-13T{{at}}Z","event":"ShipTargeted","TargetLocked":false}""";

    private static List<string> Tick(TargetBountyCallout callout, bool priming, params string[] lines)
    {
        var events = lines.Select(Parse).ToList();
        var context = new CalloutContext(Noon, priming, null, new GameStatus(), new NavRoute(), events);

        return [.. callout.Examine(context).Select(said => said.Text)];
    }

    [Fact]
    public void AnUnconfirmedBountyAboveZeroIsSaidWithItsBand()
    {
        var said = Tick(new TargetBountyCallout(), false, Locked("10:00:00", faction: 1000));

        Assert.Equal(["Target carries an unconfirmed bounty, 1,000 credits."], said);
    }

    [Fact]
    public void TheFactionAndPowerBountiesAreAdded()
    {
        var said = Tick(new TargetBountyCallout(), false, Locked("10:00:00", faction: 1000, power: 500));

        Assert.Equal(["Target carries an unconfirmed bounty, 1,500 credits."], said);
    }

    [Fact]
    public void AZeroBountySaysNothing()
    {
        Assert.Empty(Tick(new TargetBountyCallout(), false, Locked("10:00:00")));
    }

    [Fact]
    public void ALaterEventForTheSameLockSaysNothing()
    {
        var callout = new TargetBountyCallout();

        Assert.Single(Tick(callout, false, Locked("10:00:00", faction: 1000)));
        Assert.Empty(Tick(callout, false, Locked("10:00:05", faction: 1000)));
    }

    [Fact]
    public void ABountyThatAppearsOnALaterScanOfTheLockIsSaid()
    {
        var callout = new TargetBountyCallout();

        Assert.Empty(Tick(callout, false, Locked("10:00:00")));
        Assert.Single(Tick(callout, false, Locked("10:00:05", faction: 700)));
    }

    [Fact]
    public void ANewLockStartsAgain()
    {
        var callout = new TargetBountyCallout();

        Assert.Single(Tick(callout, false, Locked("10:00:00", faction: 1000)));
        Assert.Empty(Tick(callout, false, Dropped("10:01:00")));
        Assert.Single(Tick(callout, false, Locked("10:02:00", faction: 1000)));
    }

    [Fact]
    public void ACommandersShipIsSaidTheSameWayWithNoName()
    {
        var commander = Locked("10:00:00", faction: 1000, extra: ",\"PilotName\":\"$cmdr_decorate:#name=Arden Vale;\"");

        var said = Tick(new TargetBountyCallout(), false, commander);

        Assert.Equal(["Target carries an unconfirmed bounty, 1,000 credits."], said);
        Assert.DoesNotContain("Arden", said[0], StringComparison.Ordinal);
    }

    [Fact]
    public void NothingIsSaidWhilePriming()
    {
        Assert.Empty(Tick(new TargetBountyCallout(), true, Locked("10:00:00", faction: 1000)));
    }

    [Fact]
    public void TheSettingTurnsTheShippedCalloutOff()
    {
        var (engine, settings) = ShippedCatalogue.Build();
        Assert.True(engine.IsEnabled("target-unconfirmed-bounty"));

        settings.Replace("test", current => current with { Callouts = current.Callouts with { TargetBounty = false } });
        ShippedCallouts.Apply(engine, settings, Noon);

        Assert.False(engine.IsEnabled("target-unconfirmed-bounty"));
        Assert.Contains(engine.Callouts, callout => callout is TargetBountyCallout);
    }

    [Theory]
    [InlineData("stop calling out target bounties", false)]
    [InlineData("start calling out target bounties", true)]
    public void TheCalloutIsSwitchedByVoice(string said, bool on)
    {
        var surface = TestSurface.For(new MemoryInstall());

        var matched = surface.Router.MatchSetting(said);

        Assert.NotNull(matched);
        Assert.Contains(CalloutCapability.TargetBountyKey, matched!.ToString(), StringComparison.Ordinal);
        Assert.Contains(on.ToString(), matched.ToString(), StringComparison.OrdinalIgnoreCase);
    }
}
