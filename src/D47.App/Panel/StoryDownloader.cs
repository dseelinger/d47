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
/// the cast pictures it names and every story on disk whose card's <c>sealedSha256</c> differs from its file, a story's
/// own file when it is picked, and a running story's missing file at startup. Every fetch runs on the pool.
/// </summary>
public sealed partial class StoryDownloader
{
    /// <summary>Where stories are published. A breaking change to the story format moves the pin to the next tag.</summary>
    public const string Source = "https://github.com/dseelinger/d47/releases/download/stories-2/";

    private readonly string _folder;
    private readonly ILogger _logger;
    private readonly HttpClient _http;
    private readonly ConcurrentDictionary<string, Task<bool>> _inFlight = new(StringComparer.OrdinalIgnoreCase);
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

    /// <summary>Whether the file of <paramref name="id"/> is on disk.</summary>
    public bool IsOnDisk(string id) => SafeName(id) && File.Exists(Path.Combine(_folder, id + StoryCatalog.SealedExtension));

    /// <summary>Asks for the story list, the first time it is called in a session.</summary>
    public Task AskForList()
    {
        if (Interlocked.Exchange(ref _listAsked, 1) == 1)
        {
            return Task.CompletedTask;
        }

        return Task.Run(FetchListAsync);
    }

    /// <summary>Fetches the file of <paramref name="id"/>. True when the story is on disk and can be played.</summary>
    public Task<bool> FetchStory(string id) =>
        SafeName(id) ? _inFlight.GetOrAdd(id, key => Task.Run(() => FetchStoryAsync(key))) : Task.FromResult(false);

    /// <summary>Fetches each story in <paramref name="ids"/> that is not on disk.</summary>
    public Task FetchMissing(IEnumerable<string> ids)
    {
        var stories = ids.Where(id => SafeName(id) && !IsOnDisk(id)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        return stories.Count == 0
            ? Task.CompletedTask
            : Task.Run(async () =>
            {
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

        List<string> listed;
        List<(string Id, string Hash)> hashes;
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

                listed = CastPictureNames(document.RootElement);
                hashes = SealedHashes(document.RootElement);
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

        RaiseListFetched(published);

        var safe = listed.Where(SafeName).Distinct(StringComparer.Ordinal).ToList();

        if (safe.Count < listed.Distinct(StringComparer.Ordinal).Count())
        {
            _logger.LogInformation("The story list names a cast picture that is not a file name.");
        }

        try
        {
            await FetchNamedPicturesAsync(safe).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogInformation("The list's cast pictures could not be stored ({Error}).", ex.GetType().Name);
        }

        foreach (var (id, hash) in hashes.Where(pair => SafeName(pair.Id)))
        {
            if (IsOnDisk(id) && !Holds(id, hash))
            {
                _logger.LogInformation("Story {StoryId} was published again; fetching it.", id);
                await FetchStory(id).ConfigureAwait(false);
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

    /// <summary>Each card's id and <c>sealedSha256</c>; a card without both strings contributes none.</summary>
    private static List<(string Id, string Hash)> SealedHashes(JsonElement list) =>
    [
        .. list.EnumerateArray()
            .Where(card => card.ValueKind == JsonValueKind.Object
                && card.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.String
                && card.TryGetProperty("sealedSha256", out var hash) && hash.ValueKind == JsonValueKind.String)
            .Select(card => (card.GetProperty("id").GetString()!, card.GetProperty("sealedSha256").GetString()!)),
    ];

    /// <summary>Whether the file of <paramref name="id"/> on disk has the SHA-256 <paramref name="hash"/>; true when it cannot be read.</summary>
    private bool Holds(string id, string hash)
    {
        try
        {
            var held = SHA256.HashData(File.ReadAllBytes(Path.Combine(_folder, id + StoryCatalog.SealedExtension)));
            return string.Equals(Convert.ToHexStringLower(held), hash, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogInformation("Story {StoryId}: the file on disk could not be read to compare ({Error}).", id, ex.GetType().Name);
            return true;
        }
    }

    /// <summary>Every name in each card's <c>castPictures</c>; a card or entry of another shape contributes none.</summary>
    private static List<string> CastPictureNames(JsonElement list)
    {
        var names = new List<string>();

        foreach (var card in list.EnumerateArray())
        {
            if (card.ValueKind != JsonValueKind.Object
                || !card.TryGetProperty("castPictures", out var pictures)
                || pictures.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            names.AddRange(pictures.EnumerateArray().Where(name => name.ValueKind == JsonValueKind.String).Select(name => name.GetString()!));
        }

        return names;
    }

    private async Task<bool> FetchStoryAsync(string id)
    {
        try
        {
            return await FetchFilesAsync(id).ConfigureAwait(false);
        }
        finally
        {
            _inFlight.TryRemove(id, out _);
        }
    }

    private async Task<bool> FetchFilesAsync(string id)
    {
        var sealedFile = id + StoryCatalog.SealedExtension;
        var hiddenPartial = await GetAsync(sealedFile).ConfigureAwait(false);

        if (hiddenPartial is null)
        {
            return false;
        }

        try
        {
            if (WrittenStory.Unseal(await File.ReadAllTextAsync(hiddenPartial, Encoding.ASCII).ConfigureAwait(false), id) is null)
            {
                _logger.LogInformation("Story {StoryId}: the downloaded file does not hold a story that can be played.", id);
                Discard(hiddenPartial);
                return false;
            }

            File.Move(hiddenPartial, Path.Combine(_folder, sealedFile), overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogInformation("Story {StoryId} could not be downloaded ({Error}).", id, ex.GetType().Name);
            Discard(hiddenPartial);
            return false;
        }

        _logger.LogInformation("Story {StoryId} downloaded.", id);
        Raise();
        return true;
    }

    /// <summary>Fetches each of <paramref name="names"/> not on disk. Returns how many landed, or null when a fetch failed.</summary>
    private async Task<int?> FetchNamedPicturesAsync(IEnumerable<string> names)
    {
        var landed = 0;

        foreach (var picture in names)
        {
            var file = picture + ".jpg";
            var notFound = false;

            if (File.Exists(Path.Combine(_folder, file)))
            {
                continue;
            }

            var picturePartial = await GetAsync(file, noFile => notFound = noFile).ConfigureAwait(false);

            if (picturePartial is null)
            {
                if (notFound)
                {
                    continue;
                }

                return null;
            }

            File.Move(picturePartial, Path.Combine(_folder, file), overwrite: true);
            landed++;
        }

        return landed;
    }

    /// <summary>Fetches <paramref name="file"/> to a temporary file in the stories folder, and returns its path, or null. <paramref name="missing"/> is told when the release answered 404.</summary>
    private async Task<string?> GetAsync(string file, Action<bool>? missing = null)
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
                await response.Content.CopyToAsync(target, CancellationToken.None).ConfigureAwait(false);
            }

            return partial;
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or UnauthorizedAccessException or TaskCanceledException)
        {
            _logger.LogInformation("Stock story file {File} could not be fetched ({Error}).", file, ex.GetType().Name);
            Discard(partial);
            return null;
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

    private static void Discard(string partial)
    {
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
