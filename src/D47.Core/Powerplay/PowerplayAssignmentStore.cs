using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;
using D47.Core.Knowledge;
using D47.Core.Storage;
using Microsoft.Extensions.Logging;

namespace D47.Core.Powerplay;

/// <summary>A named system's controlling Power and Powerplay state as the star system service reported them at <paramref name="Read"/>.</summary>
public sealed record PowerplaySystemReading(string? ControllingPower, string? State, DateTimeOffset Read);

/// <summary>
/// One row of Elite's Powerplay Assignments list as read from the screen. <see cref="Activity"/> is a table id or
/// <see cref="PowerplayAssignmentStore.Other"/>; <see cref="System"/> is a name the star system service matched exactly,
/// and <see cref="Standing"/> is that system's reading, null when it could not be read.
/// </summary>
public sealed record PowerplayAssignment(
    int Row,
    string Activity,
    PowerplayTarget? SystemType,
    string? System,
    long Target,
    long Progress,
    DateTimeOffset Read,
    PowerplaySystemReading? Standing = null);

/// <summary>Each Commander's Powerplay assignments for one cycle, by Frontier id, in <c>data\powerplay-assignments.json</c>.</summary>
public sealed class PowerplayAssignmentStore(string path, IFileSystem files, ILogger<PowerplayAssignmentStore> logger)
{
    /// <summary>The activity of a row the table has no entry for.</summary>
    public const string Other = "other";

    public const int Rows = 5;

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly Lock _gate = new();

    private ImmutableDictionary<string, Cycle> _byCommander =
        ImmutableDictionary.Create<string, Cycle>(StringComparer.Ordinal);

    /// <summary>Set when the file exists and could not be read; nothing is written over it.</summary>
    private bool _unreadable;

    /// <summary>This Commander's rows for the cycle that started at <paramref name="cycleStart"/>, by row number.</summary>
    public IReadOnlyList<PowerplayAssignment> Assignments(string? frontierId, DateTimeOffset cycleStart)
    {
        if (string.IsNullOrEmpty(frontierId))
        {
            return [];
        }

        lock (_gate)
        {
            return _byCommander.GetValueOrDefault(frontierId) is { } cycle && cycle.Start == cycleStart
                ? [.. cycle.Rows.Values.OrderBy(row => row.Row)]
                : [];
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

            var loaded = ImmutableDictionary.CreateBuilder<string, Cycle>(StringComparer.Ordinal);

            foreach (var commander in JsonSerializer.Deserialize<Document>(text, Json)?.Commanders ?? [])
            {
                if (string.IsNullOrWhiteSpace(commander.FrontierId) || commander.Cycle is not { } start)
                {
                    continue;
                }

                var rows = (commander.Rows ?? [])
                    .Where(row => row.Row is >= 1 and <= Rows && !string.IsNullOrWhiteSpace(row.Activity))
                    .GroupBy(row => row.Row)
                    .ToImmutableDictionary(group => group.Key, group => group.Last());

                loaded[commander.FrontierId] = new Cycle(start, rows);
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

            logger.LogWarning(ex, "Could not read {Path}; no Powerplay assignment is recorded until it can be read", path);
        }
    }

    /// <summary>
    /// Records one row for this Commander and cycle, replacing a row with the same number, and drops every row
    /// from another cycle. False, with nothing changed, when the file could not be read or written.
    /// </summary>
    public bool Record(string frontierId, DateTimeOffset cycleStart, PowerplayAssignment assignment)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(frontierId);
        ArgumentNullException.ThrowIfNull(assignment);

        lock (_gate)
        {
            if (_unreadable)
            {
                return false;
            }

            var current = _byCommander
                .Where(entry => entry.Value.Start == cycleStart)
                .ToImmutableDictionary(StringComparer.Ordinal);

            var rows = current.GetValueOrDefault(frontierId)?.Rows ?? ImmutableDictionary<int, PowerplayAssignment>.Empty;
            var after = current.SetItem(frontierId, new Cycle(cycleStart, rows.SetItem(assignment.Row, assignment)));

            if (!Write(after))
            {
                return false;
            }

            _byCommander = after;

            return true;
        }
    }

    private bool Write(ImmutableDictionary<string, Cycle> byCommander)
    {
        var document = new Document
        {
            Commanders =
            [
                .. byCommander.OrderBy(entry => entry.Key, StringComparer.Ordinal).Select(entry => new CommanderRecord
                {
                    FrontierId = entry.Key,
                    Cycle = entry.Value.Start,
                    Rows = [.. entry.Value.Rows.Values.OrderBy(row => row.Row)],
                }),
            ],
        };

        try
        {
            files.WriteText(path, JsonSerializer.Serialize(document, Json));

            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            logger.LogWarning(ex, "Could not write {Path}", path);

            return false;
        }
    }

    private sealed record Cycle(DateTimeOffset Start, ImmutableDictionary<int, PowerplayAssignment> Rows);

    private sealed class Document
    {
        public IReadOnlyList<CommanderRecord>? Commanders { get; set; }
    }

    private sealed class CommanderRecord
    {
        public string? FrontierId { get; set; }

        public DateTimeOffset? Cycle { get; set; }

        public IReadOnlyList<PowerplayAssignment>? Rows { get; set; }
    }
}
