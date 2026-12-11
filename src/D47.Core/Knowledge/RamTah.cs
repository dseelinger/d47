using D47.Core.Journal;

namespace D47.Core.Knowledge;

/// <summary>Which of Ram Tah's two decoding missions the Commander has.</summary>
public readonly record struct RamTahMissions(bool Ruins, bool Logs)
{
    /// <summary>The kind of site the one live mission is for, or null where both or neither are live.</summary>
    public GuardianSiteKind? Only => (Ruins, Logs) switch
    {
        (true, false) => GuardianSiteKind.Ruin,
        (false, true) => GuardianSiteKind.Structure,
        _ => null,
    };
}

/// <summary>Ram Tah's two missions to decode Guardian logs, read off the mission board.</summary>
public static class RamTah
{
    private const string RuinsMission = "Mission_TheDead";

    /// <summary>Also starts with <see cref="RuinsMission"/>.</summary>
    private const string LogsMission = "Mission_TheDead_002";

    public static RamTahMissions Live(MissionBoard board)
    {
        ArgumentNullException.ThrowIfNull(board);

        var logs = board.Missions.Any(mission => IsLogs(mission.Name));
        var ruins = board.Missions.Any(mission =>
            mission.Name.StartsWith(RuinsMission, StringComparison.OrdinalIgnoreCase) && !IsLogs(mission.Name));

        return new RamTahMissions(ruins, logs);
    }

    private static bool IsLogs(string name) => name.StartsWith(LogsMission, StringComparison.OrdinalIgnoreCase);
}
