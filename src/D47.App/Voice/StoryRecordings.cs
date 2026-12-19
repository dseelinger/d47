using D47.Core.Audio;
using D47.Core.Storage;
using D47.Core.Stories;
using Microsoft.Extensions.Logging;

namespace D47.App.Voice;

/// <summary>
/// Reads a written story's recordings out of its media file, ready for the speech channel: decoded, levelled, and put
/// through the comms link a line is heard over. Reads the disk, so call it off the UI and tick threads.
/// </summary>
internal sealed class StoryRecordings(
    IFileSystem files, string folder, Func<byte[], string, AudioClip?> decode, ILogger logger, Func<string, UnpublishedStory?>? unpublished = null)
{
    /// <summary>The line's recording, or null, logged, when the story has none for it or it cannot be decoded.</summary>
    public AudioClip? Read(StoryRecording recording)
    {
        ArgumentNullException.ThrowIfNull(recording);

        byte[]? bytes;

        try
        {
            bytes = unpublished?.Invoke(recording.Story) is { } story
                ? StoryMedia.Read(files, story, recording)
                : StoryMedia.Read(files, folder, recording);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            logger.LogWarning("The media file of story {StoryId} could not be read ({Error}).", recording.Story, ex.GetType().Name);
            return null;
        }

        if (bytes is null)
        {
            logger.LogWarning("Story {StoryId} has no recording for line {LineId}.", recording.Story, recording.Line.Length > 0 ? recording.Line : "(unknown)");
            return null;
        }

        if (decode(bytes, $"{recording.Story}/{recording.Line}") is not { } clip)
        {
            logger.LogWarning("The recording of line {LineId} of story {StoryId} could not be decoded.", recording.Line, recording.Story);
            return null;
        }

        var levelled = SpeechLeveller.Apply(clip);
        return recording.Link is { } strength ? RadioVoice.Apply(levelled, strength) : levelled;
    }
}
