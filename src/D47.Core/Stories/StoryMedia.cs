using System.IO.Compression;
using System.Text.RegularExpressions;
using D47.Core.Storage;

namespace D47.Core.Stories;

/// <summary>
/// The recording a written story's line plays: the line's id in the media file of <paramref name="Story"/>, empty when the
/// story has no such line, and the signal strength, 0 to 1, of the comms link it is heard through, null for in person.
/// </summary>
public sealed record StoryRecording(string Story, string Line, double? Link = null);

/// <summary>A written story's media file, <c>&lt;id&gt;.media.zip</c>: <c>&lt;line id&gt;.mp3</c> and <c>&lt;picture id&gt;.jpg</c>.</summary>
public static partial class StoryMedia
{
    public const string Extension = ".media.zip";

    private const string RecordingExtension = ".mp3";

    private const string PictureExtension = ".jpg";

    /// <summary>The picture name of a line's own picture, whose file is written to the stories folder when the media file lands.</summary>
    public static string PictureName(string storyId, string pictureId) => $"{storyId}.{pictureId}";

    /// <summary>The MP3 of <paramref name="recording"/>, or null when the media file is missing or has none.</summary>
    /// <exception cref="InvalidDataException">The media file is not a zip.</exception>
    public static byte[]? Read(IFileSystem files, string folder, StoryRecording recording)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(recording);

        if (recording.Line.Length == 0)
        {
            return null;
        }

        using var stream = files.OpenRead(Path.Combine(folder, recording.Story + Extension));

        if (stream is null)
        {
            return null;
        }

        using var zip = new ZipArchive(stream, ZipArchiveMode.Read);

        return zip.GetEntry(recording.Line + RecordingExtension) is { } entry ? Bytes(entry) : null;
    }

    /// <summary>The MP3 of <paramref name="recording"/> of the unpublished <paramref name="story"/>, or null when it has none yet.</summary>
    public static byte[]? Read(IFileSystem files, UnpublishedStory story, StoryRecording recording)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(story);
        ArgumentNullException.ThrowIfNull(recording);

        return recording.Line.Length == 0 || !recording.Line.All(character => char.IsAsciiLetterOrDigit(character) || character is '_' or '-')
            ? null
            : files.ReadBytes(story.RecordingFile(recording.Line));
    }

    /// <summary>Each line picture in the media file <paramref name="stream"/> of <paramref name="storyId"/>, by its picture name; an entry in a folder is left out.</summary>
    /// <exception cref="InvalidDataException">The stream is not a zip.</exception>
    public static IEnumerable<(string Picture, byte[] Bytes)> Pictures(Stream stream, string storyId)
    {
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);

        foreach (var entry in zip.Entries.Where(entry => PictureFile().IsMatch(entry.FullName)))
        {
            yield return (PictureName(storyId, entry.FullName[..^PictureExtension.Length]), Bytes(entry));
        }
    }

    private static byte[] Bytes(ZipArchiveEntry entry)
    {
        using var packed = entry.Open();
        using var bytes = new MemoryStream();
        packed.CopyTo(bytes);
        return bytes.ToArray();
    }

    [GeneratedRegex(@"^[A-Za-z0-9_-]+\.jpg$")]
    private static partial Regex PictureFile();
}
