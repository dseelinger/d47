using System.Text.Json;
using System.Text.Json.Serialization;
using D47.Core.Journal;
using D47.Core.Storage;
using Microsoft.Extensions.Logging;

namespace D47.Core.Knowledge;

/// <summary>A system a Commander pinned on the Galaxy map; <see cref="SystemAddress"/> is null when the map did not know it.</summary>
public sealed record Pin(string System, long? SystemAddress, StarPosition At, DateTimeOffset MadeAt);

/// <summary>Per Commander Frontier id, the systems pinned on the Galaxy map. Kept between sessions at <c>data/pins.json</c>.</summary>
public sealed class PinStore(string path, IFileSystem files, ILogger<PinStore> logger)
{
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly Lock _gate = new();

    /// <summary>Serialises <see cref="Add"/> and <see cref="Remove"/>, across the read that decides and the write that applies.</summary>
    private readonly Lock _writeGate = new();

    private Dictionary<string, IReadOnlyList<Pin>> _byCommander = new(StringComparer.Ordinal);

    /// <summary>Raised when a pin is added or removed.</summary>
    public event Action? Changed;

    public void Load()
    {
        try
        {
            if (files.ReadText(path) is not { } text)
            {
                return;
            }

            var document = JsonSerializer.Deserialize<Document>(text, Json);
            var loaded = new Dictionary<string, IReadOnlyList<Pin>>(StringComparer.Ordinal);

            foreach (var commander in document?.Commanders ?? [])
            {
                if (string.IsNullOrWhiteSpace(commander.FrontierId))
                {
                    continue;
                }

                loaded[commander.FrontierId] =
                [
                    .. (commander.Pins ?? [])
                        .Where(pin => pin.System.Length > 0)
                        .Select(pin => new Pin(pin.System, pin.SystemAddress, new StarPosition(pin.X, pin.Y, pin.Z), pin.MadeAt)),
                ];
            }

            lock (_gate)
            {
                _byCommander = loaded;
            }

            logger.LogInformation("Loaded {Pins} pin(s) for {Count} Commanders", loaded.Values.Sum(pins => pins.Count), loaded.Count);
        }
        catch (Exception ex) when (ex is IOException or JsonException or NotSupportedException)
        {
            logger.LogWarning(ex, "Could not read {Path}; pins made before now are lost", path);
        }
    }

    /// <summary>This Commander's pins, oldest first.</summary>
    public IReadOnlyList<Pin> For(string frontierId)
    {
        lock (_gate)
        {
            return _byCommander.TryGetValue(frontierId, out var pins) ? pins : [];
        }
    }

    /// <summary>The pin this Commander has on <paramref name="system"/>, by address where both have one, else by name; null for none.</summary>
    public Pin? Find(string frontierId, string system, long? systemAddress = null) =>
        For(frontierId).FirstOrDefault(pin => Same(pin, system, systemAddress));

    /// <summary>Adds a pin. False, and no change, when this Commander already has one on that system.</summary>
    public bool Add(string frontierId, Pin pin)
    {
        lock (_writeGate)
        {
            var pins = For(frontierId);

            if (pins.Any(held => Same(held, pin.System, pin.SystemAddress)))
            {
                return false;
            }

            Write(frontierId, [.. pins, pin]);
        }

        logger.LogInformation("Pinned \"{System}\"", pin.System);

        return true;
    }

    /// <summary>Removes this Commander's pin on <paramref name="system"/>. False when there is none.</summary>
    public bool Remove(string frontierId, string system)
    {
        lock (_writeGate)
        {
            var pins = For(frontierId);
            var kept = pins.Where(pin => !string.Equals(pin.System, system, StringComparison.OrdinalIgnoreCase)).ToList();

            if (kept.Count == pins.Count)
            {
                return false;
            }

            Write(frontierId, kept);
        }

        logger.LogInformation("Removed the pin on \"{System}\"", system);

        return true;
    }

    private static bool Same(Pin pin, string system, long? systemAddress) =>
        pin.SystemAddress is { } held && systemAddress is { } asked
            ? held == asked
            : string.Equals(pin.System, system, StringComparison.OrdinalIgnoreCase);

    private void Write(string frontierId, IReadOnlyList<Pin> pins)
    {
        Dictionary<string, IReadOnlyList<Pin>> merged;

        lock (_gate)
        {
            merged = new Dictionary<string, IReadOnlyList<Pin>>(_byCommander, StringComparer.Ordinal) { [frontierId] = pins };
        }

        var document = new Document
        {
            Commanders =
            [
                .. merged.Where(entry => entry.Value.Count > 0).Select(entry => new CommanderRecord
                {
                    FrontierId = entry.Key,
                    Pins =
                    [
                        .. entry.Value.Select(pin => new PinRecord
                        {
                            System = pin.System,
                            SystemAddress = pin.SystemAddress,
                            X = pin.At.X,
                            Y = pin.At.Y,
                            Z = pin.At.Z,
                            MadeAt = pin.MadeAt,
                        }),
                    ],
                }),
            ],
        };

        if (!StoreFiles.TryWriteText(files, path, JsonSerializer.Serialize(document, Json), logger))
        {
            return;
        }

        lock (_gate)
        {
            _byCommander = merged;
        }

        Changed?.Invoke();
    }

    private sealed class Document
    {
        public IReadOnlyList<CommanderRecord> Commanders { get; set; } = [];
    }

    private sealed class CommanderRecord
    {
        public string FrontierId { get; set; } = string.Empty;

        public IReadOnlyList<PinRecord>? Pins { get; set; }
    }

    private sealed class PinRecord
    {
        public string System { get; set; } = string.Empty;

        public long? SystemAddress { get; set; }

        public double X { get; set; }

        public double Y { get; set; }

        public double Z { get; set; }

        public DateTimeOffset MadeAt { get; set; }
    }
}
