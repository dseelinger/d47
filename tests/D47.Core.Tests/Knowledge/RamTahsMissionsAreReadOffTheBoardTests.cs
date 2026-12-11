using D47.Core.Journal;
using D47.Core.Knowledge;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Knowledge;

/// <summary>Which of Ram Tah's missions is live, from the names the journal writes (#2826).</summary>
public sealed class RamTahsMissionsAreReadOffTheBoardTests
{
    [Fact]
    public void TheAcceptedRuinsMissionIsLive()
    {
        var board = Board("""{ "timestamp":"2026-12-01T10:00:00Z", "event":"MissionAccepted", "Name":"Mission_TheDead", "MissionID":1 }""");

        Assert.Equal(new RamTahMissions(Ruins: true, Logs: false), RamTah.Live(board));
    }

    [Fact]
    public void TheRuinsMissionInTheLoginSnapshotIsLive()
    {
        var board = Board(
            """{ "timestamp":"2026-12-01T10:00:00Z", "event":"Missions", "Active":[ { "MissionID":1, "Name":"Mission_TheDead_name", "PassengerMission":false, "Expires":0 } ], "Failed":[], "Complete":[] }""");

        Assert.Equal(new RamTahMissions(Ruins: true, Logs: false), RamTah.Live(board));
    }

    [Theory]
    [InlineData("Mission_TheDead_002")]
    [InlineData("Mission_TheDead_002_name")]
    public void TheLogsMissionIsNotTakenForTheRuinsMission(string name)
    {
        Assert.Equal(new RamTahMissions(Ruins: false, Logs: true), RamTah.Live(Holding(name)));
    }

    [Fact]
    public void BothAreLiveTogether()
    {
        Assert.Equal(new RamTahMissions(Ruins: true, Logs: true), RamTah.Live(Holding("Mission_TheDead", "Mission_TheDead_002")));
    }

    [Fact]
    public void NeitherIsLiveOnAnEmptyBoardOrAmongOtherMissions()
    {
        Assert.Equal(default, RamTah.Live(MissionBoard.Empty));
        Assert.Equal(default, RamTah.Live(Holding("Mission_Courier", "Mission_Massacre")));
    }

    [Fact]
    public void AnAbandonedMissionIsNoLongerLive()
    {
        var board = Board(
            """{ "timestamp":"2026-12-01T10:00:00Z", "event":"MissionAccepted", "Name":"Mission_TheDead", "MissionID":1 }""",
            """{ "timestamp":"2026-12-02T10:00:00Z", "event":"MissionAbandoned", "Name":"Mission_TheDead_name", "MissionID":1 }""");

        Assert.Equal(default, RamTah.Live(board));
    }

    private static MissionBoard Holding(params string[] names) =>
        new() { Missions = [.. names.Select((name, index) => new Mission(index + 1, name))] };

    private static MissionBoard Board(params string[] lines) =>
        lines.Aggregate(MissionBoard.Empty, (board, line) =>
        {
            Assert.True(JournalEvent.TryParse(line, NullLogger.Instance, out var journalEvent));
            return board.Apply(journalEvent!);
        });
}
