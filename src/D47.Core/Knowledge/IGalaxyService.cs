using D47.Core.Journal;

namespace D47.Core.Knowledge;

/// <summary>One system, cut down to what can be said out loud.</summary>
public sealed record SystemSummary
{
    public required string Name { get; init; }

    /// <summary>The system's id64 — what the journal writes as <c>SystemAddress</c>.</summary>
    public long? SystemAddress { get; init; }

    /// <summary>Light years from the query's reference system, when there was one.</summary>
    public double? Distance { get; init; }

    public StarPosition? Position { get; init; }

    public string? Allegiance { get; init; }

    public string? Government { get; init; }

    public string? PrimaryEconomy { get; init; }

    public string? SecondaryEconomy { get; init; }

    /// <summary>The codex region by name, in the service's spelling.</summary>
    public string? Region { get; init; }

    public string? Security { get; init; }

    public long? Population { get; init; }

    public bool NeedsPermit { get; init; }

    /// <summary>Whether the service knows the system's permit; null where it does not say.</summary>
    public bool? KnownPermit { get; init; }

    public bool? IsColonised { get; init; }

    public bool? IsBeingColonised { get; init; }

    public int? BodyCount { get; init; }

    /// <summary>What scanning every body is worth, as the service estimates it.</summary>
    public long? ScanValue { get; init; }

    public long? MappingValue { get; init; }

    public long? LandmarkValue { get; init; }

    /// <summary>Light years to the nearest populated system; null where the service gives none.</summary>
    public double? NearestPopulatedDistance { get; init; }

    public long? NearestPopulatedAddress { get; init; }

    public IReadOnlyList<SynthesisRecipe> SynthesisRecipes { get; init; } = [];

    public string? ThargoidWarState { get; init; }

    public string? ThargoidWarSuccessState { get; init; }

    public string? ThargoidWarFailureState { get; init; }

    /// <summary>How many stations the service knows about.</summary>
    public int? StationCount { get; init; }

    public string? ControllingFaction { get; init; }

    public string? ControllingFactionState { get; init; }

    /// <summary>The Powerplay power controlling the system, as last reported.</summary>
    public string? ControllingPower { get; init; }

    public string? PowerState { get; init; }

    /// <summary>Progress towards the next control state, as a fraction of 1.</summary>
    public double? PowerControlProgress { get; init; }

    public long? Reinforcement { get; init; }

    public long? Undermining { get; init; }

    /// <summary>Every Power present, the controlling one included.</summary>
    public IReadOnlyList<string> Powers { get; init; } = [];

    /// <summary>The Powers acquiring the system and how far each has got, as last reported.</summary>
    public IReadOnlyList<PowerConflict> Acquiring { get; init; } = [];

    /// <summary>The system's stations, as last reported; carriers and construction sites included.</summary>
    public IReadOnlyList<StationSummary> Stations { get; init; } = [];

    /// <summary>The system's bodies as the search lists them: stars and planets with scan values and landmark counts.</summary>
    public IReadOnlyList<BodySummary> Bodies { get; init; } = [];

    /// <summary>The minor factions present, as last reported.</summary>
    public IReadOnlyList<FactionPresence> Factions { get; init; } = [];

    /// <summary>Whether any faction present has a War or Civil War, active or pending, as last reported.</summary>
    public bool AtWar { get; init; }

    /// <summary>When the service last had a report of this system.</summary>
    public DateTimeOffset? ReportedAt { get; init; }
}

/// <summary>A Power acquiring a system, and its progress as a fraction of 1.</summary>
public sealed record PowerConflict(string Power, double Progress);

/// <summary>How an acquisition's progress is written.</summary>
public static class PowerConflicts
{
    public static string Percent(double progress) =>
        $"{(progress * 100).ToString("0", System.Globalization.CultureInfo.InvariantCulture)}%";
}

/// <summary>A minor faction present in a system, and its influence there as a fraction of 1.</summary>
public sealed record FactionPresence(string Name, double? Influence)
{
    /// <summary>The one state the service reports for it, which may be one of several active.</summary>
    public string? State { get; init; }

    public string? Government { get; init; }

    public string? Allegiance { get; init; }

    public IReadOnlyList<string> ActiveStates { get; init; } = [];

    public IReadOnlyList<string> PendingStates { get; init; } = [];

    public IReadOnlyList<string> RecoveringStates { get; init; } = [];

    /// <summary>Whether <see cref="ActiveStates"/> lists <paramref name="state"/>, which is what confirms it.</summary>
    public bool Confirms(string state) => ActiveStates.Contains(state, StringComparer.OrdinalIgnoreCase);

    /// <summary>The controlling faction's entry in <paramref name="system"/>, or null where either is not reported.</summary>
    public static FactionPresence? Controlling(SystemSummary system) =>
        system.ControllingFaction is { } controlling
            ? system.Factions.FirstOrDefault(faction => string.Equals(faction.Name, controlling, StringComparison.OrdinalIgnoreCase))
            : null;
}

