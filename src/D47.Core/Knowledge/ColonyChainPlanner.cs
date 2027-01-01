using System.Globalization;
using D47.Core.Journal;

namespace D47.Core.Knowledge;

/// <summary>A system the Commander's journal says they can claim from, or can once its port is finished.</summary>
public sealed record OwnColony(string StarSystem, long? SystemAddress, bool PortFinished)
{
    /// <summary>
    /// Every system with a finished construction site, and every claim still inside its deadlines. Nothing else
    /// can be built in a system before its primary port, so any finished site means a finished port.
    /// </summary>
    public static IReadOnlyList<OwnColony> Of(ColonisationSites sites, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(sites);

        var claims = sites.Claims
            .GroupBy(claim => claim.StarSystem, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.Last(), StringComparer.OrdinalIgnoreCase);

        var colonies = new Dictionary<string, OwnColony>(StringComparer.OrdinalIgnoreCase);

        foreach (var site in sites.All)
        {
            if (site is { Complete: true, StarSystem: { Length: > 0 } system })
            {
                colonies[system] = new OwnColony(
                    system, claims.GetValueOrDefault(system)?.SystemAddress, PortFinished: true);
            }
        }

        foreach (var (system, claim) in claims)
        {
            if (!colonies.ContainsKey(system) && Stands(claim, sites, now))
            {
                colonies[system] = new OwnColony(system, claim.SystemAddress, PortFinished: false);
            }
        }

        return [.. colonies.Values];
    }

    private static bool Stands(ColonisationClaim claim, ColonisationSites sites, DateTimeOffset now)
    {
        if (claim.FirstSiteMarketId is { } first && sites.ById(first)?.Failed == true)
        {
            return false;
        }

        // A site in the system means the beacon went up, whether or not its event was read.
        var window = claim.BeaconDeployedAt is null && claim.FirstSiteMarketId is null
            ? ColonisationRules.BeaconWindow
            : ColonisationRules.PrimaryPortWindow;

        return now - claim.ClaimedAt < window;
    }
}

public enum ColonyChainOutcome
{
    Found,
    NoChain,
    DestinationUnknown,
    DestinationPopulated,
    DestinationIsOwn,
    DestinationTaken,
    DestinationNeedsPermit,
    StartUnknown,
    StartCannotClaim,

    /// <summary>The start, or every populated system, is past <see cref="ColonyChainPlanner.MaxLength"/>.</summary>
    TooFar,
}

/// <summary>One claim of a chain, and the light years from the system before it.</summary>
public sealed record ColonyLink(ColonisationSystem System, double Length);

/// <summary>What planning a chain came to.</summary>
/// <param name="Destination">The destination, in the index's spelling where it knows it.</param>
public sealed record ColonyChain(ColonyChainOutcome Outcome, string Destination)
{
    /// <summary>The system to start from, or the far end of the line where no chain was found.</summary>
    public string? Start { get; init; }

    /// <summary>Whether the start has a finished port.</summary>
    public bool StartReady { get; init; }

    public bool StartNeedsPermit { get; init; }

    /// <summary>The systems to claim in order, the destination last.</summary>
    public IReadOnlyList<ColonyLink> Claims { get; init; } = [];

    /// <summary>Light years from the start to the destination, or null where no start is known.</summary>
    public double? Distance { get; init; }

    /// <summary>The fewest claims the distance allows, set with <see cref="ColonyChainOutcome.TooFar"/>.</summary>
    public int LeastClaims { get; init; }

    /// <summary>How far either side of the line was searched, in light years.</summary>
    public double Reach { get; init; }

    /// <summary>Whether the request limit left systems within <see cref="Reach"/> unread.</summary>
    public bool CutShort { get; init; }
}

/// <summary>Finds the fewest claims, each within <see cref="ColonisationQuery.ClaimRange"/> of the last, that reach a system.</summary>
public sealed class ColonyChainPlanner(IGalaxyService galaxy)
{
    /// <summary>The furthest a start may be from the destination, in light years.</summary>
    public const double MaxLength = 300;

    /// <summary>The most requests made along the line, besides those that find its two ends.</summary>
    public const int MaxRequests = 30;

    public const int RequestsAtOnce = 3;

    /// <summary>The furthest apart two sphere centres are, in radii.</summary>
    private const double Spacing = 1.2;

    /// <summary>At that spacing, every point this close to the line is inside a sphere, in radii.</summary>
    private const double Coverage = 0.8;

    private static readonly double[] Radii = [20, 40, 60];

