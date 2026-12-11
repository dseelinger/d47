using System.Globalization;
using D47.Core.Capabilities;
using D47.Core.Journal;
using D47.Core.Knowledge;

namespace D47.Core.Callouts;

/// <summary>
/// Marks the Guardian ruins log an obelisk scan gave, from the items in the SRV and the pattern material collected
/// with the scan, or names the logs it could be.
/// </summary>
public sealed class GuardianLogCallout(GuardianLogStore store) : ICallout
{
    private const string Beacon = "$Datascan_AncientPylon;";

    /// <summary>How long after the scan its material may be stamped.</summary>
    private static readonly TimeSpan MaterialWait = TimeSpan.FromSeconds(5);

    private Scan? _pending;

    public string Id => "guardian-log";

    public IEnumerable<Announcement> Examine(CalloutContext context)
    {
        // A replayed scan would be matched against what the SRV holds now.
        if (context.IsPriming)
        {
            _pending = null;
            return [];
        }

        var said = new List<Announcement>();

        foreach (var journalEvent in context.Events)
        {
            if (journalEvent.StartsSession || journalEvent.Timestamp - _pending?.At > MaterialWait)
            {
                Resolve(null, said);
            }

            if (journalEvent.Kind == "DataScanned" && journalEvent.Raw.String("Type") != Beacon)
            {
                Resolve(null, said);
                _pending = ScanFrom(journalEvent, context);
            }
            else if (journalEvent.Kind == "MaterialCollected" && CategoryOf(journalEvent.String("Name")) is { } category)
            {
                Resolve(category, said);
            }
        }

        // No later journal event need come, so the tick's time ends the wait too.
        if (context.Now - _pending?.SeenAt >= MaterialWait)
        {
            Resolve(null, said);
        }

        return said;
    }

    /// <summary>The scan as it stood when read, or null where it was not from the SRV at a ruin in the table.</summary>
    private static Scan? ScanFrom(JournalEvent scanned, CalloutContext context)
    {
        if (context.State is not { Hold: { IsShip: false } hold } state
            || state.Identity.FrontierId is not { Length: > 0 } frontierId
            || state.Location.SystemAddress is not { } address
            || context.Status is not { BodyName: { } body, Latitude: { } latitude, Longitude: { } longitude } status
            || GuardianLogs.RuinNear(address, body, latitude, longitude, status.PlanetRadius) is not { } site)
        {
            return null;
        }

        return new Scan(frontierId, site, hold.Items, scanned.Timestamp, context.Now);
    }

    private void Resolve(string? category, List<Announcement> said)
    {
        if (_pending is not { } scan)
        {
            return;
        }

        _pending = null;

        var candidates = GuardianLogs.Candidates(scan.Site, scan.Items, category);

        if (candidates.Count == 0)
        {
            return;
        }

        string text;

        if (candidates.Count == 1)
        {
            var name = GuardianLogName.Of(candidates[0]);
            var changed = !store.Decoded(scan.FrontierId).Contains(name);

            text = store.MarkSoon(scan.FrontierId, name)
                ? GuardianLogs.Marked(name, decoded: true, changed, store.Decoded(scan.FrontierId))
                : "I could not save the Guardian log record, so nothing has changed.";
        }
        else
        {
            var names = candidates
                .Select(log => string.Create(CultureInfo.InvariantCulture, $"{log.Category} {log.Number}"))
                .ToList();

            text = $"That scan fits more than one ruins log: {SpokenList.Names(names)}. "
                + "Say which you decoded and I will mark it.";
        }

        said.Add(new Announcement(string.Create(CultureInfo.InvariantCulture, $"{Id}.{scan.At.UtcTicks}"), text));
    }

    private static string? CategoryOf(string? material) => JournalJson.Symbol(material) switch
    {
        "ancientbiologicaldata" => "Biology",
        "ancientculturaldata" => "Culture",
        "ancienthistoricaldata" => "History",
        "ancientlanguagedata" => "Language",
        "ancienttechnologicaldata" => "Technology",
        _ => null,
    };

    private sealed record Scan(
        string FrontierId,
        GuardianLogSite Site,
        IReadOnlyList<CargoItem> Items,
        DateTimeOffset At,
        DateTimeOffset SeenAt);
}
