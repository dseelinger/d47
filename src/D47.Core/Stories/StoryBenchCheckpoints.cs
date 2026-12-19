using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace D47.Core.Stories;

/// <summary>One checkpoint of the current story, as the bench page lists it.</summary>
public sealed record BenchCheckpoint(int Chapter, string Stage, DateTimeOffset At);

public sealed partial class StoryBench
{
    private const string MetaFile = "checkpoint.json";
    private const string CheckpointFolder = "checkpoints";
    private const string CheckpointOwner = "mine";
    private const string StateFile = "bench.json";

    /// <summary>Held only to queue a checkpoint and to read <see cref="_queued"/>.</summary>
    private readonly Lock _queueGate = new();
    private Task _tail = Task.CompletedTask;
    private string? _queued;

    /// <summary>Raised on the pool after a checkpoint has been written.</summary>
    public event Action? CheckpointsChanged;

    /// <summary>The checkpoints of the story <paramref name="frontierId"/> has current, oldest chapter first.</summary>
    public IReadOnlyList<BenchCheckpoint> Checkpoints(string? frontierId)
    {
        if (_stories.Current(frontierId) is not { } story)
        {
            return [];
        }

        return
        [
            .. ReadAll(CheckpointRoot())
                .Where(item => SameStory(item.Meta, story))
                .OrderBy(item => item.Meta.Chapter)
                .Select(item => new BenchCheckpoint(item.Meta.Chapter, item.Meta.Stage, item.Meta.At)),
        ];
    }

    /// <summary>
    /// Restores the checkpoint for <paramref name="chapter"/>: copies its files over the data folder's, rereads them,
    /// abandons the restored chapter's adventure and pauses the story at <paramref name="now"/>, with the time since the
    /// checkpoint counted as switched off. Writes files, so it never runs on the tick. Returns a refusal or null.
    /// </summary>
    public string? Rewind(int chapter, DateTimeOffset now)
    {
        lock (_gate)
        {
            var found = ReadAll(CheckpointRoot()).FirstOrDefault(item => item.Meta.Chapter == chapter);

            if (found.Folder is null)
            {
                return $"There is no checkpoint for chapter {chapter.ToString(CultureInfo.InvariantCulture)}.";
            }

            var meta = found.Meta;

            if (_stories.Find(meta.FrontierId, meta.StoryId) is not { IsCurrent: true } current || current.PickedAt != meta.PickedAt)
            {
                return "That checkpoint belongs to a story that is no longer running.";
            }

            if (Director is { } held && !held.HoldForSwitch())
            {
                return Writing;
            }

            try
            {
                var files = StoryFiles.In(_data);

                CopyFiles(StoryFiles.In(found.Folder), files);

                lock (_queueGate)
                {
                    _queued = Token(meta.FrontierId, meta.StoryId, meta.PickedAt, meta.Chapter, meta.Key);
                }

                _archive.Reopen(files.Chapters);
                _adventures.Repoint(files.Adventures);
                _stories.Reopen(files.Stories);
                PauseRestored(meta, now);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _logger.LogError(ex, "Could not rewind the story bench to chapter {Chapter}", chapter);
                return "The checkpoint could not be restored.";
            }
            finally
            {
                Director?.ReleaseSwitch();
            }
        }

        _logger.LogInformation("Rewound the story bench to chapter {Chapter}", chapter);
        return null;
    }

