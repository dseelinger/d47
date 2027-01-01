using System.Text.Json;
using System.Text.Json.Serialization;
using D47.Core.Knowledge;
using D47.Core.Storage;
using Microsoft.Extensions.Logging;

namespace D47.Core.Checklists;

/// <summary>The Commander's checklist, in one file beside the executable (Phase 17).</summary>
public sealed class ChecklistStore(string path, IFileSystem files, ILogger<ChecklistStore> logger)
{
    /// <summary>How a checklist is written and read.</summary>
    internal static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly Lock _gate = new();

    private IReadOnlyList<ChecklistDocument> _documents = [];
    private IReadOnlyList<ChecklistProblem> _problems = [];
    private FileState? _stamp;

    public string Path => path;

    /// <summary>Raised when the contents changed, whoever changed them.</summary>
    public event Action? Changed;

    public IReadOnlyList<ChecklistDocument> Documents
    {
        get
        {
            lock (_gate)
            {
                return _documents;
            }
        }
    }

    /// <summary>Lines that were refused, and why.</summary>
    public IReadOnlyList<ChecklistProblem> Problems
    {
        get
        {
            lock (_gate)
            {
                return _problems;
            }
        }
    }

    /// <summary>The document for one Commander, or an empty one.</summary>
    public ChecklistDocument For(string? fid, string? name = null)
    {
        var key = fid ?? string.Empty;

        return Documents.FirstOrDefault(
                   document => string.Equals(document.CommanderFid, key, StringComparison.Ordinal))
               ?? ChecklistDocument.For(key, name);
    }

    /// <summary>Re-reads if the file changed.</summary>
    public bool Poll()
    {
        FileState? written;

        try
        {
            written = files.Stat(path);

            if (written is null)
            {
                // Not an error: no checklist is the normal state on a fresh install.
                if (_stamp is null)
                {
                    return false;
                }

                lock (_gate)
                {
                    _documents = [];
                    _problems = [];
                    _stamp = null;
                }

                Changed?.Invoke();
                return true;
            }
        }
        catch (IOException ex)
        {
            logger.LogDebug(ex, "Could not stat the checklist file");
            return false;
        }

        if (written == _stamp)
        {
            return false;
        }

        Reload(written);
        Changed?.Invoke();
        return true;
    }

    /// <summary>Changes one Commander's document and writes it.</summary>
    public ChecklistChange Apply(
        string? fid,
        string? name,
        Func<ChecklistDocument, ChecklistChange> change)
    {
        // Poll first, so a hand edit made since the last tick is not overwritten by a change computed against
        // a stale copy.
        Poll();

        var before = For(fid, name);
        var result = change(before);

        if (!result.Changed)
        {
            return result;
        }

        var updated = result.Document with { CommanderName = name ?? result.Document.CommanderName };

        var others = Documents
            .Where(document => !string.Equals(document.CommanderFid, updated.CommanderFid, StringComparison.Ordinal))
            .ToList();

        Save([.. others, updated]);

        return result;
    }

    /// <summary>Writes the file.</summary>
    public void Save(IReadOnlyList<ChecklistDocument> documents)
    {
        files.WriteText(
            path,
            JsonSerializer.Serialize(new ChecklistFile { Commanders = [.. documents] }, Json));

        // Forces the next Poll to re-read rather than trusting what was just written, so the in-memory set is
        // always the validated one rather than the one that was submitted.
        _stamp = null;
        Poll();
    }

