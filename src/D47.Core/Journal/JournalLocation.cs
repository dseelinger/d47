namespace D47.Core.Journal;

/// <summary>What the Commander is doing with themselves, as far as the journal reveals it.</summary>
public enum FlightMode
{
    Unknown,

    /// <summary>Normal space, under thrusters.</summary>
    Normal,

    Supercruise,

    /// <summary>Between systems.</summary>
    Hyperspace,

    Docked,

    /// <summary>Ship on a surface.</summary>
    Landed,

    /// <summary>Out of the ship — on a planet, in a station, or in an SRV.</summary>
    OnFoot,
}

/// <summary>A read-only list that compares by its items, so records holding one compare by value.</summary>
public sealed class EquatableList<T>(IEnumerable<T> items) : IReadOnlyList<T>, IEquatable<EquatableList<T>>
{
    public static readonly EquatableList<T> Empty = new([]);

    private readonly T[] _items = [.. items];

    public int Count => _items.Length;

    public T this[int index] => _items[index];

    public IEnumerator<T> GetEnumerator() => ((IEnumerable<T>)_items).GetEnumerator();

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => _items.GetEnumerator();

    public bool Equals(EquatableList<T>? other) => other is not null && _items.AsSpan().SequenceEqual(other._items);

    public override bool Equals(object? obj) => obj is EquatableList<T> other && Equals(other);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var item in _items) hash.Add(item);
        return hash.ToHashCode();
    }
}

/// <summary>One Power's conflict progress in an unoccupied system, as written.</summary>
public sealed record PowerConflictProgress(string Power, double Progress);

/// <summary>Where a Commander is and what they are doing there (Phase 7, "Know your location").</summary>
public sealed record JournalLocation(string? StarSystem, string? Body, bool Docked, string? StationName)
{
    public static readonly JournalLocation Unknown = new(null, null, false, null);

    /// <summary>Frontier's own id for the system, from the event that stated where the Commander is.</summary>
    public long? SystemAddress { get; init; }

    /// <summary>
    /// The <c>MarketID</c> of the station the Commander is docked at, and null when they are not (Phase
    /// 47).
    /// </summary>
    public long? MarketId { get; init; }

    /// <summary>
    /// The <c>BodyID</c> of the body being approached, orbited, landed on or left, null between bodies.
    /// </summary>
    public int? BodyId { get; init; }

    /// <summary>
    /// Where the system is, in light years on Frontier's axes (Phase 28, "Where every engineer is").
    /// </summary>
    public StarPosition? StarPos { get; init; }

    /// <summary>Planet, star, station — as Elite words it, so d47 never invents a classification.</summary>
    public string? BodyType { get; init; }

    /// <summary>Coriolis, Outpost, FleetCarrier and so on.</summary>
    public string? StationType { get; init; }

    /// <summary>
    /// The superpower the docked station answers to — <c>Empire</c>, <c>Federation</c>, <c>Alliance</c>
    /// — or null, which most stations are (#68).
    /// </summary>
    public string? StationAllegiance { get; init; }

    public FlightMode Mode { get; init; } = FlightMode.Unknown;

    /// <summary>
    /// Where the jump now under way is going, from StartJump; null outside a hyperspace crossing. Not
    /// the route's next hop — Elite targets the hop after this one while the ship is still in the
    /// tunnel, so route questions are answered from <see cref="NavRoute"/> instead.
    /// </summary>
    public string? JumpDestination { get; init; }

    /// <summary>That system's star class, which is what decides whether it can be scooped.</summary>
    public string? JumpDestinationStarClass { get; init; }

    /// <summary>
    /// The class of the star the Commander is at now (Phase 18, "Read a system name" — a variant's
    /// colour follows the star, and the variant is what sets an organic's price).
    /// </summary>
    public string? StarClass { get; init; }

    /// <summary>
    /// Fuel in the main tank as of the last event that reported it — FSDJump and FuelScoop both do.
    /// </summary>
    public double? FuelMain { get; init; }

    /// <summary>The Power controlling this system, or null where nobody does (Phase 15).</summary>
    public string? ControllingPower { get; init; }

    /// <summary>The system's Powerplay state (Unoccupied, Exploited, Fortified, Stronghold), or null where the journal gives none.</summary>
    public string? PowerplayState { get; init; }

    /// <summary>Control score added by reinforcement this cycle, or null where the journal gives none.</summary>
    public long? PowerplayStateReinforcement { get; init; }

