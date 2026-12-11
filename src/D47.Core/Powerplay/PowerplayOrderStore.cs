using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;
using D47.Core.Storage;
using Microsoft.Extensions.Logging;

namespace D47.Core.Powerplay;

/// <summary>The order a Commander took: the Power, the kind, the system, when it was taken and the cycle it was taken in.</summary>
public sealed record TakenOrder(
    string Power,
    OrderKind Kind,
    string System,
    long SystemAddress,
    DateTimeOffset Taken,
    DateTimeOffset CycleStart);

/// <summary>The order each Commander has taken, by Frontier id, in <c>data\powerplay-order.json</c>.</summary>
public sealed class PowerplayOrderStore(string path, IFileSystem files, ILogger<PowerplayOrderStore> logger)
{
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly Lock _gate = new();

    private ImmutableDictionary<string, TakenOrder> _byCommander =
        ImmutableDictionary.Create<string, TakenOrder>(StringComparer.Ordinal);

    /// <summary>Set when the file exists and could not be read; nothing is written over it.</summary>
    private bool _unreadable;

    /// <summary>
    /// The order this Commander took, or null when none was taken, it was taken in an earlier cycle than
    /// <paramref name="cycleStart"/>, or it was taken for a Power other than <paramref name="power"/>.
    /// </summary>
    public TakenOrder? Taken(string? frontierId, string? power, DateTimeOffset cycleStart)
    {
        if (string.IsNullOrEmpty(frontierId) || string.IsNullOrEmpty(power))
        {
            return null;
        }

        lock (_gate)
        {
            return _byCommander.GetValueOrDefault(frontierId) is { } taken
                && taken.CycleStart == cycleStart
                && string.Equals(taken.Power, power, StringComparison.OrdinalIgnoreCase)
                    ? taken
                    : null;
        }
    }

    /// <summary>The order this Commander took in any cycle, or null when none is recorded.</summary>
    public TakenOrder? Latest(string? frontierId)
    {
        if (string.IsNullOrEmpty(frontierId))
        {
            return null;
        }

        lock (_gate)
        {
            return _byCommander.GetValueOrDefault(frontierId);
        }
    }

    public void Load()
    {
        try
        {
            if (files.ReadText(path) is not { } text)
            {
                return;
            }

            var loaded = ImmutableDictionary.CreateBuilder<string, TakenOrder>(StringComparer.Ordinal);

            foreach (var record in JsonSerializer.Deserialize<Document>(text, Json)?.Commanders ?? [])
            {
                if (string.IsNullOrWhiteSpace(record.FrontierId)
                    || string.IsNullOrWhiteSpace(record.Power)
                    || string.IsNullOrWhiteSpace(record.System)
                    || record.Kind is not { } kind
                    || !Enum.IsDefined(kind)
                    || record.Taken is not { } taken
                    || record.CycleStart is not { } cycleStart)
                {
                    continue;
                }

                loaded[record.FrontierId] = new TakenOrder(record.Power, kind, record.System, record.SystemAddress, taken, cycleStart);
            }

            lock (_gate)
            {
                _byCommander = loaded.ToImmutable();
                _unreadable = false;
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException or NotSupportedException)
        {
            lock (_gate)
            {
                _unreadable = true;
            }

            logger.LogWarning(ex, "Could not read {Path}; no Powerplay order is taken until it can be read", path);
        }
    }

    /// <summary>Records the order for this Commander, replacing any earlier one. False, with nothing changed, when the file could not be read or written.</summary>
    public bool Take(string frontierId, TakenOrder order)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(frontierId);
        ArgumentNullException.ThrowIfNull(order);

        lock (_gate)
        {
            return !_unreadable && Apply(_byCommander.SetItem(frontierId, order));
        }
    }

    /// <summary>Removes whatever record this Commander has, including one from an earlier cycle. False, with nothing changed, when the file could not be read or written.</summary>
    public bool Drop(string frontierId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(frontierId);

        lock (_gate)
        {
            return !_unreadable && Apply(_byCommander.Remove(frontierId));
        }
    }

    private bool Apply(ImmutableDictionary<string, TakenOrder> after)
    {
        var document = new Document
        {
            Commanders =
            [
                .. after.OrderBy(entry => entry.Key, StringComparer.Ordinal).Select(entry => new CommanderRecord
                {
                    FrontierId = entry.Key,
                    Power = entry.Value.Power,
                    Kind = entry.Value.Kind,
                    System = entry.Value.System,
                    SystemAddress = entry.Value.SystemAddress,
                    Taken = entry.Value.Taken,
                    CycleStart = entry.Value.CycleStart,
                }),
            ],
        };

        try
        {
            files.WriteText(path, JsonSerializer.Serialize(document, Json));
            _byCommander = after;

            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            logger.LogWarning(ex, "Could not write {Path}", path);

            return false;
        }
    }

    private sealed class Document
    {
        public IReadOnlyList<CommanderRecord>? Commanders { get; set; }
    }

    private sealed class CommanderRecord
    {
        public string? FrontierId { get; set; }

        public string? Power { get; set; }

        public OrderKind? Kind { get; set; }

        public string? System { get; set; }

        public long SystemAddress { get; set; }

        public DateTimeOffset? Taken { get; set; }

        public DateTimeOffset? CycleStart { get; set; }
    }
}
