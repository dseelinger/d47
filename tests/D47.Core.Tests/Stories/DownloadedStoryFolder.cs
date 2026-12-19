using System.IO.Compression;
using System.Text.Json;
using D47.Core.Storage;
using D47.Core.Stories;

namespace D47.Core.Tests.Stories;

/// <summary>A <c>data\stories</c> folder in memory, written the way the release publishes it.</summary>
internal sealed class DownloadedStoryFolder
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public MemoryFileSystem Files { get; } = new();

    public string Path { get; } = @"C:\d47-test\data\stories";

    public StoryCatalog Load(Microsoft.Extensions.Logging.ILogger? logger = null) => StoryCatalog.Load(Files, Path, logger);

    public void WriteIndex(params StoryCard[] cards) => WriteIndex(JsonSerializer.Serialize(cards, Json));

    public void WriteIndex(string text) => Files.WriteText(System.IO.Path.Combine(Path, StoryCatalog.IndexFile), text);

    /// <summary>Writes both of the story's files, the media file with these entries.</summary>
    public void WriteStory(WrittenStory story, params (string Name, byte[] Bytes)[] media)
    {
        WriteSealed(story);
        WriteMedia(story.Id, media);
    }

    public void WriteMedia(string id, params (string Name, byte[] Bytes)[] entries)
    {
        using var packed = new MemoryStream();

        using (var zip = new ZipArchive(packed, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, bytes) in entries)
            {
                using var stream = zip.CreateEntry(name).Open();
                stream.Write(bytes);
            }
        }

        Files.WriteBytes(System.IO.Path.Combine(Path, id + StoryMedia.Extension), packed.ToArray());
    }

    public void WriteSealed(WrittenStory story) => WriteSealed(story.Id, WrittenStoryWorld.Sealed(story));

    public void WriteSealed(string id, string text) => Files.WriteText(System.IO.Path.Combine(Path, id + StoryCatalog.SealedExtension), text);
}
