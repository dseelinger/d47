using System.Globalization;
using D47.Core.Knowledge;

namespace D47.Core.Powerplay;

/// <summary>What an Unoccupied system's conflict progress gives at the cycle end.</summary>
public enum ConflictOutcome
{
    /// <summary>No Power is at 1.0, so the system stays Unoccupied and progress carries over.</summary>
    StaysUnoccupied,

    /// <summary>One Power is at 1.0 or more and the leader takes the system as Exploited.</summary>
    TakenByLeader,

    /// <summary>Two or more Powers are at 1.0 or more, or the top figure is tied.</summary>
    Unknown,
}

/// <summary>The leader and runner-up of a system's conflict progress, and the outcome at the cycle end at those figures.</summary>
/// <param name="Leader">The Power with the highest figure; the first by name when the top is tied.</param>
/// <param name="Tied">Whether another Power has the leader's figure.</param>
public sealed record ConflictOutlook(string Leader, double LeaderProgress, string? RunnerUp, double RunnerUpProgress, bool Tied, ConflictOutcome Outcome);

/// <summary>Reads conflict progress, one figure per Power, as a fraction of 1.</summary>
public static class PowerConflictOutlook
{
    /// <summary>Null when there is no figure.</summary>
    public static ConflictOutlook? Of(IEnumerable<PowerConflict> conflicts)
    {
        ArgumentNullException.ThrowIfNull(conflicts);

        var ranked = conflicts
            .Where(c => !string.IsNullOrWhiteSpace(c.Power) && !double.IsNaN(c.Progress) && !double.IsInfinity(c.Progress))
            .GroupBy(c => c.Power, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.OrderByDescending(c => c.Progress).First())
            .OrderByDescending(c => c.Progress)
            .ThenBy(c => c.Power, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (ranked.Count == 0)
        {
            return null;
        }

        var leader = ranked[0];
        var runner = ranked.Count > 1 ? ranked[1] : null;
        var tied = runner is not null && runner.Progress == leader.Progress;
        var atOne = ranked.Count(c => c.Progress >= 1);
        var outcome = tied || atOne >= 2 ? ConflictOutcome.Unknown : atOne == 1 ? ConflictOutcome.TakenByLeader : ConflictOutcome.StaysUnoccupied;

        return new ConflictOutlook(leader.Power, leader.Progress, runner?.Power, runner?.Progress ?? 0, tied, outcome);
    }

    /// <summary>A whole percentage rounded down; a figure past 1.0 is written as it is.</summary>
    public static string Percent(double progress) =>
        $"{Math.Floor(progress * 100 + 1e-9).ToString("0", CultureInfo.InvariantCulture)}%";

    /// <summary>The cycle-end sentence, or an empty string when the outcome is unknown.</summary>
    /// <param name="leaderIsSubject">Say "takes it" without the tier, for a rival named in the sentence before.</param>
    /// <param name="carries">Add that the progress carries into the next cycle when the system stays Unoccupied.</param>
    public static string CycleEnd(ConflictOutlook outlook, bool leaderIsSubject, bool carries)
    {
        ArgumentNullException.ThrowIfNull(outlook);

        return outlook.Outcome switch
        {
            ConflictOutcome.TakenByLeader => leaderIsSubject
                ? $"At these figures {outlook.Leader} takes it at the cycle end."
                : $"At these figures {outlook.Leader} takes it as {PowerplayTiers.Exploited} at the cycle end.",
            ConflictOutcome.StaysUnoccupied => carries
                ? $"At these figures it stays {PowerplayTiers.Unoccupied} at the cycle end, and the progress carries into the next cycle."
                : $"At these figures it stays {PowerplayTiers.Unoccupied} at the cycle end.",
            _ => string.Empty,
        };
    }
}
