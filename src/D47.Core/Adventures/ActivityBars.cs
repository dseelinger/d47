using System.Text.Json;
using D47.Core.Storage;
using Microsoft.Extensions.Logging;

namespace D47.Core.Adventures;

/// <summary>
/// The saved counts, per Commander, of the objectives they replaced, by <see cref="RefusedActivities"/> key. An activity
/// replaced <see cref="Threshold"/> times is barred from every later story chapter.
/// </summary>
public sealed class ActivityBars(string? path, IFileSystem fileSystem, ILogger logger)
{
    /// <summary>The replacements of one activity after which it is barred.</summary>
    public const int Threshold = 5;

    private sealed class DataFile
    {
        public Dictionary<string, Dictionary<string, int>> Changed { get; set; } = [];
    }

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    private readonly Lock _gate = new();

    private readonly Dictionary<string, Dictionary<string, int>> _changed = new(StringComparer.Ordinal);

    /// <summary>Reads the counts from <c>path</c>.</summary>
    public void Load()
    {
        if (path is null)
        {
            return;
        }

        try
        {
            if (fileSystem.ReadText(path) is not { } text)
            {
                return;
            }

            var file = JsonSerializer.Deserialize<DataFile>(text, Json);

            lock (_gate)
            {
                foreach (var (commander, counts) in file?.Changed ?? [])
                {
                    _changed[commander] = new Dictionary<string, int>(counts, StringComparer.Ordinal);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException or NotSupportedException)
        {
            logger.LogWarning(ex, "Could not read {Path}; no activity is barred", path);
        }
    }

    /// <summary>The keys the Commander has replaced <see cref="Threshold"/> times or more.</summary>
    public IReadOnlyList<string> Barred(string? commander)
    {
        lock (_gate)
        {
            return
            [
                .. _changed.GetValueOrDefault(commander ?? string.Empty, [])
                    .Where(pair => pair.Value >= Threshold)
                    .Select(pair => pair.Key)
                    .Order(StringComparer.Ordinal),
            ];
        }
    }
}
