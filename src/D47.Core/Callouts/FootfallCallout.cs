using D47.Core.Journal;

namespace D47.Core.Callouts;

/// <summary>The first footfall on a body, marked in its scan by "Keep each body's scan in game state" (#202).</summary>
public sealed class FootfallCallout : ICallout
{
    /// <summary>Every first-footfall key starts with this.</summary>
    public const string KeyPrefix = "footfall.";

    public string Id => "footfall";

    public IEnumerable<Announcement> Examine(CalloutContext context)
    {
        if (context.IsPriming || context.State is not { } state)
        {
            yield break;
        }

        foreach (var journalEvent in context.Events)
        {
            if (journalEvent.Kind != "Disembark"
                || journalEvent.Long("SystemAddress") is not { } systemAddress
                || journalEvent.Int("BodyID") is not { } bodyId
                || state.Scans.For(systemAddress, bodyId) is not { } scan
                || scan.FootfallTakenAt != journalEvent.Timestamp)
            {
                continue;
            }

            yield return new Announcement(
                $"{KeyPrefix}{systemAddress}.{bodyId}",
                "Congratulations. You are the first human to set foot on this body.");
        }
    }
}
