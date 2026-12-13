using D47.Core.Callouts;
using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Journal;
using D47.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Callouts;

/// <summary>An unconfirmed crime, a faction turning hostile and a confirmed bounty, said as they happen (#2873).</summary>
public class ACrimeIsSaidAsItIsCommittedTests
{
    private const string Fid = "F1234";

    private const string Sirius = "Sirius Inc";

    private const string Turner = "Turner Research Group";

    private static readonly DateTimeOffset Noon = new(2026, 12, 13, 12, 0, 0, TimeSpan.Zero);

    private static JournalEvent Parse(string json)
    {
        Assert.True(JournalEvent.TryParse(json, NullLogger.Instance, out var parsed));
        return parsed!;
    }

    private static string Crime(string at, params string[] entries) =>
        $$"""{"timestamp":"2026-12-13T{{at}}Z","event":"CommitCrime","CrimeType":"onFoot_assault","Jurisdictions":[{{string.Join(',', entries)}}]}""";

    private static string Entry(string name, string amount, bool confirmed = false, bool hostile = false) =>
        $$"""{"Type":"Faction","Name":"{{name}}","FactionID":1,{{amount}},"Confirmed":{{confirmed.ToString().ToLowerInvariant()}},"Hostile":{{hostile.ToString().ToLowerInvariant()}}}""";

    private static string Simple(string kind, string at) =>
        $$"""{"timestamp":"2026-12-13T{{at}}Z","event":"{{kind}}"}""";

    private static string Load =>
        $$"""{"timestamp":"2026-12-13T10:00:00Z","event":"LoadGame","FID":"{{Fid}}","Commander":"Doug","Ship":"Python","ShipID":2}""";

    private static OutstandingCrimes NewLedger() => new(new MemoryFileSystem(), NullLogger.Instance);

    private static List<Announcement> Tick(OutstandingCrimes crimes, bool priming, params string[] lines)
    {
        var events = lines.Select(Parse).ToList();
        crimes.Apply(events);

        var context = new CalloutContext(Noon, priming, new CommanderGameState(new CommanderIdentity(Fid, "Doug")), new GameStatus(), new NavRoute(), events);

        return [.. new CrimeCommittedCallout(crimes).Examine(context)];
    }

    private static List<string> Said(OutstandingCrimes crimes, params string[] lines) => [.. Tick(crimes, false, lines).Select(said => said.Text)];

    [Fact]
    public void TheFirstUnconfirmedBountyIsSaidWithItsAmount()
    {
        var said = Said(NewLedger(), Crime("10:05:00", Entry(Turner, "\"Bounty\":1000")));

        Assert.Equal(
            "Unconfirmed bounty with Turner Research Group, 1,000 credits. Leave unreported and it lapses.",
            Assert.Single(said));
    }

    [Fact]
    public void AnUnconfirmedFineSaysFine()
    {
        var said = Said(NewLedger(), Crime("10:05:00", Entry(Sirius, "\"Fine\":400")));

        Assert.Equal(
            "Unconfirmed fine with Sirius Inc, 400 credits. Leave unreported and it lapses.",
            Assert.Single(said));
    }

    [Fact]
    public void ALaterCrimeAgainstTheSameFactionIsAddedAndNotSaid()
    {
        var crimes = NewLedger();
        _ = Said(crimes, Crime("10:05:00", Entry(Turner, "\"Bounty\":1000")));

        Assert.Empty(Said(crimes, Crime("10:06:00", Entry(Turner, "\"Bounty\":500"))));

        var total = Assert.Single(crimes.Unconfirmed());
        Assert.Equal((Turner, 1500L), (total.Faction, total.Bounties));
    }

    [Fact]
    public void ACrimeAgainstAnotherFactionIsSaid()
    {
        var crimes = NewLedger();
        _ = Said(crimes, Crime("10:05:00", Entry(Turner, "\"Bounty\":1000")));

        Assert.Single(Said(crimes, Crime("10:06:00", Entry(Sirius, "\"Fine\":400"))));
    }

    [Fact]
    public void AHostileFactionIsSaidInTheSameLineAsTheCrime()
    {
        var said = Said(NewLedger(), Crime("10:05:00", Entry(Turner, "\"Bounty\":1000", hostile: true)));

        Assert.Equal(
            "Unconfirmed bounty with Turner Research Group, 1,000 credits. Leave unreported and it lapses. Turner Research Group is now hostile.",
            Assert.Single(said));
    }

