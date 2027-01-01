namespace D47.Core.Knowledge;

/// <summary>A place a mission route can stop at.</summary>
/// <param name="System">The system it is in.</param>
/// <param name="Station">The station or settlement to land at, or null for the system itself.</param>
/// <param name="Position">Galactic coordinates of the system, or null when they are not known.</param>
public sealed record MissionPlace(string System, string? Station, (double X, double Y, double Z)? Position);

/// <summary>A mission with no cargo to fetch: places to visit in any order, then the hand-in.</summary>
/// <param name="Id">The mission's id.</param>
/// <param name="Rank">Its place in expiry order, soonest first.</param>
/// <param name="Visits">Indexes of the places to visit first.</param>
/// <param name="HandIn">Index of the place that ends it, or null when that is not known.</param>
/// <param name="JumpsLeft">The most jumps that can be made before it expires, or null for no limit.</param>
public sealed record MissionErrand(long Id, int Rank, IReadOnlyList<int> Visits, int? HandIn, int? JumpsLeft);

/// <summary>A mission that owes tonnes of a commodity at one place, over as many visits as it takes.</summary>
/// <param name="Id">The mission's id.</param>
/// <param name="Rank">Its place in expiry order, soonest first.</param>
/// <param name="Commodity">What is owed; missions with the same key can be filled from the same cargo.</param>
/// <param name="Tonnes">How much is owed.</param>
/// <param name="HandIn">Index of the place it is owed at.</param>
/// <param name="JumpsLeft">The most jumps that can be made before it expires, or null for no limit.</param>
public sealed record MissionFreight(long Id, int Rank, string Commodity, int Tonnes, int HandIn, int? JumpsLeft);

/// <summary>A place to buy or load a commodity.</summary>
public sealed record MissionSupply(int Place, string Commodity, int UnitPrice, int Tonnes);

/// <summary>Everything the order of a mission route depends on.</summary>
public sealed record MissionRouteProblem
{
    /// <summary>The most entries <see cref="Places"/> and <see cref="Errands"/> can have.</summary>
    public const int MostPlaces = 128;

    /// <summary>Where the Commander is, or null when not known.</summary>
    public (double X, double Y, double Z)? Start { get; init; }

    /// <summary>Index of the place the Commander is docked at, which costs no landing as the first stop.</summary>
    public int? DockedAt { get; init; }

    /// <summary>Every place once; a stop two missions share is one entry.</summary>
    public IReadOnlyList<MissionPlace> Places { get; init; } = [];

    public IReadOnlyList<MissionErrand> Errands { get; init; } = [];

    public IReadOnlyList<MissionFreight> Freight { get; init; } = [];

    /// <summary>Where the freight can be bought or loaded, the preferred place first.</summary>
    public IReadOnlyList<MissionSupply> Supplies { get; init; } = [];

    /// <summary>Tonnes of each commodity aboard now. They are used first and take none of <see cref="FreeHold"/>.</summary>
    public IReadOnlyDictionary<string, int> Aboard { get; init; } = new Dictionary<string, int>();

    /// <summary>The most tonnes taken aboard on the route that can be carried at once, or null for no limit.</summary>
    public int? FreeHold { get; init; }

    /// <summary>Light years per jump, or null to count each leg between systems as one jump.</summary>
    public double? JumpRange { get; init; }
}

/// <summary>Tonnes bought or loaded at a stop.</summary>
public sealed record MissionTake(string Commodity, int Tonnes, int UnitPrice);

/// <summary>Tonnes handed in for a mission at a stop, out of those it still owed on arrival.</summary>
public sealed record MissionDrop(long Id, int Tonnes, int Owed);

/// <summary>One stop in flying order.</summary>
/// <param name="Place">Index of the place.</param>
/// <param name="Distance">Straight-line light years from the previous stop, or null when unknown.</param>
/// <param name="Takes">What is bought or loaded here.</param>
/// <param name="Visited">The errands this stop is a visit for.</param>
/// <param name="HandedIn">The errands handed in here.</param>
/// <param name="Drops">The cargo handed in here.</param>
public sealed record MissionVisit(
    int Place,
    double? Distance,
    IReadOnlyList<MissionTake> Takes,
    IReadOnlyList<long> Visited,
    IReadOnlyList<long> HandedIn,
    IReadOnlyList<MissionDrop> Drops);

/// <summary>A route and the missions it finishes late.</summary>
/// <param name="Visits">The stops in flying order.</param>
/// <param name="Late">The ids of the missions finished after they expire.</param>
/// <param name="Exact">Whether every order was compared; otherwise a shorter one may exist.</param>
public sealed record MissionOrder(IReadOnlyList<MissionVisit> Visits, IReadOnlyList<long> Late, bool Exact)
{
    /// <summary>The most stops a route can have and still be called exact.</summary>
    public const int ExactLimit = 8;

    /// <summary>
    /// The order with the fewest late missions, then the fewest jumps and landings, then the fewest light years, then
    /// the lowest purchase cost. Work that needs a place with no position comes last, soonest expiry first. Freight
    /// that <see cref="MissionRouteProblem.Supplies"/> cannot fill is handed in as far as it can be.
    /// </summary>
    public static MissionOrder Of(MissionRouteProblem problem)
    {
        ArgumentNullException.ThrowIfNull(problem);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(problem.Places.Count, MissionRouteProblem.MostPlaces);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(problem.Errands.Count, MissionRouteProblem.MostPlaces);

        return new MissionOrderSearch(problem).Run();
    }
}