    public async Task<ColonyChain> PlanAsync(
        string to, string? from, IReadOnlyList<OwnColony> own, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(to);
        ArgumentNullException.ThrowIfNull(own);

        if (await FindAsync(to, cancellationToken).ConfigureAwait(false) is not ({ } destination, var target))
        {
            return new ColonyChain(ColonyChainOutcome.DestinationUnknown, to);
        }

        if (Refusal(destination, own) is { } refused)
        {
            return new ColonyChain(refused, destination.Name);
        }

        (ColonisationSystem System, StarPosition Position)? end;
        IReadOnlyList<ColonisationSystem> populated = [];

        if (from is not null)
        {
            end = await FindAsync(from, cancellationToken).ConfigureAwait(false);

            if (end is null || !CanStart(end.Value.System, own))
            {
                return new ColonyChain(
                    end is null ? ColonyChainOutcome.StartUnknown : ColonyChainOutcome.StartCannotClaim,
                    destination.Name)
                {
                    Start = end?.System.Name ?? from,
                };
            }
        }
        else
        {
            var near = await galaxy
                .ScanSphereAsync(new SystemSphere(target, MaxLength) { PopulatedOnly = true }, cancellationToken)
                .ConfigureAwait(false);

            populated = [.. near.Systems.Where(system => system is { Population: > 0, Position: not null })];

            end = populated.MinBy(system => target.DistanceTo(system.Position!.Value)) is { Position: { } at } nearest
                ? (nearest, at)
                : null;
        }

        if (end is not var (start, origin) || target.DistanceTo(origin) > MaxLength)
        {
            var distance = end is { } known ? target.DistanceTo(known.Position) : (double?)null;

            return new ColonyChain(ColonyChainOutcome.TooFar, destination.Name)
            {
                Start = end?.System.Name,
                Distance = distance,
                LeastClaims = distance is { } length
                    ? (int)Math.Ceiling(length / ColonisationQuery.ClaimRange)
                    : (int)(MaxLength / ColonisationQuery.ClaimRange) + 1,
            };
        }

        var corridor = await ReadCorridorAsync(target, origin, cancellationToken).ConfigureAwait(false);

        IReadOnlyList<ColonisationSystem> starts = from is not null
            ? [start]
            : [.. corridor.Systems.Concat(populated).Where(system => CanStart(system, own)).DistinctBy(Key)];

        IReadOnlyList<ColonisationSystem> links =
        [
            .. corridor.Systems.Where(system =>
                CanBeClaimed(system) && Own(system, own) is null && Key(system) != Key(destination)),
        ];

        var answer = new ColonyChain(ColonyChainOutcome.NoChain, destination.Name)
        {
            Start = start.Name,
            Distance = target.DistanceTo(origin),
            Reach = corridor.Reach,
            CutShort = corridor.CutShort,
        };

        return Search(destination, links, starts, own) is var (first, claims)
            ? answer with
            {
                Outcome = ColonyChainOutcome.Found,
                Start = first.Name,
                StartReady = Ready(first, own),
                StartNeedsPermit = first.NeedsPermit,
                Distance = target.DistanceTo(first.Position!.Value),
                Claims = claims,
            }
            : answer;
    }

    /// <summary>The index's record of a named system, and where it is.</summary>
    private async Task<(ColonisationSystem System, StarPosition Position)?> FindAsync(
        string name, CancellationToken cancellationToken)
    {
        if (await galaxy.PositionAsync(name, cancellationToken).ConfigureAwait(false) is not { } at)
        {
            return null;
        }

        var around = await galaxy.ScanSphereAsync(new SystemSphere(at, 1), cancellationToken).ConfigureAwait(false);

        return around.Systems
            .Where(system => system.Position is not null)
            .OrderByDescending(system => string.Equals(system.Name, name.Trim(), StringComparison.OrdinalIgnoreCase))
            .ThenBy(system => at.DistanceTo(system.Position!.Value))
            .FirstOrDefault() is { Position: { } position } found
                ? (found, position)
                : null;
    }

    private static ColonyChainOutcome? Refusal(ColonisationSystem destination, IReadOnlyList<OwnColony> own) =>
        destination.Population > 0 ? ColonyChainOutcome.DestinationPopulated
        : Own(destination, own) is not null ? ColonyChainOutcome.DestinationIsOwn
        : destination.BeingColonised || destination.Colonised ? ColonyChainOutcome.DestinationTaken
        : destination.NeedsPermit ? ColonyChainOutcome.DestinationNeedsPermit
        : null;

