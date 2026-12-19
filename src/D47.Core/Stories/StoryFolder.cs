using System.Text.Json;
using D47.Core.Storage;

namespace D47.Core.Stories;

/// <summary>
/// A story built from the author's folder and not yet published: its card, its text, and where its recordings and
/// pictures are, in the folder's <c>build</c> folder.
/// </summary>
public sealed record UnpublishedStory(StoryCard Card, WrittenStory Story, string Build)
{
    /// <summary>Where the recording of line <paramref name="line"/> is.</summary>
    public string RecordingFile(string line) => Path.Combine(Build, StoryFolder.MediaFolder, line + ".mp3");

    /// <summary>
    /// The files <paramref name="picture"/> may be in, nearest first: the cover, else a line picture, then a cast portrait.
    /// Empty when the name is not one of this story's pictures.
    /// </summary>
    public IReadOnlyList<string> PictureFiles(string picture)
    {
        var prefix = Card.Id + ".";

        if (!picture.StartsWith(prefix, StringComparison.Ordinal) || !Interface.SpeakerPictures.IsName(picture))
        {
            return [];
        }

        if (string.Equals(picture, Card.Cover, StringComparison.Ordinal))
        {
            return [Path.Combine(Build, StoryFolder.CoverFile)];
        }

        var name = picture[prefix.Length..] + ".jpg";

        return [Path.Combine(Build, StoryFolder.MediaFolder, name), Path.Combine(Build, StoryFolder.CastFolder, name)];
    }
}

/// <summary>What reading a story folder gave: the story, or why there is none.</summary>
public sealed record StoryFolderRead(UnpublishedStory? Story, string? Refusal);

/// <summary>Reads the <c>build</c> folder that <c>D47.StoryBuild build</c> writes beside a story's <c>story.md</c>.</summary>
public static class StoryFolder
{
    public const string BuildFolder = "build";

    public const string MediaFolder = "media";

    public const string CastFolder = "cast";

    public const string CardFile = "card.json";

    public const string CoverFile = "cover.jpg";

    public const string StoryFile = "story.json";

    /// <summary>Why a folder with no built story cannot be read.</summary>
    public const string NotBuilt = "The story folder has no built story. Build it from the story site first.";

    /// <summary>Reads <paramref name="folder"/>'s <c>build/card.json</c> and <c>build/story.json</c>.</summary>
    public static StoryFolderRead Read(IFileSystem files, string folder)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);

        var build = Path.Combine(folder, BuildFolder);

        try
        {
            if (files.ReadText(Path.Combine(build, CardFile)) is not { } cardText || files.ReadText(Path.Combine(build, StoryFile)) is not { } storyText)
            {
                return new(null, NotBuilt);
            }

            if (StoryCatalog.ReadCard(cardText) is not { Id.Length: > 0 } card)
            {
                return new(null, "The built story's card could not be read. Build it again.");
            }

            if (WrittenStory.Playable(WrittenStory.Read(storyText), card.Id) is not { } story)
            {
                return new(null, "The built story cannot be played. Build it again, and check it has no faults.");
            }

            var cast = story.Cast.Select(member => StoryMedia.PictureName(card.Id, member.Id));

            return new(new UnpublishedStory(card with { Unpublished = true, Cover = card.Cover ?? StoryMedia.PictureName(card.Id, "cover"), CastPictures = [.. cast] }, story, build), null);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return new(null, "The story folder could not be read.");
        }
    }
}