    /// <summary>Control score added by undermining this cycle, or null where the journal gives none.</summary>
    public long? PowerplayStateUndermining { get; init; }

    /// <summary>The Powers present in the system, empty where the journal names none.</summary>
    public EquatableList<string> Powers { get; init; } = EquatableList<string>.Empty;

    /// <summary>Control progress in a controlled system as written, not clamped, or null where the journal gives none.</summary>
    public double? PowerplayStateControlProgress { get; init; }

    /// <summary>One conflict progress per Power in an unoccupied system, empty where the journal gives none.</summary>
    public EquatableList<PowerConflictProgress> PowerplayConflictProgress { get; init; } = EquatableList<PowerConflictProgress>.Empty;

    /// <summary>The system's main economy as Elite words it, or null where the journal gives none.</summary>
    public string? SystemEconomy { get; init; }

    /// <summary>The controlling faction's state (Boom, Famine and so on), or null where it has none.</summary>
    public string? SystemFactionState { get; init; }

    /// <summary>The docked station's economy, or null when not docked or the journal gives none.</summary>
    public string? StationEconomy { get; init; }

    /// <summary>The system's allegiance (Federation, Empire, Independent and so on), or null where the journal gives none.</summary>
    public string? SystemAllegiance { get; init; }

    /// <summary>The system's government as Elite words it, or null where it has none.</summary>
    public string? SystemGovernment { get; init; }

    /// <summary>The system's security level as Elite words it, or null where the journal gives none.</summary>
    public string? SystemSecurity { get; init; }

    /// <summary>The system's second economy, or null where it has none.</summary>
    public string? SystemSecondEconomy { get; init; }

    /// <summary>The name of the controlling faction, or null where the journal gives none.</summary>
    public string? SystemFaction { get; init; }

    private static string? Meaningful(string? value) =>
        string.IsNullOrWhiteSpace(value)
        || JournalJson.IsPlaceholder(value)
        || string.Equals(value, "None", StringComparison.OrdinalIgnoreCase)
            ? null
            : value;

    private static string? FactionName(JournalEvent journalEvent) =>
        journalEvent.Object("SystemFaction") is { } faction ? Meaningful(faction.String("Name")) : null;

    private static string? FactionState(JournalEvent journalEvent) =>
        journalEvent.Object("SystemFaction") is { } faction
        && faction.String("FactionState") is { Length: > 0 } state
        && !string.Equals(state, "None", StringComparison.OrdinalIgnoreCase)
            ? state
            : null;

    /// <summary>The current system's population, or null where it has not been read this session.</summary>
    public long? Population { get; init; }

    /// <summary>Docked at a fleet carrier, which is a station type rather than a separate place.</summary>
    public bool AtCarrier => StationType is "FleetCarrier";

    /// <summary>The address for an event that states which system the Commander is in.</summary>
    private static long? Addressed(JournalEvent journalEvent, long? current) =>
        journalEvent.String("StarSystem") is null ? current : journalEvent.Long("SystemAddress");

    /// <summary>
    /// The position for such an event, on the same rule and for a sharper version of the same reason.
    /// </summary>
    private static StarPosition? Placed(JournalEvent journalEvent, StarPosition? current) =>
        journalEvent.String("StarSystem") is null ? current : StarPosition.Read(journalEvent.Raw);

    private static EquatableList<string> PowersPresent(JournalEvent journalEvent) =>
        new(journalEvent.Items("Powers").Where(e => e.ValueKind == System.Text.Json.JsonValueKind.String).Select(e => e.GetString()!));

    private static EquatableList<PowerConflictProgress> ConflictProgress(JournalEvent journalEvent) =>
        new(journalEvent.Items("PowerplayConflictProgress")
            .Select(e => (Power: e.String("Power"), Progress: e.Double("ConflictProgress")))
            .Where(c => c.Power is not null && c.Progress is not null)
            .Select(c => new PowerConflictProgress(c.Power!, c.Progress!.Value)));

    private const string ColonisationShipPrefix = "$EXT_PANEL_ColonisationShip;";

    /// <summary>The station's name, with the colonisation ship's untranslated token removed and the localised name preferred.</summary>
    internal static string? Station(JournalEvent journalEvent) =>
        journalEvent.String("StationName") is { } name
        && name.StartsWith(ColonisationShipPrefix, StringComparison.Ordinal)
            ? name[ColonisationShipPrefix.Length..].TrimStart(' ')
            : journalEvent.Named("StationName");