    private static bool CanBeClaimed(ColonisationSystem system) =>
        system is { Population: 0, BeingColonised: false, Colonised: false, NeedsPermit: false };

    private static bool CanStart(ColonisationSystem system, IReadOnlyList<OwnColony> own) =>
        system.Population > 0 || Own(system, own) is not null;

    private static bool Ready(ColonisationSystem system, IReadOnlyList<OwnColony> own) =>
        system.Population > 0 || Own(system, own) is { PortFinished: true };

    private static OwnColony? Own(ColonisationSystem system, IReadOnlyList<OwnColony> own) =>
        own.FirstOrDefault(colony =>
            (colony.SystemAddress is { } address && address == system.SystemAddress)
            || string.Equals(colony.StarSystem, system.Name, StringComparison.OrdinalIgnoreCase));

    private static string Key(ColonisationSystem system) =>
        system.SystemAddress?.ToString(CultureInfo.InvariantCulture) ?? system.Name;

    private sealed record Corridor(IReadOnlyCollection<ColonisationSystem> Systems, double Reach, bool CutShort);

    /// <summary>
    /// Every system near the line, over each width that fits in <see cref="MaxRequests"/>. A failure past the
    /// first width ends the widening rather than the plan.
    /// </summary>
    private async Task<Corridor> ReadCorridorAsync(
        StarPosition from, StarPosition to, CancellationToken cancellationToken)
    {
        var found = new Dictionary<string, ColonisationSystem>(StringComparer.Ordinal);
        var requests = 0;
        var searched = 0.0;
        var cutShort = false;

        foreach (var radius in Radii)
        {
            var centres = Centres(from, to, radius);

            var estimate = centres.Count + (searched > 0
                ? found.Count * Math.Pow(radius / searched, 2) / SystemSphere.PageSize
                : 0);

            if (requests + estimate > MaxRequests)
            {
                continue;
            }

            var first = searched == 0;

            try
            {
                var spheres = centres.Select(centre => new SystemSphere(centre, radius)).ToList();
                var scans = await ReadAsync(spheres, cancellationToken).ConfigureAwait(false);

                requests += spheres.Count;

                var later = spheres
                    .SelectMany((sphere, index) => Enumerable
                        .Range(2, Math.Max(0, Pages(scans[index].Total) - 1))
                        .Select(page => sphere with { Page = page }))
                    .OrderBy(sphere => sphere.Page)
                    .ToList();

                var affordable = later.Take(MaxRequests - requests).ToList();
                var rest = await ReadAsync(affordable, cancellationToken).ConfigureAwait(false);

                requests += affordable.Count;

                foreach (var system in scans.Concat(rest).SelectMany(scan => scan.Systems))
                {
                    if (system.Position is not null)
                    {
                        found.TryAdd(Key(system), system);
                    }
                }

                var whole = affordable.Count == later.Count;

                if (first || whole)
                {
                    searched = radius;
                    cutShort = !whole;
                }
            }
            catch (GalaxyUnavailableException) when (!first)
            {
                break;
            }
        }

        return new Corridor(found.Values, searched * Coverage, cutShort);
    }

    private static int Pages(int total) => (total + SystemSphere.PageSize - 1) / SystemSphere.PageSize;

    /// <summary>Evenly spaced points from one end of the line to the other, both included.</summary>
    private static IReadOnlyList<StarPosition> Centres(StarPosition from, StarPosition to, double radius)
    {
        var steps = Math.Max(1, (int)Math.Ceiling(from.DistanceTo(to) / (radius * Spacing)));

        return
        [
            .. Enumerable.Range(0, steps + 1).Select(step =>
            {
                var along = (double)step / steps;

                return new StarPosition(
                    from.X + ((to.X - from.X) * along),
                    from.Y + ((to.Y - from.Y) * along),
                    from.Z + ((to.Z - from.Z) * along));
            }),
        ];
    }

    private async Task<ColonisationScan[]> ReadAsync(
        IReadOnlyList<SystemSphere> spheres, CancellationToken cancellationToken)
    {
        var scans = new ColonisationScan[spheres.Count];

        await Parallel.ForEachAsync(
            Enumerable.Range(0, spheres.Count),
            new ParallelOptions { MaxDegreeOfParallelism = RequestsAtOnce, CancellationToken = cancellationToken },
            async (index, token) =>
                scans[index] = await galaxy.ScanSphereAsync(spheres[index], token).ConfigureAwait(false))
            .ConfigureAwait(false);

        return scans;
    }

