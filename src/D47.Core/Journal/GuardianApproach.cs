using D47.Core.Knowledge;

namespace D47.Core.Journal;

/// <summary>A Guardian ruin or structure approached, from its <c>ApproachSettlement</c>.</summary>
public sealed record GuardianApproach(
    GuardianSiteKind Kind,
    long Address,
    string Body,
    string Name,
    double Latitude,
    double Longitude)
{
    /// <summary>Null for any other event, any other settlement, or an approach that names no position.</summary>
    public static GuardianApproach? From(JournalEvent journalEvent)
    {
        ArgumentNullException.ThrowIfNull(journalEvent);

        if (journalEvent.Kind != "ApproachSettlement"
            || journalEvent.String("Name") is not { } name
            || !name.StartsWith("$Ancient", StringComparison.Ordinal)
            || journalEvent.Long("SystemAddress") is not { } address
            || journalEvent.String("BodyName") is not { } body
            || journalEvent.Double("Latitude") is not { } latitude
            || journalEvent.Double("Longitude") is not { } longitude)
        {
            return null;
        }

        var kind = name.StartsWith("$Ancient:", StringComparison.Ordinal) ? GuardianSiteKind.Ruin : GuardianSiteKind.Structure;

        return new GuardianApproach(kind, address, body, name, latitude, longitude);
    }
}
