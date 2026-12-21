using System.Collections.Concurrent;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using D47.Core.Stories;
using Microsoft.Extensions.Logging;

namespace D47.App.Panel;

/// <summary>
/// Fetches stock stories from the <c>stories-2</c> release into <c>data\stories\</c>: the list once per session with
/// the covers and cast pictures it names and every story on disk with a file that differs from the SHA-256 on its card, a
/// story's text and media file when its page opens or it is picked, and a running story's missing files at startup. Every
/// fetch runs on the pool. The app also asks for the list at startup, while a story waits for its next chapter to be published.
/// </summary>
public sealed partial class StoryDownloader
{
    /// <summary>Where stories are published. A breaking change to the story format moves the pin to the next tag.</summary>
    public const string Source = "https://github.com/dseelinger/d47/releases/download/stories-2/";

    /// <summary>How long a download may receive nothing before it is given up.</summary>
    private static readonly TimeSpan Stalled = TimeSpan.FromSeconds(60);

    private readonly string _folder;
    private readonly ILogger _logger;
    private readonly HttpClient _http;
    private readonly Lock _gate = new();
    private readonly Dictionary<string, Task<bool>> _inFlight = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, int> _progress = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, bool> _missing = new(StringComparer.OrdinalIgnoreCase);
    private readonly TaskCompletionSource<bool> _listRead = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _listAsked;

    /// <param name="folder"><c>AppPaths.Stories</c>.</param>
    public StoryDownloader(string folder, ILogger logger, HttpMessageHandler? handler = null)
    {
        _folder = folder;
        _logger = logger;
        _http = handler is null ? new HttpClient() : new HttpClient(handler);
        _http.Timeout = TimeSpan.FromSeconds(90);
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("d47-stories");
    }

    /// <summary>Raised on a background thread after a file has landed, once the story files it belongs to are all in place.</summary>
    public event Action? Landed;

    /// <summary>Raised on a background thread with the ids of the written stories on a list fetched in this session, once it is on disk.</summary>
    public event Action<IReadOnlyList<string>>? ListFetched;

    /// <summary>Raised on a background thread with a story's id as its download starts, as more of its media file arrives, and as it ends.</summary>
    public event Action<string>? Progressed;

    /// <summary>Whether a story is read from the maintainer's folder, so it is not on the list and never downloaded.</summary>
    public Func<string, bool> IsLocal { get; set; } = _ => false;

    /// <summary>Whether the text and the media file of <paramref name="id"/> are on disk.</summary>
    public bool IsOnDisk(string id) => SafeName(id) && File.Exists(SealedPath(id)) && File.Exists(MediaPath(id));

    /// <summary>Whether the files of <paramref name="id"/> are being downloaded.</summary>
    public bool IsFetching(string id)
    {
        lock (_gate)
        {
            return _inFlight.ContainsKey(id);
        }
    }

    /// <summary>The whole percent of the media file of <paramref name="id"/> received so far; null when none is arriving, or its length is not known.</summary>
    public int? Percent(string id) => _progress.TryGetValue(id, out var percent) ? percent : null;

    private string SealedPath(string id) => Path.Combine(_folder, id + StoryCatalog.SealedExtension);

    private string MediaPath(string id) => Path.Combine(_folder, id + StoryMedia.Extension);

    /// <summary>Asks for the story list, the first time it is called in a session.</summary>
    public Task AskForList()
    {
        if (Interlocked.Exchange(ref _listAsked, 1) == 1)
        {
            return Task.CompletedTask;
        }

        return Task.Run(async () =>
        {
            try
            {
                await FetchListAsync().ConfigureAwait(false);
            }
            finally
            {
                _listRead.TrySetResult(false);
            }
        });
    }

    /// <summary>Fetches the files of <paramref name="id"/>. True when the story is on disk and can be played.</summary>
    public Task<bool> FetchStory(string id)
    {
        if (!SafeName(id))
        {
            return Task.FromResult(false);
        }

        if (IsLocal(id))
        {
            return Task.FromResult(true);
        }

        lock (_gate)
        {
            return _inFlight.TryGetValue(id, out var running) ? running : _inFlight[id] = Task.Run(() => FetchStoryAsync(id));
        }
    }