    /// <summary>The best chain from a system to the destination: the claims after it, and what they cost.</summary>
    private sealed record Step(ColonisationSystem System, Step? Next, int Unsurveyed, double Score)
    {
        public bool Beats(Step other) =>
            Unsurveyed != other.Unsurveyed ? Unsurveyed < other.Unsurveyed : Score > other.Score;
    }

    /// <summary>
    /// Searches back from the destination one claim at a time, so the first round that reaches a start has the
    /// fewest claims. Within a round the fewest unsurveyed systems win, then the highest total score.
    /// </summary>
    private static (ColonisationSystem Start, IReadOnlyList<ColonyLink> Claims)? Search(
        ColonisationSystem destination,
        IReadOnlyList<ColonisationSystem> links,
        IReadOnlyList<ColonisationSystem> starts,
        IReadOnlyList<OwnColony> own)
    {
        var scores = ColonisationRanking
            .Rank(links, new Dictionary<string, IReadOnlyList<BodySummary>>())
            .ToDictionary(ranked => Key(ranked.System), ranked => ranked.Score, StringComparer.Ordinal);

        var linksAt = Grid(links);
        var startsAt = Grid(starts);
        var reached = new HashSet<string>(StringComparer.Ordinal) { Key(destination) };
        var round = new List<Step> { new(destination, null, 0, 0) };

        while (round.Count > 0)
        {
            var arrivals = round
                .SelectMany(step => Near(startsAt, step.System).Select(near => (near.System, near.Length, Step: step)))
                .OrderBy(arrival => arrival.Step.Unsurveyed)
                .ThenByDescending(arrival => arrival.Step.Score)
                .ThenByDescending(arrival => Ready(arrival.System, own))
                .ThenBy(arrival => arrival.Length)
                .ToList();

            if (arrivals.Count > 0)
            {
                return (arrivals[0].System, Claims(arrivals[0].System, arrivals[0].Step));
            }

            var next = new Dictionary<string, Step>(StringComparer.Ordinal);

            foreach (var step in round)
            {
                foreach (var (link, _) in Near(linksAt, step.System))
                {
                    var key = Key(link);

                    if (reached.Contains(key))
                    {
                        continue;
                    }

                    var candidate = new Step(
                        link, step, step.Unsurveyed + (link.KnownPlanets == 0 ? 1 : 0), step.Score + scores[key]);

                    if (!next.TryGetValue(key, out var best) || candidate.Beats(best))
                    {
                        next[key] = candidate;
                    }
                }
            }

            reached.UnionWith(next.Keys);
            round = [.. next.Values];
        }

        return null;
    }

    private static List<ColonyLink> Claims(ColonisationSystem start, Step first)
    {
        var claims = new List<ColonyLink>();
        var last = start.Position!.Value;

        for (var step = first; step is not null; step = step.Next)
        {
            var at = step.System.Position!.Value;

            claims.Add(new ColonyLink(step.System, last.DistanceTo(at)));
            last = at;
        }

        return claims;
    }

    /// <summary>Systems by cubes one claim range on a side, so every neighbour is in the 27 cubes around a system.</summary>
    private static Dictionary<(int X, int Y, int Z), List<ColonisationSystem>> Grid(
        IEnumerable<ColonisationSystem> systems) =>
        systems
            .GroupBy(system => Cell(system.Position!.Value))
            .ToDictionary(group => group.Key, group => group.ToList());

    private static (int X, int Y, int Z) Cell(StarPosition at) => (
        (int)Math.Floor(at.X / ColonisationQuery.ClaimRange),
        (int)Math.Floor(at.Y / ColonisationQuery.ClaimRange),
        (int)Math.Floor(at.Z / ColonisationQuery.ClaimRange));

    private static IEnumerable<(ColonisationSystem System, double Length)> Near(
        Dictionary<(int X, int Y, int Z), List<ColonisationSystem>> grid, ColonisationSystem around)
    {
        var at = around.Position!.Value;
        var (x, y, z) = Cell(at);

        for (var i = 0; i < 27; i++)
        {
            if (!grid.TryGetValue((x + (i % 3) - 1, y + (i / 3 % 3) - 1, z + (i / 9) - 1), out var cell))
            {
                continue;
            }

            foreach (var system in cell)
            {
                var length = at.DistanceTo(system.Position!.Value);

                if (length <= ColonisationQuery.ClaimRange)
                {
                    yield return (system, length);
                }
            }
        }
    }
}