    /// <summary>Folds one event into the current location.</summary>
    public JournalLocation Apply(JournalEvent journalEvent) => journalEvent.Kind switch
    {
        // CarrierJump shares Location's shape and means the same thing — this is where the Commander now is —
        // so it folds through the same arm.
        "Location" or "CarrierJump" => this with
        {
            StarSystem = journalEvent.String("StarSystem") ?? StarSystem,
            SystemAddress = Addressed(journalEvent, SystemAddress),
            StarPos = Placed(journalEvent, StarPos),
            Body = journalEvent.String("Body") ?? Body,
            BodyType = journalEvent.String("BodyType") ?? BodyType,
            Docked = journalEvent.Bool("Docked"),
            StationName = Station(journalEvent) ?? StationName,
            StationType = journalEvent.String("StationType") ?? StationType,
            StationAllegiance = journalEvent.String("StationAllegiance") ?? StationAllegiance,
            MarketId = journalEvent.Bool("Docked") ? journalEvent.Long("MarketID") : null,
            BodyId = journalEvent.Int("BodyID"),

            // Assigned rather than coalesced, unlike everything above it.
            ControllingPower = journalEvent.String("ControllingPower"),
            PowerplayState = journalEvent.String("PowerplayState"),
            PowerplayStateReinforcement = journalEvent.Long("PowerplayStateReinforcement"),
            PowerplayStateUndermining = journalEvent.Long("PowerplayStateUndermining"),
            Powers = PowersPresent(journalEvent),
            PowerplayStateControlProgress = journalEvent.Double("PowerplayStateControlProgress"),
            PowerplayConflictProgress = ConflictProgress(journalEvent),
            Population = journalEvent.Long("Population"),
            SystemEconomy = journalEvent.Named("SystemEconomy"),
            SystemFactionState = FactionState(journalEvent),
            SystemAllegiance = Meaningful(journalEvent.String("SystemAllegiance")),
            SystemGovernment = Meaningful(journalEvent.Named("SystemGovernment")),
            SystemSecurity = Meaningful(journalEvent.Named("SystemSecurity")),
            SystemSecondEconomy = Meaningful(journalEvent.Named("SystemSecondEconomy")),
            SystemFaction = FactionName(journalEvent),
            StationEconomy = journalEvent.Bool("Docked") ? journalEvent.Named("StationEconomy") : null,

            // Neither event carries a star class, and both can move the Commander somewhere new — so a class
            // carried over would describe the system they left.
            StarClass = journalEvent.String("StarSystem") == StarSystem ? StarClass : null,

            Mode = journalEvent.Bool("OnFoot") ? FlightMode.OnFoot
                : journalEvent.Bool("Docked") ? FlightMode.Docked
                : FlightMode.Normal,
        },

        // The arrival, not the departure.
        "FSDJump" => this with
        {
            StarSystem = journalEvent.String("StarSystem") ?? StarSystem,
            SystemAddress = Addressed(journalEvent, SystemAddress),
            StarPos = Placed(journalEvent, StarPos),
            Body = journalEvent.String("Body") ?? Body,
            BodyType = journalEvent.String("BodyType") ?? BodyType,
            Docked = false,
            StationName = null,
            StationType = null,
            StationAllegiance = null,
            MarketId = null,
            BodyId = journalEvent.Int("BodyID"),
            Mode = FlightMode.Supercruise,
            FuelMain = journalEvent.Double("FuelLevel") ?? FuelMain,
            ControllingPower = journalEvent.String("ControllingPower"),
            PowerplayState = journalEvent.String("PowerplayState"),
            PowerplayStateReinforcement = journalEvent.Long("PowerplayStateReinforcement"),
            PowerplayStateUndermining = journalEvent.Long("PowerplayStateUndermining"),
            Powers = PowersPresent(journalEvent),
            PowerplayStateControlProgress = journalEvent.Double("PowerplayStateControlProgress"),
            PowerplayConflictProgress = ConflictProgress(journalEvent),
            Population = journalEvent.Long("Population"),
            SystemEconomy = journalEvent.Named("SystemEconomy"),
            SystemFactionState = FactionState(journalEvent),
            SystemAllegiance = Meaningful(journalEvent.String("SystemAllegiance")),
            SystemGovernment = Meaningful(journalEvent.Named("SystemGovernment")),
            SystemSecurity = Meaningful(journalEvent.Named("SystemSecurity")),
            SystemSecondEconomy = Meaningful(journalEvent.Named("SystemSecondEconomy")),
            SystemFaction = FactionName(journalEvent),
            StationEconomy = null,

            // Not discarded on arrival — moved. StartJump named this system and its class when the jump
            // began, and nothing between the two events overwrites that.
            StarClass = journalEvent.String("StarSystem") == JumpDestination ? JumpDestinationStarClass : null,

            // Consumed by arriving.
            JumpDestination = null,
            JumpDestinationStarClass = null,
        },

        "Docked" => this with
        {
            Docked = true,
            StationName = Station(journalEvent) ?? StationName,
            StationType = journalEvent.String("StationType") ?? StationType,
            StationAllegiance = journalEvent.String("StationAllegiance"),
            StationEconomy = journalEvent.Named("StationEconomy"),
            StarSystem = journalEvent.String("StarSystem") ?? StarSystem,
            SystemAddress = Addressed(journalEvent, SystemAddress),
            MarketId = journalEvent.Long("MarketID") ?? MarketId,
            Mode = FlightMode.Docked,
        },

        "Undocked" => this with
        {
            Docked = false,
            StationName = null,
            StationType = null,
            StationAllegiance = null,
            StationEconomy = null,
            MarketId = null,
            Mode = FlightMode.Normal,
        },

        "SupercruiseEntry" => this with
        {
            StarSystem = journalEvent.String("StarSystem") ?? StarSystem,
            Mode = FlightMode.Supercruise,

            // Supercruise is system-scale travel; whichever body was being approached is behind us.
            Body = null,
            BodyType = null,
            BodyId = null,
        },

        "SupercruiseExit" => this with
        {
            StarSystem = journalEvent.String("StarSystem") ?? StarSystem,
            Body = journalEvent.String("Body") ?? Body,
            BodyType = journalEvent.String("BodyType") ?? BodyType,
            BodyId = journalEvent.Int("BodyID") ?? BodyId,
            Mode = FlightMode.Normal,
        },

        "ApproachBody" => this with
        {
            StarSystem = journalEvent.String("StarSystem") ?? StarSystem,
            Body = journalEvent.String("Body") ?? Body,
            BodyId = journalEvent.Int("BodyID") ?? BodyId,
        },

        // Leaving orbit says which body was left, not which one is next.
        "LeaveBody" => this with { Body = null, BodyType = null, BodyId = null },

        "Touchdown" => this with
        {
            Body = journalEvent.String("Body") ?? Body,
            BodyId = journalEvent.Int("BodyID") ?? BodyId,
            SystemAddress = Addressed(journalEvent, SystemAddress),
            Mode = FlightMode.Landed,
        },

        "Liftoff" => this with { Mode = FlightMode.Normal },

        // Disembark leaves the ship; Embark returns to one.
        "Disembark" => this with
        {
            StarSystem = journalEvent.String("StarSystem") ?? StarSystem,
            Body = journalEvent.String("Body") ?? Body,
            Mode = FlightMode.OnFoot,
        },

        "Embark" => this with
        {
            StarSystem = journalEvent.String("StarSystem") ?? StarSystem,
            Body = journalEvent.String("Body") ?? Body,
            Mode = journalEvent.Bool("SRV") ? FlightMode.OnFoot
                : journalEvent.Bool("OnStation") ? FlightMode.Docked
                : FlightMode.Normal,
        },

        // Charging for a jump. Assigned rather than coalesced: a new crossing replaces the old
        // destination outright.
        "StartJump" => journalEvent.String("JumpType") == "Hyperspace"
            ? this with
            {
                Mode = FlightMode.Hyperspace,
                JumpDestination = journalEvent.String("StarSystem"),
                JumpDestinationStarClass = journalEvent.String("StarClass"),
            }
            : this,

        // The arrival star's scan: the giant code StartJump leaves out.
        "Scan" when journalEvent.String("StarType") is { Length: > 0 } starType
            && journalEvent.Double("DistanceFromArrivalLS") == 0
            && journalEvent.Long("SystemAddress") is { } address
            && address == SystemAddress => this with { StarClass = starType },

        "FuelScoop" => this with { FuelMain = journalEvent.Double("Total") ?? FuelMain },

        _ => this,
    };
}
