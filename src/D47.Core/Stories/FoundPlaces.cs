using System.Text.Json;
using D47.Core.Knowledge;

namespace D47.Core.Stories;

/// <summary>A system by the name the author wrote.</summary>
public sealed record FoundSystem(string Asked, string Name, long SystemAddress);

/// <summary>A station by the name the author wrote. <paramref name="In"/> is the system it was looked for in; null for anywhere.</summary>
public sealed record FoundStation(
    string Asked,
    string? In,
    string Name,
    string System,
    long? SystemAddress,
    long MarketId,
    PadSize? LargestPad);

/// <summary>A body by the name the author wrote.</summary>
public sealed record FoundBody(string Asked, long SystemAddress, string Name, int BodyId, bool IsLandable);

/// <summary><c>places.json</c>: the places of a story already found, so that they are not looked up again.</summary>
public sealed class FoundPlaces
{
    private readonly Dictionary<string, FoundSystem> _systems = [];

    private readonly Dictionary<(string? In, string Asked), FoundStation> _stations = [];

    private readonly Dictionary<(long SystemAddress, string Asked), FoundBody> _bodies = [];

    /// <summary>Reads what <see cref="ToJson"/> wrote; text that is not that has no places in it.</summary>
    public static FoundPlaces Read(string json)
    {
        var places = new FoundPlaces();
        Stored? stored;

        try
        {
            stored = JsonSerializer.Deserialize<Stored>(json, WrittenStory.Json);
        }
        catch (JsonException)
        {
            return places;
        }

        foreach (var system in (stored?.Systems ?? []).Where(system => system?.Asked is not null))
        {
            places.Add(system);
        }

        foreach (var station in (stored?.Stations ?? []).Where(station => station?.Asked is not null))
        {
            places.Add(station);
        }

        foreach (var body in (stored?.Bodies ?? []).Where(body => body?.Asked is not null))
        {
            places.Add(body);
        }

        return places;
    }

    public string ToJson() => StoryDocument.JsonText(new Stored([.. _systems.Values], [.. _stations.Values], [.. _bodies.Values]));

    internal FoundSystem? System(string asked) => _systems.GetValueOrDefault(Key(asked));

    internal FoundStation? Station(string? system, string asked) =>
        _stations.GetValueOrDefault((system is null ? null : Key(system), Key(asked)));

    internal FoundBody? Body(long systemAddress, string asked) => _bodies.GetValueOrDefault((systemAddress, Key(asked)));

    internal void Add(FoundSystem system) => _systems[Key(system.Asked)] = system;

    internal void Add(FoundStation station) => _stations[(station.In is null ? null : Key(station.In), Key(station.Asked))] = station;

    internal void Add(FoundBody body) => _bodies[(body.SystemAddress, Key(body.Asked))] = body;

    private static string Key(string name) => name.Trim().ToLowerInvariant();

    private sealed record Stored(
        IReadOnlyList<FoundSystem>? Systems,
        IReadOnlyList<FoundStation>? Stations,
        IReadOnlyList<FoundBody>? Bodies);
}
