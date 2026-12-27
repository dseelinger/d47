namespace D47.Core.Journal;

/// <summary>How many times one Commander has visited each system.</summary>
public sealed class VisitCounts
{
    private readonly Dictionary<long, int> _byAddress = [];

    private readonly Dictionary<string, int> _byName = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Counts arrivals, oldest first; consecutive steps in one system are one visit.</summary>
    internal VisitCounts(IReadOnlyList<TravelStep> steps)
    {
        long? before = null;

        foreach (var step in steps)
        {
            if (step.SystemAddress == before)
            {
                continue;
            }

            before = step.SystemAddress;
            _byAddress[step.SystemAddress] = _byAddress.GetValueOrDefault(step.SystemAddress) + 1;
            _byName[step.System] = _byName.GetValueOrDefault(step.System) + 1;
        }
    }

    /// <summary>The visits to a system: by address when there is one, else by name without regard to case.</summary>
    public int To(long? systemAddress, string system) =>
        systemAddress is { } address ? _byAddress.GetValueOrDefault(address) : _byName.GetValueOrDefault(system);
}
