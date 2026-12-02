using D47.Core.Capabilities.Builtin;
using D47.Core.Journal;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests;

public sealed class AMissionTargetIsFoundStepByStepTests
{
    private static CommanderGameState Commander(params string[] lines)
    {
        var state = new CommanderGameState(new CommanderIdentity("F1", "Fixture"));

        foreach (var line in lines)
        {
            Assert.True(JournalEvent.TryParse(line, NullLogger.Instance, out var parsed));
            state.Apply(parsed!);
        }

        return state;
    }

    private static string Accept(long id = 1) =>
        $$"""{ "timestamp":"3311-04-02T08:00:00Z", "event":"MissionAccepted", "Name":"Mission_Assassinate", "LocalisedName":"Wanted pirate lord", "TargetType":"$MissionUtil_FactionTag_PirateLord;", "TargetType_Localised":"Known Pirate", "Target":"Jeb Hale", "DestinationSystem":"Ngalinn", "DestinationStation":"Gage Port", "MissionID":{{id}} }""";

    private static string Jump(string system, long address, string time = "09:00:00") =>
        $$"""{ "timestamp":"3311-04-02T{{time}}Z", "event":"FSDJump", "StarSystem":"{{system}}", "SystemAddress":{{address}} }""";

    private static string Beacon(long address) =>
        $$"""{ "timestamp":"3311-04-02T09:05:00Z", "event":"NavBeaconScan", "SystemAddress":{{address}}, "NumBodies":4 }""";

    private static string TargetSignal(long address) =>
        $$"""{ "timestamp":"3311-04-02T09:06:00Z", "event":"FSSSignalDiscovered", "SystemAddress":{{address}}, "SignalName":"$USS; ", "SignalType":"USS", "USSType":"$USS_Type_MissionTarget;", "USSType_Localised":"Target" }""";

    [Fact]
    public void AMissionKeepsItsTargetAndType()
    {
        var mission = Assert.Single(Commander(Accept()).Missions.Missions);

        Assert.Equal("Jeb Hale", mission.Target);
        Assert.Equal("$MissionUtil_FactionTag_PirateLord;", mission.TargetType);
        Assert.Equal("Known Pirate", mission.TargetTypeLocalised);
    }

    [Fact]
    public void ElsewhereTheAnswerNamesTheDestination()
    {
        var said = MissionTargetAnswer.Describe(Commander(Accept(), Jump("Sol", 10)));

        Assert.Contains("Known Pirate Jeb Hale is in Ngalinn.", said, StringComparison.Ordinal);
        Assert.Contains("go to Ngalinn first", said, StringComparison.Ordinal);
    }

    [Fact]
    public void InTheSystemWithoutAScanTheAnswerSaysToScanTheBeacon()
    {
        var said = MissionTargetAnswer.Describe(Commander(Accept(), Jump("Ngalinn", 20)));

        Assert.Contains("We are in Ngalinn.", said, StringComparison.Ordinal);
        Assert.Contains("has not been scanned this visit: scan it first", said, StringComparison.Ordinal);
    }

    [Fact]
    public void AScannedBeaconAndATargetSignalSaysItIsInTheContactsList()
    {
        var said = MissionTargetAnswer.Describe(Commander(Accept(), Jump("Ngalinn", 20), Beacon(20), TargetSignal(20)));

        Assert.Contains("in the contacts list as \"Target\"", said, StringComparison.Ordinal);
    }

    [Fact]
    public void AScannedBeaconWithNoTargetSignalSaysNoneHasShownAndOffersAbandoning()
    {
        var said = MissionTargetAnswer.Describe(Commander(Accept(), Jump("Ngalinn", 20), Beacon(20)));

        Assert.Contains("no mission target signal has shown yet", said, StringComparison.Ordinal);
        Assert.Contains("abandoned from the board", said, StringComparison.Ordinal);
    }

    [Fact]
    public void AScanFromAnEarlierVisitDoesNotCount()
    {
        var said = MissionTargetAnswer.Describe(Commander(
            Accept(), Jump("Ngalinn", 20), Beacon(20), TargetSignal(20), Jump("Sol", 10, "10:00:00"), Jump("Ngalinn", 20, "11:00:00")));

        Assert.Contains("scan it first", said, StringComparison.Ordinal);
    }

    [Fact]
    public void ASignalInAnotherSystemDoesNotCountForThisOne()
    {
        var said = MissionTargetAnswer.Describe(Commander(Accept(), Jump("Ngalinn", 20), Beacon(20), TargetSignal(99)));

        Assert.Contains("no mission target signal has shown yet", said, StringComparison.Ordinal);
    }

    [Fact]
    public void ARedirectedMissionNamesItsNewDestination()
    {
        var redirect = """{ "timestamp":"3311-04-02T08:30:00Z", "event":"MissionRedirected", "MissionID":1, "NewDestinationSystem":"Sol", "NewDestinationStation":"Abraham Lincoln", "OldDestinationSystem":"Ngalinn" }""";

        var said = MissionTargetAnswer.Describe(Commander(Accept(), redirect, Jump("Ngalinn", 20)));

        Assert.Contains("is in Sol.", said, StringComparison.Ordinal);
    }

    [Fact]
    public void AWingOfMissionsForOneTargetIsOneAnswer()
    {
        var said = MissionTargetAnswer.Describe(Commander(Accept(1), Accept(2), Accept(3), Jump("Sol", 10)));

        Assert.Single(said.Split('\n'));
    }

    [Fact]
    public void AMassacreAndAHackHaveNoTargetToFind()
    {
        var massacre = """{ "timestamp":"3311-04-02T08:00:00Z", "event":"MissionAccepted", "Name":"Mission_Massacre", "TargetType":"$MissionUtil_FactionTag_Pirate;", "TargetFaction":"Bad Guys", "KillCount":10, "DestinationSystem":"Ngalinn", "MissionID":5 }""";
        var hack = """{ "timestamp":"3311-04-02T08:00:00Z", "event":"MissionAccepted", "Name":"Mission_HackMegaship", "Target":"$MissionUtil_FactionTag_Datalink;", "DestinationSystem":"Ngalinn", "MissionID":6 }""";

        Assert.Equal(
            "None of your missions has a named target to find.",
            MissionTargetAnswer.Describe(Commander(massacre, hack, Jump("Ngalinn", 20))));
    }

    [Fact]
    public void ASettlementMissionIsLeftOut()
    {
        var planetary = """{ "timestamp":"3311-04-02T08:00:00Z", "event":"MissionAccepted", "Name":"Mission_Assassinate_Planetary", "TargetType_Localised":"Known Terrorist", "Target":"Silverthorn", "DestinationSystem":"Limi", "DestinationSettlement":"Kent Landing", "MissionID":7 }""";

        Assert.Contains("None of your missions", MissionTargetAnswer.Describe(Commander(planetary)), StringComparison.Ordinal);
    }
}
