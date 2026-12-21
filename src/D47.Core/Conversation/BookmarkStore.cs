using System.Text.Json;
using System.Text.Json.Serialization;
using D47.Core.Journal;
using D47.Core.Storage;
using Microsoft.Extensions.Logging;

namespace D47.Core.Conversation;

/// <summary>What a bookmark points at.</summary>
public enum BookmarkKind
{
    System,
    Body,
    Station,
}

/// <summary>
/// A system, body or station a Commander named, so they can plot a course to its system by saying the name
/// (#488). <see cref="System"/> is the system to plot to; <see cref="Kind"/> is null when not known.
/// <see cref="IsGlobal"/> marks one shared by every Commander on this install. <see cref="At"/> is the position
/// the Galaxy map drew the system at when the bookmark was made there; null otherwise.
/// </summary>
public sealed record Bookmark(
    string Name,
    string System,
    DateTimeOffset MadeAt,
    BookmarkKind? Kind = BookmarkKind.System,
    string? Place = null,
    long? SystemAddress = null,
    string? Note = null,
    bool IsGlobal = false,
    StarPosition? At = null);

/// <summary>
/// Per Commander Frontier id, the systems they have named, and the global bookmarks every Commander sees. Kept between sessions at
/// <c>data/bookmarks.json</c>, beside <see cref="LearnedPhrasesStore"/>.
/// </summary>
public sealed class BookmarkStore(string path, IFileSystem files, ILogger<BookmarkStore> logger)
{
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly Lock _gate = new();

    /// <summary>
    /// Serialises <see cref="Add"/>, <see cref="Rename"/> and <see cref="Delete"/> against each other, across
    /// the read that decides what changes and the write that applies it — <see cref="_gate"/> alone only
    /// protects one snapshot at a time, and two callers each starting from the same snapshot would otherwise
    /// silently undo one another's change.
    /// </summary>
    private readonly Lock _writeGate = new();

    private Dictionary<string, Dictionary<string, Bookmark>> _byCommander = new(StringComparer.Ordinal);

    private Dictionary<string, Bookmark> _global = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Raised when a bookmark is added, renamed or deleted, whoever changed it.</summary>
    public event Action? Changed;

    /// <summary>Raised after <see cref="Add"/> adds a bookmark, with the bookmark; not by a rename, an update or a load.</summary>
    public event Action<Bookmark>? Added;

    /// <summary>Raised after <see cref="Delete"/> deletes a bookmark, with the bookmark it deleted.</summary>
    public event Action<Bookmark>? Deleted;

    public void Load()
    {
        try
        {
            if (files.ReadText(path) is not { } text)
            {
                return;
            }

            var document = JsonSerializer.Deserialize<Document>(text, Json);

            var loaded = new Dictionary<string, Dictionary<string, Bookmark>>(StringComparer.Ordinal);

            foreach (var commander in document?.Commanders ?? [])
            {
                if (string.IsNullOrWhiteSpace(commander.FrontierId))
                {
                    continue;
                }

                var forCommander = new Dictionary<string, Bookmark>(StringComparer.OrdinalIgnoreCase);

                foreach (var bookmark in commander.Bookmarks ?? [])
                {
                    if (bookmark is { Name.Length: > 0, System.Length: > 0 })
                    {
                        forCommander[bookmark.Name.Trim()] = Restore(bookmark, isGlobal: false);
                    }
                }

                loaded[commander.FrontierId] = forCommander;
            }

            var shared = new Dictionary<string, Bookmark>(StringComparer.OrdinalIgnoreCase);

            foreach (var bookmark in document?.Global ?? [])
            {
                if (bookmark is { Name.Length: > 0, System.Length: > 0 })
                {
                    shared[bookmark.Name.Trim()] = Restore(bookmark, isGlobal: true);
                }
            }

            lock (_gate)
            {
                _byCommander = loaded;
                _global = shared;
            }

            logger.LogInformation(
                "Loaded {Bookmarks} bookmark(s) for {Count} Commanders and {Global} global",
                loaded.Values.Sum(commander => commander.Count),
                loaded.Count,
                shared.Count);
        }
        catch (Exception ex) when (ex is IOException or JsonException or NotSupportedException)
        {
            logger.LogWarning(ex, "Could not read {Path}; bookmarks made before now are lost", path);
        }
    }

