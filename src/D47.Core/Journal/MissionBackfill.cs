using System.Globalization;
using D47.Core.Persona;
using D47.Core.Storage;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace D47.Core.Journal;

/// <summary>
/// The live missions and their detail, recovered from journals d47 was not running for. The latest
/// <c>Missions</c> snapshot on disk says what is live; older files are searched newest-first for each live
/// mission's accept, and the search stops once every one is found.
/// </summary>
public static class MissionBackfill
{
    private static readonly JournalLineFilter Reads =
        JournalLineFilter.Events("CargoDepot", "NewCommander").OrPrefix("Mission");

    private static readonly JournalLineFilter Logins = JournalLineFilter.Events("Commander", "LoadGame");

    private static readonly JournalLineFilter Arrivals = JournalLineFilter.Events("Location", "FSDJump", "CarrierJump");

    private static readonly JournalLineFilter Docks = JournalLineFilter.Events("Docked", "Undocked");

    private static readonly JournalLineFilter Scans = JournalLineFilter.Events("DataScanned");

    /// <summary>One kept event and the Commander logged in when it was written, or null where the file has not said.</summary>
    private readonly record struct Kept(string? Commander, JournalEvent Event);

    public static IReadOnlyDictionary<string, MissionBoard> FromHistory(
        IFileSystem files,
        string directory,
        ILogger logger,
        CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(logger);

        if (files.FolderWritten(directory) is null)
        {
            logger.LogWarning("No journal folder at {Directory}", directory);
            return new Dictionary<string, MissionBoard>(StringComparer.Ordinal);
        }

        var journals = JournalFolder.Ordered(files, directory)
            .ToList();

        return FromHistory(
            journals,
            logger,
            path => JournalLines.Read(files, path, NullLogger.Instance, "missions", warnIfMissing: false),
            cancellation);
    }

    /// <summary>The same, over an explicit list oldest-first.</summary>
    /// <param name="read">Reads one file's lines, or returns null where it cannot be read.</param>
    public static IReadOnlyDictionary<string, MissionBoard> FromHistory(
        IReadOnlyList<string> files,
        ILogger logger,
        Func<string, IEnumerable<string>?> read,
        CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(read);

        // Newest first; folded oldest-first once the search ends.
        var kept = new List<IReadOnlyList<Kept>>();

        string? commander = null;
        HashSet<long>? wanted = null;
        var live = 0;
        var opened = 0;

        for (var i = files.Count - 1; i >= 0 && wanted is not { Count: 0 }; i--)
        {
            cancellation.ThrowIfCancellationRequested();

            if (read(files[i]) is not { } lines)
            {
                continue;
            }

            if (wanted is null)
            {
                // Down to and including the file holding the latest snapshot, every mission event is kept.
                if (Parse(lines, _ => true, _ => true, out var snapshot, out var fid) is not { } events)
                {
                    continue;
                }

                opened++;
                kept.Add(events);

                if (snapshot is null)
                {
                    continue;
                }

                commander = fid;

                var accepted = kept
                    .SelectMany(file => file)
                    .Select(entry => entry.Event)
                    .Where(journalEvent => journalEvent.Kind == "MissionAccepted")
                    .Select(journalEvent => journalEvent.Long("MissionID"))
                    .ToHashSet();

                var ids = snapshot.Items("Active").Select(entry => entry.Long("MissionID")).OfType<long>().ToList();
                live = ids.Count;
                wanted = [.. ids.Where(id => !accepted.Contains(id))];

                continue;
            }

            var looking = wanted;

            // Each line is searched as text before it is parsed, since most lines name none of the missions.
            if (Parse(
                    lines,
                    line => looking.Any(id => JournalText.MentionsValue(line, "\"MissionID", id)),
                    journalEvent => journalEvent.Long("MissionID") is { } id && looking.Contains(id),
                    out _,
                    out _) is not { } found)
            {
                continue;
            }

            opened++;
            kept.Add(found);

            foreach (var (_, journalEvent) in found)
            {
                if (journalEvent.Kind == "MissionAccepted" && journalEvent.Long("MissionID") is { } id)
                {
                    _ = wanted.Remove(id);
                }
            }
        }

        var boards = new Dictionary<string, MissionBoard>(StringComparer.Ordinal);

        if (commander is null)
        {
            logger.LogInformation("No Missions snapshot with a Commander in {Files} journal files", opened);
            return boards;
        }

        var board = MissionBoard.Empty;

        for (var i = kept.Count - 1; i >= 0; i--)
        {
            foreach (var (by, journalEvent) in kept[i])
            {
                if (by is not null && by != commander && GuardianCores.IsTouristBeaconScan(journalEvent))
                {
                    continue;
                }

                if (journalEvent.Kind == "NewCommander")
                {
                    if (journalEvent.String("FID") == commander)
                    {
                        board = MissionBoard.Empty;
                    }

                    continue;
                }

                board = board.Apply(journalEvent);
            }
        }

        logger.LogInformation(
            "Missions recovered from {Files} journal files for {Commander}: {Live} live, {Missing} with no accept on disk",
            opened,
            commander,
            live,
            wanted?.Count ?? 0);

        // The live journal supplies the visit.
        boards[commander] = board with { Visit = SystemVisit.None };
        return boards;
    }