    [Fact]
    public void AFactionBecomingHostileLaterIsSaidAloneAndOnce()
    {
        var crimes = NewLedger();
        _ = Said(crimes, Crime("10:05:00", Entry(Turner, "\"Bounty\":1000")));

        Assert.Equal(
            "Turner Research Group is now hostile.",
            Assert.Single(Said(crimes, Crime("10:06:00", Entry(Turner, "\"Bounty\":500", hostile: true)))));

        Assert.Empty(Said(crimes, Crime("10:07:00", Entry(Turner, "\"Bounty\":500", hostile: true))));
    }

    [Fact]
    public void AConfirmedBountyIsSaid()
    {
        var said = Said(NewLedger(), Crime("10:05:00", Entry(Turner, "\"Bounty\":1000", confirmed: true)));

        Assert.Equal("Bounty confirmed with Turner Research Group, 1,000 credits.", Assert.Single(said));
    }

    [Theory]
    [InlineData("SupercruiseEntry")]
    [InlineData("FSDJump")]
    [InlineData("CarrierJump")]
    [InlineData("Died")]
    [InlineData("LoadGame")]
    public void TheTotalsAreDroppedAndTheNextCrimeIsSaidAgain(string kind)
    {
        var crimes = NewLedger();
        _ = Said(crimes, Crime("10:05:00", Entry(Turner, "\"Bounty\":1000", hostile: true)));

        Assert.Empty(Said(crimes, Simple(kind, "10:06:00")));
        Assert.Empty(crimes.Unconfirmed());

        Assert.Single(Said(crimes, Crime("10:07:00", Entry(Turner, "\"Bounty\":500"))));
    }

    [Fact]
    public void NothingIsSaidWhilePrimingButTheTotalIsKept()
    {
        var crimes = NewLedger();

        Assert.Empty(Tick(crimes, true, Load, Crime("10:05:00", Entry(Turner, "\"Bounty\":1000"))));
        Assert.Equal(1000L, Assert.Single(crimes.Unconfirmed()).Bounties);
    }

    [Fact]
    public void AnUnconfirmedCrimeIsNotInTheConfirmedLedger()
    {
        var crimes = NewLedger();
        _ = Said(crimes, Load, Crime("10:05:00", Entry(Turner, "\"Bounty\":1000")));

        Assert.Empty(crimes.Owed(Fid, 2));
    }

    [Fact]
    public void TheSettingTurnsTheShippedCalloutOff()
    {
        var (engine, settings) = ShippedCatalogue.Build();
        Assert.True(engine.IsEnabled("crime-committed"));

        settings.Replace("test", current => current with { Callouts = current.Callouts with { CrimeCommitted = false } });
        ShippedCallouts.Apply(engine, settings, Noon);

        Assert.False(engine.IsEnabled("crime-committed"));
        Assert.Contains(engine.Callouts, callout => callout is CrimeCommittedCallout);
    }

    [Theory]
    [InlineData("stop calling out crimes", false)]
    [InlineData("start calling out crimes", true)]
    public void TheCalloutIsSwitchedByVoice(string said, bool on)
    {
        var surface = TestSurface.For(new MemoryInstall());

        var matched = surface.Router.MatchSetting(said);

        Assert.NotNull(matched);
        Assert.Contains(CalloutCapability.CrimeCommittedKey, matched!.ToString(), StringComparison.Ordinal);
        Assert.Contains(on.ToString(), matched.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task TheStatusToolReportsTheTotalsWithTheCalloutOff()
    {
        var gameState = new GameStateStore();
        var crimes = NewLedger();
        var lines = new[] { Load, Crime("10:05:00", Entry(Turner, "\"Bounty\":1000")) }.Select(Parse).ToList();

        foreach (var line in lines)
        {
            gameState.Apply(line);
        }

        crimes.Apply(lines);
        crimes.FoldHistory([], TestContext.Current.CancellationToken);

        var registry = CapabilityRegistry.Build([JournalCapability.Create(gameState, crimes: crimes, liveStatus: () => new GameStatus())]);
        var result = await registry.InvokeAsync("get_crime_status", ToolArguments.FromJson("{}"), TestContext.Current.CancellationToken);

        Assert.Contains("Unconfirmed here: Turner Research Group, 1,000 credits in bounties", result.Content, StringComparison.Ordinal);
    }
}
