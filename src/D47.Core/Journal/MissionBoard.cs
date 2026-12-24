using System.Globalization;
using System.Text.RegularExpressions;
using D47.Core.Capabilities.Builtin;
using D47.Core.Persona;

namespace D47.Core.Journal;

/// <summary>How far a delivery has got, from <c>CargoDepot</c>.</summary>
public sealed record MissionCargo(int Collected, int Delivered, int Total);

/// <summary>One live mission. Everything but the id and name comes from its <c>MissionAccepted</c>.</summary>
/// <param name="Id">The journal's <c>MissionID</c>.</param>
/// <param name="Name">The internal name as written, such as <c>Mission_Courier</c>.</param>
public sealed partial record Mission(long Id, string Name)
{
    public string? LocalisedName { get; init; }

    public string? Faction { get; init; }

    /// <summary>The faction the mission is against, where it names one.</summary>
    public string? TargetFaction { get; init; }

    /// <summary>The named target to find, such as a wanted pirate; null where the mission names none.</summary>
    public string? Target { get; init; }

    /// <summary>The target's type as the journal writes it, a localisation key such as <c>$MissionUtil_FactionTag_PirateLord;</c>.</summary>
    public string? TargetType { get; init; }

    /// <summary>The target's type in words, from <c>TargetType_Localised</c>.</summary>
    public string? TargetTypeLocalised { get; init; }

    /// <summary>Whether the destination is a settlement on a surface rather than a station or a system.</summary>
    public bool AtSettlement { get; init; }

    /// <summary>The systems it goes to, in the journal's order: none where it names none, two for some sightseeing missions.</summary>
    public IReadOnlyList<string> DestinationSystems { get; init; } = [];

    /// <summary>The destination systems joined in words, such as "Alpha and Beta", or null; not a name to look up or plot.</summary>
    public string? DestinationSystemsSaid => DestinationSystems.Count == 0 ? null : MissionTypes.JoinAnd(DestinationSystems);

    /// <summary>The station, or the settlement for an on-foot mission.</summary>
    public string? DestinationStation { get; init; }

    /// <summary>The commodity's folded symbol, as <see cref="JournalJson.Symbol(string?)"/> gives it.</summary>
    public string? Commodity { get; init; }

    public string? CommodityLocalised { get; init; }

    public int? Count { get; init; }

    public int? PassengerCount { get; init; }

    public bool PassengerMission { get; init; }

    /// <summary>Whether the journal marks its passengers as wanted; their type does not tell.</summary>
    public bool PassengersWanted { get; init; }

    public long? Reward { get; init; }

    /// <summary>From the latest <c>Missions</c> snapshot where one has listed it, else from the accept.</summary>
    public DateTimeOffset? Expiry { get; init; }

    /// <summary>Whether a <c>MissionRedirected</c> has replaced the destination.</summary>
    public bool Redirected { get; init; }

    public MissionCargo? Cargo { get; init; }

    /// <summary>When it was accepted, or null where no accept has been read.</summary>
    public DateTimeOffset? AcceptedAt { get; init; }

    /// <summary>The station the Commander was docked at when they accepted it, or null where the journal did not show one.</summary>
    public StationPlace? IssuedAt { get; init; }

    /// <summary>
    /// Whether it carries passengers to see systems and back: it names systems and no station. A redirect to its
    /// hand-in ends that.
    /// </summary>
    public bool IsSightseeing =>
        PassengerMission && !Redirected && DestinationStation is null && DestinationSystems.Count > 0;

    /// <summary>Whether its <c>MissionAccepted</c> was read; without it only the name is known.</summary>
    public bool HasDetail => AcceptedAt is not null;

    public string Title => LocalisedName ?? Name;

    public string? Destination => (DestinationStation, DestinationSystemsSaid) switch
    {
        ({ } station, { } systems) => $"{station}, {systems}",
        (null, { } systems) => systems,
        ({ } station, null) => station,
        _ => null,
    };

    /// <summary>Whether <paramref name="system"/> is one of the destination systems.</summary>
    public bool IsBoundFor(string? system) =>
        system is not null && DestinationSystems.Contains(system, StringComparer.OrdinalIgnoreCase);

    /// <summary>The first destination system that is not <paramref name="here"/>, or the first where there is no other; null without one.</summary>
    public string? NextSystemFrom(string? here) =>
        DestinationSystems.FirstOrDefault(system => !string.Equals(system, here, StringComparison.OrdinalIgnoreCase))
        ?? DestinationSystems.FirstOrDefault();