    /// <summary>
    /// The mission events in one file whose line passes <paramref name="mentions"/> and whose event passes
    /// <paramref name="keep"/>, and its tourist beacon scans, with the file's last snapshot and the Commander logged in
    /// before it; null where the file cannot be read to its end. The events that say where the Commander is come before
    /// each accept and scan, and at the end of the file.
    /// </summary>
    private static List<Kept>? Parse(
        IEnumerable<string> lines,
        Func<string, bool> mentions,
        Func<JournalEvent, bool> keep,
        out JournalEvent? snapshot,
        out string? commander)
    {
        var events = new List<Kept>();
        string? current = null;

        // Kept as text and parsed only when an event needs them, since most are superseded first.
        string? arrival = null;
        string? dock = null;

        void Place()
        {
            foreach (var line in (string?[])[arrival, dock])
            {
                if (line is not null && JournalEvent.TryParse(line, NullLogger.Instance, out var placed) && placed is not null)
                {
                    events.Add(new Kept(current, placed));
                }
            }

            arrival = null;
            dock = null;
        }

        snapshot = null;
        commander = null;

        try
        {
            foreach (var raw in lines)
            {
                var line = raw.Trim();

                // Tested as text first, since most lines are none of these.
                if (Arrivals.Matches(line))
                {
                    arrival = line;
                    dock = null;
                    continue;
                }

                if (Docks.Matches(line))
                {
                    dock = line;
                    continue;
                }

                if (!Logins.Matches(line) && !Scans.Matches(line) && !(Reads.Matches(line) && mentions(line)))
                {
                    continue;
                }

                if (!JournalEvent.TryParse(line, NullLogger.Instance, out var journalEvent) || journalEvent is null)
                {
                    continue;
                }

                if (journalEvent.Kind is "Commander" or "LoadGame" && journalEvent.String("FID") is { Length: > 0 } fid)
                {
                    current = fid;
                    continue;
                }

                if (GuardianCores.IsTouristBeaconScan(journalEvent))
                {
                    Place();
                    events.Add(new Kept(current, journalEvent));
                    continue;
                }

                if (journalEvent.Kind is not ("MissionAccepted" or "MissionRedirected" or "CargoDepot"
                    or "MissionCompleted" or "MissionFailed" or "MissionAbandoned" or "Missions" or "NewCommander"))
                {
                    continue;
                }

                if (journalEvent.Kind == "Missions")
                {
                    snapshot = journalEvent;
                    commander = current;
                }

                if (keep(journalEvent))
                {
                    if (journalEvent.Kind == "MissionAccepted")
                    {
                        Place();
                    }

                    events.Add(new Kept(current, journalEvent));
                }
            }

            Place();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            snapshot = null;
            commander = null;
            return null;
        }

        return events;
    }
}
