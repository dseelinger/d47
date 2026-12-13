using D47.Core.Callouts;
using D47.Core.Journal;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Callouts;

/// <summary>A Low, Medium or High Criminal system briefed on arrival (#2876).</summary>
public class ACriminalSystemIsBriefedOnArrivalTests
{
    private const string Turner = "Turner Research Group";

    private static readonly DateTimeOffset Noon = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    private static JournalEvent Arrival(
        string kind,
        string security,
        string? reputation = "0.0",
        string? localised = null)
    {
        var local = localised is null ? string.Empty : ",\"SystemSecurity_Localised\":\"" + localised + "\"";
        var mine = reputation is null ? string.Empty : ",\"MyReputation\":" + reputation;
        var json = $$"""{"timestamp":"2026-12-01T12:00:00Z","event":"{{kind}}","StarSystem":"Sirius","SystemAddress":121569805492,"SystemSecurity":"{{security}}"{{local}},"SystemFaction":{"Name":"{{Turner}}"},"Factions":[{"Name":"Other","MyReputation":90.0},{"Name":"{{Turner}}"{{mine}}}]}""";
        Assert.True(JournalEvent.TryParse(json, NullLogger.Instance, out var parsed));
        return parsed!;
    }

    private static List<Announcement> Say(JournalEvent arrival, bool priming = false)
    {
        var state = new CommanderGameState(new CommanderIdentity("F1", "Doug"));
        var context = new CalloutContext(Noon, priming, state, new GameStatus(), new NavRoute(), [arrival]);
        return [.. new CriminalSystemCallout().Examine(context)];
    }

    [Theory]
    [InlineData("low", "Low Criminal")]
    [InlineData("medium", "Medium Criminal")]
    [InlineData("high", "High Criminal")]
    public void EachCriminalLevelIsNamed(string level, string said)
    {
        var line = Assert.Single(Say(Arrival("FSDJump", $"$GALAXY_MAP_SECURITY_{level}_criminal;")));

        Assert.Equal($"{said} system. {Turner} runs it; you are Neutral with them.", line.Text);
    }

    [Fact]
    public void TheLocalisedLevelIsSaidWhenTheJournalHasOne()
    {
        var line = Assert.Single(Say(Arrival("Location", "$GALAXY_MAP_SECURITY_low_criminal;", localised: "Low Criminal")));

        Assert.StartsWith("Low Criminal system.", line.Text);
    }

    [Theory]
    [InlineData("CarrierJump")]
    [InlineData("Location")]
    public void ACarrierJumpAndALocationAreBriefedToo(string kind) =>
        Assert.Single(Say(Arrival(kind, "$GALAXY_MAP_SECURITY_high_criminal;")));

    [Theory]
    [InlineData("-95.0", "Hostile")]
    [InlineData("-50.0", "Unfriendly")]
    public void AHostileOrUnfriendlyBandAddsTheTollWarning(string reputation, string band)
    {
        var line = Assert.Single(Say(Arrival("FSDJump", "$GALAXY_MAP_SECURITY_low_criminal;", reputation)));

        Assert.Equal(
            $"Low Criminal system. {Turner} runs it; you are {band} with them. They may demand a toll on valuable cargo.",
            line.Text);
    }

    [Fact]
    public void ANeutralBandAddsNoTollWarning()
    {
        var line = Assert.Single(Say(Arrival("FSDJump", "$GALAXY_MAP_SECURITY_low_criminal;", "-20.0")));

        Assert.DoesNotContain("toll", line.Text);
    }

    [Fact]
    public void WithNoReputationForTheFactionTheStandingIsLeftOut()
    {
        var line = Assert.Single(Say(Arrival("FSDJump", "$GALAXY_MAP_SECURITY_low_criminal;", reputation: null)));

        Assert.Equal($"Low Criminal system. {Turner} runs it.", line.Text);
    }

    [Fact]
    public void ASystemIsLimitedToOnceAnHour()
    {
        var line = Assert.Single(Say(Arrival("FSDJump", "$GALAXY_MAP_SECURITY_low_criminal;")));

        Assert.Equal(CriminalSystemCallout.KeyPrefix + "121569805492", line.Key);
        Assert.Equal(TimeSpan.FromHours(1), line.Cooldown);
    }

    [Fact]
    public void APolicedSystemSaysNothing() =>
        Assert.Empty(Say(Arrival("FSDJump", "$SYSTEM_SECURITY_low;")));

    [Fact]
    public void NothingIsSaidWhilePriming() =>
        Assert.Empty(Say(Arrival("FSDJump", "$GALAXY_MAP_SECURITY_low_criminal;"), priming: true));
}
