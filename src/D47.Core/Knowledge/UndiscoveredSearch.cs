using D47.Core.Journal;

namespace D47.Core.Knowledge;

/// <summary>One system on record.</summary>
/// <param name="Name">Empty where the record has no name.</param>
/// <param name="Distance">Light years from the position searched around, or null where the search had none.</param>
/// <param name="BodyCount">The discovery scan's body count, or null where nobody has reported one.</param>
public sealed record RecordedSystem(
    string Name,
    long SystemAddress,
    double? Distance = null,
    int? BodyCount = null,
    long Population = 0,
    bool NeedsPermit = false);

/// <summary>The recorded systems around a position, nearest first.</summary>
/// <param name="Complete">Whether these are all of them, or only the nearest.</param>
public sealed record RecordedNeighbourhood(IReadOnlyList<RecordedSystem> Systems, bool Complete);

/// <summary>A system with no record, and the distance no system in its box is beyond.</summary>
public sealed record UnrecordedSystem(string Name, long SystemAddress, double WithinLightYears);

/// <summary>What a search for undiscovered systems found.</summary>
/// <param name="Gaps">Systems with no record, nearest box first.</param>
/// <param name="Uncounted">Recorded systems with no body count whose name matches their address, nearest first. Empty when there are gaps.</param>
/// <param name="SearchedLightYears">How far the recorded systems reached, in whole light years.</param>
public sealed record UndiscoveredSystems(
    IReadOnlyList<UnrecordedSystem> Gaps,
    IReadOnlyList<RecordedSystem> Uncounted,
    int SearchedLightYears);

/// <summary>
/// Works out which systems near a position have no record. Systems in a boxel are numbered from 0, so a
/// number missing below the highest on record is probably a system nobody has uploaded.
/// </summary>
public static class UndiscoveredSearch
{
    /// <summary>How far the search looks, in light years.</summary>
    public const int Radius = 100;

    /// <summary>The most systems one request asks for.</summary>
    public const int MostPerRequest = 500;

    /// <summary>The most systems an answer names.</summary>
    public const int MostNamed = 3;

    private sealed record Candidate(Boxel Boxel, int Highest, double Within, IReadOnlyList<RecordedSystem> Known);

    /// <summary>Asks the service at most twice. <paramref name="visited"/> may read a file, so it runs on the thread pool.</summary>
    public static async Task<UndiscoveredSystems> FindAsync(
        IStarSystemService systems,
        StarPosition position,
        Func<long, bool> visited,
        CancellationToken cancellationToken)
    {
        var near = await systems.RecordedNearAsync(position, Radius, cancellationToken).ConfigureAwait(false);
        var candidates = Candidates(near.Systems, position);

        IReadOnlyList<RecordedSystem> recorded = candidates.Count == 0
            ? []
            : await systems.RecordedAmongAsync(
                [.. candidates.SelectMany(candidate => Enumerable.Range(0, candidate.Highest).Select(candidate.Boxel.Address))],
                cancellationToken).ConfigureAwait(false);

        return await Task.Run(
            () =>
            {
                var gaps = Gaps(candidates, recorded, visited);

                return new UndiscoveredSystems(
                    gaps,
                    gaps.Count > 0 ? [] : Uncounted(near.Systems, visited),
                    near.Complete ? Radius : (int)Math.Floor(near.Systems.Max(system => system.Distance) ?? 0));
            },
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>The boxels to ask about, nearest first, whose numbers fit in one request between them.</summary>
    private static List<Candidate> Candidates(IReadOnlyList<RecordedSystem> systems, StarPosition position)
    {
        var chosen = new List<Candidate>();
        var room = MostPerRequest;

        var boxels = systems
            .GroupBy(system => Boxel.Of(system.SystemAddress))
            .Where(group => group.Key.Letter is 'b' or 'c' or 'd' && NumbersAreReliable(group))
            .Select(group => new Candidate(
                group.Key,
                group.Max(system => Boxel.NumberOf(system.SystemAddress)),
                group.Key.FarthestFrom(position),
                [.. group]))
            .OrderBy(candidate => candidate.Within);

        foreach (var candidate in boxels)
        {
            if (candidate.Highest > 0 && candidate.Highest <= room)
            {
                chosen.Add(candidate);
                room -= candidate.Highest;
            }
        }

        return chosen;
    }

    /// <summary>
    /// Whether every system in a boxel has the name its address gives, shares one sector and needs no permit.
    /// Sectors named "… Sector" surround hand-placed stars, which leave numbers unused.
    /// </summary>
    private static bool NumbersAreReliable(IEnumerable<RecordedSystem> systems)
    {
        string? shared = null;

        foreach (var system in systems)
        {
            if (system.NeedsPermit
                || !NameMatchesAddress(system)
                || SystemName.Read(system.Name).Sector is not { } sector
                || sector.EndsWith("Sector", StringComparison.OrdinalIgnoreCase)
                || !sector.Equals(shared ??= sector, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Whether a system's name is a generated one with the mass code and number its address gives.</summary>
    private static bool NameMatchesAddress(RecordedSystem system)
    {
        var name = SystemName.Read(system.Name);

        return name.MassCode == Boxel.Of(system.SystemAddress).Letter
            && name.SystemNumber == Boxel.NumberOf(system.SystemAddress);
    }

    private static List<UnrecordedSystem> Gaps(
        List<Candidate> candidates,
        IReadOnlyList<RecordedSystem> recorded,
        Func<long, bool> visited)
    {
        var byBoxel = recorded.ToLookup(system => Boxel.Of(system.SystemAddress));
        var gaps = new List<UnrecordedSystem>();

        foreach (var candidate in candidates)
        {
            if (gaps.Count == MostNamed)
            {
                break;
            }

            RecordedSystem[] known = [.. candidate.Known, .. byBoxel[candidate.Boxel]];

            if (!NumbersAreReliable(known))
            {
                continue;
            }

            var addresses = known.Select(system => system.SystemAddress).ToHashSet();

            for (var number = 0; number < candidate.Highest; number++)
            {
                var address = candidate.Boxel.Address(number);

                if (!addresses.Contains(address) && !visited(address))
                {
                    gaps.Add(new UnrecordedSystem(
                        SystemName.Read(candidate.Known[0].Name).Renumbered(number), address, candidate.Within));
                    break;
                }
            }
        }

        return gaps;
    }

    private static List<RecordedSystem> Uncounted(IReadOnlyList<RecordedSystem> systems, Func<long, bool> visited) =>
    [
        .. systems
            .Where(system => system is { BodyCount: null, Population: 0, NeedsPermit: false, Distance: not null })
            .Where(NameMatchesAddress)
            .OrderBy(system => system.Distance)
            .Where(system => !visited(system.SystemAddress))
            .Take(MostNamed),
    ];
}
