using System.Text;
using D47.Core.Conversation;
using D47.Core.Storage;
using Microsoft.Extensions.Logging;

namespace D47.Core.Audio;

/// <summary>
/// The genres of the sung songs <c>tools/music/with-lyrics.py</c> makes: read from its ledger, and removed from new
/// songs by a line in <see cref="RemovedFile"/>. <paramref name="source"/> is the generator's data folder, or null
/// when this PC has none. Safe to call from any thread.
/// </summary>
public sealed class SungGenres(Func<string?> source, IFileSystem files, ILogger<SungGenres> logger)
{
    public const string LedgerFile = "with-lyrics.tsv";

    /// <summary>One genre a line; <c>with-lyrics.py</c> makes no song in a genre listed here.</summary>
    public const string RemovedFile = "genres-removed.txt";

    /// <summary>The only theme whose songs have a recorded genre.</summary>
    private const string Theme = "journals";

    private readonly Lock _gate = new();

    /// <summary>
    /// Thumbs down the playing track and returns the reply. When that deleted a sung song with a recorded genre, the
    /// reply ends by asking whether to remove the genre, and <paramref name="offers"/> holds the question.
    /// </summary>
    public async Task<string> ThumbsDownAsync(AmbientMusic music, bool queueLibrary, OfferWindow offers)
    {
        ArgumentNullException.ThrowIfNull(music);
        ArgumentNullException.ThrowIfNull(offers);

        var down = music.ThumbsDown(queueLibrary);

        // The ledger is several megabytes, so it is read on the pool.
        if (down.Deleted is not { } deleted
            || await Task.Run(() => ToRemove(deleted)).ConfigureAwait(false) is not { } genre)
        {
            return down.Said;
        }

        offers.Open(new Offer(
            [new OfferChoice("remove that genre", new OfferTarget.Answer(() => new OfferAnswer(Remove(genre))))],
            Declined: $"Kept {genre}."));

        return $"{down.Said} Remove {genre} from the genres?";
    }

    /// <summary>The genre recorded for a song, or null when there is none to ask about.</summary>
    private string? ToRemove(string path)
    {
        if (Folder() is not { } folder)
        {
            return null;
        }

        try
        {
            using var stream = files.OpenRead(Path.Combine(folder, LedgerFile));

            if (stream is null)
            {
                return null;
            }

            using var ledger = new StreamReader(stream, Encoding.UTF8);
            var genre = GenreOf(ledger, Path.GetFileName(Path.GetDirectoryName(path)) ?? string.Empty, Path.GetFileName(path));

            return genre is null || IsRemoved(files.ReadText(Path.Combine(folder, RemovedFile)), genre) ? null : genre;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "The genre of a deleted song could not be read");
            return null;
        }
    }

    /// <summary>Adds the genre to <see cref="RemovedFile"/> and says whether it was removed.</summary>
    private string Remove(string genre)
    {
        try
        {
            var folder = Folder() ?? throw new IOException("The music source folder is not set.");
            var path = Path.Combine(folder, RemovedFile);

            lock (_gate)
            {
                var listed = files.ReadText(path) ?? string.Empty;

                if (!IsRemoved(listed, genre))
                {
                    files.AppendText(path, $"{(listed.Length == 0 || listed.EndsWith('\n') ? "" : "\n")}{genre}\n");
                }
            }

            return $"Removed {genre}. No new songs will use it.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "The genre {Genre} could not be removed", genre);
            return $"The genre {genre} was not removed, because {RemovedFile} could not be written.";
        }
    }

    private string? Folder() => source() is { } set && !string.IsNullOrWhiteSpace(set) ? set.Trim() : null;

    private static bool IsRemoved(string? listed, string genre) =>
        (listed ?? string.Empty).Split('\n').Any(line => string.Equals(line.Trim(), genre, StringComparison.OrdinalIgnoreCase));

    /// <summary>The style of the journals song in this folder and file, or null when it has no row or no style.</summary>
    private static string? GenreOf(TextReader ledger, string folder, string file)
    {
        using var rows = Rows(ledger).GetEnumerator();

        if (!rows.MoveNext())
        {
            return null;
        }

        var header = rows.Current;
        var (themeAt, folderAt, fileAt, styleAt) =
            (header.IndexOf("theme"), header.IndexOf("folder"), header.IndexOf("file"), header.IndexOf("style"));

        if (themeAt < 0 || folderAt < 0 || fileAt < 0 || styleAt < 0)
        {
            return null;
        }

        while (rows.MoveNext())
        {
            var row = rows.Current;

            if (row.Count == header.Count
                && string.Equals(row[folderAt], folder, StringComparison.OrdinalIgnoreCase)
                && string.Equals(row[fileAt], file, StringComparison.OrdinalIgnoreCase))
            {
                return row[themeAt] == Theme && row[styleAt].Trim() is { Length: > 0 } genre ? genre : null;
            }
        }

        return null;
    }

    /// <summary>
    /// The rows of a tab-separated file as Python's <c>csv</c> module writes it: a field may be quoted, and a quoted
    /// field may hold tabs, line breaks and doubled quotes.
    /// </summary>
    private static IEnumerable<List<string>> Rows(TextReader reader)
    {
        var row = new List<string>();
        var field = new StringBuilder();
        var quoted = false;

        while (reader.Read() is var read and >= 0)
        {
            var next = (char)read;

            if (quoted)
            {
                if (next != '"')
                {
                    field.Append(next);
                }
                else if (reader.Peek() == '"')
                {
                    reader.Read();
                    field.Append('"');
                }
                else
                {
                    quoted = false;
                }
            }
            else if (next == '"' && field.Length == 0)
            {
                quoted = true;
            }
            else if (next is '\t' or '\n')
            {
                row.Add(field.ToString());
                field.Clear();

                if (next == '\n')
                {
                    yield return row;
                    row = [];
                }
            }
            else if (next != '\r')
            {
                field.Append(next);
            }
        }

        if (field.Length > 0 || row.Count > 0)
        {
            row.Add(field.ToString());
            yield return row;
        }
    }
}
