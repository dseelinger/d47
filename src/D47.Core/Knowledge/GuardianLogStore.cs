using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;
using D47.Core.Storage;
using Microsoft.Extensions.Logging;

namespace D47.Core.Knowledge;

/// <summary>A Guardian log by name, without the items it needs.</summary>
public readonly record struct GuardianLogName(GuardianSiteKind Kind, string Category, int Number)
{
    public static GuardianLogName Of(GuardianLog log) => new(log.Kind, log.Category, log.Number);
}

/// <summary>The Guardian logs each Commander has marked decoded, by Frontier id, in <c>data\guardian-logs.json</c>.</summary>
public sealed class GuardianLogStore(string path, IFileSystem files, ILogger<GuardianLogStore> logger)
{
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly Lock _gate = new();

    /// <summary>Held across the read that decides a change and the write that applies it.</summary>
    private readonly Lock _writeGate = new();

    private ImmutableDictionary<string, ImmutableHashSet<GuardianLogName>> _byCommander =
        ImmutableDictionary.Create<string, ImmutableHashSet<GuardianLogName>>(StringComparer.Ordinal);

    /// <summary>Set when the file exists and could not be read; nothing is written over it.</summary>
    private volatile bool _unreadable;

    /// <summary>Starts a file write off the caller's thread.</summary>
    public Action<Action> Dispatch { get; set; } = work => _ = Task.Run(work);

    /// <summary>The logs this Commander has marked decoded.</summary>
    public IReadOnlySet<GuardianLogName> Decoded(string? frontierId)
    {
        if (string.IsNullOrEmpty(frontierId))
        {
            return ImmutableHashSet<GuardianLogName>.Empty;
        }

        lock (_gate)
        {
            return _byCommander.GetValueOrDefault(frontierId) ?? [];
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

            var loaded = ImmutableDictionary.CreateBuilder<string, ImmutableHashSet<GuardianLogName>>(StringComparer.Ordinal);

            foreach (var commander in JsonSerializer.Deserialize<Document>(text, Json)?.Commanders ?? [])
            {
                if (string.IsNullOrWhiteSpace(commander.FrontierId))
                {
                    continue;
                }

                loaded[commander.FrontierId] = [.. (commander.Decoded ?? []).Where(log => !string.IsNullOrWhiteSpace(log.Category))];
            }

            lock (_gate)
            {
                _byCommander = loaded.ToImmutable();
            }

            _unreadable = false;
        }
        catch (Exception ex) when (ex is IOException or JsonException or NotSupportedException)
        {
            _unreadable = true;
            logger.LogWarning(ex, "Could not read {Path}; no Guardian log is marked and none can be until it can be read", path);
        }
    }

    /// <summary>
    /// Marks one log decoded without waiting for the file, which is written through <see cref="Dispatch"/>. False,
    /// with nothing changed, when the file could not be read.
    /// </summary>
    public bool MarkSoon(string frontierId, GuardianLogName log)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(frontierId);

        if (_unreadable)
        {
            return false;
        }

        lock (_gate)
        {
            var marked = _byCommander.GetValueOrDefault(frontierId) ?? [];

            if (marked.Contains(log))
            {
                return true;
            }

            _byCommander = _byCommander.SetItem(frontierId, marked.Add(log));
        }

        Dispatch(WriteCurrent);

        return true;
    }

    /// <summary>Marks or unmarks one log. False, with nothing changed, when it could not be saved.</summary>
    public bool Mark(string frontierId, GuardianLogName log, bool decoded)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(frontierId);

        lock (_writeGate)
        {
            if (_unreadable)
            {
                return false;
            }

            ImmutableDictionary<string, ImmutableHashSet<GuardianLogName>> before;

            lock (_gate)
            {
                before = _byCommander;
            }

            var marked = before.GetValueOrDefault(frontierId) ?? [];

            if (marked.Contains(log) == decoded)
            {
                return true;
            }

            var after = before.SetItem(frontierId, decoded ? marked.Add(log) : marked.Remove(log));

            if (!Write(after))
            {
                return false;
            }

            // MarkSoon does not take the write gate, so only this change is applied to the current marks.
            lock (_gate)
            {
                var latest = _byCommander.GetValueOrDefault(frontierId) ?? [];

                _byCommander = _byCommander.SetItem(frontierId, decoded ? latest.Add(log) : latest.Remove(log));
            }

            return true;
        }
    }

    private void WriteCurrent()
    {
        lock (_writeGate)
        {
            ImmutableDictionary<string, ImmutableHashSet<GuardianLogName>> current;

            lock (_gate)
            {
                current = _byCommander;
            }

            Write(current);
        }
    }

    private bool Write(ImmutableDictionary<string, ImmutableHashSet<GuardianLogName>> byCommander)
    {
        var document = new Document
        {
            Commanders =
            [
                .. byCommander.OrderBy(entry => entry.Key, StringComparer.Ordinal).Select(entry => new CommanderRecord
                {
                    FrontierId = entry.Key,
                    Decoded =
                    [
                        .. entry.Value
                            .OrderBy(log => log.Kind)
                            .ThenBy(log => log.Category, StringComparer.Ordinal)
                            .ThenBy(log => log.Number),
                    ],
                }),
            ],
        };

        try
        {
            files.WriteText(path, JsonSerializer.Serialize(document, Json));

            return true;
        }
        catch (Exception ex) when (ex is IOException or JsonException or NotSupportedException)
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

        public IReadOnlyList<GuardianLogName>? Decoded { get; set; }
    }
}