    /// <summary>
    /// Queues the deletion of every checkpoint, after the checkpoints already queued, and forgets the last one queued so
    /// the next chapter is taken. A checkpoint holds every run's <c>story.json</c>, so rewinding past a switch would undo it.
    /// </summary>
    private void ClearCheckpoints()
    {
        lock (_queueGate)
        {
            _queued = null;
            _tail = _tail.ContinueWith(_ => DeleteAll(), CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
        }
    }

    private void DeleteAll()
    {
        var deleted = false;

        try
        {
            lock (_gate)
            {
                foreach (var item in ReadAll(CheckpointRoot()))
                {
                    DeleteCheckpoint(item.Folder);
                    deleted = true;
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogError(ex, "Could not delete the story bench checkpoints");
        }

        if (deleted)
        {
            CheckpointsChanged?.Invoke();
        }
    }

    /// <summary>Queues a checkpoint when the current story has a chapter none has been taken for. Does no file I/O.</summary>
    private void Evaluate()
    {
        if (_gate.IsHeldByCurrentThread || Current() is not { } entry || entry.Story.Chapters.Count == 0)
        {
            return;
        }

        if (Director is { } director && (director.IsWriting(entry.FrontierId) || director.IsRewriting(entry.FrontierId)))
        {
            return;
        }

        var story = entry.Story;
        var token = Token(entry.FrontierId, story.Id, story.PickedAt, story.Chapters.Count, story.CurrentChapter!);

        lock (_queueGate)
        {
            if (token == _queued)
            {
                return;
            }

            _queued = token;
            _tail = _tail.ContinueWith(_ => Take(token), CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
        }
    }

    private void Take(string token)
    {
        var taken = false;

        try
        {
            lock (_gate)
            {
                if (Current() is not { } entry
                    || Director is { } director && (director.IsWriting(entry.FrontierId) || director.IsRewriting(entry.FrontierId)))
                {
                    Forget(token);
                    return;
                }

                var story = entry.Story;
                var chapter = story.Chapters.Count;

                if (Token(entry.FrontierId, story.Id, story.PickedAt, chapter, story.CurrentChapter ?? string.Empty) != token)
                {
                    Forget(token);
                    return;
                }

                var meta = new Meta(
                    chapter,
                    entry.FrontierId,
                    story.Id,
                    story.PickedAt,
                    story.CurrentChapter!,
                    StageOf(story, chapter),
                    Director?.Clock() ?? DateTimeOffset.UtcNow);
                var root = CheckpointRoot();
                var existing = ReadAll(root);

                if (existing.Any(item => item.Meta.Chapter == chapter && item.Meta.Key == meta.Key && SameStory(item.Meta, story)))
                {
                    return;
                }

                foreach (var stale in existing.Where(item => item.Meta.Chapter >= chapter || !SameStory(item.Meta, story)))
                {
                    DeleteCheckpoint(stale.Folder);
                }

                var folder = Path.Combine(root, chapter.ToString(CultureInfo.InvariantCulture));

                CopyFiles(StoryFiles.In(_data), StoryFiles.In(folder));
                _files.WriteText(Path.Combine(folder, MetaFile), JsonSerializer.Serialize(meta, Json));
                taken = true;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogError(ex, "Could not take a story bench checkpoint");
            Forget(token);
        }

        if (taken)
        {
            CheckpointsChanged?.Invoke();
        }
    }

    /// <summary>The stage a checkpoint of <paramref name="story"/> names: a written story's beat of the chapter, any other's stage.</summary>
    private string StageOf(Story story, int chapter) =>
        story.IsWritten
            ? Director?.Catalog.Written(story.Id)?.Chapters.ElementAtOrDefault(chapter - 1) is { } written ? StoryClues.BeatName(written.Beat) : string.Empty
            : StoryClues.StageName(StoryClues.Stage(story));

    private void Forget(string token)
    {
        lock (_queueGate)
        {
            if (token == _queued)
            {
                _queued = null;
            }
        }
    }

    /// <summary>Abandons the restored chapter's adventure and pauses the story. Called after the stores have reread the restored files.</summary>
    private void PauseRestored(Meta meta, DateTimeOffset now)
    {
        if (_stories.Find(meta.FrontierId, meta.StoryId) is not { } restored)
        {
            return;
        }

        if (restored.CurrentChapter is { } key
            && _adventures.Find(meta.FrontierId, key) is { IsActive: true } adventure
            && _adventures.Save(meta.FrontierId, adventure with { AbandonedAt = now }) is { } refusal)
        {
            _logger.LogWarning("Could not abandon the restored chapter {Chapter}: {Refusal}", key, refusal);
        }

        var basis = restored.IsOff ? restored.SwitchedOn(meta.At) : restored;

        if (basis.State == StoryState.Paused)
        {
            basis = basis.Resumed(meta.At);
        }

        var spans = now > meta.At ? [.. basis.OffSpans, new StoryOffSpan(meta.At, now)] : basis.OffSpans;
        var rewound = (basis with { OffSpans = spans }).Rewound(meta.At, now).Paused(now);

        _stories.Update(meta.FrontierId, meta.StoryId, _ => rewound);
    }

    private (string FrontierId, Story Story)? Current()
    {
        foreach (var entry in _stories.All())
        {
            if (entry.Story.IsCurrent && !entry.Story.IsOff)
            {
                return entry;
            }
        }

        return null;
    }

    private IReadOnlyList<(Meta Meta, string Folder)> ReadAll(string root)
    {
        var found = new List<(Meta, string)>();

        foreach (var path in _files.Enumerate(root, MetaFile, recursive: true))
        {
            try
            {
                if (_files.ReadText(path) is { } text && JsonSerializer.Deserialize<Meta>(text, Json) is { } meta)
                {
                    found.Add((meta, Path.GetDirectoryName(path)!));
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                _logger.LogWarning(ex, "Skipped the unreadable checkpoint {Path}", path);
            }
        }

        return found;
    }

    private void DeleteCheckpoint(string folder)
    {
        _files.Delete(Path.Combine(folder, MetaFile));

        var files = StoryFiles.In(folder);

        _files.Delete(files.Stories);
        _files.Delete(files.Adventures);
        _files.Delete(files.Chapters);
    }

    /// <summary>Copies each of the three files, and removes the destination's when the source has none.</summary>
    private void CopyFiles(StoryFiles from, StoryFiles to)
    {
        CopyOrDelete(from.Stories, to.Stories);
        CopyOrDelete(from.Adventures, to.Adventures);
        CopyOrDelete(from.Chapters, to.Chapters);
    }

    private void CopyOrDelete(string from, string to)
    {
        if (_files.Stat(from) is null)
        {
            _files.Delete(to);
        }
        else
        {
            _files.Copy(from, to);
        }
    }

    private string CheckpointRoot() => Path.Combine(_data, Folder, CheckpointOwner, CheckpointFolder);

    private static bool SameStory(Meta meta, Story story) =>
        string.Equals(meta.StoryId, story.Id, StringComparison.OrdinalIgnoreCase) && meta.PickedAt == story.PickedAt;

    private static string Token(string frontierId, string storyId, DateTimeOffset pickedAt, int chapter, string key) =>
        string.Join('|', frontierId, storyId, pickedAt.UtcTicks.ToString(CultureInfo.InvariantCulture), chapter.ToString(CultureInfo.InvariantCulture), key);

    private sealed record StoryFiles(string Stories, string Adventures, string Chapters)
    {
        public static StoryFiles In(string folder) => new(
            Path.Combine(folder, "story.json"),
            Path.Combine(folder, "adventures.json"),
            Path.Combine(folder, "story-chapters.jsonl"));
    }

    private sealed record Meta(int Chapter, string FrontierId, string StoryId, DateTimeOffset PickedAt, string Key, string Stage, DateTimeOffset At);
}