    private static Bookmark Restore(BookmarkRecord bookmark, bool isGlobal) =>
        new(
            bookmark.Name,
            bookmark.System,
            bookmark.MadeAt,
            bookmark.Kind ?? (string.IsNullOrEmpty(bookmark.Place) ? BookmarkKind.System : null),
            bookmark.Place,
            bookmark.SystemAddress,
            bookmark.Note,
            isGlobal,
            bookmark.At is { } at ? new StarPosition(at.X, at.Y, at.Z) : null);

    /// <summary>
    /// This Commander's bookmarks and the global ones, newest first. A global bookmark whose name is also one
    /// of this Commander's own is left out.
    /// </summary>
    public IReadOnlyList<Bookmark> For(string frontierId)
    {
        lock (_gate)
        {
            _byCommander.TryGetValue(frontierId, out var own);

            return
            [
                .. (own?.Values ?? Enumerable.Empty<Bookmark>())
                    .Concat(_global.Values.Where(shared => own is null || !own.ContainsKey(shared.Name)))
                    .OrderByDescending(bookmark => bookmark.MadeAt),
            ];
        }
    }

    /// <summary>
    /// Adds a bookmark, global when <see cref="Bookmark.IsGlobal"/> is set. False, and no change, when the name
    /// is already in this Commander's list, global bookmarks included.
    /// </summary>
    public bool Add(string frontierId, Bookmark bookmark)
    {
        var name = bookmark.Name.Trim();
        var system = bookmark.System;

        lock (_writeGate)
        {
            var merged = CloneReplacing(frontierId, out var forCommander, out var shared);

            if (forCommander.ContainsKey(name) || shared.ContainsKey(name))
            {
                return false;
            }

            (bookmark.IsGlobal ? shared : forCommander)[name] = bookmark with { Name = name };

            Write(merged, shared);
        }

        logger.LogInformation("Bookmarked \"{System}\" as \"{Name}\"", system, name);

        Added?.Invoke(bookmark with { Name = name });

        return true;
    }

    /// <summary>
    /// Renames a bookmark. False, and no change, when there is no such bookmark or another bookmark already
    /// has <paramref name="newName"/> — a case-only change of its own name is allowed.
    /// </summary>
    public bool Rename(string frontierId, string name, string newName)
    {
        var existing = Find(frontierId, name);

        return existing is not null && Update(frontierId, name, existing with { Name = newName.Trim() });
    }

    /// <summary>
    /// Replaces one bookmark whole, including its name and whether it is global. The bookmark is the one this
    /// Commander sees under <paramref name="name"/>: their own, else the global one. One that becomes global
    /// leaves this Commander's own list; one that stops being global joins it. False, and no change, when
    /// there is no such bookmark or another bookmark already has the new name — a case-only change of its own
    /// name is allowed.
    /// </summary>
    public bool Update(string frontierId, string name, Bookmark replacement)
    {
        var trimmedNewName = replacement.Name.Trim();

        lock (_writeGate)
        {
            var merged = CloneReplacing(frontierId, out var forCommander, out var shared);
            var key = name.Trim();

            var source = forCommander.ContainsKey(key) ? forCommander : shared;

            if (!source.Remove(key, out var existing))
            {
                return false;
            }

            var sameName = string.Equals(existing.Name, trimmedNewName, StringComparison.OrdinalIgnoreCase);

            if (!sameName && (forCommander.ContainsKey(trimmedNewName) || shared.ContainsKey(trimmedNewName)))
            {
                return false;
            }

            var target = replacement.IsGlobal ? shared : forCommander;

            if (!target.TryAdd(trimmedNewName, replacement with { Name = trimmedNewName }))
            {
                return false;
            }

            Write(merged, shared);
        }

        logger.LogInformation("Updated the bookmark \"{Name}\"", name);

        return true;
    }

