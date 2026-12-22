using D47.Core.Checklists;
using D47.Core.Journal;
using D47.Core.Knowledge;

namespace D47.Core.Stories;

/// <summary>The systems a span in the black may travel toward, placed without a network call.</summary>
public static class StoryDestinations
{
    /// <summary>Within this many light years of a destination, the Commander has arrived.</summary>
    public const double Arrived = 1_000;

    private static readonly IReadOnlyDictionary<string, StarPosition> Positions = new Dictionary<string, StarPosition>(StringComparer.OrdinalIgnoreCase)
    {
        ["Sol"] = StarPosition.Origin,
        ["Colonia"] = ExpeditionKit.Colonia,
        ["Sagittarius A*"] = new(25.21875, -20.90625, 25899.96875),
        ["Beagle Point"] = new(-1111.5625, -134.21875, 65269.75),
    };

    private static readonly IReadOnlyDictionary<string, long> Addresses = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase)
    {
        ["Colonia"] = 3238296097059,
        ["Sagittarius A*"] = 20578934,
        ["Beagle Point"] = 81973396946,
    };

    public static IReadOnlyList<string> Names { get; } = [.. Positions.Keys];

    public static StarPosition? PositionOf(string name) =>
        name is not null && Positions.TryGetValue(name, out var at) ? at : null;

    /// <summary>The system address of one of <see cref="Names"/>; null for Sol, which no chapter ends in, and for any other name.</summary>
    public static long? AddressOf(string name) =>
        name is not null && Addresses.TryGetValue(name, out var address) ? address : null;

    /// <summary>Whether a Commander at <paramref name="at"/> has no trip to make to <paramref name="system"/>: in it, or within <see cref="Arrived"/> light years of one that needs a permit.</summary>
    public static bool IsAt(string system, StarPosition position, StarPosition at) =>
        at.DistanceTo(position) <= (PermitSystemTable.Locked(system) ? Arrived : DrawnSpans.SightArrival);
}