    private void Reload(FileState? written)
    {
        ChecklistFile? file;
        HashSet<(int Document, int Item)> tombstoned;

        try
        {
            var text = files.ReadText(path) ?? throw new IOException("The checklist file is gone.");

            file = JsonSerializer.Deserialize<ChecklistFile>(text, Json);
            tombstoned = TombstonedItems(text);
        }
        catch (Exception ex) when (ex is IOException or JsonException)
        {
            // The whole file being unreadable is one problem with one name, not a reason to throw: d47 stays
            // usable and says what is wrong with the file.
            lock (_gate)
            {
                _documents = [];
                _problems = [new ChecklistProblem(System.IO.Path.GetFileName(path), ex.Message)];
                _stamp = written;
            }

            logger.LogWarning(ex, "The checklist file could not be read");
            return;
        }

        var accepted = new List<ChecklistDocument>();
        var problems = new List<ChecklistProblem>();
        var commanders = new HashSet<string>(StringComparer.Ordinal);
        var documentIndex = 0;

        foreach (var document in file?.Commanders ?? [])
        {
            // An empty id is a real state rather than a bad one: d47 can be running before Elite is, and the
            // Frontier id only exists once a journal has been read.
            var fid = document.CommanderFid?.Trim() ?? string.Empty;
            var thisDocument = documentIndex++;

            if (!commanders.Add(fid))
            {
                problems.Add(new ChecklistProblem(
                    fid.Length == 0 ? "a checklist with no Commander" : fid,
                    "There are two checklists for this Commander; the second was ignored."));
                continue;
            }

            var items = new List<ChecklistItem>();
            var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var itemIndex = 0;

            foreach (var item in document.Items ?? [])
            {
                var thisItem = itemIndex++;

                // A file written before tombstones were removed (#258) holds lines System.Text.Json would
                // otherwise load as live, its "tombstone" member being one it no longer recognises.
                if (tombstoned.Contains((thisDocument, thisItem)))
                {
                    continue;
                }

                if (ChecklistValidation.Problem(item) is { } reason)
                {
                    problems.Add(new ChecklistProblem(Describe(item), reason));
                    continue;
                }

                // Added as it is accepted, so a file holding the same item twice reports the second rather
                // than silently preferring one of them.
                if (!keys.Add($"{item.Scope.Group}|{item.Scope.Key}|{item.Key}"))
                {
                    problems.Add(new ChecklistProblem(Describe(item), "Two items share one key, so the second was ignored."));
                    continue;
                }

                items.Add(item);
            }

            accepted.Add(document with { CommanderFid = fid, Items = items });
        }

        lock (_gate)
        {
            _documents = accepted;
            _problems = problems;
            _stamp = written;
        }

        logger.LogInformation(
            "Loaded {Count} checklists from {Path} ({Items} items, {Problems} refused)",
            accepted.Count,
            path,
            accepted.Sum(document => document.Items.Count),
            problems.Count);
    }

    private static string Describe(ChecklistItem? item) =>
        item is null ? "an item" : $"\"{item.Text}\"";

    /// <summary>
    /// Which (document, item) positions in the raw file hold a "tombstone" member other than "none" — a
    /// property <see cref="ChecklistItem"/> no longer declares, so the normal deserialize would otherwise
    /// load these lines as live (#258).
    /// </summary>
    private static HashSet<(int Document, int Item)> TombstonedItems(string json)
    {
        var found = new HashSet<(int Document, int Item)>();

        using var raw = JsonDocument.Parse(json);

        if (!raw.RootElement.TryGetProperty("commanders", out var commanders)
            || commanders.ValueKind != JsonValueKind.Array)
        {
            return found;
        }

        var documentIndex = 0;

        foreach (var document in commanders.EnumerateArray())
        {
            var thisDocument = documentIndex++;

            if (!document.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            var itemIndex = 0;

            foreach (var item in items.EnumerateArray())
            {
                var thisItem = itemIndex++;

                if (item.TryGetProperty("tombstone", out var tombstone)
                    && tombstone.ValueKind == JsonValueKind.String
                    && !string.Equals(tombstone.GetString(), "none", StringComparison.OrdinalIgnoreCase))
                {
                    found.Add((thisDocument, thisItem));
                }
            }
        }

        return found;
    }

    private sealed class ChecklistFile
    {
        public List<ChecklistDocument> Commanders { get; set; } = [];
    }
}

/// <summary>Checking an item before it is allowed to exist, on load and on write alike.</summary>
public static class ChecklistValidation
{
    /// <summary>Null when the item is fine, or the reason it is not.</summary>
    public static string? Problem(ChecklistItem? item)
    {
        if (item is null)
        {
            return "The item could not be read at all.";
        }

        if (string.IsNullOrWhiteSpace(item.Key))
        {
            return "It has no key, so nothing can say which item it is across a revision.";
        }

        if (string.IsNullOrWhiteSpace(item.Text))
        {
            return $"\"{item.Key}\" has nothing written on it.";
        }

        if (item.Text.Length > ChecklistLimits.MaxTextLength)
        {
            return $"\"{item.Key}\" is {item.Text.Length} characters; the most is {ChecklistLimits.MaxTextLength}.";
        }

        if (item.Scope.Group != ChecklistGroup.Universal && string.IsNullOrWhiteSpace(item.Scope.Key))
        {
            return $"\"{item.Text}\" says it belongs to a {item.Scope.Group.ToString().ToLowerInvariant()} and does not say which.";
        }

        if (item.Kind == ChecklistItemKind.Derived && item.Intent is null)
        {
            return $"\"{item.Text}\" is worked out from the journal but says nothing about what to look for.";
        }

        if (item.Kind == ChecklistItemKind.Authored && item.Intent is not null)
        {
            return $"\"{item.Text}\" is a written line carrying a computed intent, which would make it a tick nobody checked.";
        }

        if (item.Kind == ChecklistItemKind.Authored && item.Source != ChecklistSource.Commander)
        {
            return $"\"{item.Text}\" is a written line claiming to come from a plan.";
        }

        if (item.Intent is { Grade: { } grade } && grade is < 1 or > 5)
        {
            return $"\"{item.Text}\" asks for grade {grade}, and grades run 1 to 5.";
        }

        return item.Watch is { } watch ? WatchProblem(item.Text, item.Kind, watch) : null;
    }