    /// <summary>The system names in a journal destination field, which joins several with a separator token.</summary>
    internal static IReadOnlyList<string> SystemsIn(string? field) =>
        field is null ? [] : [.. SystemSeparator().Split(field).Where(name => !string.IsNullOrWhiteSpace(name))];

    [GeneratedRegex(@"\$MISSIONUTIL_MULTIPLE_\w*SEPARATOR;", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SystemSeparator();

    /// <summary>
    /// The mission a <c>MissionAccepted</c> or <c>MissionCompleted</c> describes, or null without a
    /// <c>MissionID</c>. <see cref="AcceptedAt"/> is the event's time.
    /// </summary>
    internal static Mission? Of(JournalEvent journalEvent)
    {
        if (journalEvent.Long("MissionID") is not { } id)
        {
            return null;
        }

        return new Mission(id, journalEvent.String("Name") ?? $"Mission {id}")
        {
            LocalisedName = Text(journalEvent.String("LocalisedName")),
            Faction = Text(journalEvent.String("Faction")),
            TargetFaction = Text(journalEvent.String("TargetFaction")),
            Target = Text(journalEvent.String("Target")),
            TargetType = Text(journalEvent.String("TargetType")),
            TargetTypeLocalised = Text(journalEvent.String("TargetType_Localised")),
            AtSettlement = Text(journalEvent.String("DestinationSettlement")) is not null,
            DestinationSystems = SystemsIn(journalEvent.String("DestinationSystem")),
            DestinationStation = Text(journalEvent.String("DestinationStation"))
                ?? Text(journalEvent.String("DestinationSettlement")),
            Commodity = JournalJson.Symbol(journalEvent.String("Commodity")),
            CommodityLocalised = Text(journalEvent.String("Commodity_Localised")),
            Count = journalEvent.Int("Count"),
            PassengerCount = journalEvent.Int("PassengerCount"),
            PassengerMission = journalEvent.Int("PassengerCount") is > 0,
            PassengersWanted = journalEvent.Bool("PassengerWanted"),
            Reward = journalEvent.Long("Reward"),
            Expiry = ParseExpiry(journalEvent.String("Expiry")),
            AcceptedAt = journalEvent.Timestamp,
        };
    }

    private static string? Text(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    private static DateTimeOffset? ParseExpiry(string? value) =>
        DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed)
            ? parsed
            : null;

    /// <summary>
    /// This detail under what a live entry with no accept has seen since: the live expiry, redirect and
    /// delivery progress are newer.
    /// </summary>
    internal Mission Under(Mission live) => this with
    {
        Expiry = live.Expiry ?? Expiry,
        PassengerMission = PassengerMission || live.PassengerMission,
        DestinationSystems = live.Redirected ? live.DestinationSystems : DestinationSystems,
        DestinationStation = live.Redirected ? live.DestinationStation : DestinationStation,
        Redirected = Redirected || live.Redirected,
        Cargo = live.Cargo ?? Cargo,
    };
}

/// <summary>The groups <see cref="MissionBoard.Ranked"/> orders by, in order.</summary>
public enum MissionBand { ExpiringSoon, HandInHere, Rest }

/// <summary>The known rewards summed; <paramref name="Partial"/> where some mission has none.</summary>
public readonly record struct MissionRewards(long Total, bool Partial);

/// <summary>
/// The Commander's live missions, keyed on <c>MissionID</c>. The <c>Missions</c> snapshot written
/// at login decides what is live; the accept, redirect and depot events supply the detail.
/// </summary>
public sealed record MissionBoard
{
    public static readonly MissionBoard Empty = new();

    public static readonly TimeSpan SoonWindow = TimeSpan.FromHours(1);

    public IReadOnlyList<Mission> Missions { get; init; } = [];

    /// <summary>
    /// Ids completed, failed or abandoned since the last snapshot, so a merge onto a board with no snapshot
    /// does not bring them back.
    /// </summary>
    public IReadOnlySet<long> Ended { get; init; } = new HashSet<long>();

    /// <summary>When a <c>Missions</c> snapshot was last folded, or null where none has been.</summary>
    public DateTimeOffset? SnapshotAt { get; init; }

    /// <summary>When any mission event was last folded.</summary>
    public DateTimeOffset? SeenAt { get; init; }

    public bool IsKnown => SeenAt is not null;

    /// <summary>The Commander's current visit to a system, for finding a mission target there.</summary>
    public SystemVisit Visit { get; init; } = SystemVisit.None;

    /// <summary>When a tourist beacon was last scanned in each system, by system name.</summary>
    public IReadOnlyDictionary<string, DateTimeOffset> BeaconScans { get; init; } =
        new Dictionary<string, DateTimeOffset>(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The systems a sightseeing mission has still to visit: those with no tourist beacon scanned since it was accepted,
    /// or every one where each has a scan, since a system can have several beacons.
    /// </summary>
    public IReadOnlyList<string> SightsLeft(Mission mission)
    {
        ArgumentNullException.ThrowIfNull(mission);

        if (!mission.IsSightseeing)
        {
            return [];
        }

        var left = mission.DestinationSystems
            .Where(system => !(BeaconScans.TryGetValue(system, out var scanned) && scanned >= mission.AcceptedAt))
            .ToList();

        return left.Count > 0 ? left : mission.DestinationSystems;
    }

    public Mission? For(long id) => Missions.FirstOrDefault(mission => mission.Id == id);

    /// <summary>The missions with an expiry, soonest first, then those without.</summary>
    public IReadOnlyList<Mission> BySoonest() =>
        [.. Missions.OrderBy(mission => mission.Expiry ?? DateTimeOffset.MaxValue).ThenBy(mission => mission.Id)];

    /// <summary>Expiring within the hour, then handed in where the Commander is docked, then the rest; soonest expiry first in each.</summary>
    public IReadOnlyList<Mission> Ranked(DateTimeOffset? now, JournalLocation location)
    {
        bool Expired(Mission mission) => now is { } clock && mission.Expiry <= clock;

        MissionBand Band(Mission mission) => BandOf(mission, now, location);

        return
        [
            .. Missions
                .OrderBy(Band)
                .ThenBy(mission => Band(mission) == MissionBand.Rest && Expired(mission))
                .ThenBy(mission => mission.Expiry ?? DateTimeOffset.MaxValue)
                .ThenBy(mission => mission.Id),
        ];
    }

    /// <summary>The band <see cref="Ranked"/> sorts the mission into.</summary>
    public static MissionBand BandOf(Mission mission, DateTimeOffset? now, JournalLocation location) =>
        now is { } clock && mission.Expiry is { } expiry && expiry > clock && expiry - clock <= SoonWindow
            ? MissionBand.ExpiringSoon
            : HandsInHere(mission, location) ? MissionBand.HandInHere : MissionBand.Rest;

    /// <summary>Whether the Commander is docked at the mission's destination station, whichever band it is in.</summary>
    public static bool HandsInHere(Mission mission, JournalLocation location) =>
        location.Docked
        && location.StationName is { Length: > 0 } station
        && string.Equals(mission.DestinationStation, station, StringComparison.OrdinalIgnoreCase);

    /// <summary>The sum of the known rewards, and whether any mission has none; null when no mission has a reward.</summary>
    public MissionRewards? Rewards()
    {
        var rewarded = Missions.Where(mission => mission.Reward is not null).ToList();

        return rewarded.Count == 0
            ? null
            : new MissionRewards(rewarded.Sum(mission => mission.Reward.GetValueOrDefault()), rewarded.Count < Missions.Count);
    }

    /// <summary>The live missions whose destination is the settlement, or whose target is its faction.</summary>
    public IReadOnlyList<Mission> Concerning(string? settlement, string? faction) =>
        [.. Missions.Where(mission =>
            settlement is { Length: > 0 } && string.Equals(mission.DestinationStation, settlement, StringComparison.OrdinalIgnoreCase)
            || faction is { Length: > 0 } && string.Equals(mission.TargetFaction, faction, StringComparison.OrdinalIgnoreCase))];

    public MissionBoard Apply(JournalEvent journalEvent) => journalEvent.InOperation
        ? ApplyMission(journalEvent)
        : ApplyMission(journalEvent) with { Visit = Visit.Apply(journalEvent), BeaconScans = Scanned(journalEvent) };

    private IReadOnlyDictionary<string, DateTimeOffset> Scanned(JournalEvent journalEvent) =>
        Visit.System is { Length: > 0 } system && GuardianCores.IsTouristBeaconScan(journalEvent)
            ? Latest(BeaconScans, [new(system, journalEvent.Timestamp)])
            : BeaconScans;

    private static Dictionary<string, DateTimeOffset> Latest(
        IReadOnlyDictionary<string, DateTimeOffset> scans,
        IEnumerable<KeyValuePair<string, DateTimeOffset>> others)
    {
        var latest = new Dictionary<string, DateTimeOffset>(scans, StringComparer.OrdinalIgnoreCase);

        foreach (var (system, at) in others)
        {
            latest[system] = latest.TryGetValue(system, out var known) && known > at ? known : at;
        }

        return latest;
    }

    private MissionBoard ApplyMission(JournalEvent journalEvent) => journalEvent.Kind switch
    {
        "MissionAccepted" => Accept(journalEvent),
        "MissionRedirected" => Change(journalEvent, mission => mission with
        {
            DestinationSystems = Mission.SystemsIn(journalEvent.String("NewDestinationSystem")),
            DestinationStation = Text(journalEvent.String("NewDestinationStation")),
            Redirected = true,
        }),
        "CargoDepot" => Change(journalEvent, mission => mission with
        {
            Cargo = new MissionCargo(
                journalEvent.Int("ItemsCollected") ?? mission.Cargo?.Collected ?? 0,
                journalEvent.Int("ItemsDelivered") ?? mission.Cargo?.Delivered ?? 0,
                journalEvent.Int("TotalItemsToDeliver") ?? mission.Cargo?.Total ?? 0),
            Commodity = mission.Commodity ?? JournalJson.Symbol(journalEvent.String("CargoType")),
        }),
        "MissionCompleted" or "MissionFailed" or "MissionAbandoned" => End(journalEvent),
        "Missions" => journalEvent.InOperation ? this : Snapshot(journalEvent),
        _ => this,
    };

    /// <summary>
    /// This board, recovered from older journals, under what the live journal has folded. Where the live
    /// board has a snapshot it decides what is live and this only fills in detail.
    /// </summary>
    public MissionBoard With(MissionBoard live)
    {
        ArgumentNullException.ThrowIfNull(live);

        var scans = Latest(BeaconScans, live.BeaconScans);

        if (!live.IsKnown)
        {
            return this with { Visit = live.Visit, BeaconScans = scans };
        }

        var merged = live.Missions
            .Select(mission => !mission.HasDetail && For(mission.Id) is { HasDetail: true } recovered
                ? recovered.Under(mission)
                : mission)
            .ToList();

        if (live.SnapshotAt is null)
        {
            merged.AddRange(Missions.Where(mission => live.For(mission.Id) is null && !live.Ended.Contains(mission.Id)));
        }

        return live with { Missions = merged, BeaconScans = scans };
    }

    private MissionBoard Accept(JournalEvent journalEvent)
    {
        if (Mission.Of(journalEvent) is not { } accepted)
        {
            return this;
        }

        var id = accepted.Id;
        accepted = accepted with { IssuedAt = Visit.Dock };

        return this with
        {
            Missions = [.. Missions.Where(mission => mission.Id != id), accepted],
            SeenAt = Later(journalEvent.Timestamp),
        };
    }

    /// <summary>Changes an entry already on the board; an event for a mission not on it adds nothing.</summary>
    private MissionBoard Change(JournalEvent journalEvent, Func<Mission, Mission> change)
    {
        if (journalEvent.Long("MissionID") is not { } id || For(id) is null)
        {
            return this;
        }

        return this with
        {
            Missions = [.. Missions.Select(mission => mission.Id == id ? change(mission) : mission)],
            SeenAt = Later(journalEvent.Timestamp),
        };
    }

    private MissionBoard End(JournalEvent journalEvent)
    {
        if (journalEvent.Long("MissionID") is not { } id)
        {
            return this;
        }

        return this with
        {
            Missions = [.. Missions.Where(mission => mission.Id != id)],
            Ended = new HashSet<long>(Ended) { id },
            SeenAt = Later(journalEvent.Timestamp),
        };
    }

    private MissionBoard Snapshot(JournalEvent journalEvent)
    {
        var live = new List<Mission>();

        foreach (var entry in journalEvent.Items("Active"))
        {
            if (entry.Long("MissionID") is not { } id)
            {
                continue;
            }

            var mission = For(id) ?? new Mission(id, entry.String("Name") ?? $"Mission {id}");

            live.Add(mission with
            {
                PassengerMission = mission.PassengerMission || entry.Bool("PassengerMission"),
                Expiry = entry.Long("Expires") is { } seconds
                    ? journalEvent.Timestamp.AddSeconds(seconds)
                    : mission.Expiry,
            });
        }

        return this with
        {
            Missions = live,
            Ended = new HashSet<long>(),
            SnapshotAt = journalEvent.Timestamp,
            SeenAt = Later(journalEvent.Timestamp),
        };
    }

    private DateTimeOffset Later(DateTimeOffset arrived) =>
        SeenAt is { } seen && seen > arrived ? seen : arrived;

    private static string? Text(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;
}
