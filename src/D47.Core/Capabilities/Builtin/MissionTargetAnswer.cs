using System.Globalization;
using D47.Core.Journal;

namespace D47.Core.Capabilities.Builtin;

/// <summary>Where the target of each named-target mission is, and the next step toward finding it.</summary>
internal static class MissionTargetAnswer
{
    private const int MaxNamed = 3;

    public static string Describe(CommanderGameState? state)
    {
        var board = state?.Missions;

        var targets = (board?.Missions ?? [])
            .Where(Names)
            .GroupBy(mission => (mission.Target!, mission.DestinationSystemsSaid), TargetKey.Comparer)
            .Select(group => group.First())
            .ToList();

        if (board is null || state is null || targets.Count == 0)
        {
            return "None of your missions has a named target to find.";
        }

        var lines = targets.Take(MaxNamed).Select(mission => Line(mission, state.Location, board.Visit)).ToList();

        if (targets.Count > MaxNamed)
        {
            lines.Add($"And {(targets.Count - MaxNamed).ToString(CultureInfo.InvariantCulture)} more.");
        }

        return string.Join('\n', lines);
    }

    private static bool Names(Mission mission) =>
        mission.Target is { Length: > 0 } target
        && !target.StartsWith('$')
        && mission.DestinationSystems.Count > 0
        && !mission.AtSettlement;

    private static string Line(Mission mission, JournalLocation location, SystemVisit visit)
    {
        var bound = mission.IsBoundFor(location.StarSystem);
        var system = bound ? location.StarSystem! : mission.NextSystemFrom(location.StarSystem)!;
        var who = mission.TargetTypeLocalised is { } type ? $"{type} {mission.Target}" : $"Target {mission.Target}";
        var said = $"{who} is in {mission.DestinationSystemsSaid}.";

        if (!bound)
        {
            return location.StarSystem is { } here
                ? $"{said} We are in {here}: go to {system} first."
                : $"{said} Go there first.";
        }

        said += $" We are in {system}.";

        if (!visit.Is(system) || !visit.BeaconScanned)
        {
            return $"{said} The nav beacon here has not been scanned this visit: scan it first.";
        }

        return visit.TargetSignalSeen
            ? $"{said} The nav beacon is scanned and a mission target signal has shown this visit. It is in the contacts list as \"Target\"."
            : $"{said} The nav beacon is scanned, but no mission target signal has shown yet. If none does, the mission can be abandoned from the board.";
    }

    private sealed class TargetKey : IEqualityComparer<(string Target, string? System)>
    {
        public static readonly TargetKey Comparer = new();

        public bool Equals((string Target, string? System) x, (string Target, string? System) y) =>
            string.Equals(x.Target, y.Target, StringComparison.OrdinalIgnoreCase)
            && string.Equals(x.System, y.System, StringComparison.OrdinalIgnoreCase);

        public int GetHashCode((string Target, string? System) key) =>
            HashCode.Combine(key.Target.ToUpperInvariant(), key.System?.ToUpperInvariant());
    }
}
