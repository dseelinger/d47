using System.Text.Json.Serialization;

namespace D47.Core.Knowledge;

/// <summary>What is done at a stop of a mission route.</summary>
public enum MissionWork
{
    /// <summary>Go there and do the mission's own work.</summary>
    GoTo,

    /// <summary>Show a sightseeing mission's passengers the system.</summary>
    See,

    /// <summary>Hand the mission in, or part of its cargo.</summary>
    HandIn,

    /// <summary>Load a delivery mission's cargo at the station that issued it.</summary>
    Load,

    /// <summary>Buy cargo for collect missions.</summary>
    Buy,
}

/// <summary>One thing to do at a stop.</summary>
/// <param name="MissionId">The mission it is for, or null for a purchase, which belongs to a commodity.</param>
/// <param name="Title">The mission's title, or null for a purchase.</param>
public sealed record MissionWorkLine(MissionWork Kind, long? MissionId, string? Title)
{
    /// <summary>The commodity's folded symbol, or null where the line moves no cargo.</summary>
    public string? Symbol { get; init; }

    /// <summary>The commodity as the market spells it.</summary>
    public string? Commodity { get; init; }

    public int Tonnes { get; init; }

    /// <summary>For cargo handed in, the tonnes the mission still owes on arrival.</summary>
    public int Owed { get; init; }

    /// <summary>For a purchase, the price of a tonne.</summary>
    public int UnitPrice { get; init; }

    /// <summary>The tonnes bought, loaded or handed in since the route was worked out.</summary>
    public int DoneTonnes { get; init; }

    /// <summary>Whether the work has been done since the route was worked out.</summary>
    public bool Done { get; init; }
}

/// <summary>One stop in flying order.</summary>
/// <param name="Station">The station or settlement, or null for the system itself.</param>
/// <param name="Distance">Light years from the stop before, or null when unknown.</param>
public sealed record MissionRouteStop(string System, string? Station, double? Distance, IReadOnlyList<MissionWorkLine> Work)
{
    /// <summary>Whether all its work is done.</summary>
    [JsonIgnore]
    public bool IsDone => Work.All(line => line.Done);
}

/// <summary>Why a mission, or some of its cargo, is not on a route.</summary>
public enum MissionGap
{
    /// <summary>The journal has not shown the accept.</summary>
    NoAccept,

    /// <summary>The journal has not shown a destination.</summary>
    NoDestination,

    Expired,

    /// <summary>The journal has not shown which station to load a delivery at.</summary>
    NoLoadingStation,

    /// <summary>No market in range sells the cargo.</summary>
    NotSold,

    /// <summary>The markets in range do not have enough of the cargo.</summary>
    NotEnoughSold,

    /// <summary>The markets could not be looked up.</summary>
    MarketsUnavailable,

    /// <summary>The ship has no free hold space to carry the cargo.</summary>
    NoFreeHold,
}

/// <summary>A mission with no stop on the route.</summary>
public sealed record MissionLeftOut(long Id, string Title, MissionGap Reason);

/// <summary>Cargo a mission still owes that the route does not fetch.</summary>
public sealed record MissionShortfall(long Id, string Title, string Commodity, int Tonnes, MissionGap Reason);

/// <summary>A mission on the route, by title.</summary>
public sealed record RoutedMission(long Id, string Title);

/// <summary>One flying order for every accepted mission, and what it could not allow for.</summary>
public sealed record MissionRoutePlan
{
    /// <summary>When it was worked out, or null where no clock is wired.</summary>
    public DateTimeOffset? WorkedOutAt { get; init; }

    /// <summary>The system the Commander was in.</summary>
    public string? From { get; init; }

    /// <summary>How many missions are on the board, those left out included.</summary>
    public int Missions { get; init; }

    public IReadOnlyList<MissionRouteStop> Stops { get; init; } = [];

    /// <summary>The missions expected to be finished after they expire.</summary>
    public IReadOnlyList<RoutedMission> Late { get; init; } = [];

    public IReadOnlyList<MissionLeftOut> LeftOut { get; init; } = [];

    /// <summary>Cargo not fetched, for missions on the route and for missions left out.</summary>
    public IReadOnlyList<MissionShortfall> Short { get; init; } = [];

    /// <summary>The missions whose hand-in station the journal has not shown, so that only their destination is a stop.</summary>
    public IReadOnlyList<RoutedMission> NoHandIn { get; init; } = [];

    /// <summary>The missions with work of their own, whose time is not in the estimate.</summary>
    public IReadOnlyList<RoutedMission> OwnWork { get; init; } = [];

    /// <summary>Whether system positions were known; otherwise the stops are in order of expiry.</summary>
    public bool Measured { get; init; } = true;

    /// <summary>Whether every order was compared; otherwise a shorter one may exist.</summary>
    public bool Exact { get; init; } = true;

    /// <summary>Whether the order allows for expiry; false where a mission expires and the jump range is not known.</summary>
    public bool AllowsForExpiry { get; init; } = true;

    /// <summary>Whether the ship's cargo capacity was known, or no mission needed it.</summary>
    public bool CapacityKnown { get; init; } = true;

    /// <summary>The tonnes free in the hold when it was worked out, or null when the capacity or the hold was not known.</summary>
    public int? FreeHold { get; init; }

    /// <summary>Whether the hold had been read, or no mission needed it.</summary>
    public bool HoldRead { get; init; } = true;

    /// <summary>Whether only stations with a large pad were counted as sellers.</summary>
    public bool LargePadOnly { get; init; }
}