    private static string? HaveProblem(string text, ChecklistWatch watch)
    {
        if (watch.Quantity is null)
        {
            return $"\"{text}\" watches for holding a material without saying how many.";
        }

        if (watch.Place is not null)
        {
            return $"\"{text}\" gives a place to a holding, which takes none.";
        }

        return MaterialCatalogue.Find(watch.Subject) switch
        {
            { Ledger: MaterialLedger.Material } => null,
            { Ledger: MaterialLedger.Cargo or MaterialLedger.RareCargo } =>
                $"\"{text}\" holds a commodity, which is cargo; a buy watch ticks when you buy it.",
            _ => $"\"{text}\" holds {watch.Subject}, which is not a ship material I know.",
        };
    }

    private static string? UnlockProblem(string text, ChecklistWatch watch)
    {
        if (watch.Quantity is not null || watch.Place is not null)
        {
            return $"\"{text}\" gives a place or a quantity to an unlock, which takes neither.";
        }

        return TechBrokerCatalogue.ForName(watch.Subject) is null
            ? $"\"{text}\" unlocks {watch.Subject}, which is not a tech broker unlock I know."
            : null;
    }

    /// <summary>Why a watch on the line called <paramref name="text"/> would be refused, or null.</summary>
    public static string? WatchProblem(string text, ChecklistItemKind kind, ChecklistWatch watch)
    {
        if (kind == ChecklistItemKind.Derived)
        {
            return $"\"{text}\" is worked out from the journal already and cannot carry a watch as well.";
        }

        if (ChecklistKeys.Compact(watch.Subject).Length == 0)
        {
            return $"\"{text}\" watches for something without saying what.";
        }

        if (watch.Place is not null && ChecklistKeys.Compact(watch.Place).Length == 0)
        {
            return $"\"{text}\" names a place with no name in it.";
        }

        if (watch.Quantity is < 1)
        {
            return $"\"{text}\" watches for {watch.Quantity} of something, and the least is 1.";
        }

        if (watch.Kind == ChecklistWatchKind.Have && HaveProblem(text, watch) is { } have)
        {
            return have;
        }

        if (watch.Kind == ChecklistWatchKind.Unlock && UnlockProblem(text, watch) is { } unlock)
        {
            return unlock;
        }

        if (watch.Kind == ChecklistWatchKind.PrimaryPort && (watch.Quantity is not null || watch.Place is not null))
        {
            return $"\"{text}\" gives a place or a quantity to a primary port, which takes neither.";
        }

        if (watch.Quantity is not null && watch.Kind is ChecklistWatchKind.Dock or ChecklistWatchKind.Arrive)
        {
            return $"\"{text}\" gives a quantity to a docking or an arrival, which has none.";
        }

        if (watch.Place is not null && watch.Kind is ChecklistWatchKind.Arrive or ChecklistWatchKind.BuyOrder)
        {
            return $"\"{text}\" gives a place to an arrival or a buy order, which takes none.";
        }

        if (watch.Since == default)
        {
            return $"\"{text}\" watches for something without saying since when.";
        }

        if (watch.Progress < 0)
        {
            return $"\"{text}\" has counted {watch.Progress}, and a count starts at 0.";
        }

        return null;
    }
}