    /// <summary>
    /// Deletes the bookmark this Commander sees under <paramref name="name"/>: their own, else the global one.
    /// False when there is no such bookmark.
    /// </summary>
    public bool Delete(string frontierId, string name)
    {
        Bookmark? deleted;

        lock (_writeGate)
        {
            deleted = Find(frontierId, name);

            if (deleted is null)
            {
                return false;
            }

            var merged = CloneReplacing(frontierId, out var forCommander, out var shared);
            var key = name.Trim();

            if (!forCommander.Remove(key))
            {
                shared.Remove(key);
            }

            Write(merged, shared);
        }

        logger.LogInformation("Deleted the bookmark \"{Name}\"", name);

        Deleted?.Invoke(deleted);

        return true;
    }

    private Bookmark? Find(string frontierId, string name)
    {
        var key = name.Trim();

        lock (_gate)
        {
            if (_byCommander.TryGetValue(frontierId, out var own) && own.TryGetValue(key, out var found))
            {
                return found;
            }

            return _global.GetValueOrDefault(key);
        }
    }

    /// <summary>
    /// The outer dictionary, shallow-copied so every other Commander's map is reused rather than cloned,
    /// with <paramref name="frontierId"/>'s own map and the global map deep-copied so they can be changed
    /// without touching what <see cref="_byCommander"/> and <see cref="_global"/> still point at. Called only
    /// while holding <see cref="_writeGate"/>, so it always starts from the latest write rather than a
    /// snapshot an earlier caller has since replaced.
    /// </summary>
    private Dictionary<string, Dictionary<string, Bookmark>> CloneReplacing(
        string frontierId, out Dictionary<string, Bookmark> forCommander, out Dictionary<string, Bookmark> shared)
    {
        var merged = new Dictionary<string, Dictionary<string, Bookmark>>(_byCommander, StringComparer.Ordinal);

        forCommander = merged.TryGetValue(frontierId, out var existing)
            ? new Dictionary<string, Bookmark>(existing, StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, Bookmark>(StringComparer.OrdinalIgnoreCase);

        merged[frontierId] = forCommander;
        shared = new Dictionary<string, Bookmark>(_global, StringComparer.OrdinalIgnoreCase);

        return merged;
    }

    private static BookmarkRecord Record(Bookmark bookmark) =>
        new()
        {
            Name = bookmark.Name,
            System = bookmark.System,
            MadeAt = bookmark.MadeAt,
            Kind = bookmark.Kind,
            Place = bookmark.Place,
            SystemAddress = bookmark.SystemAddress,
            Note = bookmark.Note,
            At = bookmark.At is { } at ? new PositionRecord { X = at.X, Y = at.Y, Z = at.Z } : null,
        };

    private void Write(Dictionary<string, Dictionary<string, Bookmark>> merged, Dictionary<string, Bookmark> shared)
    {
        var document = new Document
        {
            Commanders =
            [
                .. merged.Select(entry => new CommanderRecord
                {
                    FrontierId = entry.Key,
                    Bookmarks = [.. entry.Value.Values.Select(Record)],
                }),
            ],
            Global = shared.Count == 0 ? null : [.. shared.Values.Select(Record)],
        };

        if (!StoreFiles.TryWriteText(files, path, JsonSerializer.Serialize(document, Json), logger))
        {
            return;
        }

        lock (_gate)
        {
            _byCommander = merged;
            _global = shared;
        }

        Changed?.Invoke();
    }

    private sealed class Document
    {
        public IReadOnlyList<CommanderRecord> Commanders { get; set; } = [];

        public IReadOnlyList<BookmarkRecord>? Global { get; set; }
    }

    private sealed class CommanderRecord
    {
        public string FrontierId { get; set; } = string.Empty;

        public IReadOnlyList<BookmarkRecord>? Bookmarks { get; set; }
    }

    private sealed class BookmarkRecord
    {
        public string Name { get; set; } = string.Empty;

        public string System { get; set; } = string.Empty;

        public DateTimeOffset MadeAt { get; set; }

        public BookmarkKind? Kind { get; set; }

        public string? Place { get; set; }

        public long? SystemAddress { get; set; }

        public string? Note { get; set; }

        public PositionRecord? At { get; set; }
    }

    private sealed class PositionRecord
    {
        public double X { get; set; }

        public double Y { get; set; }

        public double Z { get; set; }
    }
}