    /// <summary>Fetches each story in <paramref name="ids"/> that is not on disk; one that fails is tried again once the list is fetched.</summary>
    public Task FetchMissing(IEnumerable<string> ids)
    {
        var stories = ids.Where(id => SafeName(id) && !IsLocal(id) && !IsOnDisk(id)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        return stories.Count == 0
            ? Task.CompletedTask
            : Task.Run(async () =>
            {
                foreach (var id in stories)
                {
                    _missing[id] = true;
                }

                foreach (var id in stories)
                {
                    await FetchStory(id).ConfigureAwait(false);
                }
            });
    }

    private async Task FetchListAsync()
    {
        var partial = await GetAsync(StoryCatalog.IndexFile).ConfigureAwait(false);

        if (partial is null)
        {
            return;
        }

        Dictionary<string, string?> pictures;
        List<Listed> stories;
        List<string> published;

        try
        {
            using (var stream = File.OpenRead(partial))
            using (var document = await JsonDocument.ParseAsync(stream).ConfigureAwait(false))
            {
                if (document.RootElement.ValueKind != JsonValueKind.Array)
                {
                    throw new JsonException("The story list is not an array.");
                }

                pictures = Pictures(document.RootElement);
                stories = Stories(document.RootElement);
                published = WrittenIds(document.RootElement);
            }

            File.Move(partial, Path.Combine(_folder, StoryCatalog.IndexFile), overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            _logger.LogInformation("The story list could not be used ({Error}); the copy on disk stays.", ex.GetType().Name);
            Discard(partial);
            return;
        }

        _listRead.TrySetResult(true);
        RaiseListFetched(published);

        var safe = pictures.Where(picture => SafeName(picture.Key)).ToDictionary(StringComparer.Ordinal);

        if (safe.Count < pictures.Count)
        {
            _logger.LogInformation("The story list names a picture that is not a file name.");
        }

        try
        {
            await FetchNamedPicturesAsync(safe).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogInformation("The list's pictures could not be stored ({Error}).", ex.GetType().Name);
        }

        foreach (var story in stories.Where(story => IsOnDisk(story.Id) || (SafeName(story.Id) && _missing.ContainsKey(story.Id))))
        {
            if (!IsCurrent(SealedPath(story.Id), story.Sealed) || !IsCurrent(MediaPath(story.Id), story.Media))
            {
                _logger.LogInformation("Story {StoryId} is missing or was published again; fetching it.", story.Id);
                await FetchStory(story.Id).ConfigureAwait(false);
            }
        }

        Raise();
    }

    /// <summary>The id of each card of <see cref="StoryCard.WrittenFormat"/>.</summary>
    private static List<string> WrittenIds(JsonElement list) =>
    [
        .. list.EnumerateArray()
            .Where(card => card.ValueKind == JsonValueKind.Object
                && card.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.String
                && card.TryGetProperty("format", out var format) && format.ValueKind == JsonValueKind.Number
                && format.TryGetInt32(out var number) && number == StoryCard.WrittenFormat)
            .Select(card => card.GetProperty("id").GetString()!),
    ];

    /// <summary>A card's id and the SHA-256 it gives each of the story's two files, null where it gives none.</summary>
    private sealed record Listed(string Id, string? Sealed, string? Media);

    private static List<Listed> Stories(JsonElement list) =>
    [
        .. list.EnumerateArray()
            .Where(card => TextOf(card, "id") is not null)
            .Select(card => new Listed(TextOf(card, "id")!, TextOf(card, "sealedSha256"), TextOf(card, "mediaSha256"))),
    ];

    /// <summary>
    /// The cover and every cast picture each card names, with the SHA-256 in its <c>pictureSha256</c>, null where that has none;
    /// a card or entry of another shape contributes none.
    /// </summary>
    private static Dictionary<string, string?> Pictures(JsonElement list)
    {
        var pictures = new Dictionary<string, string?>(StringComparer.Ordinal);

        foreach (var card in list.EnumerateArray().Where(card => card.ValueKind == JsonValueKind.Object))
        {
            var cast = card.TryGetProperty("castPictures", out var named) && named.ValueKind == JsonValueKind.Array
                ? named.EnumerateArray().Where(name => name.ValueKind == JsonValueKind.String).Select(name => name.GetString()!)
                : [];
            var hashes = card.TryGetProperty("pictureSha256", out var given) ? given : default;

            foreach (var name in TextOf(card, "cover") is { } cover ? cast.Prepend(cover) : cast)
            {
                pictures[name] = TextOf(hashes, name);
            }
        }

        return pictures;
    }

    /// <summary>The string <paramref name="name"/> of an object; null for any other shape.</summary>
    private static string? TextOf(JsonElement card, string name) =>
        card.ValueKind == JsonValueKind.Object && card.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private async Task<bool> FetchStoryAsync(string id)
    {
        RaiseProgressed(id);
        var listRead = _listRead.Task.IsCompleted;

        try
        {
            if (await FetchFilesAsync(id).ConfigureAwait(false))
            {
                return true;
            }

            // The card came from an earlier session's list while this session's was on its way.
            return !listRead
                && Volatile.Read(ref _listAsked) == 1
                && await _listRead.Task.ConfigureAwait(false)
                && await FetchFilesAsync(id).ConfigureAwait(false);
        }
        finally
        {
            _progress.TryRemove(id, out _);

            lock (_gate)
            {
                _inFlight.Remove(id);
            }

            RaiseProgressed(id);
        }
    }

    /// <summary>
    /// Fetches whichever of the story's two files is missing or differs from its card, and puts them in place together, the
    /// media file and the pictures in it first.
    /// </summary>
    private async Task<bool> FetchFilesAsync(string id)
    {
        if (await ListedOnDiskAsync(id).ConfigureAwait(false) is not { Media: { } mediaHash } card)
        {
            _logger.LogInformation("Story {StoryId}: the story list gives no SHA-256 for its media file, so it is not downloaded.", id);
            return false;
        }

        string? text = null;
        string? media = null;

        try
        {
            if (card.Sealed is null || !IsCurrent(SealedPath(id), card.Sealed))
            {
                text = await GetAsync(id + StoryCatalog.SealedExtension).ConfigureAwait(false);

                if (text is null || !Matches(id, text, card.Sealed) || !await HoldsStoryAsync(id, text).ConfigureAwait(false))
                {
                    return false;
                }
            }

            if (!IsCurrent(MediaPath(id), mediaHash))
            {
                media = await GetAsync(id + StoryMedia.Extension, progress: share => Progressing(id, share)).ConfigureAwait(false);

                if (media is null || !Matches(id, media, mediaHash))
                {
                    return false;
                }

                await KeepPicturesAsync(id, media).ConfigureAwait(false);
                File.Move(media, MediaPath(id), overwrite: true);
            }

            if (text is not null)
            {
                File.Move(text, SealedPath(id), overwrite: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            _logger.LogInformation("Story {StoryId} could not be downloaded ({Error}).", id, ex.GetType().Name);
            return false;
        }
        finally
        {
            Discard(text);
            Discard(media);
        }

        _logger.LogInformation("Story {StoryId} downloaded.", id);
        Raise();
        return true;
    }

    private async Task<bool> HoldsStoryAsync(string id, string file)
    {
        if (WrittenStory.Unseal(await File.ReadAllTextAsync(file, Encoding.ASCII).ConfigureAwait(false), id) is not null)
        {
            return true;
        }

        _logger.LogInformation("Story {StoryId}: the downloaded file does not hold a story that can be played.", id);
        return false;
    }

    /// <summary>Writes each line picture in the media file beside the story's other files, replacing one of the same name.</summary>
    private async Task KeepPicturesAsync(string id, string media)
    {
        await using var stream = File.OpenRead(media);

        foreach (var (picture, bytes) in StoryMedia.Pictures(stream, id))
        {
            var partial = Path.Combine(_folder, picture + ".jpg.part");
            await File.WriteAllBytesAsync(partial, bytes).ConfigureAwait(false);
            File.Move(partial, Path.Combine(_folder, picture + ".jpg"), overwrite: true);
        }
    }

    /// <summary>The card of <paramref name="id"/> on the list on disk, or null.</summary>
    private async Task<Listed?> ListedOnDiskAsync(string id)
    {
        try
        {
            await using var stream = OpenShared(Path.Combine(_folder, StoryCatalog.IndexFile));
            using var document = await JsonDocument.ParseAsync(stream).ConfigureAwait(false);

            return document.RootElement.ValueKind == JsonValueKind.Array
                ? Stories(document.RootElement).FirstOrDefault(card => string.Equals(card.Id, id, StringComparison.OrdinalIgnoreCase))
                : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    /// <summary>Whether a file is on disk and has the SHA-256 <paramref name="hash"/>, or any content when that is null; true when it cannot be read.</summary>
    private bool IsCurrent(string path, string? hash)
    {
        if (!File.Exists(path))
        {
            return false;
        }

        try
        {
            return hash is null || string.Equals(HashOf(path), hash, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogInformation("{File} could not be read to compare ({Error}).", Path.GetFileName(path), ex.GetType().Name);
            return true;
        }
    }

    /// <summary>Whether a downloaded file has the SHA-256 its card gives; a card that gives none is not checked.</summary>
    private bool Matches(string id, string partial, string? hash)
    {
        if (hash is null || string.Equals(HashOf(partial), hash, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        _logger.LogInformation("{Name}: the downloaded file {File} does not have the SHA-256 its card gives.", id, Path.GetFileNameWithoutExtension(partial));
        return false;
    }

    private static string HashOf(string path)
    {
        using var stream = OpenShared(path);
        return Convert.ToHexStringLower(SHA256.HashData(stream));
    }

    /// <summary>Opens a file that another download may replace meanwhile.</summary>
    private static FileStream OpenShared(string path) => new(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);

    /// <summary>Fetches each picture not on disk, and each whose file differs from the SHA-256 given for it. Stops at a fetch that fails for any reason but a missing file.</summary>
    private async Task FetchNamedPicturesAsync(IReadOnlyDictionary<string, string?> pictures)
    {
        foreach (var (picture, hash) in pictures)
        {
            var file = picture + ".jpg";
            var notFound = false;

            if (IsCurrent(Path.Combine(_folder, file), hash))
            {
                continue;
            }

            var partial = await GetAsync(file, noFile => notFound = noFile).ConfigureAwait(false);

            if (partial is null)
            {
                if (notFound)
                {
                    continue;
                }

                return;
            }

            if (Matches(picture, partial, hash))
            {
                File.Move(partial, Path.Combine(_folder, file), overwrite: true);
            }
            else
            {
                Discard(partial);
            }
        }
    }

    /// <summary>
    /// Fetches <paramref name="file"/> to a temporary file in the stories folder, and returns its path, or null. <paramref name="missing"/>
    /// is told whether the release answered 404, and <paramref name="progress"/> the share received, when the release gives a length.
    /// </summary>
    private async Task<string?> GetAsync(string file, Action<bool>? missing = null, Action<double>? progress = null)
    {
        var partial = Path.Combine(_folder, file + ".part");

        try
        {
            Directory.CreateDirectory(_folder);

            using var response = await _http.GetAsync(
                Source + Uri.EscapeDataString(file), HttpCompletionOption.ResponseHeadersRead, CancellationToken.None).ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogInformation("No stock story file {File}: the stories release returned {Status}.", file, response.StatusCode);
                missing?.Invoke(response.StatusCode == HttpStatusCode.NotFound);
                return null;
            }

            await using (var target = File.Create(partial))
            {
                await ReceiveAsync(response.Content, target, progress).ConfigureAwait(false);
            }

            return partial;
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or UnauthorizedAccessException or OperationCanceledException)
        {
            _logger.LogInformation("Stock story file {File} could not be fetched ({Error}).", file, ex.GetType().Name);
            Discard(partial);
            return null;
        }
    }

    /// <summary>Copies a response to <paramref name="target"/>; cancelled once nothing arrives for <see cref="Stalled"/>.</summary>
    private static async Task ReceiveAsync(HttpContent content, FileStream target, Action<double>? progress)
    {
        var total = content.Headers.ContentLength;
        var received = 0L;
        var chunk = new byte[81_920];
        int read;

        using var stalled = new CancellationTokenSource(Stalled);
        await using var source = await content.ReadAsStreamAsync(stalled.Token).ConfigureAwait(false);

        while ((read = await source.ReadAsync(chunk, stalled.Token).ConfigureAwait(false)) > 0)
        {
            await target.WriteAsync(chunk.AsMemory(0, read), CancellationToken.None).ConfigureAwait(false);
            received += read;
            stalled.CancelAfter(Stalled);

            if (total is > 0)
            {
                progress?.Invoke((double)received / total.Value);
            }
        }
    }

    /// <summary>Records the share of a story's media file received, and raises <see cref="Progressed"/> as each whole percent is reached.</summary>
    private void Progressing(string id, double share)
    {
        var percent = (int)(Math.Clamp(share, 0, 1) * 100);

        if (_progress.TryGetValue(id, out var shown) && shown == percent)
        {
            return;
        }

        _progress[id] = percent;
        RaiseProgressed(id);
    }

    private void RaiseProgressed(string id)
    {
        try
        {
            Progressed?.Invoke(id);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Showing a story download's progress failed");
        }
    }

    private void RaiseListFetched(IReadOnlyList<string> published)
    {
        try
        {
            ListFetched?.Invoke(published);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Ending the runs of withdrawn stories failed");
        }
    }

    private void Raise()
    {
        try
        {
            Landed?.Invoke();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Redrawing after a story download failed");
        }
    }

    /// <summary>Deletes a temporary file that is still there; null is none.</summary>
    private static void Discard(string? partial)
    {
        if (partial is null)
        {
            return;
        }

        try
        {
            File.Delete(partial);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A leftover .part is untidy, not broken: nothing reads that name.
        }
    }

    /// <summary>A name made only of the characters of a story id, so a downloaded id cannot leave the stories folder.</summary>
    private static bool SafeName(string name) => name.Length > 0 && !name.Contains("..", StringComparison.Ordinal) && FileName().IsMatch(name);

    [GeneratedRegex(@"^[A-Za-z0-9._-]+$")]
    private static partial Regex FileName();
}
