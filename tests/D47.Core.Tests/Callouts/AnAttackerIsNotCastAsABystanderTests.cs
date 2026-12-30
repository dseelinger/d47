using D47.Core.Audio;
using D47.Core.Callouts;
using D47.Core.Journal;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Callouts;

public class AnAttackerIsNotCastAsABystanderTests
{
    private static readonly DateTimeOffset T0 = new(3311, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private static JournalEvent Event(string fields)
    {
        Assert.True(JournalEvent.TryParse($$"""{"timestamp":"2026-09-24T14:05:09Z",{{fields}}}""", NullLogger.Instance, out var parsed));
        return parsed!;
    }

    private static JournalEvent Message(string from, string message, string channel = "npc") => Event(
        $$"""
        "event":"ReceiveText","From":"$npc_name_decorate:#name={{from}};","From_Localised":"{{from}}","Message":"{{message}}","Message_Localised":"Hello.","Channel":"{{channel}}"
        """);

    private static JournalEvent Jump(string system) => Event($"\"event\":\"FSDJump\",\"StarSystem\":\"{system}\"");

    private static NearbyFight Fold(params JournalEvent[] events)
    {
        var fight = new NearbyFight();

        foreach (var journalEvent in events)
        {
            fight.Fold(journalEvent, T0, priming: false);
        }

        return fight;
    }

    private static IEnumerable<string?> Offered(NearbyFight fight, params string[] heard)
    {
        var cast = VoiceFixtures.Cast(VoiceFixtures.FourVoices, "core");

        foreach (var name in heard)
        {
            cast.Keep(name, "v1");
        }

        return NpcChatterRoster.Cast(cast, NpcChatterKind.Passersby, 4, "Sol", hostile: fight.Snapshot.Hostile)
            .Slots.Select(slot => slot.Name).Where(name => name is not null);
    }

    [Theory]
    [InlineData("$Pirate_OnStartScanCargo01;")]
    [InlineData("$Pirate_OnDeclarePiracyAttack02;")]
    [InlineData("$PirateLord_Arrival01;")]
    [InlineData("$BountyHunter_StartInterdiction01;")]
    [InlineData("$Hitman_HunterHostileSC_Relevant01;")]
    [InlineData("$HitmanMissionFailure_Attack01;")]
    public void APirateOrAnybodyAnnouncingAnAttackIsLeftOut(string message) =>
        Assert.Equal(["Okafor"], Offered(Fold(Message("Vance", message)), "Vance", "Okafor"));

    [Theory]
    [InlineData("$STATION_docking_granted;")]
    [InlineData("$Trader_OnEnemyShipDetection01;")]
    [InlineData("$CruiseLiner_SCPatrol01;")]
    [InlineData("$BountyHunter_ThankYouPassedStopAndSearch01;")]
    public void AControllerATraderAndALinerCanStillBeCast(string message) =>
        Assert.Equal(["Vance", "Okafor"], Offered(Fold(Message("Vance", message)), "Vance", "Okafor"));

    [Theory]
    [InlineData("Interdicted")]
    [InlineData("EscapeInterdiction")]
    public void AnInterdictorIsLeftOut(string kind)
    {
        var fight = Fold(Event($"\"event\":\"{kind}\",\"Interdictor\":\"Vance\",\"IsPlayer\":false"));

        Assert.Equal(["Okafor"], Offered(fight, "Vance", "Okafor"));
    }

    [Fact]
    public void AnotherCommandersInterdictionAndAPlayersMessageNameNobody()
    {
        var fight = Fold(
            Event("\"event\":\"Interdicted\",\"Interdictor\":\"Vance\",\"IsPlayer\":true"),
            Message("Okafor", "$Pirate_Scan01;", "local"));

        Assert.Empty(fight.Snapshot.Hostile);
    }

    [Fact]
    public void AnAttackerStaysLeftOutAfterADeathAndARelogInTheSameSystem()
    {
        var fight = Fold(
            Jump("Sol"),
            Message("Vance", "$Pirate_Scan01;"),
            Event("\"event\":\"Died\",\"KillerName\":\"$npc_name_decorate:#name=Okafor;\",\"KillerName_Localised\":\"Okafor\""),
            Event("\"event\":\"LoadGame\""),
            Event("\"event\":\"Location\",\"StarSystem\":\"Sol\""));

        Assert.Equal(["Okafor", "Vance"], fight.Snapshot.Hostile.Order());
    }

    [Fact]
    public void ANewSystemForgetsTheAttackersOfTheLast()
    {
        var fight = Fold(Jump("Sol"), Message("Vance", "$Pirate_Scan01;"), Jump("Wolf 359"));

        Assert.Empty(fight.Snapshot.Hostile);
    }
}
