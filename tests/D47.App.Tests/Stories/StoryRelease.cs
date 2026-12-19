using System.Collections.Concurrent;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using D47.App.Panel;
using D47.Core.Stories;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.App.Tests.Stories;

/// <summary>A stand-in for the stories release: serves files by name, counts requests, and can hold a response.</summary>
[Trait("Category", "Integration")]
internal sealed class StoryRelease : HttpMessageHandler
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    private readonly ConcurrentDictionary<string, byte[]> _files = new(StringComparer.Ordinal);
    private readonly ConcurrentQueue<string> _asked = new();
    private readonly ConcurrentBag<string> _failing = [];

    public StoryRelease() => Directory.CreateDirectory(Folder);

    /// <summary>Where the downloader writes.</summary>
    public string Folder { get; } = Path.Combine(Path.GetTempPath(), "d47-story-release-" + Guid.NewGuid().ToString("N"));

    /// <summary>When set, a request for a file ending in this suffix waits for the task before it is answered.</summary>
    public (string Suffix, Task Until)? Hold { get; set; }

    public IReadOnlyCollection<string> Asked => [.. _asked];

    public void Fail(string file) => _failing.Add(file);

    public void Serve(string file, byte[] bytes) => _files[file] = bytes;

    /// <summary>Puts a list on the install's disk, as an earlier session's fetch left it.</summary>
    public void ListOnDisk(params StoryCard[] cards) =>
        File.WriteAllBytes(Path.Combine(Folder, StoryCatalog.IndexFile), JsonSerializer.SerializeToUtf8Bytes(cards, Json));

    public void ServeIndex(params StoryCard[] cards) => Serve(StoryCatalog.IndexFile, JsonSerializer.SerializeToUtf8Bytes(cards, Json));

    /// <summary>Serves both of a story's files.</summary>
    public void ServeStory(WrittenStory story, byte[]? media = null)
    {
        ServeSealed(story);
        Serve(story.Id + StoryMedia.Extension, media ?? Media());
    }

    /// <summary>A media file holding these entries.</summary>
    public static byte[] Media(params (string Name, byte[] Bytes)[] entries)
    {
        using var packed = new MemoryStream();

        using (var zip = new ZipArchive(packed, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, bytes) in entries)
            {
                // A fixed time, so the same entries are the same bytes.
                var entry = zip.CreateEntry(name);
                entry.LastWriteTime = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
                using var stream = entry.Open();
                stream.Write(bytes);
            }
        }

        return packed.ToArray();
    }

    public static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    public void ServeSealed(WrittenStory story) => Serve(story.Id + StoryCatalog.SealedExtension, Sealed(story));

    /// <summary>The bytes of <paramref name="story"/>'s <c>.sealed</c> file.</summary>
    public static byte[] Sealed(WrittenStory story)
    {
        using var packed = new MemoryStream();

        using (var deflate = new DeflateStream(packed, CompressionLevel.Optimal, leaveOpen: true))
        {
            deflate.Write(Encoding.UTF8.GetBytes(StoryDocument.StoryJson(story)));
        }

        return Encoding.ASCII.GetBytes(Convert.ToBase64String(packed.ToArray()));
    }

    public StoryDownloader Downloader() =>
        new(Folder, NullLogger.Instance, this);

    public void Clean()
    {
        if (Directory.Exists(Folder))
        {
            Directory.Delete(Folder, recursive: true);
        }
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var file = Uri.UnescapeDataString(request.RequestUri!.AbsolutePath.Split('/')[^1]);
        _asked.Enqueue(file);

        if (Hold is { } hold && file.EndsWith(hold.Suffix, StringComparison.Ordinal))
        {
            await hold.Until.ConfigureAwait(false);
        }

        if (_failing.Contains(file))
        {
            return new HttpResponseMessage(HttpStatusCode.InternalServerError);
        }

        return _files.TryGetValue(file, out var bytes)
            ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) }
            : new HttpResponseMessage(HttpStatusCode.NotFound);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (disposing)
        {
            Clean();
        }
    }
}