/// <summary>What a galaxy search produced, and how much of it was left behind.</summary>
/// <param name="Reference">
/// The system distances were measured from, as the service resolved it.
/// </param>
/// <param name="Total">How many matched in total, or how many were found so far when <see cref="Uncounted"/>.</param>
public sealed record GalaxySearchResult(
    string? Reference,
    int Total,
    IReadOnlyList<SystemSummary> Systems)
{
    /// <summary>Whether the service has rows past the ones this answer used.</summary>
    public bool More { get; init; }

    /// <summary>Whether <see cref="Total"/> counts only the systems kept, because rows were checked after the service counted them.</summary>
    public bool Uncounted { get; init; }

    /// <summary>
    /// How many matches were checked, when the limit on requests was reached before the page was full; null otherwise.
    /// </summary>
    public int? CheckedOnly { get; init; }
}

/// <summary>A body with reported biology.</summary>
/// <param name="BodyId">The journal's <c>BodyID</c>.</param>
/// <param name="LandmarkValue">What its species are worth together, in credits.</param>
public sealed record SurveyedBody(
    string Name,
    int BodyId,
    long LandmarkValue,
    IReadOnlyList<ExobiologySpecies> Species);

/// <summary>The bodies in one system whose biology has been reported, with their species.</summary>
public sealed record SystemBiology(long SystemAddress, IReadOnlyList<SurveyedBody> Bodies);

/// <summary>The seam to whatever knows about the galaxy.</summary>
public interface IGalaxyService
{
    /// <summary>Runs a validated search.</summary>
    Task<GalaxySearchResult> SearchAsync(GalaxyQuery query, CancellationToken cancellationToken);

    /// <summary>
    /// The straight-line distance between two systems, in light years, computed from their coordinates
    /// rather than asked for — the service returns positions, and the arithmetic is ours so that "how
    /// far" has the same answer wherever it is asked from.
    /// </summary>
    Task<double?> DistanceAsync(string from, string to, CancellationToken cancellationToken);

    /// <summary>A system's position, found by name, or null where the service does not know it.</summary>
    Task<StarPosition?> PositionAsync(string system, CancellationToken cancellationToken) =>
        Task.FromResult<StarPosition?>(null);

    /// <summary>Stations selling a named module or ship, nearest first (Phase 14, "Find Nearest").</summary>
    Task<StationSearchResult> FindStationsAsync(StationQuery query, CancellationToken cancellationToken);

    /// <summary>
    /// The stations near a system that sell any of the items, nearest first, each with the items it sells.
    /// Fleet carriers are left out. Stock reported longer ago than <paramref name="maxReportAgeHours"/> is
    /// left out; null means any age.
    /// </summary>
    Task<IReadOnlyList<OutfitterStation>> FindOutfittersAsync(
        IReadOnlyList<OutfittingItem> items,
        string referenceSystem,
        double maxDistance,
        PadSize? minPad,
        int? maxReportAgeHours,
        CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<OutfitterStation>>([]);

    /// <summary>The second reading of a station's shipyard that checks ship answers; null where there is none.</summary>
    IShipyardStock? ShipyardStock => null;

    /// <summary>
    /// Bodies matching some criteria, nearest first — the body and signal half of "Find Nearest".
    /// </summary>
    Task<BodySearchResult> FindBodiesAsync(BodyQuery query, CancellationToken cancellationToken);

    /// <summary>
    /// Every system within claim range of a reference, least populated first (Phase 18, "Find somewhere
    /// worth colonising").
    /// </summary>
    Task<ColonisationScan> ScanForColonisationAsync(ColonisationQuery query, CancellationToken cancellationToken);

    /// <summary>One page of the systems in a sphere; <see cref="ColonisationScan.Total"/> counts every page.</summary>
    Task<ColonisationScan> ScanSphereAsync(SystemSphere sphere, CancellationToken cancellationToken);

    /// <summary>The reported biology in a system, by id64. Empty when the service does not know the system.</summary>
    Task<SystemBiology> SystemBiologyAsync(long systemAddress, CancellationToken cancellationToken);

    /// <summary>Every body in a system, by id64. Empty when the service does not know the system.</summary>
    Task<IReadOnlyList<BodySummary>> SystemBodiesAsync(long systemAddress, CancellationToken cancellationToken);

    /// <summary>The nearest systems whose factions match a mission type's states or governments, with their stations.</summary>
    Task<MissionStationScan> FindMissionStationsAsync(MissionStationQuery query, CancellationToken cancellationToken);

    /// <summary>
    /// Every system a minor faction is present in, by its exact name. It can take several large requests, so
    /// await it from the pool and never on the tick thread. A report is held for an hour unless <paramref name="refresh"/> is set; <paramref name="progress"/> hears each page as it is read.
    /// </summary>
    Task<FactionReport> FactionAsync(string faction, CancellationToken cancellationToken, bool refresh = false, IProgress<FactionProgress>? progress = null);
}

/// <summary>The service could not answer.</summary>
public class GalaxyUnavailableException(string message) : Exception(message);

/// <summary>The market index has no commodity of the name asked for.</summary>
public sealed class UnknownCommodityException(string message) : GalaxyUnavailableException(message);
