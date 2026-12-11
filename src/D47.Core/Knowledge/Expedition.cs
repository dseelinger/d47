using System.Text.Json.Serialization;
using D47.Core.Journal;

namespace D47.Core.Knowledge;

/// <summary>One system on an expedition. A system may be on the list more than once.</summary>
public sealed record ExpeditionStop(string System)
{
    public long? SystemAddress { get; init; }

    public StarPosition? Position { get; init; }

    public string? Note { get; init; }

    /// <summary>When the Commander arrived; null until then.</summary>
    public DateTimeOffset? ArrivedAt { get; init; }

    public bool Skipped { get; init; }

    /// <summary>Neither arrived at nor skipped.</summary>
    [JsonIgnore]
    public bool IsOpen => ArrivedAt is null && !Skipped;
}

/// <summary>An ordered list of systems a Commander wrote, with progress per stop.</summary>
public sealed record Expedition
{
    public string Id { get; init; } = string.Empty;

    /// <summary>The Commander who wrote it.</summary>
    public string? FrontierId { get; init; }

    public string Name { get; init; } = string.Empty;

    /// <summary>When it was created or last restarted.</summary>
    public DateTimeOffset StartedAt { get; init; }

    /// <summary>Whether arrivals tick its stops; true for at most one of a Commander's expeditions.</summary>
    public bool Active { get; init; }

    public IReadOnlyList<ExpeditionStop> Stops { get; init; } = [];

    /// <summary>The index of the first open stop in order, or null when none is open.</summary>
    [JsonIgnore]
    public int? NextIndex
    {
        get
        {
            for (var index = 0; index < Stops.Count; index++)
            {
                if (Stops[index].IsOpen)
                {
                    return index;
                }
            }

            return null;
        }
    }

    /// <summary>The first open stop in order, or null when none is open.</summary>
    [JsonIgnore]
    public ExpeditionStop? Next => NextIndex is { } index ? Stops[index] : null;

    /// <summary>
    /// The straight-line light years from each stop to the one after it, so one fewer than the stops; null where
    /// either end has no position.
    /// </summary>
    public IReadOnlyList<double?> LegDistances() =>
    [
        .. Stops.Zip(Stops.Skip(1), (from, to) =>
            from.Position is { } start && to.Position is { } end ? start.DistanceTo(end) : (double?)null),
    ];
}
